using UnityEngine;
using System.Collections;

// Camada de Apresentação: só sabe animar o sprite do Cano (parado estático / parado em ciclo /
// preparando o arremesso / soltando o barril / cutscene de vitória). Não conhece o GameManager,
// o Spawner nem nenhum evento do jogo — quem manda tocar cada animação é o DonkeyKong.cs
// (Lógica de Jogo):
// - PlayStatic() antes da partida começar / após um reset (fica parado sem animar)
// - PlayIdle() quando a partida começa (começa o ciclo de espera)
// - PlayWindup() no instante em que o arremesso começa (antes do barril aparecer)
// - PlayRelease() no instante em que o barril de fato sai da mão (sincronizado com o Spawner)
// - PlayVictoryFallSequence() quando o Mario alcança a GoalZone: o Cano cai até fallTarget e
//   fica em loop na pose de "morrendo"/confuso até o callback ser chamado, avisando a Lógica
//   de Jogo que já pode mostrar a tela de resultados
public class DonkeyKongAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;

    [Header("Parado (ciclo contínuo)")]
    public Sprite[] idleSprites;
    public float idleFrameRate = 0.28f;

    [Header("Arremesso")]
    [Tooltip("Frames de preparação, antes do barril soltar (cano_jogando_1, cano_jogando_2)")]
    public Sprite[] windupSprites;
    [Tooltip("Frame em que o barril sai da mão (cano_jogando_3)")]
    public Sprite releaseSprite;
    public float throwFrameRate = 0.12f;
    [Tooltip("Por quanto tempo o frame de soltar o barril fica em tela antes de voltar pro parado")]
    public float releaseHoldDuration = 0.2f;

    [Header("Vitória (cutscene ao alcançar a GoalZone)")]
    [Tooltip("Sprite usado enquanto o Cano cai até a última plataforma (cano_caindo)")]
    public Sprite fallingSprite;
    [Tooltip("Ponto vazio posicionado na última plataforma, até onde o Cano cai")]
    public Transform fallTarget;
    [Tooltip("Velocidade da queda, em unidades por segundo")]
    public float fallSpeed = 4f;
    [Tooltip("Quadros do Cano \"morrendo\"/desmaiado, tocados em loop depois da queda (cano_morrendo_1..3)")]
    public Sprite[] deathSprites;
    public float deathFrameRate = 0.2f;
    [Tooltip("SpriteRenderer (não precisa ser filho do Cano — a posição é ajustada em código) usado pra mostrar a confusão acima da cabeça")]
    public SpriteRenderer confusionRenderer;
    [Tooltip("Deslocamento da confusão em relação à posição do Cano (depois que ele já caiu e parou)")]
    public Vector3 confusionOffset = new Vector3(0f, 1.3f, 0f);
    [Tooltip("Quadros da confusão giratória acima da cabeça (confusao_1/confusao_2)")]
    public Sprite[] confusionSprites;
    public float confusionFrameRate = 0.15f;
    [Tooltip("Por quanto tempo o Cano fica na pose de morrendo/confuso antes do callback avisar que a cutscene terminou")]
    public float deathPoseDuration = 1.5f;

    private Coroutine currentRoutine;
    private Coroutine deathPoseLoop;
    private Coroutine confusionLoop;
    private int idleIndex;
    private Vector3 initialPosition;

    // Disparado no instante em que o Cano termina a queda (atinge fallTarget) na cutscene de vitória.
    public event System.Action OnFallLanded;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        initialPosition = transform.position;
    }

    private void Start()
    {
        // Fica parado e estático (sem animar) até a partida começar — ver PlayIdle(), chamado
        // pelo DonkeyKong.cs quando o GameManager dispara OnMatchStarted.
        PlayStatic();
    }

    // Mostra o primeiro quadro de espera sem animar (antes da partida começar / após um reset)
    public void PlayStatic()
    {
        SetRoutine(null);
        transform.position = initialPosition;
        if (idleSprites != null && idleSprites.Length > 0)
        {
            idleIndex = 0;
            spriteRenderer.sprite = idleSprites[0];
        }
    }

    // Começa o ciclo contínuo de espera — chamado quando a partida de fato começa
    public void PlayIdle()
    {
        SetRoutine(IdleRoutine());
    }

    // Chamado no instante em que o arremesso começa, antes do barril aparecer
    public void PlayWindup()
    {
        SetRoutine(WindupRoutine());
    }

    // Chamado no instante em que o barril de fato sai da mão (sincronizado com o Spawner)
    public void PlayRelease()
    {
        SetRoutine(ReleaseRoutine());
    }

    // Chamado quando o Mario alcança a GoalZone: o Cano cai até fallTarget e entra em loop na
    // pose de morrendo/confuso. Ao final de deathPoseDuration, chama onSequenceComplete — é
    // esse callback que avisa a Lógica de Jogo (GameManager.CompleteVictorySequence) que já
    // pode mostrar a tela de resultados.
    public void PlayVictoryFallSequence(System.Action onSequenceComplete)
    {
        SetRoutine(VictoryFallRoutine(onSequenceComplete));
    }

    private void SetRoutine(IEnumerator routine)
    {
        if (currentRoutine != null)
        {
            StopCoroutine(currentRoutine);
            currentRoutine = null;
        }

        if (deathPoseLoop != null)
        {
            StopCoroutine(deathPoseLoop);
            deathPoseLoop = null;
        }

        if (confusionLoop != null)
        {
            StopCoroutine(confusionLoop);
            confusionLoop = null;
        }

        if (confusionRenderer != null)
        {
            confusionRenderer.enabled = false;
        }

        if (routine != null)
        {
            currentRoutine = StartCoroutine(routine);
        }
    }

    private IEnumerator IdleRoutine()
    {
        if (idleSprites == null || idleSprites.Length == 0)
        {
            yield break;
        }

        while (true)
        {
            spriteRenderer.sprite = idleSprites[idleIndex];
            idleIndex = (idleIndex + 1) % idleSprites.Length;
            yield return new WaitForSeconds(idleFrameRate);
        }
    }

    private IEnumerator WindupRoutine()
    {
        if (windupSprites == null)
        {
            yield break;
        }

        // Importante: NÃO espera depois do último quadro. Se esperasse, o último
        // WaitForSeconds desse loop poderia terminar no mesmíssimo frame do Unity em que o
        // WaitForSeconds do Spawner (throwWindupDelay) também termina — e quem "ganha" a
        // troca de sprite nesse empate é só quem resolve por último naquele frame, então o
        // quadro às vezes nunca chega a ser desenhado na tela. Sem essa espera, a troca pro
        // último quadro de preparação já aconteceu bem antes, sem disputa nenhuma, e ele fica
        // parado ali (sem mais nenhum yield pendente) até o PlayRelease chegar e substituir.
        for (int i = 0; i < windupSprites.Length; i++)
        {
            spriteRenderer.sprite = windupSprites[i];
            bool isLastFrame = i == windupSprites.Length - 1;
            if (!isLastFrame)
            {
                yield return new WaitForSeconds(throwFrameRate);
            }
        }
    }

    private IEnumerator ReleaseRoutine()
    {
        spriteRenderer.sprite = releaseSprite;
        yield return new WaitForSeconds(releaseHoldDuration);
        SetRoutine(IdleRoutine());
    }

    private IEnumerator VictoryFallRoutine(System.Action onSequenceComplete)
    {
        // 1. Cai até a última plataforma (fallTarget), com velocidade constante — a duração da
        // queda varia naturalmente com a distância configurada em cada fase, sem número fixo.
        if (fallTarget != null && fallingSprite != null)
        {
            spriteRenderer.sprite = fallingSprite;
            while ((transform.position - fallTarget.position).sqrMagnitude > 0.0001f)
            {
                transform.position = Vector3.MoveTowards(transform.position, fallTarget.position, fallSpeed * Time.deltaTime);
                yield return null;
            }
            transform.position = fallTarget.position;
        }

        OnFallLanded?.Invoke();

        // 2. Pose de morrendo/confuso em loop, com a confusão giratória acima da cabeça
        deathPoseLoop = StartCoroutine(DeathPoseLoopRoutine());
        if (confusionRenderer != null && confusionSprites != null && confusionSprites.Length > 0)
        {
            confusionLoop = StartCoroutine(ConfusionLoopRoutine());
        }

        yield return new WaitForSeconds(deathPoseDuration);

        if (deathPoseLoop != null)
        {
            StopCoroutine(deathPoseLoop);
            deathPoseLoop = null;
        }

        if (confusionLoop != null)
        {
            StopCoroutine(confusionLoop);
            confusionLoop = null;
        }

        if (confusionRenderer != null)
        {
            confusionRenderer.enabled = false;
        }

        onSequenceComplete?.Invoke();
    }

    private IEnumerator DeathPoseLoopRoutine()
    {
        if (deathSprites == null || deathSprites.Length == 0)
        {
            yield break;
        }

        int i = 0;
        while (true)
        {
            spriteRenderer.sprite = deathSprites[i];
            i = (i + 1) % deathSprites.Length;
            yield return new WaitForSeconds(deathFrameRate);
        }
    }

    private IEnumerator ConfusionLoopRoutine()
    {
        // Não é filho do Cano, então a posição é ajustada aqui, uma vez — ele já está parado
        // (caiu e entrou na pose de morrendo) quando esse loop começa.
        confusionRenderer.transform.position = transform.position + confusionOffset;
        confusionRenderer.enabled = true;
        int i = 0;
        while (true)
        {
            confusionRenderer.sprite = confusionSprites[i];
            i = (i + 1) % confusionSprites.Length;
            yield return new WaitForSeconds(confusionFrameRate);
        }
    }
}
