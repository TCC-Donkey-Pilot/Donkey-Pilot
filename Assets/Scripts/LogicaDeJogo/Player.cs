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
    public float climbSpeed = 0.5f; // velocidade vertical ao subir/descer escada — separada do moveSpeed horizontal, pra poder deixar a escalada mais lenta e "pixel a pixel", como no jogo original

    [Header("Detecção de escada")]
    public float ladderProbeExtension = 0.15f; // margem extra abaixo dos pés pra detectar escadas cujo topo fica exatamente no nível da plataforma (necessário pra conseguir começar a descer)
    public float ladderAlignmentTolerance = 0.03f; // margem de folga (em units) pra considerar o corpo do Mario alinhado com a largura da escada — sem isso, só a ponta do hitbox encostando já deixava subir, mesmo torto

    [Header("Plataformas 'só por cima' (via código — não depende do Platform Effector 2D)")]
    public float oneWayProbeExtraHeight = 1.2f; // até onde acima do Mario a checagem alcança, pra já ignorar a colisão com a próxima plataforma antes dele encostar nela
    private readonly Collider2D[] oneWayResults = new Collider2D[8];

    [Header("Poses de escalada (visual, não afeta a física)")]
    public float descendRevealDistance = 0.0625f; // quanto os pés precisam estar abaixo do topo da plataforma antes da pose de descida aparecer — antes disso ele ainda está, na prática, em pé nela
    public float climbDownStartDistance = 0.2f; // depois de revelado, por quantos units a pose de "começando a descer" ainda toca antes de cair no ciclo normal de escalada
    public float climbFinishDistance = 0.2f; // a partir de quantos units abaixo do topo da escada já mostra a pose de "acabando de subir"

    private bool grounded;
    private bool nearLadder;
    private bool onLadder; // preso na escada — diferente de "se mexendo nela": uma vez preso, só solta quando realmente sai da área da escada (chegou no topo/base), soltar a seta no meio do caminho não derruba, igual no jogo original
    private bool restingAtLadderEnd; // true depois que ele atravessa de vez uma ponta da escada (chegou no topo subindo, ou na base descendo) — trava nesse "descanso" até reengatar de propósito; não recalcula por posição/grounded a cada frame pra não oscilar bem na borda
    private float? lastNearLadderTopY; // topo da escada relevante nesse frame — só válido enquanto nearLadder for true
    private float? lastNearLadderBottomY; // base da mesma escada — só válido enquanto nearLadder for true
    private const float LadderEndEpsilon = 0.02f; // folga (em units) pra considerar que os pés já chegaram numa ponta da escada (topo ou base), driblando arredondamento de pixel/física
    private float? descendReferenceTopY; // topo da plataforma de onde ele começou a descer, capturado uma vez no início da descida

    // Congelamento de movimento: quem decide QUANDO congelar é o PlayerHealth (Lógica de
    // Jogo) — o Player só sabe travar/destravar a própria física quando mandado, sem saber
    // o motivo (choque com barril, ou qualquer outra coisa que precise disso no futuro).
    public bool IsFrozen { get; private set; }

    private Vector3 startPosition; // posição inicial do Mario, usada para resetar ao colidir com um barril

    private Collider2D currentPlatformCollider; // plataforma em que o Mario está apoiado no momento (detectada pelo raycast de chão)
    private Collider2D ignoredPlatformCollider; // plataforma com colisão temporariamente ignorada enquanto ele desce por uma escada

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
        lastNearLadderTopY = null;
        lastNearLadderBottomY = null;

        float rayLength = 0.1f;
        float halfWidth = collider.bounds.extents.x * 0.8f;
        float bottomY = collider.bounds.min.y; // bottom of Mario's capsule collider

        // Start rays slightly inside the collider to prevent losing contact on slopes
        Vector2 originLeft = new Vector2(transform.position.x - halfWidth, bottomY + 0.05f);
        Vector2 originRight = new Vector2(transform.position.x + halfWidth, bottomY + 0.05f);

        RaycastHit2D hitLeft = Physics2D.Raycast(originLeft, Vector2.down, rayLength, LayerMask.GetMask("Ground"));
        RaycastHit2D hitRight = Physics2D.Raycast(originRight, Vector2.down, rayLength, LayerMask.GetMask("Ground"));

        grounded = hitLeft.collider != null || hitRight.collider != null;
        currentPlatformCollider = hitLeft.collider != null ? hitLeft.collider : hitRight.collider;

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

            // Só considera a escada se o corpo INTEIRO do Mario (largura completa do collider,
            // não só um pedaço) estiver dentro da largura do colisor dela, com uma folga pequena
            // pra arredondamento de pixel. Sem isso, só a ponta do hitbox encostando na escada
            // já deixava subir, mesmo com o Mario claramente torto/fora do centro dela.
            float marioLeft = collider.bounds.min.x;
            float marioRight = collider.bounds.max.x;
            float ladderLeft = hitCollider.bounds.min.x;
            float ladderRight = hitCollider.bounds.max.x;
            bool alignedWithLadder = marioLeft >= ladderLeft - ladderAlignmentTolerance && marioRight <= ladderRight + ladderAlignmentTolerance;

            if (!alignedWithLadder)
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
                lastNearLadderTopY = ladderTopY;
                lastNearLadderBottomY = hitCollider.bounds.min.y;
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
            // A plataforma que está sendo ignorada de propósito pra descer uma escada
            // (ignoredPlatformCollider, controlada lá no Update()) não pode ser tocada aqui.
            // Raycast NÃO respeita Physics2D.IgnoreCollision — então, nos primeiros frames
            // da descida, o raycast de chão do CheckCollision() continua "vendo" essa mesma
            // plataforma por baixo dela e grounded fica true por alguns frames mesmo com a
            // colisão já ignorada. Sem este guard, esta função lia esse "grounded" falso e
            // restaurava (IgnoreCollision(..., false)) a colisão que acabamos de desativar,
            // travando o Mario bem no início da descida. Quem restaura de verdade essa
            // plataforma é só o próprio bloco de escalada, quando o Mario sai da escada.
            if (oneWayResults[i] == ignoredPlatformCollider)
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
    public void ResetToStart()
    {
        direction = Vector2.zero;
        onLadder = false;
        restingAtLadderEnd = false;

        // Segurança: se ele for resetado (ex: atingido por um barril) bem no meio de uma
        // descida de escada, garante que a colisão com a plataforma ignorada volte ao normal.
        if (ignoredPlatformCollider != null)
        {
            Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
            ignoredPlatformCollider = null;
            descendReferenceTopY = null;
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
    float feetY = collider.bounds.min.y;

    bool wasOnLadder = onLadder;

    // Realmente apoiado em algo AGORA (não só o raycast batendo): exige que a colisão com a
    // plataforma detectada não esteja sendo ignorada no momento. Sem esse "!GetIgnoreCollision",
    // o raycast de chão (que não respeita Physics2D.IgnoreCollision, mesmo motivo já documentado
    // em UpdateOneWayPlatformCollisions) contava como "grounded" mesmo enquanto ele ainda
    // atravessava uma das dezenas de plataformas "só por cima" da fase no meio do pulo/queda.
    bool trulyGrounded = grounded && currentPlatformCollider != null && !Physics2D.GetIgnoreCollision(collider, currentPlatformCollider);

    if (onLadder)
    {
        // Já estava preso: só solta quando a escada deixa de estar realmente ali (chegou no
        // topo/base e saiu da área dela). Soltar a seta no meio do caminho NÃO derruba o
        // Mario — ele só para no lugar e fica esperando o próximo comando, igual no jogo
        // original, em vez de cair como acontecia antes.
        onLadder = nearLadder;
    }
    else
    {
        // Só gruda na escada com um comando explícito de subir/descer, e só estando realmente
        // apoiado em algo agora (chão de verdade ou descansando numa ponta de escada) — nunca
        // no meio do ar. Recalculado do zero a cada frame (não uma flag "isJumping" com
        // lifecycle próprio), então não há como ficar dessincronizado: se não está apoiado
        // nesse instante, não gruda, ponto. Estar só perto da escada também não basta (senão
        // ele grudaria sozinho ao passar por baixo, sem intenção nenhuma).
        onLadder = (trulyGrounded || restingAtLadderEnd) && nearLadder && vertical != 0f;
    }

    // Chegou numa ponta da escada (topo ou base)? Geometricamente essa posição é idêntica à
    // de "prestes a entrar por ali" — só a direção do comando (ver abaixo) distingue os dois.
    bool atTop = onLadder && lastNearLadderTopY.HasValue && feetY >= lastNearLadderTopY.Value - LadderEndEpsilon;
    bool atBottom = onLadder && lastNearLadderBottomY.HasValue && feetY <= lastNearLadderBottomY.Value + LadderEndEpsilon;

    if (!onLadder)
    {
        restingAtLadderEnd = false;
    }
    else
    {
        // Chegou numa ponta sem estar tentando ir além dela (subiu até o topo e não está
        // pedindo pra descer; desceu até a base e não está pedindo pra subir — parado conta
        // igual): trava esse "descanso" de propósito, numa decisão só. Não fica reavaliando
        // por posição/grounded a cada frame, porque bem na borda esses dois podem oscilar por
        // causa da física (o Mario assenta e afunda uns milímetros, sai da faixa, volta a
        // entrar...) e isso fazia tanto a física quanto a pose piscarem sem parar entre
        // "travado" e "livre", aparentando estar preso na animação de escalada mesmo sem
        // realmente subir mais nada.
        if (!restingAtLadderEnd && ((atTop && vertical >= 0f) || (atBottom && vertical <= 0f)))
        {
            restingAtLadderEnd = true;
        }
        // Reengatou de propósito a partir do descanso (desceu de novo no topo, subiu de novo
        // na base): destrava já neste mesmo frame, senão o primeiro frame do comando novo
        // ainda tentaria andar livre em vez de começar a escalar.
        else if (restingAtLadderEnd && ((atTop && vertical < 0f) || (atBottom && vertical > 0f)))
        {
            restingAtLadderEnd = false;
        }
    }

    // Só trava na escada (sem andar pros lados, só vertical) quando realmente está no meio
    // dela OU reengatando por uma ponta — descansando numa ponta, ele fica livre pra andar e
    // pular normalmente, mesmo continuando "alinhado" com a escada (pose parada ainda mostra
    // isso, ver mais abaixo) até sair de vez do alinhamento.
    bool lockedToLadder = onLadder && !restingAtLadderEnd;

    // "Se movendo de verdade" na escada = travado nela E com um comando vertical que realmente
    // vai ser respeitado (não um comando ignorado por já estar descansando numa ponta).
    bool movingOnLadder = lockedToLadder && vertical != 0f;

    if (lockedToLadder)
    {
        // Travado na escada não cai (sem gravidade) nem anda pros lados (sem isso ele saía do
        // alinhamento sem querer) — só se move na vertical quando há comando.
        direction.x = 0f;
        direction.y = movingOnLadder ? vertical * climbSpeed : 0f;

        // Ao começar a descer parado em cima da própria plataforma que serve de topo da
        // escada, a física normalmente empurraria o Mario de volta pra cima — a plataforma
        // é sólida por cima, exatamente pra sustentar quem está em pé nela. Por isso, no
        // instante em que ele começa a descer, ignoramos a colisão com essa plataforma
        // específica (mesma solução já usada pros barris em Barrel.cs) e restauramos assim
        // que ele sair da escada.
        if (vertical < 0f && ignoredPlatformCollider == null && currentPlatformCollider != null)
        {
            Physics2D.IgnoreCollision(collider, currentPlatformCollider, true);
            ignoredPlatformCollider = currentPlatformCollider;
            descendReferenceTopY = currentPlatformCollider.bounds.max.y;
        }
    }
    else
    {
        direction.x = input.Horizontal * moveSpeed;

        // Descansando numa ponta da escada, ele já está em pé numa plataforma de verdade — por
        // definição, mesmo que o raycast de chão (rente à escada, na borda) não pegue direito
        // esse frame. Sem esse "ou", o pulo ficava recusado bem ali: ele conseguia andar pros
        // lados (isso não depende de grounded), mas o botão de pular nunca disparava.
        bool canJumpHere = grounded || restingAtLadderEnd;

        if (canJumpHere && input.JumpPressed)
        {
            direction = Vector2.up * jumpStrength;

            // Pulando a partir da escada, solta de vez — senão, ainda alinhado com ela, o
            // próximo frame regrudava (onLadder = nearLadder) e zerava a velocidade vertical
            // de novo ali embaixo, cancelando o pulo assim que ele saía do chão. Daqui em
            // diante, "trulyGrounded" (ver início do Update) já impede regrudar em QUALQUER
            // escada até ele realmente pousar em algo — não precisa de flag própria pra isso.
            onLadder = false;
            restingAtLadderEnd = false;
        }
        else if (onLadder)
        {
            // Apoiado numa ponta da escada, sem comando que valha pra continuar nela — já
            // está em pé numa plataforma de verdade, não precisa de gravidade nem de force
            // vertical nenhuma.
            direction.y = 0f;
        }
        else
        {
            direction += Physics2D.gravity * Time.deltaTime;
        }
    }

    // Saiu de vez da escada (chegou embaixo, chegou em cima e andou pra outro lado, etc.):
    // restaura a colisão normal com a plataforma que tinha sido ignorada.
    if (wasOnLadder && !onLadder && ignoredPlatformCollider != null)
    {
        Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
        ignoredPlatformCollider = null;
        descendReferenceTopY = null;
    }

    if (grounded)
    {
        direction.y = Mathf.Max(direction.y, -1f);
    }

    ClimbVisualState climbVisual = ClimbVisualState.None;
    if (onLadder)
    {
        if (!movingOnLadder)
        {
            // Parado sem comando: duas poses diferentes dependendo de ONDE ele parou.
            // restingAtLadderEnd já sabe a diferença (é o mesmo flag que libera andar/pular).
            climbVisual = restingAtLadderEnd ? ClimbVisualState.RestingAtLadderEnd : ClimbVisualState.OnLadderIdle;
        }
        else if (vertical < 0f)
        {
            // Descendo: só mostra alguma pose de escalada quando os pés já estão visivelmente
            // abaixo do topo da plataforma de onde ele saiu — antes disso ele ainda está,
            // na prática, em pé nela, e a pose aparecendo cedo demais ficava artificial. Logo
            // depois disso, toca a pose de "começando a descer" por um trecho curto, antes de
            // cair no ciclo normal de escalada.
            bool stillOnPlatform = descendReferenceTopY.HasValue && feetY >= descendReferenceTopY.Value - descendRevealDistance;
            if (stillOnPlatform)
            {
                climbVisual = ClimbVisualState.None;
            }
            else
            {
                bool startingDescend = descendReferenceTopY.HasValue && feetY >= descendReferenceTopY.Value - descendRevealDistance - climbDownStartDistance;
                climbVisual = startingDescend ? ClimbVisualState.StartingClimbDown : ClimbVisualState.Climbing;
            }
        }
        else
        {
            // Subindo: perto o suficiente do topo da escada, troca pra pose de "acabando de
            // subir" em vez de continuar o ciclo normal — é o último passo antes de ficar em pé.
            bool nearTop = lastNearLadderTopY.HasValue && feetY >= lastNearLadderTopY.Value - climbFinishDistance;
            climbVisual = nearTop ? ClimbVisualState.FinishingClimbUp : ClimbVisualState.Climbing;
        }
    }

    animator.SetState(climbVisual, grounded, direction.x);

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
        rigidbody.MovePosition(rigidbody.position + direction * Time.fixedDeltaTime);
    }
}
