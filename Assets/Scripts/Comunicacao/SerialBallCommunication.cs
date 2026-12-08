using System;
using System.Collections;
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
//   Arduino -> Unity: "READY"                   (ao ligar/resetar)
//                     "BALL_DETECTED"           (esfera passou pelo sensor da chaminé normal)
//                     "BALL_DETECTED_FIREBALL"  (esfera passou pelo sensor da chaminé da fornalha)
//                     "WARN:..."                (aviso do firmware, ex: possível fio solto)
//   Unity   -> Arduino: "RELEASE_BALL"          (libera uma esfera pendente, qualquer chaminé)
//
// As duas chaminés já têm sensor físico próprio: "BALL_DETECTED" dispara
// OnNormalBallDetected, "BALL_DETECTED_FIREBALL" dispara OnFireballBallDetected. A
// liberação continua única e compartilhada entre as duas (só existe um servo).
public class SerialBallCommunication : MonoBehaviour, IBallCommunication
{
    [Header("Conexão serial")]
    [Tooltip("Porta COM do Arduino (ver Gerenciador de Dispositivos no Windows)")]
    public string portName = "COM3";
    public int baudRate = 9600;
    [Tooltip("Quanto tempo (ms) a leitura espera por uma linha antes de tentar de novo")]
    public int readTimeoutMs = 500;
    [Tooltip("Mostra no Console as linhas DEBUG:/LEITURA: do firmware (sensores, servo, ruído). Ligue só pra calibrar")]
    public bool logFirmwareDebug = false;

    [Header("Fallback de teclado (quando o Arduino não está conectado)")]
    [Tooltip("Se ativado e a porta serial não existir, permite testar os lançamentos pelo teclado sem atrapalhar quando o Arduino estiver conectado")]
    public bool enableKeyboardFallback = true;
    [Tooltip("Simula uma esfera inserida na chaminé normal quando em modo fallback")]
    public KeyCode fallbackNormalBallKey = KeyCode.B;
    [Tooltip("Simula uma esfera inserida na chaminé da fornalha quando em modo fallback")]
    public KeyCode fallbackFireballBallKey = KeyCode.F;

    [Header("Teste de bancada da liberação (só com Arduino conectado)")]
    [Tooltip("Liga a tecla que manda vários RELEASE_BALL seguidos, pra calibrar o tempoMinimoFechado do firmware. Deixe desligado no jogo normal")]
    public bool enableReleaseBurstTestKey = false;
    public KeyCode releaseBurstTestKey = KeyCode.L;
    [Tooltip("Quantos RELEASE_BALL mandar a cada aperto da tecla")]
    [Min(1)] public int releaseBurstCount = 3;
    [Tooltip("Intervalo (s) entre cada RELEASE_BALL da rajada. 0 = todos de uma vez")]
    [Min(0f)] public float releaseBurstIntervalSeconds = 0.2f;

    public bool IsUsingKeyboardFallback => usingKeyboardFallback;

    public event Action OnNormalBallDetected;
    public event Action OnFireballBallDetected;

    private SerialPort serialPort;
    private Thread readThread;
    private volatile bool keepReading;
    private bool usingKeyboardFallback;
    private readonly ConcurrentQueue<string> incomingMessages = new ConcurrentQueue<string>();

    private void Awake()
    {
        usingKeyboardFallback = false;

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

            Debug.Log($"[SerialBallCommunication] Porta {portName} aberta a {baudRate} baud (modo Arduino ativo).");
        }
        catch (Exception e)
        {
            if (enableKeyboardFallback)
            {
                usingKeyboardFallback = true;
                Debug.LogWarning($"[SerialBallCommunication] Porta '{portName}' indisponível ({e.Message}). " +
                    $"Modo teclado fallback ativado: '{fallbackNormalBallKey}' = barril normal, '{fallbackFireballBallKey}' = barril fornalha.");
            }
            else
            {
                Debug.LogError($"[SerialBallCommunication] Não foi possível abrir '{portName}': {e.Message}. " +
                    "Confira a porta no Gerenciador de Dispositivos e se a Arduino IDE (Monitor Serial) está fechada.");
            }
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

        if (usingKeyboardFallback)
        {
            if (Input.GetKeyDown(fallbackNormalBallKey))
            {
                Debug.Log("[SerialBallCommunication] (Fallback teclado) Esfera simulada na chaminé normal.");
                OnNormalBallDetected?.Invoke();
            }

            if (Input.GetKeyDown(fallbackFireballBallKey))
            {
                Debug.Log("[SerialBallCommunication] (Fallback teclado) Esfera simulada na chaminé da fornalha.");
                OnFireballBallDetected?.Invoke();
            }
        }
        else if (enableReleaseBurstTestKey && Input.GetKeyDown(releaseBurstTestKey))
        {
            StartCoroutine(SendReleaseBurst());
        }
    }

    private IEnumerator SendReleaseBurst()
    {
        Debug.Log($"[SerialBallCommunication] Teste de bancada: {releaseBurstCount} RELEASE_BALL, intervalo {releaseBurstIntervalSeconds}s.");
        for (int i = 0; i < releaseBurstCount; i++)
        {
            SendReleaseBall();
            if (i < releaseBurstCount - 1 && releaseBurstIntervalSeconds > 0f)
            {
                yield return new WaitForSeconds(releaseBurstIntervalSeconds);
            }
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

            case "BALL_DETECTED_FIREBALL":
                Debug.Log("[SerialBallCommunication] Esfera detectada (chaminé da fornalha).");
                OnFireballBallDetected?.Invoke();
                break;

            default:
                // Linha de debug de calibração do sketch ("LEITURA:S1=680,S2=700") -- só
                // pra acompanhar os valores dos sensores sem virar um monte de aviso de
                // "mensagem desconhecida". Só aparece quando a linha de debug do sketch
                // está religada.
                if (message.StartsWith("LEITURA:") || message.StartsWith("DEBUG:"))
                {
                    if (logFirmwareDebug)
                    {
                        Debug.Log($"[SerialBallCommunication] {message}");
                    }
                }
                else if (message.StartsWith("WARN:"))
                {
                    // Aviso do próprio firmware (ex: "WARN:A1_SUSPEITO" -- as duas bases
                    // calibradas saíram parecidas demais, possível fio de receptor solto).
                    Debug.LogWarning($"[SerialBallCommunication] {message}");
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
        if (usingKeyboardFallback)
        {
            Debug.Log("[SerialBallCommunication] (Fallback teclado) Liberaria uma esfera física pendente (sem Arduino conectado).");
            return;
        }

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
