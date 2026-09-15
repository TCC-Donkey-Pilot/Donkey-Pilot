using UnityEngine;

// Camada de Apresentação: gerencia a alternância dos sprites do foguinho (chama
// ativa ondulando no chão e sprites específicos de subida/descida de escada).
// Se nenhum sprite de escada for configurado, reutiliza automaticamente os sprites normais.
public class FireballAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;

    [Header("Sprites de Animação")]
    public Sprite[] fireSprites;    // ciclo de sprites da chama no chão/andando
    public Sprite[] ladderSprites;  // sprites usados enquanto o foguinho escala escadas (opcional)
    public float frameRate = 8f;    // taxa de quadros da animação

    private int spriteIndex;
    private bool climbingLadder;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        }
    }

    private void OnEnable()
    {
        float interval = 1f / Mathf.Max(frameRate, 1f);
        InvokeRepeating(nameof(AnimateSprite), interval, interval);
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(AnimateSprite));
    }

    // Chamado pela Lógica de Jogo (Fireball.cs) para atualizar o estado visual
    public void SetClimbing(bool isClimbing)
    {
        if (climbingLadder != isClimbing)
        {
            climbingLadder = isClimbing;
            spriteIndex = 0;
        }
    }

    // Ajusta a orientação horizontal do sprite (espelha no eixo Y conforme a direção)
    public void SetDirection(float directionX)
    {
        if (directionX > 0.01f)
        {
            transform.eulerAngles = Vector3.zero;
        }
        else if (directionX < -0.01f)
        {
            transform.eulerAngles = new Vector3(0f, 180f, 0f);
        }
    }

    private void AnimateSprite()
    {
        // Se houver sprites de escada atribuídos e estiver escalando, usa eles; senão faz fallback para os sprites da chama
        Sprite[] activeSprites = (climbingLadder && ladderSprites != null && ladderSprites.Length > 0) 
            ? ladderSprites 
            : fireSprites;

        if (activeSprites == null || activeSprites.Length == 0)
        {
            return;
        }

        spriteIndex++;
        if (spriteIndex >= activeSprites.Length)
        {
            spriteIndex = 0;
        }

        spriteRenderer.sprite = activeSprites[spriteIndex];
    }
}
