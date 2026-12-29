using System;
using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>임무 진행에 쓰는 누적 기록. 회차와 관계없이 쌓이고 저장된다. 저장 배열 순서이므로 뒤에만 붙인다.</summary>
    internal enum MissionStat
    {
        Upgrades, BossKills, SatelliteKills, StationKills, CargoKills, Merges, Debris, Explosions, Crates, PatrolBossKills,
        // 12-15 업적. 일일 100점을 채운 날 수, 보조 무기별 청소 수(무기 번호 순서).
        DailyFull, PulseDebris, FocusedDebris, ChainDebris, TwinDebris, CutterDebris, MissileDebris, RailgunDebris, DroneDebris, PlasmaDebris,
        CryoDebris, BoomerangDebris, StormDebris
    }

    internal enum MissionReward { Chips, Parts }

    internal enum MissionState { Claimable, InProgress, Done }

    /// <summary>임무 창 한 줄.</summary>
    internal readonly struct MissionView
    {
        public MissionView(bool repeat, int index, string title, string progressText, double ratio, MissionReward reward,
            int amount, MissionState state)
        {
            Repeat = repeat;
            Index = index;
            Title = title;
            ProgressText = progressText;
            Ratio = ratio;
            Reward = reward;
            Amount = amount;
            State = state;
        }

        public bool Repeat { get; }
        public int Index { get; }
        public string Title { get; }
        public string ProgressText { get; }
        public double Ratio { get; }
        public MissionReward Reward { get; }
        public int Amount { get; }
        public MissionState State { get; }
    }

    /// <summary>
    /// 임무. 안내 임무(한 번씩, 뒤쪽은 달~마지막 목적지 보스 첫 격파)와 반복 임무 6종류(받으면 다음 단계로 목표가 커진다).
    /// 목적지 보스 안내 임무는 받을 수 있거나 받았거나 다음 목적지인 것만 보인다. 순찰 보스 반복 임무는 순찰에 들어가야 보인다.
    /// 진행은 누적 기록과 기존 값(뽑기 수, 귀환 수, 최고 스테이지, 연구 레벨, 무기 레벨)으로 정한다.
    /// 기록은 규칙(<see cref="CleanupRun"/>)이 올려 오프라인 정산에서도 쌓이고, 보상은 임무 창에서 받을 때만 더한다.
    /// </summary>
    internal sealed class CleanupMissions
    {
        public static readonly int StatCount = Enum.GetValues(typeof(MissionStat)).Length;
        public const int RepeatCount = 6;
        /// <summary>순찰 보스 격파 반복 임무 번호.</summary>
        public const int PatrolRepeat = 5;
        /// <summary>목적지 보스 안내 임무가 시작하는 번호.</summary>
        public static int FirstDestinationGuide => BaseGuides.Length;

        private readonly int[] stats = new int[StatCount];
        private readonly int[] tiers = new int[RepeatCount];
        // 임무마다 한 비트. 23챕터부터 32개를 넘어 long을 쓴다(12-29, 옛 저장의 int 값은 그대로 읽힌다).
        private long claimedGuides;

        private readonly struct Guide
        {
            public Guide(string title, Func<CleanupRun, long> progress, long target, MissionReward reward, int amount,
                Func<CleanupRun, long, string> text = null)
            {
                Title = title;
                Progress = progress;
                Target = target;
                Reward = reward;
                Amount = amount;
                Text = text;
            }

            public string Title { get; }
            public Func<CleanupRun, long> Progress { get; }
            public long Target { get; }
            public MissionReward Reward { get; }
            public int Amount { get; }
            public Func<CleanupRun, long, string> Text { get; }
        }

        private static Guide[] guides;
        private static Guide[] Guides => guides ??= BuildGuides();

        private static readonly Guide[] BaseGuides =
        {
            new("강화 구매하기", run => run.Missions.Stat(MissionStat.Upgrades), 1, MissionReward.Parts, 2),
            new("무기 뽑기", run => run.DrawCount, 1, MissionReward.Parts, 2),
            new("첫 보스 격파 (1-5)", run => run.BestStage > 5 ? 1 : 0, 1, MissionReward.Chips, 2),
            new("첫 귀환", run => run.Returns, 1, MissionReward.Chips, 3),
            new("연구하기", run => ResearchTotal(run), 1, MissionReward.Chips, 2),
            new("같은 레벨 합성", run => run.Missions.Stat(MissionStat.Merges), 1, MissionReward.Parts, 3),
            new("연료통 터뜨리기", run => run.Missions.Stat(MissionStat.Explosions), 10, MissionReward.Parts, 3),
            new("보급 상자 열기", run => run.Missions.Stat(MissionStat.Crates), 5, MissionReward.Parts, 3),
            new("두 번째 보스 격파 (2-5)", run => run.BestStage > 10 ? 1 : 0, 1, MissionReward.Chips, 4),
            new("무기 Lv.3 달성", run => MaxWeaponLevel(run), 3, MissionReward.Parts, 4,
                (run, value) => $"Lv.{value} / Lv.3"),
            new("고장 난 정거장 모듈 격파", run => run.Missions.Stat(MissionStat.StationKills), 1, MissionReward.Chips, 5),
            new("화물선 잔해 격파", run => run.Missions.Stat(MissionStat.CargoKills), 1, MissionReward.Chips, 6),
        };

        /// <summary>기본 안내 임무 뒤에 목적지(달부터 마지막 여행 챕터까지) 보스 첫 격파 임무를 붙인다. 보상은 칩, 챕터 번호 × 2.</summary>
        private static Guide[] BuildGuides()
        {
            var list = new List<Guide>(BaseGuides);
            for (int chapter = CleanupJourney.FirstDestinationChapter; chapter <= CleanupJourney.FinalChapter; chapter++)
            {
                int bossStage = chapter * CleanupStage.StagesPerChapter;
                var info = new StageInfo(bossStage);
                string boss = info.Boss?.displayName ?? info.ChapterName;
                list.Add(new Guide($"{boss} 격파 ({info.Name})", run => run.JourneyBest > bossStage ? 1 : 0, 1,
                    MissionReward.Chips, chapter * 2));
            }
            return list.ToArray();
        }

        public static int GuideCount => Guides.Length;

        /// <summary>목적지 보스 안내 임무는 다음 목적지(아직 못 깬 첫 목적지)까지만 보인다. 받을 수 있거나 받은 것은 늘 보인다.</summary>
        private bool GuideVisible(CleanupRun run, int index)
        {
            if (index < FirstDestinationGuide)
                return true;
            if (GuideClaimed(index) || GuideView(run, index).State == MissionState.Claimable)
                return true;
            int chapter = CleanupJourney.FirstDestinationChapter + index - FirstDestinationGuide;
            return CleanupStage.ChapterOf(run.JourneyBest) >= chapter;
        }

        /// <summary>순찰 보스 반복 임무는 순찰에 들어간 뒤에만 보인다.</summary>
        private static bool RepeatVisible(CleanupRun run, int kind) =>
            kind != PatrolRepeat || CleanupJourney.IsPatrol(run.BestStage);

        public int Stat(MissionStat stat) => stats[(int)stat];
        public void Add(MissionStat stat, int amount = 1)
        {
            if (amount > 0)
                stats[(int)stat] = (int)Math.Min(int.MaxValue, (long)stats[(int)stat] + amount);
        }

        public int[] Stats => (int[])stats.Clone();
        public int[] Tiers => (int[])tiers.Clone();
        public long ClaimedGuides => claimedGuides;

        /// <summary>저장에서 되살린다. 배열이 짧거나 없으면 나머지는 0이다.</summary>
        public void Restore(int[] savedStats, long savedClaimed, int[] savedTiers)
        {
            for (int i = 0; i < stats.Length; i++)
                stats[i] = savedStats != null && i < savedStats.Length ? Math.Max(0, savedStats[i]) : 0;
            for (int i = 0; i < tiers.Length; i++)
                tiers[i] = savedTiers != null && i < savedTiers.Length ? Math.Max(0, savedTiers[i]) : 0;
            claimedGuides = savedClaimed & ((1L << Guides.Length) - 1);
        }

        private bool GuideClaimed(int index) => (claimedGuides & (1L << index)) != 0;

        /// <summary>임무 창 목록. 받을 수 있는 임무 → 진행 중 → 받은 안내 임무 순서.</summary>
        public List<MissionView> Build(CleanupRun run)
        {
            var list = new List<MissionView>(Guides.Length + RepeatCount);
            for (int i = 0; i < Guides.Length; i++)
                if (GuideVisible(run, i))
                    list.Add(GuideView(run, i));
            for (int i = 0; i < RepeatCount; i++)
                if (RepeatVisible(run, i))
                    list.Add(RepeatView(run, i));
            // 같은 상태 안에서는 정의 순서를 지킨다(안정 정렬).
            var ordered = new List<MissionView>(list.Count);
            foreach (MissionState state in new[] { MissionState.Claimable, MissionState.InProgress, MissionState.Done })
                foreach (MissionView view in list)
                    if (view.State == state)
                        ordered.Add(view);
            return ordered;
        }

        public int ClaimableCount(CleanupRun run)
        {
            int count = 0;
            for (int i = 0; i < Guides.Length; i++)
                if (GuideView(run, i).State == MissionState.Claimable)
                    count++;
            for (int i = 0; i < RepeatCount; i++)
                if (RepeatVisible(run, i) && RepeatView(run, i).State == MissionState.Claimable)
                    count++;
            return count;
        }

        /// <summary>달성한 임무의 보상을 받는다. 받았으면 true와 보상 종류·수.</summary>
        public bool TryClaim(CleanupRun run, bool repeat, int index, out MissionReward reward, out int amount)
        {
            if ((repeat && (index < 0 || index >= RepeatCount || !RepeatVisible(run, index))) ||
                (!repeat && (index < 0 || index >= Guides.Length)))
            {
                reward = MissionReward.Chips;
                amount = 0;
                return false;
            }
            MissionView view = repeat ? RepeatView(run, index) : GuideView(run, index);
            reward = view.Reward;
            amount = view.Amount;
            if (view.State != MissionState.Claimable)
                return false;
            if (repeat)
                tiers[index]++;
            else
                claimedGuides |= 1L << index;
            run.GrantMissionReward(reward, amount);
            return true;
        }

        /// <summary>
        /// 받을 수 있는 임무를 모두 받는다. 반복 임무는 받은 뒤 다음 단계도 채웠으면 이어서 받는다(12-15 모두 받기).
        /// 받은 칩·부품 합과 받은 개수를 돌려준다.
        /// </summary>
        public (long Chips, long Parts, int Count) ClaimAll(CleanupRun run)
        {
            long chips = 0, parts = 0;
            int count = 0;
            // 반복 임무 단계는 유한(목표가 커진다)하지만, 혹시 모를 끝없는 반복을 막는다.
            for (int guard = 0; guard < 1000; guard++)
            {
                bool any = false;
                foreach (MissionView view in Build(run))
                {
                    if (view.State != MissionState.Claimable || !TryClaim(run, view.Repeat, view.Index, out MissionReward reward, out int amount))
                        continue;
                    any = true;
                    count++;
                    if (reward == MissionReward.Chips)
                        chips += amount;
                    else
                        parts += amount;
                }
                if (!any)
                    break;
            }
            return (chips, parts, count);
        }

        private MissionView GuideView(CleanupRun run, int index)
        {
            Guide guide = Guides[index];
            long value = guide.Progress(run);
            MissionState state = GuideClaimed(index) ? MissionState.Done
                : value >= guide.Target ? MissionState.Claimable : MissionState.InProgress;
            long shown = Math.Min(value, guide.Target);
            string text = guide.Text != null ? guide.Text(run, shown) : $"{CleanupNumber.Format(shown)} / {CleanupNumber.Format(guide.Target)}";
            return new MissionView(false, index, guide.Title, text, guide.Target > 0 ? (double)shown / guide.Target : 1d,
                guide.Reward, guide.Amount, state);
        }

        private MissionView RepeatView(CleanupRun run, int kind)
        {
            int tier = tiers[kind];
            int step = tier + 1;
            string title;
            long value;
            long target;
            MissionReward reward = MissionReward.Chips;
            int amount;
            string text = null;
            switch (kind)
            {
                case 0:
                    target = tier < 4 ? new[] { 500L, 2000L, 5000L, 10000L }[tier] : 10000L << Math.Min(30, tier - 3);
                    value = Stat(MissionStat.Debris);
                    title = $"잔해 {CleanupNumber.Format(target)}개 청소";
                    amount = 2 + step;
                    text = $"{CleanupNumber.Format(Math.Min(value, target))} / {CleanupNumber.Format(target)}";
                    break;
                case 1:
                    target = tier < 4 ? new[] { 3L, 6L, 10L, 15L }[tier] : 15L + 5L * (tier - 3);
                    value = Stat(MissionStat.BossKills);
                    title = $"보스 {target}회 격파";
                    amount = 3 + step;
                    break;
                case 2:
                    target = 10L + 5L * tier;
                    value = run.BestStage;
                    title = $"최고 스테이지 {new StageInfo((int)target).Name} 도달";
                    amount = 3 + step * 2;
                    text = $"{new StageInfo((int)Math.Min(value, target)).Name} / {new StageInfo((int)target).Name}";
                    break;
                case 3:
                    target = 4L + tier;
                    value = MaxWeaponLevel(run);
                    title = $"무기 Lv.{target} 달성";
                    reward = MissionReward.Parts;
                    amount = 5 + step * 2;
                    text = $"Lv.{Math.Min(value, target)} / Lv.{target}";
                    break;
                case PatrolRepeat:
                    target = tier < 3 ? new[] { 5L, 10L, 20L }[tier] : 20L + 10L * (tier - 2);
                    value = Stat(MissionStat.PatrolBossKills);
                    title = $"순찰 보스 {target}회 격파";
                    reward = MissionReward.Parts;
                    amount = 5 + step * 2;
                    break;
                default:
                    target = 2L + 2L * tier;
                    value = run.Returns;
                    title = $"귀환 {target}회";
                    amount = 3 + step;
                    break;
            }
            long shown = Math.Min(value, target);
            text ??= $"{CleanupNumber.Format(shown)} / {CleanupNumber.Format(target)}";
            MissionState state = value >= target ? MissionState.Claimable : MissionState.InProgress;
            return new MissionView(true, kind, title, text, target > 0 ? (double)shown / target : 1d, reward, amount, state);
        }

        private static long ResearchTotal(CleanupRun run)
        {
            long total = 0;
            foreach (int level in run.Research.Levels)
                total += level;
            return total;
        }

        /// <summary>보조 무기 가운데 가장 높은 레벨(Lv. 표시값, 보조 무기가 없으면 0).</summary>
        private static long MaxWeaponLevel(CleanupRun run)
        {
            long best = 0;
            for (int w = 1; w <= CleanupCombat.AuxiliaryCount; w++)
            {
                var weapon = (CleanupWeapon)w;
                if (run.IsUnlocked(weapon))
                    best = Math.Max(best, run.LevelOf(weapon) + 1);
            }
            return best;
        }
    }
}
