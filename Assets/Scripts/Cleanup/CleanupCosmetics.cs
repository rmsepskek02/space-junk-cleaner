using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal enum CosmeticKind { Color, Emblem, Pattern, Aura }

    // Visitor: 떠돌이 손님의 이야기를 끝까지 보면 얻는다(12-26). Fragment: 외형 조각으로만 바꾸는 외형(12-14). Paid 외형은 에너지 셀로 사거나 많은 조각으로 바꾼다.
    internal enum CosmeticSource { Base, Journey, Paid, Fragment, Visitor }

    /// <summary>외형 부품 하나. Index는 종류 안의 순서이며 CleanupArt의 그림 배열 순서와 같다.</summary>
    internal sealed class CosmeticItem
    {
        public CosmeticKind Kind;
        public int Index;
        /// <summary>저장에 쓰는 고정 이름. 바꾸지 않는다.</summary>
        public string Id;
        public string Name;
        public CosmeticSource Source;
        /// <summary>여정 보상. 이 챕터의 보스를 처음 격파하면 얻는다(0이면 해당 없음).</summary>
        public int BossChapter;
        /// <summary>여정 보상. 순찰 바퀴를 이만큼 완주하면 얻는다(0이면 해당 없음).</summary>
        public int PatrolLaps;
        /// <summary>속한 테마 세트 번호. 없으면 -1.</summary>
        public int Set = -1;
    }

    internal sealed class CosmeticSet
    {
        public string Id;
        public string Name;
        public CosmeticItem[] Items;
    }

    /// <summary>상점 혜택 상품 자리(수익화 기획서). 결제 연결 전에는 "준비 중"으로만 보여 준다.</summary>
    internal sealed class ShopBenefit
    {
        public string Name;
        public string Detail;
    }

    /// <summary>
    /// 외형 부품 목록과 소유·장착 규칙(12-14). 능력치에는 영향이 없다.
    /// 기본 외형은 처음부터, 여정 보상은 최고 기록으로 계산해 소유한다(저장하지 않는다).
    /// 유료 외형은 결제 연결 전까지 개발 빌드에서만 눌러서 얻고(개발용 해금 목록), 출시 빌드는 잠근다.
    /// </summary>
    internal static class CleanupCosmetics
    {
        public const int KindCount = 4;
        public static readonly string[] KindNames = { "색상", "문양", "무늬", "오라" };

        private static readonly List<CosmeticItem> all = new();
        private static readonly List<CosmeticItem>[] byKind = { new(), new(), new(), new() };
        private static readonly Dictionary<string, CosmeticItem> byId = new();
        private static readonly List<CosmeticSet> sets = new();

        public static IReadOnlyList<CosmeticItem> All => all;
        public static IReadOnlyList<CosmeticSet> Sets => sets;

        public static readonly ShopBenefit[] Benefits =
        {
            new() { Name = "광고 패스", Detail = "광고 없이 추가 보상을 받아요." },
            new() { Name = "정산 연장 기간권", Detail = "자리를 비운 동안 정산 시간이 24시간 늘어나요." },
            new() { Name = "챕터 돌파 패스", Detail = "처음 돌파한 챕터마다 추가 보상을 받아요." },
        };

        /// <summary>개발 빌드(에디터 포함, Debug.isDebugBuild)에서는 유료 외형을 눌러서 바로 얻는다. 테스트가 바꿔 볼 수 있다.</summary>
        public static bool? DevPurchaseOverride;
        public static bool DevPurchase => DevPurchaseOverride ?? (Debug.isDebugBuild);

        static CleanupCosmetics()
        {
            // 색상(12). 기본 1, 여정 4, 유료 7(세트 6 + 하늘색).
            Add(CosmeticKind.Color, "color.white", "기본 흰색", CosmeticSource.Base);
            Add(CosmeticKind.Color, "color.moon", "은빛 회색", CosmeticSource.Journey, chapter: 4);
            Add(CosmeticKind.Color, "color.mars", "붉은 모래", CosmeticSource.Journey, chapter: 7);
            Add(CosmeticKind.Color, "color.jupiter", "주황 띠", CosmeticSource.Journey, chapter: 9);
            Add(CosmeticKind.Color, "color.saturn", "토성 금빛", CosmeticSource.Journey, chapter: 11);
            Add(CosmeticKind.Color, "color.sky", "하늘색", CosmeticSource.Paid);
            Add(CosmeticKind.Color, "color.gold", "황금", CosmeticSource.Paid);
            Add(CosmeticKind.Color, "color.neon", "네온 남색", CosmeticSource.Paid);
            Add(CosmeticKind.Color, "color.pirate", "해적 흑적색", CosmeticSource.Paid);
            Add(CosmeticKind.Color, "color.mecha", "메카 코발트", CosmeticSource.Paid);
            Add(CosmeticKind.Color, "color.stealth", "스텔스 올리브", CosmeticSource.Paid);
            Add(CosmeticKind.Color, "color.cat", "벚꽃 분홍", CosmeticSource.Paid);

            // 문양(10). 없음 1, 여정 3, 유료 6.
            Add(CosmeticKind.Emblem, "emblem.none", "없음", CosmeticSource.Base);
            Add(CosmeticKind.Emblem, "emblem.cloud", "구름", CosmeticSource.Journey, chapter: 5);
            Add(CosmeticKind.Emblem, "emblem.ring", "고리", CosmeticSource.Journey, chapter: 10);
            Add(CosmeticKind.Emblem, "emblem.axis", "기울어진 축", CosmeticSource.Journey, chapter: 12);
            Add(CosmeticKind.Emblem, "emblem.crown", "왕관", CosmeticSource.Paid);
            Add(CosmeticKind.Emblem, "emblem.bolt", "번개", CosmeticSource.Paid);
            Add(CosmeticKind.Emblem, "emblem.skull", "해골", CosmeticSource.Paid);
            Add(CosmeticKind.Emblem, "emblem.gear", "톱니바퀴", CosmeticSource.Paid);
            Add(CosmeticKind.Emblem, "emblem.chevron", "계급장", CosmeticSource.Paid);
            Add(CosmeticKind.Emblem, "emblem.paw", "고양이 발바닥", CosmeticSource.Paid);

            // 무늬(9). 없음 1, 여정 2, 유료 6.
            Add(CosmeticKind.Pattern, "pattern.none", "없음", CosmeticSource.Base);
            Add(CosmeticKind.Pattern, "pattern.sunlight", "햇빛 줄무늬", CosmeticSource.Journey, chapter: 6);
            Add(CosmeticKind.Pattern, "pattern.meteor", "운석 점무늬", CosmeticSource.Journey, chapter: 8);
            Add(CosmeticKind.Pattern, "pattern.filigree", "황금 장식선", CosmeticSource.Paid);
            Add(CosmeticKind.Pattern, "pattern.circuit", "네온 회로", CosmeticSource.Paid);
            Add(CosmeticKind.Pattern, "pattern.torn", "해적 전투 흔적", CosmeticSource.Paid);
            Add(CosmeticKind.Pattern, "pattern.hazard", "경고 줄무늬", CosmeticSource.Paid);
            Add(CosmeticKind.Pattern, "pattern.camo", "위장 무늬", CosmeticSource.Paid);
            Add(CosmeticKind.Pattern, "pattern.stars", "별 무늬", CosmeticSource.Paid);

            // 오라(9). 없음 1, 여정 2, 유료 6.
            Add(CosmeticKind.Aura, "aura.none", "없음", CosmeticSource.Base);
            Add(CosmeticKind.Aura, "aura.deepsea", "심해 파랑", CosmeticSource.Journey, chapter: 13);
            Add(CosmeticKind.Aura, "aura.orbit", "태양계 궤도", CosmeticSource.Journey, laps: 1);
            Add(CosmeticKind.Aura, "aura.gold", "황금 광채", CosmeticSource.Paid);
            Add(CosmeticKind.Aura, "aura.neon", "네온 고리", CosmeticSource.Paid);
            Add(CosmeticKind.Aura, "aura.pirate", "붉은 연기", CosmeticSource.Paid);
            Add(CosmeticKind.Aura, "aura.mecha", "육각 방어막", CosmeticSource.Paid);
            Add(CosmeticKind.Aura, "aura.stealth", "그림자 장막", CosmeticSource.Paid);
            Add(CosmeticKind.Aura, "aura.starlight", "별빛 반짝임", CosmeticSource.Paid);

            AddSet("set.gold", "황금 청소대", "color.gold", "emblem.crown", "pattern.filigree", "aura.gold");
            AddSet("set.neon", "네온 청소부", "color.neon", "emblem.bolt", "pattern.circuit", "aura.neon");
            AddSet("set.pirate", "우주 해적", "color.pirate", "emblem.skull", "pattern.torn", "aura.pirate");
            AddSet("set.mecha", "메카 구조대", "color.mecha", "emblem.gear", "pattern.hazard", "aura.mecha");
            AddSet("set.stealth", "군용 스텔스", "color.stealth", "emblem.chevron", "pattern.camo", "aura.stealth");
            AddSet("set.cat", "별빛 고양이", "color.cat", "emblem.paw", "pattern.stars", "aura.starlight");

            // 조각 전용(12-14). 종류마다 끝에 붙여 그림 배열 순서를 지킨다. 일일·주간 임무로 모은 외형 조각으로만 바꾼다.
            Add(CosmeticKind.Color, "color.worker", "작업복 주황", CosmeticSource.Fragment);
            Add(CosmeticKind.Color, "color.veteran", "훈장 남색", CosmeticSource.Fragment);
            Add(CosmeticKind.Emblem, "emblem.wrench", "렌치", CosmeticSource.Fragment);
            Add(CosmeticKind.Emblem, "emblem.medal", "훈장", CosmeticSource.Fragment);
            Add(CosmeticKind.Pattern, "pattern.grease", "기름 얼룩", CosmeticSource.Fragment);
            Add(CosmeticKind.Pattern, "pattern.stripes", "복무 띠", CosmeticSource.Fragment);
            Add(CosmeticKind.Aura, "aura.dust", "먼지 바람", CosmeticSource.Fragment);
            Add(CosmeticKind.Aura, "aura.halo", "개선 광륜", CosmeticSource.Fragment);
            AddSet("set.worker", "성실한 청소부", "color.worker", "emblem.wrench", "pattern.grease", "aura.dust");
            AddSet("set.veteran", "베테랑 순찰대", "color.veteran", "emblem.medal", "pattern.stripes", "aura.halo");

            // 떠돌이 손님(12-26). 만난 횟수로 계산해 소유하고 따로 저장하지 않는다.
            Add(CosmeticKind.Emblem, "emblem.whale", "우주 고래", CosmeticSource.Visitor);
            Add(CosmeticKind.Emblem, "emblem.parcel", "소포", CosmeticSource.Visitor);
            Add(CosmeticKind.Emblem, "emblem.sleep", "단잠", CosmeticSource.Visitor);
            Add(CosmeticKind.Emblem, "emblem.comet", "혜성", CosmeticSource.Visitor);
            Add(CosmeticKind.Emblem, "emblem.button", "별 단추", CosmeticSource.Visitor);
            Add(CosmeticKind.Emblem, "emblem.golden", "황금 위성", CosmeticSource.Visitor);
        }

        private static void Add(CosmeticKind kind, string id, string name, CosmeticSource source, int chapter = 0, int laps = 0)
        {
            var item = new CosmeticItem
            {
                Kind = kind, Index = byKind[(int)kind].Count, Id = id, Name = name, Source = source,
                BossChapter = chapter, PatrolLaps = laps
            };
            all.Add(item);
            byKind[(int)kind].Add(item);
            byId.Add(id, item);
        }

        private static void AddSet(string id, string name, params string[] items)
        {
            var set = new CosmeticSet { Id = id, Name = name, Items = new CosmeticItem[items.Length] };
            for (int i = 0; i < items.Length; i++)
            {
                set.Items[i] = byId[items[i]];
                set.Items[i].Set = sets.Count;
            }
            sets.Add(set);
        }

        public static IReadOnlyList<CosmeticItem> Of(CosmeticKind kind) => byKind[(int)kind];

        public static CosmeticItem Find(string id) => id != null && byId.TryGetValue(id, out CosmeticItem item) ? item : null;

        public static CosmeticItem Default(CosmeticKind kind) => byKind[(int)kind][0];

        /// <summary>여정 보상을 이미 얻었는가. 보스 스테이지(챕터 마지막)를 넘어선 기록이 있으면 격파한 것이다.</summary>
        public static bool JourneyEarned(CosmeticItem item, int bestStage)
        {
            if (item.Source != CosmeticSource.Journey)
                return false;
            if (item.PatrolLaps > 0)
                return CleanupJourney.CompletedLaps(bestStage) >= item.PatrolLaps;
            return bestStage > item.BossChapter * CleanupStage.StagesPerChapter;
        }

        /// <summary>에너지 셀 가격. 셀로 살 수 없으면 0(기본·여정·조각 전용).</summary>
        public static int CellPrice(CosmeticItem item) => item.Source == CosmeticSource.Paid ? CleanupPrices.PaidItemCells : 0;

        public static int CellPrice(CosmeticSet set)
        {
            foreach (CosmeticItem item in set.Items)
                if (item.Source != CosmeticSource.Paid)
                    return 0;
            return CleanupPrices.PaidSetCells;
        }

        /// <summary>외형 조각 교환 가격. 바꿀 수 없으면 0(기본·여정).</summary>
        public static int FragmentPrice(CosmeticItem item) => item.Source switch
        {
            CosmeticSource.Fragment => CleanupPrices.FragmentItemFragments,
            CosmeticSource.Paid => CleanupPrices.PaidItemFragments,
            _ => 0
        };

        /// <summary>얻는 방법 안내(잠긴 칸에 보여 준다).</summary>
        public static string HowToGet(CosmeticItem item)
        {
            switch (item.Source)
            {
                case CosmeticSource.Base:
                    return "기본 외형";
                case CosmeticSource.Journey when item.PatrolLaps > 0:
                    return $"태양계 순찰 {item.PatrolLaps}바퀴 완주";
                case CosmeticSource.Journey:
                    string place = new StageInfo(item.BossChapter * CleanupStage.StagesPerChapter).ChapterName ?? $"챕터 {item.BossChapter}";
                    return $"{place} 보스 첫 격파";
                case CosmeticSource.Visitor:
                    foreach (Visitor visitor in CleanupVisitors.All)
                        if (visitor.Emblem == item.Id)
                            return $"{visitor.Name}의 이야기 끝까지 보기";
                    return "";
                case CosmeticSource.Fragment:
                    return item.Set >= 0 ? $"조각 교환 · {sets[item.Set].Name} 세트" : "조각 교환";
                default:
                    return item.Set >= 0 ? $"상점 · {sets[item.Set].Name} 세트" : "상점";
            }
        }

        /// <summary>이번에 새로 얻은 여정 보상(기록이 bestBefore에서 bestAfter로 오를 때).</summary>
        public static IEnumerable<CosmeticItem> NewlyEarned(int bestBefore, int bestAfter)
        {
            foreach (CosmeticItem item in all)
                if (item.Source == CosmeticSource.Journey && !JourneyEarned(item, bestBefore) && JourneyEarned(item, bestAfter))
                    yield return item;
        }
    }

    /// <summary>한 저장의 외형 상태: 장착한 네 가지와 개발용 해금 목록.</summary>
    internal sealed class CleanupWardrobe
    {
        private readonly CosmeticItem[] equipped = new CosmeticItem[CleanupCosmetics.KindCount];
        private readonly HashSet<string> devOwned = new();
        // 에너지 셀·외형 조각으로 산 외형(12-14). 출시 빌드에서도 유효하다.
        private readonly HashSet<string> bought = new();

        // 떠돌이 손님에게 받은 외형(12-26). 진행을 읽을 때 만난 횟수로 다시 채운다.
        private readonly HashSet<string> granted = new();

        /// <summary>장착이나 해금이 바뀔 때마다 오른다. 화면이 다시 그릴지 고를 때 쓴다.</summary>
        public int Version { get; private set; }

        public CleanupWardrobe(string[] equippedIds, string[] devOwnedIds, string[] boughtIds = null)
        {
            if (boughtIds != null)
                foreach (string id in boughtIds)
                    if (CleanupCosmetics.Find(id) is { Source: CosmeticSource.Paid or CosmeticSource.Fragment })
                        bought.Add(id);
            if (devOwnedIds != null)
                foreach (string id in devOwnedIds)
                    if (CleanupCosmetics.Find(id) is { Source: CosmeticSource.Paid })
                        devOwned.Add(id);
            for (int kind = 0; kind < equipped.Length; kind++)
            {
                CosmeticItem item = equippedIds != null && kind < equippedIds.Length ? CleanupCosmetics.Find(equippedIds[kind]) : null;
                equipped[kind] = item != null && (int)item.Kind == kind ? item : CleanupCosmetics.Default((CosmeticKind)kind);
            }
        }

        public bool Owns(CosmeticItem item, int bestStage) => item.Source switch
        {
            CosmeticSource.Base => true,
            CosmeticSource.Journey => CleanupCosmetics.JourneyEarned(item, bestStage),
            CosmeticSource.Fragment => bought.Contains(item.Id),
            CosmeticSource.Visitor => granted.Contains(item.Id),
            _ => bought.Contains(item.Id) || (CleanupCosmetics.DevPurchase && devOwned.Contains(item.Id))
        };

        /// <summary>
        /// 에너지 셀로 산다(낱개 또는 세트). 이미 가진 것은 빼지 않고 값은 그대로 받는다(세트는 한 벌 값).
        /// 셀로 살 수 없거나 모두 가졌거나 셀이 모자라면 false.
        /// </summary>
        public bool BuyWithCells(CosmeticItem[] items, int price, CleanupWallet wallet, int bestStage)
        {
            if (items == null || items.Length == 0 || price <= 0)
                return false;
            bool missing = false;
            foreach (CosmeticItem item in items)
            {
                if (item.Source != CosmeticSource.Paid)
                    return false;
                missing |= !Owns(item, bestStage);
            }
            if (!missing || !wallet.TrySpendCells(price))
                return false;
            foreach (CosmeticItem item in items)
                bought.Add(item.Id);
            Version++;
            return true;
        }

        /// <summary>외형 조각으로 바꾼다. 바꿀 수 없거나 이미 가졌거나 조각이 모자라면 false.</summary>
        public bool Exchange(CosmeticItem item, CleanupWallet wallet, int bestStage)
        {
            int price = item == null ? 0 : CleanupCosmetics.FragmentPrice(item);
            if (price <= 0 || Owns(item, bestStage) || !wallet.TrySpendFragments(price))
                return false;
            bought.Add(item.Id);
            Version++;
            return true;
        }

        /// <summary>손님에게 외형을 받는다. 이미 가졌거나 손님 외형이 아니면 null.</summary>
        public CosmeticItem Grant(string id)
        {
            if (CleanupCosmetics.Find(id) is not { Source: CosmeticSource.Visitor } item || !granted.Add(id))
                return null;
            Version++;
            return item;
        }

        public string[] BoughtIds()
        {
            var ids = new string[bought.Count];
            bought.CopyTo(ids);
            System.Array.Sort(ids, System.StringComparer.Ordinal);
            return ids;
        }

        /// <summary>장착 중인 외형. 가지고 있지 않으면(예. 출시 빌드의 개발용 해금) 기본 외형을 쓴다.</summary>
        public CosmeticItem Worn(CosmeticKind kind, int bestStage)
        {
            CosmeticItem item = equipped[(int)kind];
            return Owns(item, bestStage) ? item : CleanupCosmetics.Default(kind);
        }

        public bool Equip(CosmeticItem item, int bestStage)
        {
            if (item == null || !Owns(item, bestStage))
                return false;
            equipped[(int)item.Kind] = item;
            Version++;
            return true;
        }

        /// <summary>개발 빌드에서 유료 외형을 바로 얻는다. 출시 빌드에서는 false.</summary>
        public bool DevUnlock(CosmeticItem item)
        {
            if (item == null || item.Source != CosmeticSource.Paid || !CleanupCosmetics.DevPurchase)
                return false;
            if (!devOwned.Add(item.Id))
                return false;
            Version++;
            return true;
        }

        public bool DevUnlockSet(CosmeticSet set)
        {
            bool any = false;
            foreach (CosmeticItem item in set.Items)
                any |= DevUnlock(item);
            return any;
        }

        public string[] EquippedIds()
        {
            var ids = new string[equipped.Length];
            for (int i = 0; i < ids.Length; i++)
                ids[i] = equipped[i].Id;
            return ids;
        }

        public string[] DevOwnedIds()
        {
            var ids = new string[devOwned.Count];
            devOwned.CopyTo(ids);
            System.Array.Sort(ids, System.StringComparer.Ordinal);
            return ids;
        }
    }
}
