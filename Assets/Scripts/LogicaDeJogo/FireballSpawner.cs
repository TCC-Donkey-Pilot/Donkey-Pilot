using System.Collections;
using UnityEngine;

// Camada de Lógica de Jogo: controla o lançamento de barris e o surgimento do foguinho a
// partir da fornalha de carvão (fogueira).
// - Ao detectar uma esfera na chaminé da fornalha: instancia um barril.
// - A cada barril lançado, há uma chance (fireballSpawnChance) de o foguinho também emergir
//   logo depois (com delay configurável), respeitando um intervalo mínimo entre foguinhos
//   (minTimeBetweenFireballs) pra não sair um em cima do outro. Pode sair mais de um foguinho
//   durante a partida.
// - Sem spawn automático temporizado, sem leitura de tecla própria — quem detecta a esfera
//   (real ou simulada, via MockBallCommunication) é a Comunicação, ver Comunicacao/.
public class FireballSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    public GameObject barrelPrefab;
    public GameObject fireballPrefab;

    [Header("Ponto de saída do barril")]
    [Tooltip("Onde o barril da fornalha aparece. Objeto separado na cena, pra posicionar sem mover a fornalha/chama. Se ficar vazio, o barril sai da posição deste spawner")]
    public Transform barrelSpawnPoint;

    [Header("Chama da fornalha")]
    [Tooltip("Acende (chama_alta_1/chama_alta_2 alternando) no instante em que o foguinho emerge")]
    public FurnaceFlame furnaceFlame;

    [Header("Comunicação")]
    [Tooltip("Arraste um componente que implemente IBallCommunication (ex: MockBallCommunication)")]
    public MonoBehaviour communicationSource;

    [Header("Configuração do Foguinho")]
    public Fireball.InitialDirection fireballInitialDirection = Fireball.InitialDirection.Left;
    [Tooltip("Tempo de espera (em segundos) após o lançamento do barril para o foguinho emergir da fornalha")]
    public float fireballSpawnDelay = 0.5f;
    [Range(0f, 1f)]
    [Tooltip("Chance (0 a 1) de o foguinho emergir a cada barril lançado pela fornalha")]
    public float fireballSpawnChance = 0.35f;
    [Tooltip("Tempo mínimo (em segundos) entre um foguinho e o próximo, pra não sair em sequência")]
    public float minTimeBetweenFireballs = 8f;

    private IBallCommunication communication;
    private float lastFireballSpawnTime = float.NegativeInfinity;

    // Disparado no instante em que um barril ou foguinho emerge da fornalha (ouvido pelo AudioManager).
    public event System.Action OnBarrelSpawned;
    public event System.Action OnFireballSpawned;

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
        lastFireballSpawnTime = float.NegativeInfinity;
        furnaceFlame?.Extinguish();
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

        // 1. Spawna o barril imediatamente no ponto de saída do barril (ou na fogueira, se não houver)
        if (barrelPrefab != null)
        {
            Vector3 barrelPosition = barrelSpawnPoint != null ? barrelSpawnPoint.position : transform.position;
            Instantiate(barrelPrefab, barrelPosition, Quaternion.identity);
            furnaceFlame?.KeepLit(); // a partir da primeira esfera na fornalha, o fogo fica sempre visível
            GameManager.Instance?.RegisterBarrelLaunched();
            OnBarrelSpawned?.Invoke();
            Debug.Log("[FireballSpawner] Barril lançado pela fogueira!");
        }
        else
        {
            Debug.LogWarning("[FireballSpawner] Prefab do Barril não atribuído!");
        }

        // 2. Com uma chance aleatória (e respeitando o intervalo mínimo entre foguinhos), agenda
        //    o surgimento do foguinho logo após o barril
        bool offCooldown = Time.time - lastFireballSpawnTime >= minTimeBetweenFireballs;
        if (offCooldown && Random.value <= fireballSpawnChance)
        {
            lastFireballSpawnTime = Time.time;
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
            furnaceFlame?.Ignite();
            OnFireballSpawned?.Invoke();
            Debug.Log("[FireballSpawner] Foguinho saindo da fogueira!");
        }
        else
        {
            Debug.LogWarning("[FireballSpawner] Prefab do Foguinho não atribuído!");
        }
    }
}
