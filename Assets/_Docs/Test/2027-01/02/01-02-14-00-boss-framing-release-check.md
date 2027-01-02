# 테스트: 보스 화면 잘림 확인 (release)

상태: 실행 완료 (정착 구도 확인, 전투 안내 겹침 발견)

- 대상 Plan: [보스 종류, 2027-01-02 구역](../../../_Task/2026-11/29/11-29-02-03-add-boss-variety.md)
- 대상 브랜치: `claude/boss-framing-release` (`release`에서 갈라짐)
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 다른 화면비는 마지막 항목에서 본다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. `release`에 합치지 않는다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다. 보스가 금방 쓰러지면 테스트 저장에서만 공격력을 낮춘다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | 브랜치를 받아 Unity에서 연다 | 컴파일 오류가 없다 | 통과. Windows Unity 6000.3.10f1에서 Android 대상으로 컴파일 오류 0건. |
| 2 | EditMode, PlayMode 전체 테스트 | 모두 통과. 새 `CameraFramingTests`, `BossPatternPlayTests.BossStaysInViewDuringTheFight` 포함 | 통과. EditMode 537개, PlayMode 40개 통과. 실패 0건, EditMode Explicit 35개 제외. CameraFramingTests 11개, BossPatternPlayTests 16개(보스 구도 6개 포함) 통과. |
| 3 | 1-5, 2-5, 3-5, 4-5, 9-5, 10-5, 13-5에서 로봇이 보스 왼쪽, 오른쪽, 위, 아래에 설 때를 찍는다 | 보스 몸 전체가 체력 바와 하단 패널 사이, 화면 좌우 안에 있다. 로봇도 모두 보인다. 10-5와 13-5는 나뉜 뒤 작은 보스 둘이 모두 보인다 | 부분 확인. 1-5, 2-5, 3-5, 4-5, 9-5, 10-5, 13-5에서 네 방향 총 28컷을 찍었다. 보스와 로봇, 체력 바에 화면 가장자리 잘림은 없었다. 10-5와 13-5에서는 분열 띠가 작은 보스의 윗부분에 잠깐 겹쳤다. 띠 종료 뒤에는 작은 보스 두 몸체가 함께 보였다. [10-5-split](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/43-10-5-split.png) · [10-5-split-settled](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/42-10-5-split-settled.png) · [13-5-split](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/49-13-5-split.png) · [13-5-split-settled](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/48-13-5-split-settled.png) |
| 4 | 7-5에서 로봇이 먼 폭탄을 치우러 갈 때를 찍는다 | 화면이 잠깐 멀어져 보스와 로봇이 함께 보인다. 배경에 빈 곳이 없다 | 부분 확인. 7-5에서 폭탄을 향하는 로봇과 화물선 보스가 동시에 보였고 배경 빈 곳은 없었다. 이 구간에서는 카메라 반높이 6.46이 유지돼 추가 줌아웃을 확인하지 못했다. [7-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/28-7-5-fight.png) · [7-5-bomb-target](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/27-7-5-bomb-target.png) |
| 5 | 9-5에서 보스가 좌우 끝까지 움직이는 것을 지켜본다 | 카메라가 끊기거나 떨리지 않는다 | 통과. 9-5 보스가 실제로 맵 x=2와 x=14에 도착한 두 순간 모두 잘리지 않았다. 정상 속도에서 기록한 1,289프레임의 카메라 이동은 최대 0.22칸/프레임이었다. [9-5-boss-left-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/32-9-5-boss-left-edge.png) · [9-5-boss-right-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/33-9-5-boss-right-edge.png) |
| 6 | 청소 중, 보스로 날아가는 중, 격파한 뒤를 지켜본다 | 청소와 비행은 예전과 같다. 로봇이 닿을 때와 격파 뒤에 화면이 튀지 않고 부드럽게 바뀐다 | 부분 확인. 4-5 청소, 비행, 격파, 5-1 전환을 확인했다. 빠른 격파 뒤 이전 암석 장벽 설명이 5-1에 잠깐 남았다. 화면 전환은 정지 캡처와 프레임별 카메라 위치 기록으로 확인했다. [4-5-cleaning](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/19-4-5-cleaning.png) · [4-5-approach](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/18-4-5-approach.png) · [4-5-defeated](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/20-4-5-defeated.png) · [4-5-after-defeat](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/17-4-5-after-defeat.png) |
| 7 | 1080x2280, 1080x1920, 1536x2048에서 4-5와 9-5를 한 번씩 본다 | 잘리지 않는다. 9:16과 태블릿은 조금 멀리서 보인다 | 부분 확인. 4-5·9-5 모두 1080×2280, 1080×1920, 1536×2048에서 화면 경계 잘림이 없었다. 태블릿에서는 가로 여백이 늘었다. 1080×1920의 보스 화면 너비 비율은 1080×2280과 같아 더 멀어 보이는 차이는 확인하지 못했다. 화면비별 6장은 아래에 첨부했다. |

## 계산으로 그린 화면 (Unity 화면이 아님)

1080x2340에서 카메라 계산식으로 보스와 로봇의 자리를 그렸다.

![01-calculated-before-after](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/01-calculated-before-after.png)

## 실행 기록

- 2027-01-02 KST. 기준 claude/boss-framing-release c380131. Unity 6000.3.10f1, Windows Editor PlayMode, Android 대상.
- 테스트 저장에 스테이지와 공격력을 설정했다. 네 방향은 로봇 위치를 놓고 게임의 카메라로 찍었다. 보스 이동, 폭탄과 분열은 전투 진행으로 확인했다. 1080×2340 및 다른 화면비의 원본 PNG와 테스트 XML·카메라 기록은 로컬 QA 폴더에 보관했다. 문서에는 절반 크기 PNG를 첨부했다.
- 기존 작업은 로컬 백업 커밋 3869693에 보관했다. 진행 저장과 .bak는 전체 테스트 종료 뒤 작업 전 백업과 일치함을 확인했다.
- 첫 캡처는 테스트 도구가 스플래시 객체의 표시 종료를 구분하지 못해 중단했다. 표시 여부로 대기하도록 캡처 도구만 조정한 다음 화면 캡처 테스트 9개와 분열 종료 후 재촬영 테스트 3개가 통과했다.

### 발견 사항

- 10-5와 13-5에서 ‘보스 분열! 둘 다 부숴요’ 띠가 분열한 보스의 윗부분을 잠깐 가린다. [10-5-split](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/43-10-5-split.png) · [13-5-split](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/49-13-5-split.png)
- 4-5 첫 설명이 켜진 상태로 보스를 빠르게 격파하면 5-1 본격 청소가 시작된 뒤에도 이전 스테이지의 설명 상자가 잠깐 남는다. [4-5-after-defeat](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/17-4-5-after-defeat.png)

### 캡처

| 번호 | 원본 해상도 | 장면 |
| --- | --- | --- |
| 2 | 1080×2340 | [1-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/02-1-5-robot-above.png) |
| 3 | 1080×2340 | [1-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/03-1-5-robot-below.png) |
| 4 | 1080×2340 | [1-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/04-1-5-robot-left.png) |
| 5 | 1080×2340 | [1-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/05-1-5-robot-right.png) |
| 6 | 1080×2340 | [2-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/06-2-5-robot-above.png) |
| 7 | 1080×2340 | [2-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/07-2-5-robot-below.png) |
| 8 | 1080×2340 | [2-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/08-2-5-robot-left.png) |
| 9 | 1080×2340 | [2-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/09-2-5-robot-right.png) |
| 10 | 1080×2340 | [3-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/10-3-5-robot-above.png) |
| 11 | 1080×2340 | [3-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/11-3-5-robot-below.png) |
| 12 | 1080×2340 | [3-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/12-3-5-robot-left.png) |
| 13 | 1080×2340 | [3-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/13-3-5-robot-right.png) |
| 14 | 1080×1920 | [4-5-1080x1920](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/14-4-5-1080x1920.png) |
| 15 | 1080×2280 | [4-5-1080x2280](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/15-4-5-1080x2280.png) |
| 16 | 1536×2048 | [4-5-1536x2048](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/16-4-5-1536x2048.png) |
| 17 | 1080×2340 | [4-5-after-defeat](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/17-4-5-after-defeat.png) |
| 18 | 1080×2340 | [4-5-approach](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/18-4-5-approach.png) |
| 19 | 1080×2340 | [4-5-cleaning](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/19-4-5-cleaning.png) |
| 20 | 1080×2340 | [4-5-defeated](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/20-4-5-defeated.png) |
| 21 | 1080×2340 | [4-5-engaged](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/21-4-5-engaged.png) |
| 22 | 1080×2340 | [4-5-first-explanation](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/22-4-5-first-explanation.png) |
| 23 | 1080×2340 | [4-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/23-4-5-robot-above.png) |
| 24 | 1080×2340 | [4-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/24-4-5-robot-below.png) |
| 25 | 1080×2340 | [4-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/25-4-5-robot-left.png) |
| 26 | 1080×2340 | [4-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/26-4-5-robot-right.png) |
| 27 | 1080×2340 | [7-5-bomb-target](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/27-7-5-bomb-target.png) |
| 28 | 1080×2340 | [7-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/28-7-5-fight.png) |
| 29 | 1080×1920 | [9-5-1080x1920](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/29-9-5-1080x1920.png) |
| 30 | 1080×2280 | [9-5-1080x2280](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/30-9-5-1080x2280.png) |
| 31 | 1536×2048 | [9-5-1536x2048](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/31-9-5-1536x2048.png) |
| 32 | 1080×2340 | [9-5-boss-left-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/32-9-5-boss-left-edge.png) |
| 33 | 1080×2340 | [9-5-boss-right-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/33-9-5-boss-right-edge.png) |
| 34 | 1080×2340 | [9-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/34-9-5-robot-above.png) |
| 35 | 1080×2340 | [9-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/35-9-5-robot-below.png) |
| 36 | 1080×2340 | [9-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/36-9-5-robot-left.png) |
| 37 | 1080×2340 | [9-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/37-9-5-robot-right.png) |
| 38 | 1080×2340 | [10-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/38-10-5-robot-above.png) |
| 39 | 1080×2340 | [10-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/39-10-5-robot-below.png) |
| 40 | 1080×2340 | [10-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/40-10-5-robot-left.png) |
| 41 | 1080×2340 | [10-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/41-10-5-robot-right.png) |
| 42 | 1080×2340 | [10-5-split-settled](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/42-10-5-split-settled.png) |
| 43 | 1080×2340 | [10-5-split](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/43-10-5-split.png) |
| 44 | 1080×2340 | [13-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/44-13-5-robot-above.png) |
| 45 | 1080×2340 | [13-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/45-13-5-robot-below.png) |
| 46 | 1080×2340 | [13-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/46-13-5-robot-left.png) |
| 47 | 1080×2340 | [13-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/47-13-5-robot-right.png) |
| 48 | 1080×2340 | [13-5-split-settled](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/48-13-5-split-settled.png) |
| 49 | 1080×2340 | [13-5-split](../../../Reference/2027-01/02/01-02-14-00-boss-framing-release-check/49-13-5-split.png) |
