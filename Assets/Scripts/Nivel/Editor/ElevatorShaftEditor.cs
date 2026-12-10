using UnityEngine;
using UnityEditor;

// Alça no Scene View pra ajustar a altura do poço do elevador arrastando o topo, com a base
// parada no lugar — mesma ideia do LadderGridEditor.cs.
[CustomEditor(typeof(ElevatorShaft))]
public class ElevatorShaftEditor : Editor
{
    private void OnSceneGUI()
    {
        ElevatorShaft shaft = (ElevatorShaft)target;
        if (shaft == null) return;

        serializedObject.Update();

        SerializedProperty heightProp = serializedObject.FindProperty("height");
        float currentHeight = heightProp.floatValue;

        Vector3 centerWorld = shaft.transform.position;
        Vector3 topPointWorld = centerWorld + Vector3.up * (currentHeight / 2f);
        Vector3 bottomPointWorld = centerWorld - Vector3.up * (currentHeight / 2f);

        EditorGUI.BeginChangeCheck();

        float handleSize = HandleUtility.GetHandleSize(topPointWorld) * 0.15f;
        Handles.color = Color.yellow;
        Vector3 newTopPointWorld = Handles.Slider(topPointWorld, Vector3.up, handleSize, Handles.ConeHandleCap, 1f);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(shaft, "Adjust Elevator Height");
            Undo.RecordObject(shaft.transform, "Adjust Elevator Height");

            float pixelSize = 1f / shaft.pixelsPerUnit;

            // A base fica fixa; a nova altura é a distância até onde o topo foi arrastado.
            // Mínimo: os dois motores encostados mais uma plataforma de espaço entre eles.
            float newHeight = Mathf.Round((newTopPointWorld.y - bottomPointWorld.y) / pixelSize) * pixelSize;
            newHeight = Mathf.Max(3f, newHeight);

            Vector3 newCenterWorld = bottomPointWorld + Vector3.up * (newHeight / 2f);
            newCenterWorld.x = Mathf.Round(newCenterWorld.x / pixelSize) * pixelSize;
            newCenterWorld.y = Mathf.Round(newCenterWorld.y / pixelSize) * pixelSize;
            shaft.transform.position = newCenterWorld;

            heightProp.floatValue = newHeight;
            serializedObject.ApplyModifiedProperties();

            shaft.Build();

            EditorUtility.SetDirty(shaft);
            EditorUtility.SetDirty(shaft.transform);
        }
    }
}
