# Space Junk Cleaner 기술서

[게임 기획서](GameDesign.md)의 규칙을 어떻게 구현했는지 정리한다. 작업별 설계와 검증 기록은 `_Task` 문서에 있다.

## 1. 실행 환경

- Unity 6000.3.10f1, Universal 2D 템플릿, Android 세로 화면. [Main 씬](../Scenes/Main.unity)을 열면 `CleanupPrototype`이 스스로 만들어져 자동 청소를 시작한다.
- 화면은 SpriteRenderer와 직교 카메라, UI는 uGUI와 Input System으로 처리한다. UI는 모두 코드로 만든다.
- UI 글자는 TextMeshPro와 [메이플스토리 폰트 에셋](../Art/Fonts)을 쓰고, 코드에서는 [UiFonts](../Scripts/UI/UiFonts.cs)로 가져온다([AGENTS.md](../../AGENTS.md) 5번).
- 실기기 확인은 Unity **File → Build and Run**으로 연결된 Android에 설치해 진행한다. 저장 초기화는 에디터 메뉴([SaveResetMenu](../Editor/SaveResetMenu.cs))로 한다.

## 2. 코드 구조

규칙(무엇이 일어나는가)과 화면(어떻게 보이는가)을 나눴다. 규칙 쪽은 MonoBehaviour가 아닌 일반 클래스라 온라인과 오프라인 정산이 같은 코드를 쓴다.

| 구분 | 구성 | 책임 |
| --- | --- | --- |
| 진행 | [CleanupPrototype](../Scripts/Cleanup/CleanupPrototype.cs) | 씬 초기화, 로봇 상태(탐색·비행·청소·출발·스테이지 전환·워프), 보스전 시간과 파편, 귀환, 저장·복귀 연결, 카메라 |
| 규칙 | [CleanupRun](../Scripts/Cleanup/CleanupRun.cs) | 회차 상태(스테이지, 청소 수, 고철, 업그레이드, 적립 칩, 반복 청소)와 영구 상태(연구 칩, 연구, 무기 부품, 무기 종류 × 등급 보유 수, 장착, 최고 기록, 귀환 횟수). 피해·간격·이동·고철 배율 계산, 귀환, 뽑기·합성, 자동 소비 |
| 규칙 | [CleanupStage](../Scripts/Cleanup/CleanupStage.cs) | 챕터-스테이지 정의, 스테이지 번호 시드의 맵 생성, 체력·보상 곡선, 보스·파편 수치, 특수 잔해 배치(클러스터와 따로 정한 난수) |
| 규칙 | [CleanupGrid](../Scripts/Cleanup/CleanupGrid.cs) | 격자와 잔해, 보스 9칸 한 대상, BFS 목표 찾기(보스는 다른 잔해가 없을 때만), 타격과 제거 |
| 규칙 | [CleanupBoss](../Scripts/Cleanup/CleanupBoss.cs) | 보스 종류(챕터로 정함), 보스전 60초, 종류별 체력 배율, 파편·드론 낙하 칸 고르기와 떨어뜨리기, 보호막 시각·배율, 드론 회복량 |
| 규칙 | [CleanupWeapon](../Scripts/Cleanup/CleanupWeapon.cs) | 무기 여섯 종의 기본값과 타격 방식, 레벨 배율·Lv.3·6·9 특성 단계, 뽑기 비용(`CleanupCombat`), 슬롯별 다음 발사 시각(`CleanupShots`) |
| 규칙 | [CleanupUpgrades](../Scripts/Cleanup/CleanupUpgrades.cs) · [CleanupResearch](../Scripts/Cleanup/CleanupResearch.cs) | 회차 업그레이드와 영구 연구의 효과·비용 |
| 규칙 | [CleanupMissions](../Scripts/Cleanup/CleanupMissions.cs) | 임무 정의(안내 12, 반복 5), 누적 기록(강화 구매, 보스 격파·종류별, 합성, 잔해, 폭발, 상자), 진행·정렬·받기. 기록은 `CleanupRun`이 올려 오프라인에서도 쌓인다 |
| 규칙 | [CleanupOffline](../Scripts/Cleanup/CleanupOffline.cs) | 오프라인 정산 세션 |
| 저장 | [CleanupSave](../Scripts/Cleanup/CleanupSave.cs) | JSON 저장, 이전 형식 이행, 검증, 백업 |
| 화면 | [CleanupHud](../Scripts/Cleanup/CleanupHud.cs) | 상단 HUD, 하단 탭, 띠·확인 창·복귀 요약·칩 지급·정산 중 창, 강조 맥동 |
| 화면 | [CleanupEffects](../Scripts/Visuals/CleanupEffects.cs) · [CleanupBossView](../Scripts/Visuals/CleanupBossView.cs) · [CleanupCelebration](../Scripts/Visuals/CleanupCelebration.cs) · [CleanupWeaponReveal](../Scripts/Visuals/CleanupWeaponReveal.cs) · [CleanupSplash](../Scripts/Visuals/CleanupSplash.cs) · [CleanupBackdrop](../Scripts/Visuals/CleanupBackdrop.cs) | 빔·번개·톱날·충격파·파괴·고철 숫자, 보스 화면, 축하 배너, 새 무기·레벨 상승 카드(대기열, 무기 탭으로 날아감), 시작 제목 화면, 배경 |
| 그림 | [CleanupArt](../Scripts/Visuals/CleanupArt.cs) · [UiArt](../Scripts/UI/UiArt.cs) | Resources의 스프라이트 묶음. 비어 있으면 코드로 그린 도형을 쓴다. |
| 에디터 | [AndroidBuild](../Editor/AndroidBuild.cs) · [ArtImportSettings](../Editor/ArtImportSettings.cs) · [AppIconSetup](../Editor/AppIconSetup.cs) · [SaveResetMenu](../Editor/SaveResetMenu.cs) | 빌드, 그림 가져오기 설정, 앱 아이콘, 저장 초기화 |

## 3. 실행 흐름

`CleanupPrototype`은 상태 하나를 가지고 매 프레임 진행한다.

```
Seeking ─▶ Flying ─▶ Cleaning ─▶ Departing ─▶ Seeking …
   │                                         (스테이지 잔해를 다 치움)
   └──────────────────────────────▶ StageClear ─▶ 다음 / 실패 / 재도전 / 반복
귀환 확정 ─▶ Warping ─▶ Seeking(1-1)
```

- Seeking. `CleanupGrid.TryFindTarget`이 4방향 BFS로 가장 가까운 공격 자리와 목표를 고른다. 같은 거리에서는 y, x 순서. 보스는 닿을 수 있는 다른 잔해가 없을 때만 목표가 된다.
- Cleaning. `CleanupShots`가 슬롯마다 다음 발사 시각을 들고 있다가 때가 되면 `CleanupCombat.Fire`로 그 무기의 타격을 처리한다.
- StageClear. 1.3초 띠를 보여 준 뒤 전환 종류에 따라 다음 스테이지, 보스 실패(챕터 첫 스테이지로), 반복 청소 다음 스테이지, 보스 재도전, 챕터 첫 스테이지부터 다시 청소로 넘어간다.
- 창(귀환 확인, 복귀 요약, 칩 지급)은 상태를 멈추지 않는다. 앱 일시 정지와 오프라인 정산 중에만 멈춘다.

## 4. 전투와 보상

- 피해. 최종 피해 = 무기 기본 피해 × 1.2^(레벨 − 1) × (1 + 공격력 레벨) × 1.25^영구 공격력. 발사 간격과 조준 시간은 ÷ (1 + 0.05 × 공격 속도 레벨). 한 함수(`CleanupRun.DamageFor`, `ShotInterval`)에 모아 무기와 연구가 같은 계산을 쓴다.
- 보상 한 번 확정. 잔해 체력이 0 이하가 되는 순간 `CleanupGrid.TryHit`이 격자에서 지우고 보상을 돌려주며, 그때만 `CleanupRun.CreditCleanup`이 고철을 준다. 이미 지운 칸은 다시 맞힐 수 없어 여러 무기가 같은 잔해를 맞혀도 중복 지급이 없다.
- 한 번의 사격에서 같은 대상은 한 번만 맞는다(맞힌 대상의 기준 칸을 모아 둔다). 보스 9칸을 관통·회전 커터·쌍발 레이저·펄스 확산이 두 번 맞히지 않는다.
- 관통. 기본 레이저가 로봇 → 목표 방향으로 1~3칸을 더 검사해 잔해에 50% 피해를 준다. 벽이나 격자 밖에서 멈춘다.
- 무기 부품·뽑기·합성(F7). 부품은 `AdvanceStage`에서 연구 칩과 같은 조건(그 회차에서 처음 깬 스테이지)으로 적립한다. 보유는 보조 무기 다섯 종 × 레벨 30칸(Lv.30은 Lv.1 5억 개가 필요해 사실상 상한 없음)의 보유 수 배열이고, 무기 종류의 레벨은 보유 중 가장 높은 레벨이다. 뽑기는 다섯 종을 해금하기 전에는 미보유 무기 하나(저장된 시드와 해금 수로 결정), 그 뒤에는 뽑은 횟수와 시드로 정한 무기의 Lv.1 하나를 더한다. 합성은 낮은 레벨부터 두 개씩 다음 레벨 하나로 바꾼다. 특성 단계(`CleanupCombat.TraitTier`)는 레벨에서 정하고 `Fire`가 단계별로 사거리·튐·줄 수·범위를 바꾼다. 자동 소비(`SpendAutomatically`)는 고철로 업그레이드, 부품으로 뽑기, 그다음 자동 합성을 한다. 두 재화가 나뉘어 있어 순서를 다투지 않는다.

## 5. 보스

- `CleanupStage.Build`가 보스 스테이지에서 잔해 무리 다섯 개와 3×3칸 보스를 놓는다. 격자의 9칸이 같은 `Debris` 객체를 가리키고, 남은 잔해 수는 대상 단위로 센다.
- 보스전 시간은 처음 보스를 조준할 때 시작한다. 처음에는 스테이지 도착부터 쟀으나 주변 잔해를 먼저 치우는 규칙과 합쳐지면 잔해 약 50개에만 45초 이상 걸려 공격력과 관계없이 실패해, 밸런스 시뮬레이션(보스와 싸우는 시간 기준)에 맞게 바꿨다.
- 파편. `CleanupBoss.PickVolley`가 보스 둘레 공격 자리 가운데 로봇 칸과 가는 길을 뺀 빈칸에서 2~3개를 고르고(빈 공격 자리 하나 이상, 최대 8개), 1초 예고 뒤 `Land`가 잔해로 만든다. 보스를 쏘던 중 파편이 떨어지면 다시 조준한다. 화물선은 같은 함수로 수리 드론(작은 잔해 체력, `IsDrone`)을 떨어뜨린다.
- 특수 잔해. 격자의 잔해에 `DebrisSpecial`(연료통, 보급 상자)을 둔다. `CleanupCombat.Hit`이 상자 보상(`CleanupRun.OpenCrate`: 처음 깨는 스테이지면 부품, 아니면 큰 고철)과 연료통 폭발(같은 `Hit`으로 주변 8칸, 연쇄)을 처리해 온라인과 오프라인이 같다. 화면 연출은 온라인 사격 동안에만 거는 콜백(`Exploded`, `CrateOpened`)으로 보여 준다.
- 보호막과 회복. 정거장 보호막은 보스전 경과 시간의 함수(`ShieldUp`)라 온라인은 프레임마다, 오프라인은 사격 시각마다 `CleanupGrid.BossDamageScale`을 정해 보스가 받는 피해에 곱한다. 화물선 회복은 남은 드론 수 × 0.5%/초 × 최대 체력을 온라인은 프레임마다, 오프라인은 마지막 반영 시각부터 다음 사건 시각까지 한꺼번에 더한다.
- 보스전 도중에는 제거 목록 없이 시작 칸으로 저장한다. 다시 실행하거나 앱이 일시 정지되면 보스전을 처음부터 시작한다(끝내지 못한 사격은 이어하기에서 다시 시작하는 원칙).

## 6. 오프라인 정산

- `CleanupOffline.Session`이 온라인과 같은 함수(목표 찾기, 칸 단위 이동, `CleanupShots` 발사 시각, 보스 시간·파편, 자동 소비)로 경과 시간을 진행한다. 상한은 30분이고 기기 시각이 저장 시각보다 이르면 정산하지 않는다.
- 나눠 계산. `Step(밀리초)`가 주어진 시간만큼 잔해 단위로 계산하고 멈춘다. 앱은 한 프레임에 최대 8ms만 쓰고, 끝나지 않으면 "정산 중" 창을 띄운 채 다음 프레임에 잇는다. 정산 도중 다시 나가거나 종료하면 남은 정산을 마저 끝내고 저장한다. 나눠 계산한 결과는 한 번에 계산한 결과와 같다.
- 측정(Editor, 30분). 처음 최대 328ms(무기 세 자루, 잔해 약 2,000개)였고, BFS가 매번 만들던 모음을 재사용해 135ms로 줄였다. 나누면 3~10프레임, 한 프레임 최대 8.4ms. 개발 빌드는 정산 시간을 로그로 남긴다.
- 보스 실패 뒤에는 강화를 먼저 하고(뽑기는 그다음) N-1부터 N-4까지 반복 청소하며, N-4를 깼을 때 산 것이 있으면 재도전하고 없으면 N-1로 돌아간다. 저장 검사는 반복 청소 중인 스테이지가 보스 스테이지가 아니면 받아들인다. 반복 청소 중에 앱을 껐어도 정산을 시작할 때 강화를 먼저 한다.

## 7. 저장

- `Application.persistentDataPath/cleanup-progress.json`. 새 내용을 임시 파일에 쓴 뒤 교체하고 이전 본을 `.bak`로 남긴다. 본 파일이 깨졌으면 백업을 읽는다.
- 저장 시점. 잔해 제거, 구매, 장착, 스테이지 전환, 귀환, 앱 일시 정지·종료.
- 귀환은 칩 지급과 초기화를 한 번의 저장으로 확정한 뒤 연출을 보여 준다. 연출 중 앱이 꺼져도 칩을 두 번 받지 않는다.
- 검증. 읽을 때 스테이지 배치를 다시 만들어 제거 좌표와 로봇 칸이 맞는지, 레벨·칩·무기 값이 범위 안인지 확인하고, 맞지 않으면 백업을 쓴다.

| 형식 | 추가한 내용 | 이전 형식 이행 |
| --- | --- | --- |
| 1~3 | 1구역 480개 시절. 구역, 고철, 레이저 레벨, 무기 해금·장착 | 4로 옮길 때 1-1부터 시작, 레이저 레벨 L은 공격력 L−1 |
| 4 | 스테이지, 업그레이드 네 개, 큰 수 고철(double) | |
| 5 | 연구 칩, 적립 칩, 연구, 자동 강화 켜짐, 최고 스테이지, 귀환 횟수. 이후 반복 청소 여부, 실패 뒤 업그레이드 여부, 회차 최고 클리어를 덧붙임(빠지면 0·false라 번호 유지) | 연구 0, 최고 스테이지 = 현재 |
| 6(PC B) | 보유 무기, 보조 슬롯 두 칸, 자동 뽑기, 뽑기 시드 | 해금 무기를 보유로, 장착 무기를 보조 1칸에 |
| 7 | 무기 부품, 무기 종류 × 등급 보유 수, 자동 합성, 뽑은 횟수 | 가진 무기를 D 하나씩으로, 자동 합성 켜짐, 부품 0 |
| 8 | 무기 합성과 보스 진행 저장 통합 | 무기 보유 배열로 두 형식 7을 구분한다. 합성 저장은 등급·부품·뽑기 횟수를 유지하고 보스 스테이지의 좌표만 초기화한다. 보스 호환성 저장은 보스 좌표를 유지하고 해금 무기를 D 하나씩으로 옮긴다. |
| 9 (임무 칸) | 임무 누적 기록·받은 안내 임무(비트)·반복 단계를 덧붙였다(11-29). 빠지면 0이라 형식 번호는 그대로 | 임무 기록 0 |
| 9 | 무기 영구 레벨제. 보유 수 배열을 무기 5 × 레벨 30으로 | 형식 8까지의 D/C/B/A/S 보유 수를 Lv.1~5 보유 수로 그대로 옮긴다 |
| 8 (연구 칸) | 연구가 5종에서 10종으로 늘었다(11-29). 형식 번호는 그대로 두고 불러올 때 연구 배열이 짧으면 새 칸을 0으로 채운다. 형식 9는 보조 무기 영구 레벨제에 쓸 예정이다. | 새 연구 0 |

## 8. 그림과 연출

- 원본은 `ArtSource`의 SVG이고 `node ArtSource/render-sprites.js`가 Playwright로 PNG를 만든다. `Sprites`는 1칸 = 256px, `UI`는 화면 2배 해상도로 그린다.
- [ArtImportSettings](../Editor/ArtImportSettings.cs)가 폴더별로 스프라이트 크기, 9-slice 테두리, 압축을 맞춘다.
- 흰색으로 그린 연출 그림(빔, 번개, 빛기둥, 베기 자국, 고리)은 코드에서 색을 입혀 무기·상황마다 다시 쓴다. 연출 객체는 미리 만들어 재사용한다.
- 소리. `python3 ArtSource/Audio/make-audio.py`가 numpy로 파형과 음량 곡선을 합성해 `Assets/Art/Resources/Audio`에 WAV(44.1kHz 모노)를 만든다. 배경음악은 끝에서 넘친 소리를 앞으로 접어 이음매 없이 반복된다. [CleanupAudio](../Scripts/Visuals/CleanupAudio.cs)가 효과음 통로 12개를 돌려 쓰고, 소리마다 음량·최소 간격·음높이 흔들림을 표로 둔다. 효과음·배경음악 켜짐은 PlayerPrefs에 남긴다.

- 반응형 화면. 세로 화면 전용이다. 모든 UI 캔버스는 `CanvasScaler`의 `Expand`(기준 540×960이 화면 안에 다 들어가게)를 써서 9:16부터 9:21 휴대폰, 폴더블 안쪽 화면, 태블릿까지 UI가 화면을 넘지 않는다. 노치·둥근 모서리는 `Screen.safeArea`로 HUD 영역을 줄여 피한다. 게임 카메라는 화면비에 따라 세로 크기를 max(5.3, 가로 6칸 ÷ 화면비)로 정해 어떤 기기에서도 가로 6칸 이상이 보인다.

## 9. 검증

- 작업마다 Unity Editor Play 모드에서 일회용 검증 스크립트로 Play를 돌려 로그와 캡처(540×960, 화면 배치 작업은 9:16·9:19.5·9:21·5:6·3:4·10:16 여섯 화면비)로 확인하고, 결과를 해당 `_Task` 문서에 적은 뒤 스크립트는 지운다. Android 영향이 있는 작업은 사용자가 Build and Run으로 실기기에서 확인한다.
- 주요 검증.
  - 1단계 스테이지·업그레이드·저장 이행·30분 상한([기록](_Task/11-28-20-24-implement-stage-progression-and-upgrades.md)).
  - 2단계 칩 적립·귀환 중복 방지·관통·연구 효과([기록](_Task/11-28-20-59-implement-return-and-research.md)).
  - 3단계 보스·파편·실패와 반복·오프라인 보스·첫 벽, F1 병합 뒤 재검증([기록](_Task/11-28-21-40-implement-boss-and-offline-progress.md)).
  - 통합 흐름. 새 게임부터 보스, 귀환, 연구, 보스전 중 귀환, 반복 청소·보스전 중 일시 정지까지 한 판에서 돌리며 매 프레임 "청소 수 + 남은 잔해 = 스테이지 잔해 수", "잔해 화면 수 = 격자 잔해 수", "보스 화면은 보스전일 때만"을 확인했다. 위반 0([기록](_Task/11-28-23-14-verify-integrated-core-loop-flow.md)).
  - 오프라인 정산 시간과 나눠 계산한 결과의 일치([기록](_Task/11-28-23-42-measure-offline-settlement-cost.md)).


## 10. 정식 출시 기술 방향

이 절은 출시 청사진이다. 위의 저장·오프라인 정산·검증 절은 현재 프로토타입을 설명한다.

- 챕터별 목적지, 접근 단계별 배경, 잔해 배치, 보스 조합을 데이터로 구성하는 방향으로 설계한다. 기존 진행 및 자동 청소 흐름에서 스테이지 전환 시 해당 배경과 배치를 읽도록 한다. 구체적인 Unity 에셋 형식과 로딩 방식은 제작 계획에서 결정한다.
- 게스트는 기기에 저장하고 Google 계정은 서버 저장을 연동한다. 구매 검증·지급·사용 이력은 진행 저장과 별도 관리한다. 오프라인 동안 일반 플레이를 지원하고 연결 복구 후 저장 충돌을 처리한다.
- 라이브 운영 범위에 분석 이벤트 수집과 원격 설정을 포함한다. 테스트와 운영 설정을 구분하고 기본값, 마지막 정상 설정, 변경 이력과 되돌리기를 준비한다.
- 버전 확인은 체크아웃한 프로젝트의 `ProjectSettings/ProjectVersion.txt`를 기준으로 한다. AI 검증으로 진행·저장·결제 로직을 검증하고, Android에서 사용자가 Google 로그인, 테스트 결제, 광고, 동기화, 설정 반영을 확인한다.
- 서비스 제품과 스키마, 동기화 API, 상품 ID와 Android 배포 절차는 구현 전에 각 작업 Plan에서 정한다.

[계정·네트워크·라이브 운영](NetworkAndLiveOpsDesign.md) · [광고 및 인앱결제](MonetizationDesign.md) · [출시 로드맵](ReleaseRoadmap.md)
