using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpaceJunkCleaner
{
    [Serializable]
    internal sealed class CleanupSaveData
    {
        public int version;
        // 0은 챕터별 배치 도입 전의 공통 격자다.
        public int layoutVersion;
        public long savedAtUtcMs;
        public Vector2Int cell;
        public Vector2Int[] removed;
        public CleanupWeapon weapon;
        public bool pulseUnlocked;
        public bool focusedUnlocked;
        public int ownedWeapons;
        public CleanupWeapon[] auxiliary;
        public bool autoDraw;
        public int drawSeed;
        // 형식 7(F7). 무기 부품, 보조 무기 종류 × 레벨 보유 수(형식 9부터 무기 수 × 30, 12-14부터 9종, 12-26부터 12종, 그 전은 5 × D~S), 자동 합성, 뽑은 횟수.
        public int parts;
        public int[] weaponCopies;
        // 임무(11-29). 누적 기록, 받은 안내 임무(비트), 반복 임무 단계. 빠지면 0이라 형식 번호를 올리지 않는다.
        public int[] missionStats;
        public long missionClaimed;
        public int[] missionTiers;
        public bool autoMerge;
        public int drawCount;
        // 형식 11(12-14). 튜토리얼 말풍선에서 본 안내(비트, HintKind 순서).
        public int hintsSeen;
        // 형식 11(12-14). 외형: 장착한 색상·문양·무늬·오라 이름(CosmeticKind 순서)과 개발 빌드에서 얻은 유료 외형.
        // 비어 있으면 기본 외형이다. 유료 소유권은 결제 연결 때 서버 기록으로 옮기고 개발용 목록은 버린다.
        public string[] cosmetics;
        public string[] devCosmetics;
        // 형식 11(12-14 재화). 에너지 셀·외형 조각 잔액, 셀·조각으로 산 외형 이름, 출격 부스터 남은 시간(초).
        // 빠지면 0이라 형식 번호를 올리지 않는다. 결제로 산 셀의 서버 기록은 Codex의 결제 작업에서 맞춘다.
        // 일일·주간 임무(12-14 2단계). 날(UTC 일수)·주 번호, 기록, 무작위 임무, 연 상자(비트), 프리미엄, 교체·추가 보상 횟수.
        public int dailyDay;
        public int weeklyWeek;
        public int[] dailyStats;
        public int[] weeklyStats;
        public int[] dailyPicks;
        public int dailyChests;
        public int weeklyChests;
        public int premiumChests;
        public bool weeklyPremium;
        public int dailyRerolls;
        public int dailyAds;
        public bool dailyFullCounted;
        // 오늘 교체로 빼낸 무작위 임무(후보 번호 비트)와 마지막으로 빼낸 임무(+1, 없으면 0). 빼낸 임무가 다시 나오지 않게 한다(AND-T21).
        public int dailyRemoved;
        public int dailyLastRemoved;
        // 7일 출석부(12-26). 이번 판에서 받은 칸 수(0~7)와 마지막으로 받은 날(UTC 일수). 빠지면 0이라 1일부터 시작한다.
        public int attendanceClaimed;
        public int attendanceDay;
        // 보스 도전(12-26). 오늘의 도전을 정한 날(UTC 일수), 보스 챕터(0 = 아직 없음), 조건, 보상을 받은 횟수.
        public int challengeDay;
        public int challengeChapter;
        public int challengeRule;
        public int challengeWins;
        // 잔해 도감(12-26)에서 받은 단계. 개수는 debrisCounts에 있다.
        public CollectionSave[] collection;
        // 떠돌이 손님(12-26). 마지막 손님 뒤로 켜 둔 시간(초). 만난 횟수는 debrisCounts에 있다.
        public double visitorSeconds;
        // 치운 잔해의 종류별 개수(12-26). 치운 적이 있는 종류만 적는다.
        public DebrisCount[] debrisCounts;
        // 반복 청소 상자·보관함 게이지(0~3, 12-14 3단계).
        // 업적(12-15). 받은 업적 이름, 단 칭호 업적 이름(없으면 빈 값).
        public string[] achievements;
        public string title;
        public int crateCharge;
        public int chipCharge;
        public int energyCells;
        public int cosmeticFragments;
        public string[] boughtCosmetics;
        public double boostSeconds;
        // 형식 4. 스테이지 진행과 상한 없는 업그레이드, 큰 수 고철.
        public int stage;
        public double scrapValue;
        public int[] upgrades;
        // 형식 5. 귀환과 영구 연구.
        public int runChips;
        public int chips;
        public int[] research;
        public bool autoUpgradeOn;
        public int bestStage;
        public int returns;
        // 형식 11(12-15). 마지막으로 고른 워프 출발 챕터(0 = 아직 없음).
        public int warpChapter;
        // 형식 11(12-15). 설정 창 저장 초기화 횟수. 클라우드에서 이 값이 큰 쪽(다른 기기에서 초기화한 진행)을 우선한다.
        public int resetCount;
        // 형식 11(12-15). 무기·외형 프리셋. 칸 수(0이면 기본 2칸), 무기 프리셋(칸마다 보조 슬롯 2칸, 빈 칸은 −1),
        // 외형 프리셋(칸마다 외형 4종 id + 칭호, 빈 칸은 첫 값이 ""), 보스용 칸(1부터, 0 = 없음),
        // 보스용으로 바꾸기 직전 장착(보스전 도중 저장해도 끝나면 돌린다).
        public int weaponPresetSlots;
        public int cosmeticPresetSlots;
        public int[] weaponPresets;
        public string[] cosmeticPresets;
        public int bossPreset;
        public bool bossReturnActive;
        public int[] bossReturn;
        // 12-15 목적지 보스 패턴. 첫 만남 설명을 본 패턴(BossKind 비트).
        public int bossPatternsSeen;
        // 보스 전환과 반복 청소 상태.
        public bool farming;
        public bool upgradedSinceFail;
        public double failedBossDamage;
        public double bossFailWaitSeconds;
        public int runCleared;
        // 형식 13(12-25). 태양계 순찰 단계(없으면 0). stage·bestStage·runCleared는 여행 스테이지만 센다.
        // 순찰 값이 있으면 stage·runCleared는 그 버전의 마지막 여행 스테이지다. bestStage는 여행 최고 기록이고(여정을 마치면
        // 마지막 스테이지 + 1), 출시 버전은 순찰에 들어가면 13-5로 적었다(CleanupJourney.JourneyBest가 읽는다). 코드는 아래 이어진 번호로 읽고 쓴다.
        public int patrolStage;
        public int bestPatrolStage;
        public int runPatrolCleared;
        // 형식 1~3. 단일 480개 구역 시절 값이며 이행할 때만 읽는다.
        public int sector;
        public int scrap;
        public int laserLevel;

        /// <summary>지금 스테이지의 이어진 번호(여행 다음에 순찰). 저장하지 않는다.</summary>
        public int StageIndex
        {
            get => CleanupJourney.Join(stage, patrolStage);
            set => (stage, patrolStage) = CleanupJourney.Split(value);
        }

        /// <summary>최고 스테이지의 이어진 번호. 순찰 번호를 넣으면 여정을 모두 마친 기록이 된다.</summary>
        public int BestIndex
        {
            get => CleanupJourney.Join(bestStage, bestPatrolStage);
            set => (bestStage, bestPatrolStage) = CleanupJourney.IsPatrol(value)
                ? (CleanupJourney.FinalStage + 1, CleanupJourney.PatrolStep(value)) : (value, 0);
        }

        /// <summary>이번 회차에 깬 스테이지의 이어진 번호.</summary>
        public int RunClearedIndex
        {
            get => CleanupJourney.Join(runCleared, runPatrolCleared);
            set => (runCleared, runPatrolCleared) = CleanupJourney.Split(value);
        }
    }

    internal sealed class CleanupSave
    {
        public const int Version = CleanupSaveCodec.Version;
        private readonly string path;
        private bool loadedBackup;

        public CleanupSave(string directory) => path = Path.Combine(directory, "cleanup-progress.json");

        public bool HasFiles => File.Exists(path) || File.Exists(path + ".bak");

        internal void DeleteFiles()
        {
            File.Delete(path + ".tmp");
            File.Delete(path + ".bak");
            File.Delete(path);
            loadedBackup = false;
        }

        /// <summary>저장을 읽어 최신 형식으로 맞춘다. 본 파일이 없거나 깨졌으면 백업을 읽는다.</summary>
        public CleanupSaveData Load()
        {
            CleanupSaveData data = Read(path);
            if (data != null)
                return data;

            data = Read(path + ".bak");
            loadedBackup = data != null;
            return data;
        }

        public bool Write(CleanupRun run, CleanupGrid grid, List<Vector2Int> removed, Vector2Int cell, long savedAt)
        {
            return Write(Capture(run, grid, removed, cell, savedAt));
        }

        public static CleanupSaveData Capture(CleanupRun run, CleanupGrid grid, List<Vector2Int> removed, Vector2Int cell, long savedAt)
        {
            bool restartBoss = run.InBossFight && grid.HasBoss;
            var data = new CleanupSaveData
            {
                version = Version,
                layoutVersion = run.LayoutVersion,
                savedAtUtcMs = savedAt,
                cell = restartBoss ? run.Info.StartCell : cell,
                removed = restartBoss ? Array.Empty<Vector2Int>() : SavedRemovals(run, grid, removed),
                ownedWeapons = run.OwnedWeapons,
                auxiliary = new[] { run.WeaponAt(1), run.WeaponAt(2) },
                autoDraw = run.AutoDraw,
                drawSeed = run.DrawSeed,
                parts = run.Parts,
                weaponCopies = run.WeaponCopies,
                missionStats = run.Missions.Stats,
                missionClaimed = run.Missions.ClaimedGuides,
                missionTiers = run.Missions.Tiers,
                hintsSeen = run.Hints.Seen,
                cosmetics = run.Wardrobe.EquippedIds(),
                devCosmetics = run.Wardrobe.DevOwnedIds(),
                boughtCosmetics = run.Wardrobe.BoughtIds(),
                achievements = run.Achievements.ClaimedIds(),
                title = run.Achievements.Title ?? "",
                collection = run.Collection.Capture(),
                visitorSeconds = run.Visitors.Seconds,
                debrisCounts = run.DebrisCounts.Capture(),
                crateCharge = run.CrateCharge,
                chipCharge = run.ChipCharge,
                energyCells = run.Wallet.Cells,
                cosmeticFragments = run.Wallet.Fragments,
                boostSeconds = run.BoostSeconds,
                autoMerge = run.AutoMerge,
                drawCount = run.DrawCount,
                StageIndex = run.Stage,
                scrapValue = run.Scrap,
                upgrades = run.Upgrades.Levels,
                runChips = run.RunChips,
                chips = run.Chips,
                research = run.Research.Levels,
                autoUpgradeOn = run.AutoUpgradeOn,
                bestStage = run.JourneyBest,
                bestPatrolStage = CleanupJourney.PatrolStep(run.BestStage),
                returns = run.Returns,
                warpChapter = run.WarpChapter,
                resetCount = run.ResetCount,
                farming = run.Farming,
                upgradedSinceFail = run.UpgradedSinceFail,
                failedBossDamage = run.FailedBossDamage,
                bossFailWaitSeconds = run.BossFailWaitSeconds,
                RunClearedIndex = run.RunCleared
            };
            run.Daily.Capture(data);
            run.Presets.Capture(data);
            data.bossReturnActive = run.BossLoadoutActive;
            data.bossReturn = run.BossReturnLoadout;
            data.bossPatternsSeen = run.BossPatternsSeen;
            return data;
        }

        public bool Write(CleanupSaveData data)
        {
            string pending = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(pending, CleanupSaveCodec.Encode(data));
                if (File.Exists(path))
                    File.Replace(pending, path, loadedBackup ? null : path + ".bak");
                else
                    File.Move(pending, path);
                loadedBackup = false;
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                Debug.LogWarning($"Could not save cleanup progress. {error.Message}");
                return false;
            }
        }

        private static Vector2Int[] SavedRemovals(CleanupRun run, CleanupGrid grid, List<Vector2Int> removed)
        {
            if (!run.InBossFight)
                return removed.ToArray();

            // 격파한 보스와 원래 잔해는 유지한다. 일시적으로 떨어진 파편은 새 배치에 존재하지 않는다.
            CleanupGrid initial = CleanupStage.Build(run.Stage, run.LayoutVersion);
            var seen = new HashSet<Vector2Int>();
            var result = new List<Vector2Int>();
            foreach (Vector2Int coordinate in removed)
                if (initial.ContainsDebris(coordinate) && initial.OriginAt(coordinate) == coordinate &&
                    seen.Add(coordinate))
                    result.Add(coordinate);
            // 분열한 보스는 작은 보스 칸으로 적혀 처음 배치의 보스 칸과 다르다. 다 부쉈으면 처음 보스를 치운 것으로 적는다.
            if (!grid.HasBoss)
                foreach (Vector2Int part in initial.BossParts)
                    if (seen.Add(part))
                        result.Add(part);
            return result.ToArray();
        }

        private static CleanupSaveData Read(string file)
        {
            if (!File.Exists(file))
                return null;

            try
            {
                return Decode(File.ReadAllText(file));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"Could not read cleanup progress. {error.Message}");
            }

            return null;
        }

        public static CleanupSaveData Decode(string json) => CleanupSaveCodec.Decode(json);
    }
}
