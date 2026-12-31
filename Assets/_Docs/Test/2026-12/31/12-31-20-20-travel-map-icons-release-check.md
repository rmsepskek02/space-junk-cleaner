# 테스트: 여행 지도 아이콘 (첫 출시, 13챕터)

상태: 실행 완료

- 대상 Plan: [여행 지도 아이콘, 2026-12-31 구역](../../../_Task/2026-12/14/12-14-12-26-implement-remaining-destination-chapters.md)
- 대상 브랜치: `claude/travel-map-release` (`release` 9388155에서 시작)
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 실기기는 이번 범위가 아니다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. `release`와 `main`에 합치지 않는다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | 브랜치를 받아 Unity에서 연다 | 컴파일 오류와 가져오기 경고가 없다. `TravelMapArt.asset`에 아이콘 25개와 테 1개가 연결돼 있다 | 부분 확인. 컴파일 오류 0건. 빈 폴더 .meta 재생성 경고 및 기존 컴파일 경고가 있었다. 아이콘 연결 테스트 통과. |
| 2 | EditMode, PlayMode 전체 테스트 | 모두 통과. 새 `TravelMapArtTests` 1개와 기존 `TravelMapPlayTests` 포함 | 통과. EditMode 526건, PlayMode 33건. 실패 0건. EditMode 35건 건너뜀. 지도 아트 1건, 지도 PlayMode 3건 모두 통과. |
| 3 | 13-5를 아직 깨지 않은 저장에서 QA로 13-5에 가서 보스를 이긴다 | 배너 뒤 여행 지도가 한 번 열린다. 합성 화면처럼 장소 11곳과 카이퍼대에 아이콘이 있고, 해왕성에는 금색 테가 있고, 카이퍼대는 어둡다. 아이콘과 글자가 겹치지 않는다 | 통과. 13-5 첫 격파 뒤 11곳과 카이퍼대 아이콘이 표시됐다. 해왕성 금색 테와 회색 카이퍼대 확인. |
| 4 | 1080x1920, 720x1280, 1536x2048에서도 지도를 연다 | 창이 화면 안에 다 들어온다 | 통과. 요청한 3개 해상도에서 제목, 모든 장소, 아래 문구와 버튼이 화면에 들어왔다. |
| 5 | 지도를 연 채 잠시 기다렸다가 "순찰 시작"을 누른다 | 뒤에서 자동 청소가 이어진다. 누르면 닫히고 순찰 1 · 달이 시작되며 지도가 다시 열리지 않는다 | 통과. 순찰 시작으로 닫혔고 순찰 1 · 달. 전체 PlayMode에서 다시 열리지 않는 것까지 확인했다. |

지도는 저장마다 한 번만 열린다. 3번부터는 마지막 보스를 깨기 직전의 저장을 복사해 두고 다시 쓴다.

## 합성 화면 (Unity 화면이 아님)

![01-composite-before-after](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-release-check/01-composite-before-after.png)
![02-composite-aspect-ratios](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-release-check/02-composite-aspect-ratios.png)
![03-pictures](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-release-check/03-pictures.png)

## 실행 기록

- Unity 6000.3.10f1, Android 타깃. 기준 e823e95. 최종 보스 직전 임시 저장을 로컬에 보존했다. 지도는 실제 첫 격파로 열었고 캡처는 해상도별 Editor 렌더 타깃이다. 원본 모듈과 release 브랜치는 수정하지 않았다.
- [1080x2340](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-release-check/map-13-default-1080x2340.png)
- [1080x1920](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-release-check/map-13-default-1080x1920.png)
- [720x1280](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-release-check/map-13-default-720x1280.png)
- [1536x2048](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-release-check/map-13-default-1536x2048.png)
