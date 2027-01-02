using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스 화면(F6). 본체·균열 겹침·동력 코어 빛. 이름과 체력 바는 HUD 상단에 고정해 보여 준다
    /// (카메라가 로봇만 따라가 보스가 화면 끝에 걸려도 읽히게 한다).
    /// 격자에서는 움직이지 않고 위아래 흔들림과 기울임, 코어 맥동으로 살아 있는 듯 보이게 한다.
    /// 체력 2/3·1/3 아래에서 균열이 하나씩 늘어난다. 보스 종류마다 본체 그림이 다르고,
    /// 정거장 모듈은 보호막 고리, 화물선은 회복 중 초록 코어를 보여 준다. 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupBossView : MonoBehaviour
    {
        private static readonly Color CoreColor = new(1f, 0.45f, 0.3f);
        private static readonly Color ShieldColor = new(0.45f, 0.85f, 1f);
        private static readonly Color HealColor = new(0.34f, 0.95f, 0.55f);
        // 반사막(금성)은 보호막 고리를 금빛으로, 폭주(수성)는 몸체를 붉게 달군다(12-15).
        private static readonly Color ReflectColor = new(1f, 0.82f, 0.4f);
        private static readonly Color RampageColor = new(1f, 0.32f, 0.25f);
        private static readonly Color CoreChargeColor = new(1f, 0.95f, 0.55f);
        private static readonly Color ExposedColor = new(0.45f, 1f, 0.85f);
        // 어둠(떠돌이 행성): 몸체는 그림자, 눈만 노랗게 빛난다.
        private static readonly Color ShadowColor = new(0.2f, 0.18f, 0.32f);
        // 폭발(프록시마): 터지기 1초 전 노랗게 부푼다.
        private static readonly Color FlareColor = new(1f, 0.86f, 0.35f);
        private static readonly Color NightEyeColor = new(1f, 0.85f, 0.4f);
        // 보스 세 종류가 한 바퀴 돌 때마다 같은 그림에 색을 바꾼다(1~3장 원색, 4~6장 따뜻한 색, 7~9장 차가운 색, 이후 반복).
        private static readonly Color[] ChapterTints =
        {
            Color.white, new(1f, 0.86f, 0.74f), new(0.78f, 0.9f, 1f)
        };

        private Transform body;
        private SpriteRenderer bodyView;

        internal Bounds GlareBodyBounds
        {
            get
            {
                Bounds bounds = bodyView.bounds;
                if (glare && glare.sprite && glareOn)
                    bounds.Encapsulate(glare.bounds);
                return bounds;
            }
        }
        internal Bounds PatternBounds
        {
            get
            {
                Bounds bounds = bodyView.bounds;
                if (tuneRing.enabled)
                    bounds.Encapsulate(tuneRing.bounds);
                if (tuneIcon.enabled)
                    bounds.Encapsulate(tuneIcon.bounds);
                if (shell.enabled)
                    bounds.Encapsulate(shell.bounds);
                return bounds;
            }
        }

        /// <summary>
        /// 카메라가 담을 몸 크기. 흔들림(위아래 0.06, 기울기 2.5도)이 닿는 끝까지 넉넉히 잡은 고정 크기라
        /// 몸이 흔들려도 화면 크기가 따라 출렁이지 않는다.
        /// </summary>
        internal Bounds FrameBounds
        {
            get
            {
                Vector3 size = bodyView.sprite ? Vector3.Scale(bodyView.sprite.bounds.size, bodyView.transform.localScale) : Vector3.one;
                const float tilt = 2.5f * Mathf.Deg2Rad;
                var reach = new Vector3(size.x + size.y * tilt + 0.12f, size.y + size.x * tilt + 0.12f, 0f);
                return new Bounds(transform.position, Vector3.Scale(reach, transform.localScale));
            }
        }

        private SpriteRenderer drill;
        private SpriteRenderer crackLight;
        private SpriteRenderer crackHeavy;
        private SpriteRenderer core;
        private Color tint;
        private float age;
        private float flash;
        private float charge;
        private SpriteRenderer shieldRing;
        private SpriteRenderer shieldFill;
        private float shieldAmount;
        private bool shieldOn;
        private bool reflectOn;
        private bool rampage;
        private bool healing;
        private Vector3 home;
        private bool coreCharging;
        private float coreProgress;
        private bool exposed;
        private SpriteRenderer tuneRing;
        private SpriteRenderer tuneIcon;
        private float tuneAge;
        private SpriteRenderer shell;
        private float shellRatio;
        private float shellKick;
        private bool dark;
        private float darkness;
        private SpriteRenderer heat;
        private float heatRatio;
        private float heatAmount;
        private float flareWarning;
        private SpriteRenderer flareRing;
        private float flareAge = 1f;
        private SpriteRenderer day;
        private SpriteRenderer nextDay;
        // 세 점(알파 센타우리): 768픽셀 본체 안의 자리(위, 왼쪽, 오른쪽)와 남은 밝기.
        private static readonly Vector2[] DotPlaces = { new(0f, 0.664f), new(-0.633f, -0.398f), new(0.633f, -0.398f) };
        private SpriteRenderer[] dots;
        private int dotsOut;
        private SpriteRenderer wear;
        // 구름 옷(루만 16): 768픽셀 본체 위쪽 동그라미 자리와 지름(칸).
        private static readonly Vector2 CloudPlace = new(0f, 1.0625f);
        private const float CloudIconSize = 0.36f;
        private SpriteRenderer cloud;
        private SpriteRenderer cloudIcon;
        private bool cloudOn;
        private float cloudAmount;
        // 눈부심(시리우스). 테두리 선은 보스의 가장 가까운 칸에서 잰 거리로 그린다.
        private SpriteRenderer glare;
        private LineRenderer glareEdge;
        private bool glareOn;
        private float glareAmount;
        private float glareWarning;
        private int glareCells;
        private SpriteRenderer dust;
        private float dustAmount;
        private float dustGoal;

        public void Build(Vector3 center, StageInfo stage, Sprite fallback, float scale = 1f)
        {
            transform.position = center;
            transform.localScale = new Vector3(scale, scale, 1f);
            home = center;
            tint = stage.Boss != null ? Color.white : ChapterTints[(stage.Chapter - 1) / 3 % ChapterTints.Length];
            body = new GameObject("Boss body").transform;
            body.SetParent(transform, false);

            Sprite art = stage.Boss?.body;
            if (!art)
                art = CleanupArt.BossBodyFor(CleanupBoss.Kind(stage));
            bodyView = AddSprite("Boss art", body, art ? art : fallback, 3);
            if (!art)
            {
                bodyView.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
                tint *= new Color(0.85f, 0.55f, 0.5f);
            }
            bodyView.color = tint;
            if (stage.Boss?.drill is Sprite drillArt && drillArt)
            {
                drill = AddSprite("Boss drill", body, drillArt, 4);
                drill.transform.localPosition = new Vector3(0f, -0.78f, 0f);
            }
            crackLight = AddSprite("Boss crack 1", body, CleanupArt.BossCracks is { Length: > 0 } c1 ? c1[0] : null, 4);
            crackHeavy = AddSprite("Boss crack 2", body, CleanupArt.BossCracks is { Length: > 1 } c2 ? c2[1] : null, 4);
            crackLight.enabled = crackHeavy.enabled = false;
            core = AddSprite("Boss core", body, CleanupArt.FxBurst, 5);
            core.color = CoreColor;
            // 보호막(정거장 모듈). 평소에는 숨기고 켜질 때 부풀어 오른다.
            shieldFill = AddSprite("Boss shield fill", transform, CleanupArt.FxBurst, 6);
            shieldRing = AddSprite("Boss shield ring", transform, CleanupArt.FxRing, 6);
            shieldFill.enabled = shieldRing.enabled = false;

            // 공명(태양권 경계). 고리와 차례인 무기 그림.
            tuneRing = AddSprite("Boss tune ring", transform, CleanupArt.FxRing, 6);
            tuneIcon = AddSprite("Boss tune icon", transform, null, 8);
            tuneIcon.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            tuneRing.enabled = tuneIcon.enabled = false;
            // 얼음 껍질(오르트 구름). 몸체와 함께 흔들린다.
            shell = AddSprite("Boss shell", body, null, 6);
            shell.enabled = false;
            // 폭발(프록시마). 달아오른 몸은 본체와 같은 자리에 겹치고, 고리는 터질 때만 번진다.
            heat = AddSprite("Boss heat", body, null, 4);
            flareRing = AddSprite("Boss flare ring", transform, CleanupArt.FxRing, 6);
            heat.enabled = flareRing.enabled = false;
            // 새벽(프록시마 b). 위쪽이 낮인 그림을 90도씩 돌려 겹친다.
            day = AddSprite("Boss day", body, null, 4);
            nextDay = AddSprite("Boss next day", body, null, 4);
            day.enabled = nextDay.enabled = false;
            // 두꺼운 문(바너드별). 체력이 줄수록 진해지는 금.
            wear = AddSprite("Boss wear", body, null, 5);
            wear.enabled = false;
            glare = AddSprite("Boss glare", body, null, 4);
            glare.enabled = false;
            // 먼지 띠(에리다누스자리 엡실론). 본체 앞을 두르는 먼지.
            dust = AddSprite("Boss dust", body, null, 6);
            dust.enabled = false;
            cloud = AddSprite("Boss cloud", body, null, 6);
            cloudIcon = AddSprite("Boss cloud icon", body, null, 7);
            cloudIcon.transform.localPosition = CloudPlace;
            cloud.enabled = cloudIcon.enabled = false;
            dots = new SpriteRenderer[DotPlaces.Length];
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i] = AddSprite($"Boss dot {i + 1}", body, null, 5);
                dots[i].transform.localPosition = DotPlaces[i];
            }

            SetHealth(1d);
        }

        /// <summary>어둠: 0.3초 동안 그림자로 바뀌거나 돌아온다.</summary>
        public void SetDark(bool on) => dark = on;

        /// <summary>폭발: 열 비율(0~1)만큼 달아오른 그림을 겹친다.</summary>
        public void SetHeat(Sprite art, float ratio)
        {
            heat.sprite = art;
            heatRatio = Mathf.Clamp01(ratio);
        }

        /// <summary>폭발 예고(0~1). 몸이 노랗게 부푼다.</summary>
        public void SetFlareWarning(float amount) => flareWarning = Mathf.Clamp01(amount);

        /// <summary>새벽: 낮인 쪽(CleanupBoss.DaySides 차례)과 다음 쪽의 진하기. 0이면 끈다.</summary>
        public void SetDay(Sprite art, int side, float now, float next)
        {
            ShowDay(day, art, side, now);
            ShowDay(nextDay, art, side + 1, next);
        }

        private static void ShowDay(SpriteRenderer view, Sprite art, int side, float alpha)
        {
            view.sprite = art;
            view.enabled = art && alpha > 0f;
            view.color = new Color(1f, 1f, 1f, alpha);
            Vector2Int to = CleanupBoss.DaySides[side % CleanupBoss.DaySides.Length];
            view.transform.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, to));
        }

        /// <summary>먼지 띠: 두른 먼지의 진하기(0~1). 0이면 걷힌다.</summary>
        public void SetDust(Sprite art, float amount)
        {
            dust.sprite = art;
            dustGoal = Mathf.Clamp01(amount);
        }

        /// <summary>눈부심: on이면 금빛 꽃잎을 겹치고, warning(0~1) 동안은 가운데 빛과 cells칸 테두리만 노랗게 한다.</summary>
        public void SetGlare(Sprite art, bool on, float warning, int cells)
        {
            glare.sprite = art;
            glareOn = on;
            glareWarning = Mathf.Clamp01(warning);
            if (glareCells == cells)
                return;
            glareCells = cells;
            if (!glareEdge)
            {
                glareEdge = new GameObject("Boss glare edge").AddComponent<LineRenderer>();
                glareEdge.transform.SetParent(transform, false);
                glareEdge.useWorldSpace = false;
                glareEdge.loop = true;
                glareEdge.widthMultiplier = 0.07f;
                glareEdge.sharedMaterial = bodyView.sharedMaterial;
                glareEdge.sortingOrder = 1;
            }
            const int steps = 12;
            glareEdge.positionCount = 4 * (steps + 1);
            float radius = cells - 0.55f;
            for (int corner = 0; corner < 4; corner++)
            {
                var middle = new Vector2(corner is 0 or 3 ? 1f : -1f, corner < 2 ? 1f : -1f);
                for (int step = 0; step <= steps; step++)
                {
                    float angle = (corner + step / (float)steps) * Mathf.PI * 0.5f;
                    glareEdge.SetPosition(corner * (steps + 1) + step, middle + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                }
            }
        }

        /// <summary>구름 옷: 구름을 두르고 동그라미 안에 막힌 무기 그림을 넣는다. art가 null이면 걷힌다.</summary>
        public void SetCloud(Sprite art, Sprite icon)
        {
            cloudOn = art;
            if (!art)
                return;
            cloud.sprite = art;
            cloudIcon.sprite = icon;
            cloudAmount = Mathf.Min(cloudAmount, 0.35f);
        }

        /// <summary>두꺼운 문: 줄어든 체력(0~1)만큼 금이 진해진다. 전용 그림이 있으므로 어디서나 쓰는 균열은 끈다.</summary>
        public void SetWear(Sprite art, float amount)
        {
            wear.sprite = art;
            wear.enabled = art && amount > 0f;
            wear.color = new Color(1f, 1f, 1f, Mathf.Clamp01(amount * 1.15f));
            crackLight.enabled = crackHeavy.enabled = false;
        }

        /// <summary>세 점: 앞에서부터 off개가 꺼졌다. 어둠 속에서도 점은 그대로 빛난다.</summary>
        public void SetDots(Sprite art, int off)
        {
            foreach (SpriteRenderer view in dots)
                view.sprite = art;
            dotsOut = off;
        }

        /// <summary>폭발: 고리가 한 번 번진다. 눈부시지 않게 화면은 번쩍이지 않는다.</summary>
        public void Flare() => flareAge = 0f;

        /// <summary>얼음 껍질: 남은 비율(0~1)만큼 진하게 보인다. 바뀔 때마다 살짝 튄다. 0이면 끈다.</summary>
        public void SetShell(Sprite art, float ratio)
        {
            shell.sprite = art;
            shell.enabled = art && ratio > 0f;
            shellKick = ratio > shellRatio ? 1f : 0.25f;
            shellRatio = Mathf.Clamp01(ratio);
        }

        /// <summary>공명: 고리 색과 차례인 무기 그림을 바꾼다. 색이 null이면 끈다.</summary>
        public void SetResonance(Color? color, Sprite icon)
        {
            tuneAge = 0f;
            tuneRing.enabled = color.HasValue && tuneRing.sprite;
            tuneRing.color = color ?? Color.clear;
            tuneIcon.sprite = icon;
            tuneIcon.enabled = color.HasValue && icon;
        }

        /// <summary>남은 체력 비율(0~1). 균열을 바꾼다(체력 바는 HUD).</summary>
        public void SetHealth(double ratio)
        {
            float value = Mathf.Clamp01((float)ratio);
            crackLight.enabled = value < 2f / 3f && crackLight.sprite;
            crackHeavy.enabled = value < 1f / 3f && crackHeavy.sprite;
        }

        /// <summary>맞을 때 잠깐 밝게 깜박인다.</summary>
        public void Hit() => flash = 0.12f;

        /// <summary>보호막을 켜고 끈다(정거장 모듈).</summary>
        public void SetShield(bool on) => shieldOn = on;

        /// <summary>반사막을 켜고 끈다(금성). 보호막 고리를 금빛으로 쓴다.</summary>
        public void SetReflect(bool on) => reflectOn = on;

        /// <summary>폭주(수성). 몸체가 붉게 맥동한다.</summary>
        public void SetRampage(bool on) => rampage = on;

        /// <summary>수리 드론이 살아 있는 동안 코어가 초록빛으로 맥동한다(화물선).</summary>
        public void SetHealing(bool on) => healing = on;

        /// <summary>파편 발사 예고 동안 코어가 크게 충전된다(0~1).</summary>
        public void SetCharge(float amount) => charge = Mathf.Clamp01(amount);

        /// <summary>충전 공격: 핵이 노랗게 크게 빛나고, 끊기까지 채운 만큼(progress) 줄어든다.</summary>
        public void SetCoreCharge(bool on, float progress)
        {
            coreCharging = on;
            coreProgress = Mathf.Clamp01(progress);
        }

        /// <summary>충전을 끊어 피해 2배인 동안 몸체가 청록으로 깜빡인다.</summary>
        public void SetExposed(bool on) => exposed = on;

        /// <summary>분열한 작은 보스 둘이 같은 상태를 보이도록 다른 쪽 상태를 그대로 따른다.</summary>
        public void Mirror(CleanupBossView source)
        {
            shieldOn = source.shieldOn;
            reflectOn = source.reflectOn;
            rampage = source.rampage;
            healing = source.healing;
            charge = source.charge;
            coreCharging = source.coreCharging;
            coreProgress = source.coreProgress;
            exposed = source.exposed;
        }

        /// <summary>좌우 이동(목성). 새 중심으로 0.3초 남짓 미끄러진다.</summary>
        public void MoveTo(Vector3 center) => home = center;

        private void Update()
        {
            float delta = Time.deltaTime;
            age += delta;
            transform.position = Vector3.MoveTowards(transform.position, home, delta * 6f);
            flash = Mathf.Max(0f, flash - delta);
            body.localPosition = new Vector3(0f, 0.06f * Mathf.Sin(age * 1.7f), 0f);
            body.localRotation = Quaternion.Euler(0f, 0f, 2.5f * Mathf.Sin(age * 1.1f));
            if (drill)
            {
                drill.transform.localPosition = new Vector3(0f, -0.78f - 0.28f * charge, 0f);
                drill.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 24f) * 8f * charge);
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(age * 5f);
            core.transform.localScale = Vector3.one * (coreCharging
                ? (1.9f + 0.35f * Mathf.Sin(age * 16f)) * (1f - 0.55f * coreProgress)
                : 0.95f + 0.25f * pulse + 0.9f * charge + 2.6f * flareWarning + 0.8f * glareWarning);
            Color baseGlow = rampage ? Color.Lerp(CoreColor, RampageColor, 0.5f + 0.5f * Mathf.Sin(age * 12f))
                : healing ? Color.Lerp(CoreColor, HealColor, 0.6f + 0.4f * Mathf.Sin(age * 9f)) : CoreColor;
            if (coreCharging)
                baseGlow = Color.Lerp(CoreChargeColor, Color.white, 0.3f + 0.3f * Mathf.Sin(age * 16f));
            else if (exposed)
                baseGlow = ExposedColor;
            darkness = Mathf.MoveTowards(darkness, dark ? 1f : 0f, delta / 0.3f);
            baseGlow = Color.Lerp(baseGlow, NightEyeColor, darkness);
            baseGlow = Color.Lerp(baseGlow, FlareColor, Mathf.Min(1f, 2f * Mathf.Max(flareWarning, glareWarning)));
            Color glow = Color.Lerp(baseGlow, Color.white, 0.35f * charge);
            glow.a = coreCharging ? 0.95f : 0.55f + 0.3f * pulse + 0.15f * charge;
            glow.a = Mathf.Lerp(glow.a, 0.95f, Mathf.Max(flareWarning, glareWarning));
            core.color = glow;
            Color bodyTint = rampage ? Color.Lerp(tint, RampageColor, 0.35f + 0.2f * Mathf.Sin(age * 12f))
                : exposed ? Color.Lerp(tint, ExposedColor, 0.3f + 0.2f * Mathf.Sin(age * 14f)) : tint;
            bodyTint = Color.Lerp(bodyTint, ShadowColor, darkness);
            // 보라색 몸에 노란색을 곱하면 회색이 되므로 몸 색은 두고 가운데 빛을 노랗게 키운다.
            body.localScale = Vector3.one * (1f + 0.12f * flareWarning);
            Color crack = Color.Lerp(Color.white, ShadowColor, darkness);
            crackLight.color = crackHeavy.color = crack;
            bodyView.color = flash > 0f ? Color.Lerp(bodyTint, Color.white, shieldOn || reflectOn || dark ? 0.2f : 0.55f) : bodyTint;

            if (shell.enabled)
            {
                shellKick = Mathf.MoveTowards(shellKick, 0f, delta * 3f);
                shell.transform.localScale = Vector3.one * (1.06f + 0.22f * shellKick);
                shell.color = new Color(1f, 1f, 1f, 0.4f + 0.6f * shellRatio);
            }
            heatAmount = Mathf.MoveTowards(heatAmount, heatRatio, delta * 0.6f);
            heat.enabled = heat.sprite && heatAmount > 0f;
            if (heat.enabled)
            {
                Color hot = Color.Lerp(Color.white, FlareColor, 0.6f * flareWarning);
                hot.a = heatAmount;
                heat.color = hot;
            }
            dustAmount = Mathf.MoveTowards(dustAmount, dustGoal, delta * 1.5f);
            dust.enabled = dust.sprite && dustAmount > 0f;
            dust.color = new Color(1f, 1f, 1f, dustAmount);
            glareAmount = Mathf.MoveTowards(glareAmount, glareOn ? 1f : 0f, delta / 0.3f);
            glare.enabled = glare.sprite && glareAmount > 0f;
            glare.color = new Color(1f, 1f, 1f, glareAmount);
            if (glareEdge)
            {
                float edge = Mathf.Max(0.8f * glareWarning, 0.5f * glareAmount);
                glareEdge.enabled = edge > 0f;
                glareEdge.startColor = glareEdge.endColor = new Color(FlareColor.r, FlareColor.g, FlareColor.b, edge);
            }
            cloudAmount = Mathf.MoveTowards(cloudAmount, cloudOn ? 1f : 0f, delta / 0.5f);
            cloud.enabled = cloud.sprite && cloudAmount > 0f;
            cloudIcon.enabled = cloud.enabled && cloudIcon.sprite;
            if (cloud.enabled)
            {
                cloud.color = cloudIcon.color = new Color(1f, 1f, 1f, cloudAmount);
                cloud.transform.localPosition = new Vector3(0.05f * Mathf.Sin(age * 0.9f), 0f, 0f);
                cloud.transform.localScale = Vector3.one * (1.12f - 0.12f * cloudAmount);
                if (cloudIcon.enabled)
                {
                    cloudIcon.transform.localPosition = (Vector3)CloudPlace + cloud.transform.localPosition;
                    Vector3 size = cloudIcon.sprite.bounds.size;
                    cloudIcon.transform.localScale = Vector3.one * (CloudIconSize / Mathf.Max(0.01f, Mathf.Max(size.x, size.y)));
                }
            }
            for (int i = 0; i < dots.Length; i++)
            {
                if (!dots[i].sprite)
                    continue;
                Color lit = dots[i].color;
                lit.a = Mathf.MoveTowards(lit.a, i < dotsOut ? 0f : 1f, delta / 0.4f);
                dots[i].color = lit;
                // 지금 규칙을 내는 점은 조금 크게 숨 쉰다.
                dots[i].transform.localScale = Vector3.one * (i == dotsOut ? 1.08f + 0.1f * Mathf.Sin(age * 5f) : 1f);
            }
            flareAge = Mathf.Min(1f, flareAge + delta / 0.7f);
            flareRing.enabled = flareAge < 1f && flareRing.sprite;
            if (flareRing.enabled)
            {
                flareRing.transform.localScale = Vector3.one * Mathf.Lerp(2.6f, 7f, 1f - (1f - flareAge) * (1f - flareAge));
                flareRing.color = new Color(FlareColor.r, FlareColor.g, FlareColor.b, 0.7f * (1f - flareAge));
            }
            if (tuneRing.enabled)
            {
                // 차례가 바뀌면 고리가 크게 번졌다가 자리를 잡는다.
                tuneAge += delta;
                float settle = Mathf.Exp(-5f * tuneAge);
                tuneRing.transform.localScale = Vector3.one * (3.9f + 1.4f * settle + 0.08f * Mathf.Sin(age * 6f));
                tuneRing.transform.localRotation = Quaternion.Euler(0f, 0f, -age * 40f);
                if (tuneIcon.enabled)
                    tuneIcon.transform.localScale = Vector3.one * (0.62f / Mathf.Max(0.01f, tuneIcon.sprite.bounds.size.y) * (1f + 0.6f * settle));
            }

            // 보호막은 0.2초 동안 부풀고 꺼질 때 0.2초 동안 줄어든다.
            shieldAmount = Mathf.MoveTowards(shieldAmount, shieldOn || reflectOn ? 1f : 0f, delta / 0.2f);
            bool shown = shieldAmount > 0.01f;
            shieldRing.enabled = shown && shieldRing.sprite;
            shieldFill.enabled = shown && shieldFill.sprite;
            if (!shown)
                return;
            float wobble = 1f + 0.03f * Mathf.Sin(age * 7f);
            shieldRing.transform.localScale = Vector3.one * (3.6f * shieldAmount * wobble);
            shieldFill.transform.localScale = Vector3.one * (3.4f * shieldAmount);
            shieldRing.transform.localRotation = Quaternion.Euler(0f, 0f, age * 30f);
            Color ring = reflectOn ? ReflectColor : ShieldColor;
            shieldRing.color = new Color(ring.r, ring.g, ring.b, 0.9f * shieldAmount);
            shieldFill.color = new Color(ring.r, ring.g, ring.b, (0.22f + 0.06f * Mathf.Sin(age * 5f)) * shieldAmount);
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
