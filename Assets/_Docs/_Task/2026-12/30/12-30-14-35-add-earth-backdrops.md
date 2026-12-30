# 1~3챕터 지구 배경 추가

상태: 그림과 연결 코드를 확인용 브랜치에 올림. Unity 확인 전 (2026-12-30)

- 목표: 별만 있던 "지구 주변" 1~3챕터에 지구를 보여 준다. 스테이지가 지날수록 지구가 멀어지고 3챕터 끝에서 달이 보여 4챕터로 이어진다.
- 브랜치: `claude/project-thread-5a8i8x` (`main` `2b7c1ca`에서 시작). 사용자가 Unity 화면을 본 뒤 말하기 전에는 `main`에 합치지 않는다.
- 범위: 배경 그림과 그 연결만. 저장 형식, 잔해 배치, 보스, 보상, HUD 글자, 4챕터 이후는 바꾸지 않는다.

## 그림과 값

| 챕터 | 그림 | 내용 | 크기 (1 → 5번째) |
| --- | --- | --- | --- |
| 1 | `BG_Earth_Day_01` | 지구 바로 위의 낮. 한반도와 동아시아 | 1.6 → 1.2 |
| 2 | `BG_Earth_Night_01` | 지구의 밤쪽. 도시 불빛, 오로라, 해돋이 | 1.5 → 1.18 |
| 3 | `BG_Earth_Orbit_01` | 둥근 지구 전체와 작은 달 | 1.5 → 0.66 |

- 해안선은 Natural Earth(퍼블릭 도메인) 지도로 그렸다.
- 하늘은 투명하고, 빛무리는 어두운 색을 진하게 깔았다(Linear 색 섞기 띠 방지, `12-29-17-59-new-art-screen-check.md`).

## 연결

- 값은 `Assets/Resources/CleanupHome`의 에셋 3개에 있다. `CleanupChapter` 형식을 그대로 쓰지만 배경 값만 읽는다.
- `CleanupChapter.BackdropFor`가 스테이지에 보일 배경을 고른다. 챕터 데이터가 있으면 그것을, 1~3챕터면 `CleanupHome`을 쓴다.
- `CleanupPrototype`의 `backdrop.Show` 두 곳이 이 함수를 부른다.
- **`CleanupChapters` 폴더에 1~3챕터를 넣지 않는다.** 넣으면 저장에 배치 버전 1이 적혀 그 파일이 없는 예전 앱이 저장을 잘못된 것으로 보고, HUD 글자도 바뀐다.
- `claude/heliopause`와 합칠 때는 `CleanupPrototype.Ending.cs`의 `backdrop.Show(Battle.Info.Definition)`도 같은 함수로 바꾼다.

## 검증

- [x] 바뀐 C# 파일 4개 문법 검사(컴파일은 아님)
- [x] 에셋이 가리키는 스크립트와 그림 GUID가 실제 파일과 맞고, 새 GUID가 저장소에서 겹치지 않음
- [x] 게임의 배치 규칙과 Linear 색 섞기를 옮긴 합성 화면으로 15개 스테이지 확인
- [ ] Unity 컴파일, EditMode·PlayMode 테스트(새 테스트 `EarthBackdropTests`)
- [ ] Unity 화면, 기존 저장, 메모리: [테스트 문서](../../../Test/2026-12/30/12-30-14-35-earth-backdrops-screen-check.md)
