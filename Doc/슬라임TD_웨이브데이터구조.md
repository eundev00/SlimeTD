# 슬라임TD 웨이브 데이터 구조

웨이브 데이터의 타입·필드·계산식을 정리한 문서다. 구간별 수치, 전체 웨이브 표, 골드, 밸런싱 근거는 [웨이브 기획](슬라임TD_웨이브기획.md)을 참고한다 (개편 전 기준).

수치의 원본은 데이터 저장소(`C:\Projects\SlimeTD-Data`)의 `Sheets/Enemies.csv`, `Sheets/CoopStages.csv`, `Sheets/SingleStages.csv`, `Sheets/Waves/<codeName>.csv`다. 클라이언트는 이를 그대로 옮긴 테이블 JSON을 `ITableService`로 읽는다 ([데이터 구조 설계](슬라임TD_데이터구조설계.md)). 열 설명은 데이터 저장소 `Sheets/README.md`에 있다.

---

## 1. 타입 정의

행 클래스는 `Assets/Scripts/TableData/TableDatas.cs`에 있고 프로퍼티 이름은 열 이름과 같다.

```
EnemyData (Enemies)
 ├─ EnemyId, CodeName               (CodeName = 적 프리팹 이름)
 ├─ Kind                            (Normal / Boss. IsBoss)
 ├─ BaseHealth, BaseSpeed
 ├─ LifeCost, GoldReward
 ├─ InstantGameOver                 (보스만)
 ├─ RenderGroup                     (Normal / Boss)
 └─ Radius                          (몸 반지름, 전투 코어 판정용)

StageData (abstract)
 ├─ StageId, CodeName, Name, Enabled
 ├─ SpawnInterval, InterWaveDelay, NormalHpGrowth
 ├─ MapKey                          (맵 프리팹 이름)
 └─ Mode                            (Single / Coop)

SingleStageData : StageData (SingleStages)
 └─ IconName, BackgroundName, Order

CoopStageData : StageData (CoopStages)
 └─ Difficulty

WaveData (Waves, 스테이지마다 파일 하나)
 ├─ Wave                            (웨이브 번호, 1부터)
 ├─ Order                           (웨이브 안에서 무리가 나오는 순서)
 ├─ EnemyId, Count
 └─ Delay                           (이 무리가 나오기 전 추가 대기)

StageWaves (ITableService.LoadWavesAsync(stage)의 결과)
 ├─ Stage, Rows                     (웨이브 번호, 순서 순)
 ├─ FinalWave                       (웨이브 수)
 └─ GetWave(n)                      (n웨이브의 무리 목록)
```

웨이브 파일은 `SingleWaves_{codeName}.json` / `CoopWaves_{codeName}.json`이고 스테이지를 열 때 읽는다. 스테이지는 `ITableService.TryGetStage(stageId 또는 codeName)`로 싱글·협동을 함께 찾는다.

지금 데이터는 `SingleStage01`(맵 `Map_Stage01`)과 `CoopNormal`이 각 50웨이브이고, 적은 `Skeleton_01`(100001) 하나라 보스 웨이브가 없다.

---

## 2. 웨이브 진행

- 웨이브 시작 전 `InterWaveDelay`만큼 기다린다
- 무리를 순서대로 내보낸다. 무리 앞에 `Delay`, 무리 안 적은 `SpawnInterval` 간격
- 스폰이 끝나면 즉시 다음 웨이브로 넘어간다. 이전 웨이브 적이 남아 있어도 무관하다. 최종 웨이브만 예외로, 적이 전부 처리된 후 스테이지 클리어를 판정한다
- 시간은 틱(1/30초)으로 센다. 전투 코어(싱글은 로컬, 협동은 서버)가 시작할 때 위 대기·간격을 틱으로 바꿔(초 × 30 반올림) 일정을 미리 만들고, 적도 틱마다 `속도 / 30`씩 움직인다. `WaveSpawner`는 경로와 풀만 준비하고 적 등장 이벤트가 오면 몸을 꺼낸다
- 보스 웨이브는 따로 표시하지 않는다. 보스(`EnemyData.IsBoss`)가 든 무리가 있는 웨이브가 보스 웨이브다
- 협동은 무리 안에서 입구를 번갈아 내보낸다

최종 웨이브 = `StageWaves.FinalWave`. 싱글 게임 씬은 로비에서 서버 시작 요청이 돌려준 스테이지(`code_name`)를 읽고, 서버 없이 게임 씬만 실행하면 씬의 `GameLifetimeScope._stageCode`(`SingleStage01`)를 읽는다 (스테이지 선택은 아직 없다).

---

## 3. 계산식

```
일반 HP    = BaseHealth × (1 + NormalHpGrowth)^(N - 1)
보스 HP    = BaseHealth
처치 골드   = GoldReward
```

`(N - 1)`을 지수로 쓰므로 1웨이브에서 배율이 1이 되어 `BaseHealth` 그대로 나온다. 계산은 전투 코어가 한다.

웨이브 클리어 보상은 없다. 골드는 처치 보상으로 지급한다.

---

## 4. 패배 조건

- 경로 끝 도달 시 `LifeCost`만큼 라이프 차감. 라이프 0이면 게임오버
- `InstantGameOver`가 켜진 보스는 도달 즉시 게임오버
- 시작 라이프와 시작 골드는 모든 스테이지가 같은 공통 값이다 (`GameConstants`의 `battle.startingLife`, `battle.startingGold`)

---

## 5. 수치

초기 수치, HP 표, 보스 HP, 골드, 밸런싱 노브와 근거는 [웨이브 기획](슬라임TD_웨이브기획.md) 참고 (개편 전 슬라임 구간 기준이라 지금 데이터와 다르다).
