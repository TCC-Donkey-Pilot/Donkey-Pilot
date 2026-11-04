using UnityEditor;
using UnityEngine;

// Editor customizado para o GameHUD: adiciona alças interativas no Scene View para que
// você possa clicar e arrastar com o mouse o Box do BONUS, o SCORE e as VIDAS diretamente na cena!
[CustomEditor(typeof(GameHUD))]
public class GameHUDEditor : Editor
{
    private void OnSceneGUI()
    {
        GameHUD hud = (GameHUD)target;
        if (!hud.showHUD)
        {
            return;
        }

        Camera cam = Camera.main;
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

        // Converte pixel na grade 256x192 para coordenadas de mundo no espaço da câmera
        Vector3 PixelToWorld(Vector2 pixelPos)
        {
            float worldX = camPos.x + (pixelPos.x - GameHUD.ScreenWidth / 2f) / GameHUD.PixelsPerUnit;
            float worldY = camPos.y + (pixelPos.y - GameHUD.ScreenHeight / 2f) / GameHUD.PixelsPerUnit;
            return new Vector3(worldX, worldY, 0f);
        }

        Vector2 WorldToPixel(Vector3 worldPos)
        {
            float px = (worldPos.x - camPos.x) * GameHUD.PixelsPerUnit + GameHUD.ScreenWidth / 2f;
            float py = (worldPos.y - camPos.y) * GameHUD.PixelsPerUnit + GameHUD.ScreenHeight / 2f;
            return new Vector2(px, py);
        }

        // 1. Alça de arrastar para o BONUS BOX
        Vector3 bonusWorldPos = PixelToWorld(new Vector2(hud.bonusBoxPos.x + hud.bonusBoxSize.x / 2f, hud.bonusBoxPos.y + hud.bonusBoxSize.y / 2f));
        EditorGUI.BeginChangeCheck();
        Handles.color = Color.cyan;
        Vector3 newBonusWorld = Handles.PositionHandle(bonusWorldPos, Quaternion.identity);
        Handles.Label(bonusWorldPos + Vector3.up * 0.4f, "BONUS BOX");
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(hud, "Move Bonus Box HUD");
            Vector2 newPixel = WorldToPixel(newBonusWorld);
            hud.bonusBoxPos = new Vector2Int(
                Mathf.RoundToInt(newPixel.x - hud.bonusBoxSize.x / 2f),
                Mathf.RoundToInt(newPixel.y - hud.bonusBoxSize.y / 2f)
            );
            hud.RedrawHUD();
            EditorUtility.SetDirty(hud);
        }

        // 2. Alça de arrastar para o SCORE
        Vector3 scoreWorldPos = PixelToWorld(new Vector2(hud.scorePos.x + 15f, hud.scorePos.y + 3.5f));
        EditorGUI.BeginChangeCheck();
        Handles.color = Color.yellow;
        Vector3 newScoreWorld = Handles.PositionHandle(scoreWorldPos, Quaternion.identity);
        Handles.Label(scoreWorldPos + Vector3.up * 0.4f, "SCORE");
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(hud, "Move Score HUD");
            Vector2 newPixel = WorldToPixel(newScoreWorld);
            hud.scorePos = new Vector2Int(
                Mathf.RoundToInt(newPixel.x - 15f),
                Mathf.RoundToInt(newPixel.y - 3.5f)
            );
            hud.RedrawHUD();
            EditorUtility.SetDirty(hud);
        }

        // 3. Alça de arrastar para as VIDAS
        Vector3 livesWorldPos = PixelToWorld(new Vector2(hud.livesStartPos.x - 12f, hud.livesStartPos.y + 5f));
        EditorGUI.BeginChangeCheck();
        Handles.color = Color.green;
        Vector3 newLivesWorld = Handles.PositionHandle(livesWorldPos, Quaternion.identity);
        Handles.Label(livesWorldPos + Vector3.up * 0.4f, "VIDAS");
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(hud, "Move Lives HUD");
            Vector2 newPixel = WorldToPixel(newLivesWorld);
            hud.livesStartPos = new Vector2Int(
                Mathf.RoundToInt(newPixel.x + 12f),
                Mathf.RoundToInt(newPixel.y - 5f)
            );
            hud.RedrawHUD();
            EditorUtility.SetDirty(hud);
        }
    }
}
