using UnityEngine;

public class Barrel : MonoBehaviour
{
    private new Rigidbody2D rigidbody;
    private SpriteRenderer spriteRenderer;

    public float moveSpeed = 1f;
    public Sprite[] rollSprites;
    public Sprite[] fallingSprites; 
    private int spriteIndex;
    private int fallingSpriteIndex; // novo
    private bool falling;

    private void Awake()
    {
        rigidbody = GetComponent<Rigidbody2D>();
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

    private void OnCollisionEnter2D(Collision2D collision)
{
    if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
    {
        falling = false;

        float directionSign = 1f;
        Vector2 rollDirection = Vector2.right;

        PlatformGrid platform = collision.gameObject.GetComponent<PlatformGrid>();
        if (platform != null)
        {
            // Downhill direction is the direction along the platform's surface where world Y decreases
            rollDirection = (platform.transform.right.y < 0f) ? (Vector2)platform.transform.right : (Vector2)(-platform.transform.right);
        }
        else
        {
            // Fallback for non-PlatformGrid ground
            Vector2 normal = collision.GetContact(0).normal;
            if (normal.x < -0.01f)
            {
                directionSign = -1f; // Slanted down-left: roll left
            }
            else if (normal.x > 0.01f)
            {
                directionSign = 1f;  // Slanted down-right: roll right
            }
            else
            {
                // Flat surface: maintain current horizontal roll direction, default to right
                directionSign = rigidbody.linearVelocity.x >= 0f ? 1f : -1f;
            }

            rollDirection = new Vector2(normal.y * directionSign, -normal.x * directionSign);
        }

        // Set velocity directly to prevent runaway acceleration from multiple quick collision bounces
        rigidbody.linearVelocity = rollDirection * moveSpeed;
    }
}

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            falling = true;
        }
    }

    private void AnimateSprite()
    {
        if (falling)
        {
            fallingSpriteIndex++;
            if (fallingSpriteIndex >= fallingSprites.Length)
            {
                fallingSpriteIndex = 0;
            }
            spriteRenderer.sprite = fallingSprites[fallingSpriteIndex];
        }
        else
        {
            spriteIndex++;
            if (spriteIndex >= rollSprites.Length)
            {
                spriteIndex = 0;
            }
            spriteRenderer.sprite = rollSprites[spriteIndex];
        }
    }
}