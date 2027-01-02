# 테스트: 보스 화면 잘림과 안내 띠 확인 (main)

상태: 실행 완료 (정착 구도 확인, 전투 안내 겹침 발견)

- 대상 Plan: [보스 종류, 2027-01-02 구역](../../../_Task/2026-11/29/11-29-02-03-add-boss-variety.md), [보스 도전, 2027-01-02 구역](../../../_Task/2026-12/26/12-26-18-36-add-boss-challenge.md)
- 대상 브랜치: `claude/boss-framing-main` (`main`에서 갈라짐)
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 다른 화면비는 마지막 항목에서 본다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. `main`에 합치지 않는다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다. 보스가 금방 쓰러지면 테스트 저장에서만 공격력을 낮춘다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | 브랜치를 받아 Unity에서 연다 | 컴파일 오류가 없다 | 통과. Windows Unity 6000.3.10f1에서 Android 대상으로 컴파일 오류 0건. |
| 2 | EditMode, PlayMode 전체 테스트 | 모두 통과. 새 `CameraFramingTests`, `BossPatternPlayTests.BossStaysInViewDuringTheFight`, `NoticeRuleTests`의 띠 높이, `HudWindowPlayTests`의 띠 위치 포함 | 통과. EditMode 799개, PlayMode 59개 통과. 실패 0건, EditMode Explicit 37개 제외. CameraFramingTests 11개, NoticeRuleTests 25개, BossPatternPlayTests 28개(보스 구도 6개 포함), HudWindowPlayTests 1개 통과. |
| 3 | 5-2 저장에서 보스 도전을 시작해 "보스 도전!" 띠가 떠 있을 때 찍는다. 부스터를 켜고 한 번 더 찍는다 | 띠가 도전 버튼과 부스터 표시 아래에 있고 가리지 않는다. 띠가 체력 바나 하단 패널도 가리지 않는다 | 통과. 5-2에서 시작한 어려움 도전에서 ‘보스 도전! 60초 · 파편 주의’ 띠가 버튼과 체력 바 아래, 하단 패널 위에 나타났다. 부스터 9:57 표시가 켜진 경우에도 겹치지 않았다. [5-2-challenge-banner](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/03-5-2-challenge-banner.png) · [5-2-challenge-banner-booster](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/02-5-2-challenge-banner-booster.png) |
| 4 | 처음 만나는 보스에서 설명 상자가 함께 뜰 때 찍는다 | 설명이 띠 바로 아래에 붙고 버튼을 가리지 않는다 | 통과. 4-5 첫 만남에서 암석 장벽 설명이 시작 띠 바로 아래에 붙고 오른쪽 버튼을 가리지 않았다. [4-5-first-explanation](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/12-4-5-first-explanation.png) |
| 5 | 4-5, 9-5, 14-5, 18-5, 19-5에서 로봇이 보스 왼쪽, 오른쪽, 위, 아래에 설 때를 찍는다 | 보스 몸 전체가 체력 바와 하단 패널 사이, 화면 좌우 안에 있다. 로봇도 모두 보인다 | 부분 확인. 4-5, 9-5, 14-5, 18-5, 19-5에서 로봇을 왼쪽·오른쪽·위·아래에 둔 총 20컷은 설명 종료 뒤 모두 화면 안에 들어왔다. 첫 설명이 떠 있을 때는 4-5 등에서 보스 몸 일부가 가려졌다. [4-5-explanation-over-boss](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/11-4-5-explanation-over-boss.png) · [4-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/13-4-5-robot-above.png) |
| 6 | 20-5, 21-5, 22-5, 23-5, 25-5를 전투 중에 찍는다 | 예전처럼 보스와 로봇이 함께 보이고 잘리지 않는다 | 통과. 20-5, 21-5, 22-5, 23-5, 25-5의 전투 중 보스와 로봇이 모두 보였다. [20-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/44-20-5-fight.png) · [21-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/45-21-5-fight.png) · [22-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/46-22-5-fight.png) · [23-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/47-23-5-fight.png) · [25-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/49-25-5-fight.png) |
| 7 | 15-5, 16-5, 17-5, 24-5를 본다 | f20582f에서 확인한 구도와 같다 | 부분 확인. f20582f 검증 기록과 비교해 15-5 접속기와 두 몸체, 16-5 공명 고리, 17-5 얼음 껍질 외곽, 24-5 꽃잎과 본체에 화면 가장자리 잘림은 없었다. 17-5의 얼음 껍질 안내띠는 보스 중앙에 잠깐 겹쳤다. [15-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/33-15-5-fight.png) · [16-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/34-16-5-fight.png) · [17-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/35-17-5-fight.png) · [24-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/48-24-5-fight.png) |
| 8 | 7-5에서 로봇이 먼 폭탄을 치우러 갈 때를 찍는다 | 화면이 잠깐 멀어져 보스와 로봇이 함께 보인다. 배경에 빈 곳이 없다 | 부분 확인. 7-5에서 로봇이 폭탄을 공격할 때 로봇과 화물선 본체가 함께 보였고 배경 빈 곳은 없었다. 재촬영에서는 카메라 반높이가 6.46으로 유지돼 추가 줌아웃을 재현하지 못했다. [7-5-bomb-target](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/18-7-5-bomb-target.png) · [7-5-bomb-distant](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/17-7-5-bomb-distant.png) |
| 9 | 9-5에서 보스가 좌우 끝까지 움직이는 것을 지켜본다 | 카메라가 끊기거나 떨리지 않는다 | 통과. 9-5 보스가 실제로 맵 x=2와 x=14에 닿았을 때 두 피사체가 모두 보였다. 정상 속도 1,279프레임에서 카메라 추적 중 장면 전환이나 큰 위치 점프가 없었고 프레임 간 최대 이동은 0.25칸이었다. [9-5-boss-left-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/23-9-5-boss-left-edge.png) · [9-5-boss-right-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/24-9-5-boss-right-edge.png) |
| 10 | 청소 중, 보스로 날아가는 중, 격파한 뒤를 지켜본다 | 청소와 비행은 예전과 같다. 로봇이 닿을 때와 격파 뒤에 화면이 튀지 않고 부드럽게 바뀐다 | 부분 확인. 4-5의 마지막 잔해 청소, 접근, 격파, 5-1 재개를 확인했다. 접근 중에는 로봇을 따라가고 정착 뒤 보스를 함께 담았다. 격파 전후 프레임과 정지 화면을 확인했으며, 빠른 격파 뒤 암석 장벽 설명이 5-1에 잠시 남았다. [4-5-approach](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/08-4-5-approach.png) · [4-5-engaged](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/10-4-5-engaged.png) · [4-5-defeated](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/09-4-5-defeated.png) · [4-5-after-defeat](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/07-4-5-after-defeat.png) |
| 11 | 1080x2280, 1080x1920, 1536x2048에서 4-5와 9-5를 한 번씩 본다 | 잘리지 않는다. 9:16과 태블릿은 조금 멀리서 보인다 | 부분 확인. 4-5·9-5 모두 1080×2280, 1080×1920, 1536×2048에서 보스와 로봇이 잘리지 않았다. 태블릿에서는 가로 여백이 늘었다. 1080×1920에서는 1080×2280 대비 보스의 화면 너비 비율이 같아 더 멀어 보이는 차이는 확인하지 못했다. 화면비별 6장은 아래에 첨부했다. |

## 계산으로 그린 화면 (Unity 화면이 아님)

1080x2340에서 카메라 계산식으로 보스와 로봇의 자리를 그렸다.

![01-calculated-before-after](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/01-calculated-before-after.png)

## 실행 기록

- 2027-01-02 KST. 기준 claude/boss-framing-main 797210b. Unity 6000.3.10f1, Windows Editor PlayMode, Android 대상.
- 테스트 저장에 스테이지와 공격력을 설정했다. 네 방향은 로봇 위치를 놓은 뒤 게임의 카메라를 사용해 찍었다. 보스 이동과 폭탄 정리는 실시간 전투 상태에서 관찰했다. 원본 1080×2340 및 추가 화면비 PNG와 XML·카메라 로그는 로컬 QA 폴더에 보관하고, 저장소에는 절반 크기 PNG를 첨부했다.
- 기존 작업은 로컬 백업 커밋 3869693에 보관했다. PlayMode와 재촬영 종료 후 진행 저장과 .bak가 작업 전 백업과 일치함을 확인했다.
- 캡처 전용 PlayMode 테스트는 재촬영 17개가 통과했다. 첫 시도에서 타이틀이 걸린 도전 화면은 제외하고 스플래시가 실제로 숨은 뒤 다시 찍었다.

### 발견 사항

- 첫 보스 설명 상자가 떠 있는 동안 4-5 보스 본체가 일부 가려진다. 설명이 사라지면 같은 배치에서 보스와 로봇이 모두 보인다. [4-5-explanation-over-boss](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/11-4-5-explanation-over-boss.png) · [4-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/13-4-5-robot-above.png)
- 17-5 전투 중 ‘얼음 껍질!’ 띠가 본체 가운데에 겹친다. 껍질 외곽과 체력 바는 화면에 남는다. [17-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/35-17-5-fight.png)
- 4-5 첫 설명이 켜진 상태로 보스를 빠르게 격파한 테스트에서는 5-1 청소가 시작된 뒤에도 이전 스테이지의 설명 상자가 잠시 남았다. [4-5-after-defeat](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/07-4-5-after-defeat.png)

### 캡처

| 번호 | 원본 해상도 | 장면 |
| --- | --- | --- |
| 2 | 1080×2340 | [5-2-challenge-banner-booster](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/02-5-2-challenge-banner-booster.png) |
| 3 | 1080×2340 | [5-2-challenge-banner](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/03-5-2-challenge-banner.png) |
| 4 | 1080×1920 | [4-5-1080x1920](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/04-4-5-1080x1920.png) |
| 5 | 1080×2280 | [4-5-1080x2280](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/05-4-5-1080x2280.png) |
| 6 | 1536×2048 | [4-5-1536x2048](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/06-4-5-1536x2048.png) |
| 7 | 1080×2340 | [4-5-after-defeat](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/07-4-5-after-defeat.png) |
| 8 | 1080×2340 | [4-5-approach](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/08-4-5-approach.png) |
| 9 | 1080×2340 | [4-5-defeated](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/09-4-5-defeated.png) |
| 10 | 1080×2340 | [4-5-engaged](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/10-4-5-engaged.png) |
| 11 | 1080×2340 | [4-5-explanation-over-boss](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/11-4-5-explanation-over-boss.png) |
| 12 | 1080×2340 | [4-5-first-explanation](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/12-4-5-first-explanation.png) |
| 13 | 1080×2340 | [4-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/13-4-5-robot-above.png) |
| 14 | 1080×2340 | [4-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/14-4-5-robot-below.png) |
| 15 | 1080×2340 | [4-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/15-4-5-robot-left.png) |
| 16 | 1080×2340 | [4-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/16-4-5-robot-right.png) |
| 17 | 1080×2340 | [7-5-bomb-distant](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/17-7-5-bomb-distant.png) |
| 18 | 1080×2340 | [7-5-bomb-target](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/18-7-5-bomb-target.png) |
| 19 | 1080×2340 | [7-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/19-7-5-fight.png) |
| 20 | 1080×1920 | [9-5-1080x1920](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/20-9-5-1080x1920.png) |
| 21 | 1080×2280 | [9-5-1080x2280](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/21-9-5-1080x2280.png) |
| 22 | 1536×2048 | [9-5-1536x2048](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/22-9-5-1536x2048.png) |
| 23 | 1080×2340 | [9-5-boss-left-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/23-9-5-boss-left-edge.png) |
| 24 | 1080×2340 | [9-5-boss-right-edge](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/24-9-5-boss-right-edge.png) |
| 25 | 1080×2340 | [9-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/25-9-5-robot-above.png) |
| 26 | 1080×2340 | [9-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/26-9-5-robot-below.png) |
| 27 | 1080×2340 | [9-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/27-9-5-robot-left.png) |
| 28 | 1080×2340 | [9-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/28-9-5-robot-right.png) |
| 29 | 1080×2340 | [14-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/29-14-5-robot-above.png) |
| 30 | 1080×2340 | [14-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/30-14-5-robot-below.png) |
| 31 | 1080×2340 | [14-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/31-14-5-robot-left.png) |
| 32 | 1080×2340 | [14-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/32-14-5-robot-right.png) |
| 33 | 1080×2340 | [15-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/33-15-5-fight.png) |
| 34 | 1080×2340 | [16-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/34-16-5-fight.png) |
| 35 | 1080×2340 | [17-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/35-17-5-fight.png) |
| 36 | 1080×2340 | [18-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/36-18-5-robot-above.png) |
| 37 | 1080×2340 | [18-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/37-18-5-robot-below.png) |
| 38 | 1080×2340 | [18-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/38-18-5-robot-left.png) |
| 39 | 1080×2340 | [18-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/39-18-5-robot-right.png) |
| 40 | 1080×2340 | [19-5-robot-above](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/40-19-5-robot-above.png) |
| 41 | 1080×2340 | [19-5-robot-below](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/41-19-5-robot-below.png) |
| 42 | 1080×2340 | [19-5-robot-left](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/42-19-5-robot-left.png) |
| 43 | 1080×2340 | [19-5-robot-right](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/43-19-5-robot-right.png) |
| 44 | 1080×2340 | [20-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/44-20-5-fight.png) |
| 45 | 1080×2340 | [21-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/45-21-5-fight.png) |
| 46 | 1080×2340 | [22-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/46-22-5-fight.png) |
| 47 | 1080×2340 | [23-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/47-23-5-fight.png) |
| 48 | 1080×2340 | [24-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/48-24-5-fight.png) |
| 49 | 1080×2340 | [25-5-fight](../../../Reference/2027-01/02/01-02-14-00-boss-framing-main-check/49-25-5-fight.png) |
