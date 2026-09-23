using System.Collections;
using UnityEngine;

// Camada de Lógica de Jogo: controla o lançamento de barris e o surgimento
// do foguinho a partir da fornalha de carvão (fogueira).
// - Ao teclar F: instancia um barril a partir da fornalha.
// - No PRIMEIRO lançamento de barril: spawna o foguinho logo após o barril (com delay configurável).
// - Lançamentos subsequentes geram apenas o barril (o foguinho não repete).
// - Sem spawn automático temporizado.
public class FireballSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    public GameObject barrelPrefab;
    public GameObject fireballPrefab;

    [Header("Controles")]
    public KeyCode launchKey = KeyCode.F;

    [Header("Configuração do Foguinho")]
    public Fireball.InitialDirection fireballInitialDirection = Fireball.InitialDirection.Left;
    [Tooltip("Tempo de espera (em segundos) após o lançamento do barril para o foguinho emergir da fornalha")]
    public float fireballSpawnDelay = 0.5f;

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
    }

    private void Update()
    {
        if (Input.GetKeyDown(launchKey))
        {
            LaunchFromFurnace();
        }
    }

    // Acionado ao pressionar a tecla configurada (F) ou externamente
    public void LaunchFromFurnace()
    {
        // 1. Spawna o barril imediatamente na fogueira
        if (barrelPrefab != null)
        {
            Instantiate(barrelPrefab, transform.position, Quaternion.identity);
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
