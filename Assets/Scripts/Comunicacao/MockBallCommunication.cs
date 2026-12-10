using System;
using UnityEngine;

// Implementação de teste do IBallCommunication, usada enquanto o hardware (Arduino +
// sensores IR + servos) não existe ou não está conectado.
//
// De propósito, NÃO existe timer nem spawn automático aqui: cada chaminé só "recebe uma
// esfera" quando a tecla correspondente é pressionada. É a mesma regra que o hardware
// final vai ter — sem esfera, sem barril — então testar com o Mock já testa o
// comportamento certo, não um atalho de desenvolvimento.
public class MockBallCommunication : MonoBehaviour, IBallCommunication
{
    [Header("Teclas de teste (simulam a inserção da esfera física)")]
    [Tooltip("Simula uma esfera inserida na chaminé normal")]
    public KeyCode normalBallKey = KeyCode.B;
    [Tooltip("Simula uma esfera inserida na chaminé da fornalha (foguinho)")]
    public KeyCode fireballBallKey = KeyCode.F;

    public event Action OnNormalBallDetected;
    public event Action OnFireballBallDetected;

    private void Update()
    {
        if (Input.GetKeyDown(normalBallKey))
        {
            Debug.Log("[MockBallCommunication] Esfera simulada na chaminé normal.");
            OnNormalBallDetected?.Invoke();
        }

        if (Input.GetKeyDown(fireballBallKey))
        {
            Debug.Log("[MockBallCommunication] Esfera simulada na chaminé da fornalha.");
            OnFireballBallDetected?.Invoke();
        }
    }

    public void SendReleaseBall()
    {
        // Sem hardware conectado, só registra que a liberação aconteceria.
        Debug.Log("[MockBallCommunication] Liberaria uma esfera física pendente (sem hardware conectado).");
    }
}
