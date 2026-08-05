using UnityEngine;

public class Player : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    public Sprite jumpSprite;
    public Sprite[] runSprites;
    public Sprite[] climbingSprites;
    public Sprite idleSprite;
    public int spriteIndex;
    public int climbingSpriteIndex;

    private new Rigidbody2D rigidbody;
    private Collider2D collider;

    private Collider2D[] results;
    private Vector2 direction;

    public float moveSpeed = 1f;
    public float jumpStrength = 1f;

    private bool grounded;
    private bool nearLadder;
    private bool climbing;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rigidbody = GetComponent<Rigidbody2D>();
        collider = GetComponent<Collider2D>();
        results = new Collider2D[4];
    }

    private void OnEnable()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }
    

    private void CheckCollision()
    {
        nearLadder = false;

        float rayLength = 0.1f;
        float halfWidth = collider.bounds.extents.x * 0.8f;
        float bottomY = collider.bounds.min.y; // bottom of Mario's capsule collider

        // Start rays slightly inside the collider to prevent losing contact on slopes
        Vector2 originLeft = new Vector2(transform.position.x - halfWidth, bottomY + 0.05f);
        Vector2 originRight = new Vector2(transform.position.x + halfWidth, bottomY + 0.05f);

        RaycastHit2D hitLeft = Physics2D.Raycast(originLeft, Vector2.down, rayLength, LayerMask.GetMask("Ground"));
        RaycastHit2D hitRight = Physics2D.Raycast(originRight, Vector2.down, rayLength, LayerMask.GetMask("Ground"));

        grounded = hitLeft.collider != null || hitRight.collider != null;

        // Check for ladder using OverlapBox
        Vector2 size = collider.bounds.size;
        size.y += 0.1f;
        size.x /= 2f;
        int amount = Physics2D.OverlapBoxNonAlloc(transform.position, size, 0f, results);

        for (int i = 0; i < amount; i++)
        {
            GameObject hit = results[i].gameObject;
            if (hit.layer == LayerMask.NameToLayer("Ladder"))
            {
                nearLadder = true;
            }
        }
    }

    private void Update()
{
    CheckCollision();

    float vertical = Input.GetAxis("Vertical");

    // só considera "escalando" se estiver perto da escada E pressionando pra cima/baixo
    climbing = nearLadder && vertical != 0f;

    if (climbing)
    {
        direction.y = vertical * moveSpeed;
    }
    else if (grounded && Input.GetButtonDown("Jump"))
    {
        direction = Vector2.up * jumpStrength;
    }
    else
    {
        direction += Physics2D.gravity * Time.deltaTime;
    }

    direction.x = Input.GetAxis("Horizontal") * moveSpeed;

    if (grounded)
    {
        direction.y = Mathf.Max(direction.y, -1f);
    }

    if (direction.x > 0f)
    {
        transform.eulerAngles = Vector3.zero;
    }
    else if (direction.x < 0f)
    {
        transform.eulerAngles = new Vector3(0f, 180f, 0f);
    }
}

    private void FixedUpdate()
    {
        rigidbody.MovePosition(rigidbody.position + direction * Time.fixedDeltaTime);
    }

    private void AnimateSprite()
    {
        if (climbing)
        {
            climbingSpriteIndex++;
            if (climbingSpriteIndex >= climbingSprites.Length)
            {
                climbingSpriteIndex = 0;
            }
            spriteRenderer.sprite = climbingSprites[climbingSpriteIndex];
        }else if (!grounded)
        {
            spriteRenderer.sprite = jumpSprite; // novo
        }
        else if (Mathf.Abs(direction.x) > 0.01f)
        {
            spriteIndex++;
            if (spriteIndex >= runSprites.Length)
            {
                spriteIndex = 0;
            }
            spriteRenderer.sprite = runSprites[spriteIndex];
        }
        else
        {
            spriteRenderer.sprite = idleSprite; // novo: cobre o estado parado
        }
    }
}
