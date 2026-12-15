using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 구역 청소 완료 배너. HUD 위에 자체 캔버스로 그리며 화면 터치를 막지 않는다.
    /// 튀어나오며 커진 뒤 잠시 머물고 사라진다. 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupCelebration : MonoBehaviour
    {
        private const float PopTime = 0.35f;
        private const float DefaultHold = 3.2f;
        private const float FadeTime = 0.6f;
        private static readonly Color Gold = new(1f, 0.84f, 0.42f);
        private static readonly Color Soft = new(0.76f, 0.87f, 0.96f);
        private static readonly Color Mint = new(0.43f, 1f, 0.85f);

        private CanvasGroup group;
        private RectTransform banner;
        private RectTransform rays;
        private TextMeshProUGUI title;
        private TextMeshProUGUI detail;
        private float age = -1f;
        private float holdTime = DefaultHold;

        public bool IsShowing => age >= 0f;
        /// <summary>지금(또는 마지막으로) 보여 준 배너 제목.</summary>
        public string Heading => title ? title.text : "";

        public void Play(int cleared, int total, int scrap) =>
            Show("구역 청소 완료!", $"잔해 {CleanupNumber.Format(cleared)} / {CleanupNumber.Format(total)}   ·   {UiIcons.Scraps(scrap)}", DefaultHold);

        /// <summary>배너를 hold초 동안 보여 준다. 보스 격파 축하와 오프라인 보스 격파 알림(F8)에 쓴다.</summary>
        public void Show(string heading, string line, float hold)
        {
            if (!group)
                Build();
            title.text = heading;
            detail.text = line;
            holdTime = hold;
            age = 0f;
            group.gameObject.SetActive(true);
            Animate();
        }

        /// <summary>보여 주던 배너를 바로 닫는다(창이 열리면 창을 가리지 않게).</summary>
        public void Hide()
        {
            if (age < 0f)
                return;
            age = -1f;
            group.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (age < 0f)
                return;
            age += Time.deltaTime;
            if (age >= PopTime + holdTime + FadeTime)
            {
                age = -1f;
                group.gameObject.SetActive(false);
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
            banner.localScale = Vector3.one * Mathf.Max(0f, eased);
            rays.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, pop);
            rays.localRotation = Quaternion.Euler(0f, 0f, -age * 25f);
            float fade = age - PopTime - holdTime;
            group.alpha = fade > 0f ? 1f - fade / FadeTime : 1f;
        }

        private void Build()
        {
            var canvasObject = new GameObject("Celebration canvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            // 기준 화면(540×960)이 어떤 화면비에서도 다 들어오게 한다(반응형: 긴 화면은 세로, 넓은 화면은 가로에 여유).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            group = canvasObject.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            rays = AddImage("Rays", canvasObject.transform, CleanupArt.FxBurst, new Vector2(420f, 420f),
                new Color(Mint.r, Mint.g, Mint.b, 0.22f));
            banner = AddImage("Banner", canvasObject.transform, UiArt.Banner, new Vector2(440f, 150f),
                UiArt.Banner ? Color.white : new Color(0.058f, 0.103f, 0.16f, 0.96f));
            Image bannerImage = banner.GetComponent<Image>();
            if (UiArt.Banner)
            {
                bannerImage.type = Image.Type.Sliced;
                bannerImage.pixelsPerUnitMultiplier = UiArt.SliceScale;
            }

            title = AddText("Title", UiFonts.BoldOutline, 38, Gold, new Vector2(0f, 20f));
            detail = AddText("Detail", UiFonts.Light, 20, Soft, new Vector2(0f, -30f));
            group.gameObject.SetActive(false);
        }

        private static RectTransform AddImage(string name, Transform parent, Sprite sprite, Vector2 size, Color color)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.62f);
            rect.sizeDelta = size;
            var image = rect.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        // 화면 글자는 메이플스토리 TextMeshPro 폰트를 쓴다(AGENTS.md 5번).
        private TextMeshProUGUI AddText(string name, TMP_FontAsset font, int size, Color color, Vector2 position)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(banner, false);
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = new Vector2(400f, 50f);
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            // 재화 아이콘 태그(바퀴 완주 보상, 구역 청소 고철)를 쓴다(12-15 아이콘 통일).
            if (UiIcons.Asset)
                label.spriteAsset = UiIcons.Asset;
            return label;
        }
    }
}
