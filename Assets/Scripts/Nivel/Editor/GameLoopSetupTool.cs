using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Ferramenta de Editor para criar e configurar o GameManager, GameHUD e a GoalZone
// (zona de vitória com gizmo verde) na cena aberta com 1 clique no menu Tools.
public static class GameLoopSetupTool
{
    [MenuItem("Tools/Donkey Pilot/Setup GameManager e GoalZone na Cena")]
    public static void SetupGameLoop()
    {
        // 1. Garante o GameManager + GameHUD na cena
        GameManager gm = Object.FindFirstObjectByType<GameManager>();
        if (gm == null)
        {
            GameObject gmGo = new GameObject("GameManager");
            gm = gmGo.AddComponent<GameManager>();
            gmGo.AddComponent<GameHUD>();
            Undo.RegisterCreatedObjectUndo(gmGo, "Create GameManager");
        }
        else if (gm.GetComponent<GameHUD>() == null)
        {
            Undo.AddComponent<GameHUD>(gm.gameObject);
        }

        // 2. Garante a GoalZone (trigger de vitória com gizmo verde) na cena
        GoalZone goalZone = Object.FindFirstObjectByType<GoalZone>();
        if (goalZone == null)
        {
            GameObject goalGo = new GameObject("GoalZone");

            // Posiciona por padrão no andar superior próximo ao DonkeyKong/Pete (ou saída superior)
            DonkeyKong dk = Object.FindFirstObjectByType<DonkeyKong>();
            if (dk != null)
            {
                goalGo.transform.position = dk.transform.position + new Vector3(-2.0f, 0f, 0f);
            }
            else
            {
                goalGo.transform.position = new Vector3(1.5f, 1.25f, 0f);
            }

            BoxCollider2D box = goalGo.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.5f, 1.5f);

            goalZone = goalGo.AddComponent<GoalZone>();
            Undo.RegisterCreatedObjectUndo(goalGo, "Create GoalZone");
        }

        Selection.activeGameObject = goalZone.gameObject;
        EditorUtility.SetDirty(gm);
        EditorUtility.SetDirty(goalZone);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog(
            "Loop de Partida Configurado!",
            "Os objetos 'GameManager' (com GameHUD) e 'GoalZone' foram adicionados na Hierarchy da cena!\n\n" +
            "• No 'GameManager', você pode marcar/desmarcar 'Infinite Lives' (Modo Teste sem Game Over).\n" +
            "• O 'GoalZone' (caixa verde na Scene) já está selecionado — basta arrastá-lo para onde quiser que seja a vitória (perto do Pete, topo da escada ou cabine).",
            "OK"
        );
    }
}
