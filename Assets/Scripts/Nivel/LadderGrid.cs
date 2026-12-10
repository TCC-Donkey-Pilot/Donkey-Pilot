using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(BoxCollider2D))]
public class LadderGrid : MonoBehaviour
{
    [Header("Grid Settings")]
    public float height = 3f;
    public int pixelsPerUnit = 16;

    [Header("Sprites")]
    [Tooltip("Escada padrão (escada_1)")]
    public Sprite normalSprite;
    [Tooltip("Variante mais larga (escada_2), usada quando \"Use Thick Variant\" está marcado")]
    public Sprite thickSprite;
    [Tooltip("Marque pra essa escada específica usar a variante mais larga em vez da padrão")]
    public bool useThickVariant;

    private SpriteRenderer spriteRenderer;
    private BoxCollider2D boxCollider;

    private void Awake()
    {
        GenerateLadder();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Delay execution to avoid warnings about modifying components in OnValidate
        UnityEditor.EditorApplication.delayCall -= GenerateLadder;
        UnityEditor.EditorApplication.delayCall += GenerateLadder;
    }

    private void OnDestroy()
    {
        UnityEditor.EditorApplication.delayCall -= GenerateLadder;
    }
#endif

    public void GenerateLadder()
    {
        if (this == null) return;

        spriteRenderer = GetComponent<SpriteRenderer>();
        boxCollider = GetComponent<BoxCollider2D>();

        float pixelSize = 1f / pixelsPerUnit;

        // Snap parent position to the global pixel grid
        Vector3 parentPos = transform.position;
        parentPos.x = Mathf.Round(parentPos.x / pixelSize) * pixelSize;
        parentPos.y = Mathf.Round(parentPos.y / pixelSize) * pixelSize;
        transform.position = parentPos;

        // Reset rotation and scale on parent to guarantee pixel perfection
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        // Snap height to the nearest pixel
        float snappedHeight = Mathf.Round(height / pixelSize) * pixelSize;

        // Configure SpriteRenderer for tiled rendering
        if (spriteRenderer != null)
        {
            Sprite chosenSprite = useThickVariant && thickSprite != null ? thickSprite : normalSprite;
            if (chosenSprite != null)
            {
                spriteRenderer.sprite = chosenSprite;
            }
            spriteRenderer.drawMode = SpriteDrawMode.Tiled;
            spriteRenderer.size = new Vector2(spriteRenderer.size.x, snappedHeight);
        }

        // Configure BoxCollider2D to match the tiled size
        if (boxCollider != null)
        {
            boxCollider.isTrigger = true;
            boxCollider.size = new Vector2(spriteRenderer != null ? spriteRenderer.size.x : 0.625f, snappedHeight);
            boxCollider.offset = Vector2.zero;
        }
    }
}
