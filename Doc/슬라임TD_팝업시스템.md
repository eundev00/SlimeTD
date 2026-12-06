# 슬라임TD — 팝업 시스템

팝업을 씬마다 따로 두지 않고, 프리팹으로 분리해 `PopupService`로 열고 닫는다. 인게임(결과 팝업)과 로비(헌터 상세 팝업) 모두 같은 시스템을 쓴다.

## 구조

```
SingleGameScene / MultiGameScene / LobbyScene
 └─ PopupRoot (프리팹, 씬마다 1개)        팝업이 붙는 Canvas + 딤
GameLifetimeScope
 ├─ PopupService (EntryPoint, 구현 인터페이스 자동 등록)   열기/닫기/스택/딤/백키
 └─ GameResultPresenter (EntryPoint)           결과 이벤트 → 결과 팝업 열기
LobbyLifetimeScope
 ├─ PopupService (EntryPoint)                  _popupRoot를 인스펙터에서 받아 등록
 └─ HunterCardPresenter (EntryPoint)           카드 클릭 → 헌터 상세 팝업 열기
Addressables
 ├─ GameResultPopup.prefab
 └─ HunterDetailPopup.prefab
```

| 클래스 | 위치 | 역할 |
|---|---|---|
| `PopupBase` | `Scripts/Services/PopupService` | 모든 팝업의 부모. Open/Close 애니메이터 연출, 닫기 요청, 백키 처리 |
| `PopupRoot` | 〃 | 팝업 부모 `_container`와 딤 `_dim`. 씬 LifetimeScope에 `RegisterComponentInHierarchy`로 등록 |
| `IPopupService` / `PopupService` | 〃 | 프리팹 키로 팝업 생성(`IObjectResolver.Instantiate`로 주입 포함), 재사용, 스택, 딤 위치, 백키 |
| `GameResultPopup` | `Scripts/Game/Hud/Result` | 결과 팝업. 제목(클리어/게임오버), 도달 웨이브, 신기록 표시와 다시하기/로비 버튼. 백키 = 로비 버튼 |
| `MessagePopup` | `Scripts/Common` | 공통 안내 팝업. 제목, 문구, 확인 버튼 하나. `Setup(제목, 문구, 버튼 문구)`로 채우고(버튼 문구를 비우면 "확인") `Confirmed`로 확인 뒤 동작을 정한다 (백키 = 확인). 협동 매칭 대기 팝업도 이 팝업에 "취소" 버튼으로 쓴다. 프리팹 `Assets/Prefabs/Common/MessagePopup.prefab` |
| `BattleStartFailurePopup` | `Scripts/Lobby/BattleView` | 전투 시작 실패(에너지 부족, 게임 서버 없음, 입장 실패, 서버 오류)를 결과 코드별 문구로 `MessagePopup`에 띄우고 확인하면 닫는다. 로비 시작·협동 매칭과 결과 팝업의 다시 하기가 쓴다. 협동은 `ICoopBattleService.StartFailure`(Ok면 취소라 띄우지 않음) |
| `BattleFinishPopups` | `Scripts/Game/Hud/Result` | 싱글 전투 종료 응답이 Ok면 결과 팝업, 아니면 결과 코드별 문구로 `MessagePopup`을 열고 확인하면 로비로 간다 |
| `HunterDetailPopup` | `Scripts/Lobby/HunterDetailPopup` | 로비 헌터 상세. `[PopupPresenter(typeof(HunterDetailPresenter))]`로 Presenter를 붙이고, `SetTowerId`로 대상을 정한다 |

## 규칙

- 팝업은 `IObjectResolver.Instantiate`로 생성되므로 `[Inject] public void Construct(...)`로 씬·프로젝트 서비스를 주입받을 수 있다. 주입은 `Awake`보다 먼저 끝난다
- 팝업은 닫히면 비활성화되고 다음에 재사용된다. 주입은 처음 생성할 때 한 번뿐이므로, 구독은 `OnOpen`에서 걸고 `OnClose`에서 해제한다
- 팝업에 `[PopupPresenter(typeof(X))]`를 붙이면 팝업이 열릴 때 자식 스코프에서 Presenter(`IPopupPresenter`)를 만들어 `Initialize()`를 호출하고, 닫히면 스코프와 함께 해제한다. 팝업 인스턴스는 스코프에 등록되므로 Presenter가 생성자로 받는다 (예: `HunterDetailPresenter`)
- Presenter가 쓰는 씬 서비스(예: `IGameplayService`)는 `Lifetime.Singleton`으로 등록한다. `Lifetime.Scoped`로 두면 팝업의 자식 스코프가 별도 인스턴스를 새로 만들어, 팝업이 게임과 다른 빈 상태를 읽는다
- `OpenAsync`는 열림 연출을 기다리지 않고 바로 인스턴스를 돌려준다. 받은 즉시 내용을 채운다
- 팝업이 열려도 게임은 멈추지 않는다. 딤의 레이캐스트가 팝업 아래 터치(타워 소환/선택)를 막는다
- 백키(Escape / 안드로이드 Back): 맨 위 팝업의 `OnBackPressed` 호출. 기본은 닫기, 연출 중에는 무시

## 인게임 토스트

짧은 알림 문구. 싱글·협동 게임 씬 전용이다 (로비 토스트는 따로 만든다).

- `IGameToastService.Show(message)` (`Scripts/Game/Hud/Toast`). `GameLifetimeScope`에 `GameToastService`를 `WithParameter(_overlayRoot)`로 등록한다
- 프리팹 `Assets/Prefabs/Game/UI/Hud/GameToast.prefab`(`PrefabKeys.GameToast`)을 처음 띄울 때 씬 캔버스의 **`Overlay`**에 만든다. `Overlay`는 `PopupRoot` 바로 다음 형제라서 **토스트가 팝업보다 위에** 뜬다. 팝업 루트에 만들지 않는다
- 배경은 LayerLab `ToastMessage_03`을 복사한 `Art/UI/Game/GameToast_Bg.png`. 레이캐스트를 막지 않는다
- 0.15초 나타남 → 1.4초 유지 → 0.3초 사라짐. 나타남·사라짐은 공통 컴포넌트 `FadeInOut`(인스펙터), 유지 시간은 `GameToastView`. 떠 있을 때 새 토스트가 오면 글자만 바꾸고 시간을 다시 센다

### `FadeInOut` (공통 나타남·사라짐)

- `Scripts/Common/FadeInOut.cs`. 가벼운 UI 나타남·사라짐은 Animator 대신 이 컴포넌트(DOTween, 실제 시간 기준)로 한다. 팝업의 Open/Close는 Animator 그대로
- 인스펙터: `CanvasGroup`, 크기 연출 대상과 방식(`None` 페이드만 / `Uniform` 0에서 커짐 / `Vertical` 위아래로 펼침), 나타남·사라짐 시간, 크기 연출 Ease
- 코드: `Show()`, `ShowFor(유지 시간)`, `Hide()`, `HideImmediate()`. 진행 중에 다시 부르면 끊고 새로 시작한다
- 쓰는 곳: `GameToast`(페이드), `BossWarning`(띠 `Vertical`, 0.3초 나타남 · 1.6초 유지 · 0.4초 사라짐)
- 강조색은 `GameToastText.Warning`(#FF6B5B), `GameToastText.Highlight`(#FFD84D)로 리치 텍스트를 만든다
- 문구는 `GameToastMessages`(TMP 글자 정리 대상 폴더). 사용처와 보스 출현 경고는 [인게임 UI](슬라임TD_인게임UI.md)

## 애니메이터

- 공용 컨트롤러 하나에 상태 **`Open`**, **`Close`** 두 개만 둔다. 이름이 정확해야 한다. 트랜지션·파라미터는 필요 없다 (`Animator.Play`로 직접 재생)
- 두 클립 모두 **Loop Time 끄기**. 끝 프레임이 유지돼야 한다
- Open 클립은 끝 값이 alpha 1, scale 1이어야 한다 (연출이 끝나면 Animator를 꺼서 마지막 값이 그대로 남는다)
- Update Mode는 기본값(Normal). 일시정지 팝업이 생기면 Unscaled Time으로 바꾼다
- Animator가 없거나 상태가 없으면 연출 없이 바로 열고 닫힌다
- 팝업마다 연출을 바꾸려면 `AnimatorOverrideController`로 클립만 교체한다

## 생성된 에셋

| 에셋 | 내용 |
|---|---|
| `Assets/Animations/Popup/PopupOpen.anim` | alpha 0→1 (0.15초), scale 0.8→1.05→1 (0.25초) |
| `Assets/Animations/Popup/PopupClose.anim` | alpha 1→0, scale 1→0.9 (0.15초) |
| `Assets/Animations/Popup/PopupAnimator.controller` | 상태 `Open`(기본), `Close` |
| `Assets/Prefabs/Game/UI/Popup/PopupRoot.prefab` | Canvas(Sort Order 10, 1080×1920, Match 0) + Container + Dim(검정 60%) |
| `Assets/Prefabs/Game/UI/Popup/GameResultPopup.prefab` | 기존 씬 결과 패널을 `Panel` 자식으로 옮기고 루트에 Canvas/GraphicRaycaster/CanvasGroup/Animator/GameResultPopup 구성 |

- `Assets/Prefabs` 폴더 전체가 Addressables에 등록돼 있어, 그 아래 프리팹은 에셋 경로가 곧 주소다. 별도 등록이 필요 없다
- `GameScene`, `GameScene2`, `GameSceneTest`에서 기존 결과 패널을 삭제하고 `PopupRoot` 프리팹을 배치했다

## 남은 에디터 작업

- 결과 팝업 화면은 뼈대(배경은 임시 색)이고, 표시하는 값은 연결돼 있다: 제목(`스테이지 클리어!`/`게임 오버`, 색 구분), 도달 웨이브, `신기록!` 마크 (최고 웨이브 숫자는 표시하지 않는다)
- 도달 웨이브는 `GameplayInfo.ReachedWave`(저장하는 최고 기록과 같은 규칙), 신기록은 `ReachedWave > PreviousBestWave`(게임 시작 때 저장 기록)로 판정한다. 로비를 거치지 않은 에디터 테스트에서는 기록이 저장되지 않아 신기록을 표시하지 않는다
- [ ] `_rewardRoot` 연결은 비어 있다 (보상 UI가 없다)
- 화면에 새 한글을 추가하면 폰트에 글자가 없어 네모(□)로 보인다. 메뉴 `SlimeTD > Data > Trim TMP Fonts To Used Characters`로 문자셋을 다시 만들고 폰트를 갱신한다 (배치 모드에서도 실행된다)
- [ ] `Panel` 아래에 기존 패널 자체 `Dim`이 있다. `PopupRoot` 딤과 겹쳐 더 어두워지므로 하나를 정리한다 (`Panel/Dim` 삭제 또는 `_useDim` 끄기)
- [ ] 연출 수치·딤 색은 취향대로 조정

## 확인

- [x] 다시하기 버튼: 게임 씬이 새로 로드된다 (에디터 플레이 모드 자동 점검: 로비 시작 → 게임오버 이벤트 → 팝업 → 클릭)
- [x] 로비 버튼: 로비로 전환되고 게임 씬은 언로드된다 (같은 점검, 재시작 뒤 두 번째 팝업에서도 확인)
- [x] 게임오버 팝업의 값: 제목 "게임 오버", 도달 웨이브, 신기록 표시 (웨이브 3 도달 후 게임오버 → 신기록, 재시작 후 웨이브 2 → 신기록 아님으로 점검. 최고 웨이브 텍스트를 뺀 뒤에는 컴파일과 렌더만 다시 확인했다)
- [ ] 클리어 경로(`StageCleared`)의 제목과 연출은 점검하지 못했다. 열림 연출도 못 봤다
- [ ] 팝업 뒤 딤이 깔리고, 딤 위를 눌러도 타워가 소환·선택되지 않는다
- [ ] Escape 키(에디터) / Back 키(기기)로 로비 이동
