using UnityEngine;
using UnityEditor;

[CustomEditor(typeof(LadderGrid))]
public class LadderGridEditor : Editor
{
    private void OnSceneGUI()
    {
        LadderGrid lg = (LadderGrid)target;
        if (lg == null) return;

        // Update the serialized object representation
        serializedObject.Update();

        SerializedProperty heightProp = serializedObject.FindProperty("height");
        float currentHeight = heightProp.floatValue;

        // Calculate world positions for the top, bottom, and center of the ladder
        Vector3 centerWorld = lg.transform.position;
        Vector3 topPointWorld = centerWorld + lg.transform.up * (currentHeight / 2f);
        Vector3 bottomPointWorld = centerWorld - lg.transform.up * (currentHeight / 2f);

        // Draw a dotted cyan line along the length of the ladder
        Handles.color = Color.cyan;
        Handles.DrawDottedLine(bottomPointWorld, topPointWorld, 4f);

        // Draw a visual handle (cone) at the top of the ladder
        EditorGUI.BeginChangeCheck();
        
        // Draw a slider handle that can only be dragged along the ladder's vertical (up) axis
        float handleSize = HandleUtility.GetHandleSize(topPointWorld) * 0.15f;
        Vector3 newTopPointWorld = Handles.Slider(topPointWorld, lg.transform.up, handleSize, Handles.ConeHandleCap, 1f);

        if (EditorGUI.EndChangeCheck())
        {
            // Record the undo state for both the component and the transform
            Undo.RecordObject(lg, "Adjust Ladder Height");
            Undo.RecordObject(lg.transform, "Adjust Ladder Height");

            // Define the bottom of the ladder as a fixed point
            Vector3 fixedBottomWorld = centerWorld - lg.transform.up * (currentHeight / 2f);

            // Calculate the new height projected along the ladder's vertical axis
            Vector3 dragVec = newTopPointWorld - fixedBottomWorld;
            float newHeight = Vector3.Dot(dragVec, lg.transform.up);

            // Snap the height to the pixel grid
            float pixelSize = 1f / lg.pixelsPerUnit;
            newHeight = Mathf.Round(newHeight / pixelSize) * pixelSize;

            // Keep the height at a minimum of at least one pixel
            newHeight = Mathf.Max(pixelSize, newHeight);

            // Recalculate the new center position so the bottom of the ladder stays in the exact same place
            Vector3 newCenterWorld = fixedBottomWorld + lg.transform.up * (newHeight / 2f);

            // Snap the center position to the pixel grid
            newCenterWorld.x = Mathf.Round(newCenterWorld.x / pixelSize) * pixelSize;
            newCenterWorld.y = Mathf.Round(newCenterWorld.y / pixelSize) * pixelSize;

            // Set the new position
            lg.transform.position = newCenterWorld;

            // Update the height property in the serialized object so it saves immediately
            heightProp.floatValue = newHeight;
            serializedObject.ApplyModifiedProperties();

            // Regenerate the visual girders and the collider
            lg.GenerateLadder();
            
            // Mark both the component and the transform as dirty so Unity saves the changes
            EditorUtility.SetDirty(lg);
            EditorUtility.SetDirty(lg.transform);
        }
    }
}
