using System.Collections.Generic;
using UnityEngine;

public class Player : MonoBehaviour
{
    private new Rigidbody2D rigidbody;
    private new Collider2D collider;
    private PlayerInput input; // Camada de Entrada — todo Input.* do jogador vem daqui, nunca direto
    private PlayerAnimator animator; // Camada de Apresentação — quem decide o sprite é ele, Player.cs só informa o estado

    private Collider2D[] results;
    private Vector2 direction;

    public float moveSpeed = 1f;
    public float jumpStrength = 1f;

    [Header("Detecção de escada")]
    public float ladderProbeExtension = 0.25f; // margem extra abaixo dos pés pra detectar escadas cujo topo fica no nível da plataforma
    public float ladderMaxHorizontalDistance = 0.18f; // distância horizontal máxima do centro da escada (~3px para cada lado) para engatar na escada

    [Header("Plataformas 'só por cima' (via código — não depende do Platform Effector 2D)")]
    public float oneWayProbeExtraHeight = 1.2f; // até onde acima do Mario a checagem alcança, pra já ignorar a colisão com a próxima plataforma antes dele encostar nela
    private readonly Collider2D[] oneWayResults = new Collider2D[16];
    private readonly HashSet<Collider2D> ignoredPlatforms = new HashSet<Collider2D>();

    [Header("Degraus pequenos (plataformas em 'escada' formadas por vários prefabs)")]
    public float maxStepHeight = 0.1875f; // ~3px: degrau subido suavemente em vez de travar o avanço
    public float stepProbeMargin = 0.015f; // pequena margem extra alem do quanto o Mario vai andar nesse passo de física

    private bool grounded;
    private bool nearLadder;
    private bool climbing;
    private Collider2D currentLadderCollider;

    // Congelamento de movimento: quem decide QUANDO congelar é o PlayerHealth (Lógica de
    // Jogo) — o Player só sabe travar/destravar a própria física quando mandado, sem saber
    // o motivo (choque com barril, ou qualquer outra coisa que precise disso no futuro).
    public bool IsFrozen { get; private set; }

    // Camada de Apresentação (AudioManager) assina este evento pra tocar o SFX de pulo —
    // o Player não sabe que existe som, só avisa que o pulo aconteceu.
    public event System.Action OnJumped;

    // Lido pelo Elevator.cs pra saber se o Mario está apoiado em algo (e, portanto, sem pra
    // onde fugir) quando uma plataforma desce em cima dele.
    public bool IsGrounded => grounded;

    // Lido pela Camada de Apresentação (AudioManager) pra tocar passos e escada no ritmo.
    public bool IsClimbing => climbing;
    public float HorizontalVelocity => direction.x;

    // Lido pelo Elevator.cs pra saber a velocidade vertical atual do Tico (evitando puxá-lo
    // pro topo da plataforma enquanto ele ainda sobe mais rápido do que o elevador).
    public float VerticalVelocity => direction.y;

    // Lido pelo Elevator.cs: o Mario só é esmagado se estiver em pé em cima de um motor do
    // elevador. Confere os dois pés, pra valer mesmo com só metade dele em cima do motor.
    public bool IsStandingOn(Collider2D ground)
    {
        return grounded && ground != null && (groundColliderLeft == ground || groundColliderRight == ground);
    }

    private Vector3 startPosition; // posição inicial do Mario, usada para resetar ao colidir com um barril
    private Vector3 startRotation; // rotação inicial (lado pra onde o Mario está virado), idem

    private Collider2D currentPlatformCollider; // plataforma em que o Mario está apoiado no momento (detectada pelo raycast de chão)
    private MovingPlatform currentMovingPlatform; // preenchido quando a plataforma em que ele está apoiado se move (ex: elevador)
    private Collider2D groundColliderLeft;  // o que o raycast do pé esquerdo encontrou (ou null)
    private Collider2D groundColliderRight; // o que o raycast do pé direito encontrou (ou null)

    private void Awake()
    {
        rigidbody = GetComponent<Rigidbody2D>();
        collider = GetComponent<Collider2D>();
        input = GetComponent<PlayerInput>();
        animator = GetComponent<PlayerAnimator>();
        results = new Collider2D[8];

        if (input == null)
        {
            Debug.LogWarning($"{name}: nenhum PlayerInput encontrado — adicione esse componente no mesmo GameObject.");
        }

        if (animator == null)
        {
            Debug.LogWarning($"{name}: nenhum PlayerAnimator encontrado — adicione esse componente no mesmo GameObject.");
        }

        startPosition = transform.position;
        startRotation = transform.eulerAngles; // respeita o lado pra onde o Mario foi virado na cena
        SnapStartPositionToGround();
        animator?.SetState(false, true, 0f, 0f);
    }

    // Garante que a posição inicial já comece 100% encostada na viga de baixo, evitando uma
    // micro-queda de 1–2px ao destravar no primeiro barril (que fazia piscar o sprite de pulo/passo).
    private void SnapStartPositionToGround()
    {
        if (collider == null)
        {
            return;
        }

        float bottomY = collider.bounds.min.y;
        Vector2 origin = new Vector2(transform.position.x, bottomY + 0.05f);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, 0.5f, LayerMask.GetMask("Ground"));
        if (hit.collider != null && hit.distance > 0.001f)
        {
            PlaceFeetAt(hit.point.y);
            startPosition = transform.position;
        }
    }

    private void CheckCollision()
    {
        nearLadder = false;
        currentLadderCollider = null;

        float rayLength = 0.1f;
        float halfWidth = collider.bounds.extents.x * 0.96f;
        float bottomY = collider.bounds.min.y; // bottom of Mario's capsule collider

        // Start rays slightly inside the collider to prevent losing contact on slopes and platform edges
        Vector2 originLeft = new Vector2(transform.position.x - halfWidth, bottomY + 0.05f);
        Vector2 originCenter = new Vector2(transform.position.x, bottomY + 0.05f);
        Vector2 originRight = new Vector2(transform.position.x + halfWidth, bottomY + 0.05f);

        int groundMask = LayerMask.GetMask("Ground");
        RaycastHit2D hitLeft = Physics2D.Raycast(originLeft, Vector2.down, rayLength, groundMask);
        RaycastHit2D hitCenter = Physics2D.Raycast(originCenter, Vector2.down, rayLength, groundMask);
        RaycastHit2D hitRight = Physics2D.Raycast(originRight, Vector2.down, rayLength, groundMask);

        groundColliderLeft = hitLeft.collider != null ? hitLeft.collider : hitCenter.collider;
        groundColliderRight = hitRight.collider != null ? hitRight.collider : hitCenter.collider;
        grounded = hitLeft.collider != null || hitCenter.collider != null || hitRight.collider != null;
        currentPlatformCollider = hitCenter.collider != null
            ? hitCenter.collider
            : (hitLeft.collider != null ? hitLeft.collider : hitRight.collider);
        currentMovingPlatform = currentPlatformCollider != null ? currentPlatformCollider.GetComponent<MovingPlatform>() : null;

        // Check for ladder using OverlapBox.
        // A caixa se estende abaixo dos pés para detectar escadas cujo topo fica no nível da
        // plataforma (ou ligeiramente embutido na viga), permitindo iniciar a descida sem exigir
        // posicionamento pixel-perfect.
        float probeDown = Mathf.Max(ladderProbeExtension, 0.25f);
        Vector2 size = collider.bounds.size;
        size.y += probeDown;
        size.x *= 0.8f;
        Vector2 probeCenter = (Vector2)transform.position - new Vector2(0f, probeDown / 2f);
        int ladderMask = LayerMask.GetMask("Ladder");
        int amount = Physics2D.OverlapBoxNonAlloc(probeCenter, size, 0f, results, ladderMask);

        float feetY = collider.bounds.min.y;
        float bestHorizontalDist = float.MaxValue;

        for (int i = 0; i < amount; i++)
        {
            Collider2D hitCollider = results[i];
            GameObject hit = hitCollider.gameObject;
            if (hit.layer != LayerMask.NameToLayer("Ladder"))
            {
                continue;
            }

            float ladderTopY = hitCollider.bounds.max.y;
            bool alreadyInsideLadder = feetY < ladderTopY - 0.02f;
            bool isValidTopEntry = Mathf.Abs(ladderTopY - feetY) <= probeDown;

            if (alreadyInsideLadder || isValidTopEntry)
            {
                float horizDist = Mathf.Abs(transform.position.x - hitCollider.bounds.center.x);
                float maxAllowedDist = climbing ? ladderMaxHorizontalDistance + 0.1f : ladderMaxHorizontalDistance;
                if (horizDist <= maxAllowedDist && horizDist < bestHorizontalDist)
                {
                    bestHorizontalDist = horizDist;
                    nearLadder = true;
                    currentLadderCollider = hitCollider;
                }
            }
        }
    }

    // Só usado em escadas quebradas (BrokenLadder): diz se o topo da escada encosta numa
    // plataforma (sai normalmente por cima) ou termina no ar (o Tico para na escada).
    private bool HasGroundAtLadderTop(Collider2D ladder)
    {
        Vector2 origin = new Vector2(ladder.bounds.center.x, ladder.bounds.max.y + 0.05f);
        return Physics2D.Raycast(origin, Vector2.down, 0.1f, LayerMask.GetMask("Ground")).collider != null;
    }

    // Sobe suavemente um degrau baixo (ex: a junção entre duas peças de Platform.prefab que
    // formam uma "escada" com 1px de diferença entre si) em vez de deixar o Mario travar nele.
    // Só dispara quando há um degrau bem pequeno rente ao tornozelo, na direção do movimento —
    // chão plano, degraus descendo ou obstáculos mais altos não acionam nada aqui.
    private void TryStepUpSmallLedge()
    {
        if (IsFrozen || !grounded || climbing)
        {
            return;
        }

        float moveX = direction.x;
        if (Mathf.Abs(moveX) < 0.001f)
        {
            return;
        }

        float dirSign = Mathf.Sign(moveX);
        float halfWidth = collider.bounds.extents.x * 0.8f;
        float feetY = collider.bounds.min.y;

        // Só olha exatamente até onde o Mario vai andar neste passo de física — assim ele só
        // "sobe" o degrau no instante em que de fato chegaria nele, nunca antes (o que antes
        // dava a impressão de levitar sobre a peça anterior).
        float lookahead = Mathf.Abs(moveX) * Time.fixedDeltaTime + stepProbeMargin;
        Vector2 origin = new Vector2(transform.position.x + dirSign * halfWidth, feetY + 0.02f);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.right * dirSign, lookahead, LayerMask.GetMask("Ground"));

        if (hit.collider == null)
        {
            return;
        }

        float stepHeight = hit.collider.bounds.max.y - feetY;
        if (stepHeight > 0.001f && stepHeight <= maxStepHeight)
        {
            PlaceFeetAt(hit.collider.bounds.max.y);
        }
    }

    // Gerencia a colisão "só por cima" (one-way) das plataformas comuns e a passagem pelas vigas
    // ao subir ou descer escadas. Chamado DEPOIS de atualizar "climbing" no Update, garantindo
    // que todas as vigas sob os dois pés do Mario sejam ignoradas durante a descida/subida.
    private void UpdateOneWayPlatformCollisions()
    {
        int groundMask = LayerMask.GetMask("Ground");

        float extraDown = 0.35f;
        Vector2 size = collider.bounds.size;
        size.x += 0.3f;
        size.y += oneWayProbeExtraHeight + extraDown;
        Vector2 center = (Vector2)transform.position + new Vector2(0f, (oneWayProbeExtraHeight - extraDown) / 2f);

        int amount = Physics2D.OverlapBoxNonAlloc(center, size, 0f, oneWayResults, groundMask);
        for (int i = 0; i < amount; i++)
        {
            Collider2D plat = oneWayResults[i];
            if (plat == null)
            {
                continue;
            }

            // Obstáculos sólidos (ex: motor superior do elevador) nunca são atravessados
            if (plat.GetComponent<SolidGround>() != null)
            {
                continue;
            }

            bool shouldIgnore;
            if (climbing && currentLadderCollider != null)
            {
                // Ignora todas as vigas da plataforma superior/intermediária por onde a escada passa,
                // mas mantém sólidas as vigas do piso na base da escada para o Mario pousar ao terminar de descer.
                float ladderBottomY = currentLadderCollider.bounds.min.y;
                bool isUpperPlatform = plat.bounds.max.y > ladderBottomY + 0.25f;
                shouldIgnore = isUpperPlatform;
            }
            else
            {
                shouldIgnore = !grounded;
            }

            Physics2D.IgnoreCollision(collider, plat, shouldIgnore);
            if (shouldIgnore)
            {
                ignoredPlatforms.Add(plat);
            }
            else
            {
                ignoredPlatforms.Remove(plat);
            }
        }

        // Se o Mario está no chão e não está escalando, garante que qualquer plataforma ignorada
        // anteriormente que tenha saído da caixa de alcance tenha sua colisão restaurada.
        if (grounded && !climbing && ignoredPlatforms.Count > 0)
        {
            foreach (Collider2D plat in ignoredPlatforms)
            {
                if (plat != null)
                {
                    Physics2D.IgnoreCollision(collider, plat, false);
                }
            }
            ignoredPlatforms.Clear();
        }
    }

    // Trava/destrava a física de movimento. Quem chama isso (ex: PlayerHealth durante o
    // congelamento por choque com barril) não precisa saber nada sobre direction/rigidbody.
    public void Freeze()
    {
        direction = Vector2.zero;
        IsFrozen = true;
    }

    public void Unfreeze()
    {
        IsFrozen = false;
    }

    // Usado pelo GameManager na vitória (RF16): além de travar a física como o Freeze()
    // normal, para o ciclo de animação e fixa o Mario parado, em vez de deixá-lo "correndo"
    // no lugar pra sempre (o Update() já não roda mais pra atualizar o estado do animator).
    public void FreezeForVictory()
    {
        Freeze();
        animator?.StopAndShowIdle();
    }

    // Coloca o Mario com os pés exatamente na altura "feetY", sem mexer no X. Usado pelo
    // Elevator.cs quando uma plataforma surge embaixo dele e ao concluir a subida de uma escada.
    public void PlaceFeetAt(float feetY)
    {
        float offset = feetY - collider.bounds.min.y;
        Vector2 newPosition = rigidbody.position + new Vector2(0f, offset);

        rigidbody.position = newPosition;
        transform.position = new Vector3(newPosition.x, newPosition.y, transform.position.z);

        if (direction.y < 0f)
        {
            direction.y = 0f; // não "chega" já caindo com a gravidade acumulada
        }
    }

    public void ResetToStart()
    {
        direction = Vector2.zero;
        climbing = false;
        currentMovingPlatform = null;
        groundColliderLeft = null;
        groundColliderRight = null;

        foreach (Collider2D plat in ignoredPlatforms)
        {
            if (plat != null)
            {
                Physics2D.IgnoreCollision(collider, plat, false);
            }
        }
        ignoredPlatforms.Clear();

        transform.position = startPosition;
        rigidbody.position = startPosition;
        transform.eulerAngles = startRotation;
        animator?.SetState(false, true, 0f, 0f);
    }

    private void Update()
    {
        if (IsFrozen)
        {
            return; // travado por fora (ex: PlayerHealth durante a reação ao barril) — sem ler input nem se mover
        }

        CheckCollision();

        float vertical = input.Vertical;
        bool wasClimbing = climbing;

        if (nearLadder && currentLadderCollider != null)
        {
            float feetY = collider.bounds.min.y;
            float ladderTopY = currentLadderCollider.bounds.max.y;
            float ladderBottomY = currentLadderCollider.bounds.min.y;

            bool atTopSurface = feetY >= ladderTopY - 0.04f;
            bool atBottomSurface = grounded && feetY <= ladderBottomY + 0.06f;

            // Só permite iniciar a escalada quando apoiado no chão (sem impulso de pulo),
            // impedindo que o Mario pule e engate no meio da escada para cortar caminho.
            bool canStartClimbing = grounded && direction.y <= 0.01f;
            bool canClimb = wasClimbing || canStartClimbing;

            if (canClimb && vertical > 0f && !atTopSurface)
            {
                climbing = true;
            }
            else if (canClimb && vertical < 0f && !atBottomSurface)
            {
                climbing = true;
                if (!wasClimbing && atTopSurface)
                {
                    animator.PlayClimbTopTransition(true);
                }
            }
            else if (vertical == 0f && wasClimbing && !atTopSurface && !atBottomSurface)
            {
                // Mantém na escada se o jogador soltar o botão no meio dos degraus
                climbing = true;
            }
            else
            {
                climbing = false;
            }
        }
        else
        {
            climbing = false;
        }

        if (climbing)
        {
            direction.y = vertical * moveSpeed;

            if (currentLadderCollider != null)
            {
                float ladderTopY = currentLadderCollider.bounds.max.y;
                float ladderBottomY = currentLadderCollider.bounds.min.y;
                float feetY = collider.bounds.min.y;
                BrokenLadder brokenLadder = currentLadderCollider.GetComponent<BrokenLadder>();

                // Escada quebrada, ponta de cima no ar: para quando a cabeça chega no topo e
                // fica parado na escada (continua "climbing", então não cai).
                if (brokenLadder != null && vertical > 0f &&
                    collider.bounds.max.y >= ladderTopY + brokenLadder.margemTopo &&
                    !HasGroundAtLadderTop(currentLadderCollider))
                {
                    direction.y = 0f;
                }
                // Escada quebrada, ponta de baixo no ar: para quando os pés chegam na base.
                else if (brokenLadder != null && vertical < 0f && !grounded && feetY <= ladderBottomY + 0.01f)
                {
                    direction.y = 0f;
                }
                // Ao subir: quando os pés alcançam o topo da escada, posiciona no piso superior,
                // zera a velocidade vertical e toca a animação de saída no topo.
                else if (vertical > 0f && feetY >= ladderTopY - 0.01f)
                {
                    PlaceFeetAt(ladderTopY);
                    direction.y = 0f;
                    climbing = false;
                    grounded = true;
                    animator.PlayClimbTopTransition(false);
                }
                // Ao descer: quando os pés alcançam a base da escada e tocam o piso inferior, encerra a descida.
                else if (vertical < 0f && feetY <= ladderBottomY + 0.04f && grounded)
                {
                    direction.y = 0f;
                    climbing = false;
                }
            }
        }
        else if (grounded && input.JumpPressed)
        {
            direction = Vector2.up * jumpStrength;
            OnJumped?.Invoke();
        }
        else
        {
            direction += Physics2D.gravity * Time.deltaTime;
        }

        if (wasClimbing && !climbing)
        {
            // Ao sair da escada, zera a velocidade vertical ascendente para não herdar impulso de pulo
            if (direction.y > 0f)
            {
                direction.y = 0f;
            }
        }

        // Atualiza as colisões one-way DEPOIS de definir o estado "climbing" deste frame
        UpdateOneWayPlatformCollisions();

        // Enquanto está escalando, trava o movimento horizontal nos degraus para que segurar
        // CIMA + LADO não tire o Mario da escada com velocidade vertical ativa ("pulo" fantasma).
        if (climbing)
        {
            direction.x = 0f;
        }
        else
        {
            direction.x = input.Horizontal * moveSpeed;
        }

        if (grounded && !climbing)
        {
            direction.y = Mathf.Max(direction.y, -1f);
        }

        animator.SetState(climbing, grounded, direction.x, direction.y);

        if (direction.x > 0f)
        {
            transform.eulerAngles = Vector3.zero;
        }
        else if (direction.x < 0f)
        {
            transform.eulerAngles = new Vector3(0f, 180f, 0f);
        }
    }

    private void FixedUpdate()
    {
        // Corrige a posição ANTES do MovePosition deste mesmo passo de física — se isso
        // rodasse só no Update, a física já teria empurrado o Mario contra o degrau um passo
        // antes da correção, o que ainda deixava um travamento residual perceptível.
        TryStepUpSmallLedge();

        // Em pé numa plataforma que se move (elevador), soma a velocidade dela à do Mario pra
        // ele acompanhar a plataforma em vez de descolar dela a cada passo de física.
        Vector2 platformVelocity = Vector2.zero;
        if (!IsFrozen && grounded && !climbing && currentMovingPlatform != null)
        {
            platformVelocity = currentMovingPlatform.Velocity;
        }

        if (!IsFrozen && climbing && currentLadderCollider != null && Mathf.Abs(direction.y) > 0.01f)
        {
            // Centraliza suavemente no eixo X da escada junto com o deslocamento vertical
            // no mesmo MovePosition, evitando cancelar o movimento vertical no Update.
            float targetX = currentLadderCollider.bounds.center.x;
            float nextX = Mathf.MoveTowards(rigidbody.position.x, targetX, moveSpeed * 2f * Time.fixedDeltaTime);
            float nextY = rigidbody.position.y + direction.y * Time.fixedDeltaTime;
            rigidbody.MovePosition(new Vector2(nextX, nextY));
            return;
        }

        rigidbody.MovePosition(rigidbody.position + (direction + platformVelocity) * Time.fixedDeltaTime);
    }
}
