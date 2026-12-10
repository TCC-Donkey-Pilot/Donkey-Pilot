using UnityEngine;

// Camada de Apresentação: cicla os sprites de rolagem do barril (usados tanto rolando numa
// plataforma quanto caindo — a animação de rolagem continua rodando durante a queda) e cicla
// um segundo conjunto (ladderSprites) enquanto ele desce por uma escada. Quem avisa qual
// estado usar é o Barrel.cs (Lógica de Jogo), chamando SetDescendingLadder() no mesmo ponto
// onde o próprio campo "descendingLadder" muda internamente — este script nunca lê o estado
// do barril sozinho, só reage ao que é dito, seguindo o mesmo padrão já usado em
// PlayerAnimator/DonkeyKongAnimator.
public class BarrelAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    public Sprite[] rollSprites;
    public Sprite[] ladderSprites; // os 2 sprites usados enquanto o barril desce uma escada
    private int spriteIndex;

    private bool descendingLadder;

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

    // Chamado pelo Barrel.cs ao começar/terminar de descer uma escada.
    public void SetDescendingLadder(bool isDescending)
    {
        descendingLadder = isDescending;
    }

    private void AnimateSprite()
    {
        Sprite[] activeSprites = descendingLadder ? ladderSprites : rollSprites;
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
