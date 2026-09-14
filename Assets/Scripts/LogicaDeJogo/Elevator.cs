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
//
// Onde o percurso começa e termina vem do ElevatorShaft.cs (Nivel), no mesmo GameObject.
// As plataformas são instâncias normais do Platform.prefab, criadas só ao dar Play. Cada uma
// ganha um Rigidbody2D Kinematic (pra física tratar o movimento de um collider que anda) e um
// MovingPlatform (pra o Player.cs carregar o Mario junto quando ele estiver em cima).
//
// Diferente das plataformas normais da fase, as do elevador são SÓLIDAS por todos os lados: o
// Mario bate a cabeça nelas e não consegue atravessar por baixo. Sem isso, pulando do motor de
// baixo no momento certo, ele atravessava a plataforma que vinha descendo e subia nela.
//
// Roda antes dos outros scripts (DefaultExecutionOrder negativo): quando uma plataforma surge
// embaixo do Mario e coloca ele em cima dela, o FixedUpdate do Player.cs precisa já partir da
// posição nova — senão o MovePosition dele, calculado da posição antiga, desfaria o ajuste.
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

    // Pares (Mario, plataforma) com a colisão desligada — por um esmagamento, porque o Mario está
    // congelado no caminho, ou porque a plataforma reapareceu no começo do percurso em cima dele. Como as plataformas do elevador são
    // SolidGround, o Player.cs não religa essa colisão sozinho — então o próprio Elevator religa
    // assim que os dois deixam de se encostar.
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

        // Distribui as plataformas igualmente pelo percurso; como o reset devolve exatamente
        // travelLength pro começo, esse espaçamento se mantém pra sempre.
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

            // "Passou do fim" nos dois sentidos: descendo, ficou abaixo do fim; subindo, acima.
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
                // Chegou no motor do fim do percurso: volta pro começo. A "sobra" do passo é
                // mantida (em vez de ir exatamente pra startCenterY) pra não bagunçar o espaçamento.
                // Posição direta, não MovePosition — senão a física "arrastaria" a plataforma
                // pelo poço inteiro nesse passo, atropelando o que estivesse no caminho.
                next.y -= sign * travelLength;
                body.position = next;
                platformMovers[i].Velocity = Vector2.zero; // nesse passo ela teleporta, não carrega ninguém

                HandlePlayerAtRespawn(platformCollider, next, step);
            }
            else
            {
                body.MovePosition(next);
                platformMovers[i].Velocity = MoveDirection * speed;
            }
        }
    }

    // DESCENDO — o Mario só é esmagado quando as DUAS coisas acontecem ao mesmo tempo:
    //  - ele está em pé em cima de um motor do elevador (collider do ElevatorShaft.cs); e
    //  - ele está encostando na plataforma — seja a base dela pegando na cabeça, seja a lateral.
    // Encostar na plataforma em qualquer outra situação (no chão comum ao lado do poço, pulando,
    // em cima de outra plataforma) não mata.
    private void CheckCrushOnMotor(BoxCollider2D platformCollider, Vector2 platformCenter)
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
            Player player = hit.GetComponent<Player>();
            if (playerHealth == null || player == null)
            {
                continue;
            }

            if (player.IsFrozen)
            {
                IgnorePair(hit, platformCollider); // já está morrendo/congelado: a plataforma só passa por ele
                continue;
            }

            if (IsStandingOnMotor(player))
            {
                Crush(hit, playerHealth, platformCollider);
            }
        }
    }

    // SUBINDO — o Mario só é esmagado quando as DUAS coisas acontecem ao mesmo tempo:
    //  - ele está em pé em cima desta plataforma (que está subindo); e
    //  - a cabeça dele está encostando no motor de cima.
    // Bater a cabeça no motor em qualquer outra situação (pulando, em pé no chão) não mata.
    private void CheckCrushAgainstTopMotor(BoxCollider2D platformCollider, float step)
    {
        // Área logo acima da plataforma, onde fica quem está em pé nela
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

            // Já está morrendo/congelado (ex: acabou de ser esmagado): a próxima plataforma que
            // sobe só passa por ele, em vez de espremê-lo parado contra o motor.
            if (player.IsFrozen)
            {
                IgnorePair(hit, platformCollider);
                continue;
            }

            if (!player.IsStandingOn(platformCollider))
            {
                continue;
            }

            // O Mario sobe junto com a plataforma, então neste passo a cabeça dele também anda
            // "step" pra cima — por isso a distância até o motor é comparada com a folga + o passo.
            if (IsTouchingMotor(hit, crushContactTolerance + step))
            {
                Crush(hit, playerHealth, platformCollider);
            }
        }
    }

    private void Crush(Collider2D playerCollider, PlayerHealth playerHealth, Collider2D platformCollider)
    {
        // Solta a colisão física com essa plataforma: ela continua andando durante a animação de
        // morte e, sem isso, espremeria o Mario contra o motor.
        IgnorePair(playerCollider, platformCollider);
        playerHealth.HandleCrushed();
    }

    // Quando a plataforma reaparece no começo do percurso, o Mario pode estar exatamente ali
    // (ex: em pé no motor de baixo de um elevador subindo — a plataforma surge na altura dos pés
    // dele). Em vez de deixar a física empurrar ele pra fora de uma vez:
    //  - se os PÉS dele estão dentro da plataforma, ela "pega" o Mario: ele é colocado em pé em
    //    cima dela e, a partir do próximo passo, sobe junto (MovingPlatform) — parado, andando
    //    pros lados ou pulando, tanto faz;
    //  - se não (só a cabeça/corpo dentro dela, ou ele está congelado morrendo), a plataforma
    //    passa através dele até os dois se separarem.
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

            // A plataforma reaparece com a "sobra" do passo, então pode surgir até um passo acima
            // do motor — os pés de quem está em pé no motor ficam um pouco abaixo da base dela.
            float feetY = hit.bounds.min.y;
            bool feetInsidePlatform = feetY >= platformBottom - (crushContactTolerance + step) && feetY <= platformTop;

            if (feetInsidePlatform && !player.IsFrozen)
            {
                // Garante a colisão ligada: se ela estivesse desligada de antes, o Mario seria
                // colocado em cima da plataforma e cairia através dela.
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

    // Religa a colisão Mario x plataforma assim que eles não estão mais se encostando (a
    // plataforma já passou por ele, ou ele já foi resetado pro início). Religar antes disso faria
    // a física empurrar o Mario pra fora da plataforma de uma vez só.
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

    // Só o motor que fica ACIMA do Mario conta (a cabeça encostando nele), não o de baixo.
    private bool IsTouchingMotor(Collider2D playerCollider, float maxDistance)
    {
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

        // Área de contato de cada plataforma usada no esmagamento (só em Play, com o elevador selecionado)
        Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
        foreach (BoxCollider2D platformCollider in platformColliders)
        {
            Bounds bounds = platformCollider.bounds;
            Gizmos.DrawWireCube(bounds.center, bounds.size + Vector3.one * (crushContactTolerance * 2f));
        }
    }
}
