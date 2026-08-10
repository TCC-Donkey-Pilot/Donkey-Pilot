using UnityEngine;

public class Barrel : MonoBehaviour
{
    private new Rigidbody2D rigidbody;
    private SpriteRenderer spriteRenderer;

    public float moveSpeed = 1f;
    public Sprite[] rollSprites;
    public Sprite[] fallingSprites; 
    private int spriteIndex;
    private int fallingSpriteIndex;
    private bool falling = true; // Começa caindo ao spawnar
    private Vector2 rollDirection = Vector2.zero; // Direção de rolamento calculada

    private void Awake()
    {
        rigidbody = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        // Cria um material de física sem atrito para deslizar suavemente com rotação Z travada
        PhysicsMaterial2D frictionlessMaterial = new PhysicsMaterial2D("FrictionlessBarrel")
        {
            friction = 0f,
            bounciness = 0f
        };
        
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.sharedMaterial = frictionlessMaterial;
        }
    }

    private void OnEnable()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }

    private void FixedUpdate()
    {
        // Se não estiver caindo e tiver uma direção definida, força a velocidade constante ao longo da rampa
        if (!falling && rollDirection != Vector2.zero)
        {
            rigidbody.linearVelocity = rollDirection * moveSpeed;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            falling = false;

            float directionSign = 1f;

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
            rollDirection = Vector2.zero; // Limpa a direção ao cair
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