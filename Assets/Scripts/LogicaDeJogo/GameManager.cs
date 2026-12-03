using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    WaitingForFirstBarrel,
    Playing,
    GameOver,
    // Transição entre o Mario alcançar a GoalZone e a tela de resultados de fato aparecer —
    // dá tempo da cutscene do Cano (queda + confusão) tocar antes do jogo "acabar" de verdade.
    VictorySequence,
    Victory
}

// Camada de Lógica de Jogo: gerencia o ciclo de partida (vidas do Jogador 1, condição de
// derrota/vitória do Pete ao zerar vidas, condição de vitória do Mickey ao alcançar a GoalZone,
// pontuação de jogo e temporizador regressivo de bônus estilo Donkey Kong 1981).
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Regras de Vidas (RF14)")]
    [Min(1)]
    public int maxLives = 3;

    [Header("Depuração e Testes")]
    [Tooltip("Se ativado, o Mario não perde vidas e nunca dá Game Over (ideal para testar a fase livremente). Desmarque para testar o jogo valendo as 3 vidas.")]
    public bool infiniteLives = true;

    [Header("Temporizador Bônus e Pontuação (RF17, RF18, RF19)")]
    [Tooltip("Valor inicial do bônus no início de cada partida (geralmente 5000 no arcade original)")]
    public int initialBonus = 5000;
    [Tooltip("Intervalo em segundos para decrementar 100 pontos do bônus")]
    public float bonusTickInterval = 2.5f;
    [Tooltip("Pontos concedidos ao Jogador 2 cada vez que o Jogador 1 perde uma vida (barris lançados não somam pontos)")]
    public int player2HitScore = 250;

    [Header("Navegação (RF22)")]
    [Tooltip("Cena carregada ao selecionar SAIR na tela de resultados")]
    public string titleSceneName = "TitleScene";

    public int CurrentLives { get; private set; }
    public int Score { get; private set; }
    public int Player2Score { get; private set; }
    public int BarrelsLaunched { get; private set; }
    public int BonusTimer { get; private set; }
    public float MatchElapsedSeconds { get; private set; }
    public GameState State { get; private set; } = GameState.WaitingForFirstBarrel;
    public bool CanSpawnBarrel => State == GameState.WaitingForFirstBarrel || State == GameState.Playing;

    public event Action<int, bool> OnLivesChanged;
    public event Action<int> OnScoreChanged;
    public event Action<int> OnPlayer2ScoreChanged;
    public event Action<int> OnBonusChanged;
    public event Action OnMatchStarted;
    public event Action OnGameOver;
    // Disparado no instante em que o Mario alcança a GoalZone — a cutscene de vitória do Cano
    // (DonkeyKong.cs) escuta esse evento e, ao terminar, chama CompleteVictorySequence().
    public event Action OnVictoryReached;
    public event Action OnVictory;
    public event Action OnGameRestarted;

    private Player player;
    private PlayerHealth playerHealth;
    private PlayerInput playerInput;

    private float bonusTickTimer;
    private bool isReturningToTitle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstanceExists()
    {
        // Não auto-instancia GameManager/GameHUD em cenas de menu/título (sem Player)
        if (FindFirstObjectByType<Player>() == null)
        {
            return;
        }

        if (Instance == null && FindFirstObjectByType<GameManager>() == null)
        {
            GameObject go = new GameObject("GameManager");
            go.AddComponent<GameManager>();
            go.AddComponent<GameHUD>();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        CurrentLives = maxLives;
        BonusTimer = initialBonus;
        Score = 0;
        Player2Score = 0;
        BarrelsLaunched = 0;
        MatchElapsedSeconds = 0f;

        if (GetComponent<GameHUD>() == null && FindFirstObjectByType<GameHUD>() == null)
        {
            gameObject.AddComponent<GameHUD>();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        FindPlayerReferences();
        EnterWaitingState();
        NotifyLivesChanged();
        NotifyScoreChanged();
        NotifyPlayer2ScoreChanged();
        NotifyBonusChanged();
    }

    private void EnterWaitingState()
    {
        State = GameState.WaitingForFirstBarrel;
        bonusTickTimer = 0f;
        MatchElapsedSeconds = 0f;
        BarrelsLaunched = 0;
        if (player != null)
        {
            player.ResetToStart();
            player.Freeze();
        }
    }

    public void StartMatch()
    {
        if (State != GameState.WaitingForFirstBarrel)
        {
            return;
        }

        State = GameState.Playing;
        bonusTickTimer = 0f;
        MatchElapsedSeconds = 0f;
        BarrelsLaunched = 0;
        FindPlayerReferences();

        if (player != null)
        {
            player.Unfreeze();
        }

        OnMatchStarted?.Invoke();
    }

    private void Update()
    {
        if (playerInput == null)
        {
            FindPlayerReferences();
        }

        if (playerInput != null && playerInput.RestartPressed)
        {
            RestartGame();
        }

        UpdateBonusTimer();
    }

    private void UpdateBonusTimer()
    {
        if (State != GameState.Playing)
        {
            return;
        }

        MatchElapsedSeconds += Time.deltaTime;
        bonusTickTimer += Time.deltaTime;
        if (bonusTickTimer >= bonusTickInterval)
        {
            bonusTickTimer -= bonusTickInterval;
            if (BonusTimer > 0)
            {
                BonusTimer = Mathf.Max(0, BonusTimer - 100);
                NotifyBonusChanged();
            }
        }
    }

    private void OnValidate()
    {
        if (Application.isPlaying && Instance == this)
        {
            if (infiniteLives && CurrentLives <= 0)
            {
                CurrentLives = maxLives;
            }
            NotifyLivesChanged();
        }
    }

    private void FindPlayerReferences()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<Player>();
        }

        if (player != null)
        {
            if (playerHealth == null)
            {
                playerHealth = player.GetComponent<PlayerHealth>();
            }
            if (playerInput == null)
            {
                playerInput = player.GetComponent<PlayerInput>();
            }

            // Garante o detector de pulo para pontuação acoplado ao Player
            if (player.GetComponent<PlayerScoreJumpDetector>() == null)
            {
                player.gameObject.AddComponent<PlayerScoreJumpDetector>();
            }

            if (State == GameState.WaitingForFirstBarrel && !player.IsFrozen)
            {
                player.Freeze();
            }
        }
    }

    public void AddScore(int points)
    {
        if (points <= 0)
        {
            return;
        }

        Score += points;
        NotifyScoreChanged();
    }

    public void AddPlayer2Score(int points)
    {
        if (points <= 0)
        {
            return;
        }

        Player2Score += points;
        NotifyPlayer2ScoreChanged();
    }

    // Contabiliza barris lançados pelo Jogador 2 apenas como estatística da partida (não soma pontuação).
    public void RegisterBarrelLaunched()
    {
        BarrelsLaunched++;
    }

    // Chamado pelo PlayerHealth quando o Mario sofre dano ou cai fora da área jogável.
    // Retorna true se o Mario ainda pode renascer no início, ou false se deu Game Over (0 vidas).
    public bool OnPlayerDied()
    {
        if (State != GameState.Playing)
        {
            return false;
        }

        if (infiniteLives)
        {
            CurrentLives = maxLives;
            NotifyLivesChanged();
            return true;
        }

        CurrentLives = Mathf.Max(0, CurrentLives - 1);
        NotifyLivesChanged();

        // Jogador 2 pontua por cada vida tirada do Jogador 1 (RF18)
        AddPlayer2Score(player2HitScore);

        if (CurrentLives > 0)
        {
            return true;
        }

        // Vidas chegaram a 0 -> Condição de derrota do J1 / Vitória do J2 (RF15)
        // Conversão 1:1 do Bônus restante em Score do Jogador 2 (premia velocidade)
        if (BonusTimer > 0)
        {
            AddPlayer2Score(BonusTimer);
            BonusTimer = 0;
            NotifyBonusChanged();
        }

        State = GameState.GameOver;
        ClearAllHazards();
        OnGameOver?.Invoke();
        return false;
    }

    // Chamado pela GoalZone quando o Mario alcança o objetivo no topo (RF16). Não mostra a
    // tela de resultados ainda — só congela o Mario e dispara OnVictoryReached, pra dar tempo
    // da cutscene de vitória do Cano (queda + confusão) tocar. Quem chama CompleteVictorySequence()
    // ao final dessa cutscene é o DonkeyKong.cs (ver OnVictoryReached).
    public void TriggerVictory()
    {
        if (State != GameState.Playing)
        {
            return;
        }

        State = GameState.VictorySequence;
        FindPlayerReferences();

        if (player != null)
        {
            player.FreezeForVictory();
        }

        ClearAllHazards();
        OnVictoryReached?.Invoke();
    }

    // Chamado ao final da cutscene de vitória do Cano — só então a tela de resultados aparece.
    public void CompleteVictorySequence()
    {
        if (State != GameState.VictorySequence)
        {
            return;
        }

        State = GameState.Victory;

        // Conversão 1:1 do Bônus restante em Score
        if (BonusTimer > 0)
        {
            AddScore(BonusTimer);
            BonusTimer = 0;
            NotifyBonusChanged();
        }

        OnVictory?.Invoke();
    }

    public void RestartGame()
    {
        ClearAllHazards();

        FireballSpawner[] fireballSpawners = FindObjectsByType<FireballSpawner>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (FireballSpawner spawner in fireballSpawners)
        {
            if (spawner != null)
            {
                spawner.ResetSpawner();
            }
        }

        CurrentLives = maxLives;
        BonusTimer = initialBonus;
        Score = 0;
        Player2Score = 0;
        BarrelsLaunched = 0;
        MatchElapsedSeconds = 0f;
        bonusTickTimer = 0f;
        isReturningToTitle = false;
        State = GameState.WaitingForFirstBarrel;

        FindPlayerReferences();
        if (playerHealth != null)
        {
            playerHealth.ResetForNewGame();
        }
        else if (player != null)
        {
            player.ResetToStart();
        }

        if (player != null)
        {
            player.Freeze();
        }

        NotifyLivesChanged();
        NotifyScoreChanged();
        NotifyPlayer2ScoreChanged();
        NotifyBonusChanged();
        OnGameRestarted?.Invoke();
    }

    // Chamado pela Tela de Resultados (RF22) ao escolher "SAIR" para voltar ao menu inicial.
    public void ReturnToTitleScene()
    {
        if (isReturningToTitle || string.IsNullOrEmpty(titleSceneName))
        {
            return;
        }

        isReturningToTitle = true;
        ClearAllHazards();
        SceneManager.LoadScene(titleSceneName);
    }

    private void ClearAllHazards()
    {
        Barrel[] barrels = FindObjectsByType<Barrel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Barrel barrel in barrels)
        {
            if (barrel != null)
            {
                Destroy(barrel.gameObject);
            }
        }

        Fireball[] fireballs = FindObjectsByType<Fireball>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Fireball fireball in fireballs)
        {
            if (fireball != null)
            {
                Destroy(fireball.gameObject);
            }
        }
    }

    private void NotifyLivesChanged()
    {
        OnLivesChanged?.Invoke(CurrentLives, infiniteLives);
    }

    private void NotifyScoreChanged()
    {
        OnScoreChanged?.Invoke(Score);
    }

    private void NotifyPlayer2ScoreChanged()
    {
        OnPlayer2ScoreChanged?.Invoke(Player2Score);
    }

    private void NotifyBonusChanged()
    {
        OnBonusChanged?.Invoke(BonusTimer);
    }
}
