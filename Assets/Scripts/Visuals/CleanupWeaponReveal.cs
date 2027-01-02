using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 새 무기·레벨 상승 공개 카드. 무기 그림이 빛살과 함께 튀어나와 잠시 머문 뒤 무기 탭으로 날아간다.
    /// 여러 개가 바뀌면 차례로 보여 준다. 자체 캔버스로 그리며 터치를 막지 않고 게임을 멈추지 않는다.
    /// 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupWeaponReveal : MonoBehaviour
    {
        private const float PopTime = 0.35f;
        private const float HoldTime = 1.15f;
        private const float FlyTime = 0.5f;
        private const int MaxPending = 3;
        private const float IconSize = 120f;
        // 카드 위치(화면 높이 비율)와 제목 자리. 알림 띠가 카드 제목을 피하는 높이를 정할 때도 쓴다(12-20 AND-T24).
        internal const float CardAnchorY = 0.57f;
        internal const float TitleOffsetY = 108f;
        internal const float DetailOffsetY = -100f;
        internal const float TextHeight = 50f;
        private static readonly Color Gold = new(1f, 0.84f, 0.42f);
        private static readonly Color Soft = new(0.86f, 0.93f, 1f);

        private struct Card
        {
            public CleanupWeapon Weapon;
            public int From; // -1이면 새 무기.
            public int To;
        }

        private readonly List<Card> pending = new();
        private Card current;
        private float age = -1f;
        private RectTransform root;
        private CanvasGroup group;
        private RectTransform rays;
        private Image raysImage;
        private RectTransform glow;
        private Image glowImage;
        private RectTransform icon;
        private Image iconImage;
        private CanvasGroup textGroup;
        private TextMeshProUGUI title;
        private TextMeshProUGUI detail;
        private Vector2 flyFrom;

        /// <summary>카드가 날아갈 화면 좌표(무기 탭 버튼). 없으면 화면 아래 가운데.</summary>
        public Func<Vector2> Target;
        /// <summary>그림이 무기 탭에 닿았을 때.</summary>
        public event Action<CleanupWeapon> Arrived;
        /// <summary>레벨 색. HUD의 레벨 글자 색과 같게 받는다.</summary>
        public Func<int, Color> GradeColor = _ => Gold;
        /// <summary>참이면 다음 카드를 띄우지 않고 기다린다(보스 격파 배너가 떠 있는 동안).</summary>
        public Func<bool> Blocked;

        public bool IsShowing => age >= 0f;
        public int Pending => pending.Count;
        /// <summary>검증용. 지금까지 보여 준 카드 수.</summary>
        public int Shown { get; private set; }

        /// <summary>
        /// 카드를 대기열에 넣는다. 같은 무기가 이미 기다리면 오른 레벨만 고친다.
        /// 대기열이 차면 새 무기를 우선하고, 같은 종류끼리는 더 높은 레벨을 남긴다.
        /// </summary>
        public void Enqueue(CleanupWeapon weapon, int from, int to)
        {
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i].Weapon != weapon)
                    continue;
                Card merged = pending[i];
                merged.To = Mathf.Max(merged.To, to);
                pending[i] = merged;
                return;
            }
            var card = new Card { Weapon = weapon, From = from, To = to };
            if (pending.Count >= MaxPending)
            {
                int weakest = 0;
                for (int i = 1; i < pending.Count; i++)
                    if (Priority(pending[i]) < Priority(pending[weakest]))
                        weakest = i;
                if (Priority(card) <= Priority(pending[weakest]))
                    return;
                pending.RemoveAt(weakest);
            }
            pending.Add(card);
            if (!IsShowing)
                Next();
        }

        private bool CanStart => pending.Count > 0 && (Blocked == null || !Blocked());

        private static int Priority(Card card) => (card.From < 0 ? 100 : 0) + card.To;

        private void Next()
        {
            if (!CanStart)
            {
                age = -1f;
                if (group)
                    group.gameObject.SetActive(false);
                return;
            }
            if (!root)
                Build();
            // 새 무기를 먼저 보여 준다.
            int pick = 0;
            for (int i = 1; i < pending.Count; i++)
                if (pending[i].From < 0 && pending[pick].From >= 0)
                    pick = i;
            current = pending[pick];
            pending.RemoveAt(pick);
            Shown++;

            bool isNew = current.From < 0;
            Color color = GradeColor(current.To);
            string hex = ColorUtility.ToHtmlStringRGB(color);
            title.text = isNew ? "새 무기 획득!" : "레벨 상승!";
            string name = CleanupCombat.Name(current.Weapon);
            detail.text = isNew
                ? $"{name}  <color=#{hex}>{CleanupCombat.LevelName(current.To)}</color>"
                : $"{name}  {CleanupCombat.LevelName(current.From)} → <color=#{hex}>{CleanupCombat.LevelName(current.To)}</color>";
            raysImage.color = new Color(color.r, color.g, color.b, 0.32f);
            glowImage.color = new Color(color.r, color.g, color.b, 0.55f);
            iconImage.sprite = UiArt.WeaponIcon(current.Weapon);
            iconImage.enabled = iconImage.sprite;
            icon.anchoredPosition = Vector2.zero;
            age = 0f;
            group.gameObject.SetActive(true);
            CleanupAudio.Play(isNew ? Sfx.NewWeapon : Sfx.Merge);
            Animate();
        }

        private void Update()
        {
            if (age < 0f)
            {
                if (CanStart)
                    Next();
                return;
            }
            if (Blocked?.Invoke() == true)
            {
                group.alpha = 0f;
                return;
            }
            float before = age;
            age += Time.deltaTime;
            if (before < PopTime + HoldTime && age >= PopTime + HoldTime)
                flyFrom = icon.anchoredPosition;
            if (age >= PopTime + HoldTime + FlyTime)
            {
                Arrived?.Invoke(current.Weapon);
                Next();
                return;
            }
            Animate();
        }

        private void Animate()
        {
            float pop = Mathf.Clamp01(age / PopTime);
            // 살짝 넘쳤다가 돌아오는 튀어나옴(ease-out-back).
            const float overshoot = 1.9f;
            float eased = 1f + (overshoot + 1f) * Mathf.Pow(pop - 1f, 3f) + overshoot * Mathf.Pow(pop - 1f, 2f);
            float fly = Mathf.Clamp01((age - PopTime - HoldTime) / FlyTime);
            rays.localRotation = Quaternion.Euler(0f, 0f, -age * 40f);
            rays.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, pop) * (1f - fly);
            float breathe = 1f + 0.06f * Mathf.Sin(age * 6f);
            glow.localScale = Vector3.one * Mathf.Max(0f, eased) * breathe * (1f - fly);
            textGroup.alpha = pop * (1f - Mathf.Clamp01(fly * 3f));
            title.rectTransform.localScale = Vector3.one * Mathf.Max(0f, eased);

            if (fly <= 0f)
            {
                icon.localScale = Vector3.one * Mathf.Max(0f, eased);
                icon.localRotation = Quaternion.Euler(0f, 0f, (1f - pop) * -30f);
                group.alpha = 1f;
                return;
            }
            // 무기 탭으로 날아가며 작아진다. 위로 살짝 휘는 길.
            Vector2 to = TargetLocal();
            float t = fly * fly * (3f - 2f * fly);
            Vector2 straight = Vector2.Lerp(flyFrom, to, t);
            icon.anchoredPosition = straight + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 80f);
            icon.localScale = Vector3.one * Mathf.Lerp(1f, 0.28f, t);
            icon.localRotation = Quaternion.Euler(0f, 0f, t * 20f);
            group.alpha = Mathf.Lerp(1f, 0.85f, t);
        }

        private Vector2 TargetLocal()
        {
            var canvasRect = (RectTransform)root.parent;
            Vector2 screen = Target != null ? Target() : new Vector2(Screen.width * 0.5f, 0f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);
            // root의 기준점(화면 가운데 아래쪽)에서 본 좌표로 바꾼다.
            Vector2 rootPivot = canvasRect.rect.size * (root.anchorMin - canvasRect.pivot);
            return local - rootPivot;
        }

        private void Build()
        {
            var canvasObject = new GameObject("Weapon reveal canvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 보스 격파 배너(50)보다 아래, HUD보다 위.
            canvas.sortingOrder = 45;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            // 기준 화면(540×960)이 어떤 화면비에서도 다 들어오게 한다(반응형: 긴 화면은 세로, 넓은 화면은 가로에 여유).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            group = canvasObject.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            // 아래 패널을 펼쳐도 가리지 않는 높이. 보스 격파 배너와는 높이가 겹쳐 배너가 사라진 뒤에 띄운다.
            root = MakeRect("Reveal", canvasObject.transform);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, CardAnchorY);
            root.sizeDelta = Vector2.zero;

            rays = AddImage("Rays", root, CleanupArt.FxBurst, new Vector2(330f, 330f), Color.white, out raysImage);
            glow = AddImage("Glow", root, CleanupArt.FxRing, new Vector2(170f, 170f), Color.white, out glowImage);
            icon = AddImage("Icon", root, null, new Vector2(IconSize, IconSize), Color.white, out iconImage);
            iconImage.preserveAspect = true;

            RectTransform text = MakeRect("Text", root);
            text.sizeDelta = Vector2.zero;
            textGroup = text.gameObject.AddComponent<CanvasGroup>();
            title = AddText("Title", text, UiFonts.BoldOutline, 34, Gold, new Vector2(0f, TitleOffsetY));
            detail = AddText("Detail", text, UiFonts.BoldOutline, 24, Soft, new Vector2(0f, DetailOffsetY));
            group.gameObject.SetActive(false);
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform AddImage(string name, Transform parent, Sprite sprite, Vector2 size, Color color, out Image image)
        {
            RectTransform rect = MakeRect(name, parent);
            rect.sizeDelta = size;
            image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.enabled = sprite;
            return rect;
        }

        // 화면 글자는 메이플스토리 TextMeshPro 폰트를 쓴다(AGENTS.md 5번).
        private static TextMeshProUGUI AddText(string name, Transform parent, TMP_FontAsset font, int size, Color color, Vector2 position)
        {
            RectTransform rect = MakeRect(name, parent);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(440f, TextHeight);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }
    }
}
