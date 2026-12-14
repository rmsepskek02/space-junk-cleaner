using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 연구 탭 묶음 접기(12-14 4단계). 묶음 머리줄(공격 · 무기 특화 · 자원 · 보스 대응 · 편의) 아래에 열린 연구만 놓는다.
    /// 아직 열리지 않은 연구(진행에 따라 단계적으로 열림)는 숨기고, 연구가 하나도 없는 묶음은 머리줄도 숨긴다.
    /// 무기 특성 연구는 무기를 가졌으면 Lv.9 전에도 잠긴 줄로 보인다(12-15).
    /// 살 수 있는 연구가 있는 묶음 머리줄에 "!"를 단다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float ResearchHeaderHeight = 36f;
        private RectTransform researchList;
        private readonly RectTransform[] researchRoots = new RectTransform[CleanupResearch.Count];
        private readonly (RectTransform Rect, TextMeshProUGUI Label, TextMeshProUGUI State)[] researchHeaders =
            new (RectTransform, TextMeshProUGUI, TextMeshProUGUI)[CleanupResearch.Groups.Length];
        private readonly bool[] researchCollapsed = new bool[CleanupResearch.Groups.Length];

        private void ToggleResearchGroup(int group)
        {
            researchCollapsed[group] = !researchCollapsed[group];
            if (lastRun != null)
                RefreshResearchLayout(lastRun);
        }

        /// <summary>검증용. 묶음이 접혀 있는가.</summary>
        public bool ResearchGroupCollapsed(int group) => researchCollapsed[group];

        private void RefreshResearchLayout(CleanupRun run)
        {
            if (!researchList)
                return;
            float y = -2f;
            for (int g = 0; g < CleanupResearch.Groups.Length; g++)
            {
                string group = CleanupResearch.Groups[g];
                int shown = 0;
                bool buyable = false;
                foreach (ResearchKind kind in CleanupResearch.All)
                    if (CleanupResearch.Group(kind) == group && run.ResearchVisible(kind))
                    {
                        shown++;
                        buyable |= run.CanBuyResearch(kind);
                    }
                var header = researchHeaders[g];
                header.Rect.gameObject.SetActive(shown > 0);
                if (shown > 0)
                {
                    header.Rect.offsetMin = new Vector2(8f, y - ResearchHeaderHeight + 4f);
                    header.Rect.offsetMax = new Vector2(-8f, y);
                    header.Label.text = buyable ? $"{group}  <color=#FFD66B>!</color>" : group;
                    header.State.text = researchCollapsed[g] ? $"펼치기 ({shown})" : "접기";
                    y -= ResearchHeaderHeight;
                }
                for (int i = 0; i < CleanupResearch.All.Length; i++)
                {
                    ResearchKind kind = CleanupResearch.All[i];
                    if (CleanupResearch.Group(kind) != group)
                        continue;
                    bool visible = shown > 0 && !researchCollapsed[g] && run.ResearchVisible(kind);
                    researchRoots[i].gameObject.SetActive(visible);
                    if (!visible)
                        continue;
                    researchRoots[i].anchoredPosition = new Vector2(0f, y);
                    y -= ResearchRowHeight;
                }
            }
            researchList.sizeDelta = new Vector2(0f, -y + 6f);
        }
    }
}
