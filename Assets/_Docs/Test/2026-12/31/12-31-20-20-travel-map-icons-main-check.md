# 테스트: 여행 지도 아이콘 (추가 업데이트, 25챕터)

상태: 실행 완료

- 대상 Plan: [여행 지도 아이콘, 2026-12-31 구역](../../../_Task/2026-12/14/12-14-12-26-implement-remaining-destination-chapters.md)
- 대상 브랜치: `claude/travel-map-main` (`main` 322f610에서 시작)
- 환경: Unity Editor PlayMode, 1080x2340 캡처. 실기기는 이번 범위가 아니다.
- 규칙: 문제를 찾아도 고치지 않고 캡처와 함께 먼저 알린다. `release`와 `main`에 합치지 않는다. 기존 저장은 시작 전에 복사해 두고 끝나면 되돌린다.

| 번호 | 절차 | 기대 결과 | 결과 |
| --- | --- | --- | --- |
| 1 | 브랜치를 받아 Unity에서 연다 | 컴파일 오류와 가져오기 경고가 없다. `TravelMapArt.asset`에 아이콘 25개와 테 1개가 연결돼 있다 | 부분 확인. 컴파일 오류 0건. 빈 폴더 .meta 재생성 경고 및 기존 컴파일 경고가 있었다. 아이콘 연결 테스트 통과. |
| 2 | EditMode, PlayMode 전체 테스트 | 모두 통과. 새 `TravelMapArtTests` 1개와 기존 `TravelMapPlayTests` 포함 | 통과. EditMode 777건, PlayMode 53건. 실패 0건. EditMode 37건 건너뜀. 지도 아트 1건, 지도 PlayMode 4건 모두 통과. |
| 3 | 25-5를 아직 깨지 않은 저장에서 QA로 25-5에 가서 보스를 이긴다. 끝 장면을 기다린다 | 끝 장면 뒤 여행 지도가 한 번 열린다. "태양계 밖" 쪽이 먼저 보이고, 장소 8곳과 맨 아래 태양계 줄에 아이콘이 있다. 에리다누스자리 엡실론에 금색 테가 있고 긴 이름과 겹치지 않는다 | 통과. 25-5 첫 격파와 엔딩 뒤 태양계 밖이 먼저 열렸다. 장소 8곳과 태양계 줄, 엡실론 금색 테와 이름 표시를 확인했다. |
| 4 | "태양계"를 눌렀다가 "태양계 밖"으로 돌아온다 | 태양계 쪽에 지구 주변부터 오르트 구름까지 15곳의 아이콘이 있다. 오갈 때 다른 쪽 아이콘이 남지 않는다. 카이퍼대는 이 지도에 나오지 않는다 | 통과. 태양계 탭에서 15곳이 보였고 태양계 밖 아이콘은 남지 않았다. 카이퍼대는 포함되지 않았다. |
| 5 | 1080x1920, 720x1280, 1536x2048에서 두 쪽을 모두 연다 | 줄이 15개라 창이 가장 길다. 창이 화면 안에 다 들어오고 탭, 안내 글, "순찰 시작"과 겹치지 않는다 | 통과. 요청한 3개 해상도에서 두 탭의 모든 장소, 안내 글과 버튼이 화면 안에 들어왔다. |
| 6 | 지도를 연 채 잠시 기다렸다가 "순찰 시작"을 누른다 | 뒤에서 자동 청소가 이어진다. 누르면 닫히고 순찰 1 · 달이 시작되며 지도가 다시 열리지 않는다 | 통과. 순찰 시작으로 닫혔고 순찰 1 · 달. 전체 PlayMode에서 다시 열리지 않는 것까지 확인했다. |

지도는 저장마다 한 번만 열린다. 3번부터는 마지막 보스를 깨기 직전의 저장을 복사해 두고 다시 쓴다.

## 합성 화면 (Unity 화면이 아님)

![01-composite-25-chapters](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/01-composite-25-chapters.png)

## 실행 기록

- Unity 6000.3.10f1, Android 타깃. 기준 bb0cf8b. 최종 보스 직전 임시 저장을 로컬에 보존했다. 지도는 실제 첫 격파로 열었고 캡처는 해상도별 Editor 렌더 타깃이다.
- [map-25-default-1080x1920](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-default-1080x1920.png)
- [map-25-default-1080x2340](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-default-1080x2340.png)
- [map-25-default-1536x2048](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-default-1536x2048.png)
- [map-25-default-720x1280](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-default-720x1280.png)
- [map-25-solar-1080x1920](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-solar-1080x1920.png)
- [map-25-solar-1080x2340](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-solar-1080x2340.png)
- [map-25-solar-1536x2048](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-solar-1536x2048.png)
- [map-25-solar-720x1280](../../../Reference/2026-12/31/12-31-20-20-travel-map-icons-main-check/map-25-solar-720x1280.png)
