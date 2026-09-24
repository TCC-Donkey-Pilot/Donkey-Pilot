using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Ferramenta de Editor para automação completa do setup do Foguinho (Fireball).
// Cria o Fireball.prefab com todos os componentes necessários e configura o
// Furnace_FireballSpawner na cena com 1 único clique no menu do Unity.
public static class FireballSetupTool
{
    [MenuItem("Tools/Donkey Pilot/Setup Fireball (Prefab e Spawner na Cena)")]
    public static void SetupFireball()
    {
        // 1. Carrega todos os sprites da folha dk_sprites
        string spriteSheetPath = "Assets/Sprites/dk_sprites.png";
        Sprite[] allSprites = AssetDatabase.LoadAllAssetsAtPath(spriteSheetPath)
            .OfType<Sprite>()
            .ToArray();

        if (allSprites.Length == 0)
        {
            Debug.LogWarning("[FireballSetup] Nenhum sprite encontrado em " + spriteSheetPath);
        }

        // 2. Cria o GameObject temporário para o Prefab
        GameObject go = new GameObject("Fireball");

        // Componente visual
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        if (allSprites.Length > 0)
        {
            sr.sprite = allSprites[0]; // sprite inicial
        }
        sr.sortingOrder = 5;

        // Física 2D
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.gravityScale = 1f;

        // Colisor 2D
        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.35f;

        // Camada de Lógica de Jogo
        Fireball fireball = go.AddComponent<Fireball>();
        fireball.moveSpeed = 1.8f;
        fireball.ladderDecisionChance = 0.5f;
        fireball.ladderClimbSpeed = 1.2f;

        // Camada de Apresentação
        FireballAnimator animator = go.AddComponent<FireballAnimator>();
        animator.frameRate = 12f;

        // Tenta associar sprites da folha dk_sprites se disponíveis
        // (sprites do foguinho no arcade clássico geralmente são 2 a 4 frames)
        if (allSprites.Length >= 4)
        {
            // Atribui uma amostra de sprites se disponíveis
            animator.fireSprites = allSprites.Take(4).ToArray();
            animator.ladderSprites = allSprites.Skip(2).Take(2).ToArray();
        }

        // 3. Salva como Prefab em Assets/Prefabs/Fireball.prefab
        string prefabDir = "Assets/Prefabs";
        if (!Directory.Exists(prefabDir))
        {
            Directory.CreateDirectory(prefabDir);
        }
        string prefabPath = $"{prefabDir}/Fireball.prefab";
        GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[FireballSetup] Prefab criado com sucesso em: {prefabPath}");

        // 4. Configura o Spawner na cena aberta
        FireballSpawner existingSpawner = Object.FindFirstObjectByType<FireballSpawner>();
        GameObject spawnerGo;

        if (existingSpawner == null)
        {
            spawnerGo = new GameObject("Furnace_FireballSpawner");
            // Posição padrão próxima ao canto inferior direito (fornalha do piso 1)
            spawnerGo.transform.position = new Vector3(3.2f, -3.8f, 0f);
            existingSpawner = spawnerGo.AddComponent<FireballSpawner>();
            Undo.RegisterCreatedObjectUndo(spawnerGo, "Create Fireball Spawner");
        }
        else
        {
            spawnerGo = existingSpawner.gameObject;
        }

        existingSpawner.fireballPrefab = prefabAsset;
        existingSpawner.barrelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/barrel.prefab");
        existingSpawner.fireballInitialDirection = Fireball.InitialDirection.Left;

        EditorUtility.SetDirty(existingSpawner);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog(
            "Setup Concluído!",
            $"O Prefab do Foguinho foi criado em '{prefabPath}' e o 'Furnace_FireballSpawner' foi configurado na cena aberta com sucesso!\n\nFalta arrastar um componente IBallCommunication (ex: MockBallCommunication) para o campo 'Communication Source' do FireballSpawner — ver Assets/Scripts/Comunicacao/README.md.",
            "OK"
        );
    }
}
