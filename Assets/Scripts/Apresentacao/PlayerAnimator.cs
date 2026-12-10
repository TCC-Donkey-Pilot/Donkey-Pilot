using UnityEngine;

// Camada de Apresentação: única responsabilidade é decidir qual sprite mostrar,
// a partir de um "estado" simples que o Player.cs empurra a cada frame (via SetState).
// Não sabe nada sobre input, física ou regras do jogo — só sabe animar.
//
// A animação de choque com o barril (hitSprites) também mora aqui: quem decide QUANDO
// tocar essa animação é o PlayerHealth.cs (Lógica de Jogo), via BlinkHitFrame()/
// BlinkVisibilityOnly()/SetVisible() — este componente só executa, nunca decide.
public class PlayerAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;

    [Tooltip("Sprite de pulo com o personagem desenhado virado pra direita")]
    public Sprite jumpSpriteRight;
    [Tooltip("Sprite de pulo com o personagem desenhado virado pra esquerda (arte própria do professor, não espelhada)")]
    public Sprite jumpSpriteLeft;
    [Tooltip("Sprites de corrida com o personagem desenhado virado pra direita")]
    public Sprite[] runSpritesRight;
    [Tooltip("Sprites de corrida com o personagem desenhado virado pra esquerda (arte própria do professor, não espelhada)")]
    public Sprite[] runSpritesLeft;
    public Sprite[] climbingSprites;
    public Sprite idleSprite;
    public int spriteIndex;
    public int climbingSpriteIndex;

    [Header("Animação de Freio (mudança de direção correndo)")]
    [Tooltip("Mostrado por um instante, virado pro lado de onde ele veio, quando o jogador inverte a direção correndo")]
    public Sprite brakeSpriteRight;
    public Sprite brakeSpriteLeft;
    [Tooltip("Por quanto tempo o quadro de freio fica na tela antes de voltar a animar a corrida normal")]
    public float brakeDuration = 0.08f;
    private bool wasRunning;
    private bool facingRight;
    private float brakeTimer;
    private bool brakeShowRightSprite;

    [Header("Transição no Topo da Escada")]
    [Tooltip("Sprites de transição ao montar/desmontar no topo da escada (dk_sprites_7, dk_sprites_8, dk_sprites_11)")]
    public Sprite[] climbTopSprites;
    [Tooltip("Duração de cada frame da transição no topo da escada")]
    public float climbTopFrameDuration = 0.065f;

    [Header("Animação de choque com barril")]
    public Sprite[] hitSprites; // opcional — sem sprites atribuídos, só pisca sem trocar de sprite
    [Tooltip("Sprite exibido quando o Mario cai derrotado com a auréola (dk_sprites_22)")]
    public Sprite deathSprite;
    private int hitSpriteIndex;

    private bool climbing;
    private bool grounded = true;
    private float horizontalSpeed;
    private float verticalSpeed;

    private float climbTopTimer;
    private bool climbTopReverse;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }

    // Chamado pelo Player.cs a cada frame (Update), depois que ele já decidiu se está
    // escalando, se está no chão e qual a velocidade atual.
    public void SetState(bool climbing, bool grounded, float horizontalSpeed, float verticalSpeed = 0f)
    {
        bool startedClimbing = !this.climbing && climbing;
        this.climbing = climbing;
        this.grounded = grounded;
        this.horizontalSpeed = horizontalSpeed;
        this.verticalSpeed = verticalSpeed;

        if (startedClimbing && climbingSprites != null && climbingSprites.Length > 0 && climbTopTimer <= 0f)
        {
            spriteRenderer.sprite = climbingSprites[climbingSpriteIndex % climbingSprites.Length];
        }
    }

    // Dispara a sequência visual de montar (reverse = false) ou desmontar (reverse = true)
    // no topo da escada usando os sprites clássicos do arcade.
    public void PlayClimbTopTransition(bool reverse = false)
    {
        if (climbTopSprites == null || climbTopSprites.Length == 0)
        {
            return;
        }

        climbTopReverse = reverse;
        climbTopTimer = climbTopSprites.Length * climbTopFrameDuration;
        UpdateClimbTopSprite();
    }

    private void Update()
    {
        if (climbTopTimer > 0f)
        {
            climbTopTimer -= Time.deltaTime;
            if (climbTopTimer > 0f)
            {
                UpdateClimbTopSprite();
            }
        }
    }

    private void UpdateClimbTopSprite()
    {
        if (climbTopSprites == null || climbTopSprites.Length == 0 || !spriteRenderer.enabled)
        {
            return;
        }

        float totalDuration = climbTopSprites.Length * climbTopFrameDuration;
        float elapsed = Mathf.Clamp(totalDuration - climbTopTimer, 0f, totalDuration - 0.0001f);
        int step = Mathf.FloorToInt(elapsed / climbTopFrameDuration);
        int idx = climbTopReverse ? (climbTopSprites.Length - 1 - step) : step;
        idx = Mathf.Clamp(idx, 0, climbTopSprites.Length - 1);

        if (climbTopSprites[idx] != null)
        {
            spriteRenderer.sprite = climbTopSprites[idx];
        }
    }

    // Usado pelo PlayerHealth.cs durante o congelamento do choque com o barril,
    // pra animação de choque não competir pelo sprite com a animação normal.
    public void PauseAnimation()
    {
        climbTopTimer = 0f;
        CancelInvoke(nameof(AnimateSprite));
    }

    public void ResumeAnimation()
    {
        CancelInvoke(nameof(AnimateSprite));
        InvokeRepeating(nameof(AnimateSprite), 0f, 1f / 12f);
    }

    // Alterna visibilidade e, se ficou visível, avança um frame da animação de choque
    // (se houver hitSprites atribuídos). Usado pelo PlayerHealth durante o congelamento.
    public void BlinkHitFrame()
    {
        spriteRenderer.enabled = !spriteRenderer.enabled;

        if (spriteRenderer.enabled && hitSprites != null && hitSprites.Length > 0)
        {
            spriteRenderer.sprite = hitSprites[hitSpriteIndex % hitSprites.Length];
            hitSpriteIndex++;
        }
    }

    // Só alterna visibilidade, sem trocar sprite — usado durante a invencibilidade
    // pós-reset (o Mario já volta a mostrar o sprite normal de movimento, só pisca).
    public void BlinkVisibilityOnly()
    {
        spriteRenderer.enabled = !spriteRenderer.enabled;
    }

    public void SetVisible(bool visible)
    {
        spriteRenderer.enabled = visible;
    }

    public void ResetHitFrame()
    {
        hitSpriteIndex = 0;
    }

    // Usado na vitória (RF16): para o ciclo de animação (senão ele continua folheando os
    // sprites de corrida pra sempre, já que a física congelou mas a animação roda sozinha)
    // e fixa o Mario no sprite parado.
    public void StopAndShowIdle()
    {
        climbTopTimer = 0f;
        CancelInvoke(nameof(AnimateSprite));
        spriteRenderer.flipX = false;
        if (idleSprite != null)
        {
            spriteRenderer.sprite = idleSprite;
        }
    }

    // Exibe o sprite clássico do Mario caído no chão com a auréola (dk_sprites_22).
    // Caso não haja deathSprite atribuído, exibe o último frame de hitSprites como fallback.
    public void ShowDeathSprite()
    {
        spriteRenderer.enabled = true;
        spriteRenderer.flipX = false;
        if (deathSprite != null)
        {
            spriteRenderer.sprite = deathSprite;
        }
        else if (hitSprites != null && hitSprites.Length > 0)
        {
            spriteRenderer.sprite = hitSprites[hitSprites.Length - 1];
        }
    }

    private void AnimateSprite()
    {
        if (climbTopTimer > 0f)
        {
            UpdateClimbTopSprite();
            return;
        }

        if (climbing)
        {
            wasRunning = false;
            brakeTimer = 0f;
            spriteRenderer.flipX = false;
            if (climbingSprites != null && climbingSprites.Length > 0)
            {
                if (Mathf.Abs(verticalSpeed) > 0.01f)
                {
                    climbingSpriteIndex = (climbingSpriteIndex + 1) % climbingSprites.Length;
                }
                spriteRenderer.sprite = climbingSprites[climbingSpriteIndex % climbingSprites.Length];
            }
        }
        else if (!grounded)
        {
            wasRunning = false;
            brakeTimer = 0f;
            bool jumpFacingLeft = Mathf.Approximately(transform.eulerAngles.y, 180f);
            Sprite activeJumpSprite = (jumpFacingLeft && jumpSpriteLeft != null) ? jumpSpriteLeft : jumpSpriteRight;
            spriteRenderer.flipX = jumpFacingLeft && activeJumpSprite == jumpSpriteLeft;
            spriteRenderer.sprite = activeJumpSprite;
        }
        else if (Mathf.Abs(horizontalSpeed) > 0.01f)
        {
            bool movingRight = horizontalSpeed > 0f;
            if (!wasRunning)
            {
                facingRight = movingRight;
                wasRunning = true;
            }
            else if (movingRight != facingRight)
            {
                // Inverteu a direção enquanto corria sem parar: mostra rapidamente o quadro de freio
                // virado pro lado de onde ele veio, antes de voltar a animar a corrida normal.
                brakeShowRightSprite = facingRight;
                brakeTimer = brakeDuration;
                facingRight = movingRight;
            }

            // O Player.cs gira o objeto 180° no eixo Y pra virar o personagem pra esquerda.
            // Como a arte de "correndo pra esquerda" já vem desenhada corretamente (não é um
            // espelho da de direita), usamos flipX pra cancelar essa rotação herdada e evitar
            // que ela saia espelhada de novo (double-flip).
            bool facingLeft = Mathf.Approximately(transform.eulerAngles.y, 180f);

            if (brakeTimer > 0f)
            {
                brakeTimer -= 1f / 12f;
                Sprite brakeSprite = brakeShowRightSprite ? brakeSpriteRight : brakeSpriteLeft;
                if (brakeSprite != null)
                {
                    spriteRenderer.flipX = facingLeft;
                    spriteRenderer.sprite = brakeSprite;
                    return;
                }
            }

            Sprite[] activeRunSprites = (facingLeft && runSpritesLeft != null && runSpritesLeft.Length > 0)
                ? runSpritesLeft
                : runSpritesRight;

            spriteRenderer.flipX = facingLeft && activeRunSprites == runSpritesLeft;

            if (activeRunSprites != null && activeRunSprites.Length > 0)
            {
                spriteIndex++;
                if (spriteIndex >= activeRunSprites.Length)
                {
                    spriteIndex = 0;
                }
                spriteRenderer.sprite = activeRunSprites[spriteIndex];
            }
        }
        else
        {
            wasRunning = false;
            brakeTimer = 0f;
            spriteRenderer.flipX = false;
            spriteRenderer.sprite = idleSprite;
        }
    }
}
