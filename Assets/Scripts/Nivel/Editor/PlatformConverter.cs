using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public class PlatformConverter : EditorWindow
{
    [MenuItem("Tools/Donkey Kong/Convert Scene to Pixel Perfect")]
    public static void ConvertScene()
    {
        // Warn the user and ask for confirmation
        if (!EditorUtility.DisplayDialog("Convert Scene", 
            "This will convert all Platforms and Ladders in the active scene to Pixel Perfect grids.\n\nMake sure to save your scene before proceeding. Do you want to continue?", 
            "Yes", "No"))
        {
            return;
        }

        int platformsConverted = 0;
        int laddersConverted = 0;

        // Find all transforms in the active scene
        Transform[] allTransforms = Object.FindObjectsByType<Transform>();

        foreach (Transform t in allTransforms)
        {
            if (t == null) continue;

            GameObject go = t.gameObject;

            // 1. Process Platforms
            // Layer 6 is Ground, and we check if it has a SpriteRenderer and BoxCollider2D but no PlatformGrid
            if ((go.layer == 6 || go.name.ToLower().Contains("platform")) && 
                go.GetComponent<SpriteRenderer>() != null && 
                go.GetComponent<BoxCollider2D>() != null && 
                go.GetComponent<PlatformGrid>() == null)
            {
                ConvertPlatform(go);
                platformsConverted++;
            }
            // 2. Process Ladders
            // Layer 7 is Ladder, and we check if it has a SpriteRenderer and BoxCollider2D but no LadderGrid
            else if ((go.layer == 7 || go.name.ToLower().Contains("ladder")) && 
                     go.GetComponent<SpriteRenderer>() != null && 
                     go.GetComponent<BoxCollider2D>() != null && 
                     go.GetComponent<LadderGrid>() == null)
            {
                ConvertLadder(go);
                laddersConverted++;
            }
        }

        // Mark the active scene as dirty so the changes can be saved
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog("Conversion Complete", 
            $"Successfully converted:\n- {platformsConverted} Platforms\n- {laddersConverted} Ladders\n\nPlease check the layout and save your scene.", 
            "OK");
    }

    [MenuItem("Tools/Donkey Kong/Merge Adjacent Platforms")]
    public static void MergePlatformsMenu()
    {
        if (!EditorUtility.DisplayDialog("Merge Platforms", 
            "This will merge all adjacent platform segments in the scene into single continuous platforms.\n\nMake sure to save your scene before proceeding. Do you want to continue?", 
            "Yes", "No"))
        {
            return;
        }

        int mergedCount = MergeAdjacentPlatforms();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog("Merge Complete", 
            $"Successfully merged platform segments. Reduced platform count by {mergedCount} GameObjects.", 
            "OK");
    }

    [MenuItem("Tools/Donkey Kong/Attach Script to Ladder Prefab")]
    public static void AttachScriptToLadderPrefab()
    {
        string ladderPath = "Assets/Prefabs/Ladder.prefab";
        GameObject ladderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ladderPath);
        if (ladderPrefab != null)
        {
            if (ladderPrefab.GetComponent<LadderGrid>() == null)
            {
                Undo.RegisterCompleteObjectUndo(ladderPrefab, "Attach LadderGrid to Prefab");
                ladderPrefab.AddComponent<LadderGrid>();
                PrefabUtility.SavePrefabAsset(ladderPrefab);
                Debug.Log("Ladder prefab asset updated successfully!");
                EditorUtility.DisplayDialog("Success", "Ladder prefab asset has been successfully updated with the LadderGrid script!", "OK");
            }
            else
            {
                EditorUtility.DisplayDialog("Info", "Ladder prefab already has the LadderGrid script attached.", "OK");
            }
        }
        else
        {
            EditorUtility.DisplayDialog("Error", "Could not find Ladder prefab at " + ladderPath, "OK");
        }
    }



    public static int MergeAdjacentPlatforms()
    {
        PlatformGrid[] platforms = Object.FindObjectsByType<PlatformGrid>();
        if (platforms.Length == 0) return 0;

        // Group platforms into chains of connected segments
        System.Collections.Generic.List<System.Collections.Generic.List<PlatformGrid>> chains = 
            new System.Collections.Generic.List<System.Collections.Generic.List<PlatformGrid>>();

        foreach (PlatformGrid p in platforms)
        {
            if (p == null) continue;

            // Find all chains that p connects to
            System.Collections.Generic.List<System.Collections.Generic.List<PlatformGrid>> matchingChains = 
                new System.Collections.Generic.List<System.Collections.Generic.List<PlatformGrid>>();
            
            foreach (var chain in chains)
            {
                if (ConnectsToChain(p, chain))
                {
                    matchingChains.Add(chain);
                }
            }

            if (matchingChains.Count == 0)
            {
                // Create a new chain
                var newChain = new System.Collections.Generic.List<PlatformGrid> { p };
                chains.Add(newChain);
            }
            else if (matchingChains.Count == 1)
            {
                // Add to existing chain
                matchingChains[0].Add(p);
            }
            else
            {
                // Merge multiple chains together
                var mergedChain = matchingChains[0];
                mergedChain.Add(p);
                for (int i = 1; i < matchingChains.Count; i++)
                {
                    mergedChain.AddRange(matchingChains[i]);
                    chains.Remove(matchingChains[i]);
                }
            }
        }

        int destroyedCount = 0;

        // For each chain, merge them into the leftmost platform segment
        foreach (var chain in chains)
        {
            if (chain.Count <= 1) continue;

            Vector3 overallStart = Vector3.zero;
            Vector3 overallEnd = Vector3.zero;

            float minX = float.MaxValue;
            float maxX = float.MinValue;

            PlatformGrid representative = null;

            foreach (PlatformGrid p in chain)
            {
                Vector3 pStart = p.transform.position;
                Vector3 pEnd = p.transform.TransformPoint(new Vector3(p.width, 0f, 0f));

                if (pStart.x < minX)
                {
                    minX = pStart.x;
                    overallStart = pStart;
                }
                if (pEnd.x < minX)
                {
                    minX = pEnd.x;
                    overallStart = pEnd;
                }

                if (pStart.x > maxX)
                {
                    maxX = pStart.x;
                    overallEnd = pStart;
                }
                if (pEnd.x > maxX)
                {
                    maxX = pEnd.x;
                    overallEnd = pEnd;
                }

                if (representative == null)
                {
                    representative = p;
                }
            }

            if (representative == null) continue;

            // Configure the representative platform to span the entire chain
            Undo.RegisterCompleteObjectUndo(representative.gameObject, "Merge Platforms");
            representative.transform.position = overallStart;
            
            // Calculate angle and rotation for the merged platform
            Vector3 dir = overallEnd - overallStart;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            representative.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            
            // Set the width
            representative.width = dir.magnitude;
            
            // Regenerate
            representative.GeneratePlatform();

            // Destroy the other duplicate segments
            foreach (PlatformGrid p in chain)
            {
                if (p != representative)
                {
                    Undo.DestroyObjectImmediate(p.gameObject);
                    destroyedCount++;
                }
            }
        }

        return destroyedCount;
    }

    private static bool ConnectsToChain(PlatformGrid p, System.Collections.Generic.List<PlatformGrid> chain)
    {
        Vector3 pStart = p.transform.position;
        Vector3 pEnd = p.transform.TransformPoint(new Vector3(p.width, 0f, 0f));

        foreach (PlatformGrid member in chain)
        {
            Vector3 mStart = member.transform.position;
            Vector3 mEnd = member.transform.TransformPoint(new Vector3(member.width, 0f, 0f));

            // Check if any endpoint of p is close to any endpoint of member
            if (ArePointsClose(pStart, mStart) || ArePointsClose(pStart, mEnd) ||
                ArePointsClose(pEnd, mStart) || ArePointsClose(pEnd, mEnd))
            {
                return true;
            }
        }
        return false;
    }

    private static bool ArePointsClose(Vector3 a, Vector3 b)
    {
        // 1.5 units horizontally (girders are 1 unit wide, so they might be adjacent or slightly overlapping)
        // 0.2 units vertically (1-pixel height difference is 0.0625, 0.2 covers it perfectly)
        float dx = Mathf.Abs(a.x - b.x);
        float dy = Mathf.Abs(a.y - b.y);
        return dx < 1.5f && dy < 0.2f;
    }

    private static void ConvertPlatform(GameObject go)
    {
        Undo.RegisterCompleteObjectUndo(go, "Convert Platform");

        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        BoxCollider2D bc = go.GetComponent<BoxCollider2D>();

        // Store original values
        Sprite sprite = sr.sprite;
        Color color = sr.color;
        Material mat = sr.sharedMaterial;
        int sortingOrder = sr.sortingOrder;
        float width = sr.size.x;

        // Calculate world space start and end points of the original platform
        // Since the platform is centered, the start is at -width/2 and end is at +width/2 locally
        Vector3 worldStart = go.transform.TransformPoint(new Vector3(-width / 2f, 0f, 0f));
        Vector3 worldEnd = go.transform.TransformPoint(new Vector3(width / 2f, 0f, 0f));

        // Determine left-to-right points so startX < endX
        Vector3 leftPoint = worldStart.x < worldEnd.x ? worldStart : worldEnd;
        Vector3 rightPoint = worldStart.x < worldEnd.x ? worldEnd : worldStart;

        // Destroy the old SpriteRenderer first as it's no longer needed on the parent (children will render instead)
        Undo.DestroyObjectImmediate(sr);

        // Add PlatformGrid component
        PlatformGrid pg = Undo.AddComponent<PlatformGrid>(go);
        pg.girderSprite = sprite;
        pg.spriteColor = color;
        pg.spriteMaterial = mat;
        pg.sortingOrder = sortingOrder;

        // Reposition the parent GameObject at the start of the platform (leftPoint)
        go.transform.position = leftPoint;
        
        // Rotate the parent to match the slope from leftPoint to rightPoint
        Vector3 dir = rightPoint - leftPoint;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = Vector3.one;

        // Set the width to the total length
        pg.width = dir.magnitude;

        // Generate the pixel-snapped girders and smooth collider
        pg.GeneratePlatform();

        EditorUtility.SetDirty(go);
    }

    private static void ConvertLadder(GameObject go)
    {
        Undo.RegisterCompleteObjectUndo(go, "Convert Ladder");

        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();

        // Calculate the height in world units (size * scale)
        float originalHeight = sr.size.y * Mathf.Abs(go.transform.localScale.y);

        // Reset rotation and scale to keep it pixel-perfect
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        // Add LadderGrid component
        LadderGrid lg = Undo.AddComponent<LadderGrid>(go);
        lg.height = originalHeight;

        // Generate
        lg.GenerateLadder();

        EditorUtility.SetDirty(go);
    }
}
