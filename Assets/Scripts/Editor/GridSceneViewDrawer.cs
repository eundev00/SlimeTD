using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class GridSceneViewDrawer
{
    private static readonly Color PlaceableColor = new Color(0f, 1f, 0f, 0.15f);
    private static readonly Color BlockedColor = new Color(1f, 0f, 0f, 0.15f);
    private static readonly Color PathColor = new Color(1f, 1f, 0f, 0.15f);
    private static readonly Color OutlineColor = new Color(1f, 1f, 1f, 0.4f);
    private static readonly Color LineColor = new Color(1f, 1f, 1f, 0.4f);

    private static readonly Vector3[] CellVertices = new Vector3[4];

    private static bool _isPainting;
    private static int _lastPaintedX = int.MinValue;
    private static int _lastPaintedY = int.MinValue;

    static GridSceneViewDrawer()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        MapZone zone = ResolveZone();
        if (zone == null)
        {
            return;
        }

        GridMapData gridMapData = zone.GridMapData;

        if (Event.current.type == EventType.Repaint)
        {
            DrawCells(gridMapData);
            DrawGridLines(gridMapData);
        }

        DrawCenterHandle(zone);
        HandlePaintInput(zone);
    }

    private static MapZone ResolveZone()
    {
        foreach (Object selected in Selection.objects)
        {
            if (selected is GameObject gameObject)
            {
                MapZone zone = gameObject.GetComponentInParent<MapZone>();
                if (zone != null && zone.gameObject.activeInHierarchy && zone.GridMapData != null)
                {
                    return zone;
                }
            }
        }

        return null;
    }

    private static void DrawCells(GridMapData gridMapData)
    {
        float cellSize = gridMapData.CellSize;
        Vector3 origin = gridMapData.Origin;

        for (int y = 0; y < gridMapData.Height; y++)
        {
            for (int x = 0; x < gridMapData.Width; x++)
            {
                Vector3 corner = origin + new Vector3(x * cellSize, 0f, y * cellSize);
                CellVertices[0] = corner;
                CellVertices[1] = corner + new Vector3(cellSize, 0f, 0f);
                CellVertices[2] = corner + new Vector3(cellSize, 0f, cellSize);
                CellVertices[3] = corner + new Vector3(0f, 0f, cellSize);

                Handles.DrawSolidRectangleWithOutline(
                    CellVertices,
                    GetCellColor(gridMapData.GetCellState(x, y)),
                    OutlineColor);
            }
        }
    }

    private static void DrawGridLines(GridMapData gridMapData)
    {
        float cellSize = gridMapData.CellSize;
        Vector3 origin = gridMapData.Origin;
        float totalWidth = gridMapData.Width * cellSize;
        float totalHeight = gridMapData.Height * cellSize;

        Color previousColor = Handles.color;
        Handles.color = LineColor;

        for (int x = 0; x <= gridMapData.Width; x++)
        {
            Vector3 start = origin + new Vector3(x * cellSize, 0f, 0f);
            Handles.DrawLine(start, start + new Vector3(0f, 0f, totalHeight));
        }

        for (int y = 0; y <= gridMapData.Height; y++)
        {
            Vector3 start = origin + new Vector3(0f, 0f, y * cellSize);
            Handles.DrawLine(start, start + new Vector3(totalWidth, 0f, 0f));
        }

        Handles.color = previousColor;
    }

    private static void DrawCenterHandle(MapZone zone)
    {
        GridMapData gridMapData = zone.GridMapData;
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.PositionHandle(gridMapData.CenterPosition, Quaternion.identity);
        if (!EditorGUI.EndChangeCheck())
        {
            return;
        }

        Undo.RecordObject(zone, "Move Grid Center");
        gridMapData.SetCenterPosition(moved);
        EditorUtility.SetDirty(zone);
        SceneView.RepaintAll();
    }

    private static Color GetCellColor(GridCellState state)
    {
        switch (state)
        {
            case GridCellState.Blocked:
                return BlockedColor;
            case GridCellState.Path:
                return PathColor;
            default:
                return PlaceableColor;
        }
    }

    private static void HandlePaintInput(MapZone zone)
    {
        Event current = Event.current;

        if (current.button != 0 || current.alt)
        {
            return;
        }

        switch (current.type)
        {
            case EventType.MouseDown:
                if (GUIUtility.hotControl != 0)
                {
                    return;
                }

                _isPainting = true;
                _lastPaintedX = int.MinValue;
                _lastPaintedY = int.MinValue;

                if (TryPaint(zone, current.mousePosition))
                {
                    current.Use();
                }
                break;

            case EventType.MouseDrag:
                if (!_isPainting)
                {
                    return;
                }

                TryPaint(zone, current.mousePosition);
                current.Use();
                break;

            case EventType.MouseUp:
                if (!_isPainting)
                {
                    return;
                }

                _isPainting = false;
                _lastPaintedX = int.MinValue;
                _lastPaintedY = int.MinValue;
                current.Use();
                break;
        }
    }

    private static bool TryPaint(MapZone zone, Vector2 mousePosition)
    {
        GridMapData gridMapData = zone.GridMapData;
        if (!TryGetCoordinate(gridMapData, mousePosition, out int x, out int y))
        {
            return false;
        }

        if (x == _lastPaintedX && y == _lastPaintedY)
        {
            return true;
        }

        _lastPaintedX = x;
        _lastPaintedY = y;

        GridCellState mode = GridPaintMode.CurrentMode;
        if (gridMapData.GetCellState(x, y) == mode)
        {
            return true;
        }

        Undo.RecordObject(zone, "Paint Grid Cell");
        gridMapData.SetCellState(x, y, mode);
        EditorUtility.SetDirty(zone);
        SceneView.RepaintAll();
        return true;
    }

    private static bool TryGetCoordinate(GridMapData gridMapData, Vector2 mousePosition, out int x, out int y)
    {
        x = -1;
        y = -1;

        Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
        var plane = new Plane(Vector3.up, gridMapData.Origin);

        if (!plane.Raycast(ray, out float distance))
        {
            return false;
        }

        (x, y) = GridUtility.WorldToGrid(ray.GetPoint(distance), gridMapData);
        return gridMapData.IsValidCoordinate(x, y);
    }
}
