using System.Collections;
using UnityEngine;

// Camada de Apresentação: mostra o número dos pontos (pont_100 / pont_300) no lugar do barril
// ou foguinho que o Mario acabou de pular, estilo arcade. Só escuta o
// PlayerScoreJumpDetector.OnJumpScored — quem decide os pontos é a Lógica de Jogo.
//
// Fica no mesmo GameObject do Mario. O PlayerScoreJumpDetector é adicionado em runtime pelo
// GameManager, por isso a assinatura do evento é feita assim que ele aparecer (Update).
public class JumpScorePopup : MonoBehaviour
{
    [Header("Sprites dos números")]
    public Sprite sprite100;
    public Sprite sprite300;

    [Header("Animação")]
    [Tooltip("Quanto tempo (segundos) o número fica na tela")]
    public float duration = 0.8f;
    [Tooltip("Quanto o número sobe enquanto está na tela, em unidades (1 = 16 px). 0 = fica parado")]
    public float riseDistance = 0.5f;
    [Tooltip("Ajuste da posição em relação ao obstáculo pulado")]
    public Vector3 offset = new Vector3(0f, 0.5f, 0f);
    [Tooltip("Order in Layer do número (acima de barris e do Mario)")]
    public int sortingOrder = 50;
    [Tooltip("Pixels por unidade dos sprites, pra subir de pixel em pixel sem tremer")]
    public int pixelsPerUnit = 16;

    private PlayerScoreJumpDetector detector;

    private void Update()
    {
        if (detector == null)
        {
            detector = GetComponent<PlayerScoreJumpDetector>();
            if (detector != null)
            {
                detector.OnJumpScored += ShowPopup;
            }
        }
    }

    private void OnDestroy()
    {
        if (detector != null)
        {
            detector.OnJumpScored -= ShowPopup;
        }
    }

    private void ShowPopup(int points, Vector3 position)
    {
        Sprite sprite = points >= 300 ? sprite300 : sprite100;
        if (sprite == null)
        {
            return;
        }

        GameObject popup = new GameObject($"Pontos {points}");
        SpriteRenderer spriteRenderer = popup.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.sortingOrder = sortingOrder;

        StartCoroutine(AnimatePopup(popup.transform, position + offset));
    }

    private IEnumerator AnimatePopup(Transform popup, Vector3 start)
    {
        float pixel = 1f / Mathf.Max(pixelsPerUnit, 1);
        float elapsed = 0f;

        while (elapsed < duration && popup != null)
        {
            float t = duration > 0f ? elapsed / duration : 1f;
            Vector3 position = start + Vector3.up * (riseDistance * t);
            position.x = Mathf.Round(position.x / pixel) * pixel;
            position.y = Mathf.Round(position.y / pixel) * pixel;
            popup.position = position;

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (popup != null)
        {
            Destroy(popup.gameObject);
        }
    }
}
