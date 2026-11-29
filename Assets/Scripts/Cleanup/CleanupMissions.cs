using System;
using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>임무 진행에 쓰는 누적 기록. 회차와 관계없이 쌓이고 저장된다. 저장 배열 순서이므로 뒤에만 붙인다.</summary>
    internal enum MissionStat { Upgrades, BossKills, SatelliteKills, StationKills, CargoKills, Merges, Debris, Explosions, Crates }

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
    /// 임무. 안내 임무 12개(한 번씩)와 반복 임무 5종류(받으면 다음 단계로 목표가 커진다).
    /// 진행은 누적 기록과 기존 값(뽑기 수, 귀환 수, 최고 스테이지, 연구 레벨, 무기 레벨)으로 정한다.
    /// 기록은 규칙(<see cref="CleanupRun"/>)이 올려 오프라인 정산에서도 쌓이고, 보상은 임무 창에서 받을 때만 더한다.
    /// </summary>
    internal sealed class CleanupMissions
    {
        public static readonly int StatCount = Enum.GetValues(typeof(MissionStat)).Length;
        public const int RepeatCount = 5;

        private readonly int[] stats = new int[StatCount];
        private readonly int[] tiers = new int[RepeatCount];
        private int claimedGuides;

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

        private static readonly Guide[] Guides =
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

        public static int GuideCount => Guides.Length;

        public int Stat(MissionStat stat) => stats[(int)stat];
        public void Add(MissionStat stat, int amount = 1)
        {
            if (amount > 0)
                stats[(int)stat] = (int)Math.Min(int.MaxValue, (long)stats[(int)stat] + amount);
        }

        public int[] Stats => (int[])stats.Clone();
        public int[] Tiers => (int[])tiers.Clone();
        public int ClaimedGuides => claimedGuides;

        /// <summary>저장에서 되살린다. 배열이 짧거나 없으면 나머지는 0이다.</summary>
        public void Restore(int[] savedStats, int savedClaimed, int[] savedTiers)
        {
            for (int i = 0; i < stats.Length; i++)
                stats[i] = savedStats != null && i < savedStats.Length ? Math.Max(0, savedStats[i]) : 0;
            for (int i = 0; i < tiers.Length; i++)
                tiers[i] = savedTiers != null && i < savedTiers.Length ? Math.Max(0, savedTiers[i]) : 0;
            claimedGuides = savedClaimed & ((1 << Guides.Length) - 1);
        }

        private bool GuideClaimed(int index) => (claimedGuides & (1 << index)) != 0;

        /// <summary>임무 창 목록. 받을 수 있는 임무 → 진행 중 → 받은 안내 임무 순서.</summary>
        public List<MissionView> Build(CleanupRun run)
        {
            var list = new List<MissionView>(Guides.Length + RepeatCount);
            for (int i = 0; i < Guides.Length; i++)
                list.Add(GuideView(run, i));
            for (int i = 0; i < RepeatCount; i++)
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
                if (RepeatView(run, i).State == MissionState.Claimable)
                    count++;
            return count;
        }

        /// <summary>달성한 임무의 보상을 받는다. 받았으면 true와 보상 종류·수.</summary>
        public bool TryClaim(CleanupRun run, bool repeat, int index, out MissionReward reward, out int amount)
        {
            MissionView view = repeat ? RepeatView(run, index) : GuideView(run, index);
            reward = view.Reward;
            amount = view.Amount;
            if (view.State != MissionState.Claimable)
                return false;
            if (repeat)
                tiers[index]++;
            else
                claimedGuides |= 1 << index;
            run.GrantMissionReward(reward, amount);
            return true;
        }

        private MissionView GuideView(CleanupRun run, int index)
        {
            Guide guide = Guides[index];
            long value = guide.Progress(run);
            MissionState state = GuideClaimed(index) ? MissionState.Done
                : value >= guide.Target ? MissionState.Claimable : MissionState.InProgress;
            long shown = Math.Min(value, guide.Target);
            string text = guide.Text != null ? guide.Text(run, shown) : $"{shown} / {guide.Target}";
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
                default:
                    target = 2L + 2L * tier;
                    value = run.Returns;
                    title = $"귀환 {target}회";
                    amount = 3 + step;
                    break;
            }
            long shown = Math.Min(value, target);
            text ??= $"{shown} / {target}";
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
