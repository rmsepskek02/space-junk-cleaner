# Codex·뮤즈 인수인계 (12-18)

사용자 요청: "코덱스가 올린 테스트보고서 확인하고 지금 토큰이없는 관계로 코덱스와 뮤즈에게 작업을 인수인계할거야 문서작성해줘".

이 문서는 Claude Code(클라우드)가 맡던 콘텐츠·규칙·밸런스 작업을 Codex(구현)와 뮤즈(goro PC, 테스트 실행)에게 넘기기 위한 것이다. 받는 쪽은 이 문서부터 읽고, 아래 "작업 목록"을 순서대로 진행한다. 범위가 정해지지 않은 것은 구현하지 말고 사용자에게 묻는다(AGENTS.md 규칙 2).

## 1. 꼭 지킬 규칙 (요약, 원문은 AGENTS.md 1~7과 사용자 지시)

- 작업 전에 Plan을 쓴다. 같은 주제 Plan이 있으면 그 문서를 갱신한다. 새 파일은 한국 시간 `Assets/_Docs/_Task/YYYY-MM/DD/MM-dd-HH-mm-english-summary.md`.
- 코드는 작업 브랜치에서 한다. 사용자가 병합하라고 할 때만 main에 올린다. 문서만 바꾼 커밋은 main에 바로 올려도 된다. 시작 전에 항상 origin/main 최신을 받는다.
- 강제 푸시·`reset --hard` 금지. main과 어긋나면 병합으로 맞춘다.
- 커밋 메시지·저장소 파일에 AI 모델 이름을 쓰지 않는다. 키스토어·UGS·AdMob 키·서비스 계정 키 같은 비밀은 커밋하지 않는다. 환경 변수 UNITY_EMAIL·UNITY_PASSWORD 값은 출력하지 않는다.
- `Assets/Resources` 폴더는 지우지 않는다.
- 테스트 실행 뒤 정리:
  - `Packages/packages-lock.json`은 되돌린다.
  - `Assets/Resources/BillingMode.json(.meta)`, `Assets/InitTestScene*.unity*`, `ProjectSettings/SceneTemplateSettings.json`은 지운다.
  - 지운 파일과 재임포트 부산물(예: `Google.IOSResolver.dll.meta`)은 커밋하지 않는다.
  - goro PC는 기존 로컬 변경(폰트 재임포트, mcp-unity, BillingMode.json, McpUnitySettings, PerformanceTestRun*)을 건드리지 않는다. 실행 전 `git status`와 비교해 새로 생긴 것만 되돌린다.
- UI 글자는 TextMeshPro + 메이플스토리 폰트 에셋(`Maplestory Bold SDF`, `Maplestory Bold SDF_OutLine`, `Maplestory Light SDF`)으로 쓴다. 플레이어에게 보이는 문구는 한글이다.
- 화면·실기기 검증이 필요한 작업은 `Assets/_Docs/Test/YYYY-MM/DD/`에 붙여 넣어 실행할 수 있는 테스트 문서를 쓴다. 실행자는 게임 코드를 고치지 않는다.
- 보고는 한국어로 짧게 하고, 확인한 것과 미확인을 나눈다. 질문과 답은 Plan에, 합의는 핵심 설계 문서(GameDesign 등)에 적는다.
- `_Task` Plan과 `AndroidTestLog.md`는 당시 기록이다. 현재 동작은 코드·최근 커밋·설계 문서로 확인한다.

## 2. 현재 상태

### 브랜치

- main 최신: `de91e40`(Codex 실기기 재검증 기록) + 이 문서 커밋.
- 작업 브랜치 `claude/happy-darwin-gdkxis`에만 있는 커밋: `e9c5624`(테스트 코드만).
  - 타겟 유저 시뮬레이터가 사건 시각을 잔해 단위(`Session.Advance`)로 읽게 해 결정성을 확보했다.
  - 달 배율 상위 후보 스윕 `SweepMoonHighWithExponent`를 더했다.
  - 다음 밸런스 측정 전에 main에 들어가야 한다. 사용자 병합 승인이 필요하다(작업 0).

### 해왕성 7일 진행 곡선 (주 작업)

- Plan: [12-17-21-19-design-seven-day-neptune-pacing.md](../17/12-17-21-19-design-seven-day-neptune-pacing.md). 결정·측정·분석이 날짜 구역별로 모두 있다. 반드시 끝까지 읽는다.
- 확정된 목표(ReleaseRoadmap에도 기록):

  | 유저 | 해왕성 격파 목표 |
  | --- | --- |
  | 과금 없이 정산 손해 없이 하는 성실 유저(하루 4접속) | 7일 |
  | 일반 하루 2접속 | 10~14일 |
  | 일반 하루 1접속 | 21일 이내 |

  - "앞은 빠르게, 뒤는 느리게"로 간다. 무료 보상은 임무·업적·일일/주간 상자까지 넣고 광고는 뺀다.
  - 달은 어려운 구간이다(사용자 12-18). 천왕성은 쉬어 가기가 기본이고, 곡선이 안 맞으면 상향해도 된다.
- 한 것:
  - 정산 최적화 A·C(결과 동일)를 넣었다. E(공격 속도 상한)는 보류, D(묶음 근사)는 반대다.
  - 타겟 유저 시뮬레이터(`ProgressionSimulationTests.SimulateTargetUsers`)를 만들었다.
  - 스윕용 조정값 `CleanupTuning`을 넣었다. 게임은 기본값만 쓰고, `TuningStaysAtGameDefaults`가 이를 확인한다.
- 측정 결론:
  - 지금 구조에서 기간은 "연구를 모으는 접속(귀환) 횟수"로 정해진다. 벽 앞 대기가 97~99%다.
  - 체력 성장·공격력 곱연산으로는 방치 중 진행이 생기지 않는다. 그래서 수단은 연구 비용 곡선으로 정했다.
  - 영구 공격력·고철 분석 연구 비용을 ⌈레벨^1.33⌉(고철 분석은 2배)로 바꾸면, 달 데이터 값(0.8)에서 6.80·10.61·17.00일로 세 목표 안이다. 뮤즈 실측이다.
  - 달 배율은 1.2 이상이면 "첫 귀환이 필요한 보스"가 된다. 6.0까지 올려도 첫 귀환 직후 깬다. 그래서 달 격파는 첫 귀환 접속 시각으로 정해진다(성실 0.44일, 2접속 약 1일, 1접속 1.3~2일).
  - 권장 달 배율은 2.0이다.
  - 결과는 접속 시각 단위로 끊긴다. 접속 한 번 간격보다 작은 차이는 의미 없다.
- 남은 결정(사용자): 최종 지수(1.33~1.35), 달 배율 2.0 적용, 재도전 규칙 F 세부값. Claude 제안은 아래 작업 1~3에 있다.

### 실기기 이슈 (Codex 12-18 재검증 보고 확인 결과)

- 보고: [12-18-09-41-scrcpy-device-retest.md](../../Test/2026-12/18/12-18-09-41-scrcpy-device-retest.md). 분석 Plan: [AND-T23~T25 분석](../15/12-15-19-25-analyze-device-issues-t23-t25.md).
- AND-T25(설정 슬라이더를 끌면 창이 닫힘):
  - Note10+ 실제 터치로도 재현됐다.
  - 원인은 12-15 분석 그대로다. 창이 "바깥 누르면 닫기" 버튼을 가진 배경 오버레이의 자식이다. 슬라이더는 클릭을 처리하지 않아, 손을 떼는 순간의 클릭이 배경 버튼으로 올라간다.
  - 끌 때 값이 22%로 바뀐 것도 같은 흐름이다(누르는 순간 값이 바뀌고, 떼는 순간 닫힘).
  - 수정 방향은 Plan에 있다. 공통 `Overlay` 도우미에서 바깥 닫기 버튼을 창의 형제로 분리하거나, 창 루트가 클릭을 흡수하게 한다. 임무·상점·확률표·계정 창도 같이 확인한다.
  - 사용자가 수정 지시를 아직 하지 않았다(분석만 하라는 지시였다). 작업 4로 남긴다.
- 임무 수령 직후 HUD 부품 0:
  - 일일 상자 40점 보상(부품 5)이 자동 뽑기로 바로 쓰였을 가능성이 높다(자동 뽑기가 켜져 있으면 부품이 뽑기 비용 이상일 때 즉시 소비).
  - 결함 판단 전에 자동 뽑기를 끈 상태로 같은 수령을 해 부품 증가를 확인한다(작업 5 테스트 문서에 넣는다).
- 저장 동기화 실패 문구:
  - 이후 저장 완료로 바뀌었다. 일시적 네트워크·클라우드 저장 실패로 보이며, Codex 담당 영역(UGS 저장)이다.
  - 같은 계정에서 반복되는지와 로그(`CloudSave` 관련)를 Codex가 확인한다.
- AND-T23 보스 전환 띠는 12-5 진입만 봤고, T24 특성 알림 겹침은 미검증이다. 둘 다 원인 분석은 12-15 Plan에 있고 수정 지시 대기다.

### 실기기 검증이 남은 테스트 문서

- 모두 받기·짧은 숫자·잠긴 외형 미리보기·재화 아이콘: `Assets/_Docs/Test/2026-12/15/12-15-21-45-claim-all-short-numbers-preview-test.md`. 12-18 재검증에서 일부만 확인했다.
- 목적지 보스 패턴(D4 포함): `Assets/_Docs/Test/2026-12/15/12-15-17-15-destination-boss-patterns-test.md`.

## 3. 작업 목록 (순서대로)

| 번호 | 담당 | 작업 | 완료 기준 |
| --- | --- | --- | --- |
| 0 | 완료 | 12-18 사용자 승인("병합하고 인수인계해서 작업진행할게")으로 Claude가 `e9c5624`를 main에 병합했다. 받은 쪽은 확인만 한다. | EditMode `ProgressionSimulationTests.SimulateTargetUsers` 통과(결정성 포함) |
| 1 | Codex | 재도전 규칙 F. 반복 청소 중 보스 앞(N-4)에서 재도전 조건을 바꾼다. 지금은 "실패 뒤 강화를 하나라도 샀으면"(`UpgradedSinceFail`). 바꿀 조건: "실패 때보다 보스 피해가 10% 이상 올랐다" 또는 "마지막 실패 뒤 30분(게임 시간) 지났다". 온라인(`CleanupPrototype.cs` 600행 부근)과 오프라인(`CleanupOffline.cs` ClearStage)은 같은 함수로 판정한다. 저장이 필요하면 저장 형식 버전을 올리고 옛 저장은 기존 규칙값으로 채운다. 값(10%, 30분)은 사용자 확인 뒤 확정한다. | 온·오프라인 동일 판정 테스트, 분할 정산 동등성(`OfflineSettlementTests`) 통과, 타겟 유저 시뮬레이션에서 보스 실패 수 감소 확인 |
| 2 | Codex(측정은 뮤즈 가능) | F를 넣은 상태에서 달 배율 2.0 × 지수 1.33·1.34·1.35를 세 유저로 잰다(`SweepOne` 사용, 달은 `CleanupTuning.BossScaleOverrides[4]`). 목표에 가장 가까운 지수를 보고하고 사용자와 확정한다. | 세 유저 해왕성 날짜 표, 목표 판정 |
| 3 | Codex | 확정값을 게임에 적용한다. `CleanupTuning.DefaultResearchCostExponent`를 확정 지수로 바꾸고(영구 공격력·고철 분석 비용에 적용됨), `Assets/Resources/CleanupChapters/Moon.asset` healthScale을 2.0으로 바꾼다. `ProgressionRuleTests`의 비용 기대값(1, 2 → 1, 3 등)과 `TuningStaysAtGameDefaults`를 갱신하고, GameDesign 연구·보스 표와 ReleaseRoadmap을 고친다. 기존 저장의 연구 레벨은 유지한다(다음 레벨부터 새 비용). | EditMode·PlayMode 전체 통과, 시뮬레이션 재측정 표를 Plan에 기록 |
| 4 | Codex | (사용자 지시 시) AND-T25 수정. 공통 오버레이에서 창 안 클릭이 바깥 닫기로 올라가지 않게 한다. 슬라이더 끌기, 창 안 빈 곳·글자 탭, 바깥 탭(닫혀야 함)을 PlayMode 테스트로 고정한다. | PlayMode 테스트 통과 + 실기기 재확인 |
| 5 | Codex → 뮤즈 | 복귀 요약 문구: 실패 횟수를 늘어놓지 않고 "보스에 막힘 → 귀환하면 더 강해져요"처럼 다음 행동을 알린다. 문구는 사용자 확인 뒤 확정한다. 이어서 작업 1·3·5를 묶은 뮤즈 테스트 문서(배치모드 전체 + 시뮬레이션 + 실기기 체감)를 쓴다. 부품 0 확인(자동 뽑기 끄고 일일 상자 수령)도 넣는다. | 뮤즈 보고서 |

## 4. 자주 쓰는 것

- 테스트(goro PC 배치모드):
  - `Unity.exe -batchmode -projectPath <프로젝트> -runTests -testPlatform EditMode|PlayMode -testResults <폴더>\<케이스>.xml -logFile <폴더>\<케이스>.log [-testFilter <이름>]`
  - PlayMode는 `-nographics`를 붙이고, `-buildTarget Android`는 쓰지 않는다(재임포트 오염 방지).
  - Explicit 시뮬레이션은 이름을 지정해야 돈다. 케이스당 수 분 걸린다.
- 클라우드·리눅스: `Tools/run-tests.sh EditMode|PlayMode -buildTarget Android [-testFilter X]`, 결과 폴더는 `SJC_TEST_OUT`.
- 시뮬레이션 테스트(`Assets/Tests/EditMode/ProgressionSimulationTests.cs`, 모두 Explicit):
  - `SimulateFromNewSave`(옛 30분 정체 귀환 모델, 해왕성 9.0시간).
  - `SimulateTargetUsers`(타겟 유저 10변형).
  - `SweepTuning` / `SweepTuningCombos` / `SweepExponentUsers` / `SweepMoonWithExponent` / `SweepMoonHighWithExponent`.
- 조정값: `Assets/Scripts/Cleanup/CleanupTuning.cs`. 시뮬레이터가 값을 바꾸면 끝날 때 반드시 `Reset()`한다.
- 실기기: `DevAndroidBuild.BuildDevApk`로 개발용 APK를 만들고 `adb install -r`로 설치한다. QA 패널은 개발 빌드에만 있다.

## 5. 사용자에게 물어야 할 것

1. ~~`e9c5624` 병합 승인~~ → 12-18 승인·병합 완료.
2. 재도전 규칙 F 값(피해 +10%, 30분)이 맞는지.
3. 지수 최종값과 달 배율 2.0 적용(작업 2 결과를 보고).
4. AND-T23~T25 수정 착수 여부.
5. 복귀 요약 새 문구.
