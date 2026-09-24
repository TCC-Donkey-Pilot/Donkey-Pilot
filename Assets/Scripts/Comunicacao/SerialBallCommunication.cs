using System;
using System.Collections.Concurrent;
using System.IO.Ports;
using System.Threading;
using UnityEngine;

// Camada de Comunicação: implementação real do IBallCommunication, falando com um
// Arduino Uno via porta serial (USB). Substitui o MockBallCommunication assim que o
// hardware estiver conectado — Spawner/FireballSpawner não sabem a diferença, porque só
// conhecem a interface.
//
// Protocolo (uma mensagem por linha, terminada em '\n'), combinado com o sketch em
// Hardware/Arduino/sensor_servo_serial/:
//   Arduino -> Unity: "READY"          (ao ligar/resetar)
//                     "BALL_DETECTED"  (esfera passou pelo sensor)
//   Unity   -> Arduino: "RELEASE_BALL" (libera uma esfera pendente)
//
// Por enquanto só existe hardware montado pra UMA chaminé, então toda mensagem
// "BALL_DETECTED" é tratada como a chaminé normal (OnNormalBallDetected).
// OnFireballBallDetected existe porque a interface exige, mas este componente ainda não
// tem como dispará-lo (falta o segundo sensor).
public class SerialBallCommunication : MonoBehaviour, IBallCommunication
{
    [Header("Conexão serial")]
    [Tooltip("Porta COM do Arduino (ver Gerenciador de Dispositivos no Windows)")]
    public string portName = "COM3";
    public int baudRate = 9600;
    [Tooltip("Quanto tempo (ms) a leitura espera por uma linha antes de tentar de novo")]
    public int readTimeoutMs = 500;

    public event Action OnNormalBallDetected;
    public event Action OnFireballBallDetected;

    private SerialPort serialPort;
    private Thread readThread;
    private volatile bool keepReading;
    private readonly ConcurrentQueue<string> incomingMessages = new ConcurrentQueue<string>();

    private void Awake()
    {
        try
        {
            serialPort = new SerialPort(portName, baudRate)
            {
                ReadTimeout = readTimeoutMs,
                WriteTimeout = readTimeoutMs,
                NewLine = "\n",
                DtrEnable = true,
                RtsEnable = true
            };
            serialPort.Open();

            keepReading = true;
            readThread = new Thread(ReadLoop) { IsBackground = true };
            readThread.Start();

            Debug.Log($"[SerialBallCommunication] Porta {portName} aberta a {baudRate} baud.");
        }
        catch (Exception e)
        {
            Debug.LogError($"[SerialBallCommunication] Não foi possível abrir '{portName}': {e.Message}. " +
                "Confira a porta no Gerenciador de Dispositivos e se a Arduino IDE (Monitor Serial) está fechada.");
        }
    }

    // Roda numa thread separada porque SerialPort.ReadLine() bloqueia até chegar uma
    // linha inteira — não pode rodar no Update() da thread principal sem travar o jogo
    // a cada leitura.
    private void ReadLoop()
    {
        while (keepReading && serialPort != null && serialPort.IsOpen)
        {
            try
            {
                string line = serialPort.ReadLine();
                incomingMessages.Enqueue(line.Trim());
            }
            catch (TimeoutException)
            {
                // Normal: nenhuma mensagem chegou dentro do ReadTimeout, tenta de novo.
            }
            catch (Exception e)
            {
                if (keepReading)
                {
                    Debug.LogWarning($"[SerialBallCommunication] Erro lendo a serial: {e.Message}");
                }
            }
        }
    }

    // Só a thread principal (Update) pode disparar os eventos com segurança — quem
    // escuta (Spawner, FireballSpawner) mexe em GameObjects, e a API do Unity não pode
    // ser chamada de fora da thread principal.
    private void Update()
    {
        while (incomingMessages.TryDequeue(out string message))
        {
            HandleMessage(message);
        }
    }

    private void HandleMessage(string message)
    {
        switch (message)
        {
            case "READY":
                Debug.Log("[SerialBallCommunication] Arduino pronto.");
                break;

            case "BALL_DETECTED":
                Debug.Log("[SerialBallCommunication] Esfera detectada (chaminé normal).");
                OnNormalBallDetected?.Invoke();
                break;

            default:
                // Linha de debug de calibração do sketch ("LEITURA:680") -- só pra
                // acompanhar os valores do sensor sem virar um monte de aviso de
                // "mensagem desconhecida". Remover/ignorar quando a calibração religar
                // o Serial.println(leitura) puro no sketch, ou quando a linha de debug
                // for desligada de novo lá.
                if (message.StartsWith("LEITURA:"))
                {
                    Debug.Log($"[SerialBallCommunication] {message}");
                }
                else
                {
                    Debug.LogWarning($"[SerialBallCommunication] Mensagem desconhecida: '{message}'");
                }
                break;
        }
    }

    public void SendReleaseBall()
    {
        if (serialPort == null || !serialPort.IsOpen)
        {
            Debug.LogWarning("[SerialBallCommunication] Porta serial fechada — não foi possível liberar a esfera.");
            return;
        }

        try
        {
            serialPort.WriteLine("RELEASE_BALL");
            Debug.Log("[SerialBallCommunication] RELEASE_BALL enviado.");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SerialBallCommunication] Erro ao enviar RELEASE_BALL: {e.Message}");
        }
    }

    private void OnDestroy()
    {
        ClosePort();
    }

    private void OnApplicationQuit()
    {
        ClosePort();
    }

    private void ClosePort()
    {
        keepReading = false;

        if (serialPort != null && serialPort.IsOpen)
        {
            serialPort.Close();
        }
    }
}
