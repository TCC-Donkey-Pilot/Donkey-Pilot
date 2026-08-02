using UnityEngine;
using System.Collections;

public class DonkeyKong : MonoBehaviour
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