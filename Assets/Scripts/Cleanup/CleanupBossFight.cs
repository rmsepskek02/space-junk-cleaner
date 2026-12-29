using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스전 하나의 규칙 상태(12-15). 온라인(CleanupPrototype)과 오프라인 정산(CleanupOffline)이 같은 객체로 판정해
    /// 결과가 어긋나지 않게 한다. 시각 t는 보스 도전(처음 보스를 조준한 때)부터 잰 초.
    /// - 보호막(정거장): 피해 배율.
    /// - 회복: 수리 드론(화물선) + 폭주(수성, 남은 시간 20초부터).
    /// - 반사막(금성): 막이 켜진 동안 보스를 맞힌 횟수만큼 파편을 바로 놓는다.
    /// - 시한 폭탄(화성): 던진 폭탄의 시간이 다 되면 그 자리에 대형 잔해 무더기, 보스 회복(Advance).
    /// - 좌우 이동(목성): 일정 간격으로 보스를 한 칸 옆으로 옮긴다(Advance).
    /// - 분열(토성 고리·해왕성): 체력 50%에서 작은 보스 둘로 나눈다(TrySplit, 사격 뒤).
    /// - 충전 공격(토성 관측·해왕성): 충전 시작·실패는 시간 사건(Advance), 끊기는 사격 뒤(ChargeHit).
    /// - 빙결(명왕성): 보조 무기 한 칸을 얼리고 얼음 조각을 놓는다(Advance). 조각을 부수면 풀린다(ThawHit, 사격 뒤).
    /// - 쌍둥이(아로코트): 한쪽이 부서지면 시간을 재고(TwinHit, 사격 뒤), 다 되면 되살린다(Advance).
    /// - 공명(태양권 경계): 무기 칸마다 차례로 피해 배율이 바뀐다(TunedSlot, 사격 때 CleanupShots가 쓴다).
    /// - 얼음 껍질(오르트 구름): 껍질을 두르는 것은 시간 사건(Advance), 다 벗긴 것은 사격 뒤(ShellHit).
    /// - 어둠(떠돌이 행성): 어두워지며 등불을 놓고(Advance), 다 부수면 밝아진다(LightHit, 사격 뒤). 어두운 동안 피해 배율이 낮다.
    /// - 폭발(프록시마): 폭발마다 열이 오르고(Advance), 냉각 빔이 식힌다(CoolHit, 사격 뒤). 열만큼 피해 배율이 낮고 폭발 직후에는 높다.
    /// - 새벽(프록시마 b): 네 쪽 가운데 낮인 쪽이 돈다(Advance). 로봇이 낮인 쪽으로 옮긴다(WantsMove, Guide).
    /// - 세 점(알파 센타우리): 체력 3분의 1마다 어둠, 폭발, 새벽이 차례로 나온다(DotHit, 사격 뒤).
    /// - 두꺼운 문(바너드별): 한 번 맞을 때마다 같은 양을 덜어 낸다(Prepare가 격자에 정해 두고 격자가 뺀다).
    /// - 구름 옷(루만 16): 10초마다 가장 아프게 때린 무기 칸을 막는다(NoteShots로 세고 Advance가 바꾼다. 배율은 Tune으로 사격기에 넘긴다).
    /// - 눈부심(시리우스): 10초마다 4초 동안 로봇이 물러나고(WantsMove, Guide) 멀리 닿는 무기만 때린다(CleanupShots.FarOnly).
    /// - 먼지 띠(에리다누스자리 엡실론): 5초마다 먼지 덩이를 날리고(Advance), 치우면 제한시간이 는다(DustHit).
    /// 예고 뒤 떨어지는 파편·드론·장벽은 CleanupBoss.PickVolley/Land가 맡는다.
    /// </summary>
    internal sealed class CleanupBossFight
    {
        private readonly StageInfo stage;
        private readonly CleanupResearch research;
        private readonly IReadOnlyList<BossKind> patterns;
        private int countedHits;
        private double reflectCharge;
        // 시한 폭탄 칸과 터지는 시각(보스전 경과 초).
        private readonly Dictionary<Vector2Int, double> bombs = new();
        // 좌우 이동: 다음에 움직일 차례(1부터)와 방향(+1 오른쪽, −1 왼쪽).
        private int swayStep = 1;
        private int swayDirection = 1;
        // 충전 공격: 다음 충전 차례(0부터), 지금 충전을 시작한 시각(아니면 음수), 그때의 누적 피해, 피해 2배가 끝나는 시각.
        private int chargeIndex;
        private double chargeStart = -1d;
        private double chargeBase;
        private double brokenUntil = double.NegativeInfinity;
        // 충전 실패 파편 자리. 온라인·오프라인이 같은 순서로 고르도록 스테이지로 정한 난수.
        private readonly System.Random chargeRandom;
        // 빙결: 다음 차례(0부터), 풀리는 시각, 얼음 조각 칸. 칸과 조각 자리는 스테이지로 정한 난수로 골라 온라인·오프라인이 같다.
        private int freezeIndex;
        private double frozenUntil = double.PositiveInfinity;
        private Vector2Int iceCell;
        private readonly System.Random freezeRandom;
        // 쌍둥이: 부서진 쪽이 되살아나는 시각.
        private double reviveAt = double.PositiveInfinity;

        // 얼음 껍질: 다음에 두를 시각. 두르고 있는 동안은 무한대.
        private double shellAt = CleanupBoss.ShellFirst;

        // 어둠: 다음에 어두워질 시각(어두운 동안은 무한대)과 놓은 등불 칸.
        private double duskAt = CleanupBoss.DuskFirst;
        private readonly List<Vector2Int> lamps = new();
        private readonly System.Random duskRandom;

        // 폭발: 다음 차례(0부터), 마지막으로 터진 시각, 식히려고 맞힌 횟수.
        private int flareIndex;
        private double flaredAt = double.NegativeInfinity;
        private int countedCools;
        private int coolCharge;

        // 새벽: 다음에 낮이 넘어가는 차례(1부터), 보스 중심과 로봇 칸(피해 배율에 쓴다), 갈 자리를 못 찾은 차례.
        private int dawnStep = 1;
        private Vector2Int center;
        private Vector2Int robotCell;
        private int blockedTurn = -1;

        // 세 점: 지금 점(0~2)과 그 규칙이 시작하는 시각(친구가 돕는 동안은 앞날). 다른 보스는 늘 0이다.
        private int dot;
        private double phaseStart;

        // 구름 옷: 지금 막힌 칸, 다음에 바람이 바뀌는 차례(1부터), 이번 구간이 시작할 때 칸마다의 피해 합과 마지막으로 본 합.
        private int windStep = 1;
        private bool windReady;
        private readonly double[] windBase = new double[CleanupCombat.SlotCount];
        private readonly double[] windDamage = new double[CleanupCombat.SlotCount];

        /// <summary>Advance가 바꾼 것. 온라인은 화면을 고치고, 오프라인은 조준을 다시 한다.</summary>
        public sealed class Changes
        {
            public readonly List<Vector2Int> Removed = new();
            public readonly List<Vector2Int> Added = new();
            public bool BossMoved;
            /// <summary>움직이는 보스에 밀린 로봇의 새 칸(목성). 밀리지 않았으면 null.</summary>
            public Vector2Int? RobotMovedTo;
            public bool Healed;
            public bool ChargeStarted;
            public bool ChargeFailed;
            /// <summary>새로 언 보조 무기 칸(1부터). 없으면 0.</summary>
            public int FrozeSlot;
            /// <summary>시간이 다 되어 언 칸이 풀렸다.</summary>
            public bool Thawed;
            /// <summary>되살아난 쌍둥이 덩어리 칸(아로코트).</summary>
            public Vector2Int? Revived;
            /// <summary>얼음 껍질을 새로 둘렀다(오르트 구름).</summary>
            public bool Shelled;
            /// <summary>어두워지며 등불을 놓았다(떠돌이 행성).</summary>
            public bool Darkened;
            /// <summary>폭발해 열이 올랐다(프록시마).</summary>
            public bool Flared;
            /// <summary>낮인 쪽이 옆으로 넘어갔다(프록시마 b).</summary>
            public bool DayTurned;
            /// <summary>바람이 바뀌어 구름이 새 무기를 막는다(루만 16).</summary>
            public bool WindTurned;
            /// <summary>눈부심이 켜지거나 꺼진다(시리우스).</summary>
            public bool GlareTurned;
            /// <summary>먼지 덩이를 날렸다(Added, 에리다누스자리 엡실론).</summary>
            public bool Dusted;
            public bool Any => Dusted || GlareTurned || WindTurned || Shelled || Darkened || Flared || Removed.Count > 0 || Added.Count > 0 || BossMoved || Healed || ChargeStarted || ChargeFailed ||
                FrozeSlot > 0 || Thawed || Revived.HasValue;
        }

        public CleanupBossFight(StageInfo stage, CleanupResearch research, CleanupGrid grid, ChallengeFight challenge = null)
        {
            this.stage = stage;
            this.research = research;
            patterns = CleanupBoss.Patterns(stage);
            TimeLimit = research.BossTimeLimit;
            if (Has(BossKind.DustBelt))
                TimeLimit += CleanupBoss.DustTimeLimit - CleanupBoss.TimeLimit;
            // 보스 도전의 조건. 더하는 공격은 기본 패턴(patterns[0]) 뒤에 붙인다.
            if (challenge != null)
            {
                if (CleanupChallenge.ExtraPattern(challenge.Rule) is BossKind extra)
                    patterns = new List<BossKind>(patterns) { extra };
                if (challenge.Rule == ChallengeRule.HalfTime)
                    TimeLimit *= 0.5d;
            }
            if (Has(BossKind.ThreeDots))
                duskAt = CleanupBoss.DotsDuskFirst;
            StartLimit = TimeLimit;
            dustRandom = new System.Random(stage.Level * 7919 + 53);
            countedHits = grid?.BossHits ?? 0;
            countedCools = grid?.BossCoolHits ?? 0;
            chargeRandom = new System.Random(stage.Level * 7919 + 17);
            freezeRandom = new System.Random(stage.Level * 7919 + 29);
            duskRandom = new System.Random(stage.Level * 7919 + 41);
        }

        /// <summary>예고 뒤 떨어뜨리는 패턴(파편·드론·장벽). 기본 패턴.</summary>
        public BossKind Kind => patterns[0];
        public IReadOnlyList<BossKind> Patterns => patterns;
        /// <summary>제한시간. 먼지 띠 보스만 싸우는 도중에 는다.</summary>
        public double TimeLimit { get; private set; }
        /// <summary>처음 제한시간(시간 막대의 길이).</summary>
        public double StartLimit { get; }

        public bool Has(BossKind kind)
        {
            foreach (BossKind pattern in patterns)
                if (pattern == kind)
                    return true;
            return false;
        }

        // 세 점 보스는 지금 점의 규칙만 가진 것으로 본다.
        private bool Active(BossKind kind) => Has(kind) || (Has(BossKind.ThreeDots) && CleanupBoss.DotRules[dot] == kind);

        /// <summary>그 규칙이 지금 돌고 있는가(화면용). 친구가 돕는 동안은 아니다.</summary>
        public bool Runs(BossKind kind, double t) => Active(kind) && t >= phaseStart;

        /// <summary>지금 켜져 있는 첫 점(0~2).</summary>
        public int Dot => dot;

        /// <summary>점이 꺼져 친구 로봇이 돕는 동안인가. 규칙이 멈추고 피해가 1.5배로 들어간다.</summary>
        public bool Helping(double t) => dot > 0 && t < phaseStart;

        /// <summary>
        /// 사격 뒤 부른다. 체력이 3분의 1 줄었으면 점을 끄고 친구가 돕는 시간을 잰다. 남은 등불은 치워 cleared에 담는다. 껐으면 true.
        /// </summary>
        public bool DotHit(CleanupGrid grid, double t, ICollection<Vector2Int> cleared)
        {
            bool Down() => dot < CleanupBoss.Dots - 1 && grid.BossHealth <= grid.BossMaxHealth * (CleanupBoss.Dots - 1 - dot) / CleanupBoss.Dots;
            if (!Has(BossKind.ThreeDots) || !grid.HasBoss || !Down())
                return false;
            while (Down())
                dot++;
            phaseStart = t + research.HelpSeconds;
            foreach (Vector2Int lamp in lamps)
            {
                if (grid.SpecialAt(lamp) != DebrisSpecial.Lamp)
                    continue;
                grid.RemoveRestoredDebris(lamp);
                cleared.Add(lamp);
            }
            lamps.Clear();
            Heat = coolCharge = 0;
            flaredAt = double.NegativeInfinity;
            return true;
        }

        /// <summary>정산이 자리를 옮기는 동안 지나간 사건으로 시간을 되돌리지 않는 보스(12-29 뒤의 보스). 앞 보스의 정산 결과는 그대로 둔다.</summary>
        public bool KeepsClock => Kind >= BossKind.Dawn;

        public bool ShieldUp(double t) => Has(BossKind.Station) && CleanupBoss.ShieldUp(BossKind.Station, t);

        /// <summary>반사막이 켜져 있는가. 주기의 끝 3초(처음 켜지는 때 6초).</summary>
        public bool ReflectUp(double t) =>
            Has(BossKind.Reflect) && t >= 0d && t % CleanupBoss.ReflectPeriod >= CleanupBoss.ReflectPeriod - CleanupBoss.ReflectDuration;

        /// <summary>폭주 중인가(남은 시간 20초부터).</summary>
        public bool Rampaging(double t) => Has(BossKind.Rampage) && t >= RampageStart && t < TimeLimit;

        public double RampageStart => System.Math.Max(0d, TimeLimit - CleanupBoss.RampageSeconds);

        /// <summary>시각 t에 보스가 받는 피해 배율.</summary>
        public double DamageScale(double t) => (Helping(t) ? research.HelpDamage : 1d) *
            (ShieldUp(t) ? research.ShieldDamageScale : 1d) * (ChargeBroken(t) ? CleanupBoss.ChargeBrokenDamage : 1d) *
            (Dark ? research.DarkDamageScale : 1d) * (FlareResting(t) ? CleanupBoss.FlareRestDamage : 1d - Heat * research.HeatDamageCut) * DawnScale(t) * (Glaring(t) ? CleanupBoss.GlareDamage : 1d);

        /// <summary>시각 t에 보스와 공명하는 무기 칸(0 = 기본 레이저, 1·2 = 보조). 공명 보스가 아니면 -1.</summary>
        public int TunedSlot(double t) => Has(BossKind.Resonance) && t >= 0d
            ? (int)(t / CleanupBoss.ResonancePeriod) % CleanupCombat.SlotCount
            : -1;

        /// <summary>시각 t의 공명과 구름 상태를 사격기에 넘긴다(온라인·오프라인 공통).</summary>
        public void Tune(CleanupShots shots, double t)
        {
            shots.TunedSlot = TunedSlot(t);
            shots.DetunedScale = research.DetunedScale;
            if (!windReady)
            {
                // 사격기는 보스전마다 새로 만들지 않으므로 지난 싸움에서 준 피해는 뺀다.
                windReady = true;
                System.Array.Copy(shots.BossDamageBySlot, windBase, windBase.Length);
                System.Array.Copy(shots.BossDamageBySlot, windDamage, windDamage.Length);
            }
            shots.CloudedSlot = CloudedSlot;
            shots.CloudedScale = research.CloudedScale;
        }

        /// <summary>구름이 막고 있는 무기 칸. 구름이 없으면 -1.</summary>
        public int CloudedSlot { get; private set; } = -1;

        /// <summary>사격 뒤 부른다. 칸마다 보스에게 준 피해를 적어 둔다(구름 옷이 다음에 막을 칸을 고른다).</summary>
        public void NoteShots(CleanupShots shots)
        {
            if (Has(BossKind.CloudCoat))
                System.Array.Copy(shots.BossDamageBySlot, windDamage, windDamage.Length);
        }

        // 지난 구간에 보스를 가장 아프게 한 칸. 피해가 없었으면(잔해만 치웠으면) 구름이 걷힌다. 같으면 앞 칸.
        private void TurnWind()
        {
            windStep++;
            CloudedSlot = -1;
            double most = 0d;
            for (int slot = 0; slot < windDamage.Length; slot++)
            {
                double dealt = windDamage[slot] - windBase[slot];
                windBase[slot] = windDamage[slot];
                if (dealt <= most)
                    continue;
                most = dealt;
                CloudedSlot = slot;
            }
        }

        private double WindAt => Has(BossKind.CloudCoat) ? windStep * CleanupBoss.CloudPeriod : double.PositiveInfinity;

        /// <summary>핵을 충전하는 중인가.</summary>
        public bool Charging => chargeStart >= 0d;

        /// <summary>충전을 끊어 받는 피해가 2배인 동안인가.</summary>
        public bool ChargeBroken(double t) => t < brokenUntil;

        /// <summary>충전을 끊는 데 필요한 피해(최대 체력의 8%, 핵 교란 연구로 줄어든다).</summary>
        public double ChargeThreshold(CleanupGrid grid) => grid.BossMaxHealth * CleanupBoss.ChargeBreak * research.CoreBreakScale;

        /// <summary>이번 충전을 끊기까지 채운 비율(0~1). 충전 중이 아니면 0.</summary>
        public double ChargeProgress(CleanupGrid grid) =>
            Charging ? System.Math.Min(1d, (grid.BossDamageTaken - chargeBase) / System.Math.Max(1e-9, ChargeThreshold(grid))) : 0d;

        /// <summary>사격 뒤 부른다. 충전 중 준 피해가 기준을 넘었으면 충전을 끊고 시각 t부터 3초 동안 피해 2배. 끊었으면 true.</summary>
        public bool ChargeHit(CleanupGrid grid, double t)
        {
            if (!Charging || !grid.HasBoss || grid.BossDamageTaken - chargeBase < ChargeThreshold(grid) * (1d - 1e-9))
                return false;
            chargeStart = -1d;
            chargeIndex++;
            brokenUntil = t + CleanupBoss.ChargeBrokenSeconds;
            return true;
        }

        /// <summary>지금 언 보조 무기 칸(1부터). 없으면 0.</summary>
        public int FrozenSlot { get; private set; }

        /// <summary>사격 뒤 부른다. 얼음 조각이 부서졌으면 언 칸을 바로 푼다. 풀었으면 true.</summary>
        public bool ThawHit(CleanupGrid grid)
        {
            if (FrozenSlot == 0 || grid.SpecialAt(iceCell) == DebrisSpecial.Ice)
                return false;
            Thaw();
            return true;
        }

        /// <summary>
        /// 사격 뒤 부른다. 쌍둥이 한쪽이 방금 부서졌으면 되살아날 시간을 재기 시작한다. 새로 재기 시작했으면 true.
        /// </summary>
        public bool TwinHit(CleanupGrid grid, double t)
        {
            if (!Has(BossKind.Twin) || !double.IsPositiveInfinity(reviveAt) || grid.DownPart == null)
                return false;
            reviveAt = t + CleanupBoss.TwinWindow;
            return true;
        }

        /// <summary>한 번에 두르는 껍질 겹 수(쇄빙 탄두로 줄어든다).</summary>
        public int ShellLayers => CleanupBoss.ShellLayers - research.ShellReduction;

        /// <summary>사격 뒤 부른다. 껍질을 방금 다 벗겼으면 다음 껍질까지의 시간을 재기 시작한다. 벗겼으면 true.</summary>
        public bool ShellHit(CleanupGrid grid, double t)
        {
            if (!Has(BossKind.IceShell) || !double.IsPositiveInfinity(shellAt) || grid.BossShell > 0)
                return false;
            shellAt = t + CleanupBoss.ShellRest;
            return true;
        }

        /// <summary>보스가 어둠에 잠겨 있는가.</summary>
        public bool Dark => lamps.Count > 0;

        /// <summary>아직 부수지 않은 등불 수.</summary>
        public int LampsLeft(CleanupGrid grid)
        {
            int left = 0;
            foreach (Vector2Int lamp in lamps)
                if (grid.SpecialAt(lamp) == DebrisSpecial.Lamp)
                    left++;
            return left;
        }

        /// <summary>사격 뒤 부른다. 등불을 방금 다 부쉈으면 밝아지고 다음 어둠까지의 시간을 재기 시작한다. 밝아졌으면 true.</summary>
        public bool LightHit(CleanupGrid grid, double t)
        {
            if (!Dark || LampsLeft(grid) > 0)
                return false;
            lamps.Clear();
            duskAt = t + CleanupBoss.DuskRest;
            return true;
        }

        /// <summary>로봇이 보스 둘레의 자리를 골라 다니는 보스인가(새벽, 눈부심).</summary>
        public bool Moves => Active(BossKind.Dawn) || Has(BossKind.Glare);

        /// <summary>카메라를 보스와 로봇 사이에 두는 보스인가. 20챕터부터의 보스는 로봇이 둘레를 옮겨 다니거나 몸의 표시(점, 금, 구름)를 봐야 한다.</summary>
        public bool SharedView => Kind >= BossKind.Dawn;

        /// <summary>시각 t에 낮인 쪽(CleanupBoss.DaySides의 차례).</summary>
        public int DaySide(double t) => DayTurn(t) % CleanupBoss.DaySides.Length;

        // 정산은 시작 시각을 더했다 빼므로 넘어가는 순간이 아주 조금 작게 나올 수 있다. 그 오차로 한 발을 밤 쪽에서 쏘지 않게 한다.
        private int DayTurn(double t) => (int)System.Math.Floor((System.Math.Max(0d, t - phaseStart) + 1e-6d) / CleanupBoss.DawnPeriod);

        /// <summary>지금 낮이 시작된 뒤 지난 시간.</summary>
        public double DayAge(double t) => t - phaseStart - DayTurn(t) * CleanupBoss.DawnPeriod;

        /// <summary>낮이 막 시작된 동안(새벽)인가.</summary>
        public bool AtDawn(double t) => DayAge(t) < research.DawnSeconds;

        /// <summary>사격 앞에 부른다. 피해 배율이 볼 로봇 칸과, 문이 덜어 내는 피해를 정한다.</summary>
        public void Prepare(CleanupGrid grid, Vector2Int cell)
        {
            center = grid.BossCenter;
            robotCell = cell;
            if (Has(BossKind.ThickDoor))
                grid.BossArmor = grid.BossMaxHealth * research.DoorCut;
        }

        private double DawnScale(double t) => !Runs(BossKind.Dawn, t) ? 1d
            : !InPlace(robotCell, t) ? CleanupBoss.NightDamage
            : AtDawn(t) ? CleanupBoss.DawnDamage : 1d;

        private readonly System.Random dustRandom;
        private readonly List<Vector2Int> dusts = new();
        private int dustStep = 1;
        private double DustAt => Has(BossKind.DustBelt) ? dustStep * CleanupBoss.DustPeriod : double.PositiveInfinity;

        /// <summary>둘레에 남은 먼지 덩이 수.</summary>
        public int DustsLeft => dusts.Count;

        /// <summary>
        /// 사격 뒤 부른다. 방금 치운 먼지 덩이만큼 제한시간을 늘리고 늘어난 시간을 돌려준다(끝까지 늘었으면 0).
        /// cleared에는 치운 칸을 담는다. 치우는 방법(레이저, 폭발)은 가리지 않는다.
        /// </summary>
        public double DustHit(CleanupGrid grid, ICollection<Vector2Int> cleared = null)
        {
            int before = dusts.Count;
            for (int i = dusts.Count - 1; i >= 0; i--)
            {
                if (grid.SpecialAt(dusts[i]) == DebrisSpecial.Dust)
                    continue;
                cleared?.Add(dusts[i]);
                dusts.RemoveAt(i);
            }
            if (dusts.Count == before)
                return 0d;
            double old = TimeLimit;
            TimeLimit = System.Math.Max(old, System.Math.Min(research.DustLongest, old + (before - dusts.Count) * research.DustTime));
            return TimeLimit - old;
        }

        // 눈부심: 지난 차례(-1이면 아직 처음 전)와 그 차례 안의 시각. DayTurn처럼 아주 작은 오차를 덮는다.
        private static double GlareClock(double t) => t - CleanupBoss.GlareFirst + 1e-6d;
        private static int GlareTurn(double t) => GlareClock(t) < 0d ? -1 : (int)(GlareClock(t) / CleanupBoss.GlarePeriod);

        /// <summary>빛나는 중인가. 로봇이 물러나고 멀리 닿는 무기만 1.5배로 때린다.</summary>
        public bool Glaring(double t) => Has(BossKind.Glare) && GlareTurn(t) >= 0 &&
            GlareClock(t) - GlareTurn(t) * CleanupBoss.GlarePeriod < CleanupBoss.GlareSeconds;

        /// <summary>빛나기 1초 전부터 차오르는 예고(0~1).</summary>
        public double GlareWarning(double t)
        {
            if (!Has(BossKind.Glare) || Glaring(t))
                return 0d;
            double at = CleanupBoss.GlareFirst + (GlareTurn(t) + 1) * CleanupBoss.GlarePeriod;
            return at >= TimeLimit ? 0d : System.Math.Clamp(1d - (at - t) / CleanupBoss.Telegraph, 0d, 1d);
        }

        /// <summary>빛나는 동안 보스에서 물러나는 거리(칸).</summary>
        public int GlareRetreat => research.GlareRetreat;

        // 켜짐(짝수 차례)과 꺼짐(홀수 차례).
        private int glareStep;
        private double GlareAt => !Has(BossKind.Glare) ? double.PositiveInfinity
            : CleanupBoss.GlareFirst + glareStep / 2 * CleanupBoss.GlarePeriod + (glareStep % 2 == 1 ? CleanupBoss.GlareSeconds : 0d);

        // 빛나는 동안에는 물러난 거리(보스의 가장 가까운 칸에서 잰다), 아니면 보스 바로 옆이 제자리다.
        private bool GlareInPlace(Vector2Int cell, double t)
        {
            int x = Mathf.Max(0, Mathf.Abs(cell.x - center.x) - 1);
            int y = Mathf.Max(0, Mathf.Abs(cell.y - center.y) - 1);
            if (!Glaring(t))
                return Mathf.Max(x, y) == 1;
            int far = x * x + y * y, retreat = GlareRetreat;
            return far <= retreat * retreat && far > (retreat - 1) * (retreat - 1);
        }

        // 그 칸이 지금 서 있을 자리인가. 보스의 낮인 쪽(대각선은 어느 쪽도 아니다).
        private bool InPlace(Vector2Int cell, double t)
        {
            Vector2Int offset = cell - center;
            Vector2Int day = CleanupBoss.DaySides[DaySide(t)];
            int along = offset.x * day.x + offset.y * day.y;
            int across = Mathf.Abs(offset.x * day.y) + Mathf.Abs(offset.y * day.x);
            return along > across;
        }

        /// <summary>보스를 쏘던 로봇이 자리를 옮겨야 하는가. 갈 자리가 없으면 그 차례에는 옮기지 않는다.</summary>
        public bool WantsMove(CleanupGrid grid, Vector2Int cell, double t)
        {
            if (t >= TimeLimit)
                return false;
            center = grid.BossCenter;
            if (Has(BossKind.Glare))
                return !GlareInPlace(cell, t) && !(Glaring(t) && blockedTurn == GlareTurn(t));
            if (!Runs(BossKind.Dawn, t))
                return false;
            return !InPlace(cell, t) && blockedTurn != DayTurn(t);
        }

        /// <summary>보스를 겨눈 로봇의 길(path)을 이번에 설 자리로 바꾼다. 원래 길의 끝이 이미 그 자리면 그대로 둔다.</summary>
        public void Guide(CleanupGrid grid, Vector2Int cell, Queue<Vector2Int> path, double t)
        {
            center = grid.BossCenter;
            if (Has(BossKind.Glare) && Glaring(t))
            {
                if (GlareInPlace(cell, t))
                    path.Clear();
                else if (!grid.TryFindWay(cell, spot => GlareInPlace(spot, t), path))
                    blockedTurn = GlareTurn(t);
                return;
            }
            if (!Runs(BossKind.Dawn, t))
                return;
            Vector2Int end = cell;
            foreach (Vector2Int step in path)
                end = step;
            if (InPlace(end, t))
                return;
            // 낮인 쪽 가운데 칸. 막혀 있으면 그 쪽의 보스 옆 칸 아무 데나.
            Vector2Int day = CleanupBoss.DaySides[DaySide(t)];
            Vector2Int middle = center + day * 2;
            if (!grid.TryFindWay(cell, spot => spot == middle, path) &&
                !grid.TryFindWay(cell, spot => Mathf.Max(Mathf.Abs(spot.x - center.x), Mathf.Abs(spot.y - center.y)) == 2 && InPlace(spot, t), path))
                blockedTurn = DayTurn(t);
        }

        /// <summary>열이 오르는 끝(세 점 보스는 3).</summary>
        public int MaxHeat => Has(BossKind.ThreeDots) ? CleanupBoss.DotsMaxHeat : CleanupBoss.MaxHeat;

        /// <summary>보스의 열 단계(0~5). 폭발마다 오르고 냉각 빔으로 내려간다.</summary>
        public int Heat { get; private set; }

        /// <summary>폭발 직후 힘이 빠지는 시간(방열판으로 늘어난다).</summary>
        public double FlareRestSeconds => CleanupBoss.FlareRest + research.FlareRestBonus;

        /// <summary>방금 폭발해 힘이 빠진 동안인가. 열과 상관없이 피해가 1.5배로 들어간다.</summary>
        public bool FlareResting(double t) => t >= flaredAt && t < flaredAt + FlareRestSeconds;

        /// <summary>폭발 예고가 찬 비율(0~1). 폭발 1초 전부터 차오른다.</summary>
        public double FlareWarning(double t) =>
            FlareAt < TimeLimit && t < FlareAt ? System.Math.Max(0d, 1d - (FlareAt - t) / CleanupBoss.Telegraph) : 0d;

        /// <summary>사격 뒤 부른다. 냉각 빔으로 보스를 10번 맞힐 때마다 열이 1단계 내려간다(열이 없으면 세지 않는다). 내려갔으면 true.</summary>
        public bool CoolHit(CleanupGrid grid)
        {
            int hits = grid.BossCoolHits - countedCools;
            countedCools = grid.BossCoolHits;
            if (Heat == 0)
                return false;
            coolCharge += hits;
            if (coolCharge < CleanupBoss.CoolHitsPerHeat)
                return false;
            Heat--;
            coolCharge = Heat == 0 ? 0 : coolCharge - CleanupBoss.CoolHitsPerHeat;
            return true;
        }

        private void Thaw()
        {
            FrozenSlot = 0;
            frozenUntil = double.PositiveInfinity;
        }

        /// <summary>사격 뒤 부른다. 분열 보스가 체력 50% 아래로 내려왔으면 작은 보스 둘로 나눈다. 나눴으면 true.</summary>
        public bool TrySplit(CleanupGrid grid)
        {
            if (!Has(BossKind.Split) || grid.IsSplit || !grid.HasBoss || grid.BossHealth > grid.BossMaxHealth * CleanupBoss.SplitAt)
                return false;
            double part = grid.BossHealth / 2d * research.SplitHealthScale;
            return grid.Split(System.Math.Max(1d, part), out _, out _);
        }

        /// <summary>from부터 to까지 보스가 회복하는 양(드론 수는 그동안 같다고 본다).</summary>
        public double HealBetween(CleanupGrid grid, double from, double to)
        {
            if (to <= from || !grid.HasBoss)
                return 0d;
            double amount = CleanupBoss.HealRate(grid, research.DroneHealScale) * (to - from);
            if (Has(BossKind.Rampage))
            {
                double overlap = System.Math.Min(to, TimeLimit) - System.Math.Max(from, RampageStart);
                if (overlap > 0d)
                    amount += grid.BossMaxHealth * CleanupBoss.RampageHeal * research.RampageHealScale * overlap;
            }
            return amount;
        }

        /// <summary>
        /// 지난 호출 뒤 보스를 맞힌 횟수를 센다. 시각 t에 반사막이 켜져 있으면 그 횟수만큼 반사 파편을 쌓고(3번에 1개, 반사 흡수 연구로 줄어든다)
        /// 다 찬 만큼 파편을 놓는다. 놓은 칸을 돌려준다.
        /// </summary>
        public IReadOnlyList<Vector2Int> Reflect(CleanupGrid grid, double t, ICollection<Vector2Int> forbidden, System.Random random)
        {
            int hits = grid.BossHits - countedHits;
            countedHits = grid.BossHits;
            if (hits <= 0 || !ReflectUp(t))
                return Empty;
            reflectCharge += hits * research.ReflectScale / CleanupBoss.HitsPerReflectFragment;
            int count = (int)System.Math.Floor(reflectCharge + 1e-9);
            if (count <= 0)
                return Empty;
            reflectCharge -= count;
            return CleanupBoss.Scatter(grid, stage, count, forbidden, random);
        }

        /// <summary>새로 떨어진 칸 가운데 시한 폭탄을 시각 t부터 센다.</summary>
        public void ArmBombs(CleanupGrid grid, IEnumerable<Vector2Int> landed, double t)
        {
            foreach (Vector2Int cell in landed)
                if (grid.SpecialAt(cell) == DebrisSpecial.Bomb)
                    bombs[cell] = t + research.BombSeconds;
        }

        /// <summary>아직 시간이 남은 폭탄 칸과 시간이 다 되는 시각(화면 깜빡임용). 이미 터뜨린 칸이 섞여 있을 수 있다.</summary>
        public IEnumerable<KeyValuePair<Vector2Int, double>> Bombs => bombs;

        /// <summary>남아 있는 폭탄이 터지는 시각(테스트·화면용). 없으면 무한대.</summary>
        public double BombDeadline(Vector2Int cell) => bombs.TryGetValue(cell, out double at) ? at : double.PositiveInfinity;

        private double SwayInterval => CleanupBoss.SwayStep / System.Math.Max(0.1d, research.SwaySpeedScale);

        private double SwayAt => Has(BossKind.Sway) ? swayStep * SwayInterval : double.PositiveInfinity;

        private (double At, Vector2Int Cell) FirstBomb
        {
            get
            {
                (double at, Vector2Int cell) first = (double.PositiveInfinity, default);
                foreach (KeyValuePair<Vector2Int, double> bomb in bombs)
                    if (bomb.Value < first.at || (bomb.Value == first.at && Before(bomb.Key, first.cell)))
                        first = (bomb.Value, bomb.Key);
                return first;
            }
        }

        private static bool Before(Vector2Int a, Vector2Int b) => a.y < b.y || (a.y == b.y && a.x < b.x);

        // 다음 충전 사건: 충전 중이면 실패 시각, 아니면 다음 충전 시작 시각.
        private double ChargeAt => !Has(BossKind.Charge) ? double.PositiveInfinity
            : Charging ? chargeStart + CleanupBoss.ChargeDuration
            : CleanupBoss.ChargeFirst + chargeIndex * (double)CleanupBoss.ChargePeriod;

        // 다음 빙결 사건: 언 칸이 풀리는 시각과 다음에 얼릴 시각 가운데 빠른 쪽.
        private double FreezeAt => !Has(BossKind.Freeze) ? double.PositiveInfinity
            : System.Math.Min(frozenUntil, CleanupBoss.FreezeFirst + freezeIndex * (double)CleanupBoss.FreezePeriod);

        private double ShellAt => Has(BossKind.IceShell) ? shellAt : double.PositiveInfinity;

        private double DuskAt => Active(BossKind.Darkness) ? duskAt : double.PositiveInfinity;

        private double FlareAt => Active(BossKind.Flare)
            ? phaseStart + (Has(BossKind.ThreeDots) ? CleanupBoss.DotsFlareFirst : CleanupBoss.FlareFirst) + flareIndex * (double)CleanupBoss.FlarePeriod : double.PositiveInfinity;

        private double DawnAt => Active(BossKind.Dawn) ? phaseStart + dawnStep * CleanupBoss.DawnPeriod : double.PositiveInfinity;

        // 12-29 뒤 보스들의 시간 사건.
        private double LateAt => System.Math.Min(System.Math.Min(System.Math.Min(DawnAt, WindAt), GlareAt), DustAt);

        /// <summary>다음 시간 사건(폭탄 시간 끝, 좌우 이동, 충전 시작·실패, 빙결, 쌍둥이 부활, 얼음 껍질, 어둠, 폭발, 새벽, 구름, 눈부심, 먼지) 시각. 없으면 무한대.</summary>
        public double NextEvent => System.Math.Min(System.Math.Min(System.Math.Min(System.Math.Min(ShellAt, DuskAt), System.Math.Min(FlareAt, LateAt)), reviveAt),
            System.Math.Min(System.Math.Min(System.Math.Min(SwayAt, FirstBomb.At), ChargeAt), FreezeAt));

        /// <summary>
        /// 시각 t까지의 시간 사건을 차례대로 처리한다(같은 시각이면 이동, 충전, 빙결, 부활, 껍질, 어둠, 폭발, 새벽, 구름, 눈부심, 먼지, 폭탄 순). forbidden(로봇 칸과 가는 길)에는 잔해를 두지 않는다.
        /// loadout은 장착한 무기(빙결이 얼릴 칸을 고른다). robot은 로봇 칸. 좌우로 움직이는 보스가 그 칸으로 가면 로봇을 한 칸 민다(Changes.RobotMovedTo).
        /// </summary>
        public Changes Advance(CleanupGrid grid, double t, ICollection<Vector2Int> forbidden, Vector2Int? robot = null,
            CleanupRun loadout = null)
        {
            var changes = new Changes();
            while (grid.HasBoss)
            {
                double sway = SwayAt;
                double charge = ChargeAt;
                (double bombAt, Vector2Int bombCell) = FirstBomb;
                double freeze = FreezeAt;
                double at = System.Math.Min(System.Math.Min(System.Math.Min(System.Math.Min(ShellAt, DuskAt), System.Math.Min(FlareAt, LateAt)), reviveAt), System.Math.Min(System.Math.Min(System.Math.Min(sway, bombAt), charge), freeze));
                if (at > t || at >= TimeLimit)
                    break;
                if (sway <= at)
                {
                    swayStep++;
                    Sway(grid, robot, changes);
                    robot = changes.RobotMovedTo ?? robot;
                }
                else if (charge <= at)
                {
                    Charge(grid, charge, forbidden, changes);
                }
                else if (freeze <= at)
                {
                    Freeze(grid, freeze, forbidden, loadout, changes);
                }
                else if (reviveAt <= at)
                {
                    // 로봇이나 잔해가 그 칸을 막고 있으면 조금 뒤에 다시 본다.
                    if (grid.Revive(CleanupBoss.TwinRevive * research.TwinReviveScale, forbidden, out Vector2Int part))
                    {
                        reviveAt = double.PositiveInfinity;
                        changes.Revived = part;
                    }
                    else
                    {
                        reviveAt += CleanupBoss.TwinRetry;
                    }
                }
                else if (ShellAt <= at)
                {
                    shellAt = double.PositiveInfinity;
                    grid.BossShell = ShellLayers;
                    changes.Shelled = true;
                }
                else if (DuskAt <= at)
                {
                    Darken(grid, duskAt, forbidden, changes);
                }
                else if (FlareAt <= at)
                {
                    flaredAt = FlareAt;
                    flareIndex++;
                    Heat = System.Math.Min(MaxHeat, Heat + 1);
                    changes.Flared = true;
                }
                else if (DawnAt <= at)
                {
                    dawnStep++;
                    changes.DayTurned = true;
                }
                else if (WindAt <= at)
                {
                    TurnWind();
                    changes.WindTurned = true;
                }
                else if (GlareAt <= at)
                {
                    glareStep++;
                    changes.GlareTurned = true;
                }
                else if (DustAt <= at)
                {
                    dustStep++;
                    for (int i = 0; i < CleanupBoss.DustBalls && dusts.Count < CleanupBoss.DustMost &&
                         CleanupBoss.DropDust(grid, stage, forbidden, dustRandom, out Vector2Int dust); i++)
                    {
                        dusts.Add(dust);
                        changes.Added.Add(dust);
                        changes.Dusted = true;
                    }
                }
                else
                {
                    bombs.Remove(bombCell);
                    Expire(grid, bombCell, forbidden, changes);
                }
            }
            return changes;
        }

        // 폭탄 시간이 다 됐다: 폭탄을 치우고 그 자리와 옆 빈 칸 두 곳에 대형 잔해, 보스 회복.
        private void Expire(CleanupGrid grid, Vector2Int cell, ICollection<Vector2Int> forbidden, Changes changes)
        {
            if (grid.SpecialAt(cell) != DebrisSpecial.Bomb)
                return;
            grid.RemoveRestoredDebris(cell);
            changes.Removed.Add(cell);
            (double health, double reward) = CleanupStage.FragmentStats(CleanupBalance.DebrisKind.Heavy, stage);
            grid.Add(cell, CleanupBalance.DebrisKind.Heavy, health, reward, fragment: true);
            changes.Added.Add(cell);
            var ring = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
            int extra = 0;
            foreach (Vector2Int offset in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
            {
                Vector2Int next = cell + offset;
                if (extra >= CleanupBoss.BombPileExtra || !grid.IsEmpty(next) || forbidden.Contains(next) || ring.Contains(next))
                    continue;
                grid.Add(next, CleanupBalance.DebrisKind.Heavy, health, reward, fragment: true);
                changes.Added.Add(next);
                extra++;
            }
            grid.HealBoss(grid.BossMaxHealth * CleanupBoss.BombHeal);
            changes.Healed = true;
        }

        // 충전 시작, 또는 끊지 못한 충전의 끝(보스 회복 + 파편).
        private void Charge(CleanupGrid grid, double at, ICollection<Vector2Int> forbidden, Changes changes)
        {
            if (!Charging)
            {
                chargeStart = at;
                chargeBase = grid.BossDamageTaken;
                changes.ChargeStarted = true;
                return;
            }
            chargeStart = -1d;
            chargeIndex++;
            grid.HealBoss(grid.BossMaxHealth * CleanupBoss.ChargeHeal);
            changes.Healed = true;
            changes.ChargeFailed = true;
            changes.Added.AddRange(CleanupBoss.Scatter(grid, stage, CleanupBoss.ChargeFragments, forbidden, chargeRandom));
        }

        // 시간이 다 된 칸을 풀거나, 장착한 보조 무기 한 칸을 얼리고 공격 자리에 얼음 조각을 놓는다.
        // 보조 무기가 없거나 조각을 놓을 자리가 없으면 그 차례를 건너뛴다(풀 방법이 없는 빙결은 만들지 않는다).
        private void Freeze(CleanupGrid grid, double at, ICollection<Vector2Int> forbidden, CleanupRun loadout, Changes changes)
        {
            if (frozenUntil <= at)
            {
                Thaw();
                changes.Thawed = true;
                return;
            }
            freezeIndex++;
            var slots = new List<int>();
            for (int slot = 1; loadout != null && slot < CleanupCombat.SlotCount; slot++)
                if (loadout.WeaponAt(slot) != CleanupWeapon.Laser)
                    slots.Add(slot);
            if (slots.Count == 0 || FrozenSlot != 0)
                return;
            int picked = slots[freezeRandom.Next(slots.Count)];
            if (!CleanupBoss.DropIce(grid, stage, forbidden, freezeRandom, out iceCell))
                return;
            FrozenSlot = picked;
            frozenUntil = at + CleanupBoss.FreezeDuration * research.FreezeScale;
            changes.FrozeSlot = picked;
            changes.Thawed = false;
            changes.Added.Add(iceCell);
        }

        // 어두워지며 공격 자리에 등불을 놓는다. 하나도 놓을 수 없으면 그 차례는 건너뛴다(밝힐 방법이 없는 어둠은 만들지 않는다).
        private void Darken(CleanupGrid grid, double at, ICollection<Vector2Int> forbidden, Changes changes)
        {
            for (int i = 0; i < CleanupBoss.DuskLamps && CleanupBoss.DropLamp(grid, stage, forbidden, duskRandom, research.LampHealthScale, out Vector2Int lamp); i++)
                lamps.Add(lamp);
            if (!Dark)
            {
                duskAt = at + CleanupBoss.DuskRest;
                return;
            }
            duskAt = double.PositiveInfinity;
            changes.Darkened = true;
            changes.Added.AddRange(lamps);
        }

        // 좌우 이동: 지금 방향으로 한 칸. 끝이거나 막히면 반대로 한 칸, 그것도 막히면 제자리.
        // 가는 쪽에 로봇이 있으면 같은 방향으로 한 칸 민다. 로봇을 피해 돌아서면 따라붙은 로봇에 막혀 벽에서 멈춘다(AND-T33).
        private void Sway(CleanupGrid grid, Vector2Int? robot, Changes changes)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Vector2Int center = grid.BossCenter + new Vector2Int(swayDirection, 0);
                bool pushes = robot is Vector2Int at && Mathf.Abs(at.x - center.x) <= 1 && Mathf.Abs(at.y - center.y) <= 1;
                Vector2Int pushed = pushes ? robot.Value + new Vector2Int(swayDirection, 0) : default;
                if (center.x >= 2 && center.x <= grid.Width - 3 && grid.CanMoveBoss(center) && (!pushes || grid.IsEmpty(pushed)))
                {
                    grid.MoveBoss(center);
                    if (pushes)
                        changes.RobotMovedTo = pushed;
                    changes.BossMoved = true;
                    return;
                }
                swayDirection = -swayDirection;
            }
        }

        private static readonly Vector2Int[] Empty = System.Array.Empty<Vector2Int>();
    }
}
