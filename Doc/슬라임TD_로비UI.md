# 슬라임TD — 로비 UI

로비는 `LobbyScene`(Bootstrap 위에 Additive)에 있고 `LobbyLifetimeScope`가 씬 단위 서비스를 등록한다. 화면 규칙(1080×1920, 세로 고정, CanvasScaler Match 0)은 [CLAUDE.md](../CLAUDE.md)를 따른다.

## 구조

```
LobbyScene
 └─ LobbyMain 프리팹 ── ImgBackground + Backdrop(구름·섬) + Header(LobbyHeader 프리팹) + BottomButtons(상점·헌터·카드팩)
     └─ BattleTab (BattleView)   메인 화면
LobbyLifetimeScope  (_popupRoot를 인스펙터에서 받는다)
 ├─ LobbyHeader                 재화 칩 초기화
 ├─ LobbyProfileView            프로필 닉네임
 ├─ BattleView + BattlePresenter (EntryPoint)            전투 시작 버튼 → 게임 씬 전환
 ├─ StageSelectionService       고른 싱글 스테이지 (월드맵)
 └─ PopupService (EntryPoint)   로비 팝업 (HunterCardPopup, WorldMapPopup 등)
```

| 클래스 | 위치 | 역할 |
|---|---|---|
| `LobbyHeader` | `Scripts/Lobby` | 프리팹 `LobbyHeader`(높이 150, 배경 없음)를 로비와 전체 팝업이 같이 쓴다. 에너지/코인/다이아 `CurrencyView`와 `EnergyTimerView` 초기화 (메서드 주입). 왼쪽은 프로필(`LobbyProfile`, 폭 420), 재화 칩은 그 오른쪽에 10 간격 (x 10 / 220 / 430) |
| `LobbyProfileView` | `Scripts/Lobby` | `LobbyProfile` 루트에 붙어 계정 닉네임(`IAccountService.Nickname`)을 표시한다. 닉네임 변경 화면은 예정 (`// TODO`) |
| `BattleView` / `BattlePresenter` | `Scripts/Lobby/BattleView` | 메인 화면(전투). 시작 버튼(`StartClicked`, `SetStartInteractable`)을 노출하고, Presenter가 `TransitionAsync(Lobby, Game)`으로 게임 씬에 들어간다. 플레이 버튼 아래 배지(`EnergyCost`)에 에너지 소모량(`GameConstants`의 `energy.costPerBattle`)을 표시한다. 에너지가 모자라도 버튼을 막지 않고, 누르면 충전 팝업을 띄운다 (`// TODO`). 하단 버튼 3개(`BottomButtons`)도 맡는다: 상점은 전체 팝업 예정 (`// TODO`), 헌터는 `HunterCardPopup`, 카드팩은 `HunterCardGachaPopup`을 연다 |
| `HunterCardGachaPopup` / `HunterCardGachaPresenter` | `Scripts/Lobby/HunterCardGachaPopup` | 헌터 카드팩 구매. 가격은 팩 티켓이고, 팝업 오른쪽 위 `CurrencyPackTicket` 칩에 보유 팩 티켓을 보여 준다 |
| `HunterCardPopup` / `HunterCardPresenter` | `Scripts/Lobby/HunterCardPopup` | 헌터 전체 팝업 (아래). 카드는 레벨순/등급순 4단계 정렬 |
| `HunterCard` / `SortButton` | `Scripts/Lobby/HunterView` | 헌터 카드 한 장, 정렬 버튼 |
| `HunterDetailPopup` / `HunterDetailPresenter` | `Scripts/Lobby/HunterDetailPopup` | 헌터 상세 팝업. 레벨업/해금/MAX 버튼, 스킬 슬롯. 레벨업에 카드가 필요 없는 헌터(전설)는 카드 게이지를 숨긴다 |
| `CurrencyView` / `CurrencyViewPresenter` | `Scripts/Common` | 재화 칩(프리팹 `CurrencyEnergy`, `CurrencyCoin`, `CurrencyDiamond`, `CurrencyPackTicket`. 칩 전체가 버튼이고 아이콘 오른쪽 아래에 초록 +). 에너지는 "현재/최대", 나머지는 수량. 값 구독과 클릭 이벤트 발행. `CurrencyType` 값은 프리팹에 정수로 저장되므로 바꾸지 않는다 |
| `EnergyTimerView` | `Scripts/Common` | 에너지 칩 아래 테두리에 걸친 배지에 다음 1 회복까지 남은 시간. 서버 시계(`IGameServerConnection.ServerNowMs`, 응답 헤더 ts로 맞춤) 기준이고, 최대치 이상이면 숨긴다. 시간이 다 되면 `RefreshItemsAsync`로 서버 값을 다시 받는다 |
| `SkillSlotGroup` / `SkillSlotItem` | `Scripts/Common` | 스킬 슬롯 공통 UI. 헌터 상세 팝업과 인게임 타워 정보가 같이 쓴다 (아래) |

- `CurrencyView`은 클릭하면 `CurrencyViewClickedEvent(CurrencyType)`를 MessagePipe로 발행한다. 상점이 생기면 이 이벤트를 받아 연다 (`// TODO` 상태)
- 헌터 카드는 `hunter.Data.Enabled`인 헌터만 만든다. 레벨/해금/그 헌터의 카드 수/코인이 바뀌면 카드를 갱신한다
- 헌터 카드 수는 헌터별이다. 카드와 상세 팝업의 레벨업 게이지가 "그 헌터의 보유 카드 / 다음 레벨 필요 카드"를 보여 준다. 공용 카드 칩은 없다
- 전투 시작: `BattleView`의 시작 버튼 → `BattlePresenter`가 버튼을 잠그고 월드맵에서 고른 스테이지(`IStageSelectionService`)로 시작 요청을 보낸 뒤 `SceneNames.SingleGame`으로 전환한다. 게임 → 로비 복귀는 `TopHudPresenter`와 `GameResultPresenter`가 한다. 게임1/테스트 씬으로 가는 DEV 버튼은 지금 연결되어 있지 않다
- 헌터 카드와 상세 팝업은 `ThumbnailAtlas`의 `Thumb_{codeName}` 스프라이트를 쓴다 (`TowerData.ThumbnailName`). 카드와 팝업이 같은 스프라이트를 쓴다. 잠긴 헌터는 어두운 실루엣으로 칠한다 (`_lockedThumbnailColor`)
- 썸네일은 `Assets/Art/UI/Thumbnail/Thumb_{코드명}.png` 한 장(128x128, 투명 PNG)이다. 캐릭터는 92%로 줄여 가운데 두고 진갈색(`#2A1D17`) 3px 아웃라인을 두른다. `ThumbnailAtlas`가 폴더 전체를 묶으므로 이름 규칙만 맞추면 따로 연결할 것이 없다
- `LobbyProfile`: 프로필 사진(임시 `Art/UI/Common/Character/Sample_Cha01_1.png`), 레벨 뱃지와 경험치 바(연결할 값 없음), 닉네임 `TxtNickname`(UGUI `Text` + `Pretendard-SemiBold.otf`, 흰색 26 고정). 폭 420은 최대 10자 닉네임이 여백을 두고 들어가는 크기다
- 프로필 이미지는 헌터 썸네일과 따로 `Assets/Art/UI/ProfileImage/ProfileImage_{ID}.png`(ID 2001~, 기본 2001, 256x256 정사각형 투명 PNG)로 둔다. 시트·서버 저장·선택 화면은 예정
- `LobbyHeader`, `LobbyProfile`, `LobbyTab`, `Currency*`, `GradeBadge` 프리팹은 `PrefabKeys`에 등록돼 있다. 프리팹 경로를 옮기면 메뉴 `Tools > SlimeTD > Resource Keys > Create Prefab Keys`로 키를 다시 만든다

## 헌터 전체 팝업

`HunterCardPopup`(`Assets/Prefabs/Lobby/HunterCardPopup.prefab`)은 하단 헌터 버튼으로 여는 전체 화면 팝업이다. 시안: `ComfyWork/mockups/hunter_tab/hunter_popup_final.png`.

- 위에서부터: 헤더 띠(높이 150, `#E3CDAA`) 위에 `LobbyHeader` 프리팹, 본문 `#EBDEC0`, 정렬 버튼(`InfoRow`, 위 188), 카드 그리드(`ImgGridArea`, 좌우 52), 하단 바(높이 165, `#34405E`, 윗변 6px 검정 38%)
- 하단 바 왼쪽 34에 뒤로 버튼(`Art/UI/Lobby/HunterCardPopup/Icon_BackArrow.png`, 82×108). 뒤로 버튼과 Esc(안드로이드 뒤로)로 닫는다
- 팝업은 재사용되고 Presenter는 열 때마다 새로 생긴다. 열 때 카드를 지우고 다시 만든다
- 카드를 누르면 `HunterDetailPopup`이 그 위에 쌓인다
- 펫 영역과 탭 바는 없다

## 월드맵 (싱글 스테이지 선택)

`WorldMapPopup`(`Assets/Prefabs/Lobby/WorldMapPopup.prefab`, 스크립트 `Scripts/Lobby/WorldMap`)은 월드 버튼으로 여는 전체 화면 팝업이다. 잠금은 없다.

- 모양은 헌터 전체 팝업과 같다 (헤더 띠 150, 하단 바 165에 뒤로 버튼). 배경은 로비와 같은 하늘 그라데이션(`Lobby_Bg_Sky`)이고, 리스트와 상관없이 고정이다
- 배경 위 `Clouds`에 로비 작은 구름(`Lobby_CloudPuff_01~03`, 폭 90~120) 6개를 두고, `LobbyCloudDrift`(`_direction` 아래)가 위에서 아래로 옮긴다 (구름마다 속도, 초당 24~36). 화면 아래 밖으로 나가면 위 밖에서 다시 들어온다. 리스트 뒤에 그리고 터치를 받지 않는다
- 고른 스테이지는 아이콘 뒤 후광(`Art/UI/Common/Effect/Glow_Circle_01_512.png`, 600×600, 노랑 40%)으로 표시한다 리스트는 헤더 아래부터 하단 바 위 40 여백까지다
- 리스트는 SuperScrollView `LoopListView2`(`BottomToTop`)로 아이템 프리팹 하나(`Prefabs/Lobby/WorldMap/WorldMapStageItem`)를 재사용한다. 풀이 템플릿을 끄므로 템플릿은 팝업 안의 꺼진 인스턴스다. `InitListView`는 한 번만 부를 수 있어 다시 열 때는 `SetListItemCount`로 채운다
- 스테이지는 `Enabled`인 싱글 스테이지를 `Order` 순으로, 맨 아래 1번부터 왼쪽 → 가운데 → 오른쪽 → 가운데 S자로 올라간다. 열 위치는 아이템 폭에서 노드 폭과 `_sideMargin`을 빼서 정하므로 아이콘이 화면 밖으로 잘리지 않는다
- 아이템 높이 540 (1080×1920 리스트 높이 1565에 스테이지 약 3개). 긴 화면은 더 보인다
- 맵 아이콘은 스테이지마다 프리팹 `Prefabs/Lobby/WorldMap/StageIcon/{IconName}.prefab`(베이스 아이콘 `ImgBase` + 꾸미기 오브젝트)이다. 시트 `iconName`으로 로드해 `StageIconSlot`(월드맵 아이템의 `IconRoot`, 로비 섬 자리)에 붙인다. 슬롯은 프리팹 안쪽을 스케일 1로 두고 루트만 슬롯 크기에 맞춰 키운다 (월드맵 520 = ×1.3, 로비 880 = ×2.2). 새 스테이지는 같은 이름의 프리팹을 만들고 `Create Prefab Keys`를 다시 실행한다
- 스테이지를 누르면 `IStageSelectionService.Select` 후 닫힌다. 처음 열면 고른 스테이지(기본은 `Order`가 가장 작은 스테이지)가 맨 아래에 보인다. 고른 스테이지는 저장하지 않는다 (`// TODO`)

## 매칭 대기 팝업

`MatchingWaitPopup`(`Assets/Prefabs/Common/MatchingWaitPopup.prefab`, 스크립트 `Scripts/Lobby/MatchingWaitPopup`)은 협동 매칭을 기다리는 동안 로비나 게임 결과 팝업 위에 뜨는 작은 팝업이다. 시안: `ComfyWork/mockups/matching/matching_wait.png`.

- 흐름은 `CoopMatchFlow.MatchAsync` 하나: 매칭 요청(`with_bot=false`) → Ok면 팝업 → 매칭 완료·실패·취소(`CoopMatchOutcome`) → 팝업 닫기. 로비 DEV 테스트 버튼과 결과 팝업 "다시 하기"가 같이 쓴다
- 제목, 돋보기와 도는 호, "팀원을 찾고 있어요...", 경과 시간(매칭 요청부터, m:ss), 파란 취소 버튼. 뒤로 가기도 취소다
- 취소 응답이 NOT_FOUND면 이미 매칭된 것이라 창을 닫지 않고 매칭 완료 알림을 기다린다
- 돋보기 연출은 `SearchIcon`의 애니메이터(`Assets/Animations/MatchingWait`, 1.2초 반복). 팝업 루트 애니메이터는 열고 닫을 때만 켜지므로 따로 둔다. 호는 `Ring.png`를 Filled Radial 360(0.25)으로 자른 것이다

## 로딩 화면 (로비 → 인게임)

`LoadingScreen`(`Assets/Prefabs/Common/LoadingScreen.prefab`)은 상주 씬 Bootstrap에 있어 씬이 바뀌어도 남는다. 배경은 `Loading_Bg_Navy.png`(칼·활 무늬, 원래 카드 결과 팝업 배경이었고 결과 팝업은 검은 배경으로 바꿨다. 민트 `Loading_Bg_Mint.png`와 비교 중), 가운데 로딩 아이콘, 오른쪽 아래 슬라임 3마리. 이미지는 `Assets/Art/UI/Loading` (아이콘은 Layer Lab `Loading_01_1~5` 복사본, 슬라임·그림자는 Comfy 125×125).

- `Spinner`: 애니메이션 `LoadingSpinner`가 아이콘 이미지 1→5를 0.1초마다 바꾼다
- `Slimes`: 애니메이션 `LoadingSlimeBounce`(1.2초 반복)가 슬라임을 0.2초 간격으로 차례로 튀긴다. `Body`는 위로 40 튀고 착지할 때 width/height로 눌렸다 돌아오며, `Shadow`는 제자리에서 width만 줄어든다
- 두 애니메이터 모두 Unscaled Time (`Assets/Animations/LoadingScreen`)

- 전역 `ILoadingScreenService`(`Show`/`Hide`)로 켜고 끈다. 캔버스 정렬 순서 1100 (접속 실패 화면 1000보다 위), 터치를 막는다
- 로비 `BattlePresenter`가 싱글·협동 게임 씬으로 전환하기 직전에 켜고, `GameInitiator`가 맵·프리팹 로드와 전투 시작 준비를 마친 뒤 씬 전환까지 끝나고 맵이 가림막 뒤에서 한 프레임 그려진 뒤 끈다 (실패해도 끈다). 깜빡임을 막으려고 켠 뒤 최소 1초는 유지한다 (`LoadingScreenService.MinVisibleSeconds`)
- 게임 → 로비, 결과 팝업 "다시 하기"에는 아직 쓰지 않는다

## 닉네임

- 서버가 준다: `LoginRes.nickname`, `PlayerInfo.nickname`. 새 계정은 모두 기본 닉네임 "익명의헌터"(중복 허용)이고 첫 실행에 입력 화면은 없다. 협동 상대는 `CoopBattleMatchCompleteNtf.players[].nickname`(봇은 "테스트 봇")
- `IAccountService.Nickname`, `NicknameChangeCost`(다음 변경 비용 다이아, 0 = 첫 변경 무료), `ChangeNicknameAsync`(성공하면 닉네임·다이아·다음 비용 갱신)
- 변경 규칙: 2~10자, 한글(완성형)·영문·숫자만, 다른 계정과 같으면 안 됨(대소문자 구분), "익명의헌터" 불가. `NicknameRule.IsValid`로 입력을 먼저 거르고 최종 판정은 서버다 (`NICKNAME_INVALID`, `NICKNAME_TAKEN`, `NOT_ENOUGH_ITEMS`)
- **닉네임 글자는 TMP가 아니라 UGUI `Text`에 폰트 파일(`Assets/Fonts/Pretendard/Pretendard-SemiBold.otf`)을 직접 연결한다.** TMP 폰트는 게임에 쓰인 글자만 남겨 두어 유저가 지은 닉네임이 □로 깨진다. 폰트 파일을 연결한 `Text`는 글자를 실행 중에 그린다
- 닉네임 칸은 최대 10자가 잘리지 않는 크기로 잡는다. 기준 글자는 가장 넓은 영문 `W` 10개
- [ ] 닉네임 변경 화면 (로비 프로필, 시안 예정)

## 스킬 슬롯 (공통)

스킬 계열(업그레이드로 이어진 스킬들) 하나가 슬롯 하나다. 헌터 상세 팝업의 `SkillGroup`에 `SkillSlotGroup`이 붙어 있고, 공통 프리팹 `Assets/Prefabs/Common/SkillSlotItem.prefab` 3개를 담고 있다. 인게임 타워 정보 창(미구현)도 같은 두 부품을 붙여 쓴다.

- Presenter는 `SkillSlotGroup.Show(tables, visuals, atlas, towerId, level)`만 부른다. 계열 목록은 `TableQueries.GetSkillSlots`가 만든다
- 계열 수만큼 슬롯을 켜고 나머지는 끈다. 계열이 슬롯보다 많으면 로그를 남긴다. 슬롯이 더 필요하면 `SkillSlotItem` 프리팹을 하나 더 넣고 `SkillSlotGroup._slots` 배열에 연결한다 (가로 폭: 슬롯 160, 간격 30, 팝업 내용 900이라 5개는 넘친다)
- 표시 규칙

| 상태 | 아이콘 | 표시 |
|---|---|---|
| 잠김 | 계열 첫 스킬 | 반투명 검은 딤(`Dim`, 알파 0.45) + 자물쇠 |
| 해금, 다음 단계 있음 | 현재 단계 | 화살표 |
| 해금, 마지막 단계 | 현재 단계 | 없음 |

- 슬롯에는 레벨 글자를 넣지 않는다. 해금 레벨은 툴팁에서 보여 준다

- 보유하지 않은 헌터는 레벨 0으로 넘겨 모든 슬롯을 잠김으로 보여 준다
- 아이콘은 `SkillIconAtlas`에서 `TowerSkillData.IconName`으로 꺼낸다. `GetSprite`는 부를 때마다 복제본을 만들어서 `SkillSlotGroup`이 이름별로 한 번만 받아 두고 파괴될 때 정리한다
- 스킬 데이터는 `ITableService`, 이름·설명은 `ISkillVisualService`에서 받고, 아틀라스는 Presenter가 `IResourceLoadService`로 읽는다. 전역 서비스가 캐시하므로 다시 열어도 다시 읽지 않는다
### 스킬 툴팁

슬롯마다 자기 위에 뜨는 툴팁(`SkillTooltip`)을 하나씩 갖는다. `SkillSlotItem.prefab`의 자식이며 처음엔 꺼져 있다. 모양은 LayerLab `BubbleFrame_02`를 풀어서(unpack) 쓴다 (크림 배경 `#F7E9C9`, 아래 꼬리, 글자는 왼쪽 정렬).

| 상태 | 내용 |
|---|---|
| 해금, 다음 단계 있음 | 현재 단계 이름·설명 + 남은 단계 전부 (실선 아래 `다음 단계 · Lv.N에서 해금`, 그다음부터는 `Lv.N에서 해금`) |
| 해금, 마지막 단계 | 현재 단계 이름·설명만 |
| 잠김 | 맨 위 `Lv.N에서 해금`(강조색), 첫 단계 이름·설명, 남은 단계 전부 |

- 남은 단계는 `NextStage` 블록(`SkillTooltipStageView`)을 단계 수만큼 복제해서 그린다. 계열 목록은 `TableQueries.GetSkillChain`으로 얻는다
- 슬롯을 누르면 그 슬롯 툴팁만 열리고 다른 슬롯 툴팁은 닫힌다. 같은 슬롯을 다시 누르면 닫힌다
- 바깥을 누르면 닫히되 그 터치를 막지 않는다 (닫기 버튼이면 팝업도 닫힌다). `SkillTooltip`이 열려 있는 동안만 Input System의 `<Pointer>/press`를 듣는다. 자기 슬롯 영역은 슬롯 버튼이 처리하므로 무시한다
- 툴팁의 그래픽은 터치를 받지 않는다(raycastTarget 끔). 툴팁을 눌러도 닫히지 않고 아래 UI도 눌리지 않는다
- 팝업이 닫히거나 다른 헌터로 바뀌면 `SkillSlotGroup.CloseTooltips()`로 닫는다

## 하단 버튼

탭이 아니라 일반 버튼 3개(상점 · 헌터 · 카드팩)다. 선택 상태 없이 늘 같은 모양이고, 전투 화면이 항상 메인이다. 탭 판 배경 없이 아이콘과 글자만 맵 위에 놓인다. 시안: 아티팩트 "슬라임TD 로비 하단 버튼".

- `LobbyMain/BottomButtons`: 화면 아래 붙은 높이 208 영역, `HorizontalLayoutGroup` 가운데 정렬, 간격 70. 아이콘 폭이 달라서 버튼 폭을 보이는 아이콘 폭(130 / 124 / 115)으로 두어 보이는 틈을 70으로 맞춘다
- 버튼마다 `Icon`(130×130 Native Size, 아랫선 y 78, `Shadow` 검정 45% (2, -6))과 `TxtLabel`(RoundWind ExtraBold Outline 36, 중심 y 54). 누르는 범위는 아이콘 `Raycast Padding`으로 약 200×200
- 아이콘: `Art/UI/Lobby/BottomButton/Icon_Bottom{Shop,Hunter,CardPack}.png`. 버튼 글자는 `BattleView` 상수로 넣는다
- 펫 버튼은 펫이 정해진 뒤 추가한다

## 로비 메인 배경

스크롤 없는 한 화면이다. 시안: ComfyWork `guide/lobby_tab`의 로비 메인(파랑), 리소스는 `export/lobby_bg`에서 복사했다.

- `LobbyMain/ImgBackground`: 하늘색 세로 그라데이션 `Lobby_Bg_Sky` (위 `#80D6FF` → 가운데 `#92DCFF` → 3/4 `#A4E4FF` → 아래 `#C8F2FF`). 화면 전체를 채운다
- `LobbyMain/Backdrop`: 가운데 기준 1080×1920 영역. 멈춘 작은 구름 4개(`Cloud_04~07`), 섬 뒤로 흐르는 연한 구름 2개(`CloudBack_01~02`, 알파 0.45, y 0·-150), 섬(`StageIconSlot`, 880×880, y 155), 섬 앞으로 흐르는 구름 1개(`CloudFront_01`, y -215) 순서로 그린다. 흐르는 구름은 `LobbyCloudDrift`가 왼쪽에서 오른쪽으로 옮기고(구름마다 속도, 초당 10~22) 오른쪽 밖으로 나가면 왼쪽 밖에서 다시 들어온다. 흐르는 구름은 섬 아래쪽 땅을 스치고, 앞 구름은 섬 바닥 끝만 살짝 덮는다. 섬은 월드맵에서 고른 스테이지의 맵 아이콘 프리팹이다 (`BattlePresenter`가 `SelectedStageCode`를 구독해 바꾼다). 위치는 시안 `layout.json`(왼쪽 위 기준)을 가운데 기준으로 옮긴 값이다. 그래픽은 터치를 받지 않는다
- 그리는 순서: 배경 → 작은 구름 → 뒤 구름 → 섬 → 앞 구름 → UI
- 아트: `Art/UI/Lobby/LobbyBg/` (`Lobby_Bg_Sky`, 작은 구름 `Lobby_CloudPuff_01~03`, 흐르는 구름 `Lobby_CloudBig_01`(뒤), `Lobby_CloudLong_01`(뒤), `Lobby_CloudLong_02`(앞). 모두 월드맵 구름과 같은 동그라미 뭉게구름 모양으로 새로 그렸고, 화면 크기보다 크게 그려 두고 줄여서 쓴다). 터콰이즈 배경 시안은 가져오지 않았다

## 최고 웨이브 기록 규칙

최고 웨이브는 서버가 기록한다. 싱글 전투가 끝나면 결과를 서버에 보내고, 서버가 가벼운 확인을 통과하면 기록한 뒤 `best_wave`를 돌려준다. 클라이언트는 그 값으로 `IAccountService.SetBestWave`를 부른다 (로비에 표시하는 곳은 지금 없다). 확인에 실패하면 기록하지 않는다 ([데이터 구조 설계](슬라임TD_데이터구조설계.md#싱글-전투-서버-검증)).

`GameplayService`가 결과 팝업과 서버에 보내는 도달 웨이브(`ReachedWave`)는 아래 규칙으로 정한다.

| 시점 | 도달 웨이브 |
|---|---|
| `WaveStarted` (일반 웨이브) | 그 웨이브 번호 |
| `WaveStarted` (마지막 웨이브) | 번호 − 1 |
| `StageCleared` | 최대 웨이브 |

웨이브가 겹쳐 웨이브별 클리어 이벤트가 없어서 "시작"을 도달로 본다. 마지막 웨이브는 클리어해야 최대치가 찍힌다.

## 미구현 / 후속

- 상점 (`CurrencyViewClickedEvent` 수신)
- 난이도 시스템
- 월드맵 아트: 번호·이름 배지, 스테이지별 베이스 아이콘 (`SingleStage01`·`02`는 그림이 있고, `03`·`04`는 임시 그림 `StageIcon_Temp.png`를 쓴다. 그림이 오면 `StageIcon_{codeName}.png`로 넣고 그 프리팹의 `ImgBase`에 연결한다). 스테이지별 최고 웨이브 표시와 고른 스테이지 저장
