# 테스트: 시작 화면 배경과 제목 로고 확인

상태: 실행 전

- 대상 Plan: [시작 제목 화면 추가, 2026-12-30 구역](../../../_Task/2026-11/29/11-29-12-48-add-title-splash-screen.md)
- 대상 브랜치: `claude/project-thread-vatw8n`
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 실기기는 이번 범위가 아니다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. `main`에 합치지 않는다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | 브랜치를 받아 Unity에서 연다 | 컴파일 오류와 가져오기 경고가 없다. `CleanupTitleArt` 에셋에 그림 2장이 연결돼 있다 | |
| 2 | EditMode, PlayMode 전체 테스트 | 모두 통과. 새 `TitleArtTests` 포함 | |
| 3 | 계정 창 없이 시작한다. 1080x2340, 1080x2520, 1080x1920, 1536x2048로 찍는다 | 아래 합성 화면과 구도가 같다. 화면이 비는 곳, 색 띠, 로고 잘림이 없고 "화면을 누르면 시작"이 읽힌다 | |
| 4 | 그대로 두기, 화면 누르기 | 그대로 두면 약 2.5초 뒤, 누르면 바로 사라지기 시작한다. 사라지는 동안 로고와 배경이 함께 흐려지고 흰 네모나 분홍색이 보이지 않는다 | |
| 5 | 계정 삭제 뒤 첫 화면(계정 창)과 로그인 확인 중을 찍는다 | 계정 창 글자와 버튼이 읽히고 로고, 로봇과 겹치지 않는다. 버튼을 눌러 진행하면 시작 화면이 사라진다. 상태를 만들 수 없으면 만들 수 없었다고 적는다 | |
| 6 | 외형 세트(황금, 네온, 스텔스)와 오라를 입고 다시 시작한다 | 로봇이 입은 외형으로 가운데에 나오고 오라가 로고와 잔해를 가리지 않는다 | |
| 7 | 오프라인 보상이 있는 저장으로 시작한다 | 시작 화면이 사라진 뒤에만 요약이 열린다. 시작 화면 동안 HUD와 띠가 보이지 않는다 | |
| 8 | `main`과 이 브랜치의 시작 시간(첫 화면까지, 첫 프레임 길이)을 같은 조건에서 3번씩 잰다 | 차이를 숫자로 적는다 | |
| 9 | Memory Profiler나 Profiler로 시작 화면 중과 사라진 뒤를 비교한다 | 시작 화면 중에 `BG_Title_01`, `Logo_Title_01`이 약 11MB 있고, 사라진 뒤에는 없다 | |

## 합성 화면 (Unity 화면이 아님)

![01-composite-before-after](../../../Reference/2026-12/30/12-30-16-50-title-art-screen-check/01-composite-before-after.png)
![02-composite-aspect-ratios](../../../Reference/2026-12/30/12-30-16-50-title-art-screen-check/02-composite-aspect-ratios.png)
![03-composite-account-panel](../../../Reference/2026-12/30/12-30-16-50-title-art-screen-check/03-composite-account-panel.png)
![04-composite-costumes-and-auras](../../../Reference/2026-12/30/12-30-16-50-title-art-screen-check/04-composite-costumes-and-auras.png)

## 실행 기록

(실행한 뒤 적는다)
