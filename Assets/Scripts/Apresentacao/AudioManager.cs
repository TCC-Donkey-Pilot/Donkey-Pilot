using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Camada de Apresentação: gerencia toda a trilha sonora (Menu + Gameplay com aceleração
// progressiva por degraus — RF20) e os efeitos sonoros (SFX) do jogo, reagindo apenas a
// eventos já expostos pela Lógica de Jogo (GameManager, Player, PlayerHealth,
// PlayerScoreJumpDetector) e navegação de menus — sem decidir nenhuma regra de jogo.
[RequireComponent(typeof(AudioSource))]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Serializable]
    public class SoundEntry
    {
        public string id;
        public AudioClip clip;
    }

    [Header("Biblioteca de SFX (aumente o tamanho pra adicionar um novo)")]
    public SoundEntry[] sounds;

    [Range(0f, 1f)]
    [Tooltip("Volume geral dos efeitos sonoros (SFX)")]
    public float volume = 0.85f;

    [Range(0f, 1.5f)]
    [Tooltip("Multiplicador de volume da buzina de alerta (1 vida restante)")]
    public float hornVolumeMultiplier = 0.85f;

    [Header("Trilha Sonora (BGM)")]
    [Tooltip("Trilha tocada nas cenas de menu (TitleScene, InstructionsScene, LoadingScene)")]
    public AudioClip menuMusic;

    [Tooltip("Trilha tocada na cena principal de gameplay (MainScene)")]
    public AudioClip gameplayMusic;

    [Range(0f, 1f)]
    public float menuMusicVolume = 0.45f;

    [Range(0f, 1f)]
    public float gameplayMusicVolume = 0.40f;

    [Tooltip("Nome da cena de gameplay que usa gameplayMusic e aceleração progressiva")]
    public string gameplaySceneName = "MainScene";

    [Header("Aceleração Progressiva da Trilha (RF20 — por degraus)")]
    public bool enableProgressiveAcceleration = true;

    [Min(5f)]
    [Tooltip("A cada quantos segundos de partida ativa a trilha sobe um degrau de velocidade")]
    public float secondsPerSpeedStep = 25f;

    [Range(0.01f, 0.2f)]
    [Tooltip("Incremento de pitch/velocidade a cada degrau (ex: 0.05 = +5% por degrau)")]
    public float pitchIncrementPerStep = 0.05f;

    [Range(1.0f, 1.6f)]
    [Tooltip("Velocidade/pitch máximo permitido para a trilha de gameplay")]
    public float maxMusicPitch = 1.30f;

    [Tooltip("Suavização rápida da mudança de pitch ao subir de degrau")]
    public float pitchTransitionSpeed = 0.6f;

    private AudioSource sfxSource;
    private AudioSource musicSource;
    private readonly Dictionary<string, AudioClip> library = new Dictionary<string, AudioClip>();

    private Player player;
    private PlayerHealth playerHealth;
    private PlayerScoreJumpDetector scoreJumpDetector;
    private bool boundToGameManager;

    private bool isGameplayScene;
    private bool gameplayMusicStoppedForEndState;
    private bool lowLivesAlertPlayed;
    private int currentSpeedStep;
    private Coroutine delayedHornCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent != null)
        {
            transform.SetParent(null);
        }
        DontDestroyOnLoad(gameObject);

        sfxSource = GetComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;

        GameObject musicChild = new GameObject("MusicAudioSource");
        musicChild.transform.SetParent(transform, false);
        musicSource = musicChild.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;

        RebuildLibrary();
    }

    private void RebuildLibrary()
    {
        library.Clear();
        if (sounds == null)
        {
            return;
        }

        foreach (SoundEntry entry in sounds)
        {
            if (entry != null && !string.IsNullOrEmpty(entry.id) && entry.clip != null)
            {
                library[entry.id] = entry.clip;
            }
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ConfigureMusicForScene(SceneManager.GetActiveScene().name);
        BindGameManager();
        TryBindPlayerPieces();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindAllGameEvents();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UnbindAllGameEvents();
        boundToGameManager = false;
        player = null;
        playerHealth = null;
        scoreJumpDetector = null;
        lowLivesAlertPlayed = false;
        currentSpeedStep = 0;
        gameplayMusicStoppedForEndState = false;
        StopDelayedHorn();

        ConfigureMusicForScene(scene.name);
        BindGameManager();
        TryBindPlayerPieces();
    }

    private void ConfigureMusicForScene(string sceneName)
    {
        isGameplayScene = string.Equals(sceneName, gameplaySceneName, StringComparison.OrdinalIgnoreCase);

        if (isGameplayScene)
        {
            PlayMusic(gameplayMusic, gameplayMusicVolume, forceRestart: true);
        }
        else
        {
            // Mantém a música do menu tocando continuamente entre TitleScene, InstructionsScene e LoadingScene
            PlayMusic(menuMusic, menuMusicVolume, forceRestart: false);
        }
    }

    private void PlayMusic(AudioClip clip, float targetVolume, bool forceRestart)
    {
        if (musicSource == null)
        {
            return;
        }

        if (clip == null)
        {
            musicSource.Stop();
            musicSource.clip = null;
            return;
        }

        if (!forceRestart && musicSource.clip == clip && musicSource.isPlaying)
        {
            musicSource.volume = targetVolume;
            musicSource.pitch = 1f;
            return;
        }

        musicSource.Stop();
        musicSource.clip = clip;
        musicSource.volume = targetVolume;
        musicSource.pitch = 1f;
        musicSource.loop = true;
        musicSource.Play();
    }

    // GameManager.Instance, o Player e os componentes dele (PlayerHealth,
    // PlayerScoreJumpDetector, este último adicionado em runtime pelo próprio GameManager)
    // podem ainda não existir no frame em que este componente é ativado — por isso tenta de
    // novo a cada frame só o que ainda falta.
    private void Update()
    {
        if (!boundToGameManager)
        {
            BindGameManager();
        }

        if (isGameplayScene)
        {
            TryBindPlayerPieces();
            UpdateProgressiveMusicAcceleration();
        }
    }

    private void UpdateProgressiveMusicAcceleration()
    {
        if (musicSource == null || !musicSource.isPlaying || gameplayMusicStoppedForEndState)
        {
            return;
        }

        float targetPitch = 1f;

        if (enableProgressiveAcceleration &&
            GameManager.Instance != null &&
            GameManager.Instance.State == GameState.Playing)
        {
            float stepDuration = Mathf.Max(5f, secondsPerSpeedStep);
            int desiredStep = Mathf.FloorToInt(GameManager.Instance.MatchElapsedSeconds / stepDuration);
            if (desiredStep != currentSpeedStep)
            {
                currentSpeedStep = desiredStep;
            }

            targetPitch = Mathf.Min(maxMusicPitch, 1f + currentSpeedStep * pitchIncrementPerStep);
        }

        musicSource.pitch = Mathf.MoveTowards(
            musicSource.pitch,
            targetPitch,
            Time.deltaTime * Mathf.Max(0.1f, pitchTransitionSpeed)
        );
    }

    private void BindGameManager()
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        GameManager.Instance.OnVictoryReached -= HandleVictoryReached;
        GameManager.Instance.OnVictory -= HandleVictory;
        GameManager.Instance.OnGameOver -= HandleGameOver;
        GameManager.Instance.OnGameRestarted -= HandleGameRestarted;
        GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
        GameManager.Instance.OnLivesChanged -= HandleLivesChanged;

        GameManager.Instance.OnVictoryReached += HandleVictoryReached;
        GameManager.Instance.OnVictory += HandleVictory;
        GameManager.Instance.OnGameOver += HandleGameOver;
        GameManager.Instance.OnGameRestarted += HandleGameRestarted;
        GameManager.Instance.OnMatchStarted += HandleMatchStarted;
        GameManager.Instance.OnLivesChanged += HandleLivesChanged;

        boundToGameManager = true;
    }

    private void UnbindAllGameEvents()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnVictoryReached -= HandleVictoryReached;
            GameManager.Instance.OnVictory -= HandleVictory;
            GameManager.Instance.OnGameOver -= HandleGameOver;
            GameManager.Instance.OnGameRestarted -= HandleGameRestarted;
            GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
            GameManager.Instance.OnLivesChanged -= HandleLivesChanged;
        }

        if (player != null)
        {
            player.OnJumped -= HandleJump;
        }

        if (playerHealth != null)
        {
            playerHealth.OnHit -= HandleHit;
        }

        if (scoreJumpDetector != null)
        {
            scoreJumpDetector.OnObstacleDodged -= HandleDodge;
        }
    }

    private void TryBindPlayerPieces()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<Player>();
            if (player != null)
            {
                player.OnJumped -= HandleJump;
                player.OnJumped += HandleJump;
            }
        }

        if (player == null)
        {
            return;
        }

        if (playerHealth == null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.OnHit -= HandleHit;
                playerHealth.OnHit += HandleHit;
            }
        }

        if (scoreJumpDetector == null)
        {
            scoreJumpDetector = player.GetComponent<PlayerScoreJumpDetector>();
            if (scoreJumpDetector != null)
            {
                scoreJumpDetector.OnObstacleDodged -= HandleDodge;
                scoreJumpDetector.OnObstacleDodged += HandleDodge;
            }
        }
    }

    private void HandleMatchStarted()
    {
        currentSpeedStep = 0;
        lowLivesAlertPlayed = false;
        gameplayMusicStoppedForEndState = false;
        StopDelayedHorn();

        if (isGameplayScene && musicSource != null)
        {
            musicSource.pitch = 1f;
            if (!musicSource.isPlaying && gameplayMusic != null)
            {
                PlayMusic(gameplayMusic, gameplayMusicVolume, forceRestart: true);
            }
        }
    }

    private void HandleGameRestarted()
    {
        currentSpeedStep = 0;
        lowLivesAlertPlayed = false;
        gameplayMusicStoppedForEndState = false;
        StopDelayedHorn();

        if (isGameplayScene)
        {
            PlayMusic(gameplayMusic, gameplayMusicVolume, forceRestart: true);
        }
    }

    private void HandleVictoryReached()
    {
        gameplayMusicStoppedForEndState = true;
        StopDelayedHorn();
        if (musicSource != null)
        {
            musicSource.Stop();
        }
    }

    private void HandleVictory()
    {
        gameplayMusicStoppedForEndState = true;
        StopDelayedHorn();
        if (musicSource != null)
        {
            musicSource.Stop();
        }
        PlaySfx("vitoria");
    }

    private void HandleGameOver()
    {
        gameplayMusicStoppedForEndState = true;
        StopDelayedHorn();
        if (musicSource != null)
        {
            musicSource.Stop();
        }
        PlaySfx("derrota");
    }

    private void HandleLivesChanged(int currentLives, bool infinite)
    {
        if (infinite || currentLives > 1)
        {
            lowLivesAlertPlayed = false;
            return;
        }

        if (currentLives == 1 &&
            !lowLivesAlertPlayed &&
            GameManager.Instance != null &&
            GameManager.Instance.State == GameState.Playing)
        {
            lowLivesAlertPlayed = true;
            StopDelayedHorn();
            delayedHornCoroutine = StartCoroutine(PlayLowLivesHornDelayed(0.25f));
        }
    }

    private IEnumerator PlayLowLivesHornDelayed(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);

        if (GameManager.Instance != null &&
            GameManager.Instance.State == GameState.Playing &&
            !GameManager.Instance.infiniteLives &&
            GameManager.Instance.CurrentLives == 1)
        {
            PlaySfx("buzina", hornVolumeMultiplier);
        }

        delayedHornCoroutine = null;
    }

    private void StopDelayedHorn()
    {
        if (delayedHornCoroutine != null)
        {
            StopCoroutine(delayedHornCoroutine);
            delayedHornCoroutine = null;
        }
    }

    private void HandleJump() => PlaySfx("pulo");
    private void HandleHit() => PlaySfx("atingido");
    private void HandleDodge() => PlaySfx("esquiva");

    public void PlayMenuClick() => PlaySfx("clique_menu");

    public void PlaySfx(string id, float volumeMultiplier = 1f)
    {
        if (sfxSource == null || string.IsNullOrEmpty(id))
        {
            return;
        }

        if (library.TryGetValue(id, out AudioClip clip) && clip != null)
        {
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume * volumeMultiplier));
        }
    }
}
