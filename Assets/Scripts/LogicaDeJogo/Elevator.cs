using System.Collections.Generic;
using UnityEngine;

public enum ElevatorDirection
{
    Down, // plataformas descem do motor de cima até o motor de baixo
    Up    // plataformas sobem do motor de baixo até o motor de cima
}

// Camada de Lógica de Jogo: faz as plataformas do elevador andarem pela corda (descendo ou
// subindo, conforme "direction") emergindo gradualmente de dentro do motor de origem e entrando
// por completo no motor de destino antes de reiniciar o ciclo.
// Também gerencia a colisão seletiva com o Mario:
// - Se o Mario está na plataforma do meio (ou no ar) e uma plataforma descendo encosta nele por
//   cima, a colisão física é ignorada para não empurrá-lo para baixo nem matá-lo.
// - O Mario só é esmagado se for prensado contra a base do elevador (descendo) ou contra o
//   motor superior (subindo).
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
    [Min(0f)]
    [Tooltip("Espaço a mais entre uma plataforma e a próxima, em unidades (1 = 16 px). 0 = igualmente espaçadas no poço (como antes). Com valor maior, cada plataforma espera escondida dentro do motor antes de sair de novo, então em alguns momentos aparece só uma no poço")]
    public float extraSpacing = 0f;

    [Header("Movimento")]
    public ElevatorDirection direction = ElevatorDirection.Down;
    public float speed = 1f; // unidades por segundo

    [Header("Esmagamento do Mario")]
    [Tooltip("Folga pra considerar que o Mario está encostando na plataforma (descendo) ou no motor de cima (subindo), em unidades")]
    public float crushContactTolerance = 0.02f;

    public IReadOnlyList<BoxCollider2D> PlatformColliders => platformColliders;

    private ElevatorShaft shaft;

    private readonly List<Rigidbody2D> platformBodies = new List<Rigidbody2D>();
    private readonly List<BoxCollider2D> platformColliders = new List<BoxCollider2D>();
    private readonly List<MovingPlatform> platformMovers = new List<MovingPlatform>();

    private float startCenterY; // centro da plataforma 100% embutida no motor onde o percurso começa
    private float endCenterY;   // centro da plataforma 100% embutida no motor onde o percurso termina (ponto de reset)
    private float travelLength;

    // Espera escondida no motor de origem antes de sair de novo (só quando extraSpacing > 0).
    private float waitLength;                                   // em unidades de percurso
    private readonly List<float> waitTimers = new List<float>(); // segundos restantes, por plataforma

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
                spriteRenderer.sortingOrder = shaft.sortingOrder - 1;
                spriteRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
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

            // Garante que barris existentes não colidam com a plataforma do elevador
            IgnoreCollisionsWithBarrels(platformCollider);
        }

        // O Motor Base agora é uma plataforma "só por cima" de verdade (ver ElevatorShaft.cs),
        // então barris também precisam ignorá-lo, igual já ignoram as plataformas do elevador.
        if (shaft.BottomMotorCollider != null)
        {
            IgnoreCollisionsWithBarrels(shaft.BottomMotorCollider);
        }

        BoxCollider2D reference = platformColliders[0];
        float halfHeight = reference.size.y / 2f;

        // O percurso começa com a plataforma 100% dentro do motor inicial e termina apenas
        // quando ela passou inteira para dentro do motor final:
        // - topCenterY: borda inferior da plataforma alinhada com TravelTopY (base do motor de cima)
        // - bottomCenterY: borda superior da plataforma alinhada com TravelBottomY (topo do motor de baixo)
        float topCenterY = shaft.TravelTopY + halfHeight - reference.offset.y;
        float bottomCenterY = shaft.TravelBottomY - halfHeight - reference.offset.y;
        travelLength = topCenterY - bottomCenterY;

        bool goingUp = direction == ElevatorDirection.Up;
        startCenterY = goingUp ? bottomCenterY : topCenterY;
        endCenterY = goingUp ? topCenterY : bottomCenterY;

        if (travelLength <= 0f)
        {
            Debug.LogWarning($"{name}: o poço do elevador é baixo demais pra plataforma andar — aumente a altura no ElevatorShaft.");
            return;
        }

        // O ciclo de cada plataforma = percurso visível + espera escondida no motor de origem.
        // Com extraSpacing = 0 não há espera e as posições são exatamente as de antes.
        float spacing = travelLength / platformCount + extraSpacing;
        float loopLength = spacing * platformCount;
        waitLength = loopLength - travelLength;

        waitTimers.Clear();
        for (int i = 0; i < platformBodies.Count; i++)
        {
            float distance = i * spacing;
            float wait = 0f;
            if (distance >= travelLength)
            {
                // Começa ainda esperando dentro do motor (o que falta do ciclo pra ela sair).
                wait = (loopLength - distance) / Mathf.Max(speed, 0.0001f);
                distance = 0f;
            }

            Vector2 position = new Vector2(x, startCenterY + MoveDirection.y * distance);
            platformBodies[i].position = position;
            platformBodies[i].transform.position = position;
            waitTimers.Add(wait);
        }
    }

    private void FixedUpdate()
    {
        if (travelLength <= 0f)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State == GameState.WaitingForFirstBarrel)
        {
            for (int i = 0; i < platformMovers.Count; i++)
            {
                platformMovers[i].Velocity = Vector2.zero;
            }
            return;
        }

        RestoreIgnoredCollisions();

        float step = speed * Time.fixedDeltaTime;
        float sign = MoveDirection.y;

        for (int i = 0; i < platformBodies.Count; i++)
        {
            // Esperando escondida no motor de origem (só com extraSpacing > 0): parada.
            if (waitTimers[i] > 0f)
            {
                waitTimers[i] -= Time.fixedDeltaTime;
                platformMovers[i].Velocity = Vector2.zero;
                continue;
            }

            Rigidbody2D body = platformBodies[i];
            BoxCollider2D platformCollider = platformColliders[i];
            Vector2 next = body.position + MoveDirection * step;

            bool reachedEnd = (next.y - endCenterY) * sign >= 0f;

            if (direction == ElevatorDirection.Up)
            {
                CheckAscendingPlatformContacts(platformCollider, next, step);
            }
            else
            {
                CheckDescendingPlatformContacts(platformCollider, next, step);
            }

            if (reachedEnd)
            {
                if (waitLength > 0.0001f)
                {
                    // Volta pro motor de origem e espera lá antes de sair de novo.
                    next.y = startCenterY;
                    waitTimers[i] = waitLength / Mathf.Max(speed, 0.0001f);
                }
                else
                {
                    next.y -= sign * travelLength;
                }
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

    // DESCENDO:
    // - Se o Mario está em cima desta plataforma, ele viaja nela até o topo da plataforma
    //   mergulhar no nível do piso inferior (TravelBottomY).
    // - Se a plataforma encosta no Mario por cima (pés dele abaixo do topo da plataforma):
    //   - Caso ele esteja apoiado no chão na zona do Motor Base, é esmagado (perde vida).
    //   - Caso contrário (ex: ele está na plataforma do meio ou pulando), ignoramos a colisão
    //     física com esta plataforma para que ela passe sem empurrá-lo para baixo e sem matá-lo.
    private void CheckDescendingPlatformContacts(BoxCollider2D platformCollider, Vector2 platformCenter, float step)
    {
        Vector2 probeCenter = platformCenter + platformCollider.offset;
        float platformTop = probeCenter.y + platformCollider.size.y / 2f;
        float platformBottom = probeCenter.y - platformCollider.size.y / 2f;

        Vector2 probeSize = new Vector2(
            platformCollider.size.x + crushContactTolerance * 2f,
            platformCollider.size.y + (crushContactTolerance + step + 0.04f) * 2f
        );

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

            float feetY = hit.bounds.min.y;
            float platformLeft = probeCenter.x - platformCollider.size.x / 2f;
            float platformRight = probeCenter.x + platformCollider.size.x / 2f;
            bool horizontallySupported = hit.bounds.max.x > platformLeft + 0.06f && hit.bounds.min.x < platformRight - 0.06f;

            bool isStandingOnThisPlatform = player.IsStandingOn(platformCollider) ||
                (horizontallySupported && player.VerticalVelocity <= 0.05f && feetY >= platformTop - (crushContactTolerance + step + 0.05f) && hit.bounds.center.y > platformTop);

            if (isStandingOnThisPlatform)
            {
                // Quando a plataforma que desce entra no motor inferior e seu topo chega ao nível
                // do piso (TravelBottomY), apoia o Mario no piso e libera a plataforma para sumir no motor.
                if (platformTop <= shaft.TravelBottomY + 0.02f)
                {
                    player.PlaceFeetAt(shaft.TravelBottomY);
                    IgnorePair(hit, platformCollider);
                }
                continue;
            }

            // O Mario está abaixo da superfície superior desta plataforma que desce:
            // Só esmaga se a plataforma estiver vindo por cima dele E ele estiver na base do elevador.
            bool platformComingFromAbove = probeCenter.y > hit.bounds.center.y && platformBottom >= shaft.TravelBottomY + 0.08f;
            bool inBottomMotorCrushZone = player.IsGrounded && (IsInBottomMotorZone(hit) || IsStandingOnMotor(player));

            if (platformComingFromAbove && inBottomMotorCrushZone)
            {
                Crush(hit, playerHealth, platformCollider);
            }
            else
            {
                // Está na plataforma do meio (ou no ar): atravessa sem empurrar o Mario para baixo!
                IgnorePair(hit, platformCollider);
            }
        }
    }

    // SUBINDO:
    // - Se o Mario está em pé sobre a plataforma que sobe e sua cabeça encosta no Motor Topo, é esmagado.
    // - Se a plataforma está emergindo do Motor Base e os pés do Mario estão próximos do topo dela,
    //   coloca o Mario suavemente em cima dela.
    // - Se a plataforma encosta no Mario por baixo/lado enquanto os pés dele estão abaixo do topo
    //   da plataforma, ignora a colisão para não empurrá-lo.
    private void CheckAscendingPlatformContacts(BoxCollider2D platformCollider, Vector2 platformCenter, float step)
    {
        Vector2 probeCenter = platformCenter + platformCollider.offset;
        float platformTop = probeCenter.y + platformCollider.size.y / 2f;

        Vector2 probeSize = new Vector2(
            platformCollider.size.x + crushContactTolerance * 2f,
            platformCollider.size.y + (crushContactTolerance + step + 0.04f) * 2f
        );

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

            float feetY = hit.bounds.min.y;
            float platformLeft = probeCenter.x - platformCollider.size.x / 2f;
            float platformRight = probeCenter.x + platformCollider.size.x / 2f;
            bool horizontallySupported = hit.bounds.max.x > platformLeft + 0.06f && hit.bounds.min.x < platformRight - 0.06f;
            bool risingFasterThanPlatform = player.VerticalVelocity > speed + 0.1f;

            bool isStandingOnThisPlatform = player.IsStandingOn(platformCollider) ||
                (horizontallySupported && !risingFasterThanPlatform && feetY >= platformTop - (crushContactTolerance + step + 0.06f) && hit.bounds.center.y > platformTop);

            if (isStandingOnThisPlatform)
            {
                if (IsTouchingTopMotor(hit, crushContactTolerance + step))
                {
                    Crush(hit, playerHealth, platformCollider);
                }
                else if (!player.IsStandingOn(platformCollider) && horizontallySupported && !risingFasterThanPlatform && feetY <= platformTop + 0.02f)
                {
                    Physics2D.IgnoreCollision(hit, platformCollider, false);
                    ignoredPairs.Remove((hit, platformCollider));
                    player.PlaceFeetAt(platformTop);
                }
            }
            else
            {
                IgnorePair(hit, platformCollider);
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
            bool feetInsidePlatform = direction == ElevatorDirection.Up &&
                feetY >= platformBottom - (crushContactTolerance + step) &&
                feetY <= platformTop + (crushContactTolerance + step);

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

    private void IgnoreCollisionsWithBarrels(Collider2D platformCollider)
    {
        Barrel[] barrels = FindObjectsByType<Barrel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Barrel barrel in barrels)
        {
            Collider2D barrelCol = barrel.GetComponent<Collider2D>();
            if (barrelCol != null)
            {
                Physics2D.IgnoreCollision(barrelCol, platformCollider, true);
            }
        }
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
