using UnityEngine;

public class Barrel : MonoBehaviour
{
    private new Rigidbody2D rigidbody;
    private SpriteRenderer spriteRenderer;

    public float moveSpeed = 1f;
    public Sprite[] rollSprites;
    public Sprite[] fallingSprites;
    private int spriteIndex;
    private int fallingSpriteIndex;
    private bool falling = true; // Começa caindo ao spawnar
    private Vector2 rollDirection = Vector2.zero; // Direção de rolamento calculada

    [Header("Descida aleatória por escadas (estilo arcade clássico)")]
    [Range(0f, 1f)]
    public float ladderDescendChance = 0.35f; // chance de descer a escada em vez de continuar rolando
    public float ladderDescendSpeed = 1.2f; // velocidade constante de descida pela escada
    public float ladderEntryTolerance = 0.3f; // margem pra considerar que o barril está no topo da escada (não no meio dela)
    private bool descendingLadder;

    private Collider2D collider; // próprio collider do barril
    private Collider2D currentPlatformCollider; // plataforma em que o barril está apoiado no momento
    private Collider2D ignoredPlatformCollider; // plataforma com colisão temporariamente ignorada durante a descida

    private void Awake()
    {
        rigidbody = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        collider = GetComponent<Collider2D>();

        // Cria um material de física sem atrito para deslizar suavemente com rotação Z travada
        PhysicsMaterial2D frictionlessMaterial = new PhysicsMaterial2D("FrictionlessBarrel")
        {
            friction = 0f,
            bounciness = 0f
        };

        if (collider != null)
        {
            collider.sharedMaterial = frictionlessMaterial;
        }
    }

    private void OnEnable()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }

    private void FixedUpdate()
    {
        if (descendingLadder)
        {
            // Mantém velocidade de descida constante, sem deixar a gravidade acelerar o barril
            rigidbody.linearVelocity = Vector2.down * ladderDescendSpeed;
            return;
        }

        // Se não estiver caindo e tiver uma direção definida, força a velocidade constante ao longo da rampa
        if (!falling && rollDirection != Vector2.zero)
        {
            rigidbody.linearVelocity = rollDirection * moveSpeed;
        }
    }

    // Enquanto está rolando numa plataforma, cada escada que o barril cruza tem uma chance
    // aleatória de ser escolhida pra descer, em vez de continuar rolando reto — igual ao
    // comportamento clássico do Donkey Kong original.
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (falling || descendingLadder)
        {
            return; // só considera escadas enquanto está estável, rolando numa plataforma
        }

        if (other.gameObject.layer != LayerMask.NameToLayer("Ladder"))
        {
            return;
        }

        // Só é uma entrada válida se o barril estiver tocando bem no TOPO do colisor da escada.
        // Algumas escadas atravessam fisicamente uma plataforma no meio do caminho (conectando
        // outros dois níveis) sem ter uma abertura de verdade ali — nesse caso o barril encosta
        // no meio/fundo do colisor, bem abaixo do topo, e essa escada deve ser ignorada.
        //
        // Importante: comparamos com a BASE do colisor do barril (ponto de contato real com a
        // plataforma), não com o centro (rigidbody.position) — senão o raio do barril entra como
        // um erro sistemático na conta, e a escada precisaria ficar deslocada pra cima da
        // plataforma pra compensar, o que fica visualmente errado.
        float ladderTopY = other.bounds.max.y;
        float barrelBottomY = collider.bounds.min.y;
        if (Mathf.Abs(ladderTopY - barrelBottomY) > ladderEntryTolerance)
        {
            return;
        }

        if (Random.value <= ladderDescendChance)
        {
            StartDescendingLadder(other);
        }
    }

    private void StartDescendingLadder(Collider2D ladderCollider)
    {
        descendingLadder = true;
        rollDirection = Vector2.zero;

        // Libera a colisão com a plataforma em que está apoiado agora: como ela usa
        // PlatformEffector2D (sólida só por cima), a física empurraria o barril de volta
        // pra cima a cada frame e ele nunca conseguiria atravessar pra baixo.
        if (currentPlatformCollider != null)
        {
            Physics2D.IgnoreCollision(collider, currentPlatformCollider, true);
            ignoredPlatformCollider = currentPlatformCollider;
        }

        // Centraliza o barril no eixo X da escada antes de começar a descer
        float ladderX = ladderCollider.bounds.center.x;
        rigidbody.position = new Vector2(ladderX, rigidbody.position.y);

        rigidbody.linearVelocity = Vector2.down * ladderDescendSpeed;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            falling = false;
            descendingLadder = false; // chegou numa plataforma (seja rolando ou vindo de uma escada): volta a rolar

            // Restaura a colisão com a plataforma anterior, caso tenha sido liberada pra descer uma escada
            if (ignoredPlatformCollider != null)
            {
                Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
                ignoredPlatformCollider = null;
            }

            currentPlatformCollider = collision.gameObject.GetComponent<Collider2D>();

            float directionSign = 1f;

            PlatformGrid platform = collision.gameObject.GetComponent<PlatformGrid>();
            if (platform != null)
            {
                // Downhill direction is the direction along the platform's surface where world Y decreases
                rollDirection = (platform.transform.right.y < 0f) ? (Vector2)platform.transform.right : (Vector2)(-platform.transform.right);
            }
            else
            {
                // Fallback for non-PlatformGrid ground
                Vector2 normal = collision.GetContact(0).normal;
                if (normal.x < -0.01f)
                {
                    directionSign = -1f; // Slanted down-left: roll left
                }
                else if (normal.x > 0.01f)
                {
                    directionSign = 1f;  // Slanted down-right: roll right
                }
                else
                {
                    // Flat surface: maintain current horizontal roll direction, default to right
                    directionSign = rigidbody.linearVelocity.x >= 0f ? 1f : -1f;
                }

                rollDirection = new Vector2(normal.y * directionSign, -normal.x * directionSign);
            }

            // Set velocity directly to prevent runaway acceleration from multiple quick collision bounces
            rigidbody.linearVelocity = rollDirection * moveSpeed;
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            falling = true;
            rollDirection = Vector2.zero; // Limpa a direção ao cair
        }
    }

    private void AnimateSprite()
    {
        if (falling || descendingLadder)
        {
            fallingSpriteIndex++;
            if (fallingSpriteIndex >= fallingSprites.Length)
            {
                fallingSpriteIndex = 0;
            }
            spriteRenderer.sprite = fallingSprites[fallingSpriteIndex];
        }
        else
        {
            spriteIndex++;
            if (spriteIndex >= rollSprites.Length)
            {
                spriteIndex = 0;
            }
            spriteRenderer.sprite = rollSprites[spriteIndex];
        }
    }
}
