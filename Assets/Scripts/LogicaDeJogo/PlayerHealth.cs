using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Camada de Lógica de Jogo: cuida da reação do Mario a ser atingido por um barril —
// detecta a colisão, controla o congelamento e a invencibilidade temporária, e decide
// quando resetar a posição. Delega a parte física (travar/destravar movimento, reposicionar)
// pro Player (Movimento) e a parte visual (piscar, trocar sprite) pro PlayerAnimator
// (Apresentação) — esta classe não move nem desenha nada sozinha.
public class PlayerHealth : MonoBehaviour
{
    [Header("Reação ao ser atingido por um barril")]
    public float hitStunDuration = 1f;   // tempo total congelado/piscando, estilo arcade clássico
    public float hitBlinkInterval = 0.1f; // intervalo entre cada "piscada" do sprite
    public float invulnerabilityDuration = 1.5f; // tempo após o reset em que novos barris não acertam o Mario

    private Player movement;
    private PlayerAnimator animator;
    private Collider2D collider;

    private bool isStunned; // true durante a animação de choque com o barril (input/física ficam travados)
    private bool isInvulnerable; // true logo após o reset: Mario já pode se mover, mas ainda não pode ser atingido de novo

    private readonly List<Collider2D> ignoredBarrelColliders = new List<Collider2D>(); // barris com colisão física desativada durante a invencibilidade

    private void Awake()
    {
        movement = GetComponent<Player>();
        animator = GetComponent<PlayerAnimator>();
        collider = GetComponent<Collider2D>();

        if (movement == null)
        {
            Debug.LogWarning($"{name}: nenhum Player encontrado — PlayerHealth precisa dele pra travar o movimento e resetar a posição.");
        }

        if (animator == null)
        {
            Debug.LogWarning($"{name}: nenhum PlayerAnimator encontrado — PlayerHealth precisa dele pra piscar/trocar sprite.");
        }
    }

    // Detecta o choque com um barril (colisão física normal)
    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryHandleBarrelHit(collision.gameObject);
    }

    // Cobre o caso do colisor do barril estar marcado como "Is Trigger"
    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHandleBarrelHit(other.gameObject);
    }

    private void TryHandleBarrelHit(GameObject other)
    {
        if (other.GetComponent<Barrel>() == null)
        {
            return;
        }

        if (isStunned || isInvulnerable)
        {
            // Já foi atingido (congelando/piscando) ou está na invencibilidade pós-reset:
            // garante que esse barril — inclusive um que acabou de spawnar durante esse
            // período — também não empurre fisicamente o Mario.
            IgnoreBarrelCollision(other, true);
            return;
        }

        StartCoroutine(BarrelHitRoutine());
    }

    // Desativa (ou reativa) a colisão física entre o Mario e um barril específico,
    // sem mexer no collider do Mario como um todo — assim ele continua apoiado
    // normalmente nas plataformas/escadas enquanto "atravessa" os barris.
    private void IgnoreBarrelCollision(GameObject barrelObject, bool ignore)
    {
        Collider2D barrelCollider = barrelObject.GetComponent<Collider2D>();
        if (barrelCollider == null)
        {
            return;
        }

        Physics2D.IgnoreCollision(collider, barrelCollider, ignore);

        if (ignore)
        {
            if (!ignoredBarrelColliders.Contains(barrelCollider))
            {
                ignoredBarrelColliders.Add(barrelCollider);
            }
        }
        else
        {
            ignoredBarrelColliders.Remove(barrelCollider);
        }
    }

    // Ignora a colisão com todos os barris já presentes na cena no instante em que
    // a invencibilidade começa (cobre o caso do Mario resetar bem em cima de um barril).
    private void IgnoreAllCurrentBarrels(bool ignore)
    {
        Barrel[] barrels = FindObjectsByType<Barrel>(FindObjectsSortMode.None);
        foreach (Barrel barrel in barrels)
        {
            IgnoreBarrelCollision(barrel.gameObject, ignore);
        }
    }

    // Reverte a ignorância de colisão para todos os barris marcados durante a invencibilidade
    // (inclui tanto os pegos no início quanto os que apareceram depois).
    private void RestoreBarrelCollisions()
    {
        foreach (Collider2D barrelCollider in ignoredBarrelColliders)
        {
            if (barrelCollider != null)
            {
                Physics2D.IgnoreCollision(collider, barrelCollider, false);
            }
        }

        ignoredBarrelColliders.Clear();
    }

    // Congela o Mario no ponto do choque, faz o sprite piscar (efeito clássico de arcade),
    // reposiciona ele no início e depois concede um tempo de invencibilidade para ele conseguir
    // sair do lugar antes que outro barril possa acertá-lo de novo.
    private IEnumerator BarrelHitRoutine()
    {
        isStunned = true;
        movement.Freeze(); // trava a física: sem gravidade/movimento residual durante o congelamento

        // Ignora a colisão física com todos os barris já a partir do instante do choque —
        // senão o barril que acabou de acertar o Mario continua empurrando ele pela cena
        // enquanto a animação de congelamento/piscar roda, até o reset acontecer.
        IgnoreAllCurrentBarrels(true);

        // Pausa a animação normal (correr/parado/pular) pra ela não competir pelo sprite
        // com a animação de choque durante o congelamento.
        animator.PauseAnimation();
        animator.ResetHitFrame();

        float elapsed = 0f;
        while (elapsed < hitStunDuration)
        {
            animator.BlinkHitFrame();
            yield return new WaitForSeconds(hitBlinkInterval);
            elapsed += hitBlinkInterval;
        }
        animator.SetVisible(true);

        // Retoma a animação normal antes do reset, pra ele já reaparecer com o sprite parado/correndo
        animator.ResumeAnimation();

        movement.ResetToStart();
        isStunned = false;
        movement.Unfreeze();

        // Invencibilidade: o Mario já responde ao input normalmente, mas não pode ser
        // atingido de novo até se afastar do ponto de spawn. O piscar continua como aviso visual,
        // e a colisão física com os barris (já ignorada desde o momento do choque) continua
        // desativada até o fim dessa janela.
        isInvulnerable = true;

        elapsed = 0f;
        while (elapsed < invulnerabilityDuration)
        {
            animator.BlinkVisibilityOnly();
            yield return new WaitForSeconds(hitBlinkInterval);
            elapsed += hitBlinkInterval;
        }
        animator.SetVisible(true);

        RestoreBarrelCollisions();
        isInvulnerable = false;
    }
}
