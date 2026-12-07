using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MapZone))]
public class MapZoneInspector : Editor
{
    private static readonly string[] PaintModeLabels = { "Placeable", "Blocked", "Path" };

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(serializedObject.FindProperty("_slot"));
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("그리드", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_grid._centerPosition"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_grid._width"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_grid._height"));

        if (serializedObject.ApplyModifiedProperties())
        {
            SceneView.RepaintAll();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("페인트 모드", EditorStyles.boldLabel);

        int selected = GUILayout.Toolbar((int)GridPaintMode.CurrentMode, PaintModeLabels);
        if (selected != (int)GridPaintMode.CurrentMode)
        {
            GridPaintMode.CurrentMode = (GridCellState)selected;
            SceneView.RepaintAll();
        }

        EditorGUILayout.Space();

        var zone = (MapZone)target;

        if (GUILayout.Button("전체 Placeable로 초기화"))
        {
            FillAll(zone, GridCellState.Placeable);
        }

        if (GUILayout.Button("전체 Blocked로 초기화"))
        {
            FillAll(zone, GridCellState.Blocked);
        }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("씬 뷰에서 좌클릭 또는 드래그로 칸을 칠한다.", MessageType.None);
    }

    private static void FillAll(MapZone zone, GridCellState state)
    {
        var grid = zone.GridMapData;
        Undo.RecordObject(zone, "그리드 전체 초기화");

        for (int y = 0; y < grid.Height; y++)
        {
            for (int x = 0; x < grid.Width; x++)
            {
                grid.SetCellState(x, y, state);
            }
        }

        EditorUtility.SetDirty(zone);
        SceneView.RepaintAll();
    }
}
