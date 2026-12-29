using System;
using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>업적 한 개. 이름(Id)은 저장에 쓰는 고정 문자열이라 바꾸지 않는다.</summary>
    internal sealed class Achievement
    {
        public Achievement(string id, string group, string title, Func<CleanupRun, long> progress, long target,
            int cells, int fragments, string honor = null)
        {
            Id = id;
            Group = group;
            Title = title;
            Progress = progress;
            Target = target;
            Cells = cells;
            Fragments = fragments;
            Honor = honor;
        }

        public string Id { get; }
        public string Group { get; }
        public string Title { get; }
        public Func<CleanupRun, long> Progress { get; }
        public long Target { get; }
        public int Cells { get; }
        public int Fragments { get; }
        /// <summary>받으면 여는 칭호(없으면 null).</summary>
        public string Honor { get; }
    }

    /// <summary>
    /// 업적(12-15 5단계). 누적 기록으로 자연히 달성하는 단계형 목표(성장 업적)와 무기 숙련 임무.
    /// 한 번씩 받고 보상은 에너지 셀·외형 조각, 일부는 칭호를 연다. 칭호는 외형 탭에서 골라 로봇 위에 단다.
    /// 기록은 성장 탭처럼 오프라인 정산에서도 쌓인다. 목록·수치는 임시 값이고 밸런싱에서 정한다.
    /// </summary>
    internal sealed class CleanupAchievements
    {
        public static readonly string[] Groups = { "청소", "보스·여정", "성장", "특수 잔해", "생활", "잔해 도감", "무기 숙련" };

        private static List<Achievement> all;
        public static IReadOnlyList<Achievement> All => all ??= Build();
        private static Dictionary<string, Achievement> byId;

        private readonly HashSet<string> claimed = new();

        public string Title { get; private set; }
        public int Version { get; private set; }

        public static MissionStat WeaponStat(CleanupWeapon weapon) => MissionStat.PulseDebris + ((int)weapon - 1);

        private static long Stat(CleanupRun run, MissionStat stat) => run.Missions.Stat(stat);

        private static void Series(List<Achievement> list, string id, string group, Func<long, string> title,
            Func<CleanupRun, long> progress, (long Target, int Cells, int Fragments, string Honor)[] steps)
        {
            for (int i = 0; i < steps.Length; i++)
                list.Add(new Achievement($"{id}.{i + 1}", group, title(steps[i].Target), progress, steps[i].Target,
                    steps[i].Cells, steps[i].Fragments, steps[i].Honor));
        }

        private static List<Achievement> Build()
        {
            var list = new List<Achievement>();
            Series(list, "debris", "청소", n => $"잔해 {CleanupNumber.Format(n)}개 청소", run => Stat(run, MissionStat.Debris), new[]
            {
                (1_000L, 0, 5, "청소 신입"), (10_000L, 5, 10, (string)null), (100_000L, 10, 20, "우주 청소부"),
                (1_000_000L, 20, 30, null), (10_000_000L, 40, 50, "궤도의 전설"),
            });
            Series(list, "boss", "보스·여정", n => $"보스 {CleanupNumber.Format(n)}회 격파", run => Stat(run, MissionStat.BossKills), new[]
            {
                (10L, 0, 5, (string)null), (50L, 5, 10, "보스 사냥꾼"), (200L, 10, 20, null), (1_000L, 30, 40, "보스 천적"),
            });
            Series(list, "chapter", "보스·여정", n => $"챕터 {n} 도달", run => Math.Min(CleanupJourney.FinalChapter, (run.JourneyBest - 1) / CleanupStage.StagesPerChapter + 1), new[]
            {
                ((long)CleanupJourney.FirstDestinationChapter, 5, 10, "달 착륙"), (8L, 10, 10, (string)null),
                ((long)CleanupJourney.LastPatrolChapter, 20, 20, "해왕성 도달"),
                // 12-26 카이퍼대 업데이트(임시 보상).
                ((long)CleanupJourney.KuiperChapter, 20, 20, "카이퍼대 개척자"),
                // 12-27 카이퍼대 너머(임시 보상).
                ((long)CleanupJourney.LastSolarChapter, 20, 20, "태양계 끝을 본 로봇"),
                // 12-29 답장을 쓴 친구를 만나는 곳(임시 보상).
                ((long)CleanupJourney.FriendChapter, 20, 20, "답장을 받은 로봇"),
                // 12-29 여정의 끝(임시 보상).
                ((long)CleanupJourney.NewHomeChapter, 20, 20, "새 주소를 찾은 로봇"),
            });
            Series(list, "patrol", "보스·여정", n => $"순찰 {n}바퀴 완주", PatrolLaps, new[]
            {
                (1L, 10, 10, "태양계 순찰자"), (3L, 20, 20, (string)null), (10L, 40, 40, "은하 순찰대장"),
            });
            // 12-26 잔해 도감. 묶음 하나를 모두 등록하면 칭호만 준다(조각은 도감 창에서 단계마다 받는다).
            string[] collectors = { "고물 감정사", "잔해 탐험가", "보스 기록가" };
            for (int g = 0; g < collectors.Length; g++)
            {
                var kind = (CollectionGroup)g;
                Series(list, $"collection.{kind.ToString().ToLowerInvariant()}", "잔해 도감", n => $"{CleanupCollection.GroupNames[(int)kind]} {n}종 등록",
                    run => run.Collection.RegisteredCount(kind), new[] { ((long)CleanupCollection.GroupSize(kind), 0, 0, collectors[g]) });
            }
            Series(list, "returns", "성장", n => $"귀환 {CleanupNumber.Format(n)}회", run => run.Returns, new[]
            {
                (5L, 5, 5, (string)null), (20L, 10, 10, "귀환 베테랑"), (100L, 30, 30, null),
            });
            Series(list, "research", "성장", n => $"연구 레벨 합계 {CleanupNumber.Format(n)}", ResearchTotal, new[]
            {
                (10L, 0, 5, (string)null), (50L, 5, 10, "연구원"), (200L, 20, 20, "연구 박사"),
            });
            Series(list, "draws", "성장", n => $"무기 뽑기 {CleanupNumber.Format(n)}회", run => run.DrawCount, new[]
            {
                (10L, 0, 5, (string)null), (100L, 5, 10, null), (500L, 20, 20, "무기 수집가"),
            });
            Series(list, "merges", "성장", n => $"무기 합성 {CleanupNumber.Format(n)}회", run => Stat(run, MissionStat.Merges), new[]
            {
                (10L, 0, 5, (string)null), (100L, 10, 10, "합성 장인"),
            });
            Series(list, "upgrades", "성장", n => $"강화 {CleanupNumber.Format(n)}회", run => Stat(run, MissionStat.Upgrades), new[]
            {
                (100L, 0, 5, (string)null), (1_000L, 5, 10, null), (10_000L, 20, 20, "강화 중독"),
            });
            Series(list, "fuel", "특수 잔해", n => $"연료통 {CleanupNumber.Format(n)}개 터뜨리기", run => Stat(run, MissionStat.Explosions), new[]
            {
                (100L, 0, 5, (string)null), (1_000L, 5, 10, "폭발 전문가"), (10_000L, 20, 20, null),
            });
            Series(list, "crates", "특수 잔해", n => $"상자·보관함 {CleanupNumber.Format(n)}개 열기", run => Stat(run, MissionStat.Crates), new[]
            {
                (50L, 0, 5, (string)null), (500L, 5, 10, "보물 사냥꾼"), (5_000L, 20, 20, null),
            });
            Series(list, "daily", "생활", n => $"일일 100점 {n}일", run => Stat(run, MissionStat.DailyFull), new[]
            {
                (1L, 0, 5, (string)null), (7L, 5, 10, "성실 출근"), (30L, 15, 20, null), (100L, 40, 40, "개근상"),
            });
            Series(list, "cosmetics", "생활", n => $"외형 {n}개 모으기", OwnedCosmetics, new[]
            {
                (10L, 0, 10, (string)null), (20L, 10, 10, null), (40L, 20, 20, "패셔니스타"),
            });
            for (int w = 1; w <= CleanupCombat.AuxiliaryCount; w++)
            {
                var weapon = (CleanupWeapon)w;
                string name = CleanupCombat.Name(weapon);
                MissionStat stat = WeaponStat(weapon);
                Series(list, $"weapon.{weapon.ToString().ToLowerInvariant()}", "무기 숙련", n => $"{CleanupKorean.WithRo(name)} 잔해 {CleanupNumber.Format(n)}개",
                    run => Stat(run, stat), new[]
                    {
                        (100L, 0, 5, (string)null), (1_000L, 5, 5, null), (10_000L, 10, 10, null), (100_000L, 20, 20, $"{name} 명사수"),
                    });
            }
            byId = new Dictionary<string, Achievement>();
            foreach (Achievement achievement in list)
                byId[achievement.Id] = achievement;
            return list;
        }

        private static long PatrolLaps(CleanupRun run) =>
            CleanupJourney.IsPatrol(run.BestStage) ? Math.Max(0, CleanupJourney.PatrolLap(run.BestStage) - 1) : 0;

        private static long ResearchTotal(CleanupRun run)
        {
            long total = 0;
            foreach (int level in run.Research.Levels)
                total += level;
            return total;
        }

        private static long OwnedCosmetics(CleanupRun run)
        {
            long count = 0;
            foreach (CosmeticItem item in CleanupCosmetics.All)
                if (item.Source != CosmeticSource.Base && run.Wardrobe.Owns(item, run.BestStage))
                    count++;
            return count;
        }

        public static Achievement Find(string id)
        {
            _ = All;
            return id != null && byId.TryGetValue(id, out Achievement value) ? value : null;
        }

        public void Restore(CleanupSaveData saved)
        {
            claimed.Clear();
            if (saved?.achievements != null)
                foreach (string id in saved.achievements)
                    if (Find(id) != null)
                        claimed.Add(id);
            string title = saved?.title;
            Title = HonorOwned(title) ? title : null;
        }

        public string[] ClaimedIds()
        {
            var ids = new string[claimed.Count];
            claimed.CopyTo(ids);
            Array.Sort(ids, StringComparer.Ordinal);
            return ids;
        }

        public bool Claimed(Achievement achievement) => claimed.Contains(achievement.Id);

        public MissionState State(CleanupRun run, Achievement achievement) =>
            Claimed(achievement) ? MissionState.Done
            : achievement.Progress(run) >= achievement.Target ? MissionState.Claimable : MissionState.InProgress;

        public int ClaimableCount(CleanupRun run)
        {
            int count = 0;
            foreach (Achievement achievement in All)
                if (State(run, achievement) == MissionState.Claimable)
                    count++;
            return count;
        }

        /// <summary>달성한 업적의 보상(셀·조각)을 받고 칭호를 연다.</summary>
        public bool TryClaim(CleanupRun run, Achievement achievement)
        {
            if (achievement == null || State(run, achievement) != MissionState.Claimable)
                return false;
            claimed.Add(achievement.Id);
            run.Wallet.AddCells(achievement.Cells);
            run.Wallet.AddFragments(achievement.Fragments);
            Version++;
            return true;
        }

        /// <summary>받을 수 있는 업적을 모두 받는다. 같은 묶음의 다음 단계도 채웠으면 이어서 받는다(12-15 모두 받기).</summary>
        public List<Achievement> ClaimAll(CleanupRun run)
        {
            var list = new List<Achievement>();
            for (int guard = 0; guard < 100; guard++)
            {
                bool any = false;
                foreach (Achievement achievement in All)
                    if (TryClaim(run, achievement))
                    {
                        list.Add(achievement);
                        any = true;
                    }
                if (!any)
                    break;
            }
            return list;
        }

        /// <summary>연 칭호(받은 업적의 칭호) 목록, 업적 순서.</summary>
        public List<string> Honors()
        {
            var list = new List<string>();
            foreach (Achievement achievement in All)
                if (achievement.Honor != null && claimed.Contains(achievement.Id))
                    list.Add(achievement.Honor);
            return list;
        }

        public bool HonorOwned(string honor)
        {
            if (string.IsNullOrEmpty(honor))
                return false;
            foreach (Achievement achievement in All)
                if (achievement.Honor == honor && claimed.Contains(achievement.Id))
                    return true;
            return false;
        }

        /// <summary>칭호를 단다. null이면 뗀다.</summary>
        public bool SetTitle(string honor)
        {
            if (honor != null && !HonorOwned(honor))
                return false;
            if (Title == honor)
                return false;
            Title = honor;
            Version++;
            return true;
        }

        /// <summary>업적 탭 목록. 받을 수 있음 → 진행 중(같은 줄 단계는 가장 낮은 것만) → 완료.</summary>
        public List<Achievement> Ordered(CleanupRun run)
        {
            var ready = new List<Achievement>();
            var progress = new List<Achievement>();
            var done = new List<Achievement>();
            var seriesShown = new HashSet<string>();
            foreach (Achievement achievement in All)
            {
                MissionState state = State(run, achievement);
                string series = achievement.Id.Substring(0, achievement.Id.LastIndexOf('.'));
                if (state == MissionState.Claimable)
                    ready.Add(achievement);
                else if (state == MissionState.Done)
                    done.Add(achievement);
                else if (seriesShown.Add(series))
                    progress.Add(achievement);
            }
            ready.AddRange(progress);
            ready.AddRange(done);
            return ready;
        }

        public static string RewardText(Achievement achievement, bool skipCells = false, bool skipFragments = false)
        {
            var parts = new List<string>();
            if (achievement.Cells > 0 && !skipCells)
                parts.Add(UiIcons.Cells(achievement.Cells));
            if (achievement.Fragments > 0 && !skipFragments)
                parts.Add(UiIcons.Fragments(achievement.Fragments));
            if (achievement.Honor != null)
                parts.Add($"칭호 「{achievement.Honor}」");
            return string.Join(" · ", parts);
        }
    }
}
