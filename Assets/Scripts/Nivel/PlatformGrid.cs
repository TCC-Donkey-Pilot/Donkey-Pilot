using UnityEngine;

[ExecuteAlways]
[SelectionBase]
public class PlatformGrid : MonoBehaviour
{
    [Header("Sprite Settings")]
    public Sprite girderSprite;
    public Color spriteColor = Color.white;
    public Material spriteMaterial;
    public int sortingOrder = -1;

    [Header("Grid Settings")]
    public float width = 10f;
    public int pixelsPerUnit = 16;

    private void Awake()
    {
        // Generate on play/load
        GeneratePlatform();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Delay execution to avoid warnings about modifying hierarchy in OnValidate
        UnityEditor.EditorApplication.delayCall -= GeneratePlatform;
        UnityEditor.EditorApplication.delayCall += GeneratePlatform;
    }

    private void OnDestroy()
    {
        UnityEditor.EditorApplication.delayCall -= GeneratePlatform;
    }
#endif

    public void GeneratePlatform()
    {
        if (this == null) return;

        float pixelSize = 1f / pixelsPerUnit;

        // Snap parent position to the global pixel grid
        Vector3 parentPos = transform.position;
        parentPos.x = Mathf.Round(parentPos.x / pixelSize) * pixelSize;
        parentPos.y = Mathf.Round(parentPos.y / pixelSize) * pixelSize;
        transform.position = parentPos;

        // Reset scale to 1 (to prevent girder stretching), but KEEP the rotation!
        transform.localScale = Vector3.one;

        // Clean up old generated children
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child.name.StartsWith("Girder_"))
            {
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        if (girderSprite == null) return;

        // Get dimensions of the sprite in units
        float girderWidth = girderSprite.rect.width / girderSprite.pixelsPerUnit;
        float girderHeight = girderSprite.rect.height / girderSprite.pixelsPerUnit;

        // Calculate number of girders needed to cover the width
        int numGirders = Mathf.Max(1, Mathf.RoundToInt(width / girderWidth));

        // Spawn and position each girder segment
        for (int i = 0; i < numGirders; i++)
        {
            float t = numGirders > 1 ? (float)i / (numGirders - 1) : 0f;

            // Calculate local horizontal position aligned from 0 to width
            float startLocalX = girderWidth / 2f;
            float endLocalX = width - girderWidth / 2f;
            float localX = Mathf.Lerp(startLocalX, endLocalX, t);

            // Create child girder GameObject
            GameObject girder = new GameObject("Girder_" + i);
            girder.transform.SetParent(transform);

            // Compute world position (using parent's rotated transform) and snap it to the global pixel grid
            Vector3 worldPos = transform.TransformPoint(new Vector3(localX, 0f, 0f));
            worldPos.x = Mathf.Round(worldPos.x / pixelSize) * pixelSize;
            worldPos.y = Mathf.Round(worldPos.y / pixelSize) * pixelSize;

            girder.transform.position = worldPos;
            
            // Crucial: Set child world rotation to identity so the sprite pixels are never rotated!
            girder.transform.rotation = Quaternion.identity;
            girder.transform.localScale = Vector3.one;

            // Setup SpriteRenderer
            SpriteRenderer sr = girder.AddComponent<SpriteRenderer>();
            sr.sprite = girderSprite;
            sr.color = spriteColor;
            if (spriteMaterial != null)
            {
                sr.material = spriteMaterial;
            }
            sr.sortingOrder = sortingOrder;

            // Flip the girder sprite horizontally if the platform points left
            sr.flipX = transform.right.x < 0f;
        }

        // Setup PlatformEffector2D for native one-way collisions
        PlatformEffector2D effector = GetComponent<PlatformEffector2D>();
        if (effector == null)
        {
            effector = gameObject.AddComponent<PlatformEffector2D>();
        }
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.rotationalOffset = 0f;
        effector.surfaceArc = 150f; // Ignore side/edge collisions (only register top landing)

        // Setup EdgeCollider2D
        EdgeCollider2D edgeCollider = GetComponent<EdgeCollider2D>();
        if (edgeCollider == null)
        {
            edgeCollider = gameObject.AddComponent<EdgeCollider2D>();
        }

        // Configure smooth slope points in local space (since the collider is on the parent,
        // it will automatically rotate with the parent!)
        Vector2[] points = new Vector2[2];
        points[0] = new Vector2(0f, girderHeight / 2f);
        points[1] = new Vector2(width, girderHeight / 2f);
        edgeCollider.points = points;
        edgeCollider.isTrigger = false;
        edgeCollider.usedByEffector = true;

        // Remove BoxCollider2D if it exists from the old setup
        BoxCollider2D boxCollider = GetComponent<BoxCollider2D>();
        if (boxCollider != null)
        {
            if (Application.isPlaying)
            {
                Destroy(boxCollider);
            }
            else
            {
                DestroyImmediate(boxCollider);
            }
        }

        // Remove SpriteRenderer on parent if it exists (so it doesn't render a duplicate rotated girder at the start)
        SpriteRenderer parentSr = GetComponent<SpriteRenderer>();
        if (parentSr != null)
        {
            // Absorb settings if they are not already set in the Inspector
            if (girderSprite == null) girderSprite = parentSr.sprite;
            if (spriteColor == Color.white) spriteColor = parentSr.color;
            if (spriteMaterial == null) spriteMaterial = parentSr.sharedMaterial;
            if (sortingOrder == -1) sortingOrder = parentSr.sortingOrder;

            if (Application.isPlaying)
            {
                Destroy(parentSr);
            }
            else
            {
                DestroyImmediate(parentSr);
            }
        }
    }
}
