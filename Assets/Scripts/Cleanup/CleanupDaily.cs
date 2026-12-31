using System;
using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>일일·주간 임무 기록. 앱을 켜 둔 동안(온라인)만 쌓인다. 저장 배열 순서이므로 뒤에만 붙인다.</summary>
    internal enum DailyStat { Login, OnlineSeconds, Debris, Explosions, Crates, Stages, BossKills, Upgrades, FullDays }

    /// <summary>상자·추가 보상 한 가지. 고철은 지금 스테이지 기준 분(分) 수, 적립 칩은 지금 스테이지 칩의 배수.</summary>
    internal enum DailyRewardKind { ScrapMinutes, Parts, RunChips, Fragments, Cells }

    internal readonly struct DailyReward
    {
        public DailyReward(DailyRewardKind kind, int amount)
        {
            Kind = kind;
            Amount = amount;
        }

        public DailyRewardKind Kind { get; }
        public int Amount { get; }
    }

    /// <summary>일일·주간 임무 한 개의 정의.</summary>
    internal sealed class DailyTask
    {
        public DailyTask(string title, DailyStat stat, int target, int points)
        {
            Title = title;
            Stat = stat;
            Target = target;
            Points = points;
        }

        public string Title { get; }
        public DailyStat Stat { get; }
        public int Target { get; }
        public int Points { get; }
    }

    /// <summary>
    /// 일일·주간 임무(12-14 2단계). 일일은 UTC 0시(한국 오전 9시), 주간은 월요일 UTC 0시에 새로 시작한다.
    /// 시각은 우선 기기 시각이고 서버 시각은 Codex 서버 작업이 붙으면 바꾼다. 기기 시각이 뒤로 가면 초기화하지 않는다.
    /// 일일은 고정 3개 + 날짜 시드 무작위 3개, 모두 앱을 켜 두기만 해도 채워지는 임무다. 임무를 채우면 점수가 자동으로 쌓이고
    /// 20/40/60/80/100점에서 상자를 연다. 주간도 같은 구조이고 셀로 여는 프리미엄 줄이 있다.
    /// 오프라인 정산의 청소·격파는 세지 않는다(<see cref="CleanupRun.Online"/>). 수치는 모두 임시 값이다.
    /// </summary>
    internal sealed partial class CleanupDaily
    {
        public static readonly int StatCount = Enum.GetValues(typeof(DailyStat)).Length;
        public const int RandomCount = 3;
        public const int ChestCount = 5;
        public const int ChestStep = 20;
        public const int AdsPerDay = 5;
        public const int FreeRerolls = 1;
        public const int PremiumWeeklyCells = 150;
        private const long DayMs = 86_400_000L;

        /// <summary>광고 패스 보유(Codex 결제 연결 지점). 있으면 일일 추가 보상을 영상 없이 받는다.</summary>
        public static Func<bool> HasAdPass = () => false;

        /// <summary>오늘 처음 100점을 채웠다(업적 누적 기록).</summary>
        public Action FullDayReached;
        /// <summary>일일(false)·주간(true) 임무 하나를 막 채웠다(임무 이름). 화면의 띠 알림용.</summary>
        public Action<bool, string> TaskCompleted;

        public static readonly DailyTask[] FixedTasks =
        {
            new("접속하기", DailyStat.Login, 1, 10),
            new("켜 두기 30분", DailyStat.OnlineSeconds, 30 * 60, 20),
            new("잔해 300개 청소", DailyStat.Debris, 300, 20),
        };

        public static readonly DailyTask[] RandomPool =
        {
            new("켜 두기 10분", DailyStat.OnlineSeconds, 10 * 60, 15),
            new("켜 두기 60분", DailyStat.OnlineSeconds, 60 * 60, 25),
            new("잔해 1,000개 청소", DailyStat.Debris, 1000, 25),
            new("연료통 15개 터뜨리기", DailyStat.Explosions, 15, 20),
            new("보급 상자 3개 열기", DailyStat.Crates, 3, 20),
            new("스테이지 5개 지나기", DailyStat.Stages, 5, 20),
        };

        public static readonly DailyTask[] WeeklyTasks =
        {
            new("일일 100점 5일", DailyStat.FullDays, 5, 20),
            new("켜 두기 5시간", DailyStat.OnlineSeconds, 5 * 60 * 60, 20),
            new("잔해 5,000개 청소", DailyStat.Debris, 5000, 20),
            new("보스 10회 격파", DailyStat.BossKills, 10, 20),
            new("강화 100회", DailyStat.Upgrades, 100, 20),
            new("스테이지 30개 지나기", DailyStat.Stages, 30, 20),
        };

        public static readonly DailyReward[][] DailyChests =
        {
            new[] { new DailyReward(DailyRewardKind.ScrapMinutes, 30) },
            new[] { new DailyReward(DailyRewardKind.Parts, 5) },
            new[] { new DailyReward(DailyRewardKind.RunChips, 3) },
            new[] { new DailyReward(DailyRewardKind.Fragments, 10) },
            new[] { new DailyReward(DailyRewardKind.Cells, 5), new DailyReward(DailyRewardKind.Fragments, 10) },
        };

        public static readonly DailyReward[][] WeeklyChests =
        {
            new[] { new DailyReward(DailyRewardKind.ScrapMinutes, 120) },
            new[] { new DailyReward(DailyRewardKind.Parts, 20) },
            new[] { new DailyReward(DailyRewardKind.RunChips, 10) },
            new[] { new DailyReward(DailyRewardKind.Fragments, 40) },
            new[] { new DailyReward(DailyRewardKind.Cells, 40) },
        };

        /// <summary>프리미엄 줄. 영구 재화(부품·연구 칩)는 셀로 사지 않는다는 원칙에 따라 고철 시간분·적립 칩·외형 조각만 준다.</summary>
        public static readonly DailyReward[][] PremiumChests =
        {
            new[] { new DailyReward(DailyRewardKind.ScrapMinutes, 120) },
            new[] { new DailyReward(DailyRewardKind.Fragments, 20) },
            new[] { new DailyReward(DailyRewardKind.RunChips, 10) },
            new[] { new DailyReward(DailyRewardKind.Fragments, 40) },
            new[] { new DailyReward(DailyRewardKind.ScrapMinutes, 240), new DailyReward(DailyRewardKind.Fragments, 60) },
        };

        /// <summary>일일 추가 보상(광고) 순서.</summary>
        public static readonly DailyReward[] AdRewards =
        {
            new(DailyRewardKind.ScrapMinutes, 30),
            new(DailyRewardKind.Parts, 3),
            new(DailyRewardKind.RunChips, 2),
            new(DailyRewardKind.Fragments, 5),
            new(DailyRewardKind.RunChips, 5),
        };

        private readonly int[] dailyStats = new int[StatCount];
        private readonly int[] weeklyStats = new int[StatCount];
        private readonly int[] picks = new int[RandomCount];
        /// <summary>오늘 교체로 빼낸 무작위 임무(RandomPool 번호 비트)와 마지막으로 빼낸 임무(없으면 −1).</summary>
        private int removed;
        private int lastRemoved = -1;
        private double onlineCarry;

        public int Day { get; private set; } = -1;
        public int Week { get; private set; } = -1;
        public int DailyChestsClaimed { get; private set; }
        public int WeeklyChestsClaimed { get; private set; }
        public int PremiumChestsClaimed { get; private set; }
        public bool Premium { get; private set; }
        public int Rerolls { get; private set; }
        public int AdsToday { get; private set; }
        /// <summary>오늘 100점을 주간 "일일 100점" 기록에 이미 셌는가.</summary>
        public bool FullCounted { get; private set; }
        /// <summary>바뀔 때마다 오른다(화면 갱신 판단용).</summary>
        public int Version { get; private set; }

        public static int DayOf(long utcMs) => (int)Math.Floor(utcMs / (double)DayMs);
        // 1970-01-01은 목요일이다. 월요일 0시에 주가 바뀌도록 3일을 더한다.
        public static int WeekOf(int day) => (int)Math.Floor((day + 3) / 7d);

        public int DailyStatValue(DailyStat stat) => dailyStats[(int)stat];
        public int WeeklyStatValue(DailyStat stat) => weeklyStats[(int)stat];
        public int[] DailyStats => (int[])dailyStats.Clone();
        public int[] WeeklyStats => (int[])weeklyStats.Clone();
        public int[] Picks => (int[])picks.Clone();

        public DailyTask RandomTask(int slot) => RandomPool[picks[slot]];

        /// <summary>오늘의 일일 임무 6개(고정 3 + 무작위 3).</summary>
        public DailyTask DailyTask(int index) => index < FixedTasks.Length ? FixedTasks[index] : RandomTask(index - FixedTasks.Length);
        public static int DailyTaskCount => 3 + RandomCount;

        public void Restore(CleanupSaveData saved)
        {
            if (saved == null || saved.dailyDay <= 0)
                return;
            Day = saved.dailyDay;
            Week = saved.weeklyWeek;
            Copy(saved.dailyStats, dailyStats);
            Copy(saved.weeklyStats, weeklyStats);
            DailyChestsClaimed = Bits(saved.dailyChests);
            WeeklyChestsClaimed = Bits(saved.weeklyChests);
            PremiumChestsClaimed = Bits(saved.premiumChests);
            Premium = saved.weeklyPremium;
            Rerolls = Math.Max(0, saved.dailyRerolls);
            AdsToday = Math.Clamp(saved.dailyAds, 0, AdsPerDay);
            FullCounted = saved.dailyFullCounted;
            attendanceClaimed = Math.Clamp(saved.attendanceClaimed, 0, AttendanceRewards.Length);
            attendanceDay = Math.Max(0, saved.attendanceDay);
            RestoreChallenge(saved);
            removed = saved.dailyRemoved & ((1 << RandomPool.Length) - 1);
            lastRemoved = saved.dailyLastRemoved > 0 && saved.dailyLastRemoved <= RandomPool.Length ? saved.dailyLastRemoved - 1 : -1;
            bool valid = saved.dailyPicks != null && saved.dailyPicks.Length == RandomCount;
            if (valid)
                for (int i = 0; i < RandomCount; i++)
                    valid &= saved.dailyPicks[i] >= 0 && saved.dailyPicks[i] < RandomPool.Length &&
                        Array.IndexOf(saved.dailyPicks, saved.dailyPicks[i]) == i;
            if (valid)
                Array.Copy(saved.dailyPicks, picks, RandomCount);
            else
                Pick(Day);
        }

        public void Capture(CleanupSaveData data)
        {
            data.dailyDay = Math.Max(0, Day);
            data.weeklyWeek = Math.Max(0, Week);
            data.dailyStats = DailyStats;
            data.weeklyStats = WeeklyStats;
            data.dailyPicks = Picks;
            data.dailyChests = DailyChestsClaimed;
            data.weeklyChests = WeeklyChestsClaimed;
            data.premiumChests = PremiumChestsClaimed;
            data.weeklyPremium = Premium;
            data.dailyRerolls = Rerolls;
            data.dailyAds = AdsToday;
            data.dailyFullCounted = FullCounted;
            data.attendanceClaimed = attendanceClaimed;
            data.attendanceDay = attendanceDay;
            CaptureChallenge(data);
            data.dailyRemoved = removed;
            data.dailyLastRemoved = lastRemoved + 1;
        }

        private static void Copy(int[] from, int[] to)
        {
            for (int i = 0; i < to.Length; i++)
                to[i] = from != null && i < from.Length ? Math.Max(0, from[i]) : 0;
        }

        private static int Bits(int value) => value & ((1 << ChestCount) - 1);

        /// <summary>지금 시각으로 날·주가 바뀌었으면 새로 시작한다. 시각이 뒤로 가면 그대로 둔다. 바뀌었으면 true.</summary>
        public bool Roll(long utcMs)
        {
            int day = DayOf(utcMs);
            if (day <= Day)
                return false;
            Day = day;
            Array.Clear(dailyStats, 0, dailyStats.Length);
            DailyChestsClaimed = 0;
            Rerolls = 0;
            removed = 0;
            lastRemoved = -1;
            AdsToday = 0;
            FullCounted = false;
            onlineCarry = 0d;
            Pick(day);
            int week = WeekOf(day);
            if (week > Week)
            {
                Week = week;
                Array.Clear(weeklyStats, 0, weeklyStats.Length);
                WeeklyChestsClaimed = 0;
                PremiumChestsClaimed = 0;
                Premium = false;
            }
            Version++;
            return true;
        }

        /// <summary>날짜 시드로 무작위 임무 3개를 겹치지 않게 고른다.</summary>
        private void Pick(int day)
        {
            var random = new Random(day * 7919 + 17);
            var pool = new int[RandomPool.Length];
            for (int i = 0; i < pool.Length; i++)
                pool[i] = i;
            for (int i = 0; i < RandomCount; i++)
            {
                int j = i + random.Next(pool.Length - i);
                (pool[i], pool[j]) = (pool[j], pool[i]);
                picks[i] = pool[i];
            }
        }

        /// <summary>온라인 기록을 더한다(오프라인 정산에서는 부르지 않는다).</summary>
        public void Add(DailyStat stat, int amount = 1)
        {
            if (Day < 0 || amount <= 0)
                return;
            int dailyBefore = dailyStats[(int)stat];
            int weeklyBefore = weeklyStats[(int)stat];
            dailyStats[(int)stat] = (int)Math.Min(int.MaxValue, (long)dailyStats[(int)stat] + amount);
            weeklyStats[(int)stat] = (int)Math.Min(int.MaxValue, (long)weeklyStats[(int)stat] + amount);
            AnnounceDone(stat, dailyBefore, weeklyBefore);
            NoteFullDay();
            Version++;
        }

        /// <summary>앱을 화면 앞에 켜 둔 시간. 접속 임무도 여기서 채운다.</summary>
        public void AddOnline(double seconds)
        {
            if (Day < 0 || seconds <= 0d || double.IsNaN(seconds) || double.IsInfinity(seconds))
                return;
            if (dailyStats[(int)DailyStat.Login] == 0)
                Add(DailyStat.Login);
            onlineCarry += Math.Min(seconds, 60d);
            if (onlineCarry < 1d)
                return;
            int whole = (int)onlineCarry;
            onlineCarry -= whole;
            Add(DailyStat.OnlineSeconds, whole);
        }

        private void AnnounceDone(DailyStat stat, int dailyBefore, int weeklyBefore)
        {
            if (TaskCompleted == null)
                return;
            int value = dailyStats[(int)stat];
            for (int i = 0; i < DailyTaskCount; i++)
            {
                DailyTask task = DailyTask(i);
                if (task.Stat == stat && dailyBefore < task.Target && value >= task.Target)
                    TaskCompleted(false, task.Title);
            }
            value = weeklyStats[(int)stat];
            foreach (DailyTask task in WeeklyTasks)
                if (task.Stat == stat && weeklyBefore < task.Target && value >= task.Target)
                    TaskCompleted(true, task.Title);
        }

        private void NoteFullDay()
        {
            if (FullCounted || DailyPoints < ChestCount * ChestStep)
                return;
            FullCounted = true;
            int before = weeklyStats[(int)DailyStat.FullDays]++;
            AnnounceDone(DailyStat.FullDays, int.MaxValue, before);
            FullDayReached?.Invoke();
        }

        public bool DailyDone(int index)
        {
            DailyTask task = DailyTask(index);
            return dailyStats[(int)task.Stat] >= task.Target;
        }

        public bool WeeklyDone(int index) => weeklyStats[(int)WeeklyTasks[index].Stat] >= WeeklyTasks[index].Target;

        public int DailyPoints
        {
            get
            {
                int points = 0;
                for (int i = 0; i < DailyTaskCount; i++)
                    if (DailyDone(i))
                        points += DailyTask(i).Points;
                return points;
            }
        }

        public int WeeklyPoints
        {
            get
            {
                int points = 0;
                for (int i = 0; i < WeeklyTasks.Length; i++)
                    if (WeeklyDone(i))
                        points += WeeklyTasks[i].Points;
                return points;
            }
        }

        public static int ChestPoints(int chest) => (chest + 1) * ChestStep;

        public bool ChestClaimed(bool weekly, int chest) => ((weekly ? WeeklyChestsClaimed : DailyChestsClaimed) & (1 << chest)) != 0;
        public bool PremiumClaimed(int chest) => (PremiumChestsClaimed & (1 << chest)) != 0;

        public bool ChestReady(bool weekly, int chest) =>
            !ChestClaimed(weekly, chest) && (weekly ? WeeklyPoints : DailyPoints) >= ChestPoints(chest);

        public bool PremiumReady(int chest) => Premium && !PremiumClaimed(chest) && WeeklyPoints >= ChestPoints(chest);

        public int ClaimableCount(bool weekly)
        {
            int count = 0;
            for (int chest = 0; chest < ChestCount; chest++)
            {
                if (ChestReady(weekly, chest))
                    count++;
                if (weekly && PremiumReady(chest))
                    count++;
            }
            return count;
        }

        /// <summary>상자를 연다(주간은 프리미엄 줄이 열려 있으면 그 상자도 함께). 보상을 넣고 true.</summary>
        public bool TryClaimChest(CleanupRun run, bool weekly, int chest)
        {
            if (chest < 0 || chest >= ChestCount)
                return false;
            bool any = false;
            if (ChestReady(weekly, chest))
            {
                if (weekly)
                    WeeklyChestsClaimed |= 1 << chest;
                else
                    DailyChestsClaimed |= 1 << chest;
                Grant(run, (weekly ? WeeklyChests : DailyChests)[chest]);
                any = true;
            }
            if (weekly && PremiumReady(chest))
            {
                PremiumChestsClaimed |= 1 << chest;
                Grant(run, PremiumChests[chest]);
                any = true;
            }
            if (any)
                Version++;
            return any;
        }

        /// <summary>받을 수 있는 상자를 모두 연다(주간은 프리미엄 상자 포함). 받은 보상 목록을 돌려준다(12-15 모두 받기).</summary>
        public List<DailyReward> ClaimAllChests(CleanupRun run, bool weekly)
        {
            var granted = new List<DailyReward>();
            for (int chest = 0; chest < ChestCount; chest++)
            {
                bool ready = ChestReady(weekly, chest);
                bool premium = weekly && PremiumReady(chest);
                if (!TryClaimChest(run, weekly, chest))
                    continue;
                if (ready)
                    granted.AddRange((weekly ? WeeklyChests : DailyChests)[chest]);
                if (premium)
                    granted.AddRange(PremiumChests[chest]);
            }
            return granted;
        }

        /// <summary>같은 종류끼리 합친 보상 글 목록("+부품 15"처럼 쓰기 좋게 종류 순서대로).</summary>
        public static List<string> SummedText(CleanupRun run, IEnumerable<DailyReward> rewards)
        {
            var sums = new long[5];
            foreach (DailyReward reward in rewards)
                sums[(int)reward.Kind] += reward.Amount;
            var lines = new List<string>();
            for (int kind = 0; kind < sums.Length; kind++)
                if (sums[kind] > 0)
                    lines.Add(Text(run, new DailyReward((DailyRewardKind)kind, (int)Math.Min(int.MaxValue, sums[kind]))));
            return lines;
        }

        /// <summary>이번 주 프리미엄 줄을 셀로 연다.</summary>
        public bool TryUnlockPremium(CleanupWallet wallet)
        {
            if (Premium || Week < 0 || !wallet.TrySpendCells(PremiumWeeklyCells))
                return false;
            Premium = true;
            Version++;
            return true;
        }

        /// <summary>다음 교체 값(셀). 오늘 무료가 남았으면 0.</summary>
        public int RerollCost => Rerolls < FreeRerolls ? 0 : CleanupPrices.MissionRerollCells;

        public bool CanReroll(int slot) => slot >= 0 && slot < RandomCount && !DailyDone(FixedTasks.Length + slot);

        /// <summary>무작위 임무 하나를 지금 보이지 않는 후보로 바꾼다. 채운 임무는 바꾸지 않는다.</summary>
        public bool TryReroll(int slot, CleanupWallet wallet)
        {
            if (Day < 0 || !CanReroll(slot))
                return false;
            int cost = RerollCost;
            if (cost > 0 && wallet.Cells < cost)
                return false;
            // 지금 보이는 임무와 오늘 빼낸 임무는 후보에서 뺀다(AND-T21). 후보가 다 떨어지면
            // 빼낸 기록을 비우되 방금 전에 빼낸 임무만은 계속 뺀다.
            int old = picks[slot];
            int blocked = removed | (1 << old);
            var candidates = Candidates(blocked);
            bool exhausted = candidates.Count == 0;
            if (exhausted)
            {
                blocked = (1 << old) | (lastRemoved >= 0 ? 1 << lastRemoved : 0);
                candidates = Candidates(blocked);
                if (candidates.Count == 0)
                    candidates = Candidates(1 << old);
            }
            if (candidates.Count == 0 || (cost > 0 && !wallet.TrySpendCells(cost)))
                return false;
            var random = new Random(Day * 31 + Rerolls * 977 + slot);
            picks[slot] = candidates[random.Next(candidates.Count)];
            removed = (exhausted ? 0 : removed) | 1 << old;
            lastRemoved = old;
            Rerolls++;
            NoteFullDay();
            Version++;
            return true;
        }

        private System.Collections.Generic.List<int> Candidates(int blocked)
        {
            var list = new System.Collections.Generic.List<int>();
            for (int i = 0; i < RandomPool.Length; i++)
                if (Array.IndexOf(picks, i) < 0 && (blocked & (1 << i)) == 0)
                    list.Add(i);
            return list;
        }

        public bool AdAvailable => Day >= 0 && AdsToday < AdsPerDay;
        public DailyReward NextAdReward => AdRewards[Math.Min(AdsToday, AdsPerDay - 1)];

        /// <summary>일일 추가 보상을 받는다(광고를 다 봤거나 광고 패스). 하루 5번.</summary>
        public bool TryClaimAd(CleanupRun run)
        {
            if (!AdAvailable)
                return false;
            DailyReward reward = AdRewards[AdsToday];
            AdsToday++;
            Grant(run, new[] { reward });
            Version++;
            return true;
        }

        /// <summary>지금 챕터 일반 스테이지 하나의 적립 칩(챕터 번호, 최소 1). 보상 칩은 이 배수다.</summary>
        public static int ChipUnit(CleanupRun run) => Math.Max(1, run.Info.RewardChapter);

        public static void Grant(CleanupRun run, DailyReward[] rewards)
        {
            foreach (DailyReward reward in rewards)
                switch (reward.Kind)
                {
                    case DailyRewardKind.ScrapMinutes:
                        run.GrantScrap(run.ScrapForMinutes(reward.Amount));
                        break;
                    case DailyRewardKind.Parts:
                        run.GrantMissionReward(MissionReward.Parts, reward.Amount);
                        break;
                    case DailyRewardKind.RunChips:
                        run.GrantRunChips(reward.Amount * ChipUnit(run));
                        break;
                    case DailyRewardKind.Fragments:
                        run.Wallet.AddFragments(reward.Amount);
                        break;
                    case DailyRewardKind.Cells:
                        run.Wallet.AddCells(reward.Amount);
                        break;
                }
        }

        /// <summary>보상 한 줄 글("고철 30분", "적립 칩 6").</summary>
        public static string Text(CleanupRun run, DailyReward reward) => reward.Kind switch
        {
            DailyRewardKind.ScrapMinutes => reward.Amount % 60 == 0 ? $"{UiIcons.Scrap} {reward.Amount / 60}시간분" : $"{UiIcons.Scrap} {reward.Amount}분",
            DailyRewardKind.Parts => UiIcons.Parts(reward.Amount),
            DailyRewardKind.RunChips => UiIcons.RunChips((double)reward.Amount * ChipUnit(run)),
            DailyRewardKind.Fragments => UiIcons.Fragments(reward.Amount),
            _ => UiIcons.Cells(reward.Amount)
        };

        public static string Text(CleanupRun run, DailyReward[] rewards)
        {
            var parts = new string[rewards.Length];
            for (int i = 0; i < rewards.Length; i++)
                parts[i] = Text(run, rewards[i]);
            return string.Join("\n", parts);
        }

        /// <summary>진행 글. 켜 두기는 분으로 보여 준다.</summary>
        public static string Progress(DailyTask task, int value)
        {
            int shown = Math.Min(value, task.Target);
            return task.Stat == DailyStat.OnlineSeconds
                ? $"{shown / 60}분 / {task.Target / 60}분"
                : $"{CleanupNumber.Format(shown)} / {CleanupNumber.Format(task.Target)}";
        }

        /// <summary>다음 초기화까지 남은 시간(초).</summary>
        public static double SecondsToNextDay(long utcMs) => (DayMs - (utcMs % DayMs + DayMs) % DayMs) / 1000d;

        public static double SecondsToNextWeek(long utcMs)
        {
            int day = DayOf(utcMs);
            int nextWeekDay = (WeekOf(day) + 1) * 7 - 3;
            return (nextWeekDay * (double)DayMs - utcMs) / 1000d;
        }
    }
}
