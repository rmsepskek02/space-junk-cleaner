using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 알림 띠, 보스 타이머, 안내 줄 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
        public void ShowStrip(string text, Color color) => ShowStrip(text, color, StripDuration, false);

        /// <summary>도착 문구. 로봇과 돛을 가리지 않게 로봇 아래 빈 곳에 오래 띄운다(12-27).</summary>
        public void ShowArrival(string text, Color color, float seconds) => ShowStrip(text, color, seconds, true);

        private bool stripLowered;
        // 보스전 중에 띄운 띠는 보스를 가리지 않게 하단 패널 바로 위에 두고, 사라질 때까지 그 자리를 지킨다(01-02).
        private bool stripOnPanel;
        private bool stripPlacedOnPanel;
        private bool StripAbovePanel => stripOnPanel && !(StripRaised && !PanelStripClearsCard(safeAreaRoot.rect.height, PanelStripY(true)));
        private float StripTargetY => stripLowered ? StripLoweredAnchorY : StripAbovePanel ? PanelStripY(true) : StripRaised ? StripRaisedAnchorY : NoticeAnchorY;

        // 평소 띠 높이. 오른쪽 버튼 줄(상점, 보스 도전, 부스터 남은 시간)의 가장 아래 것을 가리지 않는다.
        private float NoticeAnchorY
        {
            get
            {
                var shop = (RectTransform)shopButton.transform;
                float bottom = shop.sizeDelta.y - shop.anchoredPosition.y;
                if (BoosterTagShowing)
                {
                    // 부스터 표시는 상점 버튼 아래 끝에서 잰다(보스 도전이 있으면 그 밑).
                    var tag = (RectTransform)boosterTag.transform;
                    bottom += tag.sizeDelta.y - tag.anchoredPosition.y;
                }
                else if (challengeButton.gameObject.activeSelf)
                {
                    var challenge = (RectTransform)challengeButton.transform;
                    bottom = challenge.sizeDelta.y - challenge.anchoredPosition.y;
                }
                return NoticeAnchor(safeAreaRoot.rect.height, bottom);
            }
        }

        /// <summary>띠의 높이(안전 영역 높이 비율). 원래 높이에서 버튼 줄 아래 끝(위에서 잰 거리)에 닿으면 그 바로 아래로 내린다.</summary>
        internal static float NoticeAnchor(float areaHeight, float railBottom) => areaHeight <= 0f ? StripAnchorY
            : Mathf.Min(StripAnchorY, 1f - (railBottom + StripRailGap + StripHalfHeight) / areaHeight);

        private void ShowStrip(string text, Color color, float seconds, bool lowered)
        {
            if (QuietStrips)
                return;
            // 숨어 있던 띠는 지금 높이(카드가 있으면 올린 높이)에서 바로 뜬다.
            bool onPanel = bossTimerOn && !lowered;
            bool moved = lowered != stripLowered || onPanel != stripOnPanel;
            stripLowered = lowered;
            stripOnPanel = onPanel;
            if (!StripShowing || moved)
                PlaceStrip(StripTargetY);
            stripLabel.text = text;
            stripLabel.color = color;
            stripTime = seconds;
            strip.alpha = 1f;
        }

        // 보스전 타이머가 진행 줄을 쓰는 중인가. 그동안 Refresh가 진행 줄을 청소 진행으로 덮지 않는다.
        private bool bossTimerOn;
        private float bossTimerLeft;
        private float bossTimerLimit;

        /// <summary>보스전 남은 시간. 진행 줄을 시간 바로 바꾼다. 매 프레임 호출한다.</summary>
        public void SetBossTimer(float left, float limit)
        {
            bossTimerOn = true;
            bossTimerLeft = left;
            bossTimerLimit = limit;
            PaintBossTimer();
        }

        /// <summary>보스전이 끝나면(격파, 실패, 스테이지 전환) 진행 줄을 청소 진행으로 돌리고 보스 설명을 걷는다.</summary>
        public void EndBossTimer()
        {
            bossTimerOn = false;
            HideBossExplain();
        }

        private void PaintBossTimer()
        {
            float left = bossTimerLeft, limit = bossTimerLimit;
            progress.text = $"보스  <color=#FF8C99>{Mathf.CeilToInt(Mathf.Max(0f, left))}초</color>";
            progressFill.anchorMax = new Vector2(Mathf.Clamp01(left / limit), 1f);
            progressFillImage.color = Color.Lerp(Short, Mint, bossTimeGlow);
        }

        // 먼지 띠 보스(12-29): 번 시간이 시간 막대로 날아간다.
        private const float TimeFlight = 0.55f;
        private float bossTimeGlow;
        private readonly List<(TextMeshProUGUI Label, Vector2 From, float Age)> timeFlights = new();

        /// <summary>screen에서 시간 막대로 글자를 날린다. 닿으면 막대가 잠깐 초록으로 빛난다.</summary>
        public void FlyBossTime(Vector2 screen, string text)
        {
            TextMeshProUGUI label = AddLabel(safeAreaRoot, text, 26, Mint, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            RectTransform rect = label.rectTransform;
            rect.name = "Boss time gain";
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(160f, 36f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safeAreaRoot, screen, null, out Vector2 from);
            rect.localPosition = from;
            timeFlights.Add((label, from, 0f));
        }

        private void AnimateBossTime(float delta)
        {
            bossTimeGlow = Mathf.MoveTowards(bossTimeGlow, 0f, delta / 0.6f);
            if (timeFlights.Count == 0)
                return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safeAreaRoot, ScreenCenter(progressFill), null, out Vector2 bar);
            for (int i = timeFlights.Count - 1; i >= 0; i--)
            {
                (TextMeshProUGUI label, Vector2 from, float age) = timeFlights[i];
                age += delta;
                if (age >= TimeFlight || !bossTimerOn)
                {
                    if (bossTimerOn)
                        bossTimeGlow = 1f;
                    Object.Destroy(label.gameObject);
                    timeFlights.RemoveAt(i);
                    continue;
                }
                float along = Mathf.Max(0f, age / TimeFlight - 0.25f) / 0.75f;
                label.rectTransform.localPosition = Vector2.Lerp(from, bar, along * along);
                timeFlights[i] = (label, from, age);
            }
        }

        /// <summary>정체 시 귀환 버튼 강조(F2·F6). 귀환할 수 있을 때만 빛나며 맥동한다.</summary>
        public void SetReturnGlow(bool glow)
        {
            if (glow && !returnGlow)
                glowAge = 0f;
            returnGlow = glow;
        }

        /// <summary>
        /// 무기 공개 카드("새 무기 획득!"·"레벨 상승!")가 떠 있는가. 참이면 띠를 카드 제목 위로 올린다(12-20 AND-T24).
        /// "보스 도전!"처럼 바로 뜨는 띠도 카드와 겹치지 않는다. 프레임마다 게임이 정한다.
        /// </summary>
        public bool StripRaised { get; set; }

        // 떠 있는 띠는 짧게 미끄러져 올라가고 내려온다. 숨은 띠는 바로 옮긴다.
        private void MoveStrip(float delta)
        {
            float target = StripTargetY;
            if (stripAnchorY == target)
                return;
            // 카드를 피해 패널 위와 카드 위를 오갈 때는 보스를 지나 미끄러지지 않게 바로 옮긴다.
            if (!StripShowing || StripAbovePanel != stripPlacedOnPanel)
            {
                PlaceStrip(target);
                return;
            }
            float next = Mathf.MoveTowards(stripAnchorY, target, delta * StripMoveSpeed);
            // 접은 패널을 펴도 띠가 패널에 묻히지 않는다.
            PlaceStrip(StripAbovePanel ? Mathf.Max(next, PanelStripY(false)) : next);
        }

        private void PlaceStrip(float anchorY)
        {
            stripAnchorY = anchorY;
            stripPlacedOnPanel = StripAbovePanel;
            var rect = (RectTransform)strip.transform;
            rect.anchorMin = new Vector2(0f, anchorY);
            rect.anchorMax = new Vector2(1f, anchorY);
        }

        /// <summary>
        /// 강조할 업그레이드. 첫 회차(귀환 0회)이거나 보스 실패 뒤 반복 청소 중이고, 자동 강화 장치가 꺼져 있을 때
        /// ×1로 살 수 있는 업그레이드 가운데 가장 싼 것. 없으면 -1.
        /// </summary>
        private void PaintBuyModes()
        {
            for (int i = 0; i < buyModes.Length; i++)
            {
                ((Image)buyModes[i].Button.targetGraphic).color = i == buyMode ? Mint : Rail;
                buyModes[i].Label.color = i == buyMode ? Ink : Muted;
            }
        }

        /// <summary>
        /// 강조할 강화 줄. count(1, 10, 0 = 최대)로 지금 살 수 있는 줄 가운데 다음 한 레벨이 가장 싼 줄.
        /// 최대는 한 레벨이라도 살 수 있으면 살 수 있다고 본다.
        /// </summary>
        private int GuideRow(CleanupRun run, bool stalled, int count)
        {
            if (stalled || run.AutoUpgrades || (run.Returns > 0 && !run.Farming))
                return -1;
            int best = -1;
            double bestCost = double.MaxValue;
            for (int i = 0; i < upgrades.Length; i++)
            {
                UpgradeKind kind = upgrades[i].Kind;
                double cost = CleanupUpgrades.LevelCost(kind, run.Upgrades.Level(kind));
                bool canBuy = count > 0 ? run.Upgrades.Cost(kind, count) <= run.Scrap : cost <= run.Scrap;
                if (canBuy && cost < bestCost)
                {
                    best = i;
                    bestCost = cost;
                }
            }
            return best;
        }

        /// <summary>강화 탭이 보이면 가장 싼 구매 버튼이, 안 보이면 강화 탭 버튼이 빛나며 맥동한다.</summary>
        private void AnimateGuide(float delta)
        {
            var tab = tabs[(int)Tab.Upgrade];
            bool tabVisible = activeTab == Tab.Upgrade && !collapsed;
            for (int i = 0; i < upgrades.Length; i++)
                upgrades[i].Button.transform.localScale = Vector3.one;
            tab.Button.transform.localScale = Vector3.one;
            buyModes[0].Button.transform.localScale = Vector3.one;
            if (guideRow < 0 && !guideSingle)
            {
                if (guideShown)
                {
                    // 강조를 끝내며 원래 색으로 돌린다.
                    guideShown = false;
                    ShowTab(activeTab);
                    PaintBuyModes();
                    if (lastRun != null)
                        foreach (var row in upgrades)
                            RefreshUpgradeRow(lastRun, row, lastStalled);
                }
                return;
            }

            if (!guideShown)
                guideAge = 0f;
            guideShown = true;
            guideAge += delta;
            PaintGuide();
        }

        /// <summary>
        /// 지금 맥동 값으로 강조를 칠한다. Refresh가 같은 프레임에 행을 기본 색으로 다시 칠한 뒤에도 불러
        /// 금색 깜빡임 사이에 청록 프레임이 끼지 않게 한다(12-15 AND-T04).
        /// </summary>
        private void PaintGuide()
        {
            if (!guideShown || (guideRow < 0 && !guideSingle))
                return;
            var tab = tabs[(int)Tab.Upgrade];
            bool tabVisible = activeTab == Tab.Upgrade && !collapsed;
            float pulse = 0.5f + 0.5f * Mathf.Sin(guideAge * 6f);
            // 선택한 탭(민트)과 헷갈리지 않게 추천은 금색으로 빛낸다.
            Color glow = Color.Lerp(Gold, Color.white, 0.4f * pulse);
            if (tabVisible && guideRow < 0)
            {
                // 고른 수량으로는 살 수 없다. "×1" 수량 버튼을 빛내 바꾸면 살 수 있음을 알린다.
                Button single = buyModes[0].Button;
                single.transform.localScale = Vector3.one * (1f + 0.1f * pulse);
                ((Image)single.targetGraphic).color = glow;
                buyModes[0].Label.color = Ink;
                ((Image)tab.Button.targetGraphic).color = Mint;
            }
            else if (tabVisible)
            {
                Button button = upgrades[guideRow].Button;
                button.transform.localScale = Vector3.one * (1f + 0.06f * pulse);
                ((Image)button.targetGraphic).color = glow;
                ((Image)tab.Button.targetGraphic).color = Mint;
            }
            else
            {
                tab.Button.transform.localScale = Vector3.one * (1f + 0.08f * pulse);
                ((Image)tab.Button.targetGraphic).color = glow;
                tab.Label.color = Ink;
            }
        }

        private void AnimateReturnGlow(float delta)
        {
            var rect = (RectTransform)returnButton.transform;
            if (!returnGlow || !returnButton.interactable)
            {
                rect.localScale = Vector3.one;
                returnLabel.transform.localScale = Vector3.one;
                return;
            }
            glowAge += delta;
            float pulse = 0.5f + 0.5f * Mathf.Sin(glowAge * 6f);
            rect.localScale = Vector3.one * (1f + 0.07f * pulse);
            ((Image)returnButton.targetGraphic).color = Color.Lerp(Violet, Color.white, 0.45f * pulse);
            // 칩 수가 1.2초마다 한 번 튄다.
            float bounce = Mathf.Repeat(glowAge, 1.2f);
            returnLabel.transform.localScale = Vector3.one * (bounce < 0.2f ? 1f + 0.25f * Mathf.Sin(bounce / 0.2f * Mathf.PI) : 1f);
        }

        private void UpdateChipGain()
        {
            if (chipGainTime >= ChipGainDuration)
            {
                chipGainTime = -1f;
                chipGain.gameObject.SetActive(false);
                return;
            }
            float count = Mathf.Clamp01(chipGainTime / 0.8f);
            int shown = Mathf.RoundToInt(chipGainAmount * (1f - (1f - count) * (1f - count)));
            chipGainLabel.text = $"연구 칩 +{CleanupNumber.Format(shown)}";
            chipGainTotal.text = $"보유 연구 칩 {chipGainBalance - chipGainAmount + shown}";
            chipGain.alpha = Mathf.Clamp01((ChipGainDuration - chipGainTime) / 0.3f);
        }
    }
}
