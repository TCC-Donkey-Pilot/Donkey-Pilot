using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    public Sprite jumpSprite;
    public Sprite[] runSprites;
    public Sprite[] climbingSprites;
    public Sprite idleSprite;
    public int spriteIndex;
    public int climbingSpriteIndex;

    private new Rigidbody2D rigidbody;
    private Collider2D collider;
    private PlayerInput input; // Camada de Entrada — todo Input.* do jogador vem daqui, nunca direto

    private Collider2D[] results;
    private Vector2 direction;

    public float moveSpeed = 1f;
    public float jumpStrength = 1f;

    [Header("Detecção de escada")]
    public float ladderProbeExtension = 0.15f; // margem extra abaixo dos pés pra detectar escadas cujo topo fica exatamente no nível da plataforma (necessário pra conseguir começar a descer)

    [Header("Plataformas 'só por cima' (via código — não depende do Platform Effector 2D)")]
    public float oneWayProbeExtraHeight = 1.2f; // até onde acima do Mario a checagem alcança, pra já ignorar a colisão com a próxima plataforma antes dele encostar nela
    private readonly Collider2D[] oneWayResults = new Collider2D[8];

    [Header("Reação ao ser atingido por um barril")]
    public float hitStunDuration = 1f;   // tempo total congelado/piscando, estilo arcade clássico
    public float hitBlinkInterval = 0.1f; // intervalo entre cada "piscada" do sprite
    public float invulnerabilityDuration = 1.5f; // tempo após o reset em que novos barris não acertam o Mario
    public Sprite[] hitSprites; // animação tocada (em loop) durante o congelamento; opcional — sem sprites atribuídos, ele só pisca

    private bool grounded;
    private bool nearLadder;
    private bool climbing;
    private bool isStunned; // true durante a animação de choque com o barril (input/física ficam travados)
    private bool isInvulnerable; // true logo após o reset: Mario já pode se mover, mas ainda não pode ser atingido de novo

    private Vector3 startPosition; // posição inicial do Mario, usada para resetar ao colidir com um barril
    private readonly List<Collider2D> ignoredBarrelColliders = new List<Collider2D>(); // barris com colisão física desativada durante a invencibilidade

    private Collider2D currentPlatformCollider; // plataforma em que o Mario está apoiado no momento (detectada pelo raycast de chão)
    private Collider2D ignoredPlatformCollider; // plataforma com colisão temporariamente ignorada enquanto ele desce por uma escada

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rigidbody = GetComponent<Rigidbody2D>();
        collider = GetComponent<Collider2D>();
        input = GetComponent<PlayerInput>();
        results = new Collider2D[8];

        if (input == null)
        {
            Debug.LogWarning($"{name}: nenhum PlayerInput encontrado — adicione esse componente no mesmo GameObject.");
        }

        startPosition = transform.position;
    }

    private void OnEnable()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }
    

    private void CheckCollision()
    {
        nearLadder = false;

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
            Physics2D.IgnoreCollision(collider, oneWayResults[i], !grounded);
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
        direction = Vector2.zero; // trava a física: sem gravidade/movimento residual durante o congelamento

        // Ignora a colisão física com todos os barris já a partir do instante do choque —
        // senão o barril que acabou de acertar o Mario continua empurrando ele pela cena
        // enquanto a animação de congelamento/piscar roda, até o reset acontecer.
        IgnoreAllCurrentBarrels(true);

        // Pausa a animação normal (correr/parado/pular) pra ela não competir pelo sprite
        // com a animação de choque durante o congelamento.
        CancelInvoke(nameof(AnimateSprite));

        int hitSpriteIndex = 0;
        float elapsed = 0f;
        while (elapsed < hitStunDuration)
        {
            spriteRenderer.enabled = !spriteRenderer.enabled;

            // A cada "piscada" visível, avança um frame da animação de choque (se houver sprites atribuídos)
            if (spriteRenderer.enabled && hitSprites != null && hitSprites.Length > 0)
            {
                spriteRenderer.sprite = hitSprites[hitSpriteIndex % hitSprites.Length];
                hitSpriteIndex++;
            }

            yield return new WaitForSeconds(hitBlinkInterval);
            elapsed += hitBlinkInterval;
        }
        spriteRenderer.enabled = true;

        // Retoma a animação normal antes do reset, pra ele já reaparecer com o sprite parado/correndo
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);

        ResetToStart();
        isStunned = false;

        // Invencibilidade: o Mario já responde ao input normalmente, mas não pode ser
        // atingido de novo até se afastar do ponto de spawn. O piscar continua como aviso visual,
        // e a colisão física com os barris (já ignorada desde o momento do choque) continua
        // desativada até o fim dessa janela.
        isInvulnerable = true;

        elapsed = 0f;
        while (elapsed < invulnerabilityDuration)
        {
            spriteRenderer.enabled = !spriteRenderer.enabled;
            yield return new WaitForSeconds(hitBlinkInterval);
            elapsed += hitBlinkInterval;
        }
        spriteRenderer.enabled = true;

        RestoreBarrelCollisions();
        isInvulnerable = false;
    }

    // Volta o Mario para a posição inicial. Público para poder ser chamado
    // futuramente pelo sistema de vidas/game over.
    public void ResetToStart()
    {
        direction = Vector2.zero;
        climbing = false;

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
    if (isStunned)
    {
        return; // Mario fica congelado (sem ler input nem se mover) durante a reação ao barril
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
    if (wasClimbing && !climbing && ignoredPlatformCollider != null)
    {
        Physics2D.IgnoreCollision(collider, ignoredPlatformCollider, false);
        ignoredPlatformCollider = null;
    }

    direction.x = input.Horizontal * moveSpeed;

    if (grounded)
    {
        direction.y = Mathf.Max(direction.y, -1f);
    }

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

    private void AnimateSprite()
    {
        if (climbing)
        {
            climbingSpriteIndex++;
            if (climbingSpriteIndex >= climbingSprites.Length)
            {
                climbingSpriteIndex = 0;
            }
            spriteRenderer.sprite = climbingSprites[climbingSpriteIndex];
        }else if (!grounded)
        {
            spriteRenderer.sprite = jumpSprite; // novo
        }
        else if (Mathf.Abs(direction.x) > 0.01f)
        {
            spriteIndex++;
            if (spriteIndex >= runSprites.Length)
            {
                spriteIndex = 0;
            }
            spriteRenderer.sprite = runSprites[spriteIndex];
        }
        else
        {
            spriteRenderer.sprite = idleSprite; // novo: cobre o estado parado
        }
    }
}
