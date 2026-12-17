# SlimeTD

3D 캐주얼 타워 디펜스. Bloons TD 구조를 차용하되, "풍선이 터지는" 대신 **"슬라임이 말랑하게 튕기는"** 손맛을 핵심 차별점으로 삼는다.

- 기획서: [Doc/슬라임TD_게임기획서.md](Doc/슬라임TD_게임기획서.md)
- 타워 로스터: [Doc/슬라임TD_타워로스터.md](Doc/슬라임TD_타워로스터.md)
- 타워 스킬 설계: [Doc/슬라임TD_타워스킬설계.md](Doc/슬라임TD_타워스킬설계.md)
- 데이터 구조: [Doc/슬라임TD_데이터구조설계.md](Doc/슬라임TD_데이터구조설계.md)
- 메타 재화 밸런스: [Doc/슬라임TD_메타재화밸런스.md](Doc/슬라임TD_메타재화밸런스.md)
- 웨이브 기획: [Doc/슬라임TD_웨이브기획.md](Doc/슬라임TD_웨이브기획.md)
- 웨이브 데이터: [Doc/슬라임TD_웨이브데이터구조.md](Doc/슬라임TD_웨이브데이터구조.md)
- 슬라임 렌더링: [Doc/슬라임TD_슬라임렌더링.md](Doc/슬라임TD_슬라임렌더링.md)
- 로비 UI: [Doc/슬라임TD_로비UI.md](Doc/슬라임TD_로비UI.md)
- 인게임 UI: [Doc/슬라임TD_인게임UI.md](Doc/슬라임TD_인게임UI.md)
- 팝업 시스템: [Doc/슬라임TD_팝업시스템.md](Doc/슬라임TD_팝업시스템.md)
- WebGL 확인용 빌드: [Doc/슬라임TD_WebGL빌드.md](Doc/슬라임TD_WebGL빌드.md) (WebGL 설정은 커밋하지 않고 빌드 스크립트가 넣는다. Android/iOS 설정을 건드리지 않는다)
**기획 개편 중 (2026-12)**: 타워가 여러 슬라임이고 적은 해골 언데드다. 이름은 적 = `Enemy`, 플레이어가 소환하는 것 = `Tower`이고, `Slime`은 캐릭터·외형 이름에만 쓴다. 본체 컴포넌트는 `TowerUnit` / `EnemyUnit`이다. 기획서·타워 로스터·타워 스킬 설계·웨이브 기획은 개편 전(헌터 vs 슬라임) 내용이다.

**화면**: 모바일 **세로(Portrait) 고정**. UI/카메라/맵 관련 작업은 항상 세로 비율을 기준으로 한다. 자세한 내용은 아래 [5. 세로 화면(Portrait) 기준](#5-세로-화면portrait-기준) 참고.

---

## 1. 기술 스택

| 역할 | 사용 기술 |
|---|---|
| 엔진 | Unity 6000.3.6f1 (URP 17.3) |
| DI | VContainer 1.17.0 |
| UI 패턴 | MVP (Model = Service, View, Presenter) |
| 이벤트 | MessagePipe (+ VContainer Integration) |
| 비동기 | UniTask 2.1.0 |
| Reactive | UniRx (`ReactiveProperty`, `CompositeDisposable`) |
| 프레임 업데이트 | UpdateSubscriptionService (중앙 집중 Update 관리) |
| 경로 이동 | Unity Splines (곡선 경로 생성/이동) |
| 트윈/연출 | DOTween (피격 반응, 처치 연출 등 "손맛" 구현) |
| Safe Area | NotchSolution (노치/펀치홀 기기 대응) |

Unity Object Pool과 ScriptableObject는 엔진 기본 기능이라 스택으로 명시하지 않고 설계 패턴으로만 활용한다.

---

## 2. 아키텍처

### 씬 구조 (Additive 전용)

Bootstrap이 상주하고 그 위에 Lobby / Game을 Additive로 얹는다. **`LoadSceneMode.Single`은 사용하지 않는다** — Bootstrap이 언로드되면 `ProjectLifetimeScope`가 함께 파괴되어 전역 DI가 끊긴다.

```
Bootstrap (상주, ProjectLifetimeScope + UpdateSubscriptionService)
   └─ LobbyScene / GameScene (Additive, 각자 LifetimeScope 보유)
```

씬 전환은 [SceneLoader.cs](Assets/Scripts/Services/SceneService/SceneLoader.cs)의 `TransitionAsync`만 사용한다. 로드 → 언로드 순서를 지키는 이유는 활성 씬을 먼저 언로드하면 Unity가 임의 씬을 활성 씬으로 잡기 때문이다. 씬 이름은 [SceneNames.cs](Assets/Scripts/Constants/SceneNames.cs) 상수를 쓰고 문자열 리터럴을 직접 쓰지 않는다.

### DI (VContainer)

- **`ProjectLifetimeScope`**: 전역 싱글턴 서비스 (`ISceneLoader`, `IUpdateSubscriptionService` 등)
- **`LobbyLifetimeScope` / `GameLifetimeScope`**: 씬 단위 서비스와 씬 내 컴포넌트

VContainer는 씬 전체를 자동 주입하지 않는다. `[Inject]`를 받는 MonoBehaviour는 해당 씬 LifetimeScope에 `RegisterComponentInHierarchy<T>()`로 반드시 등록한다. 주입은 필드 어트리뷰트가 아니라 `[Inject] public void Construct(...)` 메서드 주입을 쓴다.

팝업 Presenter는 `PopupService`가 만드는 자식 스코프에서 해결된다. Presenter가 읽는 씬 서비스는 `Lifetime.Scoped`가 아니라 `Lifetime.Singleton`으로 등록한다. Scoped면 자식 스코프가 별도 인스턴스를 새로 만들어 게임과 다른 빈 상태를 읽는다 (`GameplayService`가 그랬다).

### MVP

| 계층 | 역할 |
|---|---|
| Service (Model) | 게임 로직/상태. MonoBehaviour 아님. 상태는 `ReactiveProperty`로 노출 |
| Presenter | Service ↔ View 중재. Service 구독 → View 갱신, View 입력 → Service 호출 |
| View (MonoBehaviour) | 표현만 담당. 게임 로직을 갖지 않는다 |

UI가 작을 때는 View 하나로 시작하고, 커지면 3계층으로 승격한다 (예: [LobbyHeader.cs](Assets/Scripts/Lobby/LobbyHeader.cs)).

### 컴포넌트 기반 설계

설계는 컴포넌트 기반으로 한다.

### 이벤트 (MessagePipe)

씬/시스템 경계를 넘는 통지는 MessagePipe로 발행한다. 네이밍은 `<주어><과거분사>Event` (`GameProgressEvent`, `HunterGoldGainedEvent`).

단일 객체 내부 상태 변화는 이벤트 대신 `ReactiveProperty`를 쓴다. 이벤트는 "다른 시스템이 알아야 하는 사실"에만 쓴다.

### 프레임 업데이트

개별 MonoBehaviour에 `Update()`를 두지 않는다. [IUpdateSubscriptionService](Assets/Scripts/Services/UpdateService/IUpdateSubscriptionService.cs)에 `IUpdatable` / `ILateUpdatable` / `IFixedUpdatable` / `IPeriodicUpdatable`을 구독한다.

- 매 프레임 필요 없는 로직(타워 타겟 재탐색 등)은 `RegisterPeriodicUpdatable(this, interval)`로 주기 실행한다
- 등록한 곳에서 반드시 해제한다 (`OnDestroy` / `Dispose`)
- Update 목록은 역순 순회 + 인덱스 보정으로 순회 중 등록/해제가 안전하다. 이 인덱스 보정 로직은 건드리지 않는다

### 비동기 (UniTask)

씬 전환, 웨이브 시작 딜레이, 리소스 로딩에 사용한다. 코루틴은 쓰지 않는다.

`CancellationToken`은 취소 주체와 수명이 일치할 때만 붙인다. 씬 전환처럼 **호출자 자신이 파괴되는** 작업에 `GetCancellationTokenOnDestroy()`를 붙이면 자기 전환을 스스로 취소한다.

### 구독 해제

`ReactiveProperty` / MessagePipe 구독은 `CompositeDisposable`에 담고 `OnDestroy`(View) 또는 `Dispose`(Service)에서 해제한다. 해제 누락은 씬 전환 시 메모리 릭과 중복 이벤트의 주된 원인이다.

---

## 3. 코딩 컨벤션

- private 필드: `_camelCase`, `[SerializeField] private`로 인스펙터 노출 (public 필드 금지)
- 인터페이스는 `I` 접두사, 구현체와 파일 분리
- 오브젝트, 프리팹, 에셋 파일 이름은 영문으로 짓는다 (화면에 보이는 텍스트만 한글). 에디터 빌더로 만드는 UI 계층도 같다
- 로그 태그: `[클래스명] 메시지` (예: `Debug.Log($"[SceneLoader] 씬 로드 실패: {sceneName}")`)
- MonoBehaviour 참조는 `Start()`에서 null 체크 후 조기 반환하고, 실패 시 `Debug.Log(..., this)`로 대상 오브젝트를 함께 넘긴다
- 주석과 로그 메시지는 한국어로 작성한다

### 주석

**주석은 최소화한다. 꼭 필요하고 중요도가 높은 내용만 남긴다.**

- 남길 것: 함정, 순서 의존성, 엔진 동작 회피책 등 코드만으로 이해하기 어려운 핵심 정보
  - 예: `// 활성 씬을 먼저 언로드하면 Unity가 임의의 씬을 활성 씬으로 잡는다`
- 남기지 않을 것: 코드를 그대로 읽는 주석, "왜" 설명, 클래스 헤더, 파라미터 나열, 구획 장식용 주석

미완성 지점은 `// TODO:` 한 줄로 남긴다.

---

## 4. 구현 시 주의점

- **전투 진행**: 싱글은 서버와 같은 전투 코어(`SlimeTD.Battle`, `Assets/Scripts/BattleCore`, 서버 저장소에서 복사)를 로컬에서 돌리고, 협동은 서버가 돌린다. 웨이브 일정, 적 이동, 타워 공격·투사체·피해·처치, 소환·합성·판매, 골드·라이프는 모두 전투 코어가 틱(1/30초)으로 정한다. 클라이언트는 판정(타겟 탐색, SphereCast, 범위 피해, 감속 계산)을 돌리지 않고, 화면은 전투 이벤트와 전투 시계(`IBattleClock`)로만 그린다. 적 위치는 마지막 이동 이벤트부터 지난 틱 × 속도다
- **오브젝트 풀링**: 적/투사체는 스폰 빈도가 높다. Unity `ObjectPool<T>`를 쓰고, 반환 시 `ReactiveProperty`와 구독 상태를 반드시 초기화한다
- **밸런스 수치**: 체력/데미지/골드/라이프 차감량은 테이블 데이터로 두고 코드에 하드코딩하지 않는다
- **기획 데이터 파이프라인**: 수치의 원본은 데이터 저장소 `C:\Projects\SlimeTD-Data\Sheets`(CSV)다. 클라이언트 프로젝트 안에 CSV 복사본을 커밋하지 않고, 시트는 데이터 저장소에서만 고친다. 클라이언트는 CSV를 그대로 옮긴 테이블 JSON(`Assets/TableDatas`, 커밋한다)을 전역 `ITableService`로 읽는다 (Bootstrap에서 계정보다 먼저 로드). 행 클래스는 `Assets/Scripts/TableData/TableDatas.cs` 한 파일에 `XxxData`(열 이름 = 프로퍼티 이름)로 두고, 값을 가공해 합치지 않는다 (여러 테이블을 엮는 계산은 `TableQueries`). 반영은 `tables-to-json` 스킬(`.claude/skills/tables-to-json`)로 하고 JSON을 손으로 고치지 않는다. `Common.json`(스테이지·웨이브 외 전부), `SingleStages.json`/`CoopStages.json`, 스테이지마다 `SingleWaves_{codeName}.json`/`CoopWaves_{codeName}.json`(필요할 때 `LoadWavesAsync`로 읽음)으로 나눈다. 전투 코어 데이터는 `BattleDataLoader`가 이 테이블로 만든다 (서버와 같은 검사). 확인은 메뉴 `SlimeTD > Data > Check Battle Data`(맵 파일 비교 포함)인데, 기획 개편 중이라 지금은 보류다: WebGL 빌드에서 뺐고, 싱글 맵은 데이터 저장소로 내보내지 않는다. 스테이지는 `StageCodes`의 codeName으로 찾는다. 코드에서 "Sheet"라는 이름을 쓰지 않는다 (데이터 형식은 바뀔 수 있다). SO는 `Assets/SODatas`(스크립트 `Assets/Scripts/SODatas`)에 둔다: 설정(`ServerConfig`, `GradeStyle`)은 `Config/`, 스킬 연출은 `SkillVisual/`. 타워 프리팹은 `codeName`과 같은 이름의 프리팹(`Assets/Prefabs/Game/Characters`, 루트 `TowerUnit`)을 `TowerPrefabProvider`가 로드하고, 투사체 모양은 타워 프리팹의 `ProjectileLauncher`(`_firePoint`, `_baseProjectile`)가 가진다 (모든 공격은 투사체이고 속도·판정·수명은 시트 값). 적 프리팹도 `codeName`과 같은 이름의 프리팹(`Assets/Prefabs/Game/Enemy`, 루트 `EnemyUnit`)을 `EnemyPrefabProvider`가 로드한다. 프리팹을 추가하면 `PrefabKeys`를 다시 만든다 (`ResourceKeysGenerator.CreatePrefabKeys`). 썸네일 연결은 인스펙터에서 한다. 이넘은 `Assets/Scripts/TableData/TableEnums.cs`에 `Enums.csv`를 옮겨 적은 임시 파일이다 (서버 프로토콜 코드가 생기면 교체). 스킬은 타워 한 개에 귀속되고 TowerData는 스킬을 모른다 (타워 생성 시 `ITableService.GetSkills(towerId)`로 찾는다. 화면 이름·설명·연출·스킬 투사체는 스킬마다 SO `SkillVisual_{스킬ID}`가 갖고, 부트스트랩에서 어드레서블 라벨 `SkillVisual`로 전부 읽어 `ISkillVisualService`로 쓴다. 시트 `name`은 작업자용). 열 설명은 데이터 저장소 `Sheets/README.md`, 상세는 [Doc/슬라임TD_데이터구조설계.md](Doc/슬라임TD_데이터구조설계.md) 참고
- **로비 메인 배경**: 스크롤 없는 한 화면이다. 파랑 그라데이션(`ImgBackground`) 위에 구름과 섬(`LobbyMain/Backdrop`)을 1080×1920 기준으로 놓는다 (웨이브 진행도 맵은 지웠다). 상세는 [Doc/슬라임TD_로비UI.md](Doc/슬라임TD_로비UI.md) 참고
- **데이터 ID 규칙**: 모든 데이터(타워, 스킬 등)의 ID는 종류와 상관없이 서로 겹치지 않아야 한다. 새 시트나 행을 추가할 때 기존 시트의 ID와 비교해 중복을 확인한다. 대역: 타워 101~(3자리), 스킬 타워ID×100+순번(5자리. 타워 101 → 10101~, 타워 103 → 10301~), 적 100001~(6자리, 보스 100101~), 아이템 1000001~(7자리), 프로필 이미지 2001~(4자리, 뽑기 팩 1001~과 앞자리로 구분. `Art/UI/ProfileImage/ProfileImage_{ID}.png`). 한 번 정한 ID는 바꾸지 않고, 추가는 그 타워의 다음 빈 번호를 쓴다. 자릿수가 다르면 구조적으로 겹치지 않으니 새 종류의 데이터는 자릿수가 다른 대역을 잡는다. 게임 중 타워 인스턴스를 구분하는 번호는 데이터 ID가 아니라 `TowerUnit.SpawnId`다 (생성마다 새로 발급, 저장하지 않음)
- **외형 (슬라임, 타워)**: 툰 셰이더 `SlimeTD/SlimeFlatKit` 머티리얼 하나만 쓰고 외곽선은 넣지 않는다 (셰이더에서 외곽선 패스를 지웠다). 타워 색은 팔레트 텍스처를 쓴다. 외곽선을 시도했던 기록은 [Doc/슬라임TD_슬라임렌더링.md](Doc/슬라임TD_슬라임렌더링.md) 5장
- **타워 공격 애니메이션**: 공격 클립에는 `OnAttackHit`(타격 프레임)과 `OnAttackEnd`(모션 끝) 이벤트를 둔다. 공격은 `OnAttackHit`에서 끝나고(없으면 10초 타임아웃), `OnAttackEnd`는 시트 `attackDuration`을 뽑는 기준이다. 공격 간격(`attackInterval`)은 공격 시작에 걸린다. 모션이 간격보다 길 수 있으므로 공격 상태(마지막 상태 포함)와 등장(`Spawn`) 상태에도 공격 트리거 전이를 둬서 다음 공격이 남은 모션을 끊게 한다
- **스킬 아이콘**: `Assets/Art/UI/SkillIcon/SkillIcon_{스킬ID}.png` (128x128 투명 PNG). 새 아이콘은 Texture Type을 Sprite로 바꿔야 아틀라스에 들어간다 (Default면 에러 없이 빠진다). 폴더 전체를 `Assets/Art/Images/SkillIconAtlas.spriteatlasv2`가 묶고, 런타임은 `LoadAsync<SpriteAtlas>(AtlasKeys.SkillIconAtlas)` 후 `GetSprite(skill.IconName)`으로 쓴다. `Assets/Art/Images`는 Addressables 폴더로 등록되어 있고 Sprite Packer 모드는 SpriteAtlasV2다
- **TMP 폰트 글자**: 화면에 보이는 한글(시트의 이름/설명 포함)을 바꾸면 메뉴 `SlimeTD > Data > Trim TMP Fonts To Used Characters`를 다시 실행해야 새 글자가 네모로 깨지지 않는다. 글자 정리는 코드 폴더 `Scripts/Lobby`, `Scripts/Game/Hud`와 데이터만 훑으므로 화면 문구는 그 폴더에 두고 프리팹에 직접 적지 않는다. **닉네임처럼 유저가 입력한 글은 TMP가 아니라 UGUI `Text`에 폰트 파일(`Pretendard-SemiBold.otf`)을 직접 연결한다**
- **인게임 HUD**: 싱글·협동이 같은 `GameHud`·`TowerAction` 프리팹을 쓴다. 인게임 토스트(`GameToast`, 로비 토스트는 따로 만든다)·보스 경고는 씬 캔버스 `Overlay`(팝업 루트 다음 형제)에 떠서 팝업보다 위다 ([인게임 UI](Doc/슬라임TD_인게임UI.md))
- **데이터 스크립트 위치**: 테이블 코드는 `Assets/Scripts/TableData/`, SO 정의는 `Assets/Scripts/SODatas/`에 둔다 (Game/ 아래에 두지 않는다)
- **재화**: 인게임은 골드(소환)와 젤리(강화, 지급처는 추후 작업), 메타는 코인(헌터 레벨업)과 다이아(전설 헌터 구매)다. 팩 티켓(헌터 뽑기 팩)과 에너지(입장)는 서버에 들어갔고 클라이언트 화면도 붙였다 (에너지 부족 충전 팝업은 예정) ([메타 재화 밸런스](Doc/슬라임TD_메타재화밸런스.md)). 경험치·유저 레벨은 없다. 이름이 겹치는 골드는 인게임 재화다 (옛 메타 골드는 코인으로 바꿨다)
- **계정(유저 정보)**: 코인/다이아/헌터 카드(헌터별, `HunterState.Cards`)/헌터 레벨/최고 웨이브/닉네임은 `IAccountService`(전역)가 든다. 유저 정보 이름에는 "Data"를 쓰지 않는다 ("Data"는 테이블 데이터). 계정은 서버가 들고 확정한다: Bootstrap에서 서버에 접속·로그인해 받고(실패하면 Bootstrap의 접속 실패 화면), 레벨업·구매·헌터 카드 뽑기는 서버 요청(`LevelUpAsync`, `PurchaseHunterAsync`, `DrawHunterCardGachaAsync`)이다. 뽑기 확률은 서버가 굴린다. 로컬 저장은 없다. 재화 지급은 아직 서버 기능이 없어 화면에만 반영되고 "서버 미반영" 경고 로그를 남긴다. 싱글 전투는 `ISingleBattleService`가 로비에서 시작 요청(응답의 스테이지와 시드로 게임 씬을 연다)을, 끝나면 결과(승패, 도달 웨이브, 라이프, 골드, 끝 틱)만 보낸다. 서버는 전투를 다시 계산하지 않고 가벼운 확인(웨이브 범위, 끝 틱, 걸린 시간)만 한 뒤 최고 웨이브와 보상을 정한다 ([데이터 구조 설계](Doc/슬라임TD_데이터구조설계.md#싱글-전투-서버-검증)). 서버 주소는 `ServerConfig`(에디터·모바일 TCP), WebGL은 페이지 주소의 `?server=wss://…/ws`다. 네트워크 계층은 `Assets/Scripts/Network`(`GameServerConnection`, 메시지 클래스는 서버 `Protocol/CSharp`에서 복사, 직접 고치지 않음). 타워 레벨은 로비에서 정하고 인게임에서는 오르지 않는다
- **"손맛"이 이 프로젝트의 최우선 품질 기준**이다. 피격/처치 연출은 비용을 아끼지 않는다
- **게임 씬과 맵**: 게임 씬은 `SingleGameScene`, `MultiGameScene` 두 개이고 맵을 갖지 않는다. 맵은 프리팹(`Assets/Prefabs/Game/Map/<mapKey>.prefab`, 루트에 `GameMap`)이고 스테이지의 `mapKey`(CoopStages.csv, SingleStages.csv)로 `GameInitiator`가 로드해 게임 씬에 넣는다. 씬마다 `GameLifetimeScope._stageCode`로 스테이지를 정한다 (싱글 `SingleStage01`, 협동 `CoopNormal`). 맵은 경로(`MapPath`: 입구 번호 + 스플라인) 목록과 배치 구역(`MapZone`: 자리 번호 + 그리드) 목록을 갖는다. 멀티는 두 사람이 맵 하나를 같이 막는 협동이고 경쟁이 아니다: 경로 2개(위·아래 입구 → 가운데 줄 합류 → 기지)와 구역 2개(slot 0 = 나/아래, slot 1 = 팀원/위)다. 웨이브는 게임에 하나(`WaveSpawner`)이고 무리 안에서 입구를 번갈아 내보낸다. 전투 이벤트는 협동은 `CoopBattleEventSource`(서버 이벤트), 싱글은 `LocalBattleEventSource`(로컬 전투 코어)가 받아 같은 화면 `BattleScreenPresenter`에 넘긴다. 적·타워·투사체는 싱글인지 협동인지 모른다. 소환·합성·판매는 `IBattleInput`(이벤트 소스가 구현)에 요청만 보내고 타워는 이벤트로 놓으며, 팀원 구역은 입력 없이 그리기만 한다. 전투가 끝나면 이벤트 소스가 결과 팝업을 연다
- **헌터 연출 확인 씬**: `HunterTestScene`(`HunterTestLifetimeScope`)은 Bootstrap 없이 혼자 실행한다 (서버 접속 없음. `HunterTestRootLifetimeScope`가 전역 서비스를 등록하고 테이블을 읽은 뒤 나머지 오브젝트를 켠다). 전투 코어 대신 `HunterTestEventSource`가 씬에 놓아 둔 적(이름이 codeName으로 시작하는 `EnemyUnit`, 스테이지 웨이브에 나오는 적만)의 자리에 죽지 않는 더미를 세우고 타워 공격·스킬을 흉내 내 같은 화면(`BattleScreenPresenter`)에 넘긴다. 씬에 놓은 적과 맵은 배치용이라 실행 중에는 꺼지고, 맵은 스테이지 `mapKey`로 새로 만든다. 테스트용 변경은 `Scripts/Game/HunterTest` 안에서만 하고 게임 코드를 고치지 않는다. 인게임 HUD(`GameHud`)는 꺼 두고 치트 패널만 쓴다. 치트 패널에서 고른 타워를 빈 칸에 최대 레벨로 놓고(타워를 눌러 판매로 지운다), 스코프 인스펙터에서 더미 체력과 스킬 항상 발동을 정한다. 판정은 대략이라 연출·애니메이션 확인에만 쓴다
- **그리드 배치**: 맵과 그리드는 1대1이라 그리드(`GridMapData`, 직렬화 클래스)는 맵 프리팹의 `MapZone`이 직접 든다 (별도 에셋 없음). 배치 가능/불가/경로 상태를 셀마다 지정하고, 구역 오브젝트를 선택해 에디터 도구(`MapZoneInspector`, `GridSceneViewDrawer`, `GridPaintMode`)로 편집한다
- **적 렌더 순서**: 먼저 나온 적이 위에 보인다. `EnemyDrawOrderService`가 등장 순서대로 `sortingOrder`와 스텐실 값을 매기고(보스는 항상 맨 위), 셰이더 스텐실이 나중 적이 덮지 못하게 한다. 적 높이는 스플라인이 아니라 경로 땅 표면(레이캐스트)이다. 상세 설계는 [Doc/슬라임TD_슬라임렌더링.md](Doc/슬라임TD_슬라임렌더링.md) 참고

---

## 5. 세로 화면(Portrait) 기준

이 게임은 **모바일 세로 고정**이다. 레퍼런스인 Bloons TD는 가로 화면이라, 맵/UI 레이아웃은 그대로 가져올 수 없고 세로에 맞게 재설계해야 한다.

### 기준 해상도

- 기준 해상도: **1080 x 1920** (9:16)
- 대응 범위: 9:16 ~ 9:21 (노치/펀치홀 기기 포함). 화면이 길어질수록 세로 여백이 늘어나는 방향으로 처리한다

### CanvasScaler

모든 Canvas는 아래 설정으로 통일한다.

| 항목 | 값 |
|---|---|
| UI Scale Mode | Scale With Screen Size |
| Reference Resolution | 1080 x 1920 |
| Screen Match Mode | Match Width Or Height |
| Match | **0 (Width 기준)** |

Match를 0으로 두는 이유는 세로 게임에서 **가로 폭이 UI 레이아웃의 제약**이기 때문이다. 높이에 맞추면 긴 화면 기기에서 UI가 가로로 잘린다.

### 레이아웃 원칙

세로는 가로 폭이 좁고 세로가 길다. 이 특성에 맞춰 화면을 세 영역으로 나눈다.

```
┌─────────────────┐
│  상단 HUD       │  골드 / 라이프 / 웨이브 (얇게)
├─────────────────┤
│                 │
│   맵 / 플레이   │  세로로 긴 경로, 화면 대부분 차지
│                 │
├─────────────────┤
│  하단 조작 UI   │  타워 선택 / 배치 / 업그레이드 (엄지 도달 범위)
└─────────────────┘
```

- **하단 조작 UI**: 타워 선택·배치·업그레이드 등 자주 쓰는 조작은 화면 하단에 둔다 (한 손 엄지 도달 범위)
- **상단 HUD**: 골드/라이프/웨이브 표시는 상단에 얇게 배치하고, 조작 요소를 두지 않는다
- **타워 업그레이드 패널**: 가로 화면처럼 옆에 띄울 공간이 없다. 하단에서 올라오는 **바텀시트** 형태로 처리한다
- **Safe Area**: 노치/홈 인디케이터 대응을 위해 상·하단 UI 루트에 Safe Area 적용을 전제로 설계한다

### 카메라 / 맵

- 맵 경로(Spline)는 **세로로 길게** 설계한다. 가로로 넓은 경로는 세로 화면에서 잘리거나 과도하게 축소된다
- 카메라는 세로 비율 기준으로 프레이밍한다. 가로 FOV/orthographic size를 기준으로 잡으면 세로 화면에서 맵이 화면을 못 채운다
- 맵은 한 화면에 다 들어오는 것을 기본으로 하되, 스크롤/줌이 필요하면 **세로 스크롤**만 허용한다

### 화면 방향 설정

`ProjectSettings > Player > Resolution and Presentation`의 Default Orientation은 **Portrait**(`defaultScreenOrientation: 0`)로 고정했고, 가로·거꾸로 세로 회전 허용 플래그는 껐다.

---

## 6. 정리 대상


- 적 부품 코드는 `Enemy`로 바꿨다 (`EnemyStats`, `EnemyPathMover`, `EnemyVfx` 등, 폴더 `Scripts/Game/Enemy`). 코드 식별자에 `Slime`을 쓰지 않는다 (프로젝트 이름 `SlimeTD`, 셰이더 이름·프로퍼티 `_Slime*`, 캐릭터·에셋 이름은 예외). 옛 이름이 남은 곳은 계정·로비 쪽 `Hunter*`이고 뒤에 `Tower`로 바꾼다
- 개편 전 프리팹: 적 슬라임 `Prefabs/Game/Slime_Old`, 헌터 타워 11종(`Prefabs/Game/Characters`의 Archer 등). 지금 데이터는 쓰지 않는다
- 어셈블리 정의(asmdef)는 전투 코어(`SlimeTD.Battle`)에만 있다. 스크립트가 늘어나면 컴파일 시간을 위해 나머지에도 도입을 고려한다

---

## 7. Claude 응답 방식

- 구조/설계를 논의할 때는 코드를 바로 작성하지 않는다. 역할 분리, 클래스/필드 구성, 데이터 흐름까지만 텍스트로 제시한다
- 실제 코드는 사용자가 명시적으로 요청하거나, 구현 단계로 넘어가 실제로 필요한 시점에만 작성한다
