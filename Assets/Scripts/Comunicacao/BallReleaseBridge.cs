using UnityEngine;

// Camada de Comunicação: liga o evento de saída de barril (BarrelExitZone, estático) à
// liberação de esfera (IBallCommunication.SendReleaseBall()).
//
// Fica num componente à parte — não dentro do Spawner nem do FireballSpawner — porque a
// liberação é única e compartilhada entre as duas chaminés (ver IBallCommunication). Se
// cada Spawner escutasse OnBarrelExited por conta própria, cada barril acabaria liberando
// duas esferas em vez de uma.
public class BallReleaseBridge : MonoBehaviour
{
    [Tooltip("Deixe vazio para usar um componente IBallCommunication no mesmo GameObject")]
    public MonoBehaviour communicationSource;

    private IBallCommunication communication;

    private void Awake()
    {
        communication = communicationSource as IBallCommunication;
        if (communication == null)
        {
            communication = GetComponent<IBallCommunication>();
        }

        if (communication == null)
        {
            Debug.LogError($"{name}: nenhum componente IBallCommunication encontrado (nem em 'communicationSource', nem neste GameObject).");
        }
    }

    private void OnEnable()
    {
        BarrelExitZone.OnBarrelExited += HandleBarrelExited;
    }

    private void OnDisable()
    {
        BarrelExitZone.OnBarrelExited -= HandleBarrelExited;
    }

    private void HandleBarrelExited(int totalExited)
    {
        Debug.Log($"[BallReleaseBridge] Barril saiu da tela (total {totalExited}) — pedindo liberação de esfera.");
        communication?.SendReleaseBall();
    }
}
