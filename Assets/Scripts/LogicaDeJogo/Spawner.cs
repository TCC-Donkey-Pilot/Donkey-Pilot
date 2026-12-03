using System.Collections;
using UnityEngine;

// Camada de Lógica de Jogo: cria um barril comum sempre que a chaminé normal detecta uma
// esfera física (ou simulada, via MockBallCommunication — ver Comunicacao/). Sem timer,
// sem spawn automático: sem esfera, sem barril.
//
// O arremesso tem uma pequena preparação (throwWindupDelay) antes do barril de fato
// aparecer, pra dar tempo da animação de arremesso do Cano (ver DonkeyKongAnimator) tocar os
// quadros de preparação antes de soltar o barril.
public class Spawner : MonoBehaviour
{
    public GameObject prefab;

    [Header("Preparação do arremesso")]
    [Tooltip("Tempo (em segundos) entre o início do arremesso e o barril de fato aparecer — dá tempo dos quadros de preparação da animação do Cano tocarem antes")]
    public float throwWindupDelay = 0.26f;

    [Header("Comunicação")]
    [Tooltip("Arraste um componente que implemente IBallCommunication (ex: MockBallCommunication)")]
    public MonoBehaviour communicationSource;

    private IBallCommunication communication;

    // Disparado no instante em que o arremesso começa, antes do barril aparecer (usado pra
    // tocar a animação de preparação do Cano).
    public event System.Action OnThrowStart;

    // Quem quiser reagir ao barril de fato aparecendo (hoje, o DonkeyKong tocando a animação
    // de soltar o barril) assina esse evento, em vez de conhecer o Spawner ou a Comunicação.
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

        OnThrowStart?.Invoke();
        StartCoroutine(SpawnAfterWindup());
    }

    private IEnumerator SpawnAfterWindup()
    {
        if (throwWindupDelay > 0f)
        {
            yield return new WaitForSeconds(throwWindupDelay);
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
        {
            yield break;
        }

        Instantiate(prefab, transform.position, Quaternion.identity);
        GameManager.Instance?.RegisterBarrelLaunched();
        OnBarrelSpawned?.Invoke();
    }
}
