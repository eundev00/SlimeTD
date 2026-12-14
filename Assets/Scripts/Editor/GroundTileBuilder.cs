using System.IO;
using UnityEditor;
using UnityEngine;

// 윗면이 평평한 바닥 타일(Ground*)을 만든다. 모든 타일이 공통 모델(Ground.asset)을 쓰고, 윗면 높이는 이 모델이 정한다 (슬라임 높이는 이 면을 레이캐스트한다).
// 윗면은 타일마다 한 장짜리 텍스처(T_{타일})를 통째로 쓰고, 옆면은 윗면 테두리 색 단색이다
public static class GroundTileBuilder
{
    private const string TexturePath = "Assets/Art/Textures/Ground/";
    private const string MaterialPath = "Assets/Art/Materials/Ground/";
    private const string BaseMaterialPath = "Assets/Art/Materials/Env/";
    private const string PrefabPath = "Assets/Prefabs/Game/Ground/";
    private const string OldPrefabPath = "Assets/Prefabs/Game/Ground/Ground_Old/";
    private const string SharedMeshPath = "Assets/Art/Models/Ground/Ground.asset";
    private const string GroundLayer = "Ground";

    private static readonly (string Target, string BaseMaterial, bool Old)[] Tiles =
    {
        ("GroundGrassLight", "MAT_Plane_Grass_01_Toon", true),
        ("GroundGrassDark", "MAT_Plane_Grass_01_Toon", true),
        ("GroundSand", "MAT_Plane_MUD_01_Toon", true),
        ("GroundDirt1", "MAT_Plane_MUD_01_Toon", false),
        ("GroundDirt2", "MAT_Plane_MUD_01_Toon", false),
        ("GroundDirt3", "MAT_Plane_MUD_01_Toon", false),
        ("GroundStoneLight", "MAT_Plane_Grass_01_Toon", true),
        ("GroundStoneDark", "MAT_Plane_Grass_01_Toon", true),
        ("GroundSnowLight", "MAT_Plane_Grass_01_Toon", true),
        ("GroundSnowDark", "MAT_Plane_Grass_01_Toon", true),
        ("GroundPinkLight", "MAT_Plane_Grass_01_Toon", true),
        ("GroundPinkDark", "MAT_Plane_Grass_01_Toon", true),
    };

    [MenuItem("SlimeTD/Map/Build Ground Tiles")]
    public static void BuildTiles()
    {
        foreach (var tile in Tiles)
            BuildTile(tile.Target, tile.BaseMaterial, tile.Old ? OldPrefabPath : PrefabPath);

        AssetDatabase.SaveAssets();
    }

    private static void BuildTile(string targetName, string baseMaterialName, string prefabPath)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(SharedMeshPath);
        var baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterialPath + baseMaterialName + ".mat");
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath + "T_" + targetName + ".png");
        if (mesh == null || baseMaterial == null || texture == null)
        {
            Debug.LogError($"[GroundTileBuilder] {targetName}: 공통 모델({SharedMeshPath}), 기본 머티리얼({baseMaterialName}), 윗면 텍스처(T_{targetName}.png) 중 없는 것이 있습니다.");
            return;
        }

        var top = SaveOrUpdate(CreateTopMaterial(baseMaterial, texture, targetName + "_Top"), MaterialPath + targetName + "_Top.mat");
        var side = SaveOrUpdate(CreateSideMaterial(top, SampleBorderColor(texture), targetName + "_Side"), MaterialPath + targetName + "_Side.mat");

        var root = new GameObject(targetName);
        var body = new GameObject("Tile");
        body.transform.SetParent(root.transform, false);
        body.layer = LayerMask.NameToLayer(GroundLayer);
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        body.AddComponent<MeshRenderer>().sharedMaterials = new[] { top, side };
        var box = body.AddComponent<BoxCollider>();
        box.center = mesh.bounds.center;
        box.size = mesh.bounds.size;

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath + targetName + ".prefab");
        Object.DestroyImmediate(root);
        Debug.Log($"[GroundTileBuilder] {targetName}: 윗면 {texture.name}");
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
