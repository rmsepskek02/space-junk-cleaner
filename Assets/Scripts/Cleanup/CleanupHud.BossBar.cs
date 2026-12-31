using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    // 보스 체력 바 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupHud
    {
        // ---------- 보스 체력 바(11-30) ----------
        // 카메라가 로봇만 따라가 보스가 화면 끝이나 상단 HUD 뒤에 걸려도 읽히도록, 보스 이름·체력을 HUD에 고정한다
        // (AND-002·AND-005). 상단 HUD 바로 아래, 오른쪽 임무 버튼을 피한 폭에 둔다.
        private static readonly Color BossFill = new(1f, 0.4f, 0.38f);
        private static readonly Color BossShield = new(0.45f, 0.85f, 1f);
        private static readonly Color BossHeal = new(0.34f, 0.95f, 0.55f);
        private RectTransform bossBar;
        private RectTransform bossFill;
        private Image bossFillImage;
        private TextMeshProUGUI bossName;
        private TextMeshProUGUI bossPercent;
        private string bossTitle;
        private bool bossShield;
        private bool bossHealing;
        private float bossAge;

        private void BuildBossBar()
        {
            bossBar = AddFrame("Boss bar", safeAreaRoot);
            StretchRow(bossBar, 1f, -BossBarBottom, -118f, 14f);
            bossBar.offsetMax = new Vector2(-76f, -118f);
            bossName = AddLabel(bossBar, "", 18, Color.white, TextAlignmentOptions.Left, 1f, -28f, -4f, bold: true);
            bossName.font = UiFonts.BoldOutline;
            bossPercent = AddLabel(bossBar, "", 16, Short, TextAlignmentOptions.Right, 1f, -28f, -4f, bold: true);
            RectTransform rail = AddPanel("Boss rail", bossBar, UiArt.BarRail ? Color.white : Rail, UiArt.BarRail);
            StretchRow(rail, 1f, -44f, -32f, 16f);
            bossFill = AddPanel("Boss fill", rail, BossFill, UiArt.BarFill);
            bossFillImage = bossFill.GetComponent<Image>();
            bossFill.anchorMin = Vector2.zero;
            bossFill.anchorMax = Vector2.one;
            bossFill.offsetMin = bossFill.offsetMax = Vector2.zero;
            bossBar.gameObject.SetActive(false);
        }

        /// <summary>보스 스테이지에 들어설 때 이름과 함께 보스 체력 바를 켠다.</summary>
        public void ShowBossBar(string name)
        {
            bossTitle = name;
            bossName.text = name;
            bossShield = bossHealing = false;
            bossBar.gameObject.SetActive(true);
            SetBossHealth(1d);
        }

        /// <summary>보스 이름 옆에 지금 상태를 덧붙인다(공명 차례). null이면 이름만.</summary>
        public void SetBossNote(string note, Color color) =>
            bossName.text = note == null ? bossTitle : $"{bossTitle}  <size=15><color=#{ColorUtility.ToHtmlStringRGB(color)}>{note}</color></size>";

        /// <summary>보스가 사라지면(격파, 스테이지 전환) 끈다.</summary>
        public void HideBossBar() => bossBar.gameObject.SetActive(false);

        public bool BossBarShowing => bossBar && bossBar.gameObject.activeSelf;

        /// <summary>남은 체력 비율(0~1).</summary>
        public void SetBossHealth(double ratio)
        {
            float value = Mathf.Clamp01((float)ratio);
            bossFill.anchorMax = new Vector2(value, 1f);
            // 0%로 보이지만 살아 있을 때는 1%로 올려 적는다.
            int percent = value <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(value * 100f), 1, 100);
            bossPercent.text = $"{percent}%";
        }

        /// <summary>보호막(정거장)·회복(화물선) 상태. 체력 바 색으로 보여 준다.</summary>
        public void SetBossState(bool shield, bool healing)
        {
            bossShield = shield;
            bossHealing = healing;
        }

        private void AnimateBossBar(float delta)
        {
            if (!BossBarShowing)
                return;
            bossAge += delta;
            Color color = bossShield ? BossShield
                : bossHealing ? Color.Lerp(BossFill, BossHeal, 0.5f + 0.5f * Mathf.Sin(bossAge * 9f))
                : BossFill;
            bossFillImage.color = color;
            bossPercent.color = bossShield ? BossShield : Short;
        }
    }
}
