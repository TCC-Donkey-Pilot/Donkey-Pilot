using UnityEngine;

public class Spawner : MonoBehaviour
{
    public GameObject prefab;
    public float minTime = 2f;
    public float maxTime = 4f;

    // Camada de Lógica de Jogo: o Spawner não conhece mais o DonkeyKong diretamente —
    // só avisa que um barril foi criado. Quem quiser reagir a isso (hoje, o DonkeyKong
    // tocando a animação de arremesso; futuramente, a Camada de Comunicação também vai
    // disparar esse mesmo tipo de evento quando a esfera física for detectada) assina
    // esse evento, em vez do Spawner precisar conhecer quem está do outro lado.
    public event System.Action OnBarrelSpawned;

    private void Start()
    {
        Spawn();
    }

    private void Spawn()
    {
        Instantiate(prefab, transform.position, Quaternion.identity);
        OnBarrelSpawned?.Invoke();
        Invoke(nameof(Spawn), Random.Range(minTime, maxTime));
    }
}
