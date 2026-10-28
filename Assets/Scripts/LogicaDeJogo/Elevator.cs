using System.Collections.Generic;
using UnityEngine;

public enum ElevatorDirection
{
    Down, // plataformas descem do motor de cima até o motor de baixo
    Up    // plataformas sobem do motor de baixo até o motor de cima
}

// Camada de Lógica de Jogo: faz as plataformas do elevador andarem pela corda (descendo ou
// subindo, conforme "direction") e voltarem pro começo do percurso sempre que chegam no motor do
// outro lado. Também decide quando o Mario foi esmagado — a reação em si (congelar, piscar,
// resetar) continua sendo do PlayerHealth.cs, igual já acontece com o barril e com a queda no vão.
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(ElevatorShaft))]
public class Elevator : MonoBehaviour
{
    [Header("Plataformas")]
    public GameObject platformPrefab; // Platform.prefab — a mesma viga usada no resto da fase
    [Min(1)]
    public int platformCount = 3; // quantas plataformas ficam no poço ao mesmo tempo, igualmente espaçadas
    [Tooltip("Largura de cada plataforma em unidades (1 = um sprite de viga de 16 px)")]
    public float platformWidth = 1f;

    [Header("Movimento")]
    public ElevatorDirection direction = ElevatorDirection.Down;
    public float speed = 1f; // unidades por segundo

    [Header("Esmagamento do Mario")]
    [Tooltip("Folga pra considerar que o Mario está encostando na plataforma (descendo) ou no motor de cima (subindo), em unidades")]
    public float crushContactTolerance = 0.02f;

    private ElevatorShaft shaft;

    private readonly List<Rigidbody2D> platformBodies = new List<Rigidbody2D>();
    private readonly List<BoxCollider2D> platformColliders = new List<BoxCollider2D>();
    private readonly List<MovingPlatform> platformMovers = new List<MovingPlatform>();

    private float startCenterY; // centro da plataforma encostada no motor onde o percurso começa
    private float endCenterY;   // centro da plataforma encostada no motor onde o percurso termina (ponto de reset)
    private float travelLength;

    private readonly List<Collider2D> crushResults = new List<Collider2D>();
    private ContactFilter2D crushFilter;

    private readonly List<(Collider2D player, Collider2D platform)> ignoredPairs = new List<(Collider2D, Collider2D)>();

    private Vector2 MoveDirection => direction == ElevatorDirection.Up ? Vector2.up : Vector2.down;

    private void Awake()
    {
        shaft = GetComponent<ElevatorShaft>();
        crushFilter = ContactFilter2D.noFilter;
    }

    private void Start()
    {
        if (platformPrefab == null)
        {
            Debug.LogWarning($"{name}: nenhum platformPrefab configurado no Elevator — arraste o Platform.prefab no Inspector.");
            return;
        }

        SpawnPlatforms();
    }

    private void SpawnPlatforms()
    {
        float x = transform.position.x;

        for (int i = 0; i < platformCount; i++)
        {
            GameObject platform = Instantiate(platformPrefab, new Vector3(x, transform.position.y, 0f), Quaternion.identity, transform);
            platform.name = $"Plataforma do Elevador {i + 1}";

            BoxCollider2D platformCollider = platform.GetComponent<BoxCollider2D>();
            SpriteRenderer spriteRenderer = platform.GetComponent<SpriteRenderer>();

            if (spriteRenderer != null)
            {
                spriteRenderer.size = new Vector2(platformWidth, spriteRenderer.size.y);
            }
            platformCollider.size = new Vector2(platformWidth, platformCollider.size.y);

            platformCollider.usedByEffector = false;
            if (platform.GetComponent<SolidGround>() == null)
            {
                platform.AddComponent<SolidGround>();
            }

            Rigidbody2D body = platform.GetComponent<Rigidbody2D>();
            if (body == null)
            {
                body = platform.AddComponent<Rigidbody2D>();
            }
            body.bodyType = RigidbodyType2D.Kinematic;

            MovingPlatform mover = platform.GetComponent<MovingPlatform>();
            if (mover == null)
            {
                mover = platform.AddComponent<MovingPlatform>();
            }

            platformBodies.Add(body);
            platformColliders.Add(platformCollider);
            platformMovers.Add(mover);
        }

        BoxCollider2D reference = platformColliders[0];
        float halfHeight = reference.size.y / 2f;
        float topCenterY = shaft.TravelTopY - halfHeight - reference.offset.y;
        float bottomCenterY = shaft.TravelBottomY + halfHeight - reference.offset.y;
        travelLength = topCenterY - bottomCenterY;

        bool goingUp = direction == ElevatorDirection.Up;
        startCenterY = goingUp ? bottomCenterY : topCenterY;
        endCenterY = goingUp ? topCenterY : bottomCenterY;

        if (travelLength <= 0f)
        {
            Debug.LogWarning($"{name}: o poço do elevador é baixo demais pra plataforma andar — aumente a altura no ElevatorShaft.");
            return;
        }

        float spacing = travelLength / platformCount;
        for (int i = 0; i < platformBodies.Count; i++)
        {
            Vector2 position = new Vector2(x, startCenterY + MoveDirection.y * i * spacing);
            platformBodies[i].position = position;
            platformBodies[i].transform.position = position;
        }
    }

    private void FixedUpdate()
    {
        if (travelLength <= 0f)
        {
            return;
        }

        RestoreIgnoredCollisions();

        float step = speed * Time.fixedDeltaTime;
        float sign = MoveDirection.y;

        for (int i = 0; i < platformBodies.Count; i++)
        {
            Rigidbody2D body = platformBodies[i];
            BoxCollider2D platformCollider = platformColliders[i];
            Vector2 next = body.position + MoveDirection * step;

            bool reachedEnd = (next.y - endCenterY) * sign >= 0f;

            if (direction == ElevatorDirection.Up)
            {
                CheckCrushAgainstTopMotor(platformCollider, step);
            }
            else
            {
                CheckCrushOnMotor(platformCollider, next);
            }

            if (reachedEnd)
            {
                next.y -= sign * travelLength;
                body.position = next;
                platformMovers[i].Velocity = Vector2.zero;

                HandlePlayerAtRespawn(platformCollider, next, step);
            }
            else
            {
                body.MovePosition(next);
                platformMovers[i].Velocity = MoveDirection * speed;
            }
        }
    }

    // DESCENDO — o Mario é esmagado quando uma plataforma descendo atinge ele por cima enquanto
    // ele está apoiado no chão na região do Motor Base (sem ter para onde descer).
    // Como o Motor Base é Trigger (para permitir o Mario caminhar livremente pela plataforma de
    // baixo quando não há plataforma prensando ele), verificamos se ele está no chão (IsGrounded)
    // abaixo da plataforma que desce e na zona do motor inferior.
    private void CheckCrushOnMotor(BoxCollider2D platformCollider, Vector2 platformCenter)
    {
        Vector2 probeCenter = platformCenter + platformCollider.offset;
        Vector2 probeSize = platformCollider.size + Vector2.one * (crushContactTolerance * 2f);

        int amount = Physics2D.OverlapBox(probeCenter, probeSize, 0f, crushFilter, crushResults);
        for (int i = 0; i < amount; i++)
        {
            Collider2D hit = crushResults[i];
            PlayerHealth playerHealth = hit.GetComponent<PlayerHealth>();
            Player player = hit.GetComponent<Player>();
            if (playerHealth == null || player == null)
            {
                continue;
            }

            if (player.IsFrozen)
            {
                IgnorePair(hit, platformCollider);
                continue;
            }

            // Se o Mario está em cima da própria plataforma que está descendo, ele só está viajando nela
            if (player.IsStandingOn(platformCollider) || hit.bounds.center.y >= probeCenter.y)
            {
                continue;
            }

            if (player.IsGrounded && (IsInBottomMotorZone(hit) || IsStandingOnMotor(player)))
            {
                Crush(hit, playerHealth, platformCollider);
            }
        }
    }

    // SUBINDO — o Mario só é esmagado quando as DUAS coisas acontecem ao mesmo tempo:
    //  - ele está em pé em cima desta plataforma (que está subindo); e
    //  - a cabeça dele está encostando no motor de cima.
    private void CheckCrushAgainstTopMotor(BoxCollider2D platformCollider, float step)
    {
        Bounds bounds = platformCollider.bounds;
        Vector2 probeCenter = new Vector2(bounds.center.x, bounds.max.y + crushContactTolerance);
        Vector2 probeSize = new Vector2(bounds.size.x + crushContactTolerance * 2f, crushContactTolerance * 2f);

        int amount = Physics2D.OverlapBox(probeCenter, probeSize, 0f, crushFilter, crushResults);
        for (int i = 0; i < amount; i++)
        {
            Collider2D hit = crushResults[i];
            PlayerHealth playerHealth = hit.GetComponent<PlayerHealth>();
            Player player = hit.GetComponent<Player>();
            if (playerHealth == null || player == null)
            {
                continue;
            }

            if (player.IsFrozen)
            {
                IgnorePair(hit, platformCollider);
                continue;
            }

            if (!player.IsStandingOn(platformCollider))
            {
                continue;
            }

            if (IsTouchingTopMotor(hit, crushContactTolerance + step))
            {
                Crush(hit, playerHealth, platformCollider);
            }
        }
    }

    private void Crush(Collider2D playerCollider, PlayerHealth playerHealth, Collider2D platformCollider)
    {
        IgnorePair(playerCollider, platformCollider);
        playerHealth.HandleCrushed();
    }

    private void HandlePlayerAtRespawn(BoxCollider2D platformCollider, Vector2 platformCenter, float step)
    {
        Vector2 probeCenter = platformCenter + platformCollider.offset;
        float platformTop = probeCenter.y + platformCollider.size.y / 2f;
        float platformBottom = probeCenter.y - platformCollider.size.y / 2f;

        int amount = Physics2D.OverlapBox(probeCenter, platformCollider.size, 0f, crushFilter, crushResults);
        for (int i = 0; i < amount; i++)
        {
            Collider2D hit = crushResults[i];
            Player player = hit.GetComponent<Player>();
            if (player == null)
            {
                continue;
            }

            float feetY = hit.bounds.min.y;
            bool feetInsidePlatform = feetY >= platformBottom - (crushContactTolerance + step) && feetY <= platformTop;

            if (feetInsidePlatform && !player.IsFrozen)
            {
                Physics2D.IgnoreCollision(hit, platformCollider, false);
                ignoredPairs.Remove((hit, platformCollider));

                player.PlaceFeetAt(platformTop);
            }
            else
            {
                IgnorePair(hit, platformCollider);
            }
        }
    }

    private void IgnorePair(Collider2D playerCollider, Collider2D platformCollider)
    {
        Physics2D.IgnoreCollision(playerCollider, platformCollider, true);
        if (!ignoredPairs.Contains((playerCollider, platformCollider)))
        {
            ignoredPairs.Add((playerCollider, platformCollider));
        }
    }

    private void RestoreIgnoredCollisions()
    {
        for (int i = ignoredPairs.Count - 1; i >= 0; i--)
        {
            (Collider2D player, Collider2D platform) = ignoredPairs[i];
            if (player == null || platform == null)
            {
                ignoredPairs.RemoveAt(i);
                continue;
            }

            if (Physics2D.Distance(player, platform).distance <= crushContactTolerance)
            {
                continue;
            }

            Physics2D.IgnoreCollision(player, platform, false);
            ignoredPairs.RemoveAt(i);
        }
    }

    private bool IsStandingOnMotor(Player player)
    {
        foreach (Collider2D motor in shaft.MotorColliders)
        {
            if (player.IsStandingOn(motor))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsInBottomMotorZone(Collider2D playerCollider)
    {
        Collider2D bottomMotor = shaft.BottomMotorCollider;
        if (bottomMotor != null)
        {
            ColliderDistance2D dist = Physics2D.Distance(playerCollider, bottomMotor);
            if (dist.isOverlapped || dist.distance <= crushContactTolerance + 0.15f)
            {
                return true;
            }
        }

        // Fallback caso o Mario esteja com os pés próximos ao nível de TravelBottomY no eixo do poço
        bool alignedX = Mathf.Abs(playerCollider.bounds.center.x - transform.position.x) <= (platformWidth / 2f + playerCollider.bounds.extents.x);
        bool nearBottomY = playerCollider.bounds.min.y <= shaft.TravelBottomY + 0.35f && playerCollider.bounds.max.y >= shaft.TravelBottomY - 0.5f;
        return alignedX && nearBottomY;
    }

    private bool IsTouchingTopMotor(Collider2D playerCollider, float maxDistance)
    {
        Collider2D topMotor = shaft.TopMotorCollider;
        if (topMotor != null)
        {
            return Physics2D.Distance(playerCollider, topMotor).distance <= maxDistance;
        }

        foreach (Collider2D motor in shaft.MotorColliders)
        {
            if (motor == null || motor.bounds.min.y < playerCollider.bounds.center.y)
            {
                continue;
            }

            if (Physics2D.Distance(playerCollider, motor).distance <= maxDistance)
            {
                return true;
            }
        }

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        if (platformColliders.Count == 0)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
        foreach (BoxCollider2D platformCollider in platformColliders)
        {
            Bounds bounds = platformCollider.bounds;
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (crushContactTolerance * 2f));
        }
    }
}
