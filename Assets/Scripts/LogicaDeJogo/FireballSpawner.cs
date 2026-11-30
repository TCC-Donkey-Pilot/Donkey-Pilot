using System.Collections;
using UnityEngine;

// Camada de Lógica de Jogo: controla o lançamento de barris e o surgimento do foguinho a
// partir da fornalha de carvão (fogueira).
// - Ao detectar uma esfera na chaminé da fornalha: instancia um barril.
// - No PRIMEIRO lançamento de barril: spawna o foguinho logo após o barril (com delay configurável).
// - Lançamentos subsequentes geram apenas o barril (o foguinho não repete).
// - Sem spawn automático temporizado, sem leitura de tecla própria — quem detecta a esfera
//   (real ou simulada, via MockBallCommunication) é a Comunicação, ver Comunicacao/.
public class FireballSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    public GameObject barrelPrefab;
    public GameObject fireballPrefab;

    [Header("Comunicação")]
    [Tooltip("Arraste um componente que implemente IBallCommunication (ex: MockBallCommunication)")]
    public MonoBehaviour communicationSource;

    [Header("Configuração do Foguinho")]
    public Fireball.InitialDirection fireballInitialDirection = Fireball.InitialDirection.Left;
    [Tooltip("Tempo de espera (em segundos) após o lançamento do barril para o foguinho emergir da fornalha")]
    public float fireballSpawnDelay = 0.5f;

    private IBallCommunication communication;
    private bool hasSpawnedFireball = false;

    private void Awake()
    {
#if UNITY_EDITOR
        if (barrelPrefab == null)
        {
            barrelPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/barrel.prefab");
        }
        if (fireballPrefab == null)
        {
            fireballPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fireball.prefab");
        }
#endif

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
            communication.OnFireballBallDetected += LaunchFromFurnace;
        }
    }

    private void OnDisable()
    {
        if (communication != null)
        {
            communication.OnFireballBallDetected -= LaunchFromFurnace;
        }
    }

    public void ResetSpawner()
    {
        StopAllCoroutines();
        hasSpawnedFireball = false;
    }

    // Acionado quando a chaminé da fornalha detecta uma esfera.
    private void LaunchFromFurnace()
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

        // 1. Spawna o barril imediatamente na fogueira
        if (barrelPrefab != null)
        {
            Instantiate(barrelPrefab, transform.position, Quaternion.identity);
            GameManager.Instance?.RegisterBarrelLaunched();
            Debug.Log("[FireballSpawner] Barril lançado pela fogueira!");
        }
        else
        {
            Debug.LogWarning("[FireballSpawner] Prefab do Barril não atribuído!");
        }

        // 2. No primeiro lançamento, agenda o surgimento do foguinho logo após o barril
        if (!hasSpawnedFireball)
        {
            hasSpawnedFireball = true;
            StartCoroutine(SpawnFireballDelayed(fireballSpawnDelay));
        }
    }

    private IEnumerator SpawnFireballDelayed(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
        {
            yield break;
        }

        if (fireballPrefab != null)
        {
            GameObject newFireball = Instantiate(fireballPrefab, transform.position, Quaternion.identity);
            Fireball fbComponent = newFireball.GetComponent<Fireball>();
            if (fbComponent != null)
            {
                fbComponent.initialDirection = fireballInitialDirection;
            }
            Debug.Log("[FireballSpawner] Primeiro barril lançado: foguinho saindo da fogueira após o barril!");
        }
        else
        {
            Debug.LogWarning("[FireballSpawner] Prefab do Foguinho não atribuído!");
        }
    }
}
