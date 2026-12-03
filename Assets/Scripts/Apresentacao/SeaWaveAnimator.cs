using UnityEngine;

// Camada de Apresentação: anima o efeito de ondas do mar na base da tela em loop
// contínuo (de cima para baixo no spritesheet sea_waves.png), sem lógica de gameplay.
[RequireComponent(typeof(SpriteRenderer))]
public class SeaWaveAnimator : MonoBehaviour
{
    [Header("Frames da Animação (ordem de cima para baixo)")]
    public Sprite[] frames;

    [Header("Velocidade")]
    [Range(1f, 30f)]
    public float framesPerSecond = 8f;
    public bool loop = true;

    private SpriteRenderer spriteRenderer;
    private int currentFrame;
    private float timer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        ApplyCurrentFrame();
    }

    private void OnEnable()
    {
        currentFrame = 0;
        timer = 0f;
        ApplyCurrentFrame();
    }

    private void Update()
    {
        if (frames == null || frames.Length <= 1)
        {
            return;
        }

        float frameDuration = 1f / Mathf.Max(1f, framesPerSecond);
        timer += Time.deltaTime;

        while (timer >= frameDuration)
        {
            timer -= frameDuration;
            currentFrame++;

            if (currentFrame >= frames.Length)
            {
                if (loop)
                {
                    currentFrame = 0;
                }
                else
                {
                    currentFrame = frames.Length - 1;
                    break;
                }
            }

            ApplyCurrentFrame();
        }
    }

    private void ApplyCurrentFrame()
    {
        if (spriteRenderer != null && frames != null && frames.Length > 0 && frames[currentFrame] != null)
        {
            spriteRenderer.sprite = frames[currentFrame];
        }
    }
}
