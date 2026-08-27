using UnityEngine;

// Camada de Lógica de Jogo: escuta o evento do Spawner (barril criado) e manda o
// DonkeyKongAnimator tocar a animação de arremesso. Não sabe nada sobre sprites —
// isso é responsabilidade só do DonkeyKongAnimator (Camada de Apresentação).
public class DonkeyKong : MonoBehaviour
{
    public Spawner spawner; // arraste o Spawner da cena aqui

    private DonkeyKongAnimator animator;

    private void Awake()
    {
        animator = GetComponent<DonkeyKongAnimator>();

        if (animator == null)
        {
            Debug.LogWarning($"{name}: nenhum DonkeyKongAnimator encontrado — adicione esse componente no mesmo GameObject.");
        }
    }

    private void OnEnable()
    {
        if (spawner != null)
        {
            spawner.OnBarrelSpawned += HandleBarrelSpawned;
        }
        else
        {
            Debug.LogWarning($"{name}: nenhum Spawner atribuído — a animação de arremesso não vai tocar automaticamente.");
        }
    }

    private void OnDisable()
    {
        if (spawner != null)
        {
            spawner.OnBarrelSpawned -= HandleBarrelSpawned;
        }
    }

    private void HandleBarrelSpawned()
    {
        if (animator != null)
        {
            animator.PlayThrowAnimation();
        }
    }
}
