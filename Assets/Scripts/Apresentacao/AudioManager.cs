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

    [Header("SFX de Movimento e Barris")]
    [Range(0f, 1f)]
    public float footstepVolumeMultiplier = 0.40f;
    public float footstepInterval = 0.19f;

    [Range(0f, 1f)]
    public float ladderStepVolumeMultiplier = 0.45f;
    public float ladderStepInterval = 0.20f;

    [Range(0f, 1.2f)]
    public float barrelVolumeMultiplier = 0.75f;

    [Range(0f, 1.2f)]
    public float barrelSplashVolumeMultiplier = 0.65f;

    [Tooltip("Toca o splash na água (sfx_cano_queda_fim) quando o Cano termina de cair na vitória. Desligado: só o som da queda")]
    public bool playCanoLandingSplash = false;

    [Range(0f, 1.2f)]
    public float fireballVolumeMultiplier = 0.85f;

    [Range(0f, 1.2f)]
    public float startWhistleVolumeMultiplier = 0.75f;

    [Header("Fornalha (Loop Sincronizado)")]
    [Tooltip("Som contínuo da fornalha acesa — sincronizado automaticamente com FurnaceFlame")]
    public AudioClip furnaceLoopClip;

    [Range(0f, 1f)]
    public float furnaceLoopVolume = 0.15f;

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
    private AudioSource furnaceSource;
    private readonly Dictionary<string, AudioClip> library = new Dictionary<string, AudioClip>();

    private Player player;
    private PlayerHealth playerHealth;
    private PlayerScoreJumpDetector scoreJumpDetector;
    private Spawner barrelSpawner;
    private FireballSpawner fireballSpawner;
    private FurnaceFlame furnaceFlame;
    private DonkeyKongAnimator donkeyKongAnimator;
    private bool boundToGameManager;

    private bool isGameplayScene;
    private bool gameplayMusicStoppedForEndState;
    private bool lowLivesAlertPlayed;
    private int currentSpeedStep;
    private float movementSfxTimer;
    private Coroutine delayedHornCoroutine;
    private Coroutine furnaceFadeCoroutine;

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

        GameObject furnaceChild = new GameObject("FurnaceAudioSource");
        furnaceChild.transform.SetParent(transform, false);
        furnaceSource = furnaceChild.AddComponent<AudioSource>();
        furnaceSource.playOnAwake = false;
        furnaceSource.loop = true;
        furnaceSource.spatialBlend = 0f;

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
        BarrelExitZone.OnBarrelExited += HandleBarrelExited;
        ConfigureMusicForScene(SceneManager.GetActiveScene().name);
        BindGameManager();
        TryBindPlayerPieces();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        BarrelExitZone.OnBarrelExited -= HandleBarrelExited;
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
        barrelSpawner = null;
        fireballSpawner = null;
        furnaceFlame = null;
        donkeyKongAnimator = null;
        lowLivesAlertPlayed = false;
        currentSpeedStep = 0;
        movementSfxTimer = 0f;
        gameplayMusicStoppedForEndState = false;
        StopDelayedHorn();
        StopFurnaceLoop(immediate: true);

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
            UpdateMovementSfx();
        }
    }

    private void UpdateMovementSfx()
    {
        if (player == null || player.IsFrozen ||
            GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
        {
            movementSfxTimer = 0f;
            return;
        }

        if (player.IsClimbing && Mathf.Abs(player.VerticalVelocity) > 0.1f)
        {
            movementSfxTimer -= Time.deltaTime;
            if (movementSfxTimer <= 0f)
            {
                PlaySfx("escada", ladderStepVolumeMultiplier);
                movementSfxTimer = Mathf.Max(0.08f, ladderStepInterval);
            }
        }
        else if (player.IsGrounded && !player.IsClimbing && Mathf.Abs(player.HorizontalVelocity) > 0.1f)
        {
            movementSfxTimer -= Time.deltaTime;
            if (movementSfxTimer <= 0f)
            {
                PlaySfx("passo", footstepVolumeMultiplier);
                movementSfxTimer = Mathf.Max(0.08f, footstepInterval);
            }
        }
        else
        {
            // Reseta para um atraso bem curto (0.04s) pra não disparar som em micro-toques
            movementSfxTimer = Mathf.Min(movementSfxTimer, 0.04f);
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

        if (barrelSpawner != null)
        {
            barrelSpawner.OnBarrelSpawned -= HandleBarrelSpawned;
        }

        if (fireballSpawner != null)
        {
            fireballSpawner.OnBarrelSpawned -= HandleBarrelSpawned;
            fireballSpawner.OnFireballSpawned -= HandleFireballSpawned;
        }

        if (furnaceFlame != null)
        {
            furnaceFlame.OnIgnited -= HandleFurnaceIgnited;
            furnaceFlame.OnExtinguished -= HandleFurnaceExtinguished;
        }

        if (donkeyKongAnimator != null)
        {
            donkeyKongAnimator.OnFallLanded -= HandleCanoFallLanded;
        }
    }

    private void TryBindPlayerPieces()
    {
        if (barrelSpawner == null)
        {
            barrelSpawner = FindFirstObjectByType<Spawner>();
            if (barrelSpawner != null)
            {
                barrelSpawner.OnBarrelSpawned -= HandleBarrelSpawned;
                barrelSpawner.OnBarrelSpawned += HandleBarrelSpawned;
            }
        }

        if (fireballSpawner == null)
        {
            fireballSpawner = FindFirstObjectByType<FireballSpawner>();
            if (fireballSpawner != null)
            {
                fireballSpawner.OnBarrelSpawned -= HandleBarrelSpawned;
                fireballSpawner.OnBarrelSpawned += HandleBarrelSpawned;
                fireballSpawner.OnFireballSpawned -= HandleFireballSpawned;
                fireballSpawner.OnFireballSpawned += HandleFireballSpawned;
            }
        }

        if (furnaceFlame == null)
        {
            furnaceFlame = FindFirstObjectByType<FurnaceFlame>();
            if (furnaceFlame != null)
            {
                furnaceFlame.OnIgnited -= HandleFurnaceIgnited;
                furnaceFlame.OnExtinguished -= HandleFurnaceExtinguished;
                furnaceFlame.OnIgnited += HandleFurnaceIgnited;
                furnaceFlame.OnExtinguished += HandleFurnaceExtinguished;
            }
        }

        if (donkeyKongAnimator == null)
        {
            donkeyKongAnimator = FindFirstObjectByType<DonkeyKongAnimator>();
            if (donkeyKongAnimator != null)
            {
                donkeyKongAnimator.OnFallLanded -= HandleCanoFallLanded;
                donkeyKongAnimator.OnFallLanded += HandleCanoFallLanded;
            }
        }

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
        StopFurnaceLoop(immediate: true);

        if (isGameplayScene && musicSource != null)
        {
            musicSource.pitch = 1f;
            if (!musicSource.isPlaying && gameplayMusic != null)
            {
                PlayMusic(gameplayMusic, gameplayMusicVolume, forceRestart: true);
            }
        }

        PlaySfx("inicio_partida", startWhistleVolumeMultiplier);
    }

    private void HandleGameRestarted()
    {
        currentSpeedStep = 0;
        lowLivesAlertPlayed = false;
        gameplayMusicStoppedForEndState = false;
        StopDelayedHorn();
        StopFurnaceLoop(immediate: true);

        if (isGameplayScene)
        {
            PlayMusic(gameplayMusic, gameplayMusicVolume, forceRestart: true);
        }
    }

    private void HandleVictoryReached()
    {
        gameplayMusicStoppedForEndState = true;
        StopDelayedHorn();
        StopFurnaceLoop(immediate: true);
        if (musicSource != null)
        {
            musicSource.Stop();
        }
        PlaySfx("cano_queda");
    }

    private void HandleVictory()
    {
        gameplayMusicStoppedForEndState = true;
        StopDelayedHorn();
        StopFurnaceLoop(immediate: true);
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
        StopFurnaceLoop(immediate: true);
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
    private void HandleBarrelSpawned() => PlaySfx("barril_lancado", barrelVolumeMultiplier);
    private void HandleBarrelExited(int totalExited) => PlaySfx("barril_mar", barrelSplashVolumeMultiplier);
    private void HandleFireballSpawned() => PlaySfx("bola_fogo", fireballVolumeMultiplier);
    private void HandleCanoFallLanded()
    {
        if (playCanoLandingSplash)
        {
            PlaySfx("cano_queda_fim");
        }
    }

    private void HandleFurnaceIgnited()
    {
        if (furnaceSource == null || furnaceLoopClip == null)
        {
            return;
        }

        if (furnaceFadeCoroutine != null)
        {
            StopCoroutine(furnaceFadeCoroutine);
            furnaceFadeCoroutine = null;
        }

        furnaceSource.clip = furnaceLoopClip;
        furnaceSource.volume = furnaceLoopVolume;
        furnaceSource.loop = true;
        if (!furnaceSource.isPlaying)
        {
            furnaceSource.Play();
        }
    }

    private void HandleFurnaceExtinguished()
    {
        StopFurnaceLoop(immediate: false);
    }

    private void StopFurnaceLoop(bool immediate)
    {
        if (furnaceSource == null)
        {
            return;
        }

        if (furnaceFadeCoroutine != null)
        {
            StopCoroutine(furnaceFadeCoroutine);
            furnaceFadeCoroutine = null;
        }

        if (immediate || !furnaceSource.isPlaying || !isActiveAndEnabled)
        {
            furnaceSource.Stop();
            furnaceSource.volume = furnaceLoopVolume;
            return;
        }

        furnaceFadeCoroutine = StartCoroutine(FadeOutFurnaceRoutine(0.25f));
    }

    private IEnumerator FadeOutFurnaceRoutine(float duration)
    {
        float startVol = furnaceSource.volume;
        float elapsed = 0f;
        while (elapsed < duration && furnaceSource != null && furnaceSource.isPlaying)
        {
            elapsed += Time.deltaTime;
            furnaceSource.volume = Mathf.Lerp(startVol, 0f, elapsed / duration);
            yield return null;
        }

        if (furnaceSource != null)
        {
            furnaceSource.Stop();
            furnaceSource.volume = furnaceLoopVolume;
        }

        furnaceFadeCoroutine = null;
    }

    public void PlayMenuClick() => PlaySfx("clique_menu");
    public void PlayMenuNavigate() => PlaySfx("navegar_menu", 0.7f);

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
