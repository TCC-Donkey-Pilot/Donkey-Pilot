using UnityEngine;

// Camada de Apresentação: única responsabilidade é decidir qual sprite mostrar,
// a partir de um "estado" simples que o Player.cs empurra a cada frame (via SetState).
// Não sabe nada sobre input, física ou regras do jogo — só sabe animar.
//
// A animação de choque com o barril (hitSprites) continua em Player.cs por enquanto
// (planejada pra sair na Fase 4, junto com o resto de "vida/dano"), por isso esse
// componente expõe PauseAnimation()/ResumeAnimation() pra ela poder pausar/retomar
// o ciclo normal de animação sem precisar conhecer AnimateSprite diretamente.
public class PlayerAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;

    public Sprite jumpSprite;
    public Sprite[] runSprites;
    public Sprite[] climbingSprites;
    public Sprite idleSprite;
    public int spriteIndex;
    public int climbingSpriteIndex;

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

    // Usado pelo Player.cs durante o congelamento/piscar do choque com o barril,
    // pra animação de choque não competir pelo sprite com a animação normal.
    public void PauseAnimation()
    {
        CancelInvoke(nameof(AnimateSprite));
    }

    public void ResumeAnimation()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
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
