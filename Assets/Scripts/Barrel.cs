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
            rigidbody.AddForce(collision.transform.right * moveSpeed, ForceMode2D.Impulse);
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