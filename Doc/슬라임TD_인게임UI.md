# 슬라임TD — 인게임 UI

싱글(`SingleGameScene`)과 협동(`MultiGameScene`)이 같은 HUD 프리팹을 쓴다. 시안은 Claude 아티팩트 "슬라임TD 인게임 화면"(2026-12-01 확정, LayerLab GUI Pro-MinimalGame 리소스 기반)이다.

## 구조

```
Canvas / SafeArea
 ├─ GameHud (프리팹)            상단 HUD + 하단 HUD
 │   ├─ TopHudView              웨이브, 하트, 프로필 2개
 │   ├─ GameHudView             골드·젤리·소환 비용 (원본 그대로), 싱글 테스트 소환 버튼
 │   └─ HomeButton              왼쪽 아래. TopHudView가 참조한다
 ├─ DamageTextRoot
 ├─ TowerAction (프리팹)        헌터 선택 시 합성·판매 버튼
 ├─ PopupRoot
 └─ Overlay                     토스트, 보스 출현 경고 (팝업보다 위)
CheatView                       협동 씬만. 치트 버튼과 패널
```

| 프리팹 | 위치 |
|---|---|
| `GameHud`, `TowerAction`, `BossWarning`, `GameToast` | `Assets/Prefabs/Game/UI/Hud/` (토스트 규칙은 [팝업 시스템](슬라임TD_팝업시스템.md)의 인게임 토스트) |

두 씬이 프리팹 인스턴스를 쓰므로 HUD 수정은 프리팹 하나만 고친다. 협동에만 있는 것(판매 버튼 동작, 치트 화면)은 코드에서 협동일 때만 켠다.

## 상단 HUD (`TopHudView`, `TopHudPresenter`)

- **웨이브 박스**: `BasicFrame_Rectangle_Bg/Border1`(바탕 #9D6B56, 테두리 #4E3024) 150×118, "웨이브"(#FFD84D, 26)와 현재 웨이브 숫자(흰색, 64)만. 최대 웨이브("/ 50")는 표시하지 않는다
- **글자 외곽선**: RoundWind ExtraBold Outline에 외곽선 #2A1E1E 재질 `RoundWind-ExtraBold-Outline_SDF Hud.mat`
- **하트**: 스테이지 시작 라이프(`GameplayInfo.MaxLife`)만큼 템플릿을 복제해 5개씩 줄을 채운다(40×40, 간격 6·4). 잃은 하트는 뒤에서부터(아랫줄 오른쪽부터) 같은 그림을 검정 35%로 칠한 실루엣. 뒤에 `BasicFrame_Gradient_01`을 좌우로 뒤집은 두 장(검정 30%)을 깐다
- **프로필** (`HudProfileView`): 왼쪽 나(노랑), 오른쪽 협동 동료(파랑, 협동에서만 보임). LayerLab `ProfileFrame_02` 모양 92×92
  - 사진: 임시로 로비와 같은 `Sample_Cha01_1`. 프로필 이미지 ID(2001~)가 생기면 바꾼다
  - 레벨 뱃지(`LevelBadge`): 만들어 두고 꺼 둠. 레벨이 확정되면 켠다
  - 이름 칸: 닉네임이 없으면 숨김. UGUI `Text` + Pretendard otf ([로비 UI](슬라임TD_로비UI.md)의 닉네임). 칸은 이름 길이만큼 132에서 186까지 늘고, 그 뒤로는 글자가 22에서 18까지 줄어 10자도 잘리지 않는다. 최대 칸이 화면 안에 들어오게 프로필을 가장자리에서 63 띄운다

## 헌터 선택 버튼 (`TowerActionView`, `TowerActionPresenter`)

- LayerLab `Button_02`를 70%로(98×53, 원래 비율로 만들고 0.7 스케일). Bg · Light · HighLight 3겹
- 합성: 초록, 헌터 아래. 글자 "합성"
- 판매: 빨강(코랄), 헌터 위. 보상 아이콘(골드 `IconGold`, 젤리 `SlimeTD_Jelly_54x54`)과 수량만. 협동에서 판매 보상이 있는 등급(`TowerData.SellItemId != 0`)만 보인다
- 판매 요청은 `CoopBattleSellReq(510)`. 헌터는 서버 `hunter_sell` 이벤트로 지우고(내 것·상대 것 모두), 젤리 잔액은 `CoopGoldChange.jelly`로 HUD 젤리에 표시한다. 판매해도 다음 소환 비용은 줄지 않는다

## 토스트와 보스 출현 경고 (`GameToastPresenter`)

- 웨이브 시작: "**웨이브 N** 시작!". 그 웨이브에 보스 슬라임(`BossSlimeData`)이 있으면 대신 보스 출현 경고를 띄운다 (10의 배수로 판단하지 않는다)
- 골드 부족: "**골드**가 부족합니다". 싱글은 소환 전 `TowerSpawner.CanAffordSummon`, 협동은 서버가 `NOT_ENOUGH_GOLD`로 거절했을 때
- 보스 출현 경고 (`BossWarningView`, 두 씬의 `Overlay`에 배치): LayerLab 데모 `Play_Warning_Boss`의 띠를 `Art/UI/Game/BossWarning/`에 복사해 쓴다. 화면 폭 꽉(0.83배, 높이 약 220), 위에서 290, 해골 + "보스 출현!"(#FF8484, 외곽선 #4A0812). 화면 가장자리 검정 그림자 두 장, 띠 위아래 그림자. 띠가 위아래로 펼쳐지며 나타나 1.6초 유지 (`FadeInOut`, [팝업 시스템](슬라임TD_팝업시스템.md))

## 치트 화면 (`CheatView`, `CheatPresenter`, 협동 씬)

- 오른쪽 위 `치트` 버튼 → 패널(헌터 선택 `<` `>`, `소환`, `X` 닫기). 소환은 `CheatReq{SUMMON_HUNTER(3), tower_id, x = -1(서버가 첫 빈 칸), level = 15}`
- 에디터, 개발 빌드, 웹 빌드(`WebGLBuilder`가 넣는 `SLIMETD_CHEAT` 심볼)에서만 보인다. 서버도 `SlimeTD:EnableCheats`가 켜져 있어야 받는다
- 기본 웹 빌드에는 LOG 버튼이 없다 (`-Dev` 개발 빌드에만)

## 협동 맵 팀원 구역

- 지도 위쪽(가운데 흙길 줄보다 위)이 팀원 구역이다. 잔디를 `GroundTeamLight`·`GroundTeamDark`(`Assets/Prefabs/Game/Ground/`)로 놓는다
- 원래 잔디 텍스처(Box World `Plane_Grass_01`)를 밝기 88%로 만든 `Art/Textures/Ground/T_GrassTeam.png`와 재질 `GrassTeam_Toon`을 쓴다. 시안은 78%였지만 게임 화면에서 너무 진해 84·88·90·95%를 비교해 88%로 정했다
- [ ] 시안의 "팀원 잔디를 거울처럼 뒤집어 턱이 내 쪽을 보게"는 보류

## 남은 것

- [ ] 실제 게임에서 확인 (지금까지는 HUD·맵을 따로 그린 미리보기로만 확인)
- [ ] 프로필 이미지 선택, 레벨 뱃지
- [ ] LOG 버튼 자리(시안은 오른쪽 아래, 지금은 싱글 테스트 버튼), Home·LOG 버튼 LayerLab 스타일
- [ ] 보스 띠 무늬 V1(사선 줄무늬)·V2(가운데로 모이는 화살표) 리소스
