using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 전투에 나올 프리팹(유닛, 적, 투사체, 연출)의 메시와 머티리얼을 가림막 뒤에서 한 번 그려 둔다.
// 처음 그릴 때 드는 셰이더 준비와 메시·텍스처 올리기가 첫 소환 순간에 몰리지 않게 한다
public class BattlePreloader
{
    private const int RenderFrames = 2;
    private const float DrawScale = 0.01f;

    private readonly ITableService _tableService;
    private readonly IUnitPrefabProvider _unitPrefabProvider;
    private readonly IEnemyPrefabProvider _enemyPrefabProvider;
    private readonly ISkillVisualService _skillVisualService;

    private readonly HashSet<GameObject> _prefabs = new HashSet<GameObject>();
    private readonly HashSet<(Mesh, Material, int)> _drawKeys = new HashSet<(Mesh, Material, int)>();
    private readonly List<(Mesh mesh, Material material, int subMesh, int layer)> _draws = new List<(Mesh, Material, int, int)>();
    private Mesh _quad;

    public BattlePreloader(ITableService tableService, IUnitPrefabProvider unitPrefabProvider, IEnemyPrefabProvider enemyPrefabProvider,
        ISkillVisualService skillVisualService)
    {
        _tableService = tableService;
        _unitPrefabProvider = unitPrefabProvider;
        _enemyPrefabProvider = enemyPrefabProvider;
        _skillVisualService = skillVisualService;
    }

    public async UniTask PreloadAsync(StageWaves waves, Camera camera)
    {
        if (camera == null)
        {
            Debug.Log("[BattlePreloader] 게임 씬 카메라가 없어 미리 그리지 못했습니다.");
            return;
        }

        CollectUnits();
        CollectEnemies(waves);
        Debug.Log($"[BattlePreloader] 미리 그리기: 프리팹 {_prefabs.Count}개, 메시·머티리얼 조합 {_draws.Count}개");

        // RenderMesh는 부른 프레임에만 그린다
        for (int frame = 0; frame < RenderFrames; frame++)
        {
            Render(camera);
            await UniTask.NextFrame();
        }

        _prefabs.Clear();
        _drawKeys.Clear();
        _draws.Clear();
    }

    private void CollectUnits()
    {
        foreach (var unit in _tableService.Units)
        {
            if (!_unitPrefabProvider.TryGet(unit, out var prefab))
                continue;

            Add(prefab);
            if (_unitPrefabProvider.TryGetSpawnVfx(unit, out var spawnVfx))
                Add(spawnVfx);

            var launcher = prefab.GetComponent<ProjectileLauncher>();
            if (launcher != null)
            {
                Add(launcher.BaseProjectile);
                Add(launcher.BaseHitVfx);
            }

            foreach (var skill in _tableService.GetSkills(unit.UnitId))
            {
                var visual = _skillVisualService.Get(skill.SkillId);
                if (visual == null)
                    continue;

                Add(visual.Vfx);
                Add(visual.HitVfx);
                Add(visual.Projectile);
            }
        }
    }

    private void CollectEnemies(StageWaves waves)
    {
        if (waves == null)
            return;

        for (int wave = 1; wave <= waves.FinalWave; wave++)
        {
            foreach (var group in waves.GetWave(wave))
            {
                if (!_tableService.EnemyMap.TryGetValue(group.EnemyId, out var enemy) || !_enemyPrefabProvider.TryGet(enemy, out var prefab))
                    continue;

                Add(prefab);
                var vfx = prefab.GetComponentInChildren<EnemyVfx>(true);
                if (vfx != null)
                    Add(vfx.DeathVfxPrefab);
            }
        }
    }

    private void Add(GameObject prefab)
    {
        if (prefab == null || !_prefabs.Add(prefab))
            return;

        foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
        {
            var mesh = GetMesh(renderer);
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                int subMesh = Mathf.Min(i, mesh.subMeshCount - 1);
                if (material != null && _drawKeys.Add((mesh, material, subMesh)))
                    _draws.Add((mesh, material, subMesh, renderer.gameObject.layer));
            }
        }
    }

    // 파티클·트레일처럼 메시가 없는 렌더러는 사각형으로 그린다 (머티리얼의 셰이더와 텍스처만 준비하면 된다)
    private Mesh GetMesh(Renderer renderer)
    {
        Mesh mesh = null;
        if (renderer is SkinnedMeshRenderer skinned)
            mesh = skinned.sharedMesh;
        else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter))
            mesh = filter.sharedMesh;
        else if (renderer is ParticleSystemRenderer particle && particle.renderMode == ParticleSystemRenderMode.Mesh)
            mesh = particle.mesh;

        if (mesh != null && mesh.subMeshCount > 0)
            return mesh;

        if (_quad == null)
            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        return _quad;
    }

    private void Render(Camera camera)
    {
        var cameraTransform = camera.transform;
        float depth = Mathf.Lerp(camera.nearClipPlane, camera.farClipPlane, 0.5f);
        var matrix = Matrix4x4.TRS(cameraTransform.position + cameraTransform.forward * depth, cameraTransform.rotation, Vector3.one * DrawScale);

        foreach (var draw in _draws)
        {
            var renderParams = new RenderParams(draw.material) { camera = camera, layer = draw.layer };
            Graphics.RenderMesh(renderParams, draw.mesh, draw.subMesh, matrix);
        }
    }
}
