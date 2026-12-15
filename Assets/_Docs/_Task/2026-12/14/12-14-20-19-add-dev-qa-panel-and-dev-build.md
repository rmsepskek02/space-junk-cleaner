# 개발 빌드 QA 패널과 개발용 APK 빌드

- 작성. 2026-12-14 20:19 KST
- 담당. Claude Code(클라우드). 실기기 QA는 사용자 PC의 Remote Control Claude가 한다.

## 사용자 결정 (12-14)

- 개발 빌드에만 QA 패널을 둔다. 출시 빌드에는 열리는 길이 없다.
- 여는 법. 상단 HUD 스테이지 글자를 2초 길게 누른다(화면에 버튼을 더하지 않는다).
- 스테이지 이동. 목적지 버튼(지구 주변 1-1, 달~해왕성 첫 스테이지, 순찰 1·2바퀴 첫 스테이지), 지금 챕터 보스(N-5), −1/+1.
- 강한 능력치. 지금 챕터 보스를 무난히 깰 강화·연구로 맞추는 버튼, 고철 ×10, 부품 +1000, 칩 +1000.
- 오프라인. 저장 시각을 1시간·8시간 전으로 돌려 오프라인 정산을 바로 본다.
- 말풍선. 본 안내를 모두 지워 처음부터 다시 본다.
- 빌드. Remote Control Claude가 명령줄로 개발용 APK를 만들고 adb로 설치해도 된다. AGENTS.md 4번에 이를 적는다. `Assets/Editor/AndroidBuild.cs`는 다른 작업이 고치는 중이라 건드리지 않고 개발용 빌드 메서드를 별도 Editor 파일에 둔다.

## Plan

1. QA 동작(`CleanupPrototype.Qa.cs`). 지금 진행을 저장 데이터로 받아 고친 뒤 계정 저장 불러오기와 같은 길로 다시 읽는다. 저장 시각을 돌리면 그 길에서 실제 오프라인 정산과 복귀 요약이 열린다.
2. QA 창(`CleanupHud.Qa.cs`). 길게 누르기 감지, 버튼 묶음 창. 글자는 메이플스토리 TMP, 한글.
3. 개발용 빌드(`Assets/Editor/DevAndroidBuild.cs`). Development Build로 APK를 만든다. 출력 경로 환경 변수.
4. AGENTS.md 4번 갱신, 기술 문서에 QA 패널과 빌드 명령.
5. 테스트. 저장 데이터 고치기 규칙(EditMode), Main 씬에서 스테이지 이동·되감기 동작(PlayMode).
- 완료 기준. 전체 테스트 통과, Editor 캡처로 QA 창과 이동 결과 확인.

## 2026-12-14 결과

구현.
- `CleanupQa`(목적지 목록, 이동, 보스 적정 강화, 자원, 되감기, 말풍선 초기화), `CleanupPrototype.Qa.cs`(진행을 저장 데이터로 고쳐 다시 읽기), `CleanupHud.Qa.cs`(길게 누르기·QA 창), `CleanupLongPress`, `Assets/Editor/DevAndroidBuild.cs`(`BuildOptions.Development`). `AndroidBuild.cs`는 고치지 않았다.
- AGENTS.md 4번에 Remote Control Claude의 명령줄 개발용 APK 빌드·adb 설치를 적었다. 기술 문서에 QA 패널과 빌드 명령.
- 보스 적정 강화는 공격력이 int 범위를 넘지 않도록 10억을 넘는 만큼 영구 공격력 연구로 채운다.

검증(Editor, batchmode).
- `QaTests` 4개, `QaPlayTests` 1개(Main 씬에서 해왕성 13-1 이동, 강화, 1시간 되감기 뒤 복귀 요약). EditMode 273 / 통과 265 / 건너뜀 8 / 실패 0, PlayMode 8/8.
- 임시 캡처로 QA 창 배치 확인. "−" 글자가 폰트에 없어 □로 보여 "-1 스테이지"로 바꿨다. 순찰 2바퀴 이동 뒤 HUD "순찰 51 · 달 · 2바퀴", 강화 뒤 즉시 잔해 격파 확인.

남은 항목.
- 개발용 APK 명령줄 빌드와 실기기 길게 누르기는 사용자 PC(Remote Control)에서 확인한다. 이 클라우드 환경에서는 Android 빌드를 돌리지 않았다.

## 2026-12-15 실기기 검증 결과 (91a3d1c 개발 빌드, Galaxy Note10)

- 길게 누르기로만 열림, 이동·되감기 동작 통과(Q1·Q2). 되감기는 누적이 아니라 '지금 − N시간'으로 맞춰 문서의 '8시간 두 번'으로는 16시간 비움을 만들 수 없다(O1은 저장 시각 편집으로 확인). [목적지·순찰·무기 테스트 Q·O](../../../Test/2026-12/15/12-15-02-20-destinations-patrol-weapons-test.md)
