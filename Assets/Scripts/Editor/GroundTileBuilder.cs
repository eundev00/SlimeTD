using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 윗면이 평평한 바닥 타일(GroundTile*)과 그 타일로 바꾼 맵(Map_Forest02)을 만든다.
// 원래 타일(Ground*)의 콜라이더 크기·레이어와 윗면 머티리얼 설정을 가져오고, 윗면은 타일마다 한 장짜리 텍스처(T_{타일})를 통째로 쓴다.
// 옆면은 윗면 테두리 색 단색이다. 원래 타일과 Map_Forest01은 건드리지 않는다
public static class GroundTileBuilder
{
    private const string TexturePath = "Assets/Art/Textures/Ground/";
    private const string MeshPath = "Assets/Art/Models/Ground/";
    private const string MaterialPath = "Assets/Art/Materials/Ground/";
    private const string PrefabPath = "Assets/Prefabs/Game/Ground/";
    private const string SourceMap = "Assets/Prefabs/Game/Map/Map_Forest01.prefab";
    private const string TargetMap = "Assets/Prefabs/Game/Map/Map_Forest02.prefab";

    private static readonly (string Source, string Target, string TopMaterial)[] Tiles =
    {
        ("GroundGrassLight", "GroundTileGrassLight", "MAT_Plane_Grass_01_Toon"),
        ("GroundGrassDark", "GroundTileGrassDark", "MAT_Plane_Grass_01_Toon"),
        ("GroundDirtPath", "GroundTileDirtPath", "MAT_Plane_MUD_01_Toon"),
    };

    [MenuItem("SlimeTD/Map/Build Ground Tiles")]
    public static void BuildTiles()
    {
        Directory.CreateDirectory(MeshPath);
        Directory.CreateDirectory(MaterialPath);

        foreach (var tile in Tiles)
            BuildTile(tile.Source, tile.Target, tile.TopMaterial);

        AssetDatabase.SaveAssets();
    }

    [MenuItem("SlimeTD/Map/Build Map Forest02")]
    public static void BuildMap()
    {
        if (!AssetDatabase.CopyAsset(SourceMap, TargetMap) && AssetDatabase.LoadAssetAtPath<GameObject>(TargetMap) == null)
        {
            Debug.LogError($"[GroundTileBuilder] 맵을 복사하지 못했습니다: {SourceMap}");
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(TargetMap);
        int replaced = 0;
        foreach (var tile in Tiles)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath + tile.Source + ".prefab");
            var target = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath + tile.Target + ".prefab");
            if (target == null)
            {
                Debug.LogError($"[GroundTileBuilder] 타일 프리팹이 없습니다. Build Ground Tiles를 먼저 실행하세요: {tile.Target}");
                PrefabUtility.UnloadPrefabContents(root);
                return;
            }

            var instances = root.GetComponentsInChildren<Transform>(true)
                .Where(t => PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)
                    && PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == source)
                .ToList();
            foreach (var old in instances)
            {
                var created = (GameObject)PrefabUtility.InstantiatePrefab(target, old.parent);
                created.name = old.name.Replace(tile.Source, tile.Target);
                created.transform.SetLocalPositionAndRotation(old.localPosition, old.localRotation);
                created.transform.localScale = old.localScale;
                created.transform.SetSiblingIndex(old.GetSiblingIndex());
                created.SetActive(old.gameObject.activeSelf);
                Object.DestroyImmediate(old.gameObject);
                replaced++;
            }
        }

        PrefabUtility.SaveAsPrefabAsset(root, TargetMap);
        PrefabUtility.UnloadPrefabContents(root);
        ResourceKeysGenerator.CreatePrefabKeys();
        Debug.Log($"[GroundTileBuilder] {TargetMap}: 타일 {replaced}개 교체");
    }

    private static void BuildTile(string sourceName, string targetName, string topMaterialName)
    {
        var source = PrefabUtility.LoadPrefabContents(PrefabPath + sourceName + ".prefab");
        try
        {
            var collider = source.GetComponentInChildren<BoxCollider>(true);
            var topRenderer = source.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMaterials.Any(m => m != null && m.name == topMaterialName));
            if (collider == null || topRenderer == null)
            {
                Debug.LogError($"[GroundTileBuilder] {sourceName}에 콜라이더나 윗면({topMaterialName})이 없습니다.");
                return;
            }

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "T_" + targetName + ".png");
            if (texture == null)
            {
                Debug.LogError($"[GroundTileBuilder] 윗면 텍스처가 없습니다: {TexturePath}T_{targetName}.png");
                return;
            }

            var original = topRenderer.sharedMaterials.First(m => m != null && m.name == topMaterialName);
            var top = SaveOrUpdate(CreateTopMaterial(original, texture, targetName + "_Top"), MaterialPath + targetName + "_Top.mat");
            var side = SaveOrUpdate(CreateSideMaterial(top, SampleBorderColor(texture), targetName + "_Side"), MaterialPath + targetName + "_Side.mat");

            // 정육면체로 만들되 윗면 높이는 원래 콜라이더 윗면에 맞춘다. 슬라임 높이는 이 면을 레이캐스트한다
            var bounds = GetWorldBounds(collider);
            var size = new Vector3(bounds.size.x, bounds.size.x, bounds.size.z);
            var center = new Vector3(bounds.center.x, bounds.max.y - size.y * 0.5f, bounds.center.z) - source.transform.position;
            var mesh = SaveOrUpdate(CreateTileMesh(center, size, targetName), MeshPath + targetName + ".asset");

            var root = new GameObject(targetName);
            var body = new GameObject("Tile");
            body.transform.SetParent(root.transform, false);
            body.layer = collider.gameObject.layer;
            GameObjectUtility.SetStaticEditorFlags(body, GameObjectUtility.GetStaticEditorFlags(collider.gameObject));
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            body.AddComponent<MeshRenderer>().sharedMaterials = new[] { top, side };
            var box = body.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath + targetName + ".prefab");
            Object.DestroyImmediate(root);
            Debug.Log($"[GroundTileBuilder] {targetName}: 윗면 {texture.name}, 크기 {size}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(source);
        }
    }

    // 프리팹 편집 씬의 콜라이더는 물리에 등록되지 않아 Collider.bounds가 비어 있을 수 있다
    private static Bounds GetWorldBounds(BoxCollider collider)
    {
        var t = collider.transform;
        var bounds = new Bounds(t.TransformPoint(collider.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f);
            bounds.Encapsulate(t.TransformPoint(collider.center + Vector3.Scale(corner, collider.size)));
        }
        return bounds;
    }

    private static Material CreateTopMaterial(Material original, Texture2D texture, string name)
    {
        var material = new Material(original) { name = name };
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_MainTex", texture);
        material.SetTextureScale("_BaseMap", Vector2.one);
        material.SetTextureOffset("_BaseMap", Vector2.zero);
        return material;
    }

    private static Material CreateSideMaterial(Material top, Color color, string name)
    {
        var material = new Material(top) { name = name };
        material.SetTexture("_BaseMap", null);
        material.SetTexture("_MainTex", null);
        material.SetColor("_BaseColor", color);
        material.SetColor("_Color", color);
        return material;
    }

    // 윗면 텍스처 가장자리(안쪽 몇 픽셀) 평균 색 = 윗면 바깥선 색
    private static Color SampleBorderColor(Texture2D texture)
    {
        var readable = new Texture2D(2, 2);
        readable.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(texture)));
        int x0 = 0, x1 = readable.width - 1, y0 = 0, y1 = readable.height - 1;
        const int inset = 3;
        Color sum = Color.black;
        int count = 0;
        for (int x = x0 + inset; x <= x1 - inset; x++)
        {
            sum += readable.GetPixel(x, y0 + inset) + readable.GetPixel(x, y1 - inset);
            count += 2;
        }
        for (int y = y0 + inset; y <= y1 - inset; y++)
        {
            sum += readable.GetPixel(x0 + inset, y) + readable.GetPixel(x1 - inset, y);
            count += 2;
        }
        Object.DestroyImmediate(readable);
        var color = sum / Mathf.Max(1, count);
        color.a = 1f;
        return color;
    }

    // 서브메쉬 0 = 윗면(텍스처 한 장 전체), 1 = 옆면·밑면(단색)
    private static Mesh CreateTileMesh(Vector3 center, Vector3 size, string name)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var top = new List<int>();
        var sides = new List<int>();

        void Face(Vector3 normal, Vector3 right, Vector3 up, List<int> target, bool mapUv)
        {
            int start = vertices.Count;
            var corners = new[] { -right - up, right - up, right + up, -right + up };
            var cornerUvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            for (int i = 0; i < 4; i++)
            {
                vertices.Add(center + Vector3.Scale(normal + corners[i], size * 0.5f));
                normals.Add(normal);
                uvs.Add(mapUv ? cornerUvs[i] : Vector2.zero);
            }
            target.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }

        Face(Vector3.up, Vector3.right, Vector3.forward, top, true);
        Face(Vector3.down, Vector3.right, Vector3.back, sides, false);
        Face(Vector3.forward, Vector3.left, Vector3.up, sides, false);
        Face(Vector3.back, Vector3.right, Vector3.up, sides, false);
        Face(Vector3.right, Vector3.forward, Vector3.up, sides, false);
        Face(Vector3.left, Vector3.back, Vector3.up, sides, false);

        var mesh = new Mesh { name = name, subMeshCount = 2 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(top, 0);
        mesh.SetTriangles(sides, 1);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    // 다시 만들어도 GUID가 바뀌지 않게 기존 에셋에 덮어쓴다
    private static T SaveOrUpdate<T>(T asset, string path) where T : Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        EditorUtility.CopySerialized(asset, existing);
        existing.name = Path.GetFileNameWithoutExtension(path);
        EditorUtility.SetDirty(existing);
        return existing;
    }
}
