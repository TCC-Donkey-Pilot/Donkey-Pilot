using UnityEngine;

public class Barrel : MonoBehaviour
{
    private new Rigidbody2D rigidbody;

    public float moveSpeed = 1f;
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
    public float fallHorizontalDamping = 0.6f; // fração da velocidade horizontal de rolagem mantida ao cair (0 = cai reto pra baixo, 1 = mantém o impulso atual)

    [Header("Detecção de chão (raycast, independente de eventos de colisão)")]
    public float groundCheckDistance = 0.25f; // até onde checar chão abaixo do barril — precisa cobrir os "degraus" de poucos pixels entre plataformas vizinhas sem tratar isso como queda
    [Range(0.1f, 1f)]
    public float groundCheckWidthFactor = 0.7f; // fração da largura do collider usada nos dois pontos de checagem (esquerda/direita)

    private Collider2D collider; // próprio collider do barril
    private Collider2D currentPlatformCollider; // plataforma em que o barril está apoiado no momento
    private Collider2D ignoredPlatformCollider; // plataforma com colisão temporariamente ignorada durante a descida

    private BarrelAnimator animator; // Apresentação: só avisada do estado, nunca lida por esta classe

    private readonly RaycastHit2D[] groundHitBuffer = new RaycastHit2D[8];

    // Barril da cutscene de vitória (VictoryBarrelDrop): rola sempre pro lado forçado, nunca
    // desce escada e não conta como "saiu da tela" (não libera esfera no Arduino).
    private float forcedRollSign; // 0 = normal; 1 = sempre pra direita; -1 = sempre pra esquerda
    public bool IsCutsceneBarrel { get; private set; }

    public void ConfigureForCutscene(bool rollRight)
    {
        IsCutsceneBarrel = true;
        forcedRollSign = rollRight ? 1f : -1f;
        ladderDescendChance = 0f;
    }

    // Cutscene de vitória: o barril bateu no Cano. Para de rolar e de animar; se ainda estiver
    // no ar, termina de cair reto e fica parado na plataforma em que pousar.
    private bool stoppedForCutscene;

    public void StopForCutscene()
    {
        stoppedForCutscene = true;
        descendingLadder = false;
        rollDirection = Vector2.zero;

        if (animator != null)
        {
            animator.enabled = false; // congela no sprite atual
        }

        rigidbody.linearVelocity = new Vector2(0f, Mathf.Min(rigidbody.linearVelocity.y, 0f));
    }

    private void HoldStoppedForCutscene()
    {
        if (rigidbody.bodyType == RigidbodyType2D.Kinematic)
        {
            return; // já está parado na plataforma
        }

        int groundMask = LayerMask.GetMask("Ground");
        Vector2 origin = new Vector2(rigidbody.position.x, collider.bounds.min.y + 0.02f);
        RaycastHit2D hit = CastValidGroundRay(origin, groundCheckDistance, groundMask);

        if (hit.collider != null && rigidbody.linearVelocity.y <= 0f)
        {
            rigidbody.position = new Vector2(rigidbody.position.x, hit.point.y + collider.bounds.extents.y);
            rigidbody.linearVelocity = Vector2.zero;
            rigidbody.bodyType = RigidbodyType2D.Kinematic;
        }
        else
        {
            rigidbody.linearVelocity = new Vector2(0f, rigidbody.linearVelocity.y); // cai reto
        }
    }

    private void Awake()
    {
        rigidbody = GetComponent<Rigidbody2D>();
        collider = GetComponent<Collider2D>();
        animator = GetComponent<BarrelAnimator>();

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

        IgnoreElevatorCollisions();
    }

    private void Start()
    {
        IgnoreElevatorCollisions();
    }

    // O barril não deve interagir com nenhuma peça (plataformas ou motores) de elevadores
    private void IgnoreElevatorCollisions()
    {
        if (collider == null)
        {
            return;
        }

        Elevator[] elevators = FindObjectsByType<Elevator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Elevator elevator in elevators)
        {
            foreach (Collider2D platformCollider in elevator.PlatformColliders)
            {
                if (platformCollider != null)
                {
                    Physics2D.IgnoreCollision(collider, platformCollider, true);
                }
            }

            ElevatorShaft shaft = elevator.GetComponent<ElevatorShaft>();
            if (shaft != null)
            {
                IgnoreShaftColliders(shaft);
            }
        }

        ElevatorShaft[] shafts = FindObjectsByType<ElevatorShaft>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (ElevatorShaft shaft in shafts)
        {
            IgnoreShaftColliders(shaft);
        }
    }

    private void IgnoreShaftColliders(ElevatorShaft shaft)
    {
        foreach (Collider2D motor in shaft.MotorColliders)
        {
            if (motor != null)
            {
                Physics2D.IgnoreCollision(collider, motor, true);
            }
        }
        if (shaft.TopMotorCollider != null)
        {
            Physics2D.IgnoreCollision(collider, shaft.TopMotorCollider, true);
        }
        if (shaft.BottomMotorCollider != null)
        {
            Physics2D.IgnoreCollision(collider, shaft.BottomMotorCollider, true);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (IsElevatorCollider(collision.collider))
        {
            Collider2D otherCol = collision.collider;
            if (otherCol != null && collider != null)
            {
                Physics2D.IgnoreCollision(collider, otherCol, true);
            }
        }
    }

    private void FixedUpdate()
    {
        if (stoppedForCutscene)
        {
            HoldStoppedForCutscene();
            return;
        }

        // A checagem de chão roda sempre, mesmo descendo escada — é o que detecta a hora de
        // pousar na plataforma de baixo e encerrar a descida.
        CheckGrounded();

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

    // Verifica contato com o chão via raycast, em vez de depender de OnCollisionEnter2D/
    // OnCollisionExit2D. Com as plataformas antigas (uma faixa contínua gerada pelo
    // PlatformGrid.cs) os eventos de colisão eram suficientes, mas agora que o chão é composto
    // por dezenas de instâncias separadas do Platform.prefab encostadas manualmente umas nas
    // outras, qualquer micro-espaço ou instante sem contato físico entre duas instâncias vizinhas
    // disparava Exit2D/Enter2D repetidamente — fazendo o barril "piscar" entre rolando e caindo
    // mesmo estando sobre uma superfície contínua. O raycast tolera essa margem
    // (groundCheckDistance) e não depende do timing exato dos eventos de física.
    private void CheckGrounded()
    {
        int groundMask = LayerMask.GetMask("Ground");
        float halfWidth = collider.bounds.extents.x * groundCheckWidthFactor;
        float originY = collider.bounds.min.y + 0.02f; // começa a checagem um pouco dentro do collider

        Vector2 originLeft = new Vector2(rigidbody.position.x - halfWidth, originY);
        Vector2 originRight = new Vector2(rigidbody.position.x + halfWidth, originY);

        RaycastHit2D hitLeft = CastValidGroundRay(originLeft, groundCheckDistance, groundMask);
        RaycastHit2D hitRight = CastValidGroundRay(originRight, groundCheckDistance, groundMask);
        RaycastHit2D hit = hitLeft.collider != null ? hitLeft : hitRight;

        if (hit.collider != null)
        {
            if (falling)
            {
                falling = false;
            }

            // Só recalcula a direção quando realmente troca de plataforma (ou pousa pela
            // primeira vez) — evita reprocessar isso a cada frame enquanto rola numa só instância.
            if (hit.collider != currentPlatformCollider)
            {
                LandOnPlatform(hit.collider);

                // "Encaixa" o barril exatamente em cima da superfície nova. Sem isso, ao descer um
                // pequeno degrau de poucos pixels entre duas instâncias vizinhas de Platform.prefab,
                // o canto do collider do barril podia bater de raspão na quina da próxima plataforma
                // em vez de simplesmente escorregar por cima dela, dando a impressão de travar.
                float halfHeight = collider.bounds.extents.y;
                rigidbody.position = new Vector2(rigidbody.position.x, hit.point.y + halfHeight);
            }
        }
        else if (!falling)
        {
            // Não há chão dentro da distância de tolerância: agora sim é queda de verdade.
            falling = true;
            rollDirection = Vector2.zero;
            currentPlatformCollider = null;

            // Reduz o impulso horizontal herdado da rolagem ao confirmar a queda, pra cair mais
            // na vertical em vez de "voar" pra frente — evita precisar de uma barreira física só
            // pra segurar o barril em cima da plataforma de baixo.
            Vector2 velocity = rigidbody.linearVelocity;
            velocity.x *= fallHorizontalDamping;
            rigidbody.linearVelocity = velocity;
        }
    }

    private RaycastHit2D CastValidGroundRay(Vector2 origin, float distance, int groundMask)
    {
        int count = Physics2D.RaycastNonAlloc(origin, Vector2.down, groundHitBuffer, distance, groundMask);
        RaycastHit2D bestHit = default;
        float minFraction = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D candidate = groundHitBuffer[i];
            Collider2D col = candidate.collider;
            if (col == null || col == collider)
            {
                continue;
            }

            if (IsElevatorCollider(col))
            {
                continue;
            }

            if (candidate.fraction < minFraction)
            {
                minFraction = candidate.fraction;
                bestHit = candidate;
            }
        }

        return bestHit;
    }

    private static bool IsElevatorCollider(Collider2D col)
    {
        if (col == null)
        {
            return false;
        }

        if (col.GetComponent<MovingPlatform>() != null)
        {
            return true;
        }

        if (col.GetComponentInParent<Elevator>() != null || col.GetComponentInParent<ElevatorShaft>() != null)
        {
            return true;
        }

        return false;
    }

    private void LandOnPlatform(Collider2D platformCollider)
    {
        descendingLadder = false; // chegou numa plataforma (seja rolando ou vindo de uma escada): volta a rolar
        animator?.SetDescendingLadder(false); // avisa a Apresentação para voltar a ciclar o rollSprites

        // Restaura a colisão com a plataforma anterior, caso tenha sido liberada pra descer uma escada
        if (ignoredPlatformCollider != null)
        {
            Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
            ignoredPlatformCollider = null;
        }

        currentPlatformCollider = platformCollider;

        // Se a plataforma tiver um PlatformRollDirection configurado manualmente (Left/Right),
        // usa isso direto — necessário porque algumas plataformas manuais têm uma pequena
        // rotação só de ajuste visual (pra encaixar no background), que não reflete de forma
        // confiável a direção real de rolagem esperada ali.
        PlatformRollDirection manualDirection = platformCollider.GetComponent<PlatformRollDirection>();
        if (manualDirection != null && manualDirection.direction != RollDirectionOverride.Auto)
        {
            rollDirection = manualDirection.direction == RollDirectionOverride.Right ? Vector2.right : Vector2.left;
        }
        else
        {
            // Caso contrário, a direção vem da própria rotação (transform.right) do objeto da
            // plataforma — não depende mais de ter um componente PlatformGrid.cs anexado.
            Transform platformTransform = platformCollider.transform;
            rollDirection = (platformTransform.right.y < 0f) ? (Vector2)platformTransform.right : (Vector2)(-platformTransform.right);
        }

        // Barril da cutscene: mantém a inclinação da plataforma, mas sempre pro lado forçado
        if (forcedRollSign != 0f && Mathf.Sign(rollDirection.x) != forcedRollSign)
        {
            rollDirection = -rollDirection;
        }

        rigidbody.linearVelocity = rollDirection * moveSpeed;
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
        animator?.SetDescendingLadder(true); // avisa a Apresentação para ciclar os ladderSprites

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
}
