#!/usr/bin/env bash
# Unity Test Framework 테스트를 batchmode로 실행하고 결과를 요약한다(Linux 클라우드 컨테이너용).
#
#   Tools/run-tests.sh [EditMode|PlayMode|All] [Unity 추가 인자...]
#
#   예) Tools/run-tests.sh                      # EditMode와 PlayMode 모두
#       Tools/run-tests.sh EditMode -testFilter OfflineSettlementTests
#
# 결과 XML과 로그는 SJC_TEST_OUT(없으면 임시 폴더)에 쓴다. 실패·컴파일 오류가 있으면 0이 아닌 값으로 끝난다.
# Windows에서는 Unity의 Window > General > Test Runner를 쓴다(기술서 9. 검증).
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
MODE="${1:-All}"
[ $# -gt 0 ] && shift
case "$MODE" in
  EditMode | PlayMode) PLATFORMS=("$MODE") ;;
  All) PLATFORMS=(EditMode PlayMode) ;;
  *) echo "사용법: $0 [EditMode|PlayMode|All] [Unity 추가 인자...]" >&2; exit 64 ;;
esac

VERSION="$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
UNITY="${UNITY_EDITOR:-/opt/unity/$VERSION/Editor/Unity}"
if [ ! -x "$UNITY" ]; then
  echo "Unity $VERSION을 찾지 못했다: $UNITY (UNITY_EDITOR로 경로를 지정할 수 있다)" >&2
  exit 69
fi

OUT="${SJC_TEST_OUT:-$(mktemp -d -t sjc-tests-XXXXXX)}"
mkdir -p "$OUT"

# Test Framework가 -testResults와 별도로 persistentDataPath에도 TestResults.xml을 쓰므로 실행 뒤 지운다.
COMPANY="$(sed -n 's/^  companyName: //p' "$ROOT/ProjectSettings/ProjectSettings.asset" | tr -d '\r')"
PRODUCT="$(sed -n 's/^  productName: //p' "$ROOT/ProjectSettings/ProjectSettings.asset" | tr -d '\r')"
DATA_DIR="$HOME/.config/unity3d/$COMPANY/$PRODUCT"
had_data_results=0; [ -e "$DATA_DIR/TestResults.xml" ] && had_data_results=1
had_template=0; [ -e "$ROOT/ProjectSettings/SceneTemplateSettings.json" ] && had_template=1

cleanup() {
  pkill -9 -f Unity.ILPP.Runner 2>/dev/null
  pkill -9 -f UnityAutoQuitter 2>/dev/null
  # Editor가 폰트 에셋을 다시 쓰는 경우가 있어 되돌린다.
  git -C "$ROOT" checkout -- Assets/Art/Fonts 2>/dev/null
  [ $had_data_results -eq 0 ] && rm -f "$DATA_DIR/TestResults.xml"
  [ $had_template -eq 0 ] && rm -f "$ROOT/ProjectSettings/SceneTemplateSettings.json"
}
trap cleanup EXIT

status=0
for platform in "${PLATFORMS[@]}"; do
  xml="$OUT/$platform.xml"
  log="$OUT/$platform.log"
  rm -f "$xml"
  started=$(date +%s)
  xvfb-run -a "$UNITY" -batchmode -projectPath "$ROOT" -runTests -testPlatform "$platform" \
    -testResults "$xml" -logFile "$log" "$@" >/dev/null 2>&1
  code=$?
  seconds=$(( $(date +%s) - started ))
  if [ ! -s "$xml" ]; then
    echo "[$platform] 결과 XML 없음(exit $code, ${seconds}s). 로그: $log"
    grep -E "error CS[0-9]+|Scripts have compiler errors|another Unity instance" "$log" | sort -u | head -20
    status=1
    continue
  fi
  run_line="$(grep -o '<test-run [^>]*' "$xml" | head -1)"
  attr() { echo "$run_line" | grep -o " $1=\"[^\"]*\"" | cut -d'"' -f2; }
  echo "[$platform] $(attr result): 전체 $(attr total), 통과 $(attr passed), 실패 $(attr failed), 건너뜀 $(attr skipped) (${seconds}s, exit $code)"
  # 실패한 테스트 이름을 보여 준다.
  grep -o '<test-case [^>]*result="Failed"[^>]*' "$xml" | grep -o ' fullname="[^"]*"' | cut -d'"' -f2 | sed 's/^/  실패: /'
  [ "$code" -ne 0 ] && status=1
done
echo "결과 XML과 로그: $OUT"
exit $status
