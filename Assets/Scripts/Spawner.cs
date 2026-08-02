using UnityEngine;

public class Spawner : MonoBehaviour
{
    public GameObject prefab;
    public float minTime = 2f;
    public float maxTime = 4f;
     public DonkeyKong donkeyKong; 

    private void Start()
    {
        Spawn();
    }

    private void Spawn()
    {
        Instantiate(prefab, transform.position, Quaternion.identity);
        donkeyKong.PlayThrowAnimation();
        Invoke(nameof(Spawn), Random.Range(minTime, maxTime));
    }
        
}
