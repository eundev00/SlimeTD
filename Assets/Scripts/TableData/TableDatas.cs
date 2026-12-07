using System.Globalization;

// 테이블 한 행. 프로퍼티 이름은 데이터 저장소 CSV의 열 이름과 같다 (JSON 키도 같다). 비운 칸은 JSON에 없고 아래 기본값이 된다
public abstract class TableData
{
}

public class TowerData : TableData
{
    public int TowerId { get; private set; }
    public string CodeName { get; private set; }
    public string Name { get; private set; }
    public int GradeId { get; private set; }
    public TowerAttackType AttackType { get; private set; }
    public bool Enabled { get; private set; } = true;
    public float AttackRange { get; private set; }
    public float AttackInterval { get; private set; }
    public float CritChance { get; private set; }
    public float CritBonus { get; private set; }
    public bool StartUnlocked { get; private set; }
    public int UnlockDiamondPrice { get; private set; }
    public bool InGacha { get; private set; } = true;

    // 0이면 GameConstants hunter.attackHitDelay / hunter.attackDuration
    public float AttackHitDelay { get; private set; }
    public float AttackDuration { get; private set; }

    public string ThumbnailName => $"Thumb_{CodeName}";
}

public class GradeData : TableData
{
    public int GradeId { get; private set; }
    public string Name { get; private set; }
    public float BaseAttack { get; private set; }
    public float AttackGrowthRate { get; private set; }
    public int GachaWeight { get; private set; }

    // 0이면 판매할 수 없다
    public int SellItemId { get; private set; }
    public int SellAmount { get; private set; }
}

public class LevelUpCostData : TableData
{
    public int GradeId { get; private set; }

    // 올리기 전 레벨 (1이면 1 -> 2)
    public int Level { get; private set; }
    public int Cards { get; private set; }
    public int Coin { get; private set; }
}

public class TowerProjectileData : TableData
{
    public int TowerId { get; private set; }
    public float Speed { get; private set; }
    public float HitRadius { get; private set; }
    public float Lifetime { get; private set; }
}

public class SkillData : TableData
{
    public int SkillId { get; private set; }
    public string Name { get; private set; }
    public int TowerId { get; private set; }
    public int UnlockLevel { get; private set; } = 1;
    public int UpgradeOf { get; private set; }
    public SkillTrigger Trigger { get; private set; }
    public float Chance { get; private set; }
    public float Cooldown { get; private set; }
    public SkillEffectType EffectType { get; private set; }

    // 파일 그대로의 문자열. %가 붙으면 퍼센트
    public string Value { get; private set; }
    public float Duration { get; private set; }

    // 0이면 그 타워의 값
    public float AttackHitDelay { get; private set; }
    public float AttackDuration { get; private set; }

    public string IconName => $"SkillIcon_{SkillId}";
    public bool IsUpgrade => UpgradeOf != 0;
    public bool IsPercent => Value != null && Value.Trim().EndsWith("%");

    public float Amount
    {
        get
        {
            if (string.IsNullOrEmpty(Value))
                return 0f;

            string text = Value.Trim().TrimEnd('%');
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float amount) ? amount : 0f;
        }
    }
}

public class SkillVisualData : TableData
{
    public int SkillId { get; private set; }
    public string Description { get; private set; }
    public string VfxKey { get; private set; }
    public VfxAnchor VfxAnchor { get; private set; }
    public string AnimTrigger { get; private set; }
    public string HitVfxKey { get; private set; }
    public SlimeVfxAnchor HitVfxAnchor { get; private set; }

    public bool HasVfx => !string.IsNullOrEmpty(VfxKey);
    public bool HasHitVfx => !string.IsNullOrEmpty(HitVfxKey);
}

public class SlimeData : TableData
{
    public int SlimeId { get; private set; }
    public string CodeName { get; private set; }
    public SlimeKind Kind { get; private set; }
    public int BaseHealth { get; private set; }
    public float BaseSpeed { get; private set; }
    public int LifeCost { get; private set; }
    public int GoldReward { get; private set; }
    public bool InstantGameOver { get; private set; }
    public SlimeRenderGroup RenderGroup { get; private set; }
    public float Radius { get; private set; }

    public bool IsBoss => Kind == SlimeKind.Boss;
}

public abstract class StageData : TableData
{
    public int StageId { get; protected set; }
    public string CodeName { get; protected set; }
    public string Name { get; protected set; }
    public bool Enabled { get; protected set; }
    public int StartingLife { get; protected set; }
    public int StartingGold { get; protected set; }
    public float SpawnInterval { get; protected set; }
    public float InterWaveDelay { get; protected set; }
    public float NormalHpGrowth { get; protected set; }
    public string MapKey { get; protected set; }

    public abstract GameMode Mode { get; }
}

public class SingleStageData : StageData
{
    public override GameMode Mode => GameMode.Single;
}

public class CoopStageData : StageData
{
    public Difficulty Difficulty { get; private set; }

    public override GameMode Mode => GameMode.Coop;
}

public class StageRewardData : TableData
{
    public int StageId { get; private set; }

    // Clear / FirstClear
    public string RewardType { get; private set; }
    public int ItemId { get; private set; }
    public int Amount { get; private set; }
}

public class WaveData : TableData
{
    public int Wave { get; private set; }
    public int Order { get; private set; }
    public int SlimeId { get; private set; }
    public int Count { get; private set; }
    public float Delay { get; private set; }
}

public class ItemData : TableData
{
    public const string Coin = "Coin";
    public const string Diamond = "Diamond";
    public const string PackTicket = "PackTicket";
    public const string Energy = "Energy";
    public const string Gold = "Gold";
    public const string Jelly = "Jelly";

    public int ItemId { get; private set; }
    public string CodeName { get; private set; }
    public string Name { get; private set; }
    public ItemType ItemType { get; private set; }
    public int TargetId { get; private set; }
    public OpenMode OpenMode { get; private set; }
    public ItemScope Scope { get; private set; }
}

public class NewAccountData : TableData
{
    public int ItemId { get; private set; }
    public int Amount { get; private set; }
}

public class HunterCardGachaPackData : TableData
{
    public int PackId { get; private set; }
    public int CardCount { get; private set; }
    public int Price { get; private set; }

    // 0이면 보장 없음
    public int GuaranteeGradeId { get; private set; }

    public bool HasGuarantee => GuaranteeGradeId > 0;
}

// GameConstants, HunterCardGachaSettings
public class KeyValueData : TableData
{
    public string Key { get; private set; }
    public string Value { get; private set; }
}
