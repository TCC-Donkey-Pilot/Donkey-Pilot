using UnityEngine;

public class Player : MonoBehaviour
{
    private new Rigidbody2D rigidbody;
    private Collider2D collider;
    private PlayerInput input; // Camada de Entrada — todo Input.* do jogador vem daqui, nunca direto
    private PlayerAnimator animator; // Camada de Apresentação — quem decide o sprite é ele, Player.cs só informa o estado

    private Collider2D[] results;
    private Vector2 direction;

    public float moveSpeed = 1f;
    public float jumpStrength = 1f;

    [Header("Detecção de escada")]
    public float ladderProbeExtension = 0.15f; // margem extra abaixo dos pés pra detectar escadas cujo topo fica exatamente no nível da plataforma (necessário pra conseguir começar a descer)

    [Header("Plataformas 'só por cima' (via código — não depende do Platform Effector 2D)")]
    public float oneWayProbeExtraHeight = 1.2f; // até onde acima do Mario a checagem alcança, pra já ignorar a colisão com a próxima plataforma antes dele encostar nela
    private readonly Collider2D[] oneWayResults = new Collider2D[8];

    private bool grounded;
    private bool nearLadder;
    private bool climbing;
    private Collider2D currentLadderCollider;

    // Congelamento de movimento: quem decide QUANDO congelar é o PlayerHealth (Lógica de
    // Jogo) — o Player só sabe travar/destravar a própria física quando mandado, sem saber
    // o motivo (choque com barril, ou qualquer outra coisa que precise disso no futuro).
    public bool IsFrozen { get; private set; }

    // Lido pelo Elevator.cs pra saber se o Mario está apoiado em algo (e, portanto, sem pra
    // onde fugir) quando uma plataforma desce em cima dele.
    public bool IsGrounded => grounded;

    // Lido pelo Elevator.cs: o Mario só é esmagado se estiver em pé em cima de um motor do
    // elevador. Confere os dois pés, pra valer mesmo com só metade dele em cima do motor.
    public bool IsStandingOn(Collider2D ground)
    {
        return grounded && ground != null && (groundColliderLeft == ground || groundColliderRight == ground);
    }

    private Vector3 startPosition; // posição inicial do Mario, usada para resetar ao colidir com um barril

    private Collider2D currentPlatformCollider; // plataforma em que o Mario está apoiado no momento (detectada pelo raycast de chão)
    private Collider2D ignoredPlatformCollider; // plataforma com colisão temporariamente ignorada enquanto ele desce por uma escada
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
    }

    private void CheckCollision()
    {
        nearLadder = false;
        currentLadderCollider = null;

        float rayLength = 0.1f;
        float halfWidth = collider.bounds.extents.x * 0.8f;
        float bottomY = collider.bounds.min.y; // bottom of Mario's capsule collider

        // Start rays slightly inside the collider to prevent losing contact on slopes
        Vector2 originLeft = new Vector2(transform.position.x - halfWidth, bottomY + 0.05f);
        Vector2 originRight = new Vector2(transform.position.x + halfWidth, bottomY + 0.05f);

        RaycastHit2D hitLeft = Physics2D.Raycast(originLeft, Vector2.down, rayLength, LayerMask.GetMask("Ground"));
        RaycastHit2D hitRight = Physics2D.Raycast(originRight, Vector2.down, rayLength, LayerMask.GetMask("Ground"));

        groundColliderLeft = hitLeft.collider;
        groundColliderRight = hitRight.collider;
        grounded = hitLeft.collider != null || hitRight.collider != null;
        currentPlatformCollider = hitLeft.collider != null ? hitLeft.collider : hitRight.collider;
        currentMovingPlatform = currentPlatformCollider != null ? currentPlatformCollider.GetComponent<MovingPlatform>() : null;

        UpdateOneWayPlatformCollisions();

        // Check for ladder using OverlapBox.
        // A caixa é esticada só pra baixo (não pros dois lados) — o topo continua exatamente
        // no topo do collider do Mario, mas a base desce mais além dos pés. Isso é necessário
        // porque o caso que falhava era justamente começar a DESCER: quando o Mario está parado
        // em cima de uma plataforma cujo nível é exatamente o topo de uma escada, os dois
        // colisores só se tocam (não chegam a se sobrepor de verdade), então a detecção antiga
        // nunca via a escada e ele ficava preso sem conseguir descer.
        //
        // Importante: filtramos por LayerMask("Ladder") diretamente na chamada. Sem isso, a caixa
        // de checagem também captura qualquer BoxCollider2D de Ground que esteja sobreposto ali
        // (bem mais provável agora, já que as 53 instâncias manuais de Platform.prefab ficam bem
        // coladas umas nas outras) — como "results" tem tamanho fixo, esses colisores irrelevantes
        // podiam encher o buffer inteiro e fazer a escada nem aparecer no resultado, impedindo o
        // Mario de conseguir subir/descer nela.
        Vector2 size = collider.bounds.size;
        size.y += ladderProbeExtension;
        size.x /= 2f;
        Vector2 probeCenter = (Vector2)transform.position - new Vector2(0f, ladderProbeExtension / 2f);
        int ladderMask = LayerMask.GetMask("Ladder");
        int amount = Physics2D.OverlapBoxNonAlloc(probeCenter, size, 0f, results, ladderMask);

        float feetY = collider.bounds.min.y;

        for (int i = 0; i < amount; i++)
        {
            Collider2D hitCollider = results[i];
            GameObject hit = hitCollider.gameObject;
            if (hit.layer != LayerMask.NameToLayer("Ladder"))
            {
                continue;
            }

            // Se os pés do Mario já estão claramente dentro do colisor da escada (subindo, ou
            // já no meio dela), não precisa validar mais nada — ele já está escalando de verdade.
            float ladderTopY = hitCollider.bounds.max.y;
            bool alreadyInsideLadder = feetY < ladderTopY - 0.01f;

            // Senão, só é uma entrada válida por CIMA se o ponto de contato estiver perto do
            // TOPO do colisor dessa escada especificamente — evita confundir com uma escada que
            // só atravessa essa plataforma no meio do caminho (conectando outros dois níveis),
            // sem abertura de verdade aqui (mesmo cuidado que já tomamos no Barrel.cs).
            bool isValidTopEntry = Mathf.Abs(ladderTopY - feetY) <= ladderProbeExtension;

            if (alreadyInsideLadder || isValidTopEntry)
            {
                nearLadder = true;
                currentLadderCollider = hitCollider;
            }
        }
    }

    // Técnica clássica de tutorial pra plataforma "só por cima" feita via código, em vez de
    // depender do Platform Effector 2D do Unity: enquanto o Mario NÃO está no chão (subindo),
    // ignora a colisão com toda plataforma próxima, deixando ele atravessar por baixo livremente.
    // Assim que ele pousa em cima de alguma (grounded = true), a colisão com o que estiver perto
    // volta ao normal e ele fica apoiado igual antes. Usamos isso porque o Platform Effector 2D
    // não estava aparecendo de forma confiável nas instâncias manuais do Platform.prefab — esse
    // caminho não depende dele, é resolvido inteiramente aqui no código.
    //
    // A caixa de checagem cobre o Mario e se estende bastante pra cima (oneWayProbeExtraHeight)
    // porque a colisão precisa ser ignorada ANTES dele encostar na próxima plataforma — se
    // esperar até o contato físico acontecer, já é tarde.
    private void UpdateOneWayPlatformCollisions()
    {
        int groundMask = LayerMask.GetMask("Ground");

        Vector2 size = collider.bounds.size;
        size.y += oneWayProbeExtraHeight;
        Vector2 center = (Vector2)transform.position + new Vector2(0f, oneWayProbeExtraHeight / 2f);

        int amount = Physics2D.OverlapBoxNonAlloc(center, size, 0f, oneWayResults, groundMask);
        for (int i = 0; i < amount; i++)
        {
            // Obstáculos sólidos (ex: motores do elevador) nunca são atravessados por baixo nem pelos lados
            if (oneWayResults[i].GetComponent<SolidGround>() != null)
            {
                continue;
            }

            Physics2D.IgnoreCollision(collider, oneWayResults[i], !grounded);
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

    // Volta o Mario para a posição inicial. Público para poder ser chamado
    // pelo PlayerHealth (ou futuramente por um sistema de vidas/game over).
    // Coloca o Mario com os pés exatamente na altura "feetY", sem mexer no X. Usado pelo
    // Elevator.cs quando uma plataforma surge embaixo dele (ex: em pé no motor de baixo de um
    // elevador subindo), pra ele ficar em cima dela e subir junto em vez de ser atravessado.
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

        // Segurança: se ele for resetado (ex: atingido por um barril) bem no meio de uma
        // descida de escada, garante que a colisão com a plataforma ignorada volte ao normal.
        if (ignoredPlatformCollider != null)
        {
            Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
            ignoredPlatformCollider = null;
        }

        transform.position = startPosition;
        rigidbody.position = startPosition;
    }

    private void Update()
{
    if (IsFrozen)
    {
        return; // travado por fora (ex: PlayerHealth durante a reação ao barril) — sem ler input nem se mover
    }

    CheckCollision();

    float vertical = input.Vertical;

    // só considera "escalando" se estiver perto da escada E pressionando pra cima/baixo
    bool wasClimbing = climbing;
    climbing = nearLadder && vertical != 0f;

    if (climbing)
    {
        direction.y = vertical * moveSpeed;

        // Ao começar a descer parado em cima da própria plataforma que serve de topo da
        // escada, a física normalmente empurraria o Mario de volta pra cima — a plataforma
        // é sólida por cima, exatamente pra sustentar quem está em pé nela. Por isso, no
        // instante em que ele começa a descer, ignoramos a colisão com essa plataforma
        // específica (mesma solução já usada pros barris em Barrel.cs) e restauramos assim
        // que ele parar de escalar.
        if (vertical < 0f && ignoredPlatformCollider == null && currentPlatformCollider != null)
        {
            Physics2D.IgnoreCollision(collider, currentPlatformCollider, true);
            ignoredPlatformCollider = currentPlatformCollider;
        }

        // Ao subir: se os pés do Mario atingiram o topo da escada, ele chegou na plataforma de cima.
        // Alinha os pés na altura do topo da escada, zera a velocidade vertical e encerra a subida
        // suavemente, sem lançar o Mario no ar como um pulo/salto.
        if (vertical > 0f && currentLadderCollider != null)
        {
            float ladderTopY = currentLadderCollider.bounds.max.y;
            if (collider.bounds.min.y >= ladderTopY - 0.05f)
            {
                PlaceFeetAt(ladderTopY);
                direction.y = 0f;
                climbing = false;
            }
        }
    }
    else if (grounded && input.JumpPressed)
    {
        direction = Vector2.up * jumpStrength;
    }
    else
    {
        direction += Physics2D.gravity * Time.deltaTime;
    }

    // Parou de escalar (chegou embaixo, chegou em cima, ou soltou o input no meio do
    // caminho): restaura a colisão normal com a plataforma que tinha sido ignorada.
    if (wasClimbing && !climbing)
    {
        // Ao sair da escada, zera a velocidade vertical ascendente para não herdar impulso de pulo
        if (direction.y > 0f)
        {
            direction.y = 0f;
        }

        if (ignoredPlatformCollider != null)
        {
            Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
            ignoredPlatformCollider = null;
        }
    }

    direction.x = input.Horizontal * moveSpeed;

    if (grounded)
    {
        direction.y = Mathf.Max(direction.y, -1f);
    }

    animator.SetState(climbing, grounded, direction.x);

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
        // Em pé numa plataforma que se move (elevador), soma a velocidade dela à do Mario pra
        // ele acompanhar a plataforma em vez de descolar dela a cada passo de física.
        Vector2 platformVelocity = Vector2.zero;
        if (!IsFrozen && grounded && !climbing && currentMovingPlatform != null)
        {
            platformVelocity = currentMovingPlatform.Velocity;
        }

        rigidbody.MovePosition(rigidbody.position + (direction + platformVelocity) * Time.fixedDeltaTime);
    }
}
