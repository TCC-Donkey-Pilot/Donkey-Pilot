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
    public float ladderDescendChance = 0.75f; // Probabilidade dos barris descerem por uma escada
    public float ladderDescendSpeed = 1.2f; // velocidade constante de descida pela escada
    public float ladderEntryTolerance = 0.3f; // margem pra considerar que o barril está no topo da escada (não no meio dela)
    private bool descendingLadder;

    [Header("Queda ao sair da borda de uma plataforma")]
    [Range(0f, 1f)]
    public float fallHorizontalDamping = 0.3f; // fração da velocidade horizontal de rolagem mantida ao cair (0 = cai reto pra baixo, 1 = mantém o impulso atual)

    [Header("Tolerância entre instâncias vizinhas de plataforma")]
    public float groundedGraceTime = 0.08f; // tempo de tolerância antes de considerar queda de verdade

    private Collider2D collider; // próprio collider do barril
    private Collider2D currentPlatformCollider; // plataforma em que o barril está apoiado no momento
    private Collider2D ignoredPlatformCollider; // plataforma com colisão temporariamente ignorada durante a descida
    private float ungroundedSince = -1f; // Time.time de quando perdeu contato com o chão (-1 = não está no ar aguardando)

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

        // Se ainda estiver dentro da janela de tolerância desde que perdeu contato com a
        // plataforma, ainda não conta como "caindo de verdade" — só confirma a queda (e mostra
        // a animação de queda) se continuar sem tocar nenhum chão depois desse tempinho.
        // Isso evita o barril "piscar" pra animação de queda a cada emenda entre duas instâncias
        // vizinhas do Platform.prefab (pequenos gaps/desalinhamentos entre colliders manuais).
        if (!falling && ungroundedSince >= 0f && Time.time - ungroundedSince >= groundedGraceTime)
        {
            falling = true;
            ungroundedSince = -1f;

            // Reduz o impulso horizontal herdado da rolagem ao confirmar a queda, pra cair mais
            // na vertical em vez de "voar" pra frente — evita precisar de uma barreira física só
            // pra segurar o barril em cima da plataforma de baixo.
            Vector2 velocity = rigidbody.linearVelocity;
            velocity.x *= fallHorizontalDamping;
            rigidbody.linearVelocity = velocity;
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
            ungroundedSince = -1f; // cancela qualquer contagem de tolerância pendente
            descendingLadder = false; // chegou numa plataforma (seja rolando ou vindo de uma escada): volta a rolar

            // Restaura a colisão com a plataforma anterior, caso tenha sido liberada pra descer uma escada
            if (ignoredPlatformCollider != null)
            {
                Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
                ignoredPlatformCollider = null;
            }

            currentPlatformCollider = collision.gameObject.GetComponent<Collider2D>();

            // Se a plataforma tiver um PlatformRollDirection configurado manualmente (Left/Right),
            // usa isso direto — necessário porque algumas plataformas manuais têm uma pequena
            // rotação só de ajuste visual (pra encaixar no background), que não reflete de forma
            // confiável a direção real de rolagem esperada ali.
            PlatformRollDirection manualDirection = collision.gameObject.GetComponent<PlatformRollDirection>();
            if (manualDirection != null && manualDirection.direction != RollDirectionOverride.Auto)
            {
                rollDirection = manualDirection.direction == RollDirectionOverride.Right ? Vector2.right : Vector2.left;
            }
            else
            {
                // Caso contrário, a direção vem da própria rotação (transform.right) do objeto da
                // plataforma — não depende mais de ter um componente PlatformGrid.cs anexado.
                // Isso importa porque as plataformas passaram a ser instâncias manuais do
                // Platform.prefab (encaixadas nos espaços do novo fundo), sem esse script; usar o
                // GetComponent<PlatformGrid>() como antes fazia isso sempre cair no fallback baseado
                // na normal do contato, que ignora a inclinação de verdade da plataforma e rolava na
                // direção errada (ou simplesmente mantinha a velocidade horizontal de chegada).
                Transform platformTransform = collision.gameObject.transform;
                rollDirection = (platformTransform.right.y < 0f) ? (Vector2)platformTransform.right : (Vector2)(-platformTransform.right);
            }

            // Set velocity directly to prevent runaway acceleration from multiple quick collision bounces
            rigidbody.linearVelocity = rollDirection * moveSpeed;
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            // Não assume queda de verdade ainda — só marca o instante em que perdeu contato.
            // O FixedUpdate confirma a queda (e só aí aplica o amortecimento horizontal e troca
            // pra animação de queda) se, depois de "groundedGraceTime", nenhum OnCollisionEnter2D
            // novo tiver acontecido (ex: a próxima instância de Platform.prefab colada ao lado).
            rollDirection = Vector2.zero;
            if (ungroundedSince < 0f)
            {
                ungroundedSince = Time.time;
            }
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
