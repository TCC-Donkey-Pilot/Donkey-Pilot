using System.Collections.Generic;
using UnityEngine;

// Camada de Lógica de Jogo: controla o surgimento dos foguinhos a partir da
// fornalha de carvão. Suporta disparo automático periódico, acionamento via
// tecla de teste (F), direção inicial configurável e limite opcional de instâncias.
public class FireballSpawner : MonoBehaviour
{
    [Header("Prefab")]
    public GameObject fireballPrefab;

    [Header("Configuração de Spawn Automático")]
    public bool autoSpawn = true;
    public float initialDelay = 4f;
    public float spawnInterval = 10f;

    [Header("Direção Inicial do Foguinho")]
    public Fireball.InitialDirection initialDirection = Fireball.InitialDirection.Left;

    [Header("Controle de Limite de Instâncias")]
    public bool limitConcurrentFireballs = false; // Por padrão desligado para facilitar testes livres
    public int maxConcurrentFireballs = 3;

    [Header("Tecla de Teste / Debug")]
    public KeyCode debugSpawnKey = KeyCode.F;

    private readonly List<GameObject> activeFireballs = new List<GameObject>();

    private void Start()
    {
        if (autoSpawn)
        {
            InvokeRepeating(nameof(TryAutoSpawn), initialDelay, spawnInterval);
        }
    }

    private void Update()
    {
        // Limpa instâncias destruídas
        activeFireballs.RemoveAll(item => item == null);

        // Tecla de atalho para testes
        if (Input.GetKeyDown(debugSpawnKey))
        {
            SpawnFireball();
        }
    }

    private void TryAutoSpawn()
    {
        SpawnFireball();
    }

    // Método público para gerar o foguinho na fornalha
    public void SpawnFireball()
    {
        activeFireballs.RemoveAll(item => item == null);

        if (limitConcurrentFireballs && activeFireballs.Count >= maxConcurrentFireballs)
        {
            Debug.Log($"[FireballSpawner] Limite atingido ({maxConcurrentFireballs}).");
            return;
        }

        if (fireballPrefab == null)
        {
            Debug.LogWarning("[FireballSpawner] Prefab do Fireball não foi atribuído no Inspector!");
            return;
        }

        GameObject newFireball = Instantiate(fireballPrefab, transform.position, Quaternion.identity);
        
        // Aplica a direção inicial configurada no spawner
        Fireball fbComponent = newFireball.GetComponent<Fireball>();
        if (fbComponent != null)
        {
            fbComponent.initialDirection = initialDirection;
        }

        activeFireballs.Add(newFireball);
        Debug.Log($"[FireballSpawner] Foguinho gerado! Total ativos: {activeFireballs.Count}");
    }
}
