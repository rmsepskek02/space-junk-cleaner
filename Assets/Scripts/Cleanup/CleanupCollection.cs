using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal enum CollectionGroup { Common, Destination, Boss }

    /// <summary>도감 한 칸. Id는 저장에 쓰는 고정 문자열이라 바꾸지 않는다.</summary>
    internal sealed class CollectionEntry
    {
        public string Id;
        public CollectionGroup Group;
        public string Name;
        public string Description;
        /// <summary>목적지 대형 잔해와 보스가 나오는 챕터. 어디서나 나오는 것은 0.</summary>
        public int Chapter;
        /// <summary>나오는 곳(못 만난 칸에 보인다).</summary>
        public string Place;
        public Func<Sprite> Art;
    }

    /// <summary>저장하는 도감 한 줄. 치운 적이 있는 것만 적는다.</summary>
    [Serializable]
    internal struct CollectionSave
    {
        public string id;
        public int count;
        public int claimed;
    }

    /// <summary>
    /// 잔해 도감(12-26, 첫 출시에는 넣지 않음). 치운 잔해와 이긴 보스를 종류별로 세고, 단계마다 외형 조각을 준다.
    /// 온라인과 오프라인 모두 <see cref="CleanupCombat"/>의 같은 자리에서 센다. 전투 능력치에는 영향이 없다. 수치는 임시 값이다.
    /// </summary>
    internal sealed class CleanupCollection
    {
        public const int StepCount = 3;
        /// <summary>소형·금속·대형 잔해의 그림 수. 그림 배열(CleanupArt)과 같아야 한다.</summary>
        public const int Variants = 3;
        public static readonly string[] GroupNames = { "어디서나", "목적지 잔해", "보스" };

        private static readonly int[][] Targets =
        {
            new[] { 1, 1_000, 100_000 },
            new[] { 1, 100, 10_000 },
            new[] { 1, 10, 200 },
        };
        private static readonly int[] Fragments = { 2, 5, 10 };

        private static List<CollectionEntry> all;
        private static Dictionary<string, int> byId;
        private static Dictionary<string, int> bySprite;
        private static int fuelIndex, crateIndex, dataChipIndex, firstBoss;

        private readonly int[] counts = new int[All.Count];
        private readonly int[] claimed = new int[All.Count];
        // 지금 스테이지의 대형 잔해가 도감의 어느 칸인지(없으면 -1). 스테이지가 바뀔 때만 다시 찾는다.
        private int heavyStage;
        private int heavyLayout;
        private int heavyIndex = -1;

        public static IReadOnlyList<CollectionEntry> All => all ??= Build();
        public static int Target(CollectionGroup group, int step) => Targets[(int)group][step];
        public static int Reward(int step) => Fragments[step];

        /// <summary>처음 등록된 칸을 알린다(화면 띠 알림용).</summary>
        public Action<CollectionEntry> Registered;

        private static List<CollectionEntry> Build()
        {
            var list = new List<CollectionEntry>();
            void Common(string id, string name, string text, Func<Sprite> art, string place = "어디서나") => list.Add(new CollectionEntry
            {
                Id = id, Group = CollectionGroup.Common, Name = name, Description = text, Art = art, Place = place
            });
            void Kind(CleanupBalance.DebrisKind kind, string id, params (string Name, string Text)[] variants)
            {
                for (int i = 0; i < variants.Length; i++)
                {
                    int variant = i;
                    Common($"{id}.{i + 1}", variants[i].Name, variants[i].Text, () => CleanupArt.DebrisVariant(kind, variant));
                }
            }

            Kind(CleanupBalance.DebrisKind.Light, "light",
                ("태양전지 조각", "떨어져 나간 뒤에도 햇빛을 받으면 살짝 따뜻해져요."),
                ("찢어진 접시 안테나", "마지막으로 받은 신호는 잡음뿐이었어요."),
                ("빈 보조 탱크", "텅 비었지만 흔들면 소리가 날 것 같아요."));
            Kind(CleanupBalance.DebrisKind.Metal, "metal",
                ("찌그러진 외벽판", "움푹 팬 자국은 작은 운석이 남긴 거예요."),
                ("부러진 연료관", "단단한 이음새 덕분에 여기까지 떠다녔어요."),
                ("뼈대 구조물", "무언가를 떠받치던 튼튼한 뼈대예요."));
            Kind(CleanupBalance.DebrisKind.Heavy, "heavy",
                ("엔진 분사구", "경고 줄무늬가 아직도 선명해요."),
                ("삼중 추진기", "분사구 세 개가 힘을 합쳐 로켓을 밀었어요."),
                ("봉인된 화물 상자", "느낌표 스티커를 붙인 사람은 이유를 적지 않았어요."));
            fuelIndex = list.Count;
            Common("special.fuel", "연료통", "부수면 터져서 옆의 잔해까지 함께 치워 줘요.", () => CleanupArt.DebrisFuel);
            crateIndex = list.Count;
            Common("special.crate", "보급 상자", "무기 부품이 들어 있는 반가운 상자예요.", () => CleanupArt.DebrisCrate);
            dataChipIndex = list.Count;
            Common("special.datachip", "데이터 칩 보관함", "연구에 쓸 기록이 고스란히 남아 있어요.", () => CleanupArt.DebrisDataChip);

            void Place(int chapter, string sprite, string name, string text)
            {
                int first = 0;
                Sprite art = null;
                for (int sub = 1; sub <= CleanupStage.StagesPerChapter && !art; sub++)
                {
                    Sprite heavy = new StageInfo((chapter - 1) * CleanupStage.StagesPerChapter + sub).Definition?.heavyDebris;
                    if (!heavy || heavy.name != sprite)
                        continue;
                    art = heavy;
                    first = sub;
                }
                string zone = new StageInfo(chapter * CleanupStage.StagesPerChapter).ChapterName;
                bySprite[sprite] = list.Count;
                list.Add(new CollectionEntry
                {
                    Id = "place." + sprite, Group = CollectionGroup.Destination, Chapter = chapter, Name = name, Description = text,
                    Place = $"{zone} {chapter}-{first}부터", Art = () => art
                });
            }

            bySprite = new Dictionary<string, int>();
            Place(4, "Debris_MoonLanding_01", "착륙선 다리", "달에 처음 닿았던 착륙선이 두고 간 다리예요.");
            Place(5, "Debris_VenusSensor_01", "금성 대기 감지기", "두꺼운 구름 속을 재던 튼튼한 감지기예요.");
            Place(5, "Debris_VenusPanel_01", "금성 태양전지판", "구름이 너무 짙어 할 일이 별로 없었대요.");
            Place(6, "Debris_MercuryPanel_01", "그을린 내열 패널", "뜨거운 햇빛을 온몸으로 막아 냈어요.");
            Place(6, "Debris_MercuryCase_01", "금박 장비 외함", "반짝이는 금박은 열을 튕겨 내려고 입힌 거예요.");
            Place(7, "Debris_MarsCargo_01", "화성 화물 컨테이너", "붉은 먼지를 뒤집어써서 원래 색을 알 수 없어요.");
            Place(7, "Debris_MarsHull_01", "수송선 외벽", "둥근 창문 너머로 화성이 보였을 거예요.");
            Place(8, "Debris_AsteroidOre_01", "빛나는 광석", "틈새의 결정이 은은하게 빛나요.");
            Place(8, "Debris_AsteroidDrill_01", "부러진 채굴 팔", "소행성보다 먼저 지쳐 버린 드릴이에요.");
            Place(9, "Debris_JupiterAntenna_01", "목성 통신 접시", "거대한 폭풍 소리를 엿듣던 접시예요.");
            Place(9, "Debris_JupiterCapsule_01", "관측 캡슐", "목성의 줄무늬를 가장 가까이에서 봤어요.");
            Place(10, "Debris_SaturnIce_01", "고리 얼음덩이", "토성 고리에서 떨어져 나온 차가운 조각이에요.");
            Place(10, "Debris_SaturnMinerArm_01", "얼음 집게 팔", "얼음을 집으려다 그대로 멈췄어요.");
            Place(11, "Debris_SaturnTruss_01", "관측소 지지대", "폐관측소를 길게 이어 주던 뼈대예요.");
            Place(11, "Debris_SaturnProbe_01", "구름 촬영기", "마지막 사진에는 노란 구름만 가득했어요.");
            Place(12, "Debris_UranusAntenna_01", "기울어진 중계 안테나", "천왕성처럼 옆으로 누워 있어요.");
            Place(12, "Debris_UranusPanel_01", "청록 중계 패널", "천왕성 빛깔을 꼭 닮았어요.");
            Place(13, "Debris_NeptuneHull_01", "외곽 기지 외벽", "태양이 별처럼 작게 보이는 곳을 지켰어요.");
            Place(13, "Debris_NeptuneBuoy_01", "항로 표지등", "먼 길을 온 배를 반겨 주던 불빛이에요.");
            Place(14, "Debris_PlutoProbe_01", "얼어붙은 탐사기", "얼음에 반쯤 묻힌 채 하늘을 보고 있어요.");
            Place(14, "Debris_PlutoCore_01", "얼음 속 시료통", "꺼내 보기도 전에 통째로 얼어 버렸어요.");
            Place(15, "Debris_ArrokothRelay_01", "부서진 중계기", "가장 먼 곳의 소식을 전하던 기계예요.");
            Place(15, "Debris_ArrokothIce_01", "붉은 얼음덩이", "아주 오래전부터 이 색이었대요.");

            firstBoss = list.Count;
            string[] bossTexts =
            {
                "멈추라는 명령을 잊고 계속 돌던 위성이에요.", "보호막만큼은 아직도 말짱했어요.", "마지막까지 수리 드론이 곁을 지켰어요.",
                "달을 다 파낼 때까지 쉬지 않을 셈이었나 봐요.", "구름 아래 풍경을 끝까지 보고 싶어 했어요.", "뜨거운 햇빛에 고장 나 버린 관측 위성이에요.",
                "싣고 가던 짐에 위험한 것도 섞여 있었어요.", "무엇이든 끌어모아 고르는 버릇이 있어요.", "목성 곁을 떠나지 못한 외로운 관측선이에요.",
                "고리의 얼음을 모두 캐려고 했어요.", "문을 닫은 뒤에도 하늘을 살피고 있었어요.", "누구에게 보내는지 모를 신호를 계속 보냈어요.",
                "태양계 끝자락의 불을 지키던 코어예요.", "얼음을 뚫다가 얼음이 되어 버렸어요.", "하나가 멈추면 다른 하나가 다시 깨워 줘요."
            };
            for (int chapter = 1; chapter <= CleanupJourney.FinalChapter; chapter++)
            {
                var stage = new StageInfo(chapter * CleanupStage.StagesPerChapter);
                list.Add(new CollectionEntry
                {
                    Id = "boss." + chapter, Group = CollectionGroup.Boss, Chapter = chapter, Name = CleanupBoss.Name(stage),
                    Description = bossTexts[chapter - 1], Place = $"{stage.ChapterName} {chapter}-{CleanupStage.StagesPerChapter} 보스".TrimStart(),
                    Art = () => CleanupArt.BossArt(stage)
                });
            }
            byId = new Dictionary<string, int>();
            for (int i = 0; i < list.Count; i++)
                byId.Add(list[i].Id, i);
            return list;
        }

        public static int IndexOf(string id) => All.Count > 0 && byId.TryGetValue(id, out int index) ? index : -1;

        /// <summary>저장을 되살린다. beatenBosses는 여행에서 이긴 보스 챕터 수로, 도감이 생기기 전에 이긴 보스도 등록해 준다.</summary>
        public void Restore(CollectionSave[] saved, int beatenBosses)
        {
            Array.Clear(counts, 0, counts.Length);
            Array.Clear(claimed, 0, claimed.Length);
            if (saved != null)
                foreach (CollectionSave line in saved)
                {
                    int index = line.id == null ? -1 : IndexOf(line.id);
                    if (index < 0)
                        continue;
                    counts[index] = Math.Max(0, line.count);
                    claimed[index] = Math.Clamp(line.claimed, 0, Reached(index));
                }
            for (int chapter = 1; chapter <= Math.Min(beatenBosses, CleanupJourney.FinalChapter); chapter++)
                counts[firstBoss + chapter - 1] = Math.Max(1, counts[firstBoss + chapter - 1]);
        }

        public CollectionSave[] Capture()
        {
            var lines = new List<CollectionSave>();
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0)
                    lines.Add(new CollectionSave { id = All[i].Id, count = counts[i], claimed = claimed[i] });
            return lines.ToArray();
        }

        /// <summary>잔해 하나를 치웠다. 보스와 보스전에서만 생기는 잔해(파편·드론·장벽·폭탄·얼음)는 세지 않는다.</summary>
        public void NoteCleared(CleanupRun run, CleanupGrid.Debris debris)
        {
            if (debris.IsBoss || debris.IsFragment || debris.IsDrone || debris.IsBarrier)
                return;
            int index = debris.Special switch
            {
                DebrisSpecial.Fuel => fuelIndex,
                DebrisSpecial.Crate => crateIndex,
                DebrisSpecial.DataChip => dataChipIndex,
                DebrisSpecial.None => Plain(run, debris),
                _ => -1
            };
            if (index >= 0)
                Add(index);
        }

        // 화면이 그림을 고르는 규칙(CleanupPrototype.CreateDebrisView)과 같다.
        private int Plain(CleanupRun run, CleanupGrid.Debris debris)
        {
            if (debris.Kind == CleanupBalance.DebrisKind.Heavy)
            {
                if (heavyStage != run.Stage || heavyLayout != run.LayoutVersion)
                {
                    heavyStage = run.Stage;
                    heavyLayout = run.LayoutVersion;
                    Sprite heavy = run.Info.Definition?.heavyDebris;
                    heavyIndex = heavy && bySprite.TryGetValue(heavy.name, out int found) ? found : -1;
                }
                if (heavyIndex >= 0)
                    return heavyIndex;
            }
            return (int)debris.Kind * Variants + CleanupArt.VariantOf(debris.Origin, Variants);
        }

        /// <summary>보스를 이겼다. 순찰 보스는 빌려 온 원래 챕터의 보스로 센다.</summary>
        public void NoteBoss(int chapter) => Add(firstBoss + CleanupJourney.SourceChapter(chapter) - 1);

        private void Add(int index)
        {
            if (counts[index] == int.MaxValue)
                return;
            if (++counts[index] == 1)
                Registered?.Invoke(All[index]);
        }

        public int Count(int index) => counts[index];
        public int Claimed(int index) => claimed[index];
        public bool IsRegistered(int index) => counts[index] > 0;

        /// <summary>개수를 채운 단계 수(0~3).</summary>
        public int Reached(int index)
        {
            int[] targets = Targets[(int)All[index].Group];
            int step = 0;
            while (step < StepCount && counts[index] >= targets[step])
                step++;
            return step;
        }

        public bool CanClaim(int index) => Reached(index) > claimed[index];

        public bool AnyClaimable
        {
            get
            {
                for (int i = 0; i < counts.Length; i++)
                    if (counts[i] > 0 && CanClaim(i))
                        return true;
                return false;
            }
        }

        public int RegisteredCount(CollectionGroup group)
        {
            int count = 0;
            for (int i = 0; i < counts.Length; i++)
                if (All[i].Group == group && counts[i] > 0)
                    count++;
            return count;
        }

        public static int GroupSize(CollectionGroup group)
        {
            int count = 0;
            foreach (CollectionEntry entry in All)
                if (entry.Group == group)
                    count++;
            return count;
        }

        /// <summary>채운 단계의 외형 조각을 받는다. 받은 조각 수(없으면 0).</summary>
        public int Claim(CleanupRun run, int index)
        {
            int total = 0;
            while (CanClaim(index))
                total += Fragments[claimed[index]++];
            if (total > 0)
                run.Wallet.AddFragments(total);
            return total;
        }

        public int ClaimAll(CleanupRun run)
        {
            int total = 0;
            for (int i = 0; i < counts.Length; i++)
                total += Claim(run, i);
            return total;
        }
    }
}
