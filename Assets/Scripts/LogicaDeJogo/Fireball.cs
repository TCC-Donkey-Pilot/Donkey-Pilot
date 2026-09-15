using System.Collections.Generic;
using UnityEngine;

// Camada de Lógica de Jogo: gerencia a física, tomada de decisão e movimentação
// autônoma do foguinho (Fireball).
// - Patrulha as plataformas horizontalmente.
// - Cai pelas beiradas da plataforma de forma natural (como os barris) até o andar inferior.
// - Inverte o sentido ao bater em paredes ou obstáculos sólidos.
// - Sobe e desce escadas de forma probabilística e fluida, sem travar no topo.
// - Ignora colisões físicas com barris e com outros foguinhos (atravessam uns aos outros).
// - Direção inicial configurável (Left, Right ou Random).
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Fireball : MonoBehaviour
{
    public enum InitialDirection { Left, Right, Random }

    private Rigidbody2D rb;
    private Collider2D col;
    private FireballAnimator animator;

    [Header("Movimentação Horizontal")]
    public float moveSpeed = 1.6f;
    public InitialDirection initialDirection = InitialDirection.Left;
    private int directionX = -1; // -1 = esquerda, 1 = direita

    [Header("Queda pelas beiradas (estilo clássico arcade)")]
    [Range(0f, 1f)]
    public float fallHorizontalDamping = 0.5f; // impulso horizontal mantido durante a queda
    private bool falling;

    [Header("Mudança Aleatória de Direção")]
    public float minChangeDirectionInterval = 4f;
    public float maxChangeDirectionInterval = 8f;
    private float nextDirectionChangeTime;

    [Header("Interação com Escadas")]
    [Range(0f, 1f)]
    public float ladderDecisionChance = 0.6f;
    public float ladderClimbSpeed = 1.2f;
    public float ladderEntryTolerance = 0.4f;
    public float ladderCooldownAfterExit = 1.5f; // Evita reentrar imediatamente na mesma escada
    private float nextLadderAllowedTime;

    private bool isClimbing;
    private int climbDirection = 1; // 1 = subindo, -1 = descendo
    private Collider2D currentLadderCollider;
    private readonly List<Collider2D> tempIgnoredPlatforms = new List<Collider2D>();

    [Header("Detecção de Solo")]
    public float groundCheckDistance = 0.25f;
    public float groundCheckWidthFactor = 0.7f;
    private bool isGrounded;
    private Collider2D currentPlatformCollider;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        animator = GetComponent<FireballAnimator>();

        // Material sem atrito para deslizar suavemente pelas plataformas
        PhysicsMaterial2D frictionless = new PhysicsMaterial2D("FrictionlessFireball")
        {
            friction = 0f,
            bounciness = 0f
        };
        col.sharedMaterial = frictionless;

        // Configuração da direção inicial
        if (initialDirection == InitialDirection.Left)
        {
            directionX = -1;
        }
        else if (initialDirection == InitialDirection.Right)
        {
            directionX = 1;
        }
        else
        {
            directionX = Random.value > 0.5f ? 1 : -1;
        }

        nextDirectionChangeTime = Time.time + Random.Range(minChangeDirectionInterval, maxChangeDirectionInterval);
    }

    private void Start()
    {
        animator?.SetDirection(directionX);
        IgnoreHazardsAndOtherFireballs();
    }

    private void IgnoreHazardsAndOtherFireballs()
    {
        // Ignora barris
        Barrel[] barrels = FindObjectsByType<Barrel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Barrel barrel in barrels)
        {
            Collider2D barrelCol = barrel.GetComponent<Collider2D>();
            if (barrelCol != null && col != null)
            {
                Physics2D.IgnoreCollision(col, barrelCol, true);
            }
        }

        // Ignora outros foguinhos para não colidirem entre si
        Fireball[] fireballs = FindObjectsByType<Fireball>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Fireball fb in fireballs)
        {
            if (fb != this)
            {
                Collider2D fbCol = fb.GetComponent<Collider2D>();
                if (fbCol != null && col != null)
                {
                    Physics2D.IgnoreCollision(col, fbCol, true);
                }
            }
        }
    }

    private void Update()
    {
        if (isClimbing)
        {
            CheckLadderExit();
            return;
        }

        // Inversão aleatória espontânea de direção enquanto caminha normalmente
        if (!falling && isGrounded && Time.time >= nextDirectionChangeTime)
        {
            if (Random.value < 0.4f)
            {
                ReverseDirection();
            }
            nextDirectionChangeTime = Time.time + Random.Range(minChangeDirectionInterval, maxChangeDirectionInterval);
        }
    }

    private void FixedUpdate()
    {
        CheckGrounded();

        if (isClimbing)
        {
            rb.linearVelocity = new Vector2(0f, climbDirection * ladderClimbSpeed);
            UpdateClimbingPlatformCollisions();
            return;
        }

        // Se estiver no chão e não caindo, aplica velocidade horizontal
        if (isGrounded && !falling)
        {
            rb.linearVelocity = new Vector2(directionX * moveSpeed, rb.linearVelocity.y);
        }
    }

    // Detecção de chão via Raycast duplo (robusto para tolerar quinas e degraus de pixel)
    private void CheckGrounded()
    {
        int groundMask = LayerMask.GetMask("Ground");
        float halfWidth = col.bounds.extents.x * groundCheckWidthFactor;
        float originY = col.bounds.min.y + 0.02f;

        Vector2 originLeft = new Vector2(rb.position.x - halfWidth, originY);
        Vector2 originRight = new Vector2(rb.position.x + halfWidth, originY);

        RaycastHit2D hitLeft = Physics2D.Raycast(originLeft, Vector2.down, groundCheckDistance, groundMask);
        RaycastHit2D hitRight = Physics2D.Raycast(originRight, Vector2.down, groundCheckDistance, groundMask);
        RaycastHit2D hit = hitLeft.collider != null ? hitLeft : hitRight;

        if (hit.collider != null)
        {
            isGrounded = true;
            currentPlatformCollider = hit.collider;

            if (falling)
            {
                // Pousou na plataforma de baixo após cair pela beirada
                falling = false;
            }
        }
        else
        {
            isGrounded = false;

            // Se não está escalando e não há chão, entra no estado de queda
            if (!falling && !isClimbing)
            {
                falling = true;
                currentPlatformCollider = null;

                // Amortece o impulso horizontal para cair mais verticalmente
                Vector2 vel = rb.linearVelocity;
                vel.x *= fallHorizontalDamping;
                rb.linearVelocity = vel;
            }
        }
    }

    public void SetDirection(int dir)
    {
        directionX = dir > 0 ? 1 : -1;
        animator?.SetDirection(directionX);
    }

    private void ReverseDirection()
    {
        directionX *= -1;
        animator?.SetDirection(directionX);
        rb.linearVelocity = new Vector2(directionX * moveSpeed, rb.linearVelocity.y);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // Ignora barris e outros foguinhos
        if (collision.gameObject.GetComponent<Barrel>() != null || collision.gameObject.GetComponent<Fireball>() != null)
        {
            Physics2D.IgnoreCollision(col, collision.collider, true);
            return;
        }

        // Se bater lateralmente numa parede ou barreira sólida, inverte de sentido
        if (!isClimbing && collision.contactCount > 0)
        {
            Vector2 normal = collision.contacts[0].normal;
            if (Mathf.Abs(normal.x) > 0.6f)
            {
                ReverseDirection();
            }
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isClimbing || falling || Time.time < nextLadderAllowedTime) return;

        if (other.gameObject.layer == LayerMask.NameToLayer("Ladder"))
        {
            float ladderX = other.bounds.center.x;
            if (Mathf.Abs(rb.position.x - ladderX) < 0.35f)
            {
                if (Random.value <= ladderDecisionChance)
                {
                    TryStartClimbing(other);
                }
                else
                {
                    nextLadderAllowedTime = Time.time + 0.8f;
                }
            }
        }
    }

    private void TryStartClimbing(Collider2D ladderCollider)
    {
        float ladderTopY = ladderCollider.bounds.max.y;
        float ladderBottomY = ladderCollider.bounds.min.y;
        float myFeetY = col.bounds.min.y;

        bool nearTop = Mathf.Abs(myFeetY - ladderTopY) <= ladderEntryTolerance;
        bool nearBottom = Mathf.Abs(myFeetY - ladderBottomY) <= ladderEntryTolerance;
        bool isInside = myFeetY > ladderBottomY && myFeetY < ladderTopY;

        if (nearTop)
        {
            // Está no topo da escada -> desce
            StartClimbing(ladderCollider, -1);
        }
        else if (nearBottom)
        {
            // Está na base da escada -> sobe
            StartClimbing(ladderCollider, 1);
        }
        else if (isInside)
        {
            // Está no meio da escada -> sorteia direção
            int chosenDir = Random.value > 0.5f ? 1 : -1;
            StartClimbing(ladderCollider, chosenDir);
        }
    }

    private void StartClimbing(Collider2D ladderCollider, int dir)
    {
        isClimbing = true;
        falling = false;
        climbDirection = dir;
        currentLadderCollider = ladderCollider;

        // Centraliza perfeitamente no meio da escada
        rb.position = new Vector2(ladderCollider.bounds.center.x, rb.position.y);
        rb.linearVelocity = Vector2.zero;

        // Ao descer, ignora colisão de TODAS as plataformas próximas para não travar nas quinas
        if (climbDirection < 0)
        {
            IgnoreNearbyPlatforms(0.8f);
        }

        animator?.SetClimbing(true);
    }

    // Ignora temporariamente plataformas próximas durante a escalada/descida
    private void IgnoreNearbyPlatforms(float radius)
    {
        int groundMask = LayerMask.GetMask("Ground");
        Collider2D[] platforms = Physics2D.OverlapCircleAll(transform.position, radius, groundMask);

        foreach (Collider2D plat in platforms)
        {
            Physics2D.IgnoreCollision(col, plat, true);
            if (!tempIgnoredPlatforms.Contains(plat))
            {
                tempIgnoredPlatforms.Add(plat);
            }
        }
    }

    private void UpdateClimbingPlatformCollisions()
    {
        // Se estiver subindo, ignora plataformas logo acima para conseguir atravessar
        if (climbDirection > 0)
        {
            int groundMask = LayerMask.GetMask("Ground");
            Vector2 checkCenter = (Vector2)transform.position + new Vector2(0f, 0.4f);
            Collider2D[] hitPlatforms = Physics2D.OverlapCircleAll(checkCenter, 0.5f, groundMask);

            foreach (Collider2D plat in hitPlatforms)
            {
                Physics2D.IgnoreCollision(col, plat, true);
                if (!tempIgnoredPlatforms.Contains(plat))
                {
                    tempIgnoredPlatforms.Add(plat);
                }
            }
        }
    }

    private void CheckLadderExit()
    {
        if (!isClimbing || currentLadderCollider == null) return;

        float myFeetY = col.bounds.min.y;
        float ladderTopY = currentLadderCollider.bounds.max.y;
        float ladderBottomY = currentLadderCollider.bounds.min.y;

        // Chegou ao topo da escada subindo
        if (climbDirection > 0 && myFeetY >= ladderTopY - 0.05f)
        {
            FinishClimbing();
        }
        // Chegou à base da escada descendo
        else if (climbDirection < 0 && myFeetY <= ladderBottomY + 0.05f)
        {
            FinishClimbing();
        }
    }

    private void FinishClimbing()
    {
        isClimbing = false;
        rb.linearVelocity = Vector2.zero;

        // Restaura a colisão com todas as plataformas que foram ignoradas
        foreach (Collider2D plat in tempIgnoredPlatforms)
        {
            if (plat != null)
            {
                Physics2D.IgnoreCollision(col, plat, false);
            }
        }
        tempIgnoredPlatforms.Clear();

        // Sorteia nova direção de caminhada ao sair da escada
        directionX = Random.value > 0.5f ? 1 : -1;
        animator?.SetDirection(directionX);
        animator?.SetClimbing(false);

        nextLadderAllowedTime = Time.time + ladderCooldownAfterExit;
        nextDirectionChangeTime = Time.time + Random.Range(minChangeDirectionInterval, maxChangeDirectionInterval);
    }
}
