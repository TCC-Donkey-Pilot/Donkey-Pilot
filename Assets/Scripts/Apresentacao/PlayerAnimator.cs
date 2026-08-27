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

    public Sprite jumpSprite;
    public Sprite[] runSprites;
    public Sprite[] climbingSprites;
    public Sprite idleSprite;
    public int spriteIndex;
    public int climbingSpriteIndex;

    [Header("Animação de choque com barril")]
    public Sprite[] hitSprites; // opcional — sem sprites atribuídos, só pisca sem trocar de sprite
    private int hitSpriteIndex;

    private bool climbing;
    private bool grounded;
    private float horizontalSpeed;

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
    // escalando, se está no chão e qual a velocidade horizontal atual.
    public void SetState(bool climbing, bool grounded, float horizontalSpeed)
    {
        this.climbing = climbing;
        this.grounded = grounded;
        this.horizontalSpeed = horizontalSpeed;
    }

    // Usado pelo PlayerHealth.cs durante o congelamento do choque com o barril,
    // pra animação de choque não competir pelo sprite com a animação normal.
    public void PauseAnimation()
    {
        CancelInvoke(nameof(AnimateSprite));
    }

    public void ResumeAnimation()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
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
        }
        else if (!grounded)
        {
            spriteRenderer.sprite = jumpSprite;
        }
        else if (Mathf.Abs(horizontalSpeed) > 0.01f)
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
            spriteRenderer.sprite = idleSprite;
        }
    }
}
