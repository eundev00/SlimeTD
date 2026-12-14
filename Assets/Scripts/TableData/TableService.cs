using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using VContainer;

// 테이블 JSON은 Addressables 폴더 Assets/TableDatas에 있다 (데이터 저장소 CSV를 tables-to-json 스킬로 옮긴다).
// 파일마다 { "테이블 이름": [행, ...] } 이고, 테이블 이름은 데이터 저장소 CSV 파일 이름과 같다
public class TableService : ITableService
{
    public const string Root = "Assets/TableDatas";

    private const string CommonFile = "Common";
    private const string SingleStagesFile = "SingleStages";
    private const string CoopStagesFile = "CoopStages";
    private const string SingleWavesPrefix = "SingleWaves_";
    private const string CoopWavesPrefix = "CoopWaves_";
    private const string WavesTable = "Waves";

    private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
    {
        ContractResolver = new PrivateSetterResolver(),
        MissingMemberHandling = MissingMemberHandling.Ignore,
    });

    private readonly Func<string, UniTask<string>> _readFile;
    private readonly Dictionary<string, Action<JToken>> _loaders = new Dictionary<string, Action<JToken>>();
    private readonly Dictionary<int, IReadOnlyList<SkillData>> _skillsByTower = new Dictionary<int, IReadOnlyList<SkillData>>();
    private readonly Dictionary<int, IReadOnlyList<SkillEffectData>> _effectsBySkill = new Dictionary<int, IReadOnlyList<SkillEffectData>>();
    private readonly Dictionary<(int GradeId, int Level), LevelUpCostData> _levelUpCostMap = new Dictionary<(int, int), LevelUpCostData>();
    private readonly Dictionary<int, StageData> _stageMap = new Dictionary<int, StageData>();
    private readonly Dictionary<string, StageData> _stageByCode = new Dictionary<string, StageData>();
    private readonly Dictionary<string, int> _itemIdByCode = new Dictionary<string, int>();
    private readonly Dictionary<string, StageWaves> _wavesByCode = new Dictionary<string, StageWaves>();

    public bool IsLoaded { get; private set; }

    public IReadOnlyList<TowerData> Towers { get; private set; } = Array.Empty<TowerData>();
    public IReadOnlyDictionary<int, TowerData> TowerMap { get; private set; } = new Dictionary<int, TowerData>();
    public IReadOnlyList<GradeData> Grades { get; private set; } = Array.Empty<GradeData>();
    public IReadOnlyDictionary<int, GradeData> GradeMap { get; private set; } = new Dictionary<int, GradeData>();
    public IReadOnlyList<LevelUpCostData> LevelUpCosts { get; private set; } = Array.Empty<LevelUpCostData>();
    public IReadOnlyList<TowerProjectileData> TowerProjectiles { get; private set; } = Array.Empty<TowerProjectileData>();
    public IReadOnlyDictionary<int, TowerProjectileData> TowerProjectileMap { get; private set; } = new Dictionary<int, TowerProjectileData>();
    public IReadOnlyList<SkillData> Skills { get; private set; } = Array.Empty<SkillData>();
    public IReadOnlyDictionary<int, SkillData> SkillMap { get; private set; } = new Dictionary<int, SkillData>();
    public IReadOnlyList<SkillEffectData> SkillEffects { get; private set; } = Array.Empty<SkillEffectData>();
    public IReadOnlyList<SlimeData> Slimes { get; private set; } = Array.Empty<SlimeData>();
    public IReadOnlyDictionary<int, SlimeData> SlimeMap { get; private set; } = new Dictionary<int, SlimeData>();
    public IReadOnlyList<SingleStageData> SingleStages { get; private set; } = Array.Empty<SingleStageData>();
    public IReadOnlyList<CoopStageData> CoopStages { get; private set; } = Array.Empty<CoopStageData>();
    public IReadOnlyList<StageRewardData> StageRewards { get; private set; } = Array.Empty<StageRewardData>();
    public IReadOnlyList<ItemData> Items { get; private set; } = Array.Empty<ItemData>();
    public IReadOnlyDictionary<int, ItemData> ItemMap { get; private set; } = new Dictionary<int, ItemData>();
    public IReadOnlyList<NewAccountData> NewAccount { get; private set; } = Array.Empty<NewAccountData>();
    public IReadOnlyList<HunterCardGachaPackData> HunterCardGachaPacks { get; private set; } = Array.Empty<HunterCardGachaPackData>();
    public IReadOnlyDictionary<int, HunterCardGachaPackData> HunterCardGachaPackMap { get; private set; } = new Dictionary<int, HunterCardGachaPackData>();
    public KeyValueTable GameConstants { get; private set; } = new KeyValueTable("GameConstants", null);
    public KeyValueTable HunterCardGachaSettings { get; private set; } = new KeyValueTable("HunterCardGachaSettings", null);

    [Inject]
    public TableService() : this(ReadAddressableAsync)
    {
    }

    // readFile: 파일 이름(확장자 제외) -> JSON 글자. 없으면 null
    public TableService(Func<string, UniTask<string>> readFile)
    {
        _readFile = readFile;
        Register<TowerData>("Towers", rows => { Towers = rows; TowerMap = ToMap("Towers", rows, x => x.TowerId); });
        Register<GradeData>("Grades", rows => { Grades = rows; GradeMap = ToMap("Grades", rows, x => x.GradeId); });
        Register<LevelUpCostData>("LevelUpCosts", rows => { LevelUpCosts = rows; Fill(_levelUpCostMap, "LevelUpCosts", rows, x => (x.GradeId, x.Level)); });
        Register<TowerProjectileData>("TowerProjectiles", rows => { TowerProjectiles = rows; TowerProjectileMap = ToMap("TowerProjectiles", rows, x => x.TowerId); });
        Register<SkillData>("Skills", rows => { Skills = rows; SkillMap = ToMap("Skills", rows, x => x.SkillId); IndexSkills(rows); });
        Register<SkillEffectData>("SkillEffects", rows => { SkillEffects = rows; IndexSkillEffects(rows); });
        Register<SlimeData>("Slimes", rows => { Slimes = rows; SlimeMap = ToMap("Slimes", rows, x => x.SlimeId); });
        Register<SingleStageData>("SingleStages", rows => { SingleStages = rows; IndexStages(rows); });
        Register<CoopStageData>("CoopStages", rows => { CoopStages = rows; IndexStages(rows); });
        Register<StageRewardData>("StageRewards", rows => StageRewards = rows);
        Register<ItemData>("Items", rows => { Items = rows; ItemMap = ToMap("Items", rows, x => x.ItemId); Fill(_itemIdByCode, "Items", rows, x => x.CodeName, x => x.ItemId); });
        Register<NewAccountData>("NewAccount", rows => NewAccount = rows);
        Register<HunterCardGachaPackData>("HunterCardGachaPacks", rows => { HunterCardGachaPacks = rows; HunterCardGachaPackMap = ToMap("HunterCardGachaPacks", rows, x => x.PackId); });
        Register<KeyValueData>("GameConstants", rows => GameConstants = new KeyValueTable("GameConstants", rows));
        Register<KeyValueData>("HunterCardGachaSettings", rows => HunterCardGachaSettings = new KeyValueTable("HunterCardGachaSettings", rows));
    }

    public async UniTask<bool> LoadAsync()
    {
        if (IsLoaded)
            return true;

        foreach (string file in new[] { CommonFile, SingleStagesFile, CoopStagesFile })
        {
            var json = await ReadAsync(file);
            if (json == null || !Apply(file, json))
                return false;
        }

        IsLoaded = true;
        return true;
    }

    public bool TryGetLevelUpCost(int gradeId, int level, out LevelUpCostData cost)
    {
        return _levelUpCostMap.TryGetValue((gradeId, level), out cost);
    }

    public IReadOnlyList<SkillData> GetSkills(int towerId)
    {
        return _skillsByTower.TryGetValue(towerId, out var skills) ? skills : Array.Empty<SkillData>();
    }

    public IReadOnlyList<SkillEffectData> GetSkillEffects(int skillId)
    {
        return _effectsBySkill.TryGetValue(skillId, out var effects) ? effects : Array.Empty<SkillEffectData>();
    }

    public bool TryGetStage(int stageId, out StageData stage)
    {
        return _stageMap.TryGetValue(stageId, out stage);
    }

    public bool TryGetStage(string codeName, out StageData stage)
    {
        stage = null;
        return codeName != null && _stageByCode.TryGetValue(codeName, out stage);
    }

    public bool TryGetItemId(string codeName, out int itemId)
    {
        itemId = 0;
        return codeName != null && _itemIdByCode.TryGetValue(codeName, out itemId);
    }

    public async UniTask<StageWaves> LoadWavesAsync(StageData stage)
    {
        if (stage == null)
            return null;

        if (_wavesByCode.TryGetValue(stage.CodeName, out var cached))
            return cached;

        string file = (stage.Mode == GameMode.Coop ? CoopWavesPrefix : SingleWavesPrefix) + stage.CodeName;
        var json = await ReadAsync(file);
        if (json == null)
            return null;

        try
        {
            var token = json[WavesTable];
            if (token == null)
            {
                Debug.LogError($"[TableService] {file}.json에 {WavesTable} 테이블이 없습니다");
                return null;
            }

            var rows = token.ToObject<List<WaveData>>(Serializer)
                .OrderBy(x => x.Wave)
                .ThenBy(x => x.Order)
                .ToList();
            var waves = new StageWaves(stage, rows);
            _wavesByCode[stage.CodeName] = waves;
            return waves;
        }
        catch (Exception e)
        {
            Debug.LogError($"[TableService] {file}.json 웨이브를 읽지 못했습니다: {e.Message}");
            return null;
        }
    }

    private void Register<T>(string table, Action<List<T>> onLoaded) where T : TableData
    {
        _loaders[table] = token => onLoaded(token.ToObject<List<T>>(Serializer) ?? new List<T>());
    }

    private bool Apply(string file, JObject json)
    {
        foreach (var property in json.Properties())
        {
            if (!_loaders.TryGetValue(property.Name, out var load))
            {
                Debug.LogWarning($"[TableService] {file}.json의 {property.Name}는 등록되지 않은 테이블입니다");
                continue;
            }

            try
            {
                load(property.Value);
            }
            catch (Exception e)
            {
                Debug.LogError($"[TableService] {file}.json {property.Name} 테이블을 읽지 못했습니다: {e.Message}");
                return false;
            }
        }

        return true;
    }

    private async UniTask<JObject> ReadAsync(string file)
    {
        try
        {
            string text = await _readFile(file);
            if (text == null)
            {
                Debug.LogError($"[TableService] 테이블 파일이 없습니다: {Root}/{file}.json");
                return null;
            }

            return JObject.Parse(text);
        }
        catch (Exception e)
        {
            Debug.LogError($"[TableService] 테이블 파일을 읽지 못했습니다: {Root}/{file}.json {e.Message}");
            return null;
        }
    }

    private static async UniTask<string> ReadAddressableAsync(string file)
    {
        var handle = Addressables.LoadAssetAsync<TextAsset>($"{Root}/{file}.json");
        try
        {
            var asset = await handle;
            return handle.Status == AsyncOperationStatus.Succeeded && asset != null ? asset.text : null;
        }
        finally
        {
            if (handle.IsValid())
                Addressables.Release(handle);
        }
    }

    private void IndexSkills(List<SkillData> rows)
    {
        _skillsByTower.Clear();
        foreach (var group in rows.GroupBy(x => x.TowerId))
            _skillsByTower[group.Key] = group.OrderBy(x => x.UnlockLevel).ThenBy(x => x.SkillId).ToList();
    }

    private void IndexSkillEffects(List<SkillEffectData> rows)
    {
        _effectsBySkill.Clear();
        foreach (var group in rows.GroupBy(x => x.SkillId))
            _effectsBySkill[group.Key] = group.ToList();
    }

    private void IndexStages(IEnumerable<StageData> rows)
    {
        foreach (var stage in rows)
        {
            if (!_stageMap.TryAdd(stage.StageId, stage))
                Debug.LogWarning($"[TableService] 스테이지 ID가 중복됩니다: {stage.StageId}");
            if (stage.CodeName != null && !_stageByCode.TryAdd(stage.CodeName, stage))
                Debug.LogWarning($"[TableService] 스테이지 codeName이 중복됩니다: {stage.CodeName}");
        }
    }

    // 중복 키는 첫 행을 쓰고 경고만 남긴다
    private static Dictionary<TKey, T> ToMap<TKey, T>(string table, List<T> rows, Func<T, TKey> key)
    {
        var map = new Dictionary<TKey, T>();
        Fill(map, table, rows, key);
        return map;
    }

    private static void Fill<TKey, T>(Dictionary<TKey, T> map, string table, List<T> rows, Func<T, TKey> key)
    {
        Fill(map, table, rows, key, x => x);
    }

    private static void Fill<TKey, T, TValue>(Dictionary<TKey, TValue> map, string table, List<T> rows, Func<T, TKey> key, Func<T, TValue> value)
    {
        map.Clear();
        foreach (var row in rows)
        {
            var k = key(row);
            if (k == null || !map.TryAdd(k, value(row)))
                Debug.LogWarning($"[TableService] {table} 키가 중복되거나 비어 있습니다: {k}");
        }
    }

    // 행 클래스는 private set이라 Newtonsoft가 쓸 수 있게 열어 준다
    private sealed class PrivateSetterResolver : DefaultContractResolver
    {
        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            var property = base.CreateProperty(member, memberSerialization);
            if (!property.Writable && member is PropertyInfo info)
                property.Writable = info.GetSetMethod(true) != null;
            return property;
        }
    }
}
