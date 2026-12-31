# 슬라임TD — 인게임 UI

싱글(`SingleGameScene`)과 협동(`MultiGameScene`)이 같은 HUD 프리팹을 쓴다.

## 구조

```
Canvas / SafeArea
 ├─ GameHud (프리팹)            상단 HUD + 하단 HUD
 │   ├─ TopHudView              웨이브, 하트, 프로필 2개
 │   ├─ GameHudView             골드·젤리·소환 비용
 │   └─ HomeButton              왼쪽 아래. TopHudView가 참조한다
 ├─ DamageTextRoot
 ├─ UnitAction (프리팹)         유닛 선택 시 합성·판매 버튼
 ├─ PopupRoot
 └─ Overlay                     토스트, 보스 출현 경고 (팝업보다 위)
CheatView                       치트 버튼과 패널
```

| 프리팹 | 위치 |
|---|---|
| `GameHud`, `UnitAction`, `UnitGainFloats`, `BossWarning`, `GameToast` | `Assets/Prefabs/Game/UI/Hud/` (토스트 규칙은 [팝업 시스템](슬라임TD_팝업시스템.md)의 인게임 토스트) |

두 씬이 프리팹 인스턴스를 쓰므로 HUD 수정은 프리팹 하나만 고친다. 싱글인지 협동인지에 따라 달라지는 것은 코드에서 켜고 끈다.

## 상단 HUD (`TopHudView`, `TopHudPresenter`)

- **웨이브 박스**: "웨이브"와 현재 웨이브 숫자만. 최대 웨이브는 표시하지 않는다
- **하트**: 스테이지 시작 라이프(`GameplayInfo.MaxLife`)만큼 템플릿을 복제해 5개씩 줄을 채운다. 잃은 하트는 뒤에서부터(아랫줄 오른쪽부터) 같은 그림을 어둡게 칠한 실루엣이다
- **프로필** (`HudProfileView`): 왼쪽 나, 오른쪽 협동 동료(협동에서만 보임)
  - 이름 칸: 닉네임이 없으면 숨긴다. UGUI `Text` + Pretendard otf ([로비 UI](슬라임TD_로비UI.md)의 닉네임). 칸은 이름 길이만큼 늘고, 최대 폭 뒤로는 글자가 줄어 10자도 잘리지 않는다. 최대 칸이 화면 안에 들어오게 프로필을 가장자리에서 띄운다

## 유닛 선택 버튼 (`UnitActionView`, `UnitActionPresenter`)

- 유닛을 선택하면 합성 버튼(유닛 아래)과 판매 버튼(유닛 위)이 뜬다
- 합성: 합칠 짝이 있을 때만 누를 수 있다
- 판매: 보상 아이콘과 수량만 보여 준다. 판매 보상이 있는 등급(`Grades.sellItemId`, `sellAmount`)만 보인다
- 합성·판매는 `IBattleInput`에 요청만 보내고, 유닛은 전투 이벤트로 놓고 지운다. 판매해도 다음 소환 비용은 줄지 않는다

## 토스트와 보스 출현 경고 (`GameToastPresenter`)

- 웨이브 시작: "**웨이브 N** 시작!". 그 웨이브에 보스(`EnemyData.IsBoss`)가 있으면 대신 보스 출현 경고를 띄운다 (10의 배수로 판단하지 않는다)
- 골드 부족: "**골드**가 부족합니다". 소환 요청이 `NOT_ENOUGH_GOLD`로 거절됐을 때 (싱글은 로컬 전투 코어, 협동은 서버)
- 보스 출현 경고 (`BossWarningView`, 두 씬의 `Overlay`에 배치): 띠가 위아래로 펼쳐지며 나타났다 사라진다 (`FadeInOut`, [팝업 시스템](슬라임TD_팝업시스템.md)). 그림은 `Art/UI/Game/BossWarning/`

## 치트 화면 (`CheatView`, `CheatPresenter`)

- 오른쪽 위 `치트` 버튼 → 패널(유닛 선택 `<` `>`, `소환`, `X` 닫기). 고른 유닛을 최대 레벨로 소환한다 (`IBattleInput.CheatSummonAsync`)
- 에디터, 개발 빌드, 웹 빌드(`WebGLBuilder`가 넣는 `SLIMETD_CHEAT` 심볼)에서만 보인다. 협동은 서버도 `SlimeTD:EnableCheats`가 켜져 있어야 받는다
