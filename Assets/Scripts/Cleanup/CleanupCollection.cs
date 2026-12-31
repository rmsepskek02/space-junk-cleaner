using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal enum CollectionGroup { Common, Destination, Boss, Visitor }

    /// <summary>도감 한 칸. Id는 저장에 쓰는 고정 문자열이라 바꾸지 않는다.</summary>
    internal sealed class CollectionEntry
    {
        public string Id;
        public CollectionGroup Group;
        public string Name;
        public string Description;
        /// <summary>목적지 대형 잔해와 보스가 나오는 챕터. 어디서나 나오는 것은 0.</summary>
        public int Chapter;
        /// <summary>처음 나오는 스테이지. 여기를 지나온 저장은 개수 기록이 없어도 등록해 준다.</summary>
        public int FirstStage;
        /// <summary>단계마다 채울 개수.</summary>
        public int[] Targets;
        /// <summary>나오는 곳(못 만난 칸에 보인다).</summary>
        public string Place;
        public Func<Sprite> Art;
    }

    /// <summary>저장하는 도감 한 줄. 보상을 받은 칸만 적는다. 개수는 <see cref="CleanupDebrisCounts"/>에 있다.</summary>
    [Serializable]
    internal struct CollectionSave
    {
        public string id;
        public int claimed;
    }

    /// <summary>
    /// 잔해 도감(12-26, 첫 출시에는 넣지 않음). <see cref="CleanupDebrisCounts"/>가 첫 출시부터 세어 둔 개수를 보여 주고,
    /// 단계마다 외형 조각을 준다. 그래서 도감이 나오기 전에 치운 것도 모두 인정된다. 전투 능력치에는 영향이 없다. 수치는 임시 값이다.
    /// </summary>
    internal sealed class CleanupCollection
    {
        public const int StepCount = 3;
        public static readonly string[] GroupNames = { "어디서나", "목적지 잔해", "보스", "떠돌이 손님" };

        private static readonly int[][] Targets =
        {
            new[] { 1, 1_000, 100_000 },
            new[] { 1, 100, 10_000 },
            new[] { 1, 10, 200 },
            // 손님은 이야기 한 편이 한 단계다.
            new[] { 1, 2, 3 },
        };
        // 순찰에 나오지 않는 곳(1~3챕터, 해왕성 너머). 여행하며 채울 만큼만 두어 되돌아가지 않아도 되게 한다.
        private static readonly int[] RarePlace = { 1, 100, 1_000 };
        private static readonly int[] RareBoss = { 1, 2, 3 };
        // 2챕터를 마치면 흔한 잔해는 모두 만난 뒤다.
        private const int CommonStage = 2 * CleanupStage.StagesPerChapter;
        private static readonly int[] Fragments = { 2, 5, 10 };

        private static List<CollectionEntry> all;
        private static Dictionary<string, int> byId;

        private CleanupDebrisCounts counts = new();
        private readonly int[] claimed = new int[All.Count];

        public static IReadOnlyList<CollectionEntry> All => all ??= Build();
        public static int Reward(int step) => Fragments[step];

        /// <summary>순찰에서 다시 만날 수 있는 챕터인가.</summary>
        public static bool InPatrol(int chapter)
        {
            for (int i = 1; i <= CleanupJourney.PatrolChapters; i++)
                if (CleanupJourney.SourceChapter(CleanupJourney.FinalChapter + i) == chapter)
                    return true;
            return false;
        }

        private static List<CollectionEntry> Build()
        {
            var list = new List<CollectionEntry>();
            void Common(string id, string name, string text, Func<Sprite> art, string place = "어디서나") => list.Add(new CollectionEntry
            {
                Id = id, Group = CollectionGroup.Common, FirstStage = CommonStage, Targets = Targets[0], Name = name, Description = text, Art = art, Place = place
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
            Common(CleanupDebrisCounts.Fuel, "연료통", "부수면 터져서 옆의 잔해까지 함께 치워 줘요.", () => CleanupArt.DebrisFuel);
            Common(CleanupDebrisCounts.Crate, "보급 상자", "무기 부품이 들어 있는 반가운 상자예요.", () => CleanupArt.DebrisCrate);
            Common(CleanupDebrisCounts.DataChip, "데이터 칩 보관함", "연구에 쓸 기록이 고스란히 남아 있어요.", () => CleanupArt.DebrisDataChip);

            void Place(int chapter, string sprite, string name, string text)
            {
                int first = 0;
                Sprite art = null;
                for (int sub = 1; sub <= CleanupStage.StagesPerChapter && !art; sub++)
                {
                    ChapterStage definition = new StageInfo((chapter - 1) * CleanupStage.StagesPerChapter + sub).Definition;
                    foreach (CleanupBalance.DebrisKind kind in Enum.GetValues(typeof(CleanupBalance.DebrisKind)))
                        foreach (Sprite own in definition?.OwnDebris(kind) ?? Array.Empty<Sprite>())
                            if (own.name == sprite)
                                art = own;
                    if (!art)
                        continue;
                    first = sub;
                }
                string zone = new StageInfo(chapter * CleanupStage.StagesPerChapter).ChapterName;
                list.Add(new CollectionEntry
                {
                    Id = CleanupDebrisCounts.PlaceId(sprite), Group = CollectionGroup.Destination, Chapter = chapter,
                    FirstStage = (chapter - 1) * CleanupStage.StagesPerChapter + first, Targets = InPatrol(chapter) ? Targets[1] : RarePlace, Name = name, Description = text,
                    Place = $"{zone} {chapter}-{first}부터", Art = () => art
                });
            }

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
            Place(16, "Debris_HelioAntenna_01", "옛 탐사선 안테나", "아직도 집 쪽을 바라보고 있어요.");
            Place(16, "Debris_HelioRecord_01", "금빛 기록판", "누군가에게 들려줄 인사말이 새겨져 있어요.");
            Place(17, "Debris_OortIce_01", "혜성 얼음덩이", "한 번도 태양 가까이 가 본 적이 없대요.");
            Place(17, "Debris_OortLamp_01", "얼어붙은 표지등", "여기까지 온 누군가가 세워 두었나 봐요.");
            Place(18, "Debris_AlienSmall_01", "둥근 껍데기", "빛나는 점 세 개. 누가 새겼을까요?");
            Place(18, "Debris_AlienSmall_02", "말린 이파리 조각", "나뭇잎을 닮았지만 차가운 금속이에요.");
            Place(18, "Debris_AlienMetal_01", "세 갈래 이음매", "못도 나사도 없이 꼭 맞물려 있어요.");
            Place(18, "Debris_AlienMetal_02", "겹친 비늘판", "두드리면 한 장씩 다른 소리가 나요.");
            Place(18, "Debris_RogueRing_01", "노래하는 고리", "가까이 가면 낮은 콧노래가 들려요.");
            Place(18, "Debris_RogueLantern_01", "점 셋 등불", "오르트 구름의 표지등과 똑같은 매듭이 있어요.");
            Place(19, "Debris_ProximaMirror_01", "별빛 거울", "별의 폭발을 모아 편지처럼 쏘아 보냈대요.");
            Place(19, "Debris_ProximaShield_01", "그을린 방패판", "별 바로 앞에서 거울을 지키던 판이에요.");
            Place(20, "Debris_ProximaBLetter_01", "부치지 못한 편지통", "안에 똑같은 답장이 가득해요.");
            Place(20, "Debris_ProximaBPot_01", "반쯤 언 화분", "낮 쪽 잎만 아직 초록이에요.");
            Place(21, "Debris_AlphaCenBundle_01", "끈으로 묶은 꾸러미", "누가 이렇게 단정히 묶어 뒀을까요?");
            Place(21, "Debris_AlphaCenSundial_01", "바늘 둘 해시계", "해가 둘이라 시간도 두 개예요.");
            Place(22, "Debris_TravelSmall_01", "매듭 보따리", "풀지 않고 들고만 다녔나 봐요.");
            Place(22, "Debris_TravelSmall_02", "빛바랜 짐표", "주소가 여러 번 고쳐 적혀 있어요.");
            Place(22, "Debris_TravelMetal_01", "찌그러진 보온병", "아직 온기가 조금 남아 있어요.");
            Place(22, "Debris_TravelMetal_02", "꼭 잠긴 자물쇠", "무엇을 잠갔는지는 잊어버렸대요.");
            Place(22, "Debris_BarnardLuggage_01", "여행 가방 탑", "맨 아래 가방은 한 번도 안 열었대요.");
            Place(22, "Debris_BarnardKeys_01", "녹슨 열쇠 꾸러미", "어느 방 열쇠인지 아무도 몰라요.");
            Place(23, "Debris_LuhmanUmbrella_01", "뒤집힌 우산", "모래 비에는 소용이 없었나 봐요.");
            Place(23, "Debris_LuhmanRoof_01", "덧댄 지붕 조각", "세어 보니 정말 열두 번 고쳤어요.");
            Place(24, "Debris_SiriusJar_01", "꽉 찬 빛 항아리", "뚜껑을 열면 한낮처럼 환해요.");
            Place(24, "Debris_SiriusPanel_01", "접힌 집열판", "아직도 해를 찾아 고개를 돌려요.");
            Place(25, "Debris_EpsilonBrick_01", "쓰고 남은 벽돌", "점이 하나 늘었어요. 새 주소인가 봐요.");
            Place(25, "Debris_EpsilonDrawer_01", "다시 쓰는 수납장", "버리려다 고쳐 쓴 자국이 있어요.");

            string[] bossTexts =
            {
                "멈추라는 명령을 잊고 계속 돌던 위성이에요.", "보호막만큼은 아직도 말짱했어요.", "마지막까지 수리 드론이 곁을 지켰어요.",
                "달을 다 파낼 때까지 쉬지 않을 셈이었나 봐요.", "구름 아래 풍경을 끝까지 보고 싶어 했어요.", "뜨거운 햇빛에 고장 나 버린 관측 위성이에요.",
                "싣고 가던 짐에 위험한 것도 섞여 있었어요.", "무엇이든 끌어모아 고르는 버릇이 있어요.", "목성 곁을 떠나지 못한 외로운 관측선이에요.",
                "고리의 얼음을 모두 캐려고 했어요.", "문을 닫은 뒤에도 하늘을 살피고 있었어요.", "누구에게 보내는지 모를 신호를 계속 보냈어요.",
                "태양계 끝자락의 불을 지키던 코어예요.", "얼음을 뚫다가 얼음이 되어 버렸어요.", "하나가 멈추면 다른 하나가 다시 깨워 줘요.",
                "대답이 올 때까지 음을 바꿔 가며 불렀어요.",
                "이제 막 좋은 꿈을 꾸던 참이었대요.",
                "별이 사라진 뒤에도 자리를 떠나지 않았어요.",
                "답장을 부치느라 한 번도 쉬지 못했대요.",
                "멈추는 법을 잊고 같은 답장만 되풀이했대요.",
                "두고 간 물건을 하나도 버리지 못했대요.",
                "손님이 다 떠난 뒤에도 문을 지켰대요.",
                "날마다 다른 날씨를 만들어 주고 싶었대요.",
                "빛을 너무 많이 모아 잠들지 못했대요.",
                "이웃들의 새집을 하나씩 지어 주고 있었대요."
            };
            for (int chapter = 1; chapter <= CleanupJourney.FinalChapter; chapter++)
            {
                var stage = new StageInfo(chapter * CleanupStage.StagesPerChapter);
                list.Add(new CollectionEntry
                {
                    Id = CleanupDebrisCounts.BossId(chapter), Group = CollectionGroup.Boss, Chapter = chapter,
                    FirstStage = chapter * CleanupStage.StagesPerChapter, Targets = InPatrol(chapter) ? Targets[2] : RareBoss, Name = CleanupBoss.Name(stage),
                    Description = bossTexts[chapter - 1], Place = $"{stage.ChapterName} {chapter}-{CleanupStage.StagesPerChapter} 보스".TrimStart(),
                    Art = () => CleanupArt.BossArt(stage)
                });
            }
            for (int i = 0; i < CleanupVisitors.All.Length; i++)
            {
                int index = i;
                list.Add(new CollectionEntry
                {
                    Id = CleanupVisitors.All[i].Id, Group = CollectionGroup.Visitor, Name = CleanupVisitors.All[i].Name,
                    Description = "", Place = "청소하다 보면 가끔 지나가요", FirstStage = int.MaxValue, Targets = Targets[3],
                    Art = () => CleanupArt.Visitor(index)
                });
            }
            byId = new Dictionary<string, int>();
            for (int i = 0; i < list.Count; i++)
                byId.Add(list[i].Id, i);
            return list;
        }

        public static int IndexOf(string id) => All.Count > 0 && byId.TryGetValue(id, out int index) ? index : -1;

        /// <summary>
        /// 받은 단계를 되살리고 개수 기록을 잇는다. 기록이 생기기 전에 지나온 곳(journeyBest보다 앞 스테이지)의
        /// 잔해와 이긴 보스는 등록해 준다.
        /// </summary>
        public void Restore(CollectionSave[] saved, CleanupDebrisCounts debrisCounts, int journeyBest)
        {
            counts = debrisCounts;
            int beatenBosses = CleanupWarp.BossClearedChapter(journeyBest);
            foreach (CollectionEntry entry in All)
                if (entry.Group == CollectionGroup.Boss ? entry.Chapter <= beatenBosses : entry.FirstStage < journeyBest)
                    counts.EnsureSeen(entry.Id);
            Array.Clear(claimed, 0, claimed.Length);
            if (saved == null)
                return;
            foreach (CollectionSave line in saved)
            {
                int index = line.id == null ? -1 : IndexOf(line.id);
                if (index >= 0)
                    claimed[index] = Math.Clamp(line.claimed, 0, Reached(index));
            }
        }

        public CollectionSave[] Capture()
        {
            var lines = new List<CollectionSave>();
            for (int i = 0; i < claimed.Length; i++)
                if (claimed[i] > 0)
                    lines.Add(new CollectionSave { id = All[i].Id, claimed = claimed[i] });
            return lines.ToArray();
        }

        public int Count(int index) => counts.Count(All[index].Id);
        public int Claimed(int index) => claimed[index];
        public bool IsRegistered(int index) => Count(index) > 0;

        /// <summary>개수를 채운 단계 수(0~3).</summary>
        public int Reached(int index)
        {
            int[] targets = All[index].Targets;
            int count = Count(index);
            int step = 0;
            while (step < StepCount && count >= targets[step])
                step++;
            return step;
        }

        public bool CanClaim(int index) => Reached(index) > claimed[index];

        public bool AnyClaimable
        {
            get
            {
                for (int i = 0; i < claimed.Length; i++)
                    if (CanClaim(i))
                        return true;
                return false;
            }
        }

        public int RegisteredCount(CollectionGroup group)
        {
            int count = 0;
            for (int i = 0; i < claimed.Length; i++)
                if (All[i].Group == group && Count(i) > 0)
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
            for (int i = 0; i < claimed.Length; i++)
                total += Claim(run, i);
            return total;
        }
    }
}
