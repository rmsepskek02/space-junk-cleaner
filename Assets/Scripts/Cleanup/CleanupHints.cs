using System;

namespace SpaceJunkCleaner
{
    /// <summary>튜토리얼 말풍선 종류. 저장 비트 순서이므로 뒤에만 붙인다.</summary>
    internal enum HintKind
    {
        Upgrade, BossEntry, BossFail, Draw, AutoDraw, Merge, AutoMerge, Return, Research, Mission, Offline
    }

    /// <summary>
    /// 튜토리얼 말풍선 규칙(12-14 결정). 상황이 처음 생기면 짧은 안내를 한 번씩 보여 준다. 플레이는 멈추지 않는다.
    /// 본 안내는 비트로 저장한다(저장 형식 11). 화면 표시와 닫기는 HUD가 맡고, 여기서는 띄울 안내를 고르기만 한다.
    /// 새 진행은 자동 뽑기·자동 합성이 꺼진 채 시작해, 직접 뽑고 합성해 본 뒤 자동 기능을 알려 준다.
    /// </summary>
    internal sealed class CleanupHints
    {
        public static readonly int Count = Enum.GetValues(typeof(HintKind)).Length;
        /// <summary>자동 뽑기를 알려 주기 전에 직접 뽑아 보는 횟수.</summary>
        public const int ManualDrawsBeforeAuto = 2;

        private bool bossFailPending;

        public CleanupHints(int seen = 0) => Seen = seen & ((1 << Count) - 1);

        public int Seen { get; private set; }

        public bool IsSeen(HintKind kind) => (Seen & (1 << (int)kind)) != 0;

        public void Mark(HintKind kind) => Seen |= 1 << (int)kind;

        /// <summary>
        /// 띄운 안내가 사용자가 보기 전에 다른 창 때문에 닫혔다. 본 것에서 빼 다음 기회에 다시 띄운다(12-15 AND-T05).
        /// </summary>
        public void Interrupted(HintKind kind)
        {
            Seen &= ~(1 << (int)kind);
            if (kind == HintKind.BossFail)
                bossFailPending = true;
        }

        /// <summary>QA용. 본 안내를 모두 지운다.</summary>
        public void Reset()
        {
            Seen = 0;
            bossFailPending = false;
        }

        /// <summary>보스 도전에 실패했다. 아직 실패 안내를 보지 않았으면 다음 기회에 띄운다.</summary>
        public void NoteBossFail()
        {
            if (!IsSeen(HintKind.BossFail))
                bossFailPending = true;
        }

        /// <summary>
        /// 지금 띄울 안내. 없으면 null. 복귀 안내(Offline)는 복귀 요약이 열릴 때 HUD가 따로 띄운다.
        /// claimableMissions는 받을 수 있는 임무 수, merges는 지금까지 합성한 횟수(임무 기록).
        /// </summary>
        public HintKind? Next(CleanupRun run, int claimableMissions)
        {
            if (bossFailPending && !IsSeen(HintKind.BossFail))
                return HintKind.BossFail;
            if (!IsSeen(HintKind.BossEntry) && run.Info.IsBossStage && !run.Farming)
                return HintKind.BossEntry;
            if (!IsSeen(HintKind.Upgrade) && CanBuyAnyUpgrade(run))
                return HintKind.Upgrade;
            if (!IsSeen(HintKind.Return) && run.CanReturn)
                return HintKind.Return;
            if (!IsSeen(HintKind.Research) && run.Returns > 0 && CanBuyAnyResearch(run))
                return HintKind.Research;
            if (!IsSeen(HintKind.Draw) && !run.AutoDraw && run.CanDraw)
                return HintKind.Draw;
            if (!IsSeen(HintKind.AutoDraw) && !run.AutoDraw && run.DrawCount >= ManualDrawsBeforeAuto)
                return HintKind.AutoDraw;
            if (!IsSeen(HintKind.Merge) && !run.AutoMerge && run.MergeableCount > 0)
                return HintKind.Merge;
            if (!IsSeen(HintKind.AutoMerge) && !run.AutoMerge && run.Missions.Stat(MissionStat.Merges) > 0)
                return HintKind.AutoMerge;
            if (!IsSeen(HintKind.Mission) && claimableMissions > 0)
                return HintKind.Mission;
            return null;
        }

        /// <summary>안내를 띄웠다. 본 것으로 표시한다.</summary>
        public void Shown(HintKind kind)
        {
            Mark(kind);
            if (kind == HintKind.BossFail)
                bossFailPending = false;
        }

        /// <summary>
        /// 말풍선 한 줄 최대 글자 수. TMP 기본 규칙은 한글을 글자 단위로 줄바꿈해 낱말이 잘리므로(12-15 AND-T11)
        /// 문구에 직접 줄바꿈을 넣고 한 줄을 이 길이 안으로 맞춘다(말풍선 너비 300, 글자 17). 띄어쓰기는 좁아 세지 않는다.
        /// </summary>
        public const int MaxLineGlyphs = 13;

        public static string Text(HintKind kind) => kind switch
        {
            HintKind.Upgrade => "고철이 모였어요!\n강화로 더 빨리 청소해요.",
            HintKind.BossEntry => "보스 등장!\n시간 안에 부수면\n다음 구역으로 가요.",
            HintKind.BossFail => "강화가 부족했어요.\n앞 스테이지를 청소하며\n강화하면 다시 도전해요.",
            HintKind.Draw => "무기 부품이 모였어요!\n뽑기로 보조 무기를 얻어요.",
            HintKind.AutoDraw => "자동 뽑기를 켜면\n부품이 모일 때마다\n알아서 뽑아요.",
            HintKind.Merge => "같은 레벨 무기 두 개를\n합성하면 한 단계 올라가요.",
            HintKind.AutoMerge => "자동 합성을 켜면\n같은 레벨 무기를\n알아서 합쳐요.",
            HintKind.Return => "연구 칩이 모였어요!\n귀환하면 칩으로\n영구 연구를 해요.",
            HintKind.Research => "연구 칩으로\n영구 강화를 연구해요.",
            HintKind.Mission => "임무 보상을 받을 수 있어요!",
            HintKind.Offline => "앱을 꺼 두어도\n로봇은 계속 청소해요.\n돌아오면 여기서\n결과를 받아요.",
            _ => ""
        };

        /// <summary>
        /// 형식 10 이하 저장을 올릴 때 진행 상태로 이미 지난 안내를 본 것으로 채운다(12-14 결정).
        /// 이전 저장은 자동 뽑기·합성을 쓰던 진행이므로 한 번이라도 뽑았으면 뽑기·합성·자동 안내를 모두 본 것으로 둔다.
        /// </summary>
        public static int FromProgress(CleanupSaveData data)
        {
            var hints = new CleanupHints();
            int Stat(MissionStat stat) =>
                data.missionStats != null && (int)stat < data.missionStats.Length ? data.missionStats[(int)stat] : 0;
            bool upgraded = Stat(MissionStat.Upgrades) > 0 || data.returns > 0;
            if (data.upgrades != null)
                foreach (int level in data.upgrades)
                    upgraded |= level > 0;
            if (upgraded)
                hints.Mark(HintKind.Upgrade);
            if (data.bestStage >= CleanupStage.StagesPerChapter)
                hints.Mark(HintKind.BossEntry);
            if (data.bestStage > CleanupStage.StagesPerChapter)
            {
                hints.Mark(HintKind.BossFail);
                hints.Mark(HintKind.Offline);
            }
            if (data.drawCount > 0 || Stat(MissionStat.Merges) > 0)
            {
                hints.Mark(HintKind.Draw);
                hints.Mark(HintKind.AutoDraw);
                hints.Mark(HintKind.Merge);
                hints.Mark(HintKind.AutoMerge);
            }
            if (data.returns > 0)
            {
                hints.Mark(HintKind.Return);
                hints.Mark(HintKind.Research);
            }
            bool claimed = data.missionClaimed != 0;
            if (data.missionTiers != null)
                foreach (int tier in data.missionTiers)
                    claimed |= tier > 0;
            if (claimed)
                hints.Mark(HintKind.Mission);
            return hints.Seen;
        }

        private static bool CanBuyAnyUpgrade(CleanupRun run)
        {
            for (int i = 0; i < CleanupUpgrades.Count; i++)
            {
                var kind = (UpgradeKind)i;
                if (CleanupUpgrades.LevelCost(kind, run.Upgrades.Level(kind)) <= run.Scrap)
                    return true;
            }
            return false;
        }

        private static bool CanBuyAnyResearch(CleanupRun run)
        {
            for (int i = 0; i < CleanupResearch.Count; i++)
                if (run.CanBuyResearch((ResearchKind)i))
                    return true;
            return false;
        }
    }
}
