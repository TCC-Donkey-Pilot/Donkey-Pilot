using UnityEngine;

// Camada de Lógica de Jogo: cria um barril comum sempre que a chaminé normal detecta uma
// esfera física (ou simulada, via MockBallCommunication — ver Comunicacao/). Sem timer,
// sem spawn automático: sem esfera, sem barril.
public class Spawner : MonoBehaviour
{
    public GameObject prefab;

    [Header("Comunicação")]
    [Tooltip("Arraste um componente que implemente IBallCommunication (ex: MockBallCommunication)")]
    public MonoBehaviour communicationSource;

    private IBallCommunication communication;

    // Quem quiser reagir a um barril criado (hoje, o DonkeyKong tocando a animação de
    // arremesso) assina esse evento, em vez de conhecer o Spawner ou a Comunicação.
    public event System.Action OnBarrelSpawned;

    private void Awake()
    {
        communication = communicationSource as IBallCommunication;
        if (communication == null)
        {
            Debug.LogError($"{name}: 'communicationSource' precisa implementar IBallCommunication (ex: MockBallCommunication).");
        }
    }

    private void OnEnable()
    {
        if (communication != null)
        {
            communication.OnNormalBallDetected += Spawn;
        }
    }

    private void OnDisable()
    {
        if (communication != null)
        {
            communication.OnNormalBallDetected -= Spawn;
        }
    }

    private void Spawn()
    {
        if (GameManager.Instance != null)
        {
            if (!GameManager.Instance.CanSpawnBarrel)
            {
                return;
            }

            if (GameManager.Instance.State == GameState.WaitingForFirstBarrel)
            {
                GameManager.Instance.StartMatch();
            }
        }

        Instantiate(prefab, transform.position, Quaternion.identity);
        GameManager.Instance?.RegisterBarrelLaunched();
        OnBarrelSpawned?.Invoke();
    }
}
