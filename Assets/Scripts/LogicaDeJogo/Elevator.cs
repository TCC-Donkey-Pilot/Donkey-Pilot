using System.Collections.Generic;
using UnityEngine;

// Camada de Lógica de Jogo: faz as plataformas do elevador descerem pela corda e voltarem pro
// topo sempre que chegam no motor de baixo. Também decide quando o Mario foi esmagado por uma
// plataforma — a reação em si (congelar, piscar, resetar) continua sendo do PlayerHealth.cs,
// igual já acontece com o barril e com a queda no vão.
//
// Onde o percurso começa e termina vem do ElevatorShaft.cs (Nivel), no mesmo GameObject.
// As plataformas são instâncias normais do Platform.prefab, criadas só ao dar Play. Cada uma
// ganha um Rigidbody2D Kinematic (pra física tratar o movimento de um collider que anda) e um
// MovingPlatform (pra o Player.cs carregar o Mario junto quando ele estiver em cima).
//
// Diferente das plataformas normais da fase, as do elevador são SÓLIDAS por todos os lados: o
// Mario bate a cabeça nelas e não consegue atravessar por baixo. Sem isso, pulando do motor de
// baixo no momento certo, ele atravessava a plataforma que vinha descendo e subia nela.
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
    public float speed = 1f; // unidades por segundo, só pra baixo por enquanto

    [Header("Esmagamento do Mario")]
    [Tooltip("Folga em volta da plataforma pra considerar que o Mario está encostando nela (em unidades)")]
    public float crushContactTolerance = 0.02f;

    private ElevatorShaft shaft;

    private readonly List<Rigidbody2D> platformBodies = new List<Rigidbody2D>();
    private readonly List<BoxCollider2D> platformColliders = new List<BoxCollider2D>();
    private readonly List<MovingPlatform> platformMovers = new List<MovingPlatform>();

    private float startCenterY; // centro da plataforma encostada no motor de cima
    private float endCenterY;   // centro da plataforma encostada no motor de baixo (ponto de reset)
    private float travelLength;

    private readonly List<Collider2D> crushResults = new List<Collider2D>();
    private ContactFilter2D crushFilter;

    // Pares (Mario, plataforma) com a colisão desligada por causa de um esmagamento. Como as
    // plataformas do elevador são SolidGround, o Player.cs não religa essa colisão sozinho —
    // então o próprio Elevator religa assim que os dois deixam de se encostar.
    private readonly List<(Collider2D player, Collider2D platform)> ignoredCrushPairs = new List<(Collider2D, Collider2D)>();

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

            // Ajusta a largura mantendo a altura original da viga (o sprite está em modo Tiled)
            if (spriteRenderer != null)
            {
                spriteRenderer.size = new Vector2(platformWidth, spriteRenderer.size.y);
            }
            platformCollider.size = new Vector2(platformWidth, platformCollider.size.y);

            // Tira o "só por cima" das duas formas que ele existe nas plataformas:
            //  - o PlatformEffector2D do Platform.prefab (one way), que deixa passar por baixo;
            //  - a lógica do Player.cs, que desliga a colisão com plataformas enquanto o Mario
            //    está no ar — o SolidGround faz o Player.cs deixar esta plataforma de fora.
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

        // O percurso é calculado com a altura real do collider da viga, pra plataforma encostar
        // exatamente na base do motor de cima e no topo do motor de baixo.
        BoxCollider2D reference = platformColliders[0];
        float halfHeight = reference.size.y / 2f;
        startCenterY = shaft.TravelTopY - halfHeight - reference.offset.y;
        endCenterY = shaft.TravelBottomY + halfHeight - reference.offset.y;
        travelLength = startCenterY - endCenterY;

        if (travelLength <= 0f)
        {
            Debug.LogWarning($"{name}: o poço do elevador é baixo demais pra plataforma andar — aumente a altura no ElevatorShaft.");
            return;
        }

        // Distribui as plataformas igualmente pelo percurso; como o reset devolve exatamente
        // travelLength pra cima, esse espaçamento se mantém pra sempre.
        float spacing = travelLength / platformCount;
        for (int i = 0; i < platformBodies.Count; i++)
        {
            Vector2 position = new Vector2(x, startCenterY - i * spacing);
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

        RestoreCrushCollisions();

        float step = speed * Time.fixedDeltaTime;

        for (int i = 0; i < platformBodies.Count; i++)
        {
            Rigidbody2D body = platformBodies[i];
            Vector2 next = body.position + Vector2.down * step;
            bool reachedEnd = next.y <= endCenterY;

            CheckCrush(platformColliders[i], next);

            if (reachedEnd)
            {
                // Chegou no motor de baixo: volta pro topo. A "sobra" do passo é mantida
                // (em vez de ir exatamente pra startCenterY) pra não bagunçar o espaçamento.
                // Posição direta, não MovePosition — senão a física "arrastaria" a plataforma
                // pelo poço inteiro nesse passo, atropelando o que estivesse no caminho.
                next.y += travelLength;
                body.position = next;
                platformMovers[i].Velocity = Vector2.zero; // nesse passo ela teleporta, não carrega ninguém
            }
            else
            {
                body.MovePosition(next);
                platformMovers[i].Velocity = Vector2.down * speed;
            }
        }
    }

    // O Mario só é esmagado quando as DUAS coisas acontecem ao mesmo tempo:
    //  - ele está em pé em cima de um motor do elevador (collider do ElevatorShaft.cs); e
    //  - ele está encostando na plataforma — seja a base dela pegando na cabeça, seja a lateral.
    // Encostar na plataforma em qualquer outra situação (no chão comum ao lado do poço, pulando,
    // em cima de outra plataforma) não mata.
    private void CheckCrush(BoxCollider2D platformCollider, Vector2 platformCenter)
    {
        // Área da própria plataforma (na posição pra onde ela vai neste passo), com uma folga
        // pequena em volta pra contar também o Mario que está só encostando, sem sobrepor.
        Vector2 probeCenter = platformCenter + platformCollider.offset;
        Vector2 probeSize = platformCollider.size + Vector2.one * (crushContactTolerance * 2f);

        int amount = Physics2D.OverlapBox(probeCenter, probeSize, 0f, crushFilter, crushResults);
        for (int i = 0; i < amount; i++)
        {
            Collider2D hit = crushResults[i];
            PlayerHealth playerHealth = hit.GetComponent<PlayerHealth>();
            if (playerHealth == null)
            {
                continue;
            }

            Player player = hit.GetComponent<Player>();
            if (player == null || !IsStandingOnMotor(player))
            {
                continue;
            }

            // Solta a colisão física com essa plataforma: ela continua descendo durante a
            // animação de morte e, sem isso, empurraria o Mario pra dentro do motor.
            Physics2D.IgnoreCollision(hit, platformCollider, true);
            if (!ignoredCrushPairs.Contains((hit, platformCollider)))
            {
                ignoredCrushPairs.Add((hit, platformCollider));
            }

            playerHealth.HandleCrushed();
        }
    }

    // Religa a colisão Mario x plataforma desligada no esmagamento assim que eles não estão mais
    // se encostando (a plataforma já passou por ele, ou ele já foi resetado pro início). Religar
    // antes disso faria a física empurrar o Mario pra fora da plataforma de uma vez só.
    private void RestoreCrushCollisions()
    {
        for (int i = ignoredCrushPairs.Count - 1; i >= 0; i--)
        {
            (Collider2D player, Collider2D platform) = ignoredCrushPairs[i];
            if (player == null || platform == null)
            {
                ignoredCrushPairs.RemoveAt(i);
                continue;
            }

            if (Physics2D.Distance(player, platform).distance <= crushContactTolerance)
            {
                continue;
            }

            Physics2D.IgnoreCollision(player, platform, false);
            ignoredCrushPairs.RemoveAt(i);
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

    private void OnDrawGizmosSelected()
    {
        if (platformColliders.Count == 0)
        {
            return;
        }

        // Área de contato de cada plataforma usada no esmagamento (só em Play, com o elevador selecionado)
        Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
        foreach (BoxCollider2D platformCollider in platformColliders)
        {
            Bounds bounds = platformCollider.bounds;
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (crushContactTolerance * 2f));
        }
    }
}
