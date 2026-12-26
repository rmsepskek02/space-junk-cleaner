using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 여행 지도. 마지막 목적지의 보스를 처음 격파한 뒤 한 번 띄운다.
    /// 지나온 목적지를 아래(지구 주변)에서 위(마지막 목적지)로 잇고, 맨 위에 다음 목적지를 "준비 중"으로 흐리게 둔다.
    /// 열려 있어도 뒤에서 자동 청소는 이어진다.
    /// </summary>
    internal sealed partial class CleanupHud
    {
        private const float MapRowHeight = 30f;
        private const float MapTop = 106f;
        private const float MapDotX = 64f;
        private GameObject travelMap;

        public bool IsTravelMapOpen => travelMap;

        /// <summary>다른 창이 열려 있지 않아 여행 지도를 띄울 수 있는가.</summary>
        public bool CanShowTravelMap => CanShowUpdateNotice && !IsOfflineRewardDelivering && !IsTravelMapOpen && !IsChallengeOpen && !IsShopOpen && !IsOddsOpen;

        public void ShowTravelMap(IReadOnlyList<string> stops, string next)
        {
            if (travelMap)
                Object.Destroy(travelMap);
            RectTransform overlay = Overlay("Travel map overlay", 0.75f);
            travelMap = overlay.gameObject;
            int rows = stops.Count + 1;
            float height = MapTop + rows * MapRowHeight + 128f;
            RectTransform panel = AddFrame("Travel map", overlay);
            StretchRow(panel, 0.5f, -height / 2f, height / 2f, 28f);
            AddLabel(panel, "여행 지도", 26, Color.white, TextAlignmentOptions.Center, 1f, -58f, -16f, bold: true);
            AddLabel(panel, $"{stops[stops.Count - 1]}까지 청소 완료!", 18, Gold, TextAlignmentOptions.Center,
                1f, -88f, -60f, bold: true);

            // 경로 선. 첫 점(다음 목적지)부터 마지막 점(지구 주변)까지 잇는다.
            RectTransform line = AddPanel("Route", panel, new Color(Muted.r, Muted.g, Muted.b, 0.35f));
            line.anchorMin = line.anchorMax = new Vector2(0f, 1f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(4f, (rows - 1) * MapRowHeight);
            line.anchoredPosition = new Vector2(MapDotX, -MapTop - MapRowHeight / 2f);

            AddMapStop(panel, 0, $"{next} · 준비 중", new Color(Muted.r, Muted.g, Muted.b, 0.55f), Rail, bold: false);
            for (int i = stops.Count - 1, row = 1; i >= 0; i--, row++)
            {
                bool last = i == stops.Count - 1;
                AddMapStop(panel, row, stops[i], last ? Gold : Color.white, last ? Gold : Mint, bold: last);
            }

            float noteTop = -MapTop - rows * MapRowHeight - 6f;
            AddLabel(panel, $"다음 목적지 {next} 준비 중이에요.\n그동안 태양계 순찰로 청소를 이어가요.", 15, Muted,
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

        private static void AddMapStop(RectTransform panel, int row, string name, Color text, Color dot, bool bold)
        {
            float center = -MapTop - row * MapRowHeight - MapRowHeight / 2f;
            RectTransform mark = AddPanel("Stop", panel, dot, UiArt.Button);
            mark.anchorMin = mark.anchorMax = new Vector2(0f, 1f);
            mark.pivot = new Vector2(0.5f, 0.5f);
            mark.sizeDelta = new Vector2(16f, 16f);
            mark.anchoredPosition = new Vector2(MapDotX, center);
            TextMeshProUGUI label = AddLabel(panel, name, 18, text, TextAlignmentOptions.Left, 1f,
                center - MapRowHeight / 2f, center + MapRowHeight / 2f, bold);
            label.rectTransform.offsetMin = new Vector2(MapDotX + 22f, label.rectTransform.offsetMin.y);
        }
    }
}
