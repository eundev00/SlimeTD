# 슬라임TD — 팝업 시스템

팝업을 씬마다 따로 두지 않고, 프리팹으로 분리해 `PopupService`로 열고 닫는다. 인게임(결과 팝업)과 로비(유닛 목록, 월드맵, 매칭 대기) 모두 같은 시스템을 쓴다.

## 구조

```
SingleGameScene / MultiGameScene / LobbyScene
 └─ PopupRoot (씬마다 1개)                팝업이 붙는 Canvas + 딤
GameLifetimeScope / LobbyLifetimeScope
 └─ PopupService (EntryPoint, 구현 인터페이스 자동 등록)   열기/닫기/스택/딤/백키. _popupRoot를 인스펙터에서 받아 등록
Addressables
 └─ 팝업 프리팹 (PrefabKeys의 키로 연다)
```

| 클래스 | 위치 | 역할 |
|---|---|---|
| `PopupBase` | `Scripts/Services/PopupService` | 모든 팝업의 부모. Open/Close 애니메이터 연출, 닫기 요청, 백키 처리 |
| `PopupRoot` | 〃 | 팝업 부모 `_container`와 딤 `_dim` |
| `IPopupService` / `PopupService` | 〃 | 프리팹 키로 팝업 생성(`IObjectResolver.Instantiate`로 주입 포함), 재사용, 스택, 딤 위치, 백키 |
| `GameResultPopup` / `GameResultPresenter` | `Scripts/Game/Hud/Result` | 결과 팝업. 제목(클리어/게임오버), 도달 웨이브, 신기록 표시, 보상, 다시하기/로비 버튼. 백키 = 로비 버튼 |
| `MessagePopup` | `Scripts/Common` | 공통 안내 팝업. 제목, 문구, 확인 버튼 하나. `Setup(제목, 문구)`로 채우고 `Confirmed`로 확인 뒤 동작을 정한다 (백키 = 확인). 프리팹 `Assets/Prefabs/Common/MessagePopup.prefab` |
| `BattleFinishPopups` | `Scripts/Game/Hud/Result` | 전투 종료 응답이 Ok면 결과 팝업, 아니면 결과 코드별 문구로 `MessagePopup`을 열고 확인하면 로비로 간다 |

로비 팝업은 [로비 UI](슬라임TD_로비UI.md) 참고.

## 규칙

- 팝업은 `IObjectResolver.Instantiate`로 생성되므로 `[Inject] public void Construct(...)`로 씬·프로젝트 서비스를 주입받을 수 있다. 주입은 `Awake`보다 먼저 끝난다
- 팝업은 닫히면 비활성화되고 다음에 재사용된다. 주입은 처음 생성할 때 한 번뿐이므로, 구독은 `OnOpen`에서 걸고 `OnClose`에서 해제한다
- 팝업에 `[PopupPresenter(typeof(X))]`를 붙이면 팝업이 열릴 때 자식 스코프에서 Presenter(`IPopupPresenter`)를 만들어 `Initialize()`를 호출하고, 닫히면 스코프와 함께 해제한다. 팝업 인스턴스는 스코프에 등록되므로 Presenter가 생성자로 받는다 (예: `UnitListPresenter`)
- Presenter가 쓰는 씬 서비스(예: `IGameplayService`)는 `Lifetime.Singleton`으로 등록한다. `Lifetime.Scoped`로 두면 팝업의 자식 스코프가 별도 인스턴스를 새로 만들어, 팝업이 게임과 다른 빈 상태를 읽는다
- `OpenAsync`는 열림 연출을 기다리지 않고 바로 인스턴스를 돌려준다. 받은 즉시 내용을 채운다
- 팝업이 열려도 게임은 멈추지 않는다. 딤의 레이캐스트가 팝업 아래 터치(유닛 소환/선택)를 막는다
- 백키(Escape / 안드로이드 Back): 맨 위 팝업의 `OnBackPressed` 호출. 기본은 닫기, 연출 중에는 무시
- `Assets/Prefabs` 폴더 전체가 Addressables에 등록돼 있어, 그 아래 프리팹은 따로 등록하지 않는다. 프리팹을 추가하면 `PrefabKeys`를 다시 만든다

## 결과 팝업

- 도달 웨이브는 `GameplayInfo.ReachedWave`([로비 UI](슬라임TD_로비UI.md#최고-웨이브-기록-규칙)의 규칙), 신기록은 `ReachedWave > PreviousBestWave`(게임 시작 때의 기록)로 판정한다. 로비를 거치지 않은 에디터 테스트에서는 신기록을 표시하지 않는다
- 다시하기도 서버에 전투 시작을 받은 뒤 씬을 다시 연다

## 인게임 토스트

짧은 알림 문구. 싱글·협동 게임 씬 전용이다 (로비 토스트는 따로 만든다).

- `IGameToastService.Show(message)` (`Scripts/Game/Hud/Toast`). `GameLifetimeScope`에 `GameToastService`를 `WithParameter(_overlayRoot)`로 등록한다
- 프리팹 `GameToast`(`PrefabKeys.GameToast`)를 처음 띄울 때 씬 캔버스의 **`Overlay`**에 만든다. `Overlay`는 `PopupRoot` 바로 다음 형제라서 **토스트가 팝업보다 위에** 뜬다. 팝업 루트에 만들지 않는다
- 레이캐스트를 막지 않는다
- 나타남·사라짐은 공통 컴포넌트 `FadeInOut`(인스펙터), 유지 시간은 `GameToastView`. 떠 있을 때 새 토스트가 오면 글자만 바꾸고 시간을 다시 센다
- 강조색은 `GameToastText.Warning`, `GameToastText.Highlight`로 리치 텍스트를 만든다
- 문구는 `GameToastMessages`(TMP 글자 정리 대상 폴더). 사용처와 보스 출현 경고는 [인게임 UI](슬라임TD_인게임UI.md)

### `FadeInOut` (공통 나타남·사라짐)

- `Scripts/Common/FadeInOut.cs`. 가벼운 UI 나타남·사라짐은 Animator 대신 이 컴포넌트(DOTween, 실제 시간 기준)로 한다. 팝업의 Open/Close는 Animator 그대로
- 인스펙터: `CanvasGroup`, 크기 연출 대상과 방식(`None` 페이드만 / `Uniform` 0에서 커짐 / `Vertical` 위아래로 펼침), 나타남·사라짐 시간, 크기 연출 Ease
- 코드: `Show()`, `ShowFor(유지 시간)`, `Hide()`, `HideImmediate()`. 진행 중에 다시 부르면 끊고 새로 시작한다
- 쓰는 곳: `GameToast`(페이드), `BossWarning`(띠 `Vertical`)

## 애니메이터

- 공용 컨트롤러(`Assets/Animations/Popup/PopupAnimator.controller`) 하나에 상태 **`Open`**, **`Close`** 두 개만 둔다. 이름이 정확해야 한다. 트랜지션·파라미터는 필요 없다 (`Animator.Play`로 직접 재생)
- 두 클립 모두 **Loop Time 끄기**. 끝 프레임이 유지돼야 한다
- Open 클립은 끝 값이 alpha 1, scale 1이어야 한다 (연출이 끝나면 Animator를 꺼서 마지막 값이 그대로 남는다)
- Update Mode는 기본값(Normal)이다
- Animator가 없거나 상태가 없으면 연출 없이 바로 열고 닫힌다
- 팝업마다 연출을 바꾸려면 `AnimatorOverrideController`로 클립만 교체한다
