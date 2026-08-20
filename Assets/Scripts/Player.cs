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

    private Collider2D[] results;
    private Vector2 direction;

    public float moveSpeed = 1f;
    public float jumpStrength = 1f;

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

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rigidbody = GetComponent<Rigidbody2D>();
        collider = GetComponent<Collider2D>();
        results = new Collider2D[4];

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

        // Check for ladder using OverlapBox
        Vector2 size = collider.bounds.size;
        size.y += 0.1f;
        size.x /= 2f;
        int amount = Physics2D.OverlapBoxNonAlloc(transform.position, size, 0f, results);

        for (int i = 0; i < amount; i++)
        {
            GameObject hit = results[i].gameObject;
            if (hit.layer == LayerMask.NameToLayer("Ladder"))
            {
                nearLadder = true;
            }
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

    float vertical = Input.GetAxis("Vertical");

    // só considera "escalando" se estiver perto da escada E pressionando pra cima/baixo
    climbing = nearLadder && vertical != 0f;

    if (climbing)
    {
        direction.y = vertical * moveSpeed;
    }
    else if (grounded && Input.GetButtonDown("Jump"))
    {
        direction = Vector2.up * jumpStrength;
    }
    else
    {
        direction += Physics2D.gravity * Time.deltaTime;
    }

    direction.x = Input.GetAxis("Horizontal") * moveSpeed;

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
