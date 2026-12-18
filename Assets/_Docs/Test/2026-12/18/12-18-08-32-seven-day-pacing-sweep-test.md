# 해왕성 7일 곡선 스윕 테스트 지시 (2026-12-18)

이 문서를 그대로 붙여 넣어 실행한다. 실행자(뮤즈, goro PC)는 게임 코드와 테스트 코드를 고치지 않는다. 결과 칸과 "실행 기록"을 채우고, 아래 "보고서" 형식으로 Claude에게 답할 보고서를 쓴다.

## 대상

- Plan: [해왕성 7일 도달 진행 속도 설계](../../../_Task/2026-12/17/12-17-21-19-design-seven-day-neptune-pacing.md)의 "조정값 스윕"과 "질문과 답 (12-18)" 구역.
- 커밋: 실행 시점 main 최신 해시를 보고서에 기록한다. 시작 전에 `git pull`로 origin/main 최신을 받는다. pull이 로컬 변경과 충돌하면 중단하고 보고한다.
- 목적:
  1. 연구 비용 지수 1.33(1.30·1.35 사이 보간 예측)이 세 유저 목표에 실제로 들어오는지 확인한다.
  2. 달 보스 체력 배율 후보(데이터 값 0.8, 1.2, 1.6, 2.0) 가운데 달 격파가 약 1일(0.75~1.25일)이 되는 값을 찾는다. 사용자 요청: "달은 좀 어려운 난이도에 속하면 좋겟어".
  3. 조정값을 꺼낸 뒤에도 게임 기본 동작이 그대로인지 전체 테스트로 확인한다.
- 게임 수치는 아직 바꾸지 않았다. 스윕은 시뮬레이터 안에서만 값을 바꾸고 끝나면 되돌린다.

## 목표(합격 기준)

| 유저 | 해왕성 격파 목표 |
| --- | --- |
| 성실 하루 4접속 | 7일 ±0.5 |
| 일반 하루 2접속 | 10~14일 |
| 일반 하루 1접속 | 21일 이내 |

- 성실 유저 기준 달 격파(챕터 5 도착) 1일 ±0.25, 목성 격파(챕터 10 도착) 4일 ±0.5.

## 준비

1. `git fetch origin && git checkout main && git pull`로 최신을 받는다. 로컬 변경(폰트 에셋, mcp-unity, BillingMode.json, McpUnitySettings, PerformanceTestRun* 등)은 건드리지 않고 커밋하지 않는다.
2. Unity 6000.3.10f1 배치모드를 쓴다. 공통 명령: `D:\dev\6000.3.10f1\Editor\Unity.exe -batchmode -projectPath D:\Projects\SpaceJunkCleaner -runTests -testPlatform <EditMode|PlayMode> -testResults <결과폴더>\<케이스>.xml -logFile <결과폴더>\<케이스>.log`. PlayMode는 `-nographics`를 붙인다. `-buildTarget Android`는 쓰지 않는다(재임포트 오염 방지).
3. 결과 XML·로그 폴더를 새로 만든다. 예: `C:\Users\rmsep\AppData\Local\Temp\sjc-tests3\`.
4. 실기기는 쓰지 않는다.
5. 실행 전 `git status --short`를 기록한다.

## 지켜야 할 규칙

- 게임·테스트 코드를 고치지 않는다. 실패하면 고치지 말고 실패 메시지·스택을 보고서에 그대로 적는다.
- Explicit 시뮬레이션은 오래 걸린다(케이스당 수 분). 테스트에 시간 제한 해제가 들어 있으므로 중간에 끊지 않는다. 배치 실행 전체 시간 제한은 넉넉히(2시간 이상) 둔다.
- 실행 뒤에는 실행 전 `git status`와 비교해 새로 생긴 변경만 되돌리거나 지운다. 기존 로컬 변경(mcp-unity 패키지, 폰트 재임포트, BillingMode.json, McpUnitySettings, SceneTemplateSettings 등)은 절대 건드리지 않는다.
- T1이 실패하면 이후 케이스를 중단하고 실패 내용을 보고한다.
- 커밋은 이 문서(결과 칸·실행 기록), 보고서 파일과 그 `.meta`, Plan 검증 항목 덧붙임, `AndroidTestLog.md` 요약만 main에 올린다.

## 케이스

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| T1 | EditMode 전체: 공통 명령, `-testPlatform EditMode` | 실패 0. 전체 약 454, 통과 약 425, 건너뜀 약 29(Explicit). 새 테스트 `TuningStaysAtGameDefaults`, `TuningBossScaleOverrideAppliesOnlyToItsChapter` 통과. | 통과 425/454, 건너뜀 29, 실패 0 (109초) |
| T2 | PlayMode 전체: 공통 명령, `-testPlatform PlayMode -nographics` | 21/21 통과 | 통과 21/21 (299초) |
| T3 | 기존 진행 시뮬레이션: `-testFilter "ProgressionSimulationTests.SimulateFromNewSave"` | 지난 보고와 같다. 해왕성 격파 9.0시간, 귀환 12, 보스 실패 79. 조정값 기본이 그대로라는 확인이다. | 통과. 해왕성 9.0시간, 귀환 12, 보스 실패 79. 첫 실행은 에디터 기동 크래시로 재실행 |
| T4 | 타겟 유저 시뮬레이션: `-testFilter "ProgressionSimulationTests.SimulateTargetUsers"` | 통과(결정성 확인 포함). 성실 기본 2.00일, 2접속 기본 2.00일, 1접속 기본 5.00일(Claude 측정과 같은지 확인). | 실패 1. 결정성 문자열 차이(벽 대기 33.6 vs 33.5시간), 기본 수치 출력 없음 |
| T5 | 지수 1.33 + 달 배율 스윕: `-testFilter "ProgressionSimulationTests.SweepMoonWithExponent"` (4케이스: 달 배율 0 = 데이터 값 0.8, 1.2, 1.6, 2.0) | 4케이스 모두 통과. 출력(`[SIM-MOON]` 로그 또는 결과 XML의 output)을 보고서 표에 옮긴다. | 통과 4/4 (1171초). 수치는 보고서 표 참조 |
| T6 | (선택, 시간이 남으면) 지수 1.30·1.35 재현: `-testFilter "ProgressionSimulationTests.SweepExponentUsers"` | Claude 측정과 같다. 1.30은 6.01·9.01·15.17일, 1.35는 8.01·9.61·19.19일. | 통과 2/2 (532초). 1.30은 6.01·9.01·15.17일, 1.35는 8.01·9.61·19.19일로 예측과 동일 |

## 보고서

`Assets/_Docs/Test/2026-12/<실행일>/MM-dd-HH-mm-seven-day-pacing-sweep-report.md`(한국 시간)로 새로 만든다. 첫 줄에 "Claude에게 보고하는 문서다. 수치 결정은 Claude가 분석한 뒤 사용자와 정한다."를 적고, 아래를 채운다.

1. 대상·환경: 커밋 해시, PC, Unity 버전, 실행 옵션, 결과 폴더.
2. 결과 요약 표: T1~T6의 전체·통과·실패·건너뜀·걸린 시간.
3. T5 결과 표(케이스 4개 × 유저 3명 = 12행). 열은 아래와 같다.
   - 달 배율, 유저, 해왕성 격파(일), 챕터 5 / 10 / 12 / 14 도착(일), 귀환, 보스 실패, 벽 대기 비율, 최장 벽 대기, 정산당 보스 실패 평균·최대, 영구 공격력 Lv.
   - 출력 줄의 값을 그대로 옮긴다.
4. 합격 기준 판정: 케이스마다 세 유저 목표와 달·목성 목표를 만족하는지 O/X로 적는다. 가장 가까운 케이스를 적는다(판단만 하고 수치는 바꾸지 않는다).
5. T3·T4가 기대와 다르면 그 차이.
6. 발견 이슈: 실패 메시지·스택, 비정상적으로 긴 실행 시간(케이스별 계산 초), 경고.
7. 미검증: 실행하지 못한 케이스와 이유.
8. 원본 출력: T5 출력 전문을 접어서(`<details>`) 붙인다.

## 결과 기록 방법

- 이 문서의 케이스 표 결과 칸에 "통과/실패 + 핵심 수치"를 적는다.
- 아래 "실행 기록"에 실행 일시·커밋·소요 시간을 적는다.
- 대상 Plan 맨 아래 검증 항목에 한 줄 요약과 보고서 링크를 덧붙인다.
- `AndroidTestLog.md`에 회차 요약과 문서 링크만 남긴다.
- 문서만 바뀐 커밋이므로 main에 바로 올린다.

## 실행 기록

2026-12-18 09:32~10:18 KST, main `dfe3b78`, goro PC 배치모드. 보고서: [12-18-10-18-seven-day-pacing-sweep-report.md](12-18-10-18-seven-day-pacing-sweep-report.md). 사용자 결정에 따라 판정 없이 수치 비교로 기록.
