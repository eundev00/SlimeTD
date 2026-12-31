# 슬라임 TD 데이터 구조 설계

수치의 원본은 데이터 저장소 `C:\Projects\SlimeTD-Data\Sheets`(CSV)다. 클라이언트는 CSV를 그대로 옮긴 테이블 JSON(`Assets/TableDatas`)을 전역 `ITableService`로 읽는다. ScriptableObject는 설정과 연출에만 쓴다. 열 설명과 스킬 규칙의 원본은 데이터 저장소 `Sheets/README.md`다.

이름 규칙: 플레이어가 소환하는 것은 `Unit`, 적은 `Enemy`다. `Slime`은 캐릭터·외형 이름에만 쓴다. 꼬리말 없는 `Unit`·`Enemy`는 클라이언트의 맵 위 본체 컴포넌트이고, 서버 프로토콜과 전투 코어는 `UnitInfo`·`UnitState`·`EnemyState`처럼 꼬리말을 붙인다. 유닛의 레벨업 재료는 `UnitExp`다 (화면 표시는 구슬).

## 테이블 파이프라인

```
SlimeTD-Data/Sheets/*.csv  ──(tables-to-json 스킬)──▶  Assets/TableDatas/*.json  ──▶  TableService (전역, Bootstrap에서 계정보다 먼저 로드)
```

| 파일 | 내용 |
|---|---|
| `Common.json` | 스테이지·웨이브를 뺀 모든 테이블 |
| `SingleStages.json`, `CoopStages.json` | 스테이지 |
| `SingleWaves_{codeName}.json`, `CoopWaves_{codeName}.json` | 스테이지 하나의 웨이브. 필요할 때 `LoadWavesAsync`로 읽는다 |

- 파일마다 `{ "테이블 이름": [행, ...] }`. 테이블 이름 = CSV 파일 이름, 키 = CSV 열 이름
- 행 클래스는 `Assets/Scripts/TableData/TableDatas.cs` 한 파일에 `XxxData`로 둔다. 프로퍼티 이름 = 열 이름. 비운 칸은 JSON에 없고 행 클래스 기본값이 된다
- 값을 가공해 합치지 않는다. 여러 테이블을 엮는 계산은 `TableQueries`(확장 메서드)에 둔다
- 이넘은 `TableEnums.cs`에 `Enums.csv`를 옮겨 적는다 (JSON에는 이름 문자열)
- JSON은 손으로 고치지 않는다. 시트는 데이터 저장소에서만 고친다
- 코드에서 "Sheet"라는 이름을 쓰지 않는다

### 테이블 목록

| 테이블 | 행 클래스 | 열 |
|---|---|---|
| `Units` | `UnitData` | `unitId`, `codeName`, `name`, `gradeId`, `enabled`, `attackRange`, `attackInterval`, `critChance`, `critBonus`, `startUnlocked`, `unlockDiamondPrice`, `inGacha`, `attackHitDelay`, `attackDuration` |
| `Grades` | `GradeData` | `gradeId`, `name`, `baseAttack`, `attackGrowthRate`, `gachaWeight`, `sellItemId`, `sellAmount` |
| `LevelUpCosts` | `LevelUpCostData` | `gradeId`, `level`(올리기 전 레벨), `unitExp`, `coin` |
| `UnitProjectiles` | `UnitProjectileData` | `unitId`, `speed`, `hitRadius`, `lifetime` |
| `Skills` | `SkillData` | `skillId`, `name`, `unitId`, `unlockLevel`, `upgradeOf`, `trigger`, `chance`, `cooldown`, `attackHitDelay`, `attackDuration` |
| `SkillEffects` | `SkillEffectData` | `skillId`, `effectType`, `value`, `duration`, `interval` |
| `Enemies` | `EnemyData` | `enemyId`, `codeName`, `kind`, `baseHealth`, `baseSpeed`, `lifeCost`, `goldReward`, `instantGameOver`, `renderGroup`, `radius` |
| `SingleStages` | `SingleStageData` | `stageId`, `codeName`, `name`, `enabled`, `spawnInterval`, `interWaveDelay`, `normalHpGrowth`, `mapKey`, `iconName`, `backgroundName`, `order` |
| `CoopStages` | `CoopStageData` | `stageId`, `codeName`, `difficulty`, `name`, `enabled`, `spawnInterval`, `interWaveDelay`, `normalHpGrowth`, `mapKey` |
| `Waves` | `WaveData` | `wave`, `order`, `enemyId`, `count`, `delay` |
| `StageRewards` | `StageRewardData` | `stageId`, `rewardType`(`Clear` / `FirstClear`), `itemId`, `amount` |
| `Items` | `ItemData` | `itemId`, `codeName`, `name`, `itemType`, `targetId`, `openMode`, `scope` |
| `NewAccount` | `NewAccountData` | `itemId`, `amount` |
| `UnitGachas` | `UnitGachaData` | `gachaId`, `drawCount`, `price`, `guaranteeGradeId` |
| `GameConstants`, `UnitGachaSettings` | `KeyValueData` (`KeyValueTable`로 읽음) | `key`, `value` |

### 새 테이블·열을 넣을 때

- 새 CSV: 변환 스크립트(`.claude/skills/tables-to-json/Convert-Tables.ps1`)의 `$commonTables`, `TableDatas.cs` 행 클래스, `ITableService`/`TableService` 목록·맵, `link.xml` 행 타입
- 새 열: 행 클래스에 같은 이름의 프로퍼티 (없는 열은 조용히 무시된다)
- 이넘 값: `TableEnums.cs`를 `Enums.csv`에 맞춘다. 전투 코어 이넘(`SlimeTD.Battle`)과 값이 같아야 한다
- `GameConstants` 새 key: 코드에서 쓰면 `GameConstantKeys`에 상수 추가
- 새 스테이지: 클라이언트가 이름으로 찾는 스테이지면 `StageCodes`에 추가

### ID 규칙

모든 데이터의 ID는 종류와 상관없이 겹치지 않는다. 한 번 정한 ID는 바꾸지 않는다.

| 종류 | 규칙 |
|---|---|
| 등급 | 1~4 |
| 유닛 | 101~ (3자리) |
| 스킬 | 유닛ID×100+순번 (5자리. 유닛 101 → 10101~) |
| 뽑기 | 1001~ (4자리) |
| 프로필 이미지 | 2001~ (4자리) |
| 스테이지 | 협동 11~19, 싱글 21~ |
| 적 | 6자리. 일반 100001~, 보스 100101~ |
| 아이템 | 7자리. 재화 1000001~ |

게임 중 유닛 인스턴스를 구분하는 번호는 데이터 ID가 아니라 `Unit.SpawnId`다 (생성마다 새로 발급, 저장하지 않음). 전투 메시지에서는 놓인 유닛 번호가 `unit_id`, 종류가 `unit_data_id`다.

## 게임 상수

`GameConstants` 테이블(key / value)이고 `ITableService.GameConstants`(`GetInt`, `GetFloat`)로 읽는다. 코드에서 쓰는 key는 `GameConstantKeys`에 상수로 둔다.

| key | 뜻 |
|---|---|
| `battle.startingLife` | 시작 라이프 (모든 스테이지 공통) |
| `battle.startingGold` | 시작 골드 (인게임) |
| `summonBaseCost` / `summonCostIncrease` | 소환 비용 = 기본 + 증가 × 소환 횟수 |
| `summonGradeId` | 소환 등급 |
| `slowMinSpeedRatio` | 감속 하한 (기본 속도 대비 비율) |
| `bossSlowScale` | 보스에게 걸리는 감속 비율 |
| `unit.attackHitDelay` / `unit.attackDuration` | 유닛·스킬 값이 0일 때 쓰는 타격 시점 / 모션 길이(초) |
| `unit.spawnAttackDelay` | 소환 뒤 첫 공격까지 대기(초) |
| `energy.max` / `energy.costPerBattle` / `energy.recoverMinutes` | 에너지. 클라이언트는 `costPerBattle`만 표시용으로 읽는다 |
| `reward.failRate` / `reward.segmentWaves` | 서버 보상 계산 |
| `nickname.changeDiamond` | 닉네임 변경 비용 (서버) |

새 계정 시작 재화는 `NewAccount` 테이블이고 서버가 지급한다.

## SO (설정·연출)

`Assets/SODatas`(스크립트 `Assets/Scripts/SODatas`)에 둔다.

| 폴더 | 에셋 | 내용 |
|---|---|---|
| `Config/` | `ServerConfig` | 서버 주소 (에디터·모바일 TCP) |
| `Config/` | `GradeStyle`, `GradeStyle_UnitList` | 등급별 색 등 표시 설정 |
| `AttackVisual/` | `AttackVisual` 에셋 | 유닛 기본 공격의 화면 표현 (투사체, 피격 연출) |
| `SkillVisual/` | `SkillVisual_{스킬ID}` | 스킬의 화면 이름·설명·연출·스킬 투사체 (아래 "유닛 스킬") |

## 맵 / 그리드

맵은 프리팹(`Assets/Prefabs/Game/Map/<mapKey>.prefab`, 루트 `GameMap`)이고 스테이지의 `mapKey`로 `GameInitiator`가 로드한다. 맵과 그리드는 1대1이라 그리드는 별도 에셋 없이 맵 프리팹의 `MapZone`이 직접 든다.

```
GridMapData ([Serializable] 클래스, MapZone이 가짐)
├─ centerPosition    : Vector3                  // 맵 중심. 변경 시 origin 재계산
├─ origin            : Vector3                  // 좌하단 기준점 (centerPosition에서 파생)
├─ width, height     : int
└─ cellStates        : GridCellState[]          // HideInInspector, 1차원 배열 (y * width + x)

GridCellState (enum)
├─ Placeable = 0                                // 유닛 배치 가능
├─ Blocked   = 1                                // 배치 불가
└─ Path      = 2                                // 적 이동 경로
```

셀 크기는 `1f` 고정(`FixedCellSize`)이다. `width`/`height` 변경 시 `ResizePreservingCells`가 기존 셀 상태를 최대한 보존한다. 좌표 변환은 `GridUtility`(`GridToWorld`, `WorldToGrid`)를 쓴다.

## 유닛

- 프리팹: `codeName`과 같은 이름의 프리팹(루트 `Unit`)을 `UnitPrefabProvider`가 `enabled`인 유닛만 로드한다
- 썸네일 이름: `Thumb_{codeName}` (`UnitData.ThumbnailName`)
- 공격력(레벨) = `baseAttack × (1 + attackGrowthRate / 100 × (레벨 - 1))` (`TableQueries.GetAttack`, 값은 `Grades`). 공격속도는 레벨로 오르지 않는다
- 모든 공격은 투사체다. 속도·판정 반지름·수명은 `UnitProjectiles`, 모양은 유닛 프리팹의 `ProjectileLauncher`가 가진다
- `attackHitDelay` / `attackDuration`이 0이면 `GameConstants` 기본값을 쓴다
- 판매 보상은 등급의 `sellItemId`·`sellAmount`다 (0이면 판매 불가)
- 레벨업 비용은 `LevelUpCosts`(`ITableService.TryGetLevelUpCost`), 잠긴 유닛의 해금 가격은 `unlockDiamondPrice`다. 둘 다 표시용이고 판정은 서버가 한다
- 공격 판정(타겟, 간격, 치명타, 스킬 발동, 피해)은 전투 코어가 하고 유닛은 공격 이벤트로 모션만 재생한다 (`Unit.PlayAttack`). 이벤트의 타격 틱에 클립의 `OnAttackHit`이 오도록 남은 시간으로 모션 속도를 정한다. 투사체는 이벤트의 발사·도착 틱에 맞춰 날고 피해는 피해 이벤트로 받는다
- **유닛 레벨**은 로비에서 올리는 영구 성장이다. 유닛 종류별로 저장하며 합성과 무관하다. 인게임에서는 오르지 않고, 유닛 생성 시점에 `IUnitLevelService`(전역) 값을 스냅샷으로 받는다

## 적

- 프리팹: `codeName`과 같은 이름의 프리팹(`Assets/Prefabs/Game/Enemy`, 루트 `Enemy`)을 `EnemyPrefabProvider`가 스테이지 웨이브에 나오는 적만 로드한다
- 루트의 `Enemy`: `_bodyCollider`(몸통 충돌체), `_damageTextAnchor`(데미지 숫자 위치), `_vfx`(`EnemyVfx`, 없으면 처치·상태 연출을 건너뛴다)
- `radius`는 프리팹 충돌체의 월드 반지름을 옮긴 값이고 전투 코어가 사거리·투사체 판정에 쓴다. 충돌체나 모델 배율을 바꾸면 시트도 고친다
- 일반 HP는 웨이브 성장률을 곱하고 보스 HP는 `baseHealth` 그대로다. 웨이브 구조와 계산식은 [웨이브 데이터 구조](슬라임TD_웨이브데이터구조.md) 참고

## 유닛 스킬

스킬은 **유닛 한 개에 귀속**된다. `UnitData`는 스킬을 모르고 스킬이 자기 소속(`unitId`)을 가진다.

| 어디 | 내용 |
|---|---|
| `Skills` 테이블 | 언제·얼마나 자주 발동하는지 (`trigger`, `chance`, `cooldown`), 해금(`unlockLevel`), 업그레이드(`upgradeOf`). `name`은 작업자용 |
| `SkillEffects` 테이블 | 발동하면 하는 일(능력). 스킬 하나에 여러 줄일 수 있다 |
| SO `SkillVisual_{스킬ID}` | 화면 이름·설명, 유닛 연출(`vfx`, `vfxAnchor`, `animTrigger`), 적 연출(`hitVfx`, `hitVfxTarget`), 스킬 투사체(`projectile`). 부트스트랩에서 어드레서블 라벨 `SkillVisual`로 전부 읽어 `ISkillVisualService`로 쓴다 |
| 아이콘 | `Assets/Art/UI/SkillIcon/SkillIcon_{스킬ID}.png`(128x128). 스프라이트 이름은 `SkillData.IconName` |

```
ITableService
├─ GetSkills(unitId)                            // 그 유닛의 전체 스킬. 해금 레벨 순, 같으면 ID 순
└─ GetSkillEffects(skillId)                     // 시트 순서

TableQueries
├─ GetActiveSkills(unitId, level, buffer)       // 레벨에 해금됐고, 해금된 업그레이드에 대체되지 않은 스킬만
├─ GetSkillSlots(unitId, level, buffer)         // UI 슬롯용. 계열(upgradeOf로 이어진 스킬들) 하나가 슬롯 하나
├─ GetSkillChain(root, buffer)                  // 계열 전체
└─ GetSkillEffect(skillId, type) / GetStatusEffect(skillId)

SkillSlot (struct)
├─ Root / Current / Next                        // 계열 대표 / 적용 중인 단계(잠겼으면 없음) / 다음에 해금될 단계
└─ IsLocked = Current 없음 → 자물쇠, HasNextUpgrade = Current와 Next 둘 다 있음 → 화살표
```

유닛이 만들어질 때(`Unit.Initialize`) 레벨에 맞는 활성 스킬을 구해 `UnitStats`(상시 스탯 합산)와 `UnitSkillController`에 넘기고, 스킬 투사체가 있으면 풀을 만든다.

- `trigger`, `effectType`의 값 목록은 `Enums.csv`(`TableEnums.cs`)가 원본이다
- `value`: `%`가 붙으면 퍼센트, 없으면 고정값 (`SkillEffectData.IsPercent`, `Amount`). 효과마다 쓸 수 있는 단위와 발동·치명타·상태 규칙은 데이터 저장소 `Sheets/README.md`의 "effectType과 수치 해석"이 원본이다
- 업그레이드: 같은 스킬을 강화하는 단계는 새 행을 만들고 `upgradeOf`에 이전 단계의 스킬 ID를 넣는다. 업그레이드가 해금되면 이전 단계는 비활성이 되고 가장 높게 해금된 단계 하나만 활성이다
- 데미지·치명타·스킬 발동·상태·골드는 전투 코어가 계산하고, 클라이언트는 피해 이벤트(남은 체력 포함), 이동 이벤트(속도 비율, 기절 끝 틱), 골드 변경으로 그린다

## 계정 (메타)

계정은 서버가 들고 확정한다. 클라이언트에 로컬 저장은 없다. Bootstrap에서 서버에 접속·로그인해 계정을 받고, 실패하면 접속 실패 화면을 띄운다.

```
IAccountService (Project 스코프)
├─ Coin, Diamond, PackTicket(뽑기 티켓), Energy, EnergyMax, BestWave : ReactiveProperty<int>
├─ EnergyRecoverAtMs : ReactiveProperty<long>      // 다음 에너지 1 회복 시각 (서버 시계). 0이면 회복하지 않는다
├─ Nickname, NicknameChangeCost
├─ Units            : OwnedUnit[] { Level, Unlocked, UnitExp : ReactiveProperty }   // 유닛별 계정 상태
├─ InitializeAsync()                               // 접속 + 로그인 + 계정 받기
├─ LevelUpAsync / PurchaseUnitAsync / DrawUnitGachaAsync / ChangeNicknameAsync   // 서버 요청. 결과는 응답으로 갱신
└─ SetBestWave(n)                                  // 싱글 전투 종료 응답의 best_wave를 받는다
```

- 서버가 주는 유닛 정보(`UnitInfo`: `unit_id`, `level`, `unlocked`, `unit_exp`)를 `OwnedUnit`으로 옮겨 담는다. 응답에는 값이 바뀐 유닛의 현재 상태가 오고, 클라이언트는 더하지 않고 그대로 덮어쓴다
- 레벨업은 그 유닛의 경험치(`UnitExp`)와 코인을, 해금은 다이아를 쓴다. 차감과 확정은 서버가 하고, 클라이언트의 `CanLevelUp`은 버튼 표시용이다
- 로그인과 레벨업 때 `IUnitLevelService`에 레벨을 반영하며, 게임 씬은 이 값을 그대로 읽는다
- 해금: 시작 해금은 `Units.startUnlocked`로 유닛마다 정한다. 잠긴 유닛은 `unlockDiamondPrice`만큼 다이아를 써서 연다
- 소환/합성 후보는 `IsAvailable`로 해금된 유닛만 거른다. 로비를 거치지 않은 에디터 테스트에서는 제한이 없다
- 클라이언트 테이블의 메타 값(레벨업 비용, 다이아 가격, 뽑기)은 서버가 판정하는 값의 표시용이다
- 에너지 최대치와 다음 회복 시각은 계정 정보로 온다 ([메타 재화와 결과 보상](슬라임TD_메타재화밸런스.md))
- 유저 정보 이름에는 "Data"를 쓰지 않는다 ("Data"는 테이블 데이터)

### 유닛 뽑기

뽑기는 서버가 굴리고 지급까지 끝낸다. 클라이언트에는 굴림 코드가 없고 `UnitGachas`는 표시용(뽑는 수, 티켓 가격)이다.

```
UnitGachaDrawRes
├─ results[]   GachaResult: 뽑힌 순서대로 한 개당 한 줄 (unit_id, grade_id, refund_coin)
├─ units[]     UnitInfo: 값이 바뀐 유닛의 현재 상태
└─ items[]     ItemStack: 값이 바뀐 아이템의 현재 수량 (뽑기 티켓, 환급이 있으면 코인)
```

- `refund_coin`이 0이면 그 유닛의 경험치가 1 올랐고, 0보다 크면 최대 레벨이라 코인으로 환급됐다
- 계정 값은 `units`와 `items`로 갱신한다. `results`는 화면에 보여 주는 용도다 (`UnitGachaDraw`, `UnitGachaResult`)

## 싱글 전투 서버 검증

싱글은 클라이언트가 서버와 같은 전투 코어(`SlimeTD.Battle`)를 로컬에서 돌린다 (`LocalBattleEventSource`). 전투 코어 데이터는 `BattleDataLoader`가 테이블로 만든다. 서버는 시작과 끝만 받고, 전투를 다시 계산하지 않는다. 서버 형식은 서버 저장소 `Protocol/single_battle.proto`.

```
ISingleBattleService (Project 스코프)
├─ StartAsync(stageId)        // 로비 싱글 버튼. 응답의 battle_id, seed, 스테이지(code_name, map_key 등)를 들고 게임 씬을 연다
├─ Seed                       // 로컬 전투 코어의 시드
└─ FinishAsync(승패, 도달 웨이브, 라이프, 골드, 끝 틱)   // 전투 코어 상태에서 읽어 보낸다. 기록 목록은 비워 보낸다
```

- **서버 확인**: 도달 웨이브가 0~최종 웨이브 안인지(승리면 최종 웨이브), 끝 틱이 그 웨이브 시작 틱(승리면 마지막 스폰 끝 틱) 이상인지, 실제 걸린 시간이 게임 시간에 비해 너무 짧지 않은지. 하나라도 어긋나면 `BATTLE_MISMATCH`(보상 없음)이고 이유는 `mismatches`로 온다
- **틱**: 1틱 = 1/30초. 로컬 전투 시계(`LocalBattleClock`)는 `Time.deltaTime`으로 흐르고, 시계가 지난 만큼 코어를 한 틱씩 돌린다
- **입력**: 소환·합성·판매는 다음 틱에 코어 입력으로 넣는다. 합성 짝은 코어 규칙(`FindMergePartner`)으로 찾는다. 판매 보상은 전투 안 재화라 서버가 지급할 것이 없다
- **유닛 레벨**: 계정에서 해금한 유닛과 그 레벨을 쓴다 (서버도 시작할 때 같은 값을 쓴다). 로비를 거치지 않은 에디터 테스트는 `IUnitLevelService` 값을 쓴다
- 진행 중인 싱글 전투가 없으면(게임 씬 단독 실행) 아무 시드로 돌리고 결과를 보내지 않는다
- 끝나기 전에 게임 씬을 나가면 전투를 버린다. 서버 쪽 전투는 다음 시작 때 무효가 된다

## 런타임 상태

테이블은 기준값만 담고, 변화하는 상태는 아래 클래스가 `ReactiveProperty`로 노출한다.

```
UnitStats
├─ AttackRange       : ReactiveProperty<float>  // UnitIndicator가 사거리 원 크기로 쓴다
└─ AttackSpeed       : ReactiveProperty<float>  // UnitAnimator의 모션 속도

EnemyStats (적)
├─ CurrentHealth     : ReactiveProperty<int>    // 피해 이벤트의 남은 체력
└─ IsDead            : bool                     // CurrentHealth <= 0
```

`EnemyStats.Reset(0)`이 풀 반환 시 호출되므로, `IsDead`는 "죽었거나 풀에 반환된 상태"를 뜻한다.
