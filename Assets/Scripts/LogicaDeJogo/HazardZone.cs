using UnityEngine;

// Camada de Lógica de Jogo: área do cenário que mata o Mario ao encostar (ex: fornalha,
// cano). A reação é exatamente a mesma de ser atingido por um barril ou pelo foguinho:
// quem faz tudo (congelar, piscar, descontar vida, renascer) é o PlayerHealth.
//
// Uso: crie um GameObject vazio, adicione este componente, posicione sobre a fornalha/cano
// e ajuste o tamanho no Box Collider 2D (Size/Offset). O contorno vermelho na Scene view
// mostra a área. Barris e foguinhos passam por ela normalmente (o collider é trigger).
[RequireComponent(typeof(BoxCollider2D))]
public class HazardZone : MonoBehaviour
{
    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        // Garante que é trigger: não pode virar parede/chão pro Mario nem pros barris.
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HitPlayer(other);
    }

    // Cobre o caso do Mario já estar dentro da área quando acaba a invencibilidade pós-reset.
    private void OnTriggerStay2D(Collider2D other)
    {
        HitPlayer(other);
    }

    private void HitPlayer(Collider2D other)
    {
        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.HandleHazardZone();
        }
    }

    private void OnDrawGizmos()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box == null)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
        Vector3 center = transform.TransformPoint(box.offset);
        Vector3 size = Vector3.Scale(box.size, transform.lossyScale);
        Gizmos.DrawWireCube(center, size);
    }
}
