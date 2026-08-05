using UnityEngine;
using UnityEditor;

[CustomEditor(typeof(PlatformGrid))]
public class PlatformGridEditor : Editor
{
    private void OnSceneGUI()
    {
        PlatformGrid pg = (PlatformGrid)target;
        if (pg == null) return;

        // Update the serialized object representation to prevent the Inspector from overwriting edits
        serializedObject.Update();

        SerializedProperty widthProp = serializedObject.FindProperty("width");
        float currentWidth = widthProp.floatValue;

        // Calculate the world position of the end point (local X = currentWidth)
        Vector3 startWorld = pg.transform.position;
        Vector3 endPointWorld = pg.transform.TransformPoint(new Vector3(currentWidth, 0f, 0f));

        // Draw a dotted line from the start to the end in the Scene View
        Handles.color = Color.green;
        Handles.DrawDottedLine(startWorld, endPointWorld, 4f);

        // Draw a movement handle at the end point in world coordinates
        // This gives you separate, independent horizontal (X) and vertical (Y) arrows
        EditorGUI.BeginChangeCheck();
        Vector3 newEndPointWorld = Handles.PositionHandle(endPointWorld, Quaternion.identity);

        if (EditorGUI.EndChangeCheck())
        {
            // Record the undo state for both the script and the transform component
            Undo.RecordObject(pg, "Adjust Platform End Point");
            Undo.RecordObject(pg.transform, "Adjust Platform End Point");

            // Calculate the direction from the start position to the new dragged end position
            Vector3 dir = newEndPointWorld - startWorld;

            // Calculate the new rotation angle based on the direction vector
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            pg.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            // Calculate the new width (distance from start to end)
            float newWidth = dir.magnitude;

            // Snap the width to the pixel grid to guarantee pixel perfection
            float pixelSize = 1f / pg.pixelsPerUnit;
            newWidth = Mathf.Round(newWidth / pixelSize) * pixelSize;

            // Enforce a minimum width of at least one pixel
            newWidth = Mathf.Max(pixelSize, newWidth);

            // Update the width property in the serialized object so it is saved immediately
            widthProp.floatValue = newWidth;
            serializedObject.ApplyModifiedProperties();

            // Regenerate the visual girders and the collider
            pg.GeneratePlatform();
            
            // Mark both the component and the transform as dirty so Unity saves the changes
            EditorUtility.SetDirty(pg);
            EditorUtility.SetDirty(pg.transform);
        }
    }
}
