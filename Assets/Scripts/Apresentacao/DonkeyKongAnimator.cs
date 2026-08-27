using UnityEngine;
using System.Collections;

// Camada de Apresentação: só sabe animar o sprite do Donkey Kong (parado / arremessando).
// Não conhece o Spawner nem nenhum evento do jogo — quem manda tocar a animação é o
// DonkeyKong.cs (Lógica de Jogo), chamando PlayThrowAnimation().
public class DonkeyKongAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    public Sprite idleSprite;
    public Sprite[] throwSprites;
    public float frameRate = 1f / 12f;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Start()
    {
        spriteRenderer.sprite = idleSprite;
    }

    public void PlayThrowAnimation()
    {
        StopAllCoroutines(); // evita sobrepor se for chamado de novo antes de terminar
        StartCoroutine(ThrowAnimationRoutine());
    }

    private IEnumerator ThrowAnimationRoutine()
    {
        foreach (Sprite frame in throwSprites)
        {
            spriteRenderer.sprite = frame;
            yield return new WaitForSeconds(frameRate);
        }

        spriteRenderer.sprite = idleSprite; // volta pro parado ao final
    }
}
