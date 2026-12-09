using System.Collections.Generic;
using UnityEngine;

// Camada de Lógica de Jogo: gerencia a física, tomada de decisão e movimentação
// autônoma do foguinho (Fireball).
// - Patrulha as plataformas horizontalmente com velocidade aumentada.
// - NÃO cai para fora do mapa nas beiradas: detecta o fim da plataforma e inverte o sentido.
// - Mudanças aleatórias de direção frequentes (alta imprevisibilidade).
// - Sobe e desce escadas sem travar no topo ou na base (com watchdog anti-travamento).
// - Atravessa barris e outros foguinhos livremente.
// - Direção inicial configurável (padrão: Left).
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Fireball : MonoBehaviour
{
    public enum InitialDirection { Left, Right, Random }

    private Rigidbody2D rb;
    private Collider2D col;
    private FireballAnimator animator;

    [Header("Movimentação Horizontal")]
    public float moveSpeed = 2.4f; // Velocidade aumentada conforme solicitado
    public InitialDirection initialDirection = InitialDirection.Left;
    private int directionX = -1; // -1 = esquerda, 1 = direita

    [Header("Detecção de Borda (Não cair pra fora do mapa)")]
    public float edgeCheckDistance = 0.3f; // Distância à frente para checar se há chão
    public float edgeTurnCooldown = 0.35f;  // Intervalo mínimo entre inversões por beirada
    private float nextEdgeTurnTime;

    [Header("Imprevisibilidade / Mudança Aleatória de Direção")]
    public float minChangeDirectionInterval = 1.5f; // Intervalos menores = mais imprevisível
    public float maxChangeDirectionInterval = 4.0f;
    [Range(0f, 1f)]
    public float randomTurnChance = 0.65f; // Maior chance de virar espontaneamente
    private float nextDirectionChangeTime;

    [Header("Interação com Escadas")]
    [Range(0f, 1f)]
    public float ladderDecisionChance = 0.6f;
    public float ladderClimbSpeed = 1.5f;
    public float ladderEntryTolerance = 0.4f;
    public float ladderCooldownAfterExit = 1.5f;
    private float nextLadderAllowedTime;

    private bool isClimbing;
    private int climbDirection = 1; // 1 = subindo, -1 = descendo
    private Collider2D currentLadderCollider;
    private float climbStartTime;
    private float climbStuckTimer;
    private readonly List<Collider2D> tempIgnoredPlatforms = new List<Collider2D>();

    [Header("Detecção de Solo")]
    public float groundCheckDistance = 0.25f;
    public float groundCheckWidthFactor = 0.7f;
    private bool isGrounded;
    private Collider2D currentPlatformCollider;
    private Collider2D startClimbPlatformCollider;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        animator = GetComponent<FireballAnimator>();

        // Material sem atrito para deslizar perfeitamente pelas plataformas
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

        ScheduleNextDirectionChange();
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

        // Ignora outros foguinhos para não colidirem/travarem entre si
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

        // Inversão aleatória espontânea de direção para aumentar imprevisibilidade
        if (isGrounded && Time.time >= nextDirectionChangeTime)
        {
            if (Random.value < randomTurnChance)
            {
                ReverseDirection();
            }
            ScheduleNextDirectionChange();
        }
    }

    private void FixedUpdate()
    {
        CheckGrounded();

        if (isClimbing)
        {
            rb.linearVelocity = new Vector2(0f, climbDirection * ladderClimbSpeed);
            UpdateClimbingPlatformCollisions();
            CheckClimbWatchdog();
            return;
        }

        // Checagem de beirada: se estiver perto de cair para fora do mapa, inverte o sentido
        CheckPlatformEdge();

        // Movimento horizontal constante no chão
        if (isGrounded)
        {
            rb.linearVelocity = new Vector2(directionX * moveSpeed, rb.linearVelocity.y);
        }
    }

    private void ScheduleNextDirectionChange()
    {
        nextDirectionChangeTime = Time.time + Random.Range(minChangeDirectionInterval, maxChangeDirectionInterval);
    }

    // Detecção de solo via Raycast duplo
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

        isGrounded = hit.collider != null;
        if (hit.collider != null)
        {
            currentPlatformCollider = hit.collider;
        }
    }

    // Garante que o foguinho não caia para fora do mapa: ao se aproximar da ponta sem chão, inverte
    private void CheckPlatformEdge()
    {
        if (!isGrounded || Time.time < nextEdgeTurnTime) return;

        int groundMask = LayerMask.GetMask("Ground");
        float bottomY = col.bounds.min.y + 0.02f;
        Vector2 forwardOrigin = new Vector2(rb.position.x + (directionX * edgeCheckDistance), bottomY);

        // Lança raio para baixo na direção em que está andando
        RaycastHit2D edgeHit = Physics2D.Raycast(forwardOrigin, Vector2.down, groundCheckDistance * 2.5f, groundMask);

        if (edgeHit.collider == null)
        {
            // Fim da plataforma detectado: inverte para não cair para fora do mapa
            ReverseDirection();
            nextEdgeTurnTime = Time.time + edgeTurnCooldown;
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
        // Ignora colisões com barris e outros foguinhos (atravessam livremente)
        if (collision.gameObject.GetComponent<Barrel>() != null || collision.gameObject.GetComponent<Fireball>() != null)
        {
            Physics2D.IgnoreCollision(col, collision.collider, true);
            return;
        }

        // Se bater lateralmente numa parede ou barreira sólida, inverte de sentido
        if (!isClimbing && collision.contactCount > 0)
        {
            Vector2 normal = collision.contacts[0].normal;
            if (Mathf.Abs(normal.x) > 0.6f && Time.time >= nextEdgeTurnTime)
            {
                ReverseDirection();
                nextEdgeTurnTime = Time.time + edgeTurnCooldown;
            }
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isClimbing || Time.time < nextLadderAllowedTime) return;

        // Escada quebrada: o foguinho não interage com ela (só os barris descem por ela).
        if (other.gameObject.layer == LayerMask.NameToLayer("Ladder") && other.GetComponent<BrokenLadder>() == null)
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
            // Está no meio -> escolhe aleatoriamente
            int chosenDir = Random.value > 0.5f ? 1 : -1;
            StartClimbing(ladderCollider, chosenDir);
        }
    }

    private void StartClimbing(Collider2D ladderCollider, int dir)
    {
        isClimbing = true;
        climbDirection = dir;
        currentLadderCollider = ladderCollider;
        startClimbPlatformCollider = currentPlatformCollider;
        climbStartTime = Time.time;
        climbStuckTimer = 0f;

        // Centraliza exatamente no meio da escada
        rb.position = new Vector2(ladderCollider.bounds.center.x, rb.position.y);
        rb.linearVelocity = Vector2.zero;

        // Ao descer, ignora as plataformas próximas ao topo para permitir atravessar o chão
        if (climbDirection < 0)
        {
            IgnoreNearbyPlatforms(0.9f);
        }

        animator?.SetClimbing(true);
    }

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
        // Se estiver subindo, ignora plataformas acima para não bater a cabeça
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

    // Watchdog anti-travamento: se ficar preso sem conseguir descer/subir, força a saída da escada
    private void CheckClimbWatchdog()
    {
        // Se o foguinho estiver com velocidade muito baixa na escada (travado em quina)
        if (Mathf.Abs(rb.linearVelocity.y) < 0.1f)
        {
            climbStuckTimer += Time.fixedDeltaTime;
            if (climbStuckTimer > 0.4f)
            {
                FinishClimbing();
                return;
            }
        }
        else
        {
            climbStuckTimer = 0f;
        }

        // Tempo limite máximo de permanência na escada (segurança absoluta)
        if (Time.time - climbStartTime > 3.0f)
        {
            FinishClimbing();
        }
    }

    private void CheckLadderExit()
    {
        if (!isClimbing || currentLadderCollider == null) return;

        float myFeetY = col.bounds.min.y;
        float ladderTopY = currentLadderCollider.bounds.max.y;
        float ladderBottomY = currentLadderCollider.bounds.min.y;

        // Chegou ao topo subindo
        if (climbDirection > 0 && myFeetY >= ladderTopY - 0.1f)
        {
            FinishClimbing();
            return;
        }

        // Descendo: chegou à base da escada OU pousou em uma plataforma inferior
        if (climbDirection < 0)
        {
            bool reachedBottomByCoord = myFeetY <= ladderBottomY + 0.15f;
            bool landedOnNewGround = (Time.time - climbStartTime > 0.3f) && isGrounded && currentPlatformCollider != null && currentPlatformCollider != startClimbPlatformCollider;

            if (reachedBottomByCoord || landedOnNewGround)
            {
                FinishClimbing();
                return;
            }
        }
    }

    private void FinishClimbing()
    {
        isClimbing = false;
        rb.linearVelocity = Vector2.zero;

        // Restaura colisão com todas as plataformas que tinham sido ignoradas
        foreach (Collider2D plat in tempIgnoredPlatforms)
        {
            if (plat != null)
            {
                Physics2D.IgnoreCollision(col, plat, false);
            }
        }
        tempIgnoredPlatforms.Clear();

        // Restaura colisões com o chão ao redor
        int groundMask = LayerMask.GetMask("Ground");
        Collider2D[] allPlatforms = Physics2D.OverlapCircleAll(transform.position, 2f, groundMask);
        foreach (Collider2D plat in allPlatforms)
        {
            Physics2D.IgnoreCollision(col, plat, false);
        }

        // Sorteia nova direção de caminhada ao sair da escada
        directionX = Random.value > 0.5f ? 1 : -1;
        animator?.SetDirection(directionX);
        animator?.SetClimbing(false);

        nextLadderAllowedTime = Time.time + ladderCooldownAfterExit;
        nextEdgeTurnTime = Time.time + edgeTurnCooldown;
        ScheduleNextDirectionChange();
    }
}
