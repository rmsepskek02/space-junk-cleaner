using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 레이저 빔·발사구 섬광·명중 불꽃, 잔해 파괴 섬광·파편과 고철 숫자 연출.
    /// 객체를 미리 만들어 재사용하며 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupEffects : MonoBehaviour
    {
        private const int ShardsPerBreak = 7;
        private const int SparksPerHit = 4;
        private const float ShardLife = 0.5f;
        private const float BurstLife = 0.18f;
        private const float MuzzleLife = 0.1f;
        private const float ImpactLife = 0.15f;
        private const float SparkLife = 0.25f;
        private const float PopupLife = 0.8f;
        private const float PopupRise = 0.7f;
        // 레이저는 잔해 중심이 아니라 로봇 쪽 표면에서 멈춘다.
        private const float ImpactInset = 0.2f;
        private const int PopupOrder = 10;
        private static readonly Color Mint = new(0.43f, 1f, 0.85f);
        private static readonly Color Gold = new(1f, 0.84f, 0.42f);
        private static readonly Color Orange = new(1f, 0.6f, 0.3f);
        private static readonly Color[] Festive = { Mint, Gold, Color.white, Orange };

        private readonly List<Particle> active = new();
        private readonly Dictionary<Kind, Stack<SpriteRenderer>> pools = new();
        private readonly List<Popup> popups = new();
        private readonly Stack<TextMeshPro> freePopups = new();
        private readonly List<Firework> pendingFireworks = new();
        private float clock;
        private readonly List<Pulse> pulses = new();

        private struct Pulse
        {
            public Transform Target;
            public float Age;
        }

        /// <summary>레이저 레벨별 색. Lv. 1 민트, 2 하늘색, 3 보라, 4 이상 금색.</summary>
        public static Color LaserColor(int level) => level switch
        {
            <= 1 => Mint,
            2 => new Color(0.4f, 0.82f, 1f),
            3 => new Color(0.74f, 0.52f, 1f),
            _ => new Color(1f, 0.82f, 0.36f)
        };

        // 레벨마다 빔이 18%씩 굵어진다.
        private static float BeamWidth(int level) => 1f + 0.18f * (Mathf.Max(1, level) - 1);

        private enum Kind { Shard, Burst, Beam, Muzzle, Impact, Spark, Confetti, Ring, Sparkle, Warp, Warning, Arc, Bolt, Slash, Saw, Shock, Missile, Rail, Drone, Plasma, Boomerang, Strike }

        /// <summary>레이저 그림이 있으면 true. 없으면 호출자가 기존 막대 빔을 그린다.</summary>
        public bool HasLaserArt => CleanupArt.FxBeam;
        private bool reducedSkip;

        private struct Particle
        {
            public Kind Kind;
            public SpriteRenderer View;
            public Vector3 Velocity;
            public float Spin;
            public float Age;
            public float Life;
            public float ScaleFrom;
            public float ScaleTo;
            public float Length;
            public Vector3 Origin;
            public Vector3 Target;
            public Color Color;
            // 이만큼(초) 기다렸다가 나타난다(미사일 폭발처럼 날아간 뒤의 연출).
            public float Delay;
        }

        private struct Firework
        {
            public float At;
            public Vector3 Position;
            public Color Color;
        }

        private struct Popup
        {
            public TextMeshPro Label;
            public Vector3 Origin;
            public Color Color;
            public float Age;
        }

        public void PlayLaser(Vector3 start, Vector3 target, float duration, int level, Color laser)
        {
            float width = BeamWidth(level);
            Vector3 offset = target - start;
            float distance = offset.magnitude;
            if (distance < 0.0001f)
                return;
            Vector3 direction = offset / distance;
            Vector3 hit = target - direction * Mathf.Min(ImpactInset, distance * 0.5f);
            float length = (hit - start).magnitude;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            Spawn(Kind.Beam, CleanupArt.FxBeam, 8, (start + hit) * 0.5f, angle,
                new Particle { Life = duration, ScaleFrom = width, ScaleTo = 0.25f * width, Length = length, Color = laser });
            Spawn(Kind.Muzzle, CleanupArt.FxMuzzle, 9, start, Random.value * 90f,
                new Particle { Life = MuzzleLife, ScaleFrom = 0.7f * width, ScaleTo = 1.4f * width, Color = Color.Lerp(laser, Color.white, 0.4f) });
            PlayImpact(hit, direction);
        }

        /// <summary>명중 불꽃. direction은 빔이 나아가는 방향이며 불꽃은 반대쪽으로 튄다. 관통한 뒤 잔해에도 쓴다.</summary>
        public void PlayImpact(Vector3 hit, Vector3 direction)
        {
            Spawn(Kind.Impact, CleanupArt.FxImpact, 9, hit, Random.value * 90f,
                new Particle { Life = ImpactLife, ScaleFrom = 0.5f, ScaleTo = 1.1f, Color = Color.white });

            for (int i = 0; i < SparksPerHit; i++)
            {
                float spread = Random.Range(-70f, 70f) + 180f;
                Vector3 sparkDirection = Quaternion.Euler(0f, 0f, spread) * direction;
                Spawn(Kind.Spark, CleanupArt.FxSpark, 9, hit,
                    Mathf.Atan2(sparkDirection.y, sparkDirection.x) * Mathf.Rad2Deg,
                    new Particle
                    {
                        Velocity = sparkDirection * Random.Range(2f, 3.5f),
                        Life = SparkLife * Random.Range(0.7f, 1.1f),
                        ScaleFrom = Random.Range(1.1f, 1.6f),
                        Color = Color.white
                    });
            }
        }

        public void PlayBreak(Vector3 position, CleanupBalance.DebrisKind kind)
        {
            (Color main, Color accent) = kind switch
            {
                CleanupBalance.DebrisKind.Light => (new Color(0.74f, 0.84f, 0.9f), new Color(0.24f, 0.36f, 0.58f)),
                CleanupBalance.DebrisKind.Metal => (new Color(0.58f, 0.66f, 0.88f), new Color(0.36f, 0.42f, 0.66f)),
                _ => (new Color(1f, 0.6f, 0.3f), new Color(0.98f, 0.8f, 0.32f))
            };

            Spawn(Kind.Burst, CleanupArt.FxBurst, 5, position, 0f,
                new Particle { Life = BurstLife, ScaleFrom = 0.5f, ScaleTo = 1.6f, Color = Color.Lerp(main, Color.white, 0.5f) });

            float offset = Random.value * 360f;
            for (int i = 0; i < ShardsPerBreak; i++)
            {
                float angle = (offset + i * 360f / ShardsPerBreak + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Spawn(Kind.Shard, CleanupArt.FxShard, 4, position + direction * 0.12f, Random.value * 360f,
                    new Particle
                    {
                        Velocity = direction * Random.Range(1.6f, 2.8f),
                        Spin = Random.Range(-540f, 540f),
                        Life = ShardLife * Random.Range(0.8f, 1.1f),
                        ScaleFrom = Random.Range(0.55f, 1f),
                        Color = i % 3 == 0 ? accent : main
                    });
            }
        }

        /// <summary>구역 청소 완료 축하. 1.6초에 걸친 축포 7번과 솟았다 떨어지는 색종이 40조각.</summary>
        public void PlayCelebration(Vector3 center)
        {
            for (int i = 0; i < 7; i++)
            {
                Vector3 offset = (Vector3)(Random.insideUnitCircle * 2.4f) + new Vector3(0f, 0.8f, 0f);
                pendingFireworks.Add(new Firework
                {
                    At = clock + i * 0.22f + Random.Range(0f, 0.08f),
                    Position = center + offset,
                    Color = Festive[i % Festive.Length]
                });
            }

            for (int i = 0; i < 40; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, 0f, Random.Range(-55f, 55f)) * Vector3.up;
                Spawn(Kind.Confetti, CleanupArt.FxConfetti, 11, center, Random.value * 360f,
                    new Particle
                    {
                        Velocity = direction * Random.Range(4.5f, 7.5f),
                        Spin = Random.Range(-720f, 720f),
                        Life = Random.Range(1.4f, 2f),
                        ScaleFrom = Random.Range(1.2f, 1.8f),
                        Color = Festive[i % Festive.Length]
                    });
            }
        }

        private void LaunchFirework(Firework firework)
        {
            Spawn(Kind.Burst, CleanupArt.FxBurst, 9, firework.Position, Random.value * 90f,
                new Particle { Life = 0.35f, ScaleFrom = 0.5f, ScaleTo = 2.6f, Color = firework.Color });
            for (int i = 0; i < 10; i++)
            {
                float angle = (i * 36f + Random.Range(-12f, 12f)) * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Spawn(Kind.Shard, CleanupArt.FxShard, 9, firework.Position, Random.value * 360f,
                    new Particle
                    {
                        Velocity = direction * Random.Range(2.6f, 3.8f),
                        Spin = Random.Range(-540f, 540f),
                        Life = Random.Range(0.5f, 0.7f),
                        ScaleFrom = Random.Range(0.45f, 0.7f),
                        Color = Color.Lerp(firework.Color, Color.white, 0.25f)
                    });
            }
        }

        private static readonly Color Warning = new(1f, 0.32f, 0.3f);

        /// <summary>무기 공격 연출 그림이 있으면 true. 없으면 호출자가 기존 빔·도형으로 그린다.</summary>
        public bool HasBoltArt => CleanupArt.FxBolt;
        public bool HasCutterArt => CleanupArt.FxCutter && CleanupArt.FxSlash;
        public bool HasMissileArt => CleanupArt.FxMissile && CleanupArt.FxRing;
        public bool HasRailArt => CleanupArt.FxRail;
        public bool HasDroneArt => CleanupArt.FxDrone;
        public bool HasPlasmaArt => CleanupArt.FxPlasma;
        public bool HasBoomerangArt => CleanupArt.FxBoomerang;

        private const float MissileFlight = 0.24f;

        /// <summary>유도 미사일. start에서 target까지 옆으로 휘며 날아간 뒤 폭발 고리가 퍼진다.</summary>
        public void PlayMissile(Vector3 start, Vector3 target, Color color)
        {
            Vector3 offset = target - start;
            // 진행 방향의 왼쪽 또는 오른쪽으로 휘는 곡선(Bezier 조절점은 Velocity에 둔다).
            Vector3 side = new Vector3(-offset.y, offset.x, 0f).normalized * (offset.magnitude * 0.35f * (Random.value < 0.5f ? -1f : 1f));
            Spawn(Kind.Missile, CleanupArt.FxMissile, 9, start, 0f,
                new Particle { Life = MissileFlight, ScaleFrom = 1f, Origin = start, Target = target,
                    Velocity = (start + target) * 0.5f + side, Color = Color.white });
            Spawn(Kind.Shock, CleanupArt.FxRing, 7, target, 0f,
                new Particle { Life = 0.36f, ScaleFrom = 0.7f, ScaleTo = 2.6f, Color = color, Delay = MissileFlight });
            Spawn(Kind.Burst, CleanupArt.FxBurst, 8, target, Random.value * 90f,
                new Particle { Life = 0.22f, ScaleFrom = 0.6f, ScaleTo = 1.8f, Color = Color.Lerp(color, Color.white, 0.4f), Delay = MissileFlight });
        }

        /// <summary>레일건. start에서 end까지 곧은 굵은 빛줄기가 번쩍였다가 가늘어지며 사라진다.</summary>
        public void PlayRail(Vector3 start, Vector3 end, Color color)
        {
            Vector3 offset = end - start;
            float distance = offset.magnitude;
            if (distance < 0.0001f)
                return;
            float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            Spawn(Kind.Rail, CleanupArt.FxRail, 8, (start + end) * 0.5f, angle,
                new Particle { Life = 0.32f, ScaleFrom = 2.2f, ScaleTo = 0.3f, Length = distance, Color = color });
            Spawn(Kind.Rail, CleanupArt.FxRail, 8, (start + end) * 0.5f, angle,
                new Particle { Life = 0.2f, ScaleFrom = 1f, ScaleTo = 0.2f, Length = distance, Color = Color.Lerp(color, Color.white, 0.7f) });
            Spawn(Kind.Muzzle, CleanupArt.FxMuzzle, 9, start, Random.value * 90f,
                new Particle { Life = 0.14f, ScaleFrom = 1f, ScaleTo = 2f, Color = Color.Lerp(color, Color.white, 0.4f) });
        }

        /// <summary>청소 드론. 로봇에서 target까지 빠르게 날아가 짧은 빛을 쏜다.</summary>
        public void PlayDrone(Vector3 start, Vector3 target, Color color)
        {
            Spawn(Kind.Drone, CleanupArt.FxDrone, 9, start, Random.value * 360f,
                new Particle { Life = 0.3f, ScaleFrom = 1f, Origin = start, Target = target, Spin = 900f, Color = Color.white });
            Spawn(Kind.Impact, CleanupArt.FxImpact, 9, target, Random.value * 90f,
                new Particle { Life = 0.14f, ScaleFrom = 0.4f, ScaleTo = 0.9f, Color = color, Delay = 0.16f });
        }

        /// <summary>
        /// 플라스마 장판. center에 cells칸 지름의 웅덩이가 퍼졌다가 출렁이며 사라진다.
        /// 5×5부터는 웅덩이를 옅게 하고 가장자리 고리로 범위를 보여, 겹쳐 깔려도 잔해가 보인다(AND-T35).
        /// </summary>
        public void PlayPlasma(Vector3 center, float cells, Color color)
        {
            bool large = cells >= 5f;
            color.a = cells >= 7f ? 0.16f : large ? 0.28f : 0.75f;
            Spawn(Kind.Plasma, CleanupArt.FxPlasma, 4, center, Random.value * 360f,
                new Particle { Life = 0.9f, ScaleFrom = cells, Spin = Random.Range(-40f, 40f), Color = color });
            if (large)
            {
                color.a = 0.55f;
                Spawn(Kind.Plasma, CleanupArt.FxRing, 4, center, Random.value * 360f,
                    new Particle { Life = 0.6f, ScaleFrom = cells * 1.12f, Spin = Random.Range(-40f, 40f), Color = color });
            }
            color.a = 1f;
            Spawn(Kind.Burst, CleanupArt.FxBurst, 6, center, Random.value * 90f,
                new Particle { Life = 0.2f, ScaleFrom = 0.6f, ScaleTo = Mathf.Min(cells, 3.2f) * 0.8f, Color = Color.Lerp(color, Color.white, 0.5f) });
        }

        /// <summary>냉각 빔. 하늘색 빔과 맞은 자리에서 퍼지는 서리 고리.</summary>
        public void PlayCryo(Vector3 start, Vector3 target, Color color)
        {
            PlayLaser(start, target, 0.16f, 3, color);
            Spawn(Kind.Shock, CleanupArt.FxRing, 7, target, 0f,
                new Particle { Life = 0.34f, ScaleFrom = 0.4f, ScaleTo = 1.7f, Color = color });
            Spawn(Kind.Burst, CleanupArt.FxBurst, 6, target, Random.value * 90f,
                new Particle { Life = 0.22f, ScaleFrom = 0.4f, ScaleTo = 1.4f, Color = Color.Lerp(color, Color.white, 0.6f) });
        }

        /// <summary>부메랑 톱날. start에서 far까지 돌며 날아갔다가 같은 길로 돌아온다.</summary>
        public void PlayBoomerang(Vector3 start, Vector3 far)
        {
            Spawn(Kind.Boomerang, CleanupArt.FxBoomerang, 9, start, Random.value * 360f,
                new Particle { Life = 0.5f, ScaleFrom = 0.7f, Origin = start, Target = far, Spin = -1300f, Color = Color.white });
        }

        /// <summary>낙뢰 폭풍. target 위쪽 하늘에서 번개가 내리꽂힌다. delay만큼 늦춰 여러 줄이 차례로 친다.</summary>
        public void PlayStrike(Vector3 target, Color color, float delay)
        {
            const float height = 2.6f;
            float lean = Random.Range(-0.35f, 0.35f);
            var top = target + new Vector3(lean, height, 0f);
            Vector3 offset = target - top;
            float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            float flip = Random.value < 0.5f ? -1f : 1f;
            Spawn(Kind.Strike, CleanupArt.FxBolt, 8, (top + target) * 0.5f, angle,
                new Particle { Life = 0.3f, ScaleFrom = 2.2f * flip, Length = offset.magnitude, Color = Color.Lerp(color, Color.white, 0.15f), Delay = delay });
            Spawn(Kind.Shock, CleanupArt.FxRing, 7, target, 0f,
                new Particle { Life = 0.26f, ScaleFrom = 0.4f, ScaleTo = 1.5f, Color = color, Delay = delay });
            Spawn(Kind.Burst, CleanupArt.FxBurst, 9, target, Random.value * 90f,
                new Particle { Life = 0.18f, ScaleFrom = 0.4f, ScaleTo = 0.9f, Color = color, Delay = delay });
        }

        /// <summary>낙뢰 폭풍의 번개를 건너뛴 명중. 맞은 자리에 어두운 작은 불꽃 하나만 남긴다.</summary>
        public void PlayStrikeMark(Vector3 target, Color color)
        {
            Spawn(Kind.Impact, CleanupArt.FxImpact, 9, target, Random.value * 90f,
                new Particle { Life = ImpactLife, ScaleFrom = 0.3f, ScaleTo = 0.55f, Color = Color.Lerp(color, Color.black, 0.35f) });
        }

        /// <summary>연쇄 방전기. start에서 target까지 깜박이는 지그재그 번개와 명중 불꽃.</summary>
        public void PlayBolt(Vector3 start, Vector3 target, Color color, float duration)
        {
            Vector3 offset = target - start;
            float distance = offset.magnitude;
            if (distance < 0.0001f)
                return;
            Vector3 direction = offset / distance;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            // 위아래를 무작위로 뒤집어 번개 모양이 매번 달라 보이게 한다.
            float flip = Random.value < 0.5f ? -1f : 1f;
            Spawn(Kind.Bolt, CleanupArt.FxBolt, 8, (start + target) * 0.5f, angle,
                new Particle { Life = duration, ScaleFrom = 2.2f * flip, Length = distance, Color = Color.Lerp(color, Color.white, 0.25f) });
            Spawn(Kind.Bolt, CleanupArt.FxBolt, 8, (start + target) * 0.5f, angle,
                new Particle { Life = duration * 0.7f, ScaleFrom = -1.4f * flip, Length = distance, Color = Color.Lerp(color, Color.white, 0.6f) });
            PlayImpact(target - direction * 0.2f, direction);
        }

        /// <summary>회전 커터. 로봇 앞(forward 방향)을 톱날이 휩쓸고 베기 자국이 남는다. full이면 둘레 전체를 한 바퀴 돈다(특성 연구 5단계, AND-T36).</summary>
        public void PlayCutter(Vector3 center, Vector3 forward, Color color, float duration, bool full = false)
        {
            float angle = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;
            // 베기 자국 그림 한 장이 120도다. 석 장을 돌려 놓으면 둘레가 이어진다.
            for (int i = 0; i < (full ? 3 : 1); i++)
                Spawn(Kind.Slash, CleanupArt.FxSlash, 6, center, angle - 90f - 120f * i,
                    new Particle { Life = duration + 0.12f, ScaleFrom = 1.9f, Color = Color.Lerp(color, Color.white, 0.3f) });
            Spawn(Kind.Saw, CleanupArt.FxCutter, 9, center, 0f,
                new Particle { Life = duration, ScaleFrom = 0.6f, ScaleTo = full ? 180f : 60f, Length = 1.35f, Origin = center, Target = new Vector3(angle, 0f, 0f),
                    Spin = -1440f, Color = Color.white });
        }

        /// <summary>펄스 발사기 충격파. 맞힌 자리에서 고리가 퍼진다.</summary>
        public void PlayShockwave(Vector3 position, Color color)
        {
            Spawn(Kind.Shock, CleanupArt.FxRing, 7, position, 0f,
                new Particle { Life = 0.42f, ScaleFrom = 0.9f, ScaleTo = 2.8f, Color = color });
            Spawn(Kind.Shock, CleanupArt.FxRing, 7, position, 0f,
                new Particle { Life = 0.3f, ScaleFrom = 0.6f, ScaleTo = 1.8f, Color = Color.Lerp(color, Color.white, 0.5f) });
            Spawn(Kind.Burst, CleanupArt.FxBurst, 6, position, Random.value * 90f,
                new Particle { Life = 0.18f, ScaleFrom = 0.5f, ScaleTo = 1.3f, Color = color });
        }

        /// <summary>보스 파편 낙하 예고. 떨어질 칸에서 duration 동안 맥동하는 빨간 고리.</summary>
        public void PlayWarning(Vector3 position, float duration)
        {
            Spawn(Kind.Warning, CleanupArt.FxRing, 6, position, 0f,
                new Particle { Life = duration, ScaleFrom = 0.9f, Color = Warning });
        }

        /// <summary>보스 파편이 from에서 to로 포물선을 그리며 날아간다(sprite는 잔해 그림).</summary>
        public void PlayArc(Vector3 from, Vector3 to, Sprite sprite, float duration, float scale)
        {
            Spawn(Kind.Arc, sprite, 6, from, Random.value * 360f,
                new Particle { Life = duration, ScaleFrom = scale, Origin = from, Target = to, Spin = Random.Range(-540f, 540f), Color = Color.white });
        }

        /// <summary>귀환 워프. position에서 위로 솟는 빛기둥(height칸)과 고리.</summary>
        public void PlayWarp(Vector3 position, Color color, float height, float duration)
        {
            Spawn(Kind.Warp, CleanupArt.FxWarp, 7, position, 0f,
                new Particle { Life = duration, ScaleFrom = 2.2f, Length = height * 0.5f, Origin = position, Color = color });
            Spawn(Kind.Ring, CleanupArt.FxRing, 9, position, 0f,
                new Particle { Life = 0.5f, ScaleFrom = 0.4f, ScaleTo = 2.6f, Color = color });
            Spawn(Kind.Burst, CleanupArt.FxBurst, 8, position, Random.value * 90f,
                new Particle { Life = 0.3f, ScaleFrom = 0.6f, ScaleTo = 2f, Color = Color.Lerp(color, Color.white, 0.6f) });
        }

        /// <summary>잔해 위에 떠오르는 짧은 글자(예: 보급 상자의 "+1 부품").</summary>
        public void PlayLabel(Vector3 position, string text, Color color) => PlayText(position, text, color);

        public void PlayScrap(Vector3 position, double amount) => PlayText(position, $"+{CleanupNumber.Format(amount)}", Mint);

        /// <summary>강화 순간. 레이저 색 단계(tier)의 고리와 섬광, 위로 떠오르는 반짝이, 로봇 크기 맥동, 강화 글자(label).</summary>
        public void PlayUpgrade(Transform robot, int tier, string label)
        {
            Color color = LaserColor(tier);
            Vector3 center = robot.position;
            Spawn(Kind.Ring, CleanupArt.FxRing, 9, center, 0f,
                new Particle { Life = 0.55f, ScaleFrom = 0.4f, ScaleTo = 2.2f, Color = color });
            Spawn(Kind.Burst, CleanupArt.FxBurst, 5, center, Random.value * 90f,
                new Particle { Life = 0.3f, ScaleFrom = 0.5f, ScaleTo = 1.8f, Color = Color.Lerp(color, Color.white, 0.5f) });
            for (int i = 0; i < 12; i++)
            {
                Vector3 offset = new(Random.Range(-0.5f, 0.5f), Random.Range(-0.3f, 0.3f), 0f);
                Spawn(Kind.Sparkle, CleanupArt.BackdropStarGlint, 9, center + offset, Random.value * 90f,
                    new Particle
                    {
                        Velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(1.4f, 2.8f), 0f),
                        Life = Random.Range(0.7f, 1.05f),
                        ScaleFrom = Random.Range(2f, 3f),
                        Color = Color.Lerp(color, Color.white, 0.3f)
                    });
            }
            pulses.Add(new Pulse { Target = robot });
            PlayText(center + new Vector3(0f, 0.6f, 0f), label, color);
        }

        private void PlayText(Vector3 position, string text, Color color)
        {
            TextMeshPro label = freePopups.Count > 0 ? freePopups.Pop() : CreatePopup();
            label.text = text;
            label.color = color;
            label.transform.position = position;
            label.transform.localScale = Vector3.one;
            label.gameObject.SetActive(true);
            popups.Add(new Popup { Label = label, Origin = position, Color = color });
        }

        private void Spawn(Kind kind, Sprite sprite, int order, Vector3 position, float rotation, Particle particle)
        {
            if (!sprite)
                return;
            // 연출 줄이기(설정, 12-15): 파편·불꽃·색종이·반짝이 입자를 하나 걸러 하나만 만든다.
            if (kind is Kind.Shard or Kind.Spark or Kind.Confetti or Kind.Sparkle && CleanupSettings.Current.ReduceEffects &&
                (reducedSkip = !reducedSkip))
                return;
            if (!pools.TryGetValue(kind, out Stack<SpriteRenderer> pool))
                pools[kind] = pool = new Stack<SpriteRenderer>();

            SpriteRenderer view;
            if (pool.Count > 0)
            {
                view = pool.Pop();
            }
            else
            {
                view = new GameObject($"Fx {kind}").AddComponent<SpriteRenderer>();
                view.transform.SetParent(transform, false);
                view.sprite = sprite;
                view.sortingOrder = order;
            }

            // 파편 포물선처럼 같은 종류에 여러 그림을 쓰는 경우가 있어 매번 그림을 맞춘다.
            view.sprite = sprite;
            particle.Kind = kind;
            particle.View = view;
            view.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
            Apply(particle, 0f);
            if (particle.Delay > 0f)
            {
                // 기다리는 동안은 보이지 않는다.
                Color hidden = view.color;
                hidden.a = 0f;
                view.color = hidden;
            }
            view.gameObject.SetActive(true);
            active.Add(particle);
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            clock += delta;
            for (int i = pendingFireworks.Count - 1; i >= 0; i--)
            {
                if (pendingFireworks[i].At > clock)
                    continue;
                LaunchFirework(pendingFireworks[i]);
                pendingFireworks.RemoveAt(i);
            }

            for (int i = active.Count - 1; i >= 0; i--)
            {
                Particle p = active[i];
                p.Age += delta;
                if (p.Age < p.Delay)
                {
                    active[i] = p;
                    continue;
                }
                float t = (p.Age - p.Delay) / p.Life;
                if (t >= 1f)
                {
                    p.View.gameObject.SetActive(false);
                    pools[p.Kind].Push(p.View);
                    active.RemoveAt(i);
                    continue;
                }

                Transform view = p.View.transform;
                if (p.Kind == Kind.Sparkle)
                    view.position += p.Velocity * delta;
                if (p.Kind is Kind.Shard or Kind.Spark)
                {
                    p.Velocity *= 1f - 3.5f * delta;
                    view.position += p.Velocity * delta;
                }
                if (p.Kind == Kind.Confetti)
                {
                    p.Velocity += Vector3.down * (7f * delta);
                    p.Velocity *= 1f - 1.2f * delta;
                    view.position += p.Velocity * delta;
                }
                if (p.Kind is Kind.Shard or Kind.Confetti or Kind.Arc or Kind.Saw or Kind.Drone or Kind.Plasma or Kind.Boomerang)
                    view.Rotate(0f, 0f, p.Spin * delta);

                Apply(p, t);
                active[i] = p;
            }

            for (int i = popups.Count - 1; i >= 0; i--)
            {
                Popup popup = popups[i];
                popup.Age += delta;
                float t = popup.Age / PopupLife;
                if (t >= 1f)
                {
                    popup.Label.gameObject.SetActive(false);
                    freePopups.Push(popup.Label);
                    popups.RemoveAt(i);
                    continue;
                }

                float rise = 1f - (1f - t) * (1f - t);
                popup.Label.transform.position = popup.Origin + new Vector3(0f, 0.25f + PopupRise * rise, 0f);
                float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Min(1f, (t - 0.15f) / 0.15f));
                popup.Label.transform.localScale = Vector3.one * pop;
                Color color = popup.Color;
                color.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                popup.Label.color = color;
                popups[i] = popup;
            }

            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                Pulse pulse = pulses[i];
                pulse.Age += delta;
                float t = Mathf.Min(1f, pulse.Age / 0.35f);
                if (pulse.Target)
                    pulse.Target.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(Mathf.PI * t));
                if (t >= 1f)
                    pulses.RemoveAt(i);
                else
                    pulses[i] = pulse;
            }
        }

        private static void Apply(Particle p, float t)
        {
            Transform view = p.View.transform;
            float easeOut = 1f - (1f - t) * (1f - t);
            Color color = p.Color;
            switch (p.Kind)
            {
                case Kind.Beam:
                    view.localScale = new Vector3(p.Length, Mathf.Lerp(p.ScaleFrom, p.ScaleTo, t), 1f);
                    color.a = 1f - t;
                    break;
                case Kind.Bolt:
                    // 빠르게 깜박이며 사라진다.
                    view.localScale = new Vector3(p.Length, p.ScaleFrom * (0.8f + 0.2f * Mathf.Sin(t * 40f)), 1f);
                    color.a = (1f - t) * (0.65f + 0.35f * Mathf.Abs(Mathf.Sin(t * 55f)));
                    break;
                case Kind.Strike:
                    // 깜박이지 않고 옅어지기만 한다. 여러 줄기가 한꺼번에 보여도 눈이 부시지 않게 한다.
                    view.localScale = new Vector3(p.Length, p.ScaleFrom, 1f);
                    color.a = 0.75f * (1f - t);
                    break;
                case Kind.Slash:
                    view.localScale = Vector3.one * (p.ScaleFrom * Mathf.Lerp(0.85f, 1.05f, easeOut));
                    color.a = 0.55f * (1f - t * t);
                    break;
                case Kind.Saw:
                {
                    // 로봇 앞 120도(둘레 베기는 360도)를 왼쪽에서 오른쪽으로 휩쓴다. ScaleTo는 앞 방향에서 양쪽으로 벌어진 각도다.
                    float sweep = (p.Target.x + Mathf.Lerp(p.ScaleTo, -p.ScaleTo, easeOut)) * Mathf.Deg2Rad;
                    view.position = p.Origin + new Vector3(Mathf.Cos(sweep), Mathf.Sin(sweep), 0f) * p.Length;
                    view.localScale = Vector3.one * p.ScaleFrom;
                    color.a = t < 0.8f ? 1f : 1f - (t - 0.8f) / 0.2f;
                    break;
                }
                case Kind.Shock:
                    view.localScale = Vector3.one * Mathf.Lerp(p.ScaleFrom, p.ScaleTo, easeOut);
                    color.a = 0.9f * (1f - t);
                    break;
                case Kind.Warning:
                    view.localScale = Vector3.one * (p.ScaleFrom * (0.85f + 0.15f * Mathf.Sin(t * Mathf.PI * 6f)));
                    color.a = t < 0.15f ? t / 0.15f : 0.9f;
                    break;
                case Kind.Missile:
                {
                    // 곡선(Origin → 조절점 Velocity → Target)을 따라 날며 진행 방향을 바라본다. 도착하면 사라진다.
                    float u = 1f - t;
                    Vector3 position = u * u * p.Origin + 2f * u * t * p.Velocity + t * t * p.Target;
                    Vector3 tangent = 2f * u * (p.Velocity - p.Origin) + 2f * t * (p.Target - p.Velocity);
                    view.position = position;
                    view.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
                    view.localScale = Vector3.one * p.ScaleFrom;
                    color.a = t < 0.9f ? 1f : 1f - (t - 0.9f) / 0.1f;
                    break;
                }
                case Kind.Rail:
                    view.localScale = new Vector3(p.Length, Mathf.Lerp(p.ScaleFrom, p.ScaleTo, easeOut), 1f);
                    color.a = t < 0.1f ? 1f : 1f - (t - 0.1f) / 0.9f;
                    break;
                case Kind.Drone:
                {
                    // 앞 절반은 목표로 날아가고 뒤 절반은 그 자리에서 맴돌다 사라진다.
                    float go = Mathf.Min(1f, t * 2f);
                    view.position = Vector3.Lerp(p.Origin, p.Target, 1f - (1f - go) * (1f - go)) +
                        new Vector3(Mathf.Cos(t * 20f), Mathf.Sin(t * 20f), 0f) * (0.08f * go);
                    view.localScale = Vector3.one * p.ScaleFrom;
                    color.a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                    break;
                }
                case Kind.Boomerang:
                {
                    // 앞 절반은 멀어지고 뒤 절반은 돌아온다. 끝에서 느려져 되돌아서는 느낌을 준다.
                    view.position = Vector3.Lerp(p.Origin, p.Target, Mathf.Sin(t * Mathf.PI));
                    view.localScale = Vector3.one * p.ScaleFrom;
                    color.a = t < 0.92f ? 1f : 1f - (t - 0.92f) / 0.08f;
                    break;
                }
                case Kind.Plasma:
                {
                    // 빠르게 퍼진 뒤 출렁이며 옅어진다.
                    float spread = Mathf.Min(1f, t / 0.15f);
                    float wobble = 1f + 0.05f * Mathf.Sin(t * 30f);
                    view.localScale = Vector3.one * (p.ScaleFrom * (0.4f + 0.6f * (1f - (1f - spread) * (1f - spread))) * wobble);
                    color.a = p.Color.a * (t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f);
                    break;
                }
                case Kind.Arc:
                    view.position = Vector3.Lerp(p.Origin, p.Target, t) + Vector3.up * (2.2f * 4f * t * (1f - t));
                    view.localScale = Vector3.one * p.ScaleFrom;
                    break;
                case Kind.Warp:
                {
                    // 바닥(Origin)에서 위로 빠르게 자라고, 끝으로 갈수록 가늘어지며 사라진다. 그림 높이는 2칸이다.
                    float grow = Mathf.Min(1f, t / 0.25f);
                    float scaleY = p.Length * (1f - (1f - grow) * (1f - grow));
                    view.localScale = new Vector3(p.ScaleFrom * (1f - 0.7f * t * t), Mathf.Max(0.01f, scaleY), 1f);
                    view.position = p.Origin + Vector3.up * scaleY;
                    color.a = t < 0.1f ? t / 0.1f : 1f - Mathf.Pow((t - 0.1f) / 0.9f, 2f);
                    break;
                }
                case Kind.Shard:
                    view.localScale = Vector3.one * (p.ScaleFrom * (1f - 0.4f * t));
                    color.a = 1f - t * t;
                    break;
                case Kind.Confetti:
                    // 회전축이 기울어진 듯 세로 폭이 출렁이며 펄럭인다.
                    view.localScale = new Vector3(p.ScaleFrom, p.ScaleFrom * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 14f + p.Spin))), 1f);
                    color.a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                    break;
                case Kind.Sparkle:
                    view.localScale = Vector3.one * (p.ScaleFrom * (1f - 0.5f * t));
                    color.a = 1f - t * t;
                    break;
                case Kind.Spark:
                    view.localScale = new Vector3(p.ScaleFrom * (1f - 0.6f * t), p.ScaleFrom * 0.8f, 1f);
                    color.a = 1f - t * t;
                    break;
                default:
                    view.localScale = Vector3.one * Mathf.Lerp(p.ScaleFrom, p.ScaleTo, easeOut);
                    color.a = 1f - t * t;
                    break;
            }
            p.View.color = color;
        }

        private TextMeshPro CreatePopup()
        {
            var label = new GameObject("Scrap popup").AddComponent<TextMeshPro>();
            label.transform.SetParent(transform, false);
            label.font = UiFonts.BoldOutline;
            label.fontSize = 4.2f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(2f, 1f);
            label.sortingOrder = PopupOrder;
            // 보급 상자·칩 보관함 "+N"에 부품·칩 아이콘을 쓴다(12-15 아이콘 통일).
            if (UiIcons.Asset)
                label.spriteAsset = UiIcons.Asset;
            return label;
        }
    }
}
