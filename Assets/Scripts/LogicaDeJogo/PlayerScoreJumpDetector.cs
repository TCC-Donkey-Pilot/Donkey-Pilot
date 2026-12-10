using System.Collections.Generic;
using UnityEngine;

// Camada de Lógica de Jogo: detecta quando o jogador salta com sucesso por cima de obstáculos
// (barris ou foguinhos) e pontua de acordo com as regras oficiais do Donkey Kong Arcade (1981):
// - 1 obstáculo no mesmo salto: +100 pontos
// - 2 obstáculos no mesmo salto: +300 pontos
// Possui proteção anti-farm para pontuar apenas 1 vez por obstáculo durante o mesmo salto.
public class PlayerScoreJumpDetector : MonoBehaviour
{
    // Camada de Apresentação (AudioManager) assina este evento pra tocar o SFX de esquiva —
    // dispara uma vez por aterrissagem com pelo menos 1 obstáculo saltado com sucesso.
    public event System.Action OnObstacleDodged;

    // Camada de Apresentação (JumpScorePopup) assina este evento pra mostrar o número dos
    // pontos (pont_100/pont_300). Parâmetros: pontos ganhos e onde estava o obstáculo saltado.
    public event System.Action<int, Vector3> OnJumpScored;

    [Header("Detecção")]
    [Tooltip("Distância máxima abaixo dos pés do Mario para registrar que o perigo foi saltado")]
    public float detectionDepth = 0.85f;
    [Tooltip("Largura da caixa de checagem sob o jogador")]
    public float detectionWidth = 0.65f;

    private Player player;
    private Collider2D playerCollider;

    private bool wasInAir = false;
    private readonly HashSet<Collider2D> clearedHazardsInCurrentJump = new HashSet<Collider2D>();
    private readonly Collider2D[] hitBuffer = new Collider2D[8];
    private Vector3 firstClearedHazardPosition; // onde estava o primeiro obstáculo saltado neste pulo

    private void Awake()
    {
        player = GetComponent<Player>();
        playerCollider = GetComponent<Collider2D>();
    }

    private void Update()
    {
        if (player == null || playerCollider == null || player.IsFrozen)
        {
            clearedHazardsInCurrentJump.Clear();
            wasInAir = false;
            return;
        }

        bool inAir = !player.IsGrounded;

        if (inAir)
        {
            wasInAir = true;
            CheckHazardsBeneath();
        }
        else
        {
            if (wasInAir)
            {
                // Aterrissou: finaliza a contabilidade do salto atual
                EvaluateJumpScore();
                clearedHazardsInCurrentJump.Clear();
                wasInAir = false;
            }
        }
    }

    private void CheckHazardsBeneath()
    {
        float feetY = playerCollider.bounds.min.y;
        float centerX = playerCollider.bounds.center.x;

        // Caixa de sondagem posicionada logo abaixo dos pés do jogador
        Vector2 boxCenter = new Vector2(centerX, feetY - detectionDepth / 2f);
        Vector2 boxSize = new Vector2(detectionWidth, detectionDepth);

        int amount = Physics2D.OverlapBoxNonAlloc(boxCenter, boxSize, 0f, hitBuffer);
        for (int i = 0; i < amount; i++)
        {
            Collider2D col = hitBuffer[i];
            if (col == null || col == playerCollider)
            {
                continue;
            }

            bool isHazard = col.GetComponent<Barrel>() != null || col.GetComponent<Fireball>() != null;
            if (!isHazard)
            {
                continue;
            }

            // O topo do obstáculo deve estar abaixo da linha dos pés do Mario (ele saltou por cima)
            if (col.bounds.max.y <= feetY + 0.15f)
            {
                if (clearedHazardsInCurrentJump.Count == 0)
                {
                    firstClearedHazardPosition = col.bounds.center;
                }
                clearedHazardsInCurrentJump.Add(col);
            }
        }
    }

    private void EvaluateJumpScore()
    {
        int count = clearedHazardsInCurrentJump.Count;
        if (count <= 0 || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
        {
            return;
        }

        int pointsAwarded = 0;
        if (count == 1)
        {
            pointsAwarded = 100; // 1 obstáculo saltado
        }
        else if (count >= 2)
        {
            pointsAwarded = 300; // 2 ou mais obstáculos saltados no mesmo pulo
        }

        GameManager.Instance.AddScore(pointsAwarded);
        OnObstacleDodged?.Invoke();
        OnJumpScored?.Invoke(pointsAwarded, firstClearedHazardPosition);
        Debug.Log($"[Scoring] Salto bem-sucedido sobre {count} obstáculo(s)! +{pointsAwarded} pontos.");
    }

    private void OnDrawGizmosSelected()
    {
        if (playerCollider == null)
        {
            playerCollider = GetComponent<Collider2D>();
        }

        if (playerCollider == null)
        {
            return;
        }

        float feetY = playerCollider.bounds.min.y;
        float centerX = playerCollider.bounds.center.x;

        Gizmos.color = new Color(0f, 0.8f, 1f, 0.4f);
        Gizmos.DrawCube(new Vector2(centerX, feetY - detectionDepth / 2f), new Vector2(detectionWidth, detectionDepth));
        Gizmos.color = new Color(0f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireCube(new Vector2(centerX, feetY - detectionDepth / 2f), new Vector2(detectionWidth, detectionDepth));
    }
}
