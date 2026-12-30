using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 시작 제목 화면. 앱을 켜면 약 2초 동안 보였다가 0.5초에 걸쳐 사라진다. 누르면 바로 사라지기 시작한다.
    /// 다른 모든 화면 위(자체 캔버스)에 그리며, 보이는 동안만 터치를 막는다. 그동안 뒤에서 오프라인 정산이 진행된다.
    /// 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupSplash : MonoBehaviour, IPointerClickHandler
    {
        private const float HoldTime = 2f;
        private const float FadeTime = 0.5f;
        private const int StarCount = 18;
        // 로봇은 배경 그림의 비워 둔 가운데에 놓는다. 별은 지구와 잔해를 가리지 않게 위쪽에만 둔다.
        private const float RobotY = 0.5f;
        private const float LogoY = 0.815f;
        private const float HintY = 0.13f;
        private const float StarMinY = 0.64f;
        private const float LogoWidth = 480f;
        private static readonly Color Background = new(0.035f, 0.055f, 0.1f, 1f);
        private static readonly Color Title = new(1f, 0.84f, 0.42f);
        private static readonly Color Sub = new(0.76f, 0.87f, 0.96f);
        private static readonly Color Hint = Color.white;

        private CanvasGroup group;
        private CleanupTitleArt art;
        private Image picture;
        private Image logo;
        private RectTransform robot;
        private Image robotImage;
        private CleanupRobotPreview dressed;
        private RectTransform titleRect;
        private TextMeshProUGUI hint;
        private Image[] stars;
        private float[] starPhase;
        private float age;
        private float fadeStart = -1f;
        private bool waitingForAccount;

        public Transform AccountChoiceRoot => group.transform;

        public bool IsShowing => group && group.gameObject.activeSelf;
        /// <summary>시작 화면이 아직 사라지기 전(완전히 덮고 있음). 사라지는 0.5초 동안은 false라 뒤 게임 화면이 함께 드러난다.</summary>
        public bool Covering => IsShowing && fadeStart < 0f;

        private void Awake()
        {
            var canvasObject = new GameObject("Splash canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster),
                typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            // 기준 화면(540×960)이 어떤 화면비에서도 다 들어오게 한다(반응형: 긴 화면은 세로, 넓은 화면은 가로에 여유).
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            group = canvasObject.GetComponent<CanvasGroup>();

            // 배경. 누르면 사라지기 시작한다.
            RectTransform back = Rect("Splash background", canvasObject.transform);
            back.anchorMin = Vector2.zero;
            back.anchorMax = Vector2.one;
            back.offsetMin = back.offsetMax = Vector2.zero;
            Image backImage = back.gameObject.AddComponent<Image>();
            backImage.color = Background;
            backImage.raycastTarget = true;
            back.gameObject.AddComponent<SplashTap>().Owner = this;

            // 배경 그림과 제목 로고. 시작 화면이 사라지면 메모리에서 내린다. 그림이 없으면 단색 배경과 글자 제목을 쓴다.
            art = CleanupTitleArt.Load();
            if (art)
            {
                RectTransform pictureRect = Rect("Title picture", back);
                picture = pictureRect.gameObject.AddComponent<Image>();
                picture.sprite = art.Background;
                picture.raycastTarget = false;
                // 어떤 화면비에서도 비율을 지키며 화면을 덮는다. 가운데를 맞추므로 로봇 자리는 그대로다.
                var fitter = pictureRect.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = art.Background.rect.width / art.Background.rect.height;
            }

            // 반짝이는 별. 위치는 고정 시드로 정한다.
            var random = new System.Random(20261129);
            stars = new Image[StarCount];
            starPhase = new float[StarCount];
            for (int i = 0; i < StarCount; i++)
            {
                RectTransform star = Rect("Star", back);
                star.anchorMin = star.anchorMax = new Vector2((float)random.NextDouble(),
                    Mathf.Lerp(StarMinY, 1f, (float)random.NextDouble()));
                float size = 8f + (float)random.NextDouble() * 10f;
                star.sizeDelta = new Vector2(size, size);
                stars[i] = star.gameObject.AddComponent<Image>();
                stars[i].sprite = CleanupArt.BackdropStarGlint;
                stars[i].color = new Color(0.8f, 0.9f, 1f, 0.6f);
                stars[i].raycastTarget = false;
                starPhase[i] = (float)random.NextDouble() * Mathf.PI * 2f;
            }

            // 가운데 로봇(위아래로 떠다님).
            robot = Rect("Robot", back);
            robot.anchorMin = robot.anchorMax = new Vector2(0.5f, RobotY);
            robot.sizeDelta = new Vector2(170f, 170f);
            robotImage = robot.gameObject.AddComponent<Image>();
            robotImage.sprite = CleanupArt.RobotBody;
            robotImage.preserveAspect = true;
            robotImage.raycastTarget = false;
            robotImage.enabled = robotImage.sprite;

            // 제목 로고. 그림이 없으면 글자로 쓴다. 화면 글자는 메이플스토리 TextMeshPro 폰트(AGENTS.md 5번).
            if (art)
            {
                titleRect = Rect("Title logo", back);
                titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, LogoY);
                UnityEngine.Rect size = art.Logo.rect;
                titleRect.sizeDelta = new Vector2(LogoWidth, LogoWidth * size.height / size.width);
                logo = titleRect.gameObject.AddComponent<Image>();
                logo.sprite = art.Logo;
                logo.raycastTarget = false;
            }
            else
            {
                titleRect = Text("Title", back, "우주 청소 로봇", UiFonts.BoldOutline, 52, Title, LogoY).rectTransform;
                Text("Subtitle", back, "Space Junk Cleaner", UiFonts.Light, 22, Sub, LogoY - 0.065f);
            }
            hint = Text("Hint", back, "화면을 누르면 시작", UiFonts.BoldOutline, 20, Hint, HintY);
            Animate();
        }

        /// <summary>저장을 읽은 뒤 장착한 외형으로 로봇을 다시 그린다(12-14).</summary>
        public void Dress(CleanupWardrobe wardrobe, int bestStage)
        {
            if (!robot || !CleanupArt.RobotBody)
                return;
            dressed ??= new CleanupRobotPreview(robot, robot.sizeDelta.x);
            // 오라가 몸체 뒤에 오도록 기존 몸체 그림은 끄고 미리보기가 모두 그린다.
            robotImage.enabled = false;
            dressed.Dress(wardrobe, bestStage);
        }

        private void Update()
        {
            if (!IsShowing)
                return;
            // 시작 직후 불러오기·오프라인 정산으로 한 프레임이 길어도 바로 사라지지 않게, 프레임마다 최대 0.05초만 센다.
            age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!waitingForAccount && fadeStart < 0f && age >= HoldTime)
                fadeStart = age;
            Animate();
            if (fadeStart >= 0f && age - fadeStart >= FadeTime)
            {
                group.gameObject.SetActive(false);
                ReleaseArt();
            }
        }

        /// <summary>큰 그림 두 장을 메모리에서 내린다. 시작 화면은 한 번만 보인다.</summary>
        private void ReleaseArt()
        {
            if (!art)
                return;
            picture.sprite = null;
            logo.sprite = null;
            art.Unload();
            art = null;
        }

        public void WaitForAccountChoice()
        {
            waitingForAccount = true;
            hint.gameObject.SetActive(false);
        }

        public void CompleteAccountChoice()
        {
            waitingForAccount = false;
            Skip();
        }

        /// <summary>계정 선택을 기다리는 동안에는 배경 탭과 자동 종료를 막는다.</summary>
        public void Skip()
        {
            if (!waitingForAccount && fadeStart < 0f)
                fadeStart = age;
        }

        public void OnPointerClick(PointerEventData eventData) => Skip();

        private void Animate()
        {
            robot.anchoredPosition = new Vector2(0f, 10f * Mathf.Sin(age * 2.2f));
            dressed?.Animate(age);
            robot.localRotation = Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(age * 1.4f));
            // 제목은 처음 0.4초 동안 살짝 커지며 나타난다.
            float pop = Mathf.Clamp01(age / 0.4f);
            titleRect.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - pop) * (1f - pop));
            for (int i = 0; i < stars.Length; i++)
            {
                Color color = stars[i].color;
                color.a = 0.25f + 0.55f * (0.5f + 0.5f * Mathf.Sin(age * 2.5f + starPhase[i]));
                stars[i].color = color;
            }
            Color hintColor = hint.color;
            hintColor.a = 0.45f + 0.45f * Mathf.Sin(age * 3f);
            hint.color = hintColor;
            float fade = fadeStart < 0f ? 1f : 1f - Mathf.Clamp01((age - fadeStart) / FadeTime);
            group.alpha = fade;
            // 사라지기 시작하면 터치를 막지 않는다.
            group.blocksRaycasts = fadeStart < 0f;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string content, TMP_FontAsset font, int size,
            Color color, float y)
        {
            RectTransform rect = Rect(name, parent);
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.offsetMin = new Vector2(16f, -size);
            rect.offsetMax = new Vector2(-16f, size);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.text = content;
            return label;
        }

        /// <summary>배경 이미지의 탭을 스플래시에 전한다.</summary>
        private sealed class SplashTap : MonoBehaviour, IPointerClickHandler
        {
            public CleanupSplash Owner;
            public void OnPointerClick(PointerEventData eventData) => Owner?.Skip();
        }
    }
}
