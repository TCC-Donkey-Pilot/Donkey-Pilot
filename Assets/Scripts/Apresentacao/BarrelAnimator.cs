using UnityEngine;

// Camada de Apresentação: só cicla os sprites de rolagem do barril. Diferente do
// PlayerAnimator, o barril não tem estados diferentes de animação (rolando, caindo ou
// descendo escada usam sempre o mesmo ciclo de rollSprites) — por isso não precisa de
// um SetState(); só liga/desliga o ciclo via OnEnable/OnDisable, exatamente como já
// funcionava antes dentro do Barrel.cs.
public class BarrelAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    public Sprite[] rollSprites;
    private int spriteIndex;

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

    private void AnimateSprite()
    {
        if (rollSprites == null || rollSprites.Length == 0)
        {
            return;
        }

        spriteIndex++;
        if (spriteIndex >= rollSprites.Length)
        {
            spriteIndex = 0;
        }
        spriteRenderer.sprite = rollSprites[spriteIndex];
    }
}
