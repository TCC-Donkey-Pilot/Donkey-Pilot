using System.Collections;
using UnityEngine;

// Camada de Apresentação: barril da cutscene de vitória. Este objeto é só um sprite parado
// (enfeite) no nível mais alto. Quando o Mario alcança a GoalZone:
//   1. o sprite parado some e no lugar dele nasce um barril normal (barrel.prefab), com a
//      mesma física e lógica dos outros, só que configurado pra rolar sempre pra direita e
//      nunca descer escada (Barrel.ConfigureForCutscene);
//   2. ele rola, cai na plataforma de baixo, rola de novo e cai no Cano;
//   3. quando encosta no Cano, para (fica parado na plataforma) e avisa o DonkeyKong.cs, que
//      só então começa a queda do Cano (e a tela de vitória só vem depois da queda do Cano).
// Se por algum motivo não acertar o Cano em maxDuration segundos, a cutscene segue mesmo
// assim (não trava o jogo). Ao reiniciar a partida (Jogar novamente), o sprite parado volta.
[RequireComponent(typeof(SpriteRenderer))]
public class VictoryBarrelDrop : MonoBehaviour
{
    [Tooltip("O mesmo barrel.prefab usado pelos spawners")]
    public GameObject barrelPrefab;
    [Tooltip("Pra que lado o barril rola (o Cano fica à direita)")]
    public bool rollRight = true;
    [Tooltip("Tempo máximo (s) esperando o barril acertar o Cano antes de seguir a cutscene mesmo assim")]
    public float maxDuration = 8f;
    [Tooltip("Quanto o centro do barril precisa entrar na área do sprite do Cano pra contar o choque, em unidades (1px = 0.0625). Maior = some mais tarde, mais 'dentro' do Cano")]
    public float hitInset = 0.25f;

    private SpriteRenderer spriteRenderer;
    private Vector3 startPosition;
    private Coroutine dropRoutine;
    private GameObject activeBarrel;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        startPosition = transform.position;
    }

    // Chamado pelo DonkeyKong.cs quando o Mario alcança a GoalZone. hitTarget = sprite do
    // Cano: quando o barril encosta nele, a cutscene continua.
    public void PlayDrop(Renderer hitTarget, System.Action onArrived)
    {
        if (dropRoutine != null)
        {
            StopCoroutine(dropRoutine);
        }
        dropRoutine = StartCoroutine(DropRoutine(hitTarget, onArrived));
    }

    // Jogar novamente: remove o barril da cutscene (rolando ou já parado) e mostra o sprite parado de novo.
    public void ResetToStart()
    {
        if (dropRoutine != null)
        {
            StopCoroutine(dropRoutine);
            dropRoutine = null;
        }

        if (activeBarrel != null)
        {
            Destroy(activeBarrel);
            activeBarrel = null;
        }

        transform.position = startPosition;
        spriteRenderer.enabled = true;
    }

    private IEnumerator DropRoutine(Renderer hitTarget, System.Action onArrived)
    {
        if (barrelPrefab == null)
        {
            Debug.LogWarning($"{name}: VictoryBarrelDrop sem 'barrelPrefab' — o Cano cai sem esperar o barril.");
            dropRoutine = null;
            onArrived?.Invoke();
            yield break;
        }

        // 1. Troca o sprite parado por um barril de verdade, no mesmo lugar
        spriteRenderer.enabled = false;
        activeBarrel = Instantiate(barrelPrefab, transform.position, Quaternion.identity);
        Barrel barrel = activeBarrel.GetComponent<Barrel>();
        if (barrel != null)
        {
            barrel.ConfigureForCutscene(rollRight);
        }
        Collider2D barrelCollider = activeBarrel.GetComponent<Collider2D>();

        // 2. Espera ele encostar no Cano (ou o tempo máximo passar)
        float elapsed = 0f;
        while (elapsed < maxDuration && activeBarrel != null)
        {
            if (hitTarget != null && barrelCollider != null && HasHit(barrelCollider, hitTarget))
            {
                break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // 3. Acertou o Cano: o barril para (e fica parado na plataforma) e a queda do Cano começa.
        // Ele só some no Jogar novamente (ResetToStart).
        if (activeBarrel != null && barrel != null)
        {
            barrel.StopForCutscene();
        }

        dropRoutine = null;
        onArrived?.Invoke();
    }

    // Choque = o centro do barril já entrou hitInset pra dentro da área do sprite do Cano
    // (não basta as bordas se encostarem, senão ele some ainda longe do desenho).
    private bool HasHit(Collider2D barrelCollider, Renderer hitTarget)
    {
        Bounds area = hitTarget.bounds;
        Vector3 shrunkSize = area.size - new Vector3(hitInset * 2f, hitInset * 2f, 0f);
        area.size = Vector3.Max(shrunkSize, Vector3.zero);

        Vector3 barrelCenter = barrelCollider.bounds.center;
        barrelCenter.z = area.center.z;
        return area.Contains(barrelCenter);
    }
}
