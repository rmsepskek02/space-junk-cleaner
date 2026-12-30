# 테스트: 여행 지도 아이콘 화면 확인

상태: 실행 전

- 대상 Plan: [여행 지도 아이콘, 2026-12-30 구역](../../../_Task/2026-12/14/12-14-12-26-implement-remaining-destination-chapters.md)
- 대상 브랜치: `claude/project-thread-rm00u2`. 상점 그림(`claude/project-thread-8c94tr`) 위에 이어서 만들었으므로 [상점 상품 그림 확인](12-30-17-25-shop-product-art-check.md)도 이 브랜치에서 함께 한다
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 실기기는 이번 범위가 아니다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. `main`에 합치지 않는다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | 브랜치를 받아 Unity에서 연다 | 컴파일 오류와 가져오기 경고가 없다. `TravelMapArt.asset`에 아이콘 25개와 테 1개가 연결돼 있다 | |
| 2 | EditMode, PlayMode 전체 테스트 | 모두 통과. 새 `TravelMapArtTests` 1개와 기존 `TravelMapPlayTests` 포함 | |
| 3 | 13-5를 아직 깨지 않은 저장에서 QA로 13-5에 가서 보스를 이긴다 | 배너 뒤 여행 지도가 한 번 열린다. 합성 화면처럼 장소 11곳과 카이퍼대에 아이콘이 있고, 해왕성에는 금색 테가 있고, 카이퍼대는 어둡다. 아이콘과 글자가 겹치지 않는다 | |
| 4 | 1080x1920, 720x1280, 1536x2048에서도 지도를 연다 | 창이 화면 안에 다 들어온다 | |
| 5 | 지도를 연 채 잠시 기다렸다가 "순찰 시작"을 누른다 | 뒤에서 자동 청소가 이어진다. 누르면 닫히고 순찰 1 · 달이 시작되며 지도가 다시 열리지 않는다 | |

지도는 저장마다 한 번만 열린다. 3~5번은 13-5를 깨기 직전의 저장을 복사해 두고 다시 쓴다.

## 합성 화면 (Unity 화면이 아님)

![01-composite-before-after](../../../Reference/2026-12/30/12-30-17-28-travel-map-icons-check/01-composite-before-after.png)
![02-composite-aspect-ratios](../../../Reference/2026-12/30/12-30-17-28-travel-map-icons-check/02-composite-aspect-ratios.png)
![03-pictures](../../../Reference/2026-12/30/12-30-17-28-travel-map-icons-check/03-pictures.png)

## 실행 기록

(실행한 뒤 적는다)
