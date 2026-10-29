using UnityEngine;

// Camada de Lógica de Jogo: zona de objetivo (vitória do Jogador 1 / Mickey — RF16).
// Basta posicionar e redimensionar este GameObject na Scene (perto do Pete, no topo da
// última escada ou na futura cabine do capitão). O gizmo verde mostra a área exata no Editor.
[RequireComponent(typeof(BoxCollider2D))]
public class GoalZone : MonoBehaviour
{
    [Header("Visualização no Editor")]
    public Color gizmoFillColor = new Color(0.1f, 0.9f, 0.2f, 0.28f);
    public Color gizmoWireColor = new Color(0.1f, 1f, 0.2f, 0.95f);

    private BoxCollider2D boxCollider;

    private void Reset()
    {
        boxCollider = GetComponent<BoxCollider2D>();
        if (boxCollider != null)
        {
            boxCollider.isTrigger = true;
            boxCollider.size = new Vector2(1.5f, 1.5f);
        }
    }

    private void Awake()
    {
        boxCollider = GetComponent<BoxCollider2D>();
        if (boxCollider != null)
        {
            boxCollider.isTrigger = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryTriggerVictory(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryTriggerVictory(other);
    }

    private void TryTriggerVictory(Collider2D other)
    {
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
        {
            return;
        }

        Player player = other.GetComponent<Player>();
        if (player != null && !player.IsFrozen)
        {
            GameManager.Instance.TriggerVictory();
        }
    }

    private void OnDrawGizmos()
    {
        BoxCollider2D col = boxCollider != null ? boxCollider : GetComponent<BoxCollider2D>();
        if (col == null)
        {
            return;
        }

        Matrix4x4 oldMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = gizmoFillColor;
        Gizmos.DrawCube(col.offset, col.size);

        Gizmos.color = gizmoWireColor;
        Gizmos.DrawWireCube(col.offset, col.size);

        Gizmos.matrix = oldMatrix;
    }
}
