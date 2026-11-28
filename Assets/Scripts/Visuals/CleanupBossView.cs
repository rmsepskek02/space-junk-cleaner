using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스 화면(F6). 본체·균열 겹침·동력 코어 빛, 위쪽의 이름과 체력 바.
    /// 격자에서는 움직이지 않고 위아래 흔들림과 기울임, 코어 맥동으로 살아 있는 듯 보이게 한다.
    /// 체력 2/3·1/3 아래에서 균열이 하나씩 늘어난다. 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupBossView : MonoBehaviour
    {
        private static readonly Color CoreColor = new(1f, 0.45f, 0.3f);
        private static readonly Color BarFill = new(1f, 0.4f, 0.38f);
        private static readonly Color BarBack = new(0.08f, 0.11f, 0.16f, 0.9f);
        // 챕터마다 같은 그림에 색만 바꾼다(1장 원색, 2장 따뜻한 색, 3장 차가운 색, 이후 반복).
        private static readonly Color[] ChapterTints =
        {
            Color.white, new(1f, 0.86f, 0.74f), new(0.78f, 0.9f, 1f)
        };

        private Transform body;
        private SpriteRenderer bodyView;
        private SpriteRenderer crackLight;
        private SpriteRenderer crackHeavy;
        private SpriteRenderer core;
        private Transform barFill;
        private TextMeshPro nameLabel;
        private Color tint;
        private float age;
        private float flash;
        private float charge;

        public void Build(Vector3 center, string bossName, int chapter, Sprite fallback)
        {
            transform.position = center;
            tint = ChapterTints[(chapter - 1) % ChapterTints.Length];
            body = new GameObject("Boss body").transform;
            body.SetParent(transform, false);

            Sprite art = CleanupArt.BossBody;
            bodyView = AddSprite("Boss art", body, art ? art : fallback, 3);
            if (!art)
            {
                bodyView.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
                tint *= new Color(0.85f, 0.55f, 0.5f);
            }
            bodyView.color = tint;
            crackLight = AddSprite("Boss crack 1", body, CleanupArt.BossCracks is { Length: > 0 } c1 ? c1[0] : null, 4);
            crackHeavy = AddSprite("Boss crack 2", body, CleanupArt.BossCracks is { Length: > 1 } c2 ? c2[1] : null, 4);
            crackLight.enabled = crackHeavy.enabled = false;
            core = AddSprite("Boss core", body, CleanupArt.FxBurst, 5);
            core.color = CoreColor;

            // 이름과 체력 바. 보스 위쪽 1.9칸.
            nameLabel = new GameObject("Boss name").AddComponent<TextMeshPro>();
            nameLabel.transform.SetParent(transform, false);
            nameLabel.transform.localPosition = new Vector3(0f, 2.05f, 0f);
            nameLabel.font = UiFonts.BoldOutline;
            nameLabel.fontSize = 3.4f;
            nameLabel.alignment = TextAlignmentOptions.Center;
            nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            nameLabel.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
            nameLabel.sortingOrder = 7;
            nameLabel.color = Color.white;
            nameLabel.text = bossName;

            SpriteRenderer back = AddSprite("Boss bar back", transform, fallback, 6);
            back.transform.localPosition = new Vector3(0f, 1.7f, 0f);
            back.transform.localScale = new Vector3(2.6f, 0.16f, 1f);
            back.color = BarBack;
            SpriteRenderer fill = AddSprite("Boss bar fill", transform, fallback, 7);
            barFill = fill.transform;
            barFill.localScale = new Vector3(2.5f, 0.1f, 1f);
            barFill.localPosition = new Vector3(0f, 1.7f, 0f);
            fill.color = BarFill;
            SetHealth(1d);
        }

        /// <summary>남은 체력 비율(0~1). 체력 바와 균열을 바꾼다.</summary>
        public void SetHealth(double ratio)
        {
            float value = Mathf.Clamp01((float)ratio);
            barFill.localScale = new Vector3(2.5f * value, 0.1f, 1f);
            barFill.localPosition = new Vector3(-1.25f * (1f - value), 1.7f, 0f);
            crackLight.enabled = value < 2f / 3f && crackLight.sprite;
            crackHeavy.enabled = value < 1f / 3f && crackHeavy.sprite;
        }

        /// <summary>맞을 때 잠깐 밝게 깜박인다.</summary>
        public void Hit() => flash = 0.12f;

        /// <summary>파편 발사 예고 동안 코어가 크게 충전된다(0~1).</summary>
        public void SetCharge(float amount) => charge = Mathf.Clamp01(amount);

        private void Update()
        {
            float delta = Time.deltaTime;
            age += delta;
            flash = Mathf.Max(0f, flash - delta);
            body.localPosition = new Vector3(0f, 0.06f * Mathf.Sin(age * 1.7f), 0f);
            body.localRotation = Quaternion.Euler(0f, 0f, 2.5f * Mathf.Sin(age * 1.1f));
            float pulse = 0.5f + 0.5f * Mathf.Sin(age * 5f);
            core.transform.localScale = Vector3.one * (0.95f + 0.25f * pulse + 0.9f * charge);
            Color glow = Color.Lerp(CoreColor, Color.white, 0.35f * charge);
            glow.a = 0.55f + 0.3f * pulse + 0.15f * charge;
            core.color = glow;
            bodyView.color = flash > 0f ? Color.Lerp(tint, Color.white, 0.55f) : tint;
        }

        private static SpriteRenderer AddSprite(string name, Transform parent, Sprite sprite, int order)
        {
            var view = new GameObject(name).AddComponent<SpriteRenderer>();
            view.transform.SetParent(parent, false);
            view.sprite = sprite;
            view.sortingOrder = order;
            return view;
        }
    }
}
