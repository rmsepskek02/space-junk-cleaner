using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 귀환 확인 창의 워프 출발지 선택(12-15). 워프 좌표 연구로 2챕터 이상을 고를 수 있을 때만 보인다.
    /// ◀ ▶로 1챕터부터 열린 최대 챕터까지 고르고, 건너뛰는 스테이지 칩 중 돌려받는 양과 출발 고철을 보여 준다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float WarpExtraHeight = 100f;
        private RectTransform confirmFrame;
        private RectTransform confirmResetBox;
        private RectTransform confirmKeepBox;
        private TextMeshProUGUI confirmResetBody;
        private GameObject warpRow;
        private TextMeshProUGUI warpPlace;
        private TextMeshProUGUI warpLoss;
        private Button warpPrevious;
        private Button warpNext;
        private CleanupRun warpRun;

        /// <summary>귀환 확인 창에서 고른 출발 챕터. 워프를 쓸 수 없으면 1.</summary>
        public int SelectedWarpChapter { get; private set; } = 1;

        private void BuildWarpSelector(RectTransform confirm)
        {
            RectTransform row = MakeRect("Warp row", confirm);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.offsetMin = new Vector2(20f, -244f);
            row.offsetMax = new Vector2(-20f, -146f);
            warpRow = row.gameObject;

            (warpPrevious, _) = AddButton(row, "Warp previous", Rail, () => StepWarp(-1));
            PlaceWarpArrow((RectTransform)warpPrevious.transform, 0f);
            AddLabel(warpPrevious.transform, "◀", 20, Color.white, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            (warpNext, _) = AddButton(row, "Warp next", Rail, () => StepWarp(1));
            PlaceWarpArrow((RectTransform)warpNext.transform, 1f);
            AddLabel(warpNext.transform, "▶", 20, Color.white, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);

            warpPlace = AddLabel(row, "", 19, Color.white, TextAlignmentOptions.Center, 1f, -40f, 0f, bold: true);
            warpPlace.rectTransform.offsetMin = new Vector2(56f, -40f);
            warpPlace.rectTransform.offsetMax = new Vector2(-56f, 0f);
            warpLoss = AddLabel(row, "", 14, Muted, TextAlignmentOptions.Center, 1f, -96f, -46f);
            warpLoss.textWrappingMode = TextWrappingModes.Normal;
            warpRow.SetActive(false);
        }

        private static void PlaceWarpArrow(RectTransform rect, float x)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(x, 1f);
            rect.sizeDelta = new Vector2(48f, 40f);
            rect.anchoredPosition = Vector2.zero;
        }

        private void OpenWarpSelector(CleanupRun run)
        {
            warpRun = run;
            SelectedWarpChapter = run.DefaultWarpChapter;
            RefreshWarpSelector(run);
        }

        private void StepWarp(int step)
        {
            if (warpRun == null)
                return;
            SelectedWarpChapter = Mathf.Clamp(SelectedWarpChapter + step, 1, warpRun.MaxWarpChapter);
            RefreshWarpSelector(warpRun);
        }

        private void RefreshWarpSelector(CleanupRun run)
        {
            warpRun = run;
            int max = run.MaxWarpChapter;
            bool shown = max > 1;
            SelectedWarpChapter = Mathf.Clamp(SelectedWarpChapter, 1, max);
            int chapter = SelectedWarpChapter;
            if (warpRow.activeSelf != shown)
            {
                warpRow.SetActive(shown);
                float extra = shown ? WarpExtraHeight * 0.5f : 0f;
                confirmFrame.offsetMin = new Vector2(confirmFrame.offsetMin.x, -180f - extra);
                confirmFrame.offsetMax = new Vector2(confirmFrame.offsetMax.x, 180f + extra);
                float down = shown ? WarpExtraHeight : 0f;
                foreach (RectTransform box in new[] { confirmResetBox, confirmKeepBox })
                {
                    box.offsetMin = new Vector2(box.offsetMin.x, -258f - down);
                    box.offsetMax = new Vector2(box.offsetMax.x, -152f - down);
                }
            }
            confirmResetBody.text = $"스테이지 {chapter}-1부터\n고철 · 강화 레벨";
            if (!shown)
                return;

            warpPrevious.interactable = chapter > 1;
            warpNext.interactable = chapter < max;
            warpPlace.text = WarpPlaceText(chapter);
            warpLoss.text = WarpLossText(run, chapter);
        }

        /// <summary>출발지 이름. 목적지 챕터는 이름을 붙인다. 예: "출발  4-1 달 · 폐기 기지".</summary>
        public static string WarpPlaceText(int chapter)
        {
            string name = new StageInfo(CleanupWarp.StartStage(chapter)).ChapterName;
            return string.IsNullOrEmpty(name) ? $"출발  {chapter}-1" : $"출발  {chapter}-1 {name}";
        }

        /// <summary>건너뛰는 칩·돌려받는 칩과 출발 고철. 1-1이면 비운다.</summary>
        public static string WarpLossText(CleanupRun run, int chapter)
        {
            if (chapter <= 1)
                return "처음부터 출발해요";
            (int missed, int recovered) = run.WarpChips(chapter);
            int percent = Mathf.RoundToInt((float)(run.Research.WarpRecovery * 100d));
            string chips = recovered <= 0 ? $"건너뛴 스테이지 칩 {missed}개를 받지 못해요" :
                recovered >= missed ? $"건너뛴 스테이지 칩 {missed}개를 모두 받아요(좌표 기록 {percent}%)" :
                $"건너뛴 스테이지 칩 {missed}개 중 {recovered}개만 받아요(좌표 기록 {percent}%)";
            return $"<color=#FF8C99>{chips}</color>\n출발 고철 {CleanupNumber.Format(run.WarpStartScrap(chapter))}";
        }
    }
}
