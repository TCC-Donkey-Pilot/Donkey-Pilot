using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Camada de Lógica de Jogo: cuida da reação do Mario a "perder" — seja atingido por um
// barril, seja caindo fora da área jogável (mesmo vão embaixo da última plataforma onde os
// barris são contados como "saíram da tela", ver BarrelExitZone.cs), seja esmagado por uma
// plataforma do elevador (ver Elevator.cs) — em todos os casos a reação
// é idêntica: congela, pisca, consulta o GameManager sobre as vidas restantes e, se ainda
// houver vidas (ou modo infiniteLives ativo), reseta a posição e concede invencibilidade temporária.
public class PlayerHealth : MonoBehaviour
{
    // Camada de Apresentação (AudioManager) assina este evento pra tocar o SFX de atingido —
    // dispara no instante do choque, cobrindo barril/foguinho, queda fora da área e esmagamento.
    public event System.Action OnHit;

    [Header("Reação ao ser atingido por um barril (ou cair fora da área jogável)")]
    public float hitStunDuration = 1f;   // tempo total congelado/piscando, estilo arcade clássico
    public float hitBlinkInterval = 0.1f; // intervalo entre cada "piscada" do sprite
    public float deathPoseDuration = 0.4f; // tempo exibindo o sprite caído com auréola antes de renascer (estilo arcade)
    public float invulnerabilityDuration = 1.5f; // tempo após o reset em que novos barris não acertam o Mario

    private Player movement;
    private PlayerAnimator animator;
    private new Collider2D collider;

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

    // Detecta o choque com um barril ou foguinho (colisão física normal)
    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryHandleHazardHit(collision.gameObject);
    }

    // Cobre o caso do colisor estar marcado como "Is Trigger"
    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHandleHazardHit(other.gameObject);
    }

    private void TryHandleHazardHit(GameObject other)
    {
        bool isHazard = other.GetComponent<Barrel>() != null || other.GetComponent<Fireball>() != null;
        if (!isHazard)
        {
            return;
        }

        if (isStunned || isInvulnerable)
        {
            // Já foi atingido (congelando/piscando) ou está na invencibilidade pós-reset:
            // garante que esse obstáculo não empurre fisicamente o Mario.
            IgnoreHazardCollision(other, true);
            return;
        }

        TryStartHitStun();
    }

    // Chamado de fora (BarrelExitZone.cs) quando o Mario cai no mesmo vão fora da área jogável
    // por onde os barris saem da tela.
    public void HandleFallOutOfBounds()
    {
        TryStartHitStun();
    }

    // Chamado de fora (Elevator.cs) quando uma plataforma do elevador esmaga o Mario.
    public void HandleCrushed()
    {
        TryStartHitStun();
    }

    // Chamado de fora (HazardZone.cs) quando o Mario encosta numa área perigosa do cenário
    // (fornalha, cano). Mesma reação de ser atingido por barril/foguinho.
    public void HandleHazardZone()
    {
        TryStartHitStun();
    }

    private void TryStartHitStun()
    {
        if (isStunned || isInvulnerable)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
        {
            return;
        }

        OnHit?.Invoke();
        StartCoroutine(HitStunRoutine());
    }

    // Chamado pelo GameManager ao reiniciar a partida (tecla R)
    public void ResetForNewGame()
    {
        StopAllCoroutines();
        RestoreBarrelCollisions();

        isStunned = false;
        isInvulnerable = false;

        if (animator != null)
        {
            animator.SetVisible(true);
            animator.ResumeAnimation();
        }

        if (movement != null)
        {
            movement.ResetToStart();
            movement.Unfreeze();
        }
    }

    // Desativa (ou reativa) a colisão física entre o Mario e um obstáculo específico (barril ou foguinho),
    // sem mexer no collider do Mario como um todo — assim ele continua apoiado
    // normalmente nas plataformas/escadas enquanto "atravessa" os perigos.
    private void IgnoreHazardCollision(GameObject hazardObject, bool ignore)
    {
        Collider2D hazardCollider = hazardObject.GetComponent<Collider2D>();
        if (hazardCollider == null)
        {
            return;
        }

        Physics2D.IgnoreCollision(collider, hazardCollider, ignore);

        if (ignore)
        {
            if (!ignoredBarrelColliders.Contains(hazardCollider))
            {
                ignoredBarrelColliders.Add(hazardCollider);
            }
        }
        else
        {
            ignoredBarrelColliders.Remove(hazardCollider);
        }
    }

    // Ignora a colisão com todos os barris e foguinhos já presentes na cena no instante em que
    // a invencibilidade começa (cobre o caso do Mario resetar bem em cima de um obstáculo).
    private void IgnoreAllCurrentBarrels(bool ignore)
    {
        Barrel[] barrels = FindObjectsByType<Barrel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Barrel barrel in barrels)
        {
            IgnoreHazardCollision(barrel.gameObject, ignore);
        }

        Fireball[] fireballs = FindObjectsByType<Fireball>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Fireball fireball in fireballs)
        {
            IgnoreHazardCollision(fireball.gameObject, ignore);
        }
    }

    // Reverte a ignorância de colisão para todos os obstáculos marcados durante a invencibilidade
    // (inclui tanto os pegos no início quanto os que apareceram depois).
    private void RestoreBarrelCollisions()
    {
        foreach (Collider2D hazardCollider in ignoredBarrelColliders)
        {
            if (hazardCollider != null)
            {
                Physics2D.IgnoreCollision(collider, hazardCollider, false);
            }
        }

        ignoredBarrelColliders.Clear();
    }

    // Congela o Mario no ponto do "choque", faz o sprite piscar (efeito clássico de arcade),
    // verifica com o GameManager se ainda restam vidas e, se sim, reposiciona no início com
    // invencibilidade temporária. Se as vidas acabaram, permanece congelado em Game Over.
    private IEnumerator HitStunRoutine()
    {
        isStunned = true;
        movement.Freeze(); // trava a física: sem gravidade/movimento residual durante o congelamento

        IgnoreAllCurrentBarrels(true);

        animator.PauseAnimation();
        animator.ResetHitFrame();

        float elapsed = 0f;
        while (elapsed < hitStunDuration)
        {
            animator.BlinkHitFrame();
            yield return new WaitForSeconds(hitBlinkInterval);
            elapsed += hitBlinkInterval;
        }
        animator.ShowDeathSprite();

        bool canRespawn = GameManager.Instance == null || GameManager.Instance.OnPlayerDied();
        if (!canRespawn)
        {
            // Sem vidas restantes (Game Over): mantém o Mario caído com a auréola até reiniciar
            yield break;
        }

        if (deathPoseDuration > 0f)
        {
            yield return new WaitForSeconds(deathPoseDuration);
        }

        // Retoma a animação normal antes do reset, pra ele já reaparecer com o sprite parado/correndo
        animator.ResumeAnimation();

        movement.ResetToStart();
        isStunned = false;
        movement.Unfreeze();

        // Invencibilidade pós-reset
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
