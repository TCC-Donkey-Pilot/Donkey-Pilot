using UnityEngine;

// Camada de Lógica de Jogo: escuta os eventos do Spawner e do GameManager e manda o
// DonkeyKongAnimator tocar a animação correspondente. Não sabe nada sobre sprites — isso é
// responsabilidade só do DonkeyKongAnimator (Camada de Apresentação).
// - OnMatchStarted (GameManager, partida começou) -> PlayIdle() (começa o ciclo de espera)
// - OnGameRestarted (GameManager, voltou pra WaitingForFirstBarrel) -> PlayStatic()
// - OnThrowStart (Spawner, arremesso começa, antes do barril aparecer) -> PlayWindup()
// - OnBarrelSpawned (Spawner, barril de fato aparece/sai da mão) -> PlayRelease()
// - OnVictoryReached (GameManager, Mario alcançou a GoalZone) -> PlayVictoryFallSequence(),
//   e só quando essa cutscene termina é que GameManager.CompleteVictorySequence() é chamado,
//   liberando a tela de resultados
public class DonkeyKong : MonoBehaviour
{
    public Spawner spawner; // arraste o Spawner da cena aqui

    [Tooltip("Barril da cutscene de vitória (nível mais alto). Se preenchido, o Cano só cai depois que esse barril chega nele. Vazio = Cano cai na hora, como antes")]
    public VictoryBarrelDrop victoryBarrel;

    private DonkeyKongAnimator animator;

    private void Awake()
    {
        animator = GetComponent<DonkeyKongAnimator>();

        if (animator == null)
        {
            Debug.LogWarning($"{name}: nenhum DonkeyKongAnimator encontrado — adicione esse componente no mesmo GameObject.");
        }

        BindGameManager();
    }

    private void Start()
    {
        // GameManager.Instance pode só existir a partir do Start — tenta de novo, igual o GameHUD faz.
        BindGameManager();
    }

    private void OnEnable()
    {
        if (spawner != null)
        {
            spawner.OnThrowStart += HandleThrowStart;
            spawner.OnBarrelSpawned += HandleBarrelSpawned;
        }
        else
        {
            Debug.LogWarning($"{name}: nenhum Spawner atribuído — as animações de arremesso não vão tocar automaticamente.");
        }
    }

    private void OnDisable()
    {
        if (spawner != null)
        {
            spawner.OnThrowStart -= HandleThrowStart;
            spawner.OnBarrelSpawned -= HandleBarrelSpawned;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
            GameManager.Instance.OnGameRestarted -= HandleGameRestarted;
            GameManager.Instance.OnVictoryReached -= HandleVictoryReached;
        }
    }

    private void BindGameManager()
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
        GameManager.Instance.OnGameRestarted -= HandleGameRestarted;
        GameManager.Instance.OnVictoryReached -= HandleVictoryReached;

        GameManager.Instance.OnMatchStarted += HandleMatchStarted;
        GameManager.Instance.OnGameRestarted += HandleGameRestarted;
        GameManager.Instance.OnVictoryReached += HandleVictoryReached;
    }

    private void HandleThrowStart()
    {
        animator?.PlayWindup();
    }

    private void HandleBarrelSpawned()
    {
        animator?.PlayRelease();
    }

    private void HandleMatchStarted()
    {
        animator?.PlayIdle();
    }

    private void HandleGameRestarted()
    {
        animator?.PlayStatic();
        if (victoryBarrel != null)
        {
            victoryBarrel.ResetToStart(); // Jogar novamente: barril volta pro lugar original
        }
    }

    private void HandleVictoryReached()
    {
        // Com o barril da cutscene configurado, o Cano só cai depois que o barril chega nele.
        if (victoryBarrel != null)
        {
            victoryBarrel.PlayDrop(GetComponent<SpriteRenderer>(), StartVictoryFall);
        }
        else
        {
            StartVictoryFall();
        }
    }

    private void StartVictoryFall()
    {
        if (animator != null)
        {
            animator.PlayVictoryFallSequence(() => GameManager.Instance?.CompleteVictorySequence());
        }
        else
        {
            // Sem animador pra tocar a cutscene, não trava o jogo esperando por ela
            GameManager.Instance?.CompleteVictorySequence();
        }
    }
}
