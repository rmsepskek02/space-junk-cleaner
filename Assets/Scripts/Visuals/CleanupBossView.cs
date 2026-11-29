using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스 화면(F6). 본체·균열 겹침·동력 코어 빛, 위쪽의 이름과 체력 바.
    /// 격자에서는 움직이지 않고 위아래 흔들림과 기울임, 코어 맥동으로 살아 있는 듯 보이게 한다.
    /// 체력 2/3·1/3 아래에서 균열이 하나씩 늘어난다. 보스 종류마다 본체 그림이 다르고,
    /// 정거장 모듈은 보호막 고리, 화물선은 회복 중 초록 코어를 보여 준다. 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupBossView : MonoBehaviour
    {
        private static readonly Color CoreColor = new(1f, 0.45f, 0.3f);
        private static readonly Color BarFill = new(1f, 0.4f, 0.38f);
        private static readonly Color BarBack = new(0.08f, 0.11f, 0.16f, 0.9f);
        private const float MaxNameWidth = 3.4f;
        private static readonly Color ShieldColor = new(0.45f, 0.85f, 1f);
        private static readonly Color HealColor = new(0.34f, 0.95f, 0.55f);
        // 보스 세 종류가 한 바퀴 돌 때마다 같은 그림에 색을 바꾼다(1~3장 원색, 4~6장 따뜻한 색, 7~9장 차가운 색, 이후 반복).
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
        private SpriteRenderer shieldRing;
        private SpriteRenderer shieldFill;
        private float shieldAmount;
        private bool shieldOn;
        private bool healing;

        public void Build(Vector3 center, BossKind kind, string bossName, int chapter, Sprite fallback)
        {
            transform.position = center;
            tint = ChapterTints[(chapter - 1) / 3 % ChapterTints.Length];
            body = new GameObject("Boss body").transform;
            body.SetParent(transform, false);

            Sprite art = CleanupArt.BossBodyFor(kind);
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
            // 보호막(정거장 모듈). 평소에는 숨기고 켜질 때 부풀어 오른다.
            shieldFill = AddSprite("Boss shield fill", transform, CleanupArt.FxBurst, 6);
            shieldRing = AddSprite("Boss shield ring", transform, CleanupArt.FxRing, 6);
            shieldFill.enabled = shieldRing.enabled = false;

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
            // 좁은 세로 화면(가로 약 5칸)에서도 이름이 잘리지 않게, 긴 이름은 3.4칸 폭에 맞춰 글자를 줄인다(AND-002).
            float width = nameLabel.GetPreferredValues(bossName).x;
            if (width > MaxNameWidth)
                nameLabel.fontSize *= MaxNameWidth / width;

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

        /// <summary>
        /// 보스 가운데에서 좌우로 화면에 보여야 하는 폭(월드 단위). 체력 바(2.6칸)와 이름 글자 가운데 넓은 것의 절반.
        /// 카메라가 이 폭을 화면 안에 두도록 좌우 위치를 맞춘다(AND-002).
        /// </summary>
        public float HalfWidth => Mathf.Max(1.3f, nameLabel ? nameLabel.preferredWidth * 0.5f : 0f);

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

        /// <summary>보호막을 켜고 끈다(정거장 모듈).</summary>
        public void SetShield(bool on) => shieldOn = on;

        /// <summary>수리 드론이 살아 있는 동안 코어가 초록빛으로 맥동한다(화물선).</summary>
        public void SetHealing(bool on) => healing = on;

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
            Color baseGlow = healing ? Color.Lerp(CoreColor, HealColor, 0.6f + 0.4f * Mathf.Sin(age * 9f)) : CoreColor;
            Color glow = Color.Lerp(baseGlow, Color.white, 0.35f * charge);
            glow.a = 0.55f + 0.3f * pulse + 0.15f * charge;
            core.color = glow;
            bodyView.color = flash > 0f ? Color.Lerp(tint, Color.white, shieldOn ? 0.2f : 0.55f) : tint;

            // 보호막은 0.2초 동안 부풀고 꺼질 때 0.2초 동안 줄어든다.
            shieldAmount = Mathf.MoveTowards(shieldAmount, shieldOn ? 1f : 0f, delta / 0.2f);
            bool shown = shieldAmount > 0.01f;
            shieldRing.enabled = shown && shieldRing.sprite;
            shieldFill.enabled = shown && shieldFill.sprite;
            if (!shown)
                return;
            float wobble = 1f + 0.03f * Mathf.Sin(age * 7f);
            shieldRing.transform.localScale = Vector3.one * (3.6f * shieldAmount * wobble);
            shieldFill.transform.localScale = Vector3.one * (3.4f * shieldAmount);
            shieldRing.transform.localRotation = Quaternion.Euler(0f, 0f, age * 30f);
            shieldRing.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.9f * shieldAmount);
            shieldFill.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, (0.22f + 0.06f * Mathf.Sin(age * 5f)) * shieldAmount);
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
