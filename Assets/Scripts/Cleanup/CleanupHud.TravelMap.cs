using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 여행 지도. 해왕성 외곽 관측 기지를 처음 격파한 뒤 한 번 띄운다.
    /// 지나온 목적지를 아래(지구 주변)에서 위(해왕성)로 잇고, 맨 위에 다음 목적지를 "준비 중"으로 흐리게 둔다.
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
        private GameObject travelMap;

        public bool IsTravelMapOpen => travelMap;

        /// <summary>다른 창이 열려 있지 않아 여행 지도를 띄울 수 있는가.</summary>
        public bool CanShowTravelMap => CanShowUpdateNotice && !IsOfflineRewardDelivering && !IsTravelMapOpen && !IsShopOpen && !IsOddsOpen;

        public void ShowTravelMap(IReadOnlyList<string> stops, string next)
        {
            if (travelMap)
                Object.Destroy(travelMap);
            RectTransform overlay = Overlay("Travel map overlay", 0.75f);
            travelMap = overlay.gameObject;
            int rows = stops.Count + 1;
            float rowHeight = Mathf.Clamp((overlay.rect.height - MapScreenGap - MapTop - MapBottom) / rows, MapRowMin, MapRowMax);
            float height = MapTop + rows * rowHeight + MapBottom;
            TravelMapArt art = TravelMapArt.Load();
            RectTransform panel = AddFrame("Travel map", overlay);
            StretchRow(panel, 0.5f, -height / 2f, height / 2f, 28f);
            AddLabel(panel, "여행 지도", 26, Color.white, TextAlignmentOptions.Center, 1f, -58f, -16f, bold: true);
            AddLabel(panel, $"{stops[stops.Count - 1]}까지 청소 완료!", 18, Gold, TextAlignmentOptions.Center,
                1f, -88f, -60f, bold: true);

            // 경로 선. 첫 점(다음 목적지)부터 마지막 점(지구 주변)까지 잇는다.
            RectTransform line = AddPanel("Route", panel, new Color(Muted.r, Muted.g, Muted.b, 0.35f));
            line.anchorMin = line.anchorMax = new Vector2(0f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(4f, (rows - 1) * rowHeight);
            line.anchoredPosition = new Vector2(MapDotX, -MapTop - rowHeight / 2f);

            AddMapStop(panel, 0, rowHeight, $"{next} · 준비 중", new Color(Muted.r, Muted.g, Muted.b, 0.55f), Rail, bold: false,
                art ? art.Icon(next) : null, null, MapNextTint);
            for (int i = stops.Count - 1, row = 1; i >= 0; i--, row++)
            {
                bool last = i == stops.Count - 1;
                AddMapStop(panel, row, rowHeight, stops[i], last ? Gold : Color.white, last ? Gold : Mint, bold: last,
                    art ? art.Icon(stops[i]) : null, last && art ? art.Here : null, Color.white);
            }

            float noteTop = -MapTop - rows * rowHeight - 6f;
            AddLabel(panel, $"다음 목적지 {next}는 준비 중이에요.\n그동안 태양계 순찰로 청소를 이어가요.", 15, Muted,
                TextAlignmentOptions.Center, 1f, noteTop - 44f, noteTop);

            (Button close, _) = AddButton(panel, "Close travel map", Mint, CloseTravelMap);
            StretchRow((RectTransform)close.transform, 0f, 15f, 65f, 20f);
            AddLabel(close.transform, "순찰 시작", 22, Ink, TextAlignmentOptions.Center, 0.5f, -24f, 24f, bold: true);
        }

        private void CloseTravelMap()
        {
            Object.Destroy(travelMap);
            travelMap = null;
        }

        // 목적지 한 줄. 아이콘이 없으면 점으로 그린다. here는 막 도착한 곳에만 준다.
        private static void AddMapStop(RectTransform panel, int row, float rowHeight, string name, Color text, Color dot, bool bold,
            Sprite icon, Sprite here, Color tint)
        {
            float center = -MapTop - row * rowHeight - rowHeight / 2f;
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
