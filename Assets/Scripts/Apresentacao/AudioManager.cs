using System;
using System.Collections.Generic;
using UnityEngine;

// Camada de Apresentação: toca os efeitos sonoros (SFX) do jogo reagindo a eventos já
// expostos pela Lógica de Jogo (GameManager, Player, PlayerHealth, PlayerScoreJumpDetector)
// — não decide nenhuma regra, só ouve.
//
// Como adicionar um novo som:
// 1. Arraste o arquivo de áudio para Assets/Audio/SFX (ou peça pra eu copiar).
// 2. No Inspector deste componente, aumente o tamanho de "sounds" em 1, dê um "id" curto
//    (ex: "atingido") e arraste o clipe pro campo "clip".
// 3. Se o evento que deve disparar esse som já existe em código, me peça para assinar esse
//    evento aqui chamando PlaySfx("id"). Se o evento ainda não existe, primeiro precisamos
//    expô-lo na camada de Lógica de Jogo correspondente (do jeito que fizemos com
//    Player.OnJumped, PlayerHealth.OnHit e PlayerScoreJumpDetector.OnObstacleDodged).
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

    [Header("Biblioteca de sons (aumente o tamanho pra adicionar um novo)")]
    public SoundEntry[] sounds;

    [Range(0f, 1f)]
    public float volume = 1f;

    private AudioSource audioSource;
    private readonly Dictionary<string, AudioClip> library = new Dictionary<string, AudioClip>();

    private Player player;
    private PlayerHealth playerHealth;
    private PlayerScoreJumpDetector scoreJumpDetector;
    private bool boundToGameManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;

        RebuildLibrary();
    }

    private void RebuildLibrary()
    {
        library.Clear();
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
        BindGameManager();
        TryBindPlayerPieces();
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnVictory -= HandleVictory;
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

    // GameManager.Instance, o Player e os componentes dele (PlayerHealth,
    // PlayerScoreJumpDetector, este último adicionado em runtime pelo próprio GameManager)
    // podem ainda não existir no frame em que este componente é ativado — por isso tenta de
    // novo a cada frame só o que ainda falta, em vez de assinar tudo de uma vez no OnEnable.
    private void Update()
    {
        if (!boundToGameManager)
        {
            BindGameManager();
        }

        TryBindPlayerPieces();
    }

    private void BindGameManager()
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        GameManager.Instance.OnVictory -= HandleVictory;
        GameManager.Instance.OnVictory += HandleVictory;
        boundToGameManager = true;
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

    private void HandleVictory() => PlaySfx("vitoria");
    private void HandleJump() => PlaySfx("pulo");
    private void HandleHit() => PlaySfx("atingido");
    private void HandleDodge() => PlaySfx("esquiva");

    public void PlaySfx(string id)
    {
        if (library.TryGetValue(id, out AudioClip clip) && clip != null)
        {
            audioSource.PlayOneShot(clip, volume);
        }
    }
}
