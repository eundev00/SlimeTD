---
name: tables-to-json
description: SlimeTD-Data 저장소의 기획 데이터(CSV)를 클라이언트 테이블 JSON(Assets/TableDatas)으로 옮긴다. "데이터 반영", "테이블 반영", "시트 반영", "CSV를 JSON으로" 같은 요청이나, 데이터 저장소 데이터를 고친 뒤 클라이언트에 적용할 때 사용.
---

# 데이터 → 테이블 JSON

원본은 데이터 저장소 `C:\Projects\SlimeTD-Data\Sheets`(CSV)다. 클라이언트는 그 값을 그대로 JSON으로 옮긴 `Assets/TableDatas`를 `TableService`로 읽는다. 값을 가공해 합치지 않는다 (계산은 `TableQueries`). 열 설명은 데이터 저장소 `Sheets/README.md`.

## 실행 순서

1. 데이터 저장소를 최신으로 받는다: `git -C C:\Projects\SlimeTD-Data fetch` 후 `pull --ff-only` (서버와 같이 쓰는 저장소다. 폴더 구조를 바꾸지 않는다)
2. 변환한다: `powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\tables-to-json\Convert-Tables.ps1`
   - 출력: 테이블별 행 수. 실패하면 이유를 보고하고 멈춘다
3. `git diff --stat Assets/TableDatas`로 바뀐 파일을 보고, 바뀐 값이 데이터 저장소 변경과 맞는지 확인한다
4. 새로 생긴 JSON 파일(새 스테이지의 웨이브)은 Unity가 `.meta`를 만든다. 폴더가 Addressables 폴더 항목이라 따로 등록하지 않는다
5. 아래 "코드도 고쳐야 하는 경우"에 해당하면 고친다
6. 확인: Unity 배치 모드 `-executeMethod BattleDataCheck.CheckBatch` (전투 코어 데이터를 만들 수 있는지 + 맵 파일 비교). 배치 모드 뒤에는 `ProjectSettings/NotchSolutionSettings.asset`, `ProjectSettings.asset`, `QualitySettings.asset`을 되돌리고 `.vsconfig`를 지운다
7. 화면에 보이는 한글(이름, 설명)이 바뀌었으면 TMP 폰트 글자 정리 (`-executeMethod TmpFontTrimmer.Trim`)
8. 결과를 보고한다. 커밋은 사용자가 요청할 때 한다

## 파일

| 파일 | 내용 |
|---|---|
| `Common.json` | 스테이지·웨이브를 뺀 모든 테이블 |
| `SingleStages.json`, `CoopStages.json` | 스테이지 |
| `SingleWaves_{codeName}.json`, `CoopWaves_{codeName}.json` | 스테이지 하나의 웨이브 (`Sheets/Waves/{codeName}.csv`). 테이블 이름은 `Waves` |

- 파일마다 `{ "테이블 이름": [행, ...] }`. 테이블 이름 = CSV 파일 이름, 키 = CSV 열 이름
- 빈 칸은 키를 빼고 행 클래스 기본값을 쓴다 (README의 "비우면" 규칙을 `TableDatas.cs` 기본값으로 맞춘다)
- 정수 → 숫자, 소수 → 숫자, 0/1 bool 열 → true/false, 나머지 → 문자열. bool 열과 글자로 두는 열은 스크립트 위쪽 표에 있다
- `Enums.csv`는 JSON으로 옮기지 않는다 (`Assets/Scripts/TableData/TableEnums.cs`에 손으로 맞춘다)

## 코드도 고쳐야 하는 경우

- **새 CSV**: 스크립트 `$commonTables`에 넣고, `TableDatas.cs`에 `XxxData` 행 클래스, `ITableService`/`TableService`에 목록·맵과 `Register` 한 줄, `link.xml`에 행 타입을 추가한다
- **새 열**: 행 클래스에 같은 이름의 프로퍼티를 추가한다 (없는 열은 조용히 무시된다). 0/1 열이면 스크립트 `$boolColumns`, 숫자처럼 보여도 글자로 둘 열이면 `$textColumns`에 넣는다
- **이넘 값 추가·변경**: `TableEnums.cs`를 `Enums.csv`에 맞춘다. 전투 코어 이넘(`SlimeTD.Battle`)과 값이 같아야 한다
- **GameConstants 새 key**: 코드에서 쓰면 `GameConstantKeys`에 상수를 추가한다
- **새 스테이지**: 스크립트가 웨이브 파일까지 만든다. 클라이언트가 이름으로 찾는 스테이지면 `StageCodes`에 추가한다
- 데이터 ID는 종류와 상관없이 겹치지 않아야 한다 (CLAUDE.md 데이터 ID 규칙)
