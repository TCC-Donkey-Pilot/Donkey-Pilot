using UnityEngine;

// Camada de Apresentação: acende e anima a chama da fornalha (chama_alta_1/chama_alta_2
// alternando, como se a fornalha estivesse pegando fogo), acionada pela Lógica de Jogo
// (FireballSpawner) no instante em que o foguinho emerge. Fica visível por litDuration
// segundos e some sozinha; reacende (reiniciando a contagem) a cada novo foguinho.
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

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.enabled = false;
    }

    // Acende (ou reacende, reiniciando a contagem) toda vez que um foguinho novo emerge
    public void Ignite()
    {
        spriteRenderer.enabled = true;

        CancelInvoke(nameof(ToggleFrame));
        float interval = 1f / Mathf.Max(frameRate, 1f);
        InvokeRepeating(nameof(ToggleFrame), 0f, interval);

        CancelInvoke(nameof(Extinguish));
        Invoke(nameof(Extinguish), litDuration);
    }

    public void Extinguish()
    {
        CancelInvoke(nameof(ToggleFrame));
        CancelInvoke(nameof(Extinguish));
        spriteRenderer.enabled = false;
    }

    private void ToggleFrame()
    {
        showingFrame2 = !showingFrame2;
        spriteRenderer.sprite = showingFrame2 ? chamaAlta2 : chamaAlta1;
    }
}
