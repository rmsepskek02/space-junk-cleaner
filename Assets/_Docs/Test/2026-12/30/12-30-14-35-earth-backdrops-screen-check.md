# 테스트: 1~3챕터 지구 배경 화면 확인

상태: 실행 전

- 대상 Plan: [1~3챕터 지구 배경 추가](../../../_Task/2026-12/30/12-30-14-35-add-earth-backdrops.md)
- 대상 브랜치: `claude/project-thread-5a8i8x`
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 실기기는 이번 범위가 아니다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. `main`에 합치지 않는다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | 브랜치를 받아 Unity에서 연다 | 컴파일 오류와 가져오기 경고가 없다. `CleanupHome` 에셋 3개에 그림이 연결돼 있다 | |
| 2 | EditMode, PlayMode 전체 테스트 | 모두 통과. 새 `EarthBackdropTests` 포함 | |
| 3 | 1-1~3-5 15개 스테이지를 찍는다 | 아래 합성 화면과 구도가 같다. 화면 아래나 옆이 비지 않고 띠, 점무늬, 가장자리 점선이 없다 | |
| 4 | 같은 화면에서 잔해, 로봇, 보스, "+4" 글자를 본다 | 모두 또렷하다. 2챕터 도시 불빛 위의 주황 잔해와 3챕터 구름 위의 회색 잔해를 특히 본다 | |
| 5 | 스테이지와 챕터를 넘긴다(1-5 → 2-1, 2-5 → 3-1, 3-5 → 4-1), 기지 귀환으로 1챕터에 돌아온다 | 배경이 바로 바뀌고 이전 배경이 남지 않는다. 4-1은 지금과 같다 | |
| 6 | `main`에서 1~3챕터 중간에 저장한 파일을 이 브랜치에서 연다. 반대로 이 브랜치의 저장을 `main`에서 연다 | 둘 다 진행, 남은 잔해, 로봇 위치가 그대로 이어진다. 저장의 배치 버전은 0이다 | |
| 7 | `main`과 이 브랜치의 1-1 메모리를 비교한다 | 배경 텍스처 3장만큼(계산상 약 12MB) 늘고 계속 늘지 않는다 | |

## 합성 화면 (Unity 화면이 아님)

![01-composite-before-after](../../../Reference/2026-12/30/12-30-14-35-earth-backdrops-screen-check/01-composite-before-after.png)
![02-composite-chapter-1](../../../Reference/2026-12/30/12-30-14-35-earth-backdrops-screen-check/02-composite-chapter-1.png)
![03-composite-chapter-2](../../../Reference/2026-12/30/12-30-14-35-earth-backdrops-screen-check/03-composite-chapter-2.png)
![04-composite-chapter-3](../../../Reference/2026-12/30/12-30-14-35-earth-backdrops-screen-check/04-composite-chapter-3.png)

## 실행 기록

(실행한 뒤 적는다)
