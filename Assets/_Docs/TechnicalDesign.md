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
| 규칙 | 연구 확장(12-14) | `ResearchKind` 10~23(무기 특화는 무기 번호 + 9, 12-26에 더한 10~12번 무기는 저장 순서를 지키려고 뒤에 붙인 45~50), 저장 배열은 짧으면 0으로 채운다. 열림 조건 `CleanupRun.ResearchUnlocked`, 치명타 `CleanupRun.RollCritical`(발사 번호·뽑기 시드 해시, 번호는 저장하지 않음). 화면 묶음 접기는 `CleanupHud.Research`. 배치 지문 테스트는 데이터 칩 보관함을 상자로 적는다(칸 배치는 같음). |
| 규칙 | [CleanupDaily](../Scripts/Cleanup/CleanupDaily.cs) | 일일·주간 임무(12-14). 날·주 번호(UTC 일수, 월요일 기준 주), 온라인 기록, 날짜 시드 무작위 임무, 점수·상자·프리미엄 줄, 교체, 일일 추가 보상. `CleanupRun.Online`이 참일 때만 기록이 쌓이고, 프로토타입이 프레임마다 `Online = 정산 중 아님`, `Roll(지금)`, `AddOnline(delta)`를 부른다. 화면은 `CleanupHud.Daily`(임무 창 탭). |
| 규칙 | [CleanupAchievements](../Scripts/Cleanup/CleanupAchievements.cs) | 업적·무기 숙련·칭호(12-15). 목록은 한 곳에 모은 데이터(고정 Id `묶음.단계`, 진행 함수, 목표, 셀·조각, 칭호)이고 진행은 `CleanupMissions` 누적 기록과 기존 값으로 계산한다. 새 기록 `MissionStat.DailyFull`(일일 100점, `CleanupDaily.FullDayReached`)과 보조 무기별 청소 수(`PulseDebris`~`StormDebris`, `CleanupRun.NoteWeaponClear`가 `CleanupCombat.Hit`에서 기록, 온라인·오프라인 공통)는 enum 뒤에 붙였다. 화면은 `CleanupHud.Achievements`(성장 탭 줄 재사용)·`CleanupHud.Titles`(고르기 창), 로봇 위 칭호 글은 `CleanupPrototype.Achievements`. |
| 규칙 | [CleanupDebrisCounts](../Scripts/Cleanup/CleanupDebrisCounts.cs) | 치운 잔해와 이긴 보스의 종류별 누적 개수(12-26). 저장 필드 `debrisCounts`(이름과 개수). 화면에는 보이지 않고 잔해 도감([CleanupCollection](../Scripts/Cleanup/CleanupCollection.cs), 첫 출시에는 없음)이 읽는다. 도감은 받은 단계만 `collection`에 저장한다. 목적지 잔해는 그림 이름으로 적으므로 그림 파일 이름을 바꾸지 않는다. |
| 규칙 | [CleanupVisitors](../Scripts/Cleanup/CleanupVisitors.cs) | 떠돌이 손님(12-26, 첫 출시에는 없음). 손님 목록·이야기, 나올 때(켜 둔 시간 `visitorSeconds`), 다음 손님 고르기. 만난 횟수는 `debrisCounts`에 `visitor.*`로 세고, 문양은 횟수로 계산해 소유한다(`CosmeticSource.Visitor`). 화면은 `CleanupPrototype.Visitors`(지나가는 연출)·`CleanupHud.Visitors`(이야기 카드). |
| 규칙 | [CleanupWallet](../Scripts/Cleanup/CleanupWallet.cs) · [CleanupShop](../Scripts/Cleanup/CleanupShop.cs) | 에너지 셀·외형 조각 지갑과 임시 가격(`CleanupPrices`), 상점 탭별 상품·가격·구매 규칙(12-14). 화면은 `CleanupHud.Shop`. 출격 부스터 시간은 `CleanupRun.BoostSeconds`가 갖고 온라인은 프레임마다, 오프라인은 정산 세션이 진행한 시간만큼(상한 너머 시간은 정산 끝에) 줄인다. |
| 저장 | [CleanupSave](../Scripts/Cleanup/CleanupSave.cs) | JSON 저장, 이전 형식 이행, 검증, 백업 |
| 화면 | [CleanupHud](../Scripts/Cleanup/CleanupHud.cs) | 상단 HUD, 하단 탭, 띠·확인 창·복귀 요약·칩 지급·정산 중 창, 강조 맥동 |
| 화면 | [CleanupEffects](../Scripts/Visuals/CleanupEffects.cs) · [CleanupBossView](../Scripts/Visuals/CleanupBossView.cs) · [CleanupCelebration](../Scripts/Visuals/CleanupCelebration.cs) · [CleanupWeaponReveal](../Scripts/Visuals/CleanupWeaponReveal.cs) · [CleanupSplash](../Scripts/Visuals/CleanupSplash.cs) · [CleanupTitleArt](../Scripts/Visuals/CleanupTitleArt.cs) · [CleanupBackdrop](../Scripts/Visuals/CleanupBackdrop.cs) | 빔·번개·톱날·충격파·파괴·고철 숫자, 보스 화면, 축하 배너, 새 무기·레벨 상승 카드(대기열, 무기 탭으로 날아감), 시작 제목 화면과 그 그림(끝나면 메모리에서 내림), 배경 |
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
- 얼림과 낙뢰(12-26). 냉각 빔의 얼림은 `CleanupGrid.Chill`이 잔해에 적고 다음 `TryHit` 한 번에 쓰고 지운다. 저장하지 않아 다시 켜면 녹아 있다. 낙뢰 폭풍의 자리는 `CleanupRun.RollStorm`(뽑기 시드·스테이지·따로 센 번호)으로 골라 온라인·오프라인 규칙이 같다. 번호는 치명타처럼 저장하지 않는다. 서리 그림은 `ChillVersion`이 바뀐 프레임에만 맞춘다(`CleanupPrototype.Arms`).
- 무기 부품·뽑기·합성(F7). 부품은 `AdvanceStage`에서 연구 칩과 같은 조건(그 회차에서 처음 깬 스테이지)으로 적립한다. 보유는 보조 무기 종류(12-14부터 9종, 12-26부터 12종) × 레벨 30칸(Lv.30은 Lv.1 5억 개가 필요해 사실상 상한 없음)의 보유 수 배열이고, 무기 종류의 레벨은 보유 중 가장 높은 레벨이다. 뽑기(12-14 개정)는 뽑은 횟수와 저장된 시드로 만든 난수 하나로 새 무기 여부(`CleanupCombat.NewWeaponOdds`: 3종까지 100%, 그 뒤 25%, 모두 가지면 0%)와 무기를 정해 Lv.1 하나를 더한다. 비용은 `DrawCost`(3종까지 1, 그 뒤 5). 무기 탭 확률 창(`CleanupHud.Odds.cs`)은 `CleanupCombat.DrawOdds`로 같은 값을 보여 준다. 합성은 낮은 레벨부터 두 개씩 다음 레벨 하나로 바꾼다. 특성 단계(`CleanupCombat.TraitTier`)는 레벨에서 정하고 `Fire`가 단계별로 사거리·튐·줄 수·범위를 바꾼다. 자동 소비(`SpendAutomatically`)는 고철로 업그레이드, 부품으로 뽑기, 그다음 자동 합성을 한다. 두 재화가 나뉘어 있어 순서를 다투지 않는다.

## 5. 보스

- `CleanupStage.Build`가 보스 스테이지에서 잔해 무리 다섯 개와 3×3칸 보스를 놓는다. 격자의 9칸이 같은 `Debris` 객체를 가리키고, 남은 잔해 수는 대상 단위로 센다.
- 보스전 시간은 처음 보스를 조준할 때 시작한다. 처음에는 스테이지 도착부터 쟀으나 주변 잔해를 먼저 치우는 규칙과 합쳐지면 잔해 약 50개에만 45초 이상 걸려 공격력과 관계없이 실패해, 밸런스 시뮬레이션(보스와 싸우는 시간 기준)에 맞게 바꿨다.
- 파편. `CleanupBoss.PickVolley`가 보스 둘레 공격 자리 가운데 로봇 칸과 가는 길을 뺀 빈칸에서 2~3개를 고르고(빈 공격 자리 하나 이상, 최대 8개), 1초 예고 뒤 `Land`가 잔해로 만든다. 보스를 쏘던 중 파편이 떨어지면 다시 조준한다. 화물선은 같은 함수로 수리 드론(작은 잔해 체력, `IsDrone`)을 떨어뜨린다.
- 특수 잔해. 격자의 잔해에 `DebrisSpecial`(연료통, 보급 상자)을 둔다. `CleanupCombat.Hit`이 상자 보상(`CleanupRun.OpenCrate`: 처음 깨는 스테이지면 부품, 아니면 큰 고철)과 연료통 폭발(같은 `Hit`으로 주변 8칸, 연쇄)을 처리해 온라인과 오프라인이 같다. 화면 연출은 온라인 사격 동안에만 거는 콜백(`Exploded`, `CrateOpened`)으로 보여 준다.
- 보호막과 회복. 정거장 보호막은 보스전 경과 시간의 함수(`ShieldUp`)라 온라인은 프레임마다, 오프라인은 사격 시각마다 `CleanupGrid.BossDamageScale`을 정해 보스가 받는 피해에 곱한다. 화물선 회복은 남은 드론 수 × 0.5%/초 × 최대 체력을 온라인은 프레임마다, 오프라인은 마지막 반영 시각부터 다음 사건 시각까지 한꺼번에 더한다.
- 보스전 도중에는 제거 목록 없이 시작 칸으로 저장한다. 다시 실행하거나 앱이 일시 정지되면 보스전을 처음부터 시작한다(끝내지 못한 사격은 이어하기에서 다시 시작하는 원칙).

## 6. 오프라인 정산

- `CleanupOffline.Session`이 온라인과 같은 함수(목표 찾기, 칸 단위 이동, `CleanupShots` 발사 시각, 보스 시간·파편, 자동 소비)로 경과 시간을 진행한다. 상한은 기본 8시간에 장기 정산 연구 한 단계마다 1시간(최대 12시간, `CleanupResearch.OfflineCapSeconds`)이고 기기 시각이 저장 시각보다 이르면 정산하지 않는다. 12-14 Editor 측정에서 8시간 0.95~1.28초, 12시간 1.31~1.83초가 걸려 계산 단축이 남아 있다([기록](_Task/2026-11/28/11-28-23-42-measure-offline-settlement-cost.md)).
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
| 8 (연구 칸) | 연구가 5종에서 10종으로 늘었다(11-29). 형식 번호는 그대로 두고 불러올 때 연구 배열이 짧으면 새 칸을 0으로 채운다. | 새 연구 0 |
| 10 | 입장한 스테이지의 배치 버전을 저장한다. | 형식 9는 보상과 제거 좌표를 보존하고 구배치 버전 0으로 읽는다. |
| 11 | 튜토리얼 말풍선에서 본 안내(`hintsSeen`, 비트), 장착한 외형 이름 4개(`cosmetics`, 색상·문양·무늬·오라 순서), 개발 빌드에서 얻은 유료 외형(`devCosmetics`)을 저장한다(12-14). 외형 이름은 바꾸지 않는 고정 문자열이고, 모르는 이름·종류가 맞지 않는 이름은 기본 외형으로 읽는다. 여정 외형 소유는 최고 스테이지로 계산해 저장하지 않는다. | 형식 10은 진행 상태(최고 스테이지, 강화, 뽑기, 귀환, 임무)로 이미 지난 안내를 본 것으로 채운다. 배치 버전은 그대로다. 형식 11 클라우드 저장은 이전 앱이 읽지 못한다. 보조 무기가 9종으로 늘어(12-14) 무기 레벨 보유 수 배열(`weaponCopies`)은 9 × 30이다. 형식 11이 출시 전이라 번호는 올리지 않고, 읽을 때 길이가 30의 배수이고 짧으면 뒤(새 무기 칸)를 0으로 채운다(`PadWeapons`). 형식 8 이하 등급 배열 이행은 옛 무기 수 5로 계산한다. 12-14 재화 단계에서 에너지 셀(`energyCells`), 외형 조각(`cosmeticFragments`), 셀·조각으로 산 외형 이름(`boughtCosmetics`), 출격 부스터 남은 초(`boostSeconds`)를 덧붙였다. 형식 11이 출시 전이라 번호는 그대로이고 빠지면 0·없음이다. 음수나 NaN이면 저장을 버린다. 2단계에서 일일·주간 임무(`dailyDay`·`weeklyWeek`, `dailyStats`·`weeklyStats`, `dailyPicks`, 상자 비트 `dailyChests`·`weeklyChests`·`premiumChests`, `weeklyPremium`, `dailyRerolls`, `dailyAds`, `dailyFullCounted`)를 덧붙였다. 없거나 `dailyDay`가 0이면 새로 시작하고, 무작위 임무 칸이 맞지 않으면 그날 시드로 다시 고른다. 3단계에서 반복 청소 상자·보관함 게이지(`crateCharge`·`chipCharge`, 0~3)를 덧붙였다. 데이터 칩 보관함(`DebrisSpecial.DataChip`)은 스테이지 시드로 정해 저장하지 않는다. 5단계에서 받은 업적 Id(`achievements`)와 단 칭호(`title`, 빈 값은 없음)를 덧붙였다. 모르는 Id는 버리고, 받지 않은 업적의 칭호는 달지 않은 것으로 읽는다. 임무 기록 배열(`missionStats`)은 짧으면 0으로 채운다. |
| 12 | 보스 실패 뒤 대기 시간(`bossFailWaitSeconds`)과 실패 때의 피해(`failedBossDamage`)를 다시 센다. | 두 값을 0으로 둔다. |
| 13 | 태양계 순찰 단계를 여행 스테이지와 따로 저장한다(12-25). `stage`·`bestStage`·`runCleared`는 여행만 세고(마지막 65 = 13-5), 순찰은 `patrolStage`·`bestPatrolStage`·`runPatrolCleared`에 적는다(없으면 0). 코드는 `StageIndex`·`BestIndex`·`RunClearedIndex`로 이어진 번호를 읽고 쓴다. | 형식 12까지의 65보다 큰 번호를 여행 65 + 순찰 단계로 나눈다. 진행은 그대로다. 형식 13 저장은 이전 앱이 읽지 못한다. 12-26 카이퍼대 업데이트부터 `bestStage`는 여행 최고 기록이고 여정을 마치면 마지막 스테이지 + 1로 적는다. 순찰 기록이 있는데 65이면 출시 버전 저장이므로 13-5를 깬 것으로 읽는다(`CleanupJourney.JourneyBest`). |

## 8. 그림과 연출

- 원본은 `ArtSource`의 SVG이고 `node ArtSource/render-sprites.js`가 Playwright로 PNG를 만든다. `Sprites`는 1칸 = 256px, `UI`는 화면 2배 해상도로 그린다.
- [ArtImportSettings](../Editor/ArtImportSettings.cs)가 폴더별로 스프라이트 크기, 9-slice 테두리, 압축을 맞춘다.
- 흰색으로 그린 연출 그림(빔, 번개, 빛기둥, 베기 자국, 고리)은 코드에서 색을 입혀 무기·상황마다 다시 쓴다. 연출 객체는 미리 만들어 재사용한다.
- 소리. `python3 ArtSource/Audio/make-audio.py`가 numpy로 파형과 음량 곡선을 합성해 `Assets/Art/Resources/Audio`에 WAV(44.1kHz 모노)를 만든다. 배경음악은 끝에서 넘친 소리를 앞으로 접어 이음매 없이 반복된다. [CleanupAudio](../Scripts/Visuals/CleanupAudio.cs)가 효과음 통로 12개를 돌려 쓰고, 소리마다 음량·최소 간격·음높이 흔들림을 표로 둔다. 효과음·배경음악 켜짐은 PlayerPrefs에 남긴다.

- 반응형 화면. 세로 화면 전용이다. 모든 UI 캔버스는 `CanvasScaler`의 `Expand`(기준 540×960이 화면 안에 다 들어가게)를 써서 9:16부터 9:21 휴대폰, 폴더블 안쪽 화면, 태블릿까지 UI가 화면을 넘지 않는다. 노치·둥근 모서리는 `Screen.safeArea`로 HUD 영역을 줄여 피한다. 게임 카메라는 화면비에 따라 세로 크기를 max(5.3, 가로 6칸 ÷ 화면비)로 정해 어떤 기기에서도 가로 6칸 이상이 보인다. 보스전에서 로봇이 보스 가까이에 있으면 `CleanupCameraFraming`이 보스와 로봇을 함께 담고, 모자라면 그만큼 멀리서 본다. 보스전 중의 띠와 보스 설명은 보스를 가리지 않게 하단 패널 바로 위에 둔다(`CleanupHud.BossExplain`).

## 9. 검증

- 작업마다 Unity Editor Play 모드에서 일회용 검증 스크립트로 Play를 돌려 로그와 캡처(540×960, 화면 배치 작업은 9:16·9:19.5·9:21·5:6·3:4·10:16 여섯 화면비)로 확인하고, 결과를 해당 `_Task` 문서에 적은 뒤 스크립트는 지운다. 다시 확인할 가치가 있는 규칙은 아래 회귀 테스트로 저장소에 남긴다. Android 영향이 있는 작업은 사용자가 Build and Run으로 실기기에서 확인한다.
- 회귀 테스트(Unity Test Framework, 2026-12-12 도입).
  - 구성. 게임 코드는 `Assets/Scripts/SpaceJunkCleaner.asmdef` 어셈블리다. 클래스는 `internal`로 두고 `Assets/Scripts/AssemblyInfo.cs`의 `InternalsVisibleTo`로 테스트 어셈블리에만 공개한다. 테스트는 `Assets/Tests/EditMode`(Editor 전용, 순수 규칙)와 `Assets/Tests/PlayMode`(씬 실행)에 있고, Test Assemblies라 Android 빌드에 들어가지 않는다. 게임 코드에서 새 패키지를 쓰면 `SpaceJunkCleaner.asmdef`의 참조에 그 패키지 어셈블리를 추가한다.
  - 현재 테스트. 같은 스테이지·배치 버전의 격자 재현(`StageLayoutTests`), 오프라인 정산의 나눠 계산과 한 번 계산 일치(`OfflineSettlementTests`, 5분~12시간), 정산 상한과 연구 문구(`OfflineCapTests`), 달 4챕터의 4-3 연료통 연쇄 순서, 채굴기 낙하 주기·암석 수·실패 뒤 재도전, 배치 버전 0 저장 이어하기(`MoonChapterTests`), 금성 챕터 데이터·배치·관측소 모듈·이전 배치 저장·오프라인 격파(`VenusChapterTests`), 챕터 데이터가 있는 모든 목적지의 공통 기준(`ChapterCatalogTests`, 새 목적지는 `Destinations`에 한 줄 추가), 여행 지도 조건과 목적지 목록(`CleanupJourneyTests`), 목적지·순찰 임무(`MissionTests`), 업적 목록 형식·한 번 받기·다음 단계 표시·무기 숙련 집계·칭호 잠금과 저장·모르는 Id 버리기(`AchievementTests`), 튜토리얼 말풍선 순서·한 번만·형식 10 이행(`HintTests`), 외형 40개 구성·그림·여정 보상 조건·장착 저장·출시 빌드 잠금·개발 빌드 해금(`CosmeticTests`), QA 패널 저장 고치기(`QaTests`), 보조 무기 9종 구성·뽑기 비용(3종까지 1, 그 뒤 5)·확률 합과 25% 분포·같은 시드 반복·옛 배열 채우기·미사일·레일건·드론·플라스마 사격(`WeaponExpansionTests`), 태양계 순찰의 이름·바퀴·원본 챕터 데이터·배치·보스·이전 배치 저장·칩·오프라인 격파(`SolarPatrolTests`), 보상 1회 지급(`RewardOnceTests`), 보스 3종 규칙(`BossRuleTests`), 칩·귀환·연구·뽑기·합치기(`ProgressionRuleTests`), 저장 형식 1·3·4·5·8·9 이행과 `.bak` 복원·잘못된 배치 버전 거부(`SaveFormatTests`), 1-1~13-5 배치 지문 고정(`StageLayoutTests.LayoutFingerprintsArePinned`, 배치를 일부러 바꾸면 새 배치 버전과 지문 줄을 더한다), Main 씬 새 게임 자동 청소(`MainSceneSmokeTests`), 매 프레임 청소 수 일치(`OnlineRewardInvariantPlayTests`), 9시간 전 저장의 8시간 정산과 복귀 요약 문구(`OfflineCapPlayTests`), 13-5 격파 뒤 여행 지도 열림·"순찰 시작"·순찰 1 진입, 오프라인 격파 뒤 복귀 요약 다음 순서, 순찰 1바퀴 끝의 2바퀴 배너(`TravelMapPlayTests`), QA 패널 스테이지 이동·강화·1시간 되감기 뒤 복귀 요약(`QaPlayTests`). 정산 계산 시간 측정(`OfflineSettlementTimingTests`)과 진행 시뮬레이터(`ProgressionSimulationTests`, 해왕성까지와 순찰 2바퀴까지)는 `Explicit`이라 이름으로 골라 실행할 때만 돈다. PlayMode 테스트는 `SaveSandbox`로 루트 저장 파일과 계정별 저장 폴더(`accounts/`)를 임시 폴더로 옮기고 끝나면 되돌린다. 테스트 실행기에서는 첫 씬이 테스트 씬이라 `CleanupPrototype.InitializeMainScene`을 직접 호출해야 게임이 시작된다.
  - 클라우드(Linux). `Tools/run-tests.sh [EditMode|PlayMode|All] [Unity 추가 인자]`. 예) `Tools/run-tests.sh`, `Tools/run-tests.sh EditMode -testFilter OfflineSettlementTests`. 결과 XML과 로그는 `SJC_TEST_OUT`(없으면 임시 폴더)에 쓰고, 통과·실패 수와 실패한 테스트 이름을 출력한다. 실패나 컴파일 오류가 있으면 0이 아닌 값으로 끝난다. 실행 뒤 남은 Unity 보조 프로세스, 폰트 에셋 변경, Test Framework가 `persistentDataPath`에 따로 쓰는 `TestResults.xml`을 정리한다. Unity가 이미 이 프로젝트를 열고 있으면 실행할 수 없다. 실기기와 같은 Android 대상으로 돌리려면 `-buildTarget Android`를 붙인다.
  - Windows(Unity Editor). Window → General → Test Runner를 열고 EditMode 또는 PlayMode 탭에서 Run All(또는 테스트를 골라 Run Selected)을 누른다. 명령줄로는 Editor를 닫은 뒤 `"<Unity 설치 경로>\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile log.txt`로 실행하고 `results.xml`을 확인한다.
- 주요 검증.
  - 1단계 스테이지·업그레이드·저장 이행·30분 상한([기록](_Task/2026-11/28/11-28-20-24-implement-stage-progression-and-upgrades.md)).
  - 2단계 칩 적립·귀환 중복 방지·관통·연구 효과([기록](_Task/2026-11/28/11-28-20-59-implement-return-and-research.md)).
  - 3단계 보스·파편·실패와 반복·오프라인 보스·첫 벽, F1 병합 뒤 재검증([기록](_Task/2026-11/28/11-28-21-40-implement-boss-and-offline-progress.md)).
  - 통합 흐름. 새 게임부터 보스, 귀환, 연구, 보스전 중 귀환, 반복 청소·보스전 중 일시 정지까지 한 판에서 돌리며 매 프레임 "청소 수 + 남은 잔해 = 스테이지 잔해 수", "잔해 화면 수 = 격자 잔해 수", "보스 화면은 보스전일 때만"을 확인했다. 위반 0([기록](_Task/2026-11/28/11-28-23-14-verify-integrated-core-loop-flow.md)).
  - 오프라인 정산 시간과 나눠 계산한 결과의 일치([기록](_Task/2026-11/28/11-28-23-42-measure-offline-settlement-cost.md)).


## 10. 정식 출시 기술 방향

이 절은 출시 청사진이다. 위의 저장·오프라인 정산·검증 절은 현재 프로토타입을 설명한다.

- 챕터별 목적지, 접근 단계별 배경, 스테이지별 자동 배치 규칙과 보스를 데이터로 구성한다. 기존 진행 및 자동 청소 흐름에서 스테이지 전환 시 해당 배경과 규칙을 읽는다. 구체적인 Unity 에셋 형식과 로딩 방식은 제작 계획에서 결정한다.
- Android는 Play Games 로그인 한 가지를 제공한다. 계정별 로컬 저장·클라우드 동기화·유료 혜택의 계정 키는 UGS Player ID다. 기존 게스트 파일은 보존한다. 계정 전환은 현재 저장을 보관한 뒤 대상 계정의 인증과 초기 저장 준비가 완료되면 활성 계정을 바꾼다. 취소나 실패 시 기존 계정과 진행을 유지한다. 구매 검증·지급·사용 이력은 진행 저장과 별도 관리한다. 오프라인 동안 일반 플레이를 지원하고 연결 복구 후 동일 계정의 저장 충돌을 처리한다.
- 라이브 운영 범위에 분석 이벤트 수집과 원격 설정을 포함한다. 테스트와 운영 설정을 구분하고 기본값, 마지막 정상 설정, 변경 이력과 되돌리기를 준비한다.
- 버전 확인은 체크아웃한 프로젝트의 `ProjectSettings/ProjectVersion.txt`를 기준으로 한다. AI 검증으로 진행·저장·결제 로직을 검증하고, Android에서 사용자가 Google 로그인, 테스트 결제, 광고, 동기화, 설정 반영을 확인한다.
- 서비스 제품과 스키마, 동기화 API, 상품 ID와 Android 배포 절차는 구현 전에 각 작업 Plan에서 정한다.

[계정·네트워크·라이브 운영](NetworkAndLiveOpsDesign.md) · [광고 및 인앱결제](MonetizationDesign.md) · [출시 로드맵](ReleaseRoadmap.md)

### 10.1. 스테이지 잔해 자동 생성

- 스테이지 데이터는 배경 구도와 배치 규칙을 지정한다. 배치 규칙의 후보 항목은 잔해 종류별 비중, 무리의 밀집도 및 간격, 출발점 주변 분포, 특수 잔해 조건이다. 생성기는 이 값으로 실제 격자 좌표를 고른다.
- 기존 CleanupStage.Build의 스테이지 번호 기반 시드와 공통 격자 생성을 재사용한다. 별도 규칙이 없는 스테이지는 기존 기본 규칙을 사용한다. 달의 첫 데이터는 Assets/Resources/CleanupChapters/Moon.asset에 있다. 이후 목적지도 같은 위치에 챕터 번호·배치 버전·스테이지 데이터가 있는 CleanupChapter 에셋을 추가한다.
- 달 예시. 4-1은 작은 잔해와 출발점 근처 무리, 4-2는 금속 비중과 짧은 무리 간격, 4-3은 밀집한 일부 무리 안의 인접 연료통, 4-4는 대형 잔해와 보급 상자, 4-5는 기존 보스 위치·진입로 규칙과 달 테마 초기 잔해다. 채굴기가 전투 중 생성하는 암석은 기존 보스 패턴에서 처리한다.
- 같은 스테이지 번호와 동일한 배치 규칙 버전에서 실시간 시작, 오프라인 정산, 저장 복원이 같은 초기 격자를 재현해야 한다. 인접한 유효 후보가 없으면 기본 특수 잔해 배치로 진행한다. 배치가 달라지는 업데이트의 기존 저장은 아래 호환 정책을 따른다.
- 검증 기준. 4-3의 연료통은 유효한 이웃 칸에 놓이고, 4-5의 보스 진입로와 공격 자리는 확보된다. 실시간·오프라인·재실행에서 같은 조건의 초기 배치와 제거 진행 상태가 서로 어긋나지 않는지 확인한다.

[달 4챕터 상세안](GameDesign.md#112-달-4챕터-상세안)

### 10.2. 진행 중 스테이지의 배치 호환 정책

- 스테이지에 입장할 때 적용한 배치 규칙 버전을 해당 스테이지 진행과 함께 저장한다. 이후 업데이트로 규칙이 바뀌어도 진행 중인 스테이지는 저장한 버전으로 초기 격자를 재현하고, 제거 좌표를 적용해 그 배치에서 마친다. 재실행과 오프라인 정산이 같은 복원 경로를 사용한다.
- 다음 스테이지에 새로 입장하는 시점에 현재 배포 버전의 규칙을 선택한다. 여기에는 정상 전진과 귀환, 보스 실패 뒤 반복 청소로 새 격자를 만드는 경우가 포함된다. 오프라인 정산이 전환을 넘으면 진행 중이던 격자까지는 이전 배치, 새로 입장한 격자부터는 새 배치를 사용한다.
- 배치 변경은 고철, 무기, 연구, 최고 도달 스테이지와 이미 지급하거나 수령한 보상 기록을 초기화하지 않는다. 이전 배치에서 처리한 잔해에 대해 다시 보상하지 않고, 새로 청소한 잔해와 첫 클리어 보상은 기존 지급 조건을 따른다.
- 달 예시. 구버전 4-3에서 잔해 60개 중 37개를 청소했다면, 연료통 인접 규칙을 변경한 업데이트 후에도 구버전 4-3에서 남은 23개를 처리한다. 4-4에 들어가면 새 규칙을 적용하고, 이후 4-3에 다시 입장하면 그때도 새 규칙을 적용한다. 이미 정산한 37개의 보상과 챕터 보상 수령 내역은 유지한다.
- 검증 기준. 구배치 중간 저장을 업데이트한 앱에서 복원하고, 실시간 및 오프라인 전환에서 동일한 배치 버전 경계를 확인한다. 기존 좌표가 새 격자에 잘못 적용되거나, 기존 보상이 사라지거나 다시 지급되지 않아야 한다. 저장 형식 10의 layoutVersion 필드에 배치 버전을 기록한다. 버전 0은 기존 공통 생성기이며, 버전 1부터는 출시한 챕터 에셋의 배치 규칙을 남겨 새 버전으로 교체하기 전의 저장도 재현할 수 있게 한다.

### 10.3. 출시 오프라인 정산

- 상한은 기본 8시간, 연구로 최대 12시간, 기간권으로 최대 36시간이다([게임 기획서 11.4](GameDesign.md#114-출시-오프라인-보상)). 지금 방식은 Editor에서 1시간에 약 150ms가 들어 그대로는 36시간을 감당하기 어렵다([측정](_Task/2026-11/28/11-28-23-42-measure-offline-settlement-cost.md)).
- 정밀 시뮬레이션을 유지하되 강화를 사지 않은 반복 바퀴를 건너뛴다. 측정에서 구매 없는 바퀴는 0.01초 단위까지 같은 길이로 반복됐고, 보스 재도전은 강화를 산 뒤에만 해서 그 바퀴에는 무작위 요소가 없다. 다음 구매가 가능해지는 바퀴 수까지 한 번에 곱하고, 상태가 바뀌면 다시 시뮬레이션한다.
- 계정 로그인 확인 로딩 중에 나눠 계산한다. 완료 기준은 36시간 정산이 휴대폰에서 2초 이내이고 결과가 건너뛰지 않은 계산과 같은 것이다. 나눠 계산할 때 한 프레임 예산(8ms)을 넘는 단위도 함께 줄인다.
- 시간 기준(서버 시간 → 부팅 후 경과 시간 → 기기 시간)은 [계정·네트워크·운영](NetworkAndLiveOpsDesign.md#오프라인-정산의-시간-기준)을 따른다.

### 10.4. 서비스 경계와 작업 분담

- 계정, 저장 동기화, 결제, 광고, 원격 설정, 분석을 인터페이스(예. `IAccountService`, `ISaveSync`, `IPurchaseService`)로 정의한다. 게임 콘텐츠 쪽은 가짜 구현으로 먼저 개발하고 플랫폼 쪽은 UGS·Unity IAP·AdMob 구현을 따로 만들어 끼운다.
- 기반 정비에서 `CleanupPrototype`과 `CleanupHud`를 기능별 파일로 나눠 영역별 담당 파일을 만든다. 저장 형식은 플랫폼 쪽이 맡는다(12-14부터 Codex를 쓸 수 없는 동안 사용자 지시로 Claude Code가 맡는다). 분담은 [출시 로드맵](ReleaseRoadmap.md#작업-방식-2026-12-12-합의)에 있다.

## 개발 빌드 QA 패널과 개발용 APK (12-14)

- QA 패널. 개발 빌드(`Debug.isDebugBuild`, 에디터 포함)에서만 만든다. 상단 HUD 스테이지 글자를 2초 길게 누르면 열린다. 스테이지 이동(지구 주변·달~해왕성 첫 스테이지·순찰 1·2바퀴, -1/+1, 이 챕터 보스), 보스 적정 강화(지금 챕터 보스를 레이저 약 20발), 고철 ×10·부품·칩 +1000, 저장 시각 10분·1시간·8시간 되감기(실제 오프라인 정산과 복귀 요약), 말풍선 처음부터. 지금 진행을 저장 데이터로 받아 `CleanupQa`로 고친 뒤 다시 읽는다(`CleanupPrototype.Qa.cs`). 클라우드 백업 시각은 건드리지 않지만, 고친 진행은 평소처럼 저장·백업되므로 실제 계정으로 QA할 때는 유의한다.
- 개발용 APK. `Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod DevAndroidBuild.BuildDevApk`(메뉴 Space Junk Cleaner → 개발용 APK 빌드). 출력은 `SPACE_JUNK_DEV_APK_PATH` 또는 `Builds/Android/SpaceJunkCleaner-dev.apk`. 설치는 `adb install -r <경로>`. 출시용은 `AndroidBuild.BuildApk`.

