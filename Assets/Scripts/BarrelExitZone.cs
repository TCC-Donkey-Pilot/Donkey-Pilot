using System;
using UnityEngine;

// Zona invisível posicionada logo abaixo da área visível da câmera. Quando um barril
// atravessa essa linha (ou seja, sai da tela por baixo da última plataforma), disparamos
// o aviso de saída e destruímos o barril.
//
// A posição e o tamanho são calculados automaticamente a partir da câmera principal, então
// não é preciso ajustar manualmente pra cada resolução/proporção de tela — inclusive útil
// caso a tela final do gabinete físico tenha uma proporção diferente da do editor.
//
// Este é o "gatilho" que futuramente vai avisar o sistema de comunicação com o Arduino/servo
// motor pra liberar a esfera retida no tubo.
[ExecuteAlways]
[RequireComponent(typeof(BoxCollider2D))]
public class BarrelExitZone : MonoBehaviour
{
    // Assinado futuramente pelo script de comunicação serial (ou qualquer outro sistema)
    // que precisar reagir à saída de um barril. Parâmetro: contagem total acumulada.
    public static event Action<int> OnBarrelExited;

    public static int ExitedCount { get; private set; }

    // Reseta o contador (e os inscritos antigos do evento) toda vez que o Play Mode começa,
    // como se fosse uma jogada nova. Necessário porque campos "static" não são zerados
    // automaticamente entre sessões de Play quando "Reload Domain" está desativado nas
    // configurações do Editor (Project Settings > Editor > Enter Play Mode Settings).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetOnPlaySessionStart()
    {
        ExitedCount = 0;
        OnBarrelExited = null;
    }

    [Header("Posicionamento (calculado a partir da câmera)")]
    [Tooltip("Distância abaixo da borda inferior da câmera onde a zona é posicionada")]
    public float marginBelowCamera = 1f;
    [Tooltip("Espessura vertical da zona de detecção")]
    public float zoneHeight = 1f;
    [Tooltip("Margem extra na largura, pra garantir cobertura total mesmo em proporções de tela diferentes")]
    public float widthPadding = 2f;

    private BoxCollider2D triggerCollider;

    private void Awake()
    {
        triggerCollider = GetComponent<BoxCollider2D>();
        triggerCollider.isTrigger = true;
    }

    private void Start()
    {
        PositionZoneBelowCamera();
    }

    // Recalcula no editor sempre que os valores do Inspector mudam, pra você conseguir
    // visualizar o gizmo da zona (linha vermelha) sem precisar dar Play.
    private void OnValidate()
    {
        if (triggerCollider == null)
        {
            triggerCollider = GetComponent<BoxCollider2D>();
        }

        if (triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
        }

        PositionZoneBelowCamera();
    }

    private void PositionZoneBelowCamera()
    {
        Camera targetCamera = Camera.main;
        if (targetCamera == null || triggerCollider == null)
        {
            return;
        }

        float distanceToPlane = Mathf.Abs(targetCamera.transform.position.z);

        Vector3 bottomWorld = targetCamera.ViewportToWorldPoint(new Vector3(0.5f, 0f, distanceToPlane));
        Vector3 leftWorld = targetCamera.ViewportToWorldPoint(new Vector3(0f, 0f, distanceToPlane));
        Vector3 rightWorld = targetCamera.ViewportToWorldPoint(new Vector3(1f, 0f, distanceToPlane));

        float cameraWidth = rightWorld.x - leftWorld.x;
        float zoneCenterY = bottomWorld.y - marginBelowCamera - (zoneHeight / 2f);

        transform.position = new Vector3(bottomWorld.x, zoneCenterY, 0f);
        triggerCollider.size = new Vector2(cameraWidth + widthPadding, zoneHeight);
        triggerCollider.offset = Vector2.zero;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        Barrel barrel = other.GetComponent<Barrel>();
        if (barrel == null)
        {
            return;
        }

        ExitedCount++;
        Debug.Log($"[BarrelExitZone] Barril saiu da tela. Total até agora: {ExitedCount}");
        OnBarrelExited?.Invoke(ExitedCount);

        Destroy(other.gameObject);
    }

    private void OnDrawGizmos()
    {
        BoxCollider2D box = triggerCollider != null ? triggerCollider : GetComponent<BoxCollider2D>();
        if (box == null)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
