using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>잔해 도감 창(12-26). 임무 창 업적 탭의 버튼으로 연다. 위쪽에 고른 칸의 설명과 보상, 아래에 묶음별 칸 목록.</summary>
    internal sealed partial class CleanupHud
    {
        private const int CollectionColumns = 5;
        private const float CollectionCellHeight = 88f;
        private const float CollectionHeaderHeight = 34f;
        // 업적 탭에서만 목록 위에 도감 버튼 자리를 낸다.
        private const float MissionListTop = 108f;
        private const float CollectionEntryHeight = 50f;
        private static readonly Color UnknownArt = new(0.02f, 0.04f, 0.07f, 0.85f);

        private Button collectionEntry;
        private TextMeshProUGUI collectionEntryLabel;
        private GameObject collectionOverlay;
        private Image collectionArt;
        private TextMeshProUGUI collectionName;
        private TextMeshProUGUI collectionText;
        private TextMeshProUGUI collectionProgress;
        private RectTransform collectionFill;
        private Button collectionClaim;
        private TextMeshProUGUI collectionClaimLabel;
        private Button collectionClaimAll;
        private TextMeshProUGUI collectionClaimAllLabel;
        private TextMeshProUGUI[] collectionHeaders;
        private (Button Button, Image Art, Image[] Steps, GameObject Mark)[] collectionCells;
        private RectTransform collectionFloat;
        private TextMeshProUGUI collectionFloatLabel;
        private float collectionFloatAge = -1f;
        private int collectionSelected;
        private float collectionTick;

        /// <summary>도감 보상 받기(칸 번호, 음수면 모두). 받은 외형 조각 수를 돌려준다.</summary>
        public Func<int, int> CollectionClaimed;

        public bool IsCollectionOpen => collectionOverlay && collectionOverlay.activeSelf;

        private void BuildCollectionEntry(RectTransform missionWindow)
        {
            (collectionEntry, _) = AddButton(missionWindow, "Collection button", Rail, OpenCollection);
            StretchRow((RectTransform)collectionEntry.transform, 1f, -MissionListTop - 44f, -MissionListTop - 2f, 14f);
            collectionEntryLabel = AddLabel(collectionEntry.transform, "", 17, Color.white, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            collectionEntry.gameObject.SetActive(false);
        }

        private void ShowCollectionEntry(bool show)
        {
            collectionEntry.gameObject.SetActive(show);
            missionScroll.viewport.offsetMax = new Vector2(0f, -MissionListTop - (show ? CollectionEntryHeight : 0f));
        }

        private void BuildCollectionWindow()
        {
            RectTransform dim = Overlay("Collection overlay", 0.7f);
            collectionOverlay = dim.gameObject;
            Button outside = dim.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(CloseCollection);

            RectTransform window = AddFrame("Collection window", dim);
            StretchRow(window, 0.5f, -330f, 320f, 20f);
            window.GetComponent<Image>().raycastTarget = true;
            AddLabel(window, "잔해 도감", 23, Color.white, TextAlignmentOptions.Left, 1f, -54f, -14f, bold: true).font = UiFonts.BoldOutline;
            (Button close, _) = AddButton(window, "Close collection", Rail, CloseCollection);
            PlaceTopRight((RectTransform)close.transform, 70f, -16f);
            AddLabel(close.transform, "닫기", 17, Muted, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            (collectionClaimAll, _) = AddButton(window, "Claim all collection", Mint, () => ClaimCollection(-1));
            PlaceTopRight((RectTransform)collectionClaimAll.transform, 104f, -92f);
            collectionClaimAllLabel = AddLabel(collectionClaimAll.transform, "모두 받기", 16, Ink, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);

            // 고른 칸.
            RectTransform detail = AddPanel("Collection detail", window, new Color(0.05f, 0.09f, 0.13f, 0.9f), UiArt.Button);
            StretchRow(detail, 1f, -202f, -62f, 14f);
            collectionArt = CollectionImage("Collection art", detail);
            RectTransform art = collectionArt.rectTransform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 1f);
            art.sizeDelta = new Vector2(92f, 92f);
            art.anchoredPosition = new Vector2(12f, -8f);
            collectionName = AddLabel(detail, "", 19, Color.white, TextAlignmentOptions.Left, 1f, -36f, -8f, bold: true);
            collectionText = AddLabel(detail, "", 14, Muted, TextAlignmentOptions.TopLeft, 1f, -96f, -38f);
            collectionText.textWrappingMode = TextWrappingModes.Normal;
            foreach (TextMeshProUGUI label in new[] { collectionName, collectionText })
            {
                label.rectTransform.offsetMin = new Vector2(116f, label.rectTransform.offsetMin.y);
                label.rectTransform.offsetMax = new Vector2(-12f, label.rectTransform.offsetMax.y);
            }
            collectionProgress = AddLabel(detail, "", 14, Gold, TextAlignmentOptions.Left, 0f, 18f, 42f, bold: true);
            collectionProgress.rectTransform.offsetMin = new Vector2(116f, 18f);
            collectionProgress.rectTransform.offsetMax = new Vector2(-108f, 42f);
            RectTransform bar = AddPanel("Collection bar", detail, new Color(0.1f, 0.16f, 0.22f, 1f));
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(1f, 0f);
            bar.offsetMin = new Vector2(116f, 10f);
            bar.offsetMax = new Vector2(-108f, 16f);
            collectionFill = AddPanel("Collection bar fill", bar, Mint);
            collectionFill.anchorMin = Vector2.zero;
            collectionFill.anchorMax = new Vector2(0f, 1f);
            collectionFill.offsetMin = collectionFill.offsetMax = Vector2.zero;
            (collectionClaim, _) = AddButton(detail, "Claim collection", Mint, () => ClaimCollection(collectionSelected));
            var claimRect = (RectTransform)collectionClaim.transform;
            claimRect.anchorMin = claimRect.anchorMax = claimRect.pivot = new Vector2(1f, 0f);
            claimRect.sizeDelta = new Vector2(88f, 38f);
            claimRect.anchoredPosition = new Vector2(-10f, 8f);
            collectionClaimLabel = AddLabel(claimRect, "", 16, Ink, TextAlignmentOptions.Center, 0.5f, -19f, 19f, bold: true);

            BuildCollectionList(window);

            collectionFloat = MakeRect("Collection reward float", window);
            collectionFloat.anchorMin = collectionFloat.anchorMax = new Vector2(0.5f, 1f);
            collectionFloat.sizeDelta = new Vector2(260f, 40f);
            collectionFloatLabel = AddLabel(collectionFloat, "", 26, Gold, TextAlignmentOptions.Center, 0.5f, -20f, 20f);
            collectionFloatLabel.font = UiFonts.BoldOutline;
            collectionFloat.gameObject.SetActive(false);
            collectionOverlay.SetActive(false);
        }

        private static void PlaceTopRight(RectTransform rect, float width, float x)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(width, 36f);
            rect.anchoredPosition = new Vector2(x, -14f);
        }

        private static Image CollectionImage(string name, RectTransform parent)
        {
            Image image = MakeRect(name, parent).gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private void BuildCollectionList(RectTransform window)
        {
            RectTransform viewport = MakeRect("Collection viewport", window);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, 14f);
            viewport.offsetMax = new Vector2(-12f, -208f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            RectTransform list = MakeRect("Collection list", viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;

            var entries = CleanupCollection.All;
            collectionHeaders = new TextMeshProUGUI[CleanupCollection.GroupNames.Length];
            collectionCells = new (Button, Image, Image[], GameObject)[entries.Count];
            float top = 0f;
            for (int g = 0; g < collectionHeaders.Length; g++)
            {
                collectionHeaders[g] = AddLabel(list, "", 16, Lilac, TextAlignmentOptions.Left, 1f, top - CollectionHeaderHeight + 4f, top - 4f, bold: true);
                top -= CollectionHeaderHeight;
                int column = 0;
                for (int i = 0; i < entries.Count; i++)
                {
                    if ((int)entries[i].Group != g)
                        continue;
                    if (column == CollectionColumns)
                    {
                        column = 0;
                        top -= CollectionCellHeight;
                    }
                    collectionCells[i] = CollectionCell(list, i, column++, top);
                }
                top -= CollectionCellHeight + 6f;
            }
            list.sizeDelta = new Vector2(0f, -top);
        }

        private (Button, Image, Image[], GameObject) CollectionCell(RectTransform list, int index, int column, float top)
        {
            (Button button, _) = AddButton(list, "Collection cell " + index, Rail, () => SelectCollection(index));
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(column / (float)CollectionColumns, 1f);
            rect.anchorMax = new Vector2((column + 1) / (float)CollectionColumns, 1f);
            rect.offsetMin = new Vector2(3f, top - CollectionCellHeight + 3f);
            rect.offsetMax = new Vector2(-3f, top - 3f);
            Image art = CollectionImage("Art", rect);
            art.rectTransform.anchorMin = Vector2.zero;
            art.rectTransform.anchorMax = Vector2.one;
            art.rectTransform.offsetMin = new Vector2(12f, 18f);
            art.rectTransform.offsetMax = new Vector2(-12f, -5f);
            // 채운 단계 표시 세 칸.
            var steps = new Image[CleanupCollection.StepCount];
            for (int s = 0; s < steps.Length; s++)
            {
                RectTransform pip = AddPanel("Step", rect, Muted);
                pip.anchorMin = pip.anchorMax = new Vector2(0.5f, 0f);
                pip.sizeDelta = new Vector2(14f, 5f);
                pip.anchoredPosition = new Vector2((s - 1) * 18f, 11f);
                steps[s] = pip.GetComponent<Image>();
                steps[s].raycastTarget = false;
            }
            RectTransform mark = AddPanel("Claim mark", rect, Short, UiArt.Button);
            mark.anchorMin = mark.anchorMax = mark.pivot = Vector2.one;
            mark.sizeDelta = new Vector2(22f, 22f);
            mark.anchoredPosition = new Vector2(-2f, -2f);
            mark.GetComponent<Image>().raycastTarget = false;
            TextMeshProUGUI bang = AddLabel(mark, "!", 15, Color.white, TextAlignmentOptions.Center, 0.5f, -11f, 11f, bold: true);
            bang.rectTransform.offsetMin = new Vector2(0f, -11f);
            bang.rectTransform.offsetMax = new Vector2(0f, 11f);
            return (button, art, steps, mark.gameObject);
        }

        public void OpenCollection()
        {
            if (!collectionOverlay || lastRun == null)
                return;
            // 받을 것이 있으면 그 칸을 먼저 보여 준다.
            for (int i = 0; i < collectionCells.Length; i++)
                if (lastRun.Collection.CanClaim(i))
                {
                    collectionSelected = i;
                    break;
                }
            collectionOverlay.SetActive(true);
            RefreshCollection(lastRun);
        }

        public void CloseCollection()
        {
            if (collectionOverlay)
                collectionOverlay.SetActive(false);
            if (collectionFloat)
                collectionFloat.gameObject.SetActive(false);
            collectionFloatAge = -1f;
        }

        private void SelectCollection(int index)
        {
            collectionSelected = index;
            RefreshCollection(lastRun);
        }

        private void ClaimCollection(int index)
        {
            int fragments = CollectionClaimed?.Invoke(index) ?? 0;
            if (fragments <= 0)
                return;
            collectionFloatLabel.text = $"{UiIcons.Fragment}+{CleanupNumber.Format(fragments)}";
            collectionFloat.gameObject.SetActive(true);
            collectionFloatAge = 0f;
        }

        private void TickCollection(float delta)
        {
            if (!IsCollectionOpen || lastRun == null)
                return;
            if (collectionFloatAge >= 0f)
            {
                collectionFloatAge += delta;
                float t = collectionFloatAge / 1.1f;
                collectionFloat.anchoredPosition = new Vector2(0f, -190f + 50f * t);
                collectionFloatLabel.alpha = Mathf.Clamp01((1f - t) * 3f);
                if (t >= 1f)
                {
                    collectionFloatAge = -1f;
                    collectionFloat.gameObject.SetActive(false);
                }
            }
            // 창이 열려 있어도 청소는 이어지므로 개수를 조금씩 새로 그린다.
            if ((collectionTick -= delta) > 0f)
                return;
            RefreshCollection(lastRun);
        }

        private void RefreshCollection(CleanupRun run)
        {
            CleanupCollection collection = run.Collection;
            if (collectionEntry.gameObject.activeInHierarchy)
            {
                int registered = 0;
                for (int g = 0; g < CleanupCollection.GroupNames.Length; g++)
                    registered += collection.RegisteredCount((CollectionGroup)g);
                collectionEntryLabel.text = $"잔해 도감  <color=#A8C7DE>{registered} / {CleanupCollection.All.Count}</color>" +
                    (collection.AnyClaimable ? "  <color=#FFD66B>!</color>" : "");
            }
            if (!IsCollectionOpen)
                return;
            collectionTick = 0.5f;
            for (int g = 0; g < collectionHeaders.Length; g++)
                collectionHeaders[g].text = $"{CleanupCollection.GroupNames[g]}  <color=#A8C7DE>" +
                    $"{collection.RegisteredCount((CollectionGroup)g)} / {CleanupCollection.GroupSize((CollectionGroup)g)}</color>";
            for (int i = 0; i < collectionCells.Length; i++)
            {
                var cell = collectionCells[i];
                PaintCollectionArt(cell.Art, i, collection.IsRegistered(i));
                ((Image)cell.Button.targetGraphic).color = i == collectionSelected ? new Color(0.2f, 0.42f, 0.4f) : Rail;
                int reached = collection.Reached(i);
                for (int s = 0; s < cell.Steps.Length; s++)
                    cell.Steps[s].color = s < reached ? Gold : UnknownArt;
                cell.Mark.SetActive(collection.CanClaim(i));
            }

            CollectionEntry entry = CleanupCollection.All[collectionSelected];
            bool known = collection.IsRegistered(collectionSelected);
            PaintCollectionArt(collectionArt, collectionSelected, known);
            collectionName.text = known ? entry.Name : "아직 만나지 못했어요";
            collectionName.color = known ? Color.white : Muted;
            collectionText.text = known && entry.Group == CollectionGroup.Visitor
                ? CleanupVisitors.StoriesSoFar(collectionSelected - CleanupCollection.IndexOf(CleanupVisitors.All[0].Id), collection.Count(collectionSelected))
                : known ? $"{entry.Description}\n<color=#6F8FA8>{entry.Place}</color>" : $"나오는 곳 · {entry.Place}";
            int step = collection.Claimed(collectionSelected);
            int count = collection.Count(collectionSelected);
            string unit = entry.Group is CollectionGroup.Boss or CollectionGroup.Visitor ? "번" : "개";
            bool done = step == CleanupCollection.StepCount;
            int target = done ? count : entry.Targets[step];
            collectionProgress.text = done
                ? $"모두 채웠어요 · {CleanupNumber.Format(count)}{unit}"
                : $"{CleanupNumber.Format(count)} / {CleanupNumber.Format(target)}{unit} · {UiIcons.Fragments(CleanupCollection.Reward(step))}";
            collectionFill.anchorMax = new Vector2(done ? 1f : Mathf.Clamp01(count / (float)target), 1f);
            bool ready = collection.CanClaim(collectionSelected);
            PaintCollectionButton(collectionClaim, collectionClaimLabel, ready);
            collectionClaimLabel.text = ready ? "받기" : done ? "완료" : "진행 중";
            PaintCollectionButton(collectionClaimAll, collectionClaimAllLabel, collection.AnyClaimable);
        }

        private static void PaintCollectionButton(Button button, TextMeshProUGUI label, bool ready)
        {
            button.interactable = ready;
            ((Image)button.targetGraphic).color = ready ? Mint : Rail;
            label.color = ready ? Ink : Muted;
        }

        private static void PaintCollectionArt(Image image, int index, bool known)
        {
            image.sprite = CleanupCollection.All[index].Art();
            image.enabled = image.sprite;
            image.color = known ? Color.white : UnknownArt;
        }
    }
}
