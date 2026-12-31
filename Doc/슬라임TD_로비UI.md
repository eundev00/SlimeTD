# 슬라임TD — 로비 UI

로비는 `LobbyScene`(Bootstrap 위에 Additive)에 있고 `LobbyLifetimeScope`가 씬 단위 서비스를 등록한다. 화면 규칙(1080×1920, 세로 고정, CanvasScaler Match 0)은 [CLAUDE.md](../CLAUDE.md)를 따른다.

## 구조

```
LobbyScene
 └─ LobbyMain 프리팹 ── ImgBackground + Backdrop(구름·섬) + Header(LobbyHeader 프리팹) + BottomButtons
     └─ BattleTab (BattleView)   메인 화면
LobbyLifetimeScope  (_popupRoot를 인스펙터에서 받는다)
 ├─ LobbyHeader                 재화 칩 초기화
 ├─ LobbyProfileView            프로필 닉네임
 ├─ BattleView + BattlePresenter (EntryPoint)            전투 시작 버튼 → 게임 씬 전환
 ├─ StageSelectionService       고른 싱글 스테이지 (월드맵)
 ├─ UnitGachaService            유닛 뽑기 요청
 └─ PopupService (EntryPoint)   로비 팝업 (UnitListPopup, WorldMapPopup, MatchingWaitPopup)
```

| 클래스 | 위치 | 역할 |
|---|---|---|
| `LobbyHeader` | `Scripts/Lobby` | 프리팹 `LobbyHeader`를 로비와 전체 팝업이 같이 쓴다. 에너지/코인/다이아 `CurrencyView`와 `EnergyTimerView` 초기화 (메서드 주입). 왼쪽은 프로필(`LobbyProfile`), 재화 칩은 그 오른쪽 |
| `LobbyProfileView` | `Scripts/Lobby` | `LobbyProfile` 루트에 붙어 계정 닉네임(`IAccountService.Nickname`)을 표시한다 |
| `BattleView` / `BattlePresenter` | `Scripts/Lobby/BattleView` | 메인 화면. 시작·협동·월드 버튼과 하단 버튼(상점, 유닛 목록, 유닛 뽑기)을 노출하고, Presenter가 팝업을 열거나 게임 씬으로 전환한다. 플레이 버튼 아래 배지에 에너지 소모량(`energy.costPerBattle`)을 표시한다 |
| `UnitListPopup` / `UnitListPresenter` | `Scripts/Lobby/UnitList` | 유닛 목록 팝업 (아래) |
| `UnitListItem` / `SortButton` | `Scripts/Lobby/UnitList` | 목록의 유닛 한 칸, 정렬 버튼 |
| `WorldMapPopup` / `WorldMapPresenter` | `Scripts/Lobby/WorldMap` | 싱글 스테이지 선택 (아래) |
| `MatchingWaitPopup` / `CoopMatchFlow` | `Scripts/Lobby/MatchingWaitPopup` | 협동 매칭 대기 (아래) |
| `CurrencyView` / `CurrencyViewPresenter` | `Scripts/Common` | 재화 칩(프리팹 `CurrencyEnergy`, `CurrencyCoin`, `CurrencyDiamond`, `CurrencyPackTicket`). 에너지는 "현재/최대", 나머지는 수량. 값 구독과 클릭 이벤트(`CurrencyViewClickedEvent`) 발행. `CurrencyType` 값은 프리팹에 정수로 저장되므로 바꾸지 않는다 |
| `EnergyTimerView` | `Scripts/Common` | 에너지 칩 아래 배지에 다음 1 회복까지 남은 시간. 서버 시계(`IGameServerConnection.ServerNowMs`) 기준이고, 최대치 이상이면 숨긴다. 시간이 다 되면 `RefreshItemsAsync`로 서버 값을 다시 받는다 |

- 전투 시작: 시작 버튼 → `BattlePresenter`가 버튼을 잠그고 월드맵에서 고른 스테이지(`IStageSelectionService`)로 서버에 시작 요청을 보낸 뒤 `SceneNames.SingleGame`으로 전환한다. 게임 → 로비 복귀는 `TopHudPresenter`와 `GameResultPresenter`가 한다
- `LobbyHeader`, `LobbyProfile`, `Currency*`, `GradeBadge` 프리팹은 `PrefabKeys`에 등록돼 있다. 프리팹 경로를 옮기면 메뉴 `Tools > SlimeTD > Resource Keys > Create Prefab Keys`로 키를 다시 만든다

## 유닛 목록 팝업

`UnitListPopup`(`Assets/Prefabs/Lobby/UnitList/UnitListPopup.prefab`)은 하단 버튼으로 여는 전체 화면 팝업이다.

- 헤더에 `LobbyHeader` 프리팹, 정렬 버튼, 유닛 그리드, 하단 바의 뒤로 버튼. 뒤로 버튼과 Esc(안드로이드 뒤로)로 닫는다
- `Enabled`인 유닛만 만든다. 레벨·해금·그 유닛의 경험치·코인이 바뀌면 그 칸을 갱신한다
- 팝업은 재사용되고 Presenter는 열 때마다 새로 생긴다. 열 때 칸을 지우고 다시 만든다
- 등급별 색은 `GradeStyle_UnitList`
- 썸네일은 `ThumbnailAtlas`의 `Thumb_{codeName}` 스프라이트다 (`UnitData.ThumbnailName`, 그림은 `Assets/Art/UI/Thumbnail`). 잠긴 유닛은 어둡게 칠한다

## 월드맵 (싱글 스테이지 선택)

`WorldMapPopup`(`Assets/Prefabs/Lobby/WorldMap/WorldMapPopup.prefab`)은 월드 버튼으로 여는 전체 화면 팝업이다. 잠금은 없다.

- 배경은 로비와 같은 하늘 그라데이션이고 리스트와 상관없이 고정이다. 배경 위 구름은 `LobbyCloudDrift`가 위에서 아래로 옮긴다. 리스트 뒤에 그리고 터치를 받지 않는다
- 리스트는 SuperScrollView `LoopListView2`(`BottomToTop`)로 아이템 프리팹 하나(`WorldMapStageItem`)를 재사용한다. 풀이 템플릿을 끄므로 템플릿은 팝업 안의 꺼진 인스턴스다. `InitListView`는 한 번만 부를 수 있어 다시 열 때는 `SetListItemCount`로 채운다
- 스테이지는 `Enabled`인 싱글 스테이지를 `Order` 순으로, 맨 아래 1번부터 왼쪽 → 가운데 → 오른쪽 → 가운데 S자로 올라간다. 열 위치는 아이템 폭에서 노드 폭과 `_sideMargin`을 빼서 정하므로 아이콘이 화면 밖으로 잘리지 않는다
- 맵 아이콘은 스테이지마다 프리팹 `Prefabs/Lobby/WorldMap/StageIcon/{IconName}.prefab`(베이스 아이콘 `ImgBase` + 꾸미기 오브젝트)이다. 시트 `iconName`으로 로드해 `StageIconSlot`(월드맵 아이템의 `IconRoot`, 로비 섬 자리)에 붙인다. 슬롯은 프리팹 안쪽을 스케일 1로 두고 루트만 슬롯 크기에 맞춰 키운다. 새 스테이지는 같은 이름의 프리팹을 만들고 `Create Prefab Keys`를 다시 실행한다
- 스테이지를 누르면 `IStageSelectionService.Select` 후 닫힌다. 처음 열면 고른 스테이지(기본은 `Order`가 가장 작은 스테이지)가 맨 아래에 보인다. 고른 스테이지는 아이콘 뒤 후광으로 표시한다

## 매칭 대기 팝업

`MatchingWaitPopup`(`Assets/Prefabs/Common/MatchingWaitPopup.prefab`)은 협동 매칭을 기다리는 동안 로비나 게임 결과 팝업 위에 뜨는 작은 팝업이다.

- 흐름은 `CoopMatchFlow.MatchAsync` 하나: 매칭 요청 → Ok면 팝업 → 매칭 완료·실패·취소(`CoopMatchOutcome`) → 팝업 닫기. 로비 협동 버튼과 결과 팝업 "다시 하기"가 같이 쓴다
- 경과 시간(매칭 요청부터)과 취소 버튼이 있다. 뒤로 가기도 취소다
- 취소 응답이 NOT_FOUND면 이미 매칭된 것이라 창을 닫지 않고 매칭 완료 알림을 기다린다
- 돋보기 연출은 `SearchIcon`의 애니메이터다. 팝업 루트 애니메이터는 열고 닫을 때만 켜지므로 따로 둔다

## 로딩 화면 (로비 → 인게임)

`LoadingScreen`(`Assets/Prefabs/Common/LoadingScreen.prefab`)은 상주 씬 Bootstrap에 있어 씬이 바뀌어도 남는다.

- 전역 `ILoadingScreenService`(`Show`/`Hide`)로 켜고 끈다. 캔버스 정렬 순서는 접속 실패 화면보다 위이고, 터치를 막는다
- 로비 `BattlePresenter`가 싱글·협동 게임 씬으로 전환하기 직전에 켜고, `GameInitiator`가 맵·프리팹 로드와 전투 시작 준비를 마친 뒤 씬 전환까지 끝나고 맵이 가림막 뒤에서 한 프레임 그려진 뒤 끈다 (실패해도 끈다). 깜빡임을 막으려고 켠 뒤 최소 시간은 유지한다 (`LoadingScreenService.MinVisibleSeconds`)
- 애니메이터는 Unscaled Time이다 (`Assets/Animations/LoadingScreen`)

## 닉네임

- 서버가 준다: `LoginRes.nickname`, `PlayerInfo.nickname`. 새 계정은 모두 기본 닉네임 "익명의 슬라임"(중복 허용)이고 첫 실행에 입력 화면은 없다. 협동 상대는 `CoopBattleMatchCompleteNtf.players[].nickname`
- `IAccountService.Nickname`, `NicknameChangeCost`(다음 변경 비용 다이아, 0 = 무료), `ChangeNicknameAsync`(성공하면 닉네임·다이아·다음 비용 갱신)
- 변경 규칙: 2~10자, 한글(완성형)·영문·숫자만, 다른 계정과 같으면 안 됨(대소문자 구분), 기본 닉네임과 그것을 붙여 쓴 것은 불가. `NicknameRule.IsValid`로 입력을 먼저 거르고 최종 판정은 서버다 (`NICKNAME_INVALID`, `NICKNAME_TAKEN`, `NOT_ENOUGH_ITEMS`)
- **닉네임 글자는 TMP가 아니라 UGUI `Text`에 폰트 파일(`Assets/Fonts/Pretendard/Pretendard-SemiBold.otf`)을 직접 연결한다.** TMP 폰트는 게임에 쓰인 글자만 남겨 두어 유저가 지은 닉네임이 □로 깨진다. 폰트 파일을 연결한 `Text`는 글자를 실행 중에 그린다
- 닉네임 칸은 최대 10자가 잘리지 않는 크기로 잡는다. 기준 글자는 가장 넓은 영문 `W` 10개
- 프로필 이미지는 유닛 썸네일과 따로 `Assets/Art/UI/ProfileImage/ProfileImage_{ID}.png`(ID 2001~)로 둔다

## 하단 버튼

탭이 아니라 일반 버튼 3개(상점 · 유닛 목록 · 유닛 뽑기)다. 선택 상태 없이 늘 같은 모양이고, 전투 화면이 항상 메인이다. 탭 판 배경 없이 아이콘과 글자만 배경 위에 놓인다.

- `LobbyMain/BottomButtons`: 화면 아래 붙은 영역, `HorizontalLayoutGroup` 가운데 정렬. 아이콘 폭이 달라서 버튼 폭을 보이는 아이콘 폭으로 두어 보이는 틈을 같게 맞춘다
- 누르는 범위는 아이콘 `Raycast Padding`으로 넓힌다
- 아이콘은 `Art/UI/Lobby/BottomButton`, 버튼 글자는 `BattleView` 상수로 넣는다

## 로비 메인 배경

스크롤 없는 한 화면이다.

- `LobbyMain/ImgBackground`: 하늘색 세로 그라데이션 `Lobby_Bg_Sky`. 화면 전체를 채운다
- `LobbyMain/Backdrop`: 가운데 기준 1080×1920 영역. 그리는 순서는 배경 → 멈춘 작은 구름 → 섬 뒤로 흐르는 구름 → 섬(`StageIconSlot`) → 섬 앞으로 흐르는 구름 → UI다
- 흐르는 구름은 `LobbyCloudDrift`가 옮기고, 화면 밖으로 나가면 반대쪽 밖에서 다시 들어온다
- 섬은 월드맵에서 고른 스테이지의 맵 아이콘 프리팹이다 (`BattlePresenter`가 `SelectedStageCode`를 구독해 바꾼다)
- 그래픽은 터치를 받지 않는다. 아트는 `Art/UI/Lobby/LobbyBg/`

## 최고 웨이브 기록 규칙

최고 웨이브는 서버가 기록한다. 싱글 전투가 끝나면 결과를 서버에 보내고, 서버가 가벼운 확인을 통과하면 기록한 뒤 `best_wave`를 돌려준다. 클라이언트는 그 값으로 `IAccountService.SetBestWave`를 부른다. 확인에 실패하면 기록하지 않는다 ([데이터 구조 설계](슬라임TD_데이터구조설계.md#싱글-전투-서버-검증)).

`GameplayService`가 결과 팝업과 서버에 보내는 도달 웨이브(`ReachedWave`)는 아래 규칙으로 정한다.

| 시점 | 도달 웨이브 |
|---|---|
| `WaveStarted` (일반 웨이브) | 그 웨이브 번호 |
| `WaveStarted` (마지막 웨이브) | 번호 − 1 |
| `StageCleared` | 최대 웨이브 |

웨이브가 겹쳐 웨이브별 클리어 이벤트가 없어서 "시작"을 도달로 본다. 마지막 웨이브는 클리어해야 최대치가 찍힌다.
