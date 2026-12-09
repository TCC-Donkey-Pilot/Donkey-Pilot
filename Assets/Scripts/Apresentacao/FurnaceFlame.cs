using UnityEngine;

// Camada de Apresentação: acende e anima a chama da fornalha (chama_alta_1/chama_alta_2
// alternando, como se a fornalha estivesse pegando fogo), acionada pela Lógica de Jogo
// (FireballSpawner). Acende de vez na primeira esfera inserida na fornalha (KeepLit) e fica
// visível até a partida reiniciar. Ignite() sozinho (sem KeepLit) ainda acende por
// litDuration segundos e apaga sozinho.
[RequireComponent(typeof(SpriteRenderer))]
public class FurnaceFlame : MonoBehaviour
{
    [Header("Sprites (chama_alta_1 / chama_alta_2)")]
    public Sprite chamaAlta1;
    public Sprite chamaAlta2;
    public float frameRate = 6f;
    [Tooltip("Por quanto tempo (segundos) a chama fica visível depois de acesa, antes de apagar sozinha")]
    public float litDuration = 5f;

    private SpriteRenderer spriteRenderer;
    private bool showingFrame2;

    public event System.Action OnIgnited;
    public event System.Action OnExtinguished;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.enabled = false;
    }

    // Acesa de vez (sem apagar sozinha depois de litDuration) até o próximo Extinguish().
    private bool keepLit;

    // Acende de vez: usado na primeira esfera inserida na fornalha. A partir daí a chama
    // fica sempre visível, até a partida reiniciar (FireballSpawner.ResetSpawner).
    public void KeepLit()
    {
        if (keepLit)
        {
            return;
        }
        keepLit = true;
        Ignite();
    }

    // Acende (ou reacende, reiniciando a contagem) toda vez que um foguinho novo emerge.
    // Se a chama já estiver acesa de vez (KeepLit), não agenda o apagar sozinha.
    public void Ignite()
    {
        spriteRenderer.enabled = true;

        CancelInvoke(nameof(ToggleFrame));
        float interval = 1f / Mathf.Max(frameRate, 1f);
        InvokeRepeating(nameof(ToggleFrame), 0f, interval);

        CancelInvoke(nameof(Extinguish));
        if (!keepLit)
        {
            Invoke(nameof(Extinguish), litDuration);
        }

        OnIgnited?.Invoke();
    }

    public void Extinguish()
    {
        keepLit = false;
        bool wasLit = spriteRenderer != null && spriteRenderer.enabled;
        CancelInvoke(nameof(ToggleFrame));
        CancelInvoke(nameof(Extinguish));
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
        }

        if (wasLit)
        {
            OnExtinguished?.Invoke();
        }
    }

    private void ToggleFrame()
    {
        showingFrame2 = !showingFrame2;
        spriteRenderer.sprite = showingFrame2 ? chamaAlta2 : chamaAlta1;
    }
}
