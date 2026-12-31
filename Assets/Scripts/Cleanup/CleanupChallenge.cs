using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>보스 도전의 오늘 조건. 저장에 숫자로 적으므로 값을 바꾸지 않고 뒤에 붙인다.</summary>
    internal enum ChallengeRule { HalfTime = 0, Shield = 1, Rampage = 2, LaserOff = 3 }

    internal enum ChallengeLevel { Easy = 0, Normal = 1, Hard = 2 }

    /// <summary>도전 한 판의 보스. 모습과 공격은 오늘의 보스, 난이도(파편 체력 포함)는 지금까지 이긴 가장 센 보스를 따른다.</summary>
    internal sealed class ChallengeFight
    {
        public ChallengeFight(int chapter, ChallengeRule rule, ChallengeLevel level, StageInfo hardest)
        {
            Rule = rule;
            Level = level;
            Stage = new StageInfo(chapter * CleanupStage.StagesPerChapter, level: hardest.Level);
            Health = Math.Ceiling(CleanupStage.BossStats(hardest).Health * CleanupChallenge.LevelHealth(level) * CleanupChallenge.RuleHealth(rule));
        }

        public ChallengeRule Rule { get; }
        public ChallengeLevel Level { get; }
        public StageInfo Stage { get; }
        public double Health { get; }
    }

    /// <summary>
    /// 보스 도전(12-26, 첫 출시에는 넣지 않음). 이미 이긴 보스와 날마다 다른 조건으로 다시 싸운다.
    /// 원래 진행을 복사한 별도의 <see cref="CleanupRun"/>으로 싸우므로 도전 중의 고철·임무 기록은 원래 진행에 남지 않는다.
    /// 수치는 모두 임시 값이다.
    /// </summary>
    internal static class CleanupChallenge
    {
        /// <summary>하루에 보상을 주는 승리 수. 도전 횟수에는 제한이 없다.</summary>
        public const int RewardsPerDay = 3;
        public static readonly int RuleCount = Enum.GetValues(typeof(ChallengeRule)).Length;
        public static readonly int LevelCount = Enum.GetValues(typeof(ChallengeLevel)).Length;

        /// <summary>빌려주는 강화에 쓰는 고철. 가장 센 보스 스테이지 하나를 치운 고철의 배수.
        /// 그 앞까지 한 번씩 치우면 약 6배이고, 귀환 직후에도 쉬움을 이기도록 측정해 늘렸다(12-26 Plan).</summary>
        public const double LentStages = 15d;

        private static readonly DailyReward[][] Rewards =
        {
            new[] { new DailyReward(DailyRewardKind.Fragments, 2), new DailyReward(DailyRewardKind.Parts, 1) },
            new[] { new DailyReward(DailyRewardKind.Fragments, 4), new DailyReward(DailyRewardKind.Parts, 2) },
            new[] { new DailyReward(DailyRewardKind.Fragments, 6), new DailyReward(DailyRewardKind.Parts, 3) },
        };

        public static DailyReward[] RewardsFor(ChallengeLevel level) => Rewards[(int)level];

        public static string Name(ChallengeLevel level) => level switch
        {
            ChallengeLevel.Easy => "쉬움",
            ChallengeLevel.Normal => "보통",
            _ => "어려움"
        };

        public static string Name(ChallengeRule rule) => rule switch
        {
            ChallengeRule.HalfTime => "시간 절반",
            ChallengeRule.Shield => "보호막 추가",
            ChallengeRule.Rampage => "막판 폭주",
            _ => "레이저 고장"
        };

        public static string Explain(ChallengeRule rule) => rule switch
        {
            ChallengeRule.HalfTime => "제한시간이 절반이에요. 대신 보스 체력이 적어요.",
            ChallengeRule.Shield => "보스가 보호막을 켰다 껐다 해요. 켜진 동안 피해가 줄어요.",
            ChallengeRule.Rampage => $"남은 시간 {CleanupBoss.RampageSeconds:0}초부터 보스가 체력을 회복해요.",
            _ => "기본 레이저를 쏠 수 없어요. 보조 무기로만 싸워요."
        };

        /// <summary>귀환 직후(내 강화 없음)에 쉬움은 거의 이기고 보통은 대부분 이기며 어려움은 가끔 이기는 값(12-26 측정).</summary>
        public static double LevelHealth(ChallengeLevel level) => level switch
        {
            ChallengeLevel.Easy => 0.35d,
            ChallengeLevel.Normal => 0.55d,
            _ => 0.9d
        };

        /// <summary>조건 때문에 어려워지는 만큼 보스 체력을 줄인다.</summary>
        public static double RuleHealth(ChallengeRule rule) => rule switch
        {
            ChallengeRule.HalfTime => 0.55d,
            ChallengeRule.Shield => 0.8d,
            ChallengeRule.Rampage => 0.8d,
            _ => 0.7d
        };

        /// <summary>조건으로 더해지는 보스 공격. 없으면 null.</summary>
        public static BossKind? ExtraPattern(ChallengeRule rule) => rule switch
        {
            ChallengeRule.Shield => BossKind.Station,
            ChallengeRule.Rampage => BossKind.Rampage,
            _ => null
        };

        /// <summary>그 보스에 쓸 수 있는 조건인가. 이미 쓰는 공격은 더하지 않고, 무기를 얼리거나 막거나 자주 맞혀야 하는 보스에게 레이저까지 끄지는 않는다. 시간을 벌며 싸우는 보스의 시간은 반으로 줄이지 않는다.</summary>
        public static bool Fits(ChallengeRule rule, int chapter)
        {
            BossKind? banned = rule == ChallengeRule.LaserOff ? BossKind.Freeze
                : rule == ChallengeRule.HalfTime ? BossKind.DustBelt : ExtraPattern(rule);
            if (banned == null)
                return true;
            foreach (BossKind pattern in CleanupBoss.Patterns(new StageInfo(chapter * CleanupStage.StagesPerChapter)))
                if (pattern == banned || (rule == ChallengeRule.LaserOff && pattern is BossKind.IceShell or BossKind.CloudCoat))
                    return false;
            return true;
        }

        /// <summary>오늘의 보스(챕터)와 조건을 날짜로 고른다. beaten은 보스를 이긴 챕터 수(1 이상), last는 앞서 나온 챕터.</summary>
        public static (int Chapter, ChallengeRule Rule) Pick(int day, int beaten, int last, bool hasAuxiliary)
        {
            var random = new System.Random(day * 6173 + 41);
            bool skipLast = beaten > 1 && last >= 1 && last <= beaten;
            int chapter = 1 + random.Next(skipLast ? beaten - 1 : beaten);
            if (skipLast && chapter >= last)
                chapter++;
            var rules = new List<ChallengeRule>();
            for (int i = 0; i < RuleCount; i++)
            {
                var rule = (ChallengeRule)i;
                if (Fits(rule, chapter) && (hasAuxiliary || rule != ChallengeRule.LaserOff))
                    rules.Add(rule);
            }
            return (chapter, rules[random.Next(rules.Count)]);
        }

        /// <summary>지금까지 이긴 가장 센 보스 스테이지. 여행과 순찰 가운데 난이도 번호가 높은 쪽. 첫 보스 전이면 1-5.</summary>
        public static StageInfo HardestBoss(CleanupRun run)
        {
            int journey = LastBoss(Math.Min(run.JourneyBest, CleanupJourney.FinalStage + 1));
            int best = LastBoss(run.BestStage);
            return new StageInfo(CleanupJourney.Level(best) > CleanupJourney.Level(journey) ? best : journey);
        }

        private static int LastBoss(int best) =>
            Math.Max(1, (best - 1) / CleanupStage.StagesPerChapter) * CleanupStage.StagesPerChapter;

        /// <summary>빌려주는 강화 레벨. 가장 센 보스 앞까지 모을 만한 고철로 싼 것부터 산다.</summary>
        public static int[] LentUpgrades(StageInfo hardest, double scrapMultiplier)
        {
            double total = 0d;
            foreach (var entry in CleanupStage.Build(hardest.Index).DebrisCells)
                total += entry.Value.Reward;
            var upgrades = new CleanupUpgrades();
            upgrades.BuyCheapestUntilBroke(total * LentStages * scrapMultiplier);
            return upgrades.Levels;
        }

        /// <summary>보스만 있는 도전 맵.</summary>
        public static CleanupGrid Build(ChallengeFight fight)
        {
            var grid = new CleanupGrid(fight.Stage.Width, fight.Stage.Height);
            grid.AddBoss(fight.Stage.BossCenter, fight.Health, 0d);
            if (fight.Stage.Boss is { pattern: BossKind.Twin })
                grid.Split(fight.Health / 2d, out _, out _);
            return grid;
        }

        /// <summary>원래 진행의 저장 데이터(복사본)로 도전용 진행을 만든다. 돌려준 진행은 저장하지 않고 버린다.</summary>
        public static CleanupRun StartRun(CleanupSaveData copy, CleanupRun home, ChallengeFight fight, CleanupGrid grid)
        {
            int[] lent = LentUpgrades(HardestBoss(home), home.Research.ScrapMultiplier);
            int[] own = home.Upgrades.Levels;
            for (int i = 0; i < lent.Length; i++)
                lent[i] = Math.Max(lent[i], own[i]);
            copy.upgrades = lent;
            copy.scrapValue = 0d;
            copy.autoDraw = false;
            copy.autoMerge = false;
            copy.autoUpgradeOn = false;
            copy.farming = false;
            copy.removed = Array.Empty<Vector2Int>();
            copy.StageIndex = fight.Stage.Index;
            copy.layoutVersion = fight.Stage.LayoutVersion;
            return new CleanupRun(copy, grid.Remaining, fight);
        }
    }

    /// <summary>오늘의 도전(보스, 조건, 보상을 받은 횟수). 날은 일일 임무와 같은 시각에 바뀐다.</summary>
    internal sealed partial class CleanupDaily
    {
        private int challengeDay;

        /// <summary>오늘의 보스 챕터. 아직 보스를 이긴 적이 없으면 0.</summary>
        public int ChallengeChapter { get; private set; }
        public ChallengeRule ChallengeRule { get; private set; }
        public int ChallengeWins { get; private set; }
        /// <summary>오늘 이겨서 보상을 더 받을 수 있는 횟수. 0이어도 도전은 계속할 수 있다.</summary>
        public int ChallengeRewardsLeft => CleanupChallenge.RewardsPerDay - ChallengeWins;

        /// <summary>날이 바뀌었거나 첫 보스를 이겼으면 오늘의 도전을 정한다. 새로 정했으면 true.</summary>
        public bool RollChallenge(CleanupRun run)
        {
            int beaten = Math.Min(CleanupJourney.FinalChapter, CleanupWarp.BossClearedChapter(run.JourneyBest));
            if (Day < 0 || beaten < 1 || (ChallengeChapter > 0 && Day <= challengeDay))
                return false;
            (ChallengeChapter, ChallengeRule) = CleanupChallenge.Pick(Day, beaten, ChallengeChapter, run.UnlockedCount > 0);
            challengeDay = Day;
            ChallengeWins = 0;
            Version++;
            return true;
        }

        /// <summary>도전에서 이겼다. 오늘 보상이 남아 있으면 하나 쓰고 true.</summary>
        public bool TakeChallengeReward()
        {
            if (ChallengeChapter < 1 || ChallengeRewardsLeft <= 0)
                return false;
            ChallengeWins++;
            Version++;
            return true;
        }

        private void RestoreChallenge(CleanupSaveData saved)
        {
            bool valid = saved.challengeChapter >= 1 && saved.challengeChapter <= CleanupJourney.FinalChapter &&
                saved.challengeRule >= 0 && saved.challengeRule < CleanupChallenge.RuleCount;
            challengeDay = valid ? saved.challengeDay : 0;
            ChallengeChapter = valid ? saved.challengeChapter : 0;
            ChallengeRule = valid ? (ChallengeRule)saved.challengeRule : ChallengeRule.HalfTime;
            ChallengeWins = valid ? Math.Clamp(saved.challengeWins, 0, CleanupChallenge.RewardsPerDay) : 0;
        }

        private void CaptureChallenge(CleanupSaveData data)
        {
            data.challengeDay = challengeDay;
            data.challengeChapter = ChallengeChapter;
            data.challengeRule = (int)ChallengeRule;
            data.challengeWins = ChallengeWins;
        }
    }
}
