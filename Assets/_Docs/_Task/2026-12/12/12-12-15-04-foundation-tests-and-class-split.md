# 기반 정비: 카메라 잘림, 회귀 테스트, 큰 클래스 분리

- 작성. 2026-12-12 15:04 KST
- 담당. Claude Code(클라우드, `claude/happy-darwin-gdkxis`)
- 상태. 12-12 테스트 환경 구성(범위 1~5)과 에셋 작업 확인 완료. Windows Test Runner와 실기기 확인이 남았다. AND-008·클래스 분리·서비스 인터페이스는 보류.
- 근거. [출시 로드맵](../../../ReleaseRoadmap.md#작업-순서-2026-12-12-합의) 1단계 "기반 정비". [기술서 10.3·10.4](../../../TechnicalDesign.md#104-서비스-경계와-작업-분담), [실기기 기록 AND-008 처리 결정](../../../AndroidTestLog.md#and-008-처리-결정-1201), AND-008 등록 기록은 [통합 흐름 검증](../../2026-11/28/11-28-23-14-verify-integrated-core-loop-flow.md)에 있다.

## 목표

1. 이동 속도가 높아도 로봇 전신이 화면 안에 있게 한다(AND-008, R-01 카메라 기준).
2. 보상·정산·저장·배치의 핵심 규칙을 Unity Test Framework 회귀 테스트로 저장소에 남겨, 이후 분리·확장·플랫폼 연동에서 규칙이 깨지면 바로 드러나게 한다.
3. `CleanupPrototype`(1,397줄)과 `CleanupHud`(1,854줄)를 기능별 파일로 나누고 서비스 인터페이스 경계를 만들어, 두 AI가 같은 파일을 동시에 고치지 않게 한다. 동작은 바꾸지 않는다.

## 현재 상태 (코드 확인)

- 모든 게임 코드가 asmdef 없이 `Assembly-CSharp`에 있고 클래스가 `internal`이다. 테스트 어셈블리(asmdef)는 `Assembly-CSharp`를 참조할 수 없어서 지금 구조로는 Test Framework 테스트를 만들 수 없다.
- 카메라. `CleanupPrototype.FollowRobot`이 `Vector2.SmoothDamp`(0.25초)로 목표를 따라가고, 화면 한 장보다 멀어지면 바로 맞춘다. 9:16 기준 가로 반폭은 약 2.98칸(`MinHalfWidth`)이다. 초당 약 19칸이면 지연이 약 5칸이라 반폭을 넘는다.
- 정산. `CleanupOffline.Advance`(한 번에)와 `CleanupOffline.Session.Step`(나눠서)이 있다. 온라인은 `CleanupPrototype.Update`의 프레임 진행이다.
- 저장. `CleanupSave`(형식 10)가 1~9를 `Migrate`로 변환한다. 저장 형식은 Codex 담당이며, 이번 작업은 형식을 바꾸지 않고 읽기 테스트만 더한다.
- 배치. `CleanupStage.Build(stage, layoutVersion)`이 스테이지 번호 시드와 챕터 에셋(`Resources/CleanupChapters/Moon.asset`)으로 격자를 만든다.

## 결정이 필요한 항목

| # | 항목 | 선택지 | 제안 |
| --- | --- | --- | --- |
| D1 | 테스트가 게임 코드에 접근하는 방법 | (A) `Assets/Scripts`에 asmdef `SpaceJunkCleaner`를 만들고 `InternalsVisibleTo`로 테스트 어셈블리와 `Assembly-CSharp-Editor`에 공개. 이후 서비스 구현(UGS·IAP·AdMob)도 별도 asmdef로 나눌 수 있다. 단점은 Codex가 패키지를 추가할 때 asmdef 참조도 함께 고쳐야 한다는 점. (B) asmdef 없이 `Assembly-CSharp`에 `InternalsVisibleTo("Assembly-CSharp-Editor")`만 두고 테스트를 `Assets/Editor/Tests`에 넣음. 변경은 작지만 Unity가 이 방식의 테스트 발견을 보장하지 않고, 서비스 경계를 어셈블리로 강제할 수 없다. | (A). 출시 후까지 쓸 구조이고, 플랫폼 쪽 구현을 `SpaceJunkCleaner.Services.*` asmdef로 분리하면 게임 코드가 UGS 패키지 없이도 컴파일된다. asmdef 도입 커밋은 Codex에 알린다. |
| D2 | 큰 클래스를 나누는 방식 | (A) `partial class`로 파일만 나눔. 동작 위험이 가장 낮다. (B) 책임별 별도 클래스로 추출. 소유가 분명하지만 참조 관계를 바꿔야 해 위험이 크다. | (A)를 기본으로 하고, 순수 계산이라 테스트할 수 있는 부분(카메라 추적, UI 공통 생성 함수)만 별도 클래스로 뺀다. |
| D3 | 서비스 인터페이스 범위 | 사용자가 정한 5개(계정, 저장 동기화, 결제, 광고, 원격 설정)만 / 기술서 10.4의 분석과 오프라인 정산 시간 기준(`IClock`)까지 | 7개. 분석은 기술서 10.4에 있고, 시간 기준은 정산(Claude 담당)과 서버 시간(Codex 담당)이 만나는 지점이라 지금 경계를 정해 두는 게 낫다. 메서드는 최소로 두고 Codex가 구현하면서 늘린다. |
| D4 | 온라인·오프라인 일치의 기준 | 완전 일치 / 허용 오차 | 온라인은 프레임 단위라 발사 시각이 프레임에 맞춰 반올림되어 완전 일치는 보장되지 않는다. 고정 프레임(`Time.captureDeltaTime`)으로 Play 모드를 돌려 먼저 차이를 측정하고, 허용 오차(예. 청소 수 ±1, 고철 ±1%)를 측정값으로 정해 이 문서에 남긴다. |

## 범위

### 포함

- 단위 1. 테스트 기반과 회귀 테스트(동작 변경 없음)
  - asmdef(D1)와 EditMode·PlayMode 테스트 어셈블리.
  - EditMode 테스트
    - 보상 1회 지급. 같은 잔해 반복 타격, 관통, 연료통 연쇄 폭발, 보스 9칸에서 좌표·대상마다 보상이 한 번만 확정되고 고철 합계가 지급 내역 합계와 같다.
    - 나눠 계산과 한 번 계산의 일치. 여러 저장 상태(초반, 보스 벽, 달 챕터, 무기·연구 보유)와 시간(10분, 1시간, 8시간)에서 `Session.Step`을 작은 예산으로 끝까지 돌린 결과가 `Advance`와 모든 필드에서 같다.
    - 저장 형식 변환. 형식 1~9 대표 JSON 고정본(테스트 폴더에 둠)을 임시 폴더에서 읽어 형식 10의 기대 값과 비교한다. 손상 파일의 `.bak` 복원, 잘못된 `layoutVersion` 처리도 본다.
    - 달 배치 재현. 4-1~4-5를 배치 버전 0·1로 두 번 만들어 같은 격자인지 확인하고, 격자 요약 해시를 고정해 의도하지 않은 배치 변경을 잡는다. 4-3 연료통의 인접 조건과 4-5 보스 진입로도 확인한다.
  - PlayMode 테스트
    - 온라인·오프라인 일치(D4). 같은 시작 저장에서 Play 모드 N초와 오프라인 N초 정산을 비교한다.
    - 온라인 보상 1회 지급. 조작 없이 청소하는 동안 매 프레임 "청소 수 + 남은 잔해 = 스테이지 잔해 수"와 고철 증가가 지급 내역과 같은지 확인한다.
  - 테스트는 실행 전 저장 파일을 임시 경로로 돌리거나 백업·복원해 사용자 저장을 건드리지 않는다.
  - 클라우드 실행. `-runTests -testPlatform EditMode|PlayMode -testResults <xml>`로 돌리고 결과 XML을 확인한다.
- 단위 2. 큰 클래스 분리와 서비스 경계(동작 변경 없음)
  - `CleanupPrototype` partial 파일 초안: 수명 주기(Awake·Update·LateUpdate), 오프라인 복귀, 목표 선택·이동·발사, 보스전, 스테이지 진행·귀환·워프, 무기·임무, 카메라, 화면 오브젝트 생성.
  - `CleanupHud` partial 파일 초안: 상단 HUD·공통, 강화 탭, 무기 탭, 연구 탭, 귀환·복귀 요약, 임무, 보스 체력 바, 소리 설정. `MakeRect`·`AddPanel`·`AddLabel` 같은 생성 함수는 정적 클래스 `UiBuild`로 뺀다.
  - `Assets/Scripts/Services`에 `IAccountService`, `ISaveSync`, `IPurchaseService`, `IAdService`, `IRemoteConfig`, `IAnalytics`, `IClock`과 기본 구현(게스트 로컬 계정, 동기화 없음, 결제·광고 없음, 원격 설정 기본값, 분석 기록 없음, 기기 시간)을 두고, 게임 쪽은 한곳(`CleanupServices`)에서 받는다. 지금 동작은 기본 구현으로 그대로 유지된다.
  - 분리 전후로 단위 1의 테스트를 모두 통과한다.
- 단위 3. AND-008 카메라
  - 단위 2에서 뺀 카메라 추적 클래스에 "가장자리 여유" 규칙을 넣는다. 부드러운 추적은 유지하되, 갱신 후 로봇이 보이는 영역의 가장자리 1칸 안쪽을 넘으면 카메라를 그만큼 즉시 옮긴다. 가로는 화면 반폭 − 1칸, 세로는 상단 HUD·하단 패널을 뺀 보이는 영역 − 1칸을 기준으로 한다.
  - EditMode 테스트. 초당 5·19·30칸 이동을 여러 화면비(9:16, 9:19.5, 9:21, 5:6, 3:4, 10:16)로 흉내 내 매 갱신 로봇 중심이 여유 안에 있는지, 느린 이동에서는 기존과 같은 지연 추적인지 확인한다.
  - PlayMode 확인. 이동 속도 강화를 높인 저장으로 Play 모드를 돌려 화면 밖으로 나간 프레임 수를 센다.

### 제외

- 저장 형식 변경, UGS·Play Games·IAP·AdMob 실제 구현, 계정·상품 화면(Codex 담당)
- 오프라인 정산 최적화(36시간 2초 목표)는 3단계 전후의 별도 Plan에서 한다. 이번 테스트는 그 최적화의 기준선이 된다.
- 달 4챕터의 남은 확인(MOON-02~04)

## 순서

사용자가 적은 순서와 달리 카메라를 마지막에 둔다. 동작이 바뀌는 작업은 카메라 하나뿐이라, 분리가 끝난 뒤 따로 커밋해야 분리 커밋이 "동작 변경 없음"으로 검증되고, 카메라 수정도 테스트할 수 있는 별도 클래스 위에서 한다.

1. 이 Plan 합의.
2. Codex에 알림. 분리 작업 동안 `CleanupPrototype.cs`, `CleanupHud.cs`를 고치지 말 것, asmdef 도입 뒤 패키지를 추가하면 asmdef 참조를 함께 고칠 것.
3. 단위 1 → Editor 테스트 결과 기록 → 커밋.
4. 단위 2 → 테스트 재실행, Play 모드 통합 흐름 확인 → 커밋.
5. 단위 3 → 테스트, Play 모드 측정 → 커밋.
6. 사용자 병합 지시 뒤 main 병합. 실기기 확인(R-01 카메라, AND-008)은 Codex에 Build and Run으로 요청한다.

## 완료 기준

- 단위 1. EditMode·PlayMode 테스트가 클라우드 Editor에서 모두 통과하고, 각 테스트가 일부러 규칙을 깨면 실패하는 것을 한 번씩 확인한다. 테스트 실행 뒤 사용자 저장 파일이 바뀌지 않는다.
- 단위 2. 두 클래스의 각 파일이 약 400줄 이하이고, 단위 1 테스트가 분리 전과 같은 결과로 통과한다. Play 모드에서 새 게임 → 보스 → 귀환 → 오프라인 복귀 흐름이 분리 전과 같다(위반 0). 게임 코드가 서비스 구현이 아니라 인터페이스에만 의존한다.
- 단위 3. 여섯 화면비와 초당 19·30칸에서 로봇 중심이 여유 밖으로 나간 갱신 0회, 초당 5칸 이하에서는 기존 지연 추적과 같다. Play 모드 측정에서 잘린 프레임 0. 실기기 R-01·AND-008 재확인은 Codex QA 결과로 마감한다. 화면 겹침·정렬은 Editor 캡처로 판정하지 않는다.

## 위험

- asmdef 도입 시 Editor 스크립트(`Assets/Editor`)가 게임 내부 클래스를 쓰면 컴파일이 깨진다. `InternalsVisibleTo("Assembly-CSharp-Editor")`로 막고 첫 커밋에서 확인한다.
- Codex 쪽 브랜치가 두 큰 파일을 고치고 있으면 병합 충돌이 크다. 시작 전에 Codex 진행 브랜치를 확인한다.
- PlayMode 테스트는 batchmode에서 느릴 수 있다. 오래 걸리면 PlayMode는 핵심 2개만 두고 나머지는 EditMode로 옮긴다.

## 12-12 범위 조정: 테스트 환경 먼저

- 사용자 결정. 기능 작업(AND-008, 클래스 분리, 서비스 인터페이스)은 미루고, 테스트를 만들고 돌릴 수 있는 기본 환경만 먼저 만든다. 위 D1은 (A) asmdef로 확정한다. D2~D4는 해당 작업을 재개할 때 다시 본다.

### 목표

클라우드와 Windows 양쪽에서 Unity Test Framework 테스트를 만들고 돌릴 수 있게 한다. 게임 동작은 바꾸지 않는다.

### 확인한 사실

- 게임 코드(`Assets/Scripts`)가 쓰는 의존성은 `UnityEngine`, uGUI·TextMeshPro(`com.unity.ugui` 2.0.0), Input System(`InputSystemUIInputModule`)뿐이다. Test Framework 1.4.5는 이미 설치돼 있다.
- `Assets/Editor` 스크립트는 게임 클래스를 참조하지 않는다. 따라서 Editor 쪽에는 `InternalsVisibleTo`가 필요 없고, 게임 클래스는 테스트 어셈블리에만 공개한다.
- 씬과 챕터 에셋(`Moon.asset`)은 스크립트를 GUID로 참조하므로 asmdef로 옮겨도 연결이 유지된다. 스크립트 파일과 `.meta`는 움직이지 않는다.
- 클라우드 체크아웃에 `Library`가 없어 첫 실행은 전체 임포트로 오래 걸린다.

### 범위

1. 클라우드 환경 점검
   - `/opt/unity/6000.3.10f1/Editor/Unity`와 Android 모듈(`PlaybackEngines/AndroidPlayer`) 존재, 라이선스 활성화(로그의 라이선스 확인 줄)를 확인한다. 자격 증명 값은 출력하지 않는다.
   - batchmode로 프로젝트를 열어 컴파일 오류 0을 확인한다(asmdef 도입 전 기준선).
2. asmdef 구성
   - `Assets/Scripts/SpaceJunkCleaner.asmdef`. 참조 `Unity.TextMeshPro`, `UnityEngine.UI`, `Unity.InputSystem`. 자동 참조를 켜 두어 `Assembly-CSharp`·`Assembly-CSharp-Editor`에서 계속 보이게 한다.
   - `Assets/Scripts/AssemblyInfo.cs`에 `[assembly: InternalsVisibleTo("SpaceJunkCleaner.Tests.EditMode")]`, `[assembly: InternalsVisibleTo("SpaceJunkCleaner.Tests.PlayMode")]`. 게임 클래스는 `internal` 그대로 둔다.
   - `Assets/Tests/EditMode/SpaceJunkCleaner.Tests.EditMode.asmdef`(Editor 플랫폼만, Test Assemblies).
   - `Assets/Tests/PlayMode/SpaceJunkCleaner.Tests.PlayMode.asmdef`(Test Assemblies). Test Assemblies 표시라 Android 빌드에는 들어가지 않는다.
   - Editor 컴파일과 Android 플레이어 스크립트 컴파일(`PlayerBuildInterface.CompilePlayerScripts`, APK는 만들지 않음)을 둘 다 확인한다.
3. 샘플 테스트
   - EditMode. 같은 스테이지 번호·배치 버전으로 `CleanupStage.Build`를 두 번 부르면 같은 격자(잔해 좌표·종류·특수 잔해·보스)가 나온다. 지구 스테이지(버전 0)와 달 4-1~4-5(버전 0, 1)를 본다. 오프라인 정산을 한 번에 한 결과와 나눠 한 결과가 같은지 짧은 시간(예. 5분)으로 하나 더 둔다.
   - PlayMode. `Main.unity`를 열고 몇 초 동안 예외 없이 진행되며 청소 수가 늘어나는지 보는 연기 테스트 하나. 실행 전 저장 파일을 백업하고 끝나면 복원한다.
   - 일부러 기대 값을 틀리게 해 실패로 보고되는 것도 한 번 확인한다(확인 후 원래대로).
4. 실행 스크립트
   - `Tools/run-tests.sh [EditMode|PlayMode|All]`. xvfb-run + `-batchmode -runTests -testPlatform <모드> -testResults <xml> -logFile <log>`로 실행하고, 결과 XML의 통과·실패 수를 요약해 출력하며 실패가 있으면 0이 아닌 값으로 끝난다. Unity 경로는 `ProjectSettings/ProjectVersion.txt`에서 읽고, 결과는 저장소 밖 임시 폴더(지정 가능)에 쓴다. 끝나면 남은 `Unity.ILPP.Runner`·`UnityAutoQuitter` 프로세스를 정리하고 `Assets/Art/Fonts` 변경을 되돌린다.
   - Windows. Unity Editor의 Window → General → Test Runner에서 EditMode·PlayMode 탭으로 실행하는 방법을 문서에 적는다(명령줄 예시도 함께).
5. 문서
   - [기술서 9. 검증](../../../TechnicalDesign.md#9-검증)에 테스트 위치, asmdef 구성, 클라우드·Windows 실행 방법을 추가한다.
   - [출시 로드맵 작업 방식](../../../ReleaseRoadmap.md#작업-방식-2026-12-12-합의)에 "패키지를 추가해 게임 코드에서 쓰면 `SpaceJunkCleaner.asmdef` 참조도 함께 고친다"를 추가한다.

### 제외

- 보상 1회 지급, 온라인·오프라인 일치, 저장 형식 변환 테스트 본편(샘플 이후 별도 단위)
- AND-008, 클래스 분리, 서비스 인터페이스

### 순서

1. 환경 점검과 기준선 컴파일 → 2. asmdef와 테스트 어셈블리 → Editor·Android 컴파일 확인 → 3. 샘플 테스트 통과 → 4. 실행 스크립트로 다시 돌려 확인 → 5. 문서 → 결과 기록 → 작업 브랜치 커밋·푸시. main 병합은 사용자 지시 뒤에 한다.

### 완료 기준

- 기준선과 asmdef 도입 뒤 모두 Editor 컴파일 오류 0, Android 플레이어 스크립트 컴파일 성공.
- `Tools/run-tests.sh All` 한 줄로 EditMode·PlayMode 샘플이 모두 통과하고 결과 XML이 생긴다. 일부러 깨뜨린 테스트는 실패로 보고되고 스크립트가 실패 코드로 끝난다.
- 테스트 실행 전후 사용자 저장 파일이 같다. `Assets/Resources`와 폰트 에셋은 바뀌지 않는다.
- 게임 코드는 asmdef·`AssemblyInfo.cs` 추가 외에 바뀌지 않는다(`git diff`로 확인).
- Windows Test Runner 실행은 Codex 또는 사용자가 PC에서 확인하고 이 문서에 적는다(클라우드에서는 확인 불가).

### 위험

- asmdef로 옮기면 `Assembly-CSharp`에만 있던 다른 스크립트가 게임 클래스를 쓰는 경우 컴파일이 깨진다. 12-12 확인 결과 `Assets/Scripts`와 `Assets/Editor` 밖에는 C# 스크립트가 없다.
- Codex가 같은 시기에 패키지를 추가하면 asmdef 참조가 빠질 수 있다. 도입 커밋 뒤 Codex에 알린다.

### 12-12 환경 점검 결과 (범위 1번, asmdef 도입 전 기준선)

- Unity. `/opt/unity/6000.3.10f1/Editor/Unity`가 `ProjectVersion.txt`(6000.3.10f1, e35f0c77bd8e)와 같다. xvfb-run, 4코어, 메모리 15GB, 디스크 여유 42GB.
- Android 모듈. `AndroidPlayer`에 SDK(platforms 34·35·36, build-tools 36.0.0, platform-tools, cmdline-tools), NDK, OpenJDK 17.0.9가 있다. 프로젝트는 최소 SDK 25, 대상 SDK 자동(설치된 최고 36), ARM64다.
- 라이선스. 설치 스크립트 실패 기록 없음. 엔타이틀먼트 라이선스 파일이 이미 있어 세션 시작 훅은 재활성화를 건너뛰었다. Editor 로그에서 LicensingClient 연결, "Successfully resolved entitlement details", "Successfully updated license"를 확인했다. 같은 로그의 "Access token is unavailable" 줄은 무시해도 실행에 영향이 없었다.
- 기준선 컴파일. `xvfb-run -a Unity -batchmode -nographics -quit -projectPath .`가 `Library` 없는 첫 임포트 포함 약 2분 55초에 exit 0으로 끝났다. `error CS` 0, `Assembly-CSharp`·`Assembly-CSharp-Editor` 컴파일, "Exiting batchmode successfully". 실행 뒤 작업 트리 변경 없음(폰트 에셋 포함), 남은 Unity 프로세스 없음. 저장 파일은 처음부터 없었다.
- 확인하지 않은 것. Android 플레이어 스크립트 컴파일과 Play 모드 실행은 범위 2·3에서 확인한다.

### 12-12 asmdef 구성 결과 (범위 2)

- 추가한 파일. `Assets/Scripts/SpaceJunkCleaner.asmdef`(참조 `Unity.TextMeshPro`, `UnityEngine.UI`, `Unity.InputSystem`, 자동 참조), `Assets/Scripts/AssemblyInfo.cs`(`InternalsVisibleTo` 테스트 어셈블리 2개), `Assets/Tests/EditMode/SpaceJunkCleaner.Tests.EditMode.asmdef`(Editor 전용), `Assets/Tests/PlayMode/SpaceJunkCleaner.Tests.PlayMode.asmdef`. 둘 다 `UNITY_INCLUDE_TESTS` 조건과 `nunit.framework.dll` 참조. 각 어셈블리에 `internal` 접근 확인 테스트(`AssemblySetupTests`, `AssemblySetupPlayTests`) 하나씩. 기존 게임 스크립트는 고치지 않았다.
- Editor 컴파일. `SpaceJunkCleaner`, 두 테스트 어셈블리, `Assembly-CSharp-Editor` 모두 컴파일, `error CS` 0.
- Android 컴파일. 임시 Editor 스크립트로 `PlayerBuildInterface.CompilePlayerScripts`(Android, APK 없음)를 실행했다. 플레이어 어셈블리 30개에 `SpaceJunkCleaner.dll`이 있고 테스트 어셈블리는 없다. 게임 스크립트가 모두 asmdef로 옮겨 `Assembly-CSharp.dll`은 생기지 않는다. 플레이어 `RuntimeInitializeOnLoads.json`에 `SpaceJunkCleaner` 어셈블리의 `CleanupPrototype.InitializeMainScene`이 등록돼 있어 실제 앱의 시작 경로가 유지된다.
- 테스트 실행. `-runTests -testPlatform EditMode`, `PlayMode` 각각 1/1 통과(exit 0).
- 동작 확인. 임시 PlayMode 테스트로 `Main.unity`를 열고 10초 진행했다. 1-1에서 청소 0 → 6/40, 고철 0 → 26, 예외 0. 테스트 실행기는 첫 씬이 테스트 씬이라 `AfterSceneLoad` 초기화가 자동으로 불리지 않으므로, 테스트에서는 `InitializeMainScene`을 직접 호출했다(범위 3의 연기 테스트도 같은 방식이 필요하다).
- 정리. 임시 스크립트 2개와 `.meta` 삭제, 실행이 만든 저장 파일(`cleanup-progress.json`, `.bak`)과 `TestResults.xml` 삭제(시작 때 저장 없음), Editor가 만든 `ProjectSettings/SceneTemplateSettings.json` 삭제. 폰트·`Assets/Resources` 변경 없음.
- 남은 항목. 실기기 Build and Run으로 asmdef 도입 뒤 앱 시작을 확인하는 것은 Codex QA에 요청한다. Windows Editor에서 처음 열 때 컴파일되는지도 함께 본다.

### 12-12 샘플 테스트 결과 (범위 3)

- `Assets/Tests/EditMode/StageLayoutTests.cs`
  - 달 챕터 에셋이 EditMode에서 `Resources`로 읽히는지(최신 배치 버전 ≥ 1).
  - 지구 1-1~3-5(배치 버전 0)와 달 4-1~4-5(버전 0·1)에서 `CleanupStage.Build`를 두 번 불러 격자 요약(크기, 남은 수, 보스, 칸별 종류·특수 잔해·체력·보상)이 같은지.
  - 달 다섯 스테이지 중 버전 1이 버전 0과 다른 격자를 만드는지(에셋이 무시되지 않는지).
- `Assets/Tests/EditMode/OfflineSettlementTests.cs`. 같은 저장 상태(고정 `drawSeed`, 공격력 레벨 = 스테이지 체력 배율)에서 `CleanupOffline.Advance`(한 번에)와 `Session.Step(0.02ms)` 반복(나눠서)의 결과·진행 상태·제거 좌표·로봇 칸·남은 격자가 모두 같은지. 실제 측정:

  | 시작 | 시간 | 치운 잔해 | 깬 스테이지 | 보스 격파/실패 | 끝 스테이지 | 나눈 횟수 |
  | --- | --- | --- | --- | --- | --- | --- |
  | 1-1 | 300초 | 382 | 7 | 1/0 | 2-3 | 133 |
  | 1-1 | 1,800초 | 1,598 | 19 | 3/2 | 4-5 | 603 |
  | 3-3 | 300초 | 317 | 5 | 1/0 | 4-3 | 110 |
  | 4-3 | 300초 | 313 | 5 | 1/0 | 5-3 | 128 |

  처음에는 강화 없는 새 진행으로 4-3을 시작해 300초 동안 거의 진행하지 않아 한 번에 끝났다(나눠 계산 조건 실패). 공격력을 스테이지 체력 배율만큼 주도록 바꿨다.
- `Assets/Tests/PlayMode/MainSceneSmokeTests.cs`. 저장 파일을 임시 폴더로 옮기고 `Main.unity`를 열어 `InitializeMainScene`을 호출한 뒤 10초 동안 1-1에서 청소 수와 고철이 늘어나는지. 오류 로그가 나오면 실패한다. 끝나면 게임 객체를 없애고 실행 중 생긴 저장 파일을 지운 뒤 원래 파일을 되돌린다.
- 결과. EditMode 32/32 통과(0.21초), PlayMode 2/2 통과(10.8초). 실행 뒤 `cleanup-progress.json`이 생기지 않았다(시작 때 없음).
- 실패 확인. 지구 격자 비교를 다른 스테이지와 비교하게, 나눠 계산을 1초 더 길게 바꾸자 정확히 그 19개(지구 15 + 정산 4)가 실패했고 exit 2였다. 원래대로 되돌린 뒤 다시 모두 통과했다.
- 참고. Test Framework가 `-testResults`와 별개로 `persistentDataPath/TestResults.xml`도 쓴다. 범위 4 스크립트에서 정리한다.

### 12-12 에셋 작업 확인 (사용자 추가 요청)

- 사용자 기준. 클라우드에서 프로젝트 작업, 테스트, 에셋 작업이 되면 환경이 갖춰진 것으로 본다. 에셋 작업은 이 확인을 추가했다.
- 방법. 임시 Editor 스크립트를 batchmode(xvfb, 그래픽 사용)로 실행했다.
  - ScriptableObject. 임시 폴더에 `CleanupChapter` 에셋을 만들고 `SerializedObject`로 이름(한글)과 챕터 번호를 바꿔 저장한 뒤 다시 임포트해 읽었다. 이름 "임시 챕터", 챕터 99, YAML 파일에 값이 기록됨. 임시 폴더는 `Resources` 밖이라 게임에 영향이 없다.
  - 스프라이트. 16×16 PNG를 쓰고 `TextureImporter`로 Sprite(16 PPU)로 바꿔 다시 임포트했다. 스프라이트 로드 성공.
  - 화면 캡처. `Main.unity`로 Play 모드에 들어가 6초 뒤 `Camera.main`을 540×960 렌더 텍스처로 렌더했다. 그래픽 장치는 OpenGLCore llvmpipe(소프트웨어). 캔버스를 카메라 모드로 바꾼 캡처에서 1-1의 한글 HUD(메이플스토리 폰트), 로봇, 잔해, 배경, 하단 강화 탭이 정상으로 보였다. 월드만 찍은 첫 캡처는 배경은 보였지만 잔해가 흐린 점으로만 찍혔다. 같은 프레임의 두 번째 캡처는 선명해 새 렌더 텍스처의 첫 렌더 문제로 추정하며 원인은 확인하지 않았다. 캡처가 필요하면 한 번 버리고 찍는다.
- 정리. 임시 에셋 폴더(스크립트가 삭제), 임시 스크립트, 실행이 만든 저장 파일 삭제. 폰트 변경 없음.
- 한계. 캔버스를 카메라 모드로 바꾸면 정렬 순서가 실제와 달라질 수 있어 화면 겹침·정렬은 실기기에서 판정한다(AND-006 교훈).

### 12-12 실행 스크립트와 문서 결과 (범위 4·5)

- `Tools/run-tests.sh [EditMode|PlayMode|All] [Unity 추가 인자]`. Unity 경로는 `ProjectVersion.txt`에서 읽고(`UNITY_EDITOR`로 바꿀 수 있음), 결과 XML·로그는 `SJC_TEST_OUT` 또는 임시 폴더에 쓴다. 실행 뒤 보조 프로세스, 폰트 변경, `persistentDataPath/TestResults.xml`, 새로 생긴 `SceneTemplateSettings.json`을 정리한다.
- 확인.
  - 정상. `Tools/run-tests.sh`로 EditMode 32/32(20초), PlayMode 2/2(32초), 스크립트 exit 0, 전체 약 55초. 실행 뒤 작업 트리와 저장 폴더가 그대로였다.
  - 실패. 달 에셋 테스트의 기대 값을 99로 바꾸고 `EditMode -testFilter StageLayoutTests`로 돌리자 27개 중 1개 실패, 실패 테스트 이름 출력, 스크립트 exit 1. 되돌렸다.
  - 컴파일 오류. 문법 오류 파일을 넣자 "결과 XML 없음", 오류 위치(`error CS1525`)와 "Scripts have compiler errors" 출력, exit 1. 파일을 지웠다.
- 문서. [기술서 9. 검증](../../../TechnicalDesign.md#9-검증)에 asmdef 구성, 현재 테스트, 클라우드·Windows 실행 방법을 추가했다. [출시 로드맵 작업 방식](../../../ReleaseRoadmap.md#작업-방식-2026-12-12-합의)에 패키지 추가 시 게임 asmdef 참조를 함께 고친다는 규칙과 테스트 실행 방법 링크를 추가했다.
- 남은 항목.
  - Windows Test Runner 실행과 Windows Editor에서의 첫 컴파일(Codex 또는 사용자).
  - asmdef 도입 뒤 실기기 Build and Run 시작 확인(Codex QA).
  - 기존 저장이 있는 상태에서 PlayMode 테스트가 저장을 되돌리는지(이번 실행은 저장이 없었다).
  - Codex에 asmdef 도입과 패키지 추가 규칙 전달.

## 2026-12-14 사용자 결정: 카메라(AND-008) 보류 마감

- 사용자가 카메라 작업을 해결된 것으로 보고 넘어가기로 했다. 단위 3(AND-008, R-01 카메라 기준)은 구현하지 않고 보류 마감한다.
- 다시 열 조건. 실기기에서 로봇 일부가 화면 밖으로 잘리는 현상이 다시 보이면 [AND-008 처리 결정](../../../AndroidTestLog.md#and-008-처리-결정-1201)의 수정안으로 재개한다.

## 2026-12-14 회귀 테스트 보강 Plan (단위 1 본체)

- 사용자 합의 순서. 회귀 테스트 보강(지금) → Codex 결제 브랜치(`codex/iap-purchase-flow`) main 병합 → 클래스 분리(D2 (A) partial) → 서비스 인터페이스(D3 7개). 이번 구역은 첫 단계다. 게임 규칙 코드와 저장 형식은 바꾸지 않는다.
- 범위(EditMode).
  1. 보상 1회 지급. 같은 잔해 반복 타격, 레이저 관통, 연료통 연쇄, 보스 9칸, 보급 상자에서 대상마다 보상이 한 번만 확정되고 고철 증가가 지급 내역 합계와 같다. 청소 수 + 남은 잔해 = 스테이지 잔해 수.
  2. 보스 3종 규칙. 폐위성 낙하 시각·파편 2~3개, 정거장 보호막 구간(5.5~8초 주기)과 피해 배율, 화물선 드론 2개·최대 4개와 회복량, 제한 시간 연구.
  3. 진행 규칙. 처음 깬 스테이지에서만 칩·부품, 귀환 조건과 초기화·유지 항목, 연구 구매 비용과 최대 레벨, 같은 시드의 뽑기 결과 재현, 합치기.
  4. 저장 형식. git 기록의 형식 1·3·4·5·8·9 필드 구성으로 만든 JSON 고정본을 현재 형식으로 읽어 기대 값과 비교한다. 현재 형식 저장·읽기 왕복, 본 파일이 깨졌을 때 `.bak` 복원, 없는 배치 버전과 음수 배치 버전 거부. 사용자 저장은 건드리지 않도록 임시 폴더에서만 읽고 쓴다.
  5. 배치 고정. 1-1~4-5(지구 버전 0, 달 버전 0·1) 격자 요약의 해시를 고정해 의도하지 않은 배치 변경을 잡는다.
- 범위(PlayMode). 조작 없이 일정 시간 청소하는 동안 매 프레임 "청소 수 + 남은 잔해 = 스테이지 잔해 수", 같은 잔해 중복 제거 0회.
- 제외. 온라인·오프라인 일치 측정(D4)은 클래스 분리 뒤 별도로 한다. 클래스 분리·서비스 인터페이스·Codex 파일.
- 완료 기준. `Tools/run-tests.sh All -buildTarget Android` 전체 통과. 규칙 두 가지(같은 사격 중복 지급 방지, 처음 깬 스테이지 칩)를 임시로 깨면 해당 테스트가 실패하는 것을 확인하고 되돌린다. 테스트 뒤 사용자 저장 파일 변화 없음.

### 2026-12-14 회귀 테스트 보강 결과 (Editor)

- 실행. `Tools/run-tests.sh All -buildTarget Android`. EditMode 106개 중 100개 통과, 측정용 6개 건너뜀, 실패 0(28초). PlayMode 4개 통과(52초). 게임 코드와 저장 형식은 바꾸지 않았다.
- 새 테스트. `RewardOnceTests`(반복 타격, 관통, 연료통 두 개에 맞닿은 잔해, 보스 9칸, 보급 상자 첫 클리어·재클리어, 정산 중 청소 수 일치), `BossRuleTests`(보스 순환, 낙하 시각, 보호막 구간, 약점 연구, 체력 배율, 파편 2~3개와 파편 방호, 드론 2개·최대 4개·회복), `ProgressionRuleTests`(첫 클리어 칩·부품, 재클리어 0, 귀환 조건과 초기화·유지, 연구 비용·최대, 자동 강화, 뽑기 순서·시드 재현, 합치기), `SaveFormatTests`(형식 1·3·4·5·8 고정본, 배치 버전 -1·7 거부, 지구에 배치 버전 1 거부, 왕복, 깨진 본 파일 → 백업, 백업을 읽은 뒤 첫 저장이 백업을 지키는지), 배치 지문 25개(1-1~4-5 버전 0, 달 버전 1), PlayMode `OnlineRewardInvariantPlayTests`(4배속 12초 13,742프레임, 1-1에서 28개 청소하는 동안 매 프레임 일치). 공용 도우미는 `TestRuns`.
- 고정본 근거. 이전 형식 필드 구성은 git 기록에서 확인했다(형식 1 `c8e4abf`, 3 `6c02f0d`, 4 `aa2c28d`, 5 `a5b114c`, 8 `b56ec45`, 9 `d936961`). 형식 9는 `MoonChapterTests`에 있다.
- 일부러 깨 본 확인. 같은 사격 중복 타격 방지(`struck`)를 빼면 `BossTakesOneHitPerShotAcrossItsNineCells`가, 처음 깬 스테이지 조건을 빼면 `ReclearingGivesNoChips`가 실패했다. 두 변경은 되돌렸고 다시 실행해 통과를 확인했다. 연료통 공유 잔해 테스트는 잔해가 이미 제거되면 다시 지급되지 않는 구조라 `struck` 제거에는 반응하지 않는다.
- 사용자 저장. PlayMode 두 테스트는 `SaveSandbox`로 저장을 옮겨 두고 되돌린다. EditMode 저장 테스트는 임시 폴더만 쓴다.
- 남은 항목. 온라인 일치 PlayMode는 스테이지 전환 구간을 지나지 않았다(1-1 안). 온라인·오프라인 일치 측정(D4)은 클래스 분리 뒤 한다. 다음 순서는 Codex 결제 브랜치 병합 뒤 클래스 분리(D2 (A))다.


### 후속 보완 Plan
- AND-008·R-01을 다시 열고 카메라 보이는 영역에 가장자리 여유를 적용한다. 빠른 이동과 여러 화면비로 확인한다.
- 결과: 부드러운 추적 뒤 화면 가로와 HUD를 제외한 세로의 가장자리 1칸 여유를 적용했다. AND-008·R-01의 실기기 판정은 새 Android 빌드를 사용한다.
- Unity 6000.3.10f1 Android 대상 EditMode 428건 통과, 실패 0건, 건너뜀 35건. 실기기 화면 판정은 새 빌드에서 진행한다.

## 2026-12-23 작업 — 큰 클래스 파일 분리 재개

- 배경: 결제 브랜치를 병합해(`6963dfb`) 보류 조건이 풀렸다. 사용자 지시로 단위 2의 파일 분리를 진행한다.
- 범위(이번 회차):
  - D2(A)대로 `partial class` 파일만 나눈다. 동작, 이름, 접근 수준은 바꾸지 않는다.
  - 대상은 `CleanupPrototype.cs`(1,829줄)와 `CleanupHud.cs`(2,099줄)다. 메서드 묶음을 기능별 파일로 옮긴다.
    - 생성자, `Awake`·`Update` 같은 수명 주기 메서드, 필드 선언은 원래 파일에 남긴다.
    - 한 메서드가 길어도 메서드 안은 자르지 않는다. 그래서 "파일당 약 400줄"은 원래 파일에서 넘을 수 있다.
- 제외(별도 합의): 서비스 인터페이스 7종(D3)과 `UiBuild` 정적 클래스 추출. Codex 담당 코드(계정·저장·결제)와 경계가 겹쳐 사용자·Codex와 범위를 다시 합의한다.
- 순서:
  1. 기계적으로 옮기는 스크립트로 분리한다.
  2. 옮기기 전후로 멤버 시그니처 목록이 같은지 대조한다.
  3. EditMode·PlayMode 전체를 실행한다.
  4. 브랜치에 커밋한다.
  5. 사용자 지시가 있으면 main에 병합한다.
- 완료 기준:
  - 컴파일 오류 0.
  - EditMode 450/485, PlayMode 26/26으로 분리 전과 같다.
  - 원래 두 파일의 멤버가 하나도 빠지거나 중복되지 않는다. 대조 결과를 기록한다.
- Codex 알림: 병합 뒤 이 두 클래스를 고칠 때는 새 파일 위치를 본다. 파일 목록은 결과에 적는다.
- 결과(2026-12-23, Claude, 브랜치 `claude/happy-darwin-gdkxis`):
  - **줄 수:** `CleanupPrototype.cs` 1,829 → 533줄, `CleanupHud.cs` 2,099 → 697줄. 생성자와 `Awake`·`Update`가 길어 400줄을 넘는다.
  - **새 파일 14개:**
    - `CleanupPrototype`: `.Offline`(정산), `.Combat`(목표·발사), `.Stage`(스테이지·강화·연구·귀환·워프), `.Boss`(보스전), `.Weapons`(무기), `.View`(카메라·화면 오브젝트)
    - `CleanupHud`: `.Return`(귀환·복귀 요약), `.Strip`(띠·보스 타이머·안내), `.Refresh`(갱신), `.WeaponTab`, `.Tabs`, `.Layout`(안전 영역·UI 생성 함수), `.BossBar`, `.Missions`
  - **대조:** 옮기기 전후로 멤버 선언 935줄의 목록이 같다. 빈 줄과 파일 머리를 뺀 전체 코드 줄의 집합도 HEAD와 같다. 코드를 한 줄도 바꾸지 않았다.
  - **테스트:** EditMode 485개 중 450개 통과, 실패 0(Explicit 35개 제외). PlayMode 26/26. 분리 전과 같다. 컴파일 경고 두 건(`CleanupHud.Settings.cs` 도달 불가 코드, `chargeShown` 미사용)은 분리 전부터 있었다.
  - **남은 일:**
    - main 병합(사용자 지시 대기)
    - 서비스 인터페이스·`UiBuild` 추출(별도 합의)
- 2026-12-23: 사용자 지시로 main에 병합했다(`f6b082a`). Codex는 두 클래스를 고칠 때 새 partial 파일 위치(위 목록)를 본다.
- 2026-12-24 실기기(Note10, `6f0608a` 개발 빌드): 분리 뒤 저장 이어가기, 전투, 탭·창, 보스 실패·재도전, 화면 크기 세 가지를 확인했다. 분리 때문에 생긴 문제는 보이지 않았다. [12-24 실기기 테스트](../../../Test/2026-12/24/12-24-00-37-merged-main-and-destinations-device-test.md)
