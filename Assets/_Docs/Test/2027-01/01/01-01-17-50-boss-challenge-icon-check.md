# 테스트: 보스 도전 버튼 아이콘 확인

상태: 실행 완료 (화면 겹침 1건 발견)

- 대상 Plan: [보스 도전, 2027-01-01 구역](../../../_Task/2026-12/26/12-26-18-36-add-boss-challenge.md)
- 대상 브랜치: `main`. 이 문서를 더한 커밋(feat: 보스 도전 버튼을 아이콘으로 표시)부터다. `release`에는 이 버튼이 없다.
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 실기기는 다음 기기 점검 때 함께 본다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | `main`을 받아 Unity에서 연다 | 컴파일 오류와 가져오기 경고가 없다. `UiArt.asset`의 Icon Challenge에 `Icon_Challenge_01`이 연결돼 있다 | 부분 확인. 컴파일 오류 0건. Icon Challenge에 Icon_Challenge_01 연결 확인. 첫 가져오기에서 폴더 .meta 경고와 셰이더 경고가 있었다. [로그 캡처](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/10-import-warnings.png) |
| 2 | EditMode, PlayMode 전체 테스트. `BossChallengePlayTests`, `HudWindowPlayTests`를 특히 본다 | 모두 통과 | 통과. EditMode 784 통과, 0 실패, Explicit 37 제외. PlayMode 53 통과, 0 실패. BossChallengePlayTests 2개와 HudWindowPlayTests 1개 모두 통과. |
| 3 | 첫 보스를 이긴 저장으로 시작해 오른쪽 메뉴를 찍는다(오늘 보상 3번 남음) | 상점 아래에 빨간 보스 얼굴이 보이고 글자는 없다. 오른쪽 위 금색 점에 3이 보인다. 점이 상점 버튼을 가리지 않는다 | 통과. 상점 아래에 글자 없는 빨간 보스 얼굴과 숫자 3이 있는 금색 점이 보였다. 상점 버튼과 겹치지 않았다. [캡처](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/02-rewards-three.png) |
| 4 | 도전을 시작해 싸우는 동안 찍는다 | 버튼 바탕이 민트색이 되고 아이콘이 또렷하다 | 부분 확인. 도전 중 바탕이 민트색으로 바뀌었다. 시작 안내띠가 버튼 아래를 잠깐 가렸고, 안내띠가 사라진 뒤에는 아이콘 전체가 보였다. [안내띠 표시](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/03-challenge-active.png) · [안내띠 종료](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/11-active-after-banner.png) |
| 5 | 도전을 그만두거나 진다 | 버튼 바탕이 원래 남색으로 돌아오고 금색 점은 3 그대로다 | 통과. 도전 그만두기 후 5-2로 복귀했다. 버튼 바탕은 남색, 금색 점 숫자는 3이었다. [캡처](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/12-quit-after-banner.png) |
| 6 | 세 번 이긴다 | 이길 때마다 3, 2, 1로 줄고 세 번째 뒤에는 점이 사라진다 | 통과. 어려움 도전 3승에서 3 → 2 → 1로 줄었고, 세 번째 승리 직후에는 숫자와 금색 점이 사라졌다. [2회 남음](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/05-rewards-two.png) · [1회 남음](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/06-rewards-one.png) · [소진](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/07-rewards-exhausted.png) |
| 7 | 첫 보스를 이기기 전 저장으로 연다 | 버튼과 금색 점이 모두 보이지 않는다 | 통과. 1-1에서 상점 아래에 보스 버튼과 금색 점이 없었다. [캡처](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/09-before-first-boss.png) |
| 8 | 출격 부스터를 켠다 | 남은 시간 표시가 보스 도전 버튼 아래에 있고 겹치지 않는다 | 통과. 부스터 9:54 표시가 보스 도전 버튼 바로 아래에 별도 영역으로 표시됐다. [캡처](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/13-booster-after-banner.png) |

## 합성 화면 (Unity 화면이 아님)

![01-composite-button-states](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/01-composite-button-states.png)

## 실행 기록

- 2027-01-01 KST. Unity 6000.3.10f1, Android 대상, Windows Editor PlayMode. 기준 main e92b253. 기존에 열린 Editor와 충돌하지 않도록 분리한 작업본에서 실행했다.
- 버튼 캡처는 실제 게임 카메라와 UI를 1080×2340 RenderTexture에 렌더링해 저장했다. 첫 보스 처치 후 5-2 상태와 처치 전 1-1을 테스트 저장으로 열었다. 승리 검증에서는 전투 시간을 줄이려고 보스 체력을 낮추고 게임의 공격으로 마무리했다.
- 기존 로컬 변경은 백업 브랜치에 커밋했다. 테스트 종료 뒤 기존 진행 저장과 .bak가 모두 사전 백업과 바이트 단위로 같은지 SHA-256으로 확인했다.
- 첫 열기에서 Assets/_Docs/_Logs, Google Play Games 아래 폴더의 .meta 재생성 경고가 있었다. 셰이더 지원 경고와 플러그인의 obsolete API 경고도 출력됐다. EditMode 및 PlayMode 실행은 완료됐다.
- 화면 캡처 테스트와 안내띠 종료 후 재촬영 테스트는 각각 1개씩 통과했다.

### 발견 사항

보스 도전을 시작하면 ‘보스 도전! 60초 · 암석 장벽 주의’ 안내띠가 오른쪽 도전 버튼 아래 일부를 덮는다. 시작 직후 도전을 그만두면 5-2로 돌아온 뒤에도 같은 띠가 잠깐 남아 버튼 일부를 덮는다. 안내띠가 사라진 뒤에는 전투 중 민트색 바탕과 복귀 후 남색 바탕이 각각 정상 표시됐다. 재현 화면은 03, 04번이며 비교 화면은 11, 12번이다.

[도전 직후 취소 캡처](../../../Reference/2027-01/01/01-01-17-50-boss-challenge-icon-check/04-quit-rewards-three.png)
