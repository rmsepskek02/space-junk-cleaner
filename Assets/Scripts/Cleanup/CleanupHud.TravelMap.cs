using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 여행 지도. 마지막 목적지의 보스를 처음 격파한 뒤 한 번 띄운다.
    /// 지나온 목적지를 아래(지구 주변)에서 위(마지막 목적지)로 잇고, 맨 위에 다음 목적지를 "준비 중"으로 흐리게 둔다.
    /// 태양계를 벗어난 뒤에는 "태양계 밖"과 "태양계" 두 쪽으로 나눈다(12-27).
    /// 열려 있어도 뒤에서 자동 청소는 이어진다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        // 줄 높이. 화면에 들어가는 만큼 아이콘과 함께 키우고, 낮은 화면에서는 줄인다.
        private const float MapRowMin = 30f;
        private const float MapRowMax = 50f;
        private const float MapBottom = 128f;
        private const float MapScreenGap = 24f;
        private const float MapIconMax = 48f;
        private static readonly Color MapNextTint = new(0.42f, 0.5f, 0.58f);
        private const float MapTop = 106f;
        private const float MapDotX = 64f;
        private const float MapTabs = 40f;
        private const float MapRowWide = 64f;
        private GameObject travelMap;

        public bool IsTravelMapOpen => travelMap;

        /// <summary>다른 창이 열려 있지 않아 여행 지도를 띄울 수 있는가.</summary>
        public bool CanShowTravelMap => CanShowUpdateNotice && !IsOfflineRewardDelivering && !IsTravelMapOpen && !IsChallengeOpen && !IsShopOpen && !IsOddsOpen;

        /// <summary>next가 없으면 여정의 끝이다. beyond는 stops 뒤쪽에서 태양계 밖에 있는 목적지 수. 있으면 "태양계 밖"과 "태양계" 두 쪽으로 나누고 앞쪽을 먼저 보인다.</summary>
        public void ShowTravelMap(IReadOnlyList<string> stops, string next, string note, int beyond = 0)
        {
            if (travelMap)
                Object.Destroy(travelMap);
            RectTransform overlay = Overlay("Travel map overlay", 0.75f);
            travelMap = overlay.gameObject;
            int solar = stops.Count - beyond;
            float top = MapTop + (beyond > 0 ? MapTabs : 0f);
            // 두 쪽 가운데 긴 쪽에 맞춘다. 태양계 밖 쪽은 다음 목적지와 맨 아래 "태양계" 줄이 더 있다.
            int rows = beyond > 0 ? Mathf.Max(solar, beyond + 2) : solar + 1;
            float rowHeight = Mathf.Clamp((overlay.rect.height - MapScreenGap - top - MapBottom) / rows, MapRowMin, MapRowMax);
            float height = top + rows * rowHeight + MapBottom;
            TravelMapArt art = TravelMapArt.Load();
            RectTransform panel = AddFrame("Travel map", overlay);
            StretchRow(panel, 0.5f, -height / 2f, height / 2f, 28f);
            AddLabel(panel, "여행 지도", 26, Color.white, TextAlignmentOptions.Center, 1f, -58f, -16f, bold: true);
            AddLabel(panel, next == null ? "새 주소에 도착했어요!" : $"{stops[stops.Count - 1]}까지 청소 완료!", 18, Gold, TextAlignmentOptions.Center,
                1f, -88f, -60f, bold: true);

            var near = new List<(string, Color, Color, bool, Sprite, Sprite, Color)>();
            var far = new List<(string, Color, Color, bool, Sprite, Sprite, Color)>();
            if (next != null)
                (beyond > 0 ? far : near).Add(($"{next} · 준비 중", new Color(Muted.r, Muted.g, Muted.b, 0.55f), Rail, false,
                    art ? art.Icon(next) : null, null, MapNextTint));
            for (int i = stops.Count - 1; i >= 0; i--)
            {
                bool last = i == stops.Count - 1;
                (i >= solar ? far : near).Add((stops[i], last ? Gold : Color.white, last ? Gold : Mint, last,
                    art ? art.Icon(stops[i]) : null, last && art ? art.Here : null, Color.white));
            }
            RectTransform nearPage = AddMapPage(panel, "Solar page", near, top, rows * rowHeight);
            if (beyond > 0)
            {
                far.Add(("태양계", Color.white, Mint, false, art ? art.Icon("태양계") : null, null, Color.white));
                RectTransform farPage = AddMapPage(panel, "Beyond page", far, top, rows * rowHeight);
                (Button farTab, Image farImage) = AddButton(panel, "Beyond tab", Mint, () => { });
                (Button nearTab, Image nearImage) = AddButton(panel, "Solar tab", Rail, () => { });
                PlaceMapTab(farTab, 0f, 0.5f, 20f, 4f);
                PlaceMapTab(nearTab, 0.5f, 1f, 4f, 20f);
                TextMeshProUGUI farLabel = AddLabel(farTab.transform, "태양계 밖", 17, Ink, TextAlignmentOptions.Center, 0.5f, -17f, 17f, bold: true);
                TextMeshProUGUI nearLabel = AddLabel(nearTab.transform, "태양계", 17, Color.white, TextAlignmentOptions.Center, 0.5f, -17f, 17f, bold: true);
                void Turn(bool outside)
                {
                    farPage.gameObject.SetActive(outside);
                    nearPage.gameObject.SetActive(!outside);
                    farImage.color = outside ? Mint : Rail;
                    nearImage.color = outside ? Rail : Mint;
                    farLabel.color = outside ? Ink : Color.white;
                    nearLabel.color = outside ? Color.white : Ink;
                }
                farTab.onClick.AddListener(() => Turn(true));
                nearTab.onClick.AddListener(() => Turn(false));
                Turn(true);
            }

            float noteTop = -top - rows * rowHeight - 6f;
            AddLabel(panel, note, 15, Muted,
                TextAlignmentOptions.Center, 1f, noteTop - 44f, noteTop);

            (Button close, _) = AddButton(panel, "Close travel map", Mint, CloseTravelMap);
            StretchRow((RectTransform)close.transform, 0f, 15f, 65f, 20f);
            AddLabel(close.transform, "순찰 시작", 22, Ink, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
        }

        private static void PlaceMapTab(Button tab, float from, float to, float left, float right)
        {
            var rect = (RectTransform)tab.transform;
            rect.anchorMin = new Vector2(from, 1f);
            rect.anchorMax = new Vector2(to, 1f);
            rect.offsetMin = new Vector2(left, -MapTop - 32f);
            rect.offsetMax = new Vector2(-right, -MapTop + 6f);
        }

        // 한 쪽: 경로 선과 목적지 줄(위에서 아래로).
        private static RectTransform AddMapPage(RectTransform panel, string name, List<(string Name, Color Text, Color Dot, bool Bold, Sprite Icon, Sprite Here, Color Tint)> rows, float top, float room)
        {
            // 목적지가 적은 쪽은 줄 사이를 넓혀 빈자리를 줄인다.
            float rowHeight = Mathf.Min(MapRowWide, room / rows.Count);
            var page = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(panel, false);
            page.anchorMin = Vector2.zero;
            page.anchorMax = Vector2.one;
            page.offsetMin = page.offsetMax = Vector2.zero;
            RectTransform line = AddPanel("Route", page, new Color(Muted.r, Muted.g, Muted.b, 0.35f));
            line.anchorMin = line.anchorMax = new Vector2(0f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(4f, (rows.Count - 1) * rowHeight);
            line.anchoredPosition = new Vector2(MapDotX, -top - rowHeight / 2f);
            for (int row = 0; row < rows.Count; row++)
                AddMapStop(page, -top - row * rowHeight - rowHeight / 2f, rowHeight, rows[row].Name, rows[row].Text, rows[row].Dot, rows[row].Bold,
                    rows[row].Icon, rows[row].Here, rows[row].Tint);
            return page;
        }

        private void CloseTravelMap()
        {
            Object.Destroy(travelMap);
            travelMap = null;
        }

        // 목적지 한 줄. 아이콘이 없으면 점으로 그린다. here는 막 도착한 곳에만 준다.
        private static void AddMapStop(RectTransform panel, float center, float rowHeight, string name, Color text, Color dot, bool bold,
            Sprite icon, Sprite here, Color tint)
        {
            float labelLeft = MapDotX + 22f;
            if (icon)
            {
                float size = Mathf.Min(MapIconMax, rowHeight - 6f);
                if (here)
                    AddMapIcon(panel, here, center, size * 1.22f, Gold);
                AddMapIcon(panel, icon, center, size, tint);
                labelLeft = MapDotX + size / 2f + 12f;
            }
            else
            {
                RectTransform mark = AddPanel("Stop", panel, dot, UiArt.Button);
                mark.anchorMin = mark.anchorMax = new Vector2(0f, 1f);
                mark.pivot = new Vector2(0.5f, 0.5f);
                mark.sizeDelta = new Vector2(16f, 16f);
                mark.anchoredPosition = new Vector2(MapDotX, center);
            }
            TextMeshProUGUI label = AddLabel(panel, name, 18, text, TextAlignmentOptions.Left, 1f,
                center - 15f, center + 15f, bold);
            label.rectTransform.offsetMin = new Vector2(labelLeft, label.rectTransform.offsetMin.y);
        }

        private static void AddMapIcon(RectTransform panel, Sprite sprite, float center, float size, Color tint)
        {
            RectTransform rect = AddIcon(panel, sprite, new Vector2(0f, 1f), new Vector2(MapDotX, center));
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.GetComponent<Image>().color = tint;
        }
    }
}
