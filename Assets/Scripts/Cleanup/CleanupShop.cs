using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    internal enum ShopOfferKind
    {
        /// <summary>에너지 셀로 사는 외형(낱개·세트).</summary>
        CosmeticCells,
        /// <summary>외형 조각으로 바꾸는 외형(낱개·세트는 빠진 것만).</summary>
        CosmeticFragments,
        /// <summary>지금 스테이지 속도로 N분 번 고철을 바로 받는다.</summary>
        InstantScrap,
        /// <summary>출격 부스터(일정 시간 고철 ×2).</summary>
        Booster,
        /// <summary>개발 빌드 무료 충전.</summary>
        DevCharge,
        /// <summary>무기 프리셋 칸 하나 더(12-15, 최대 5칸).</summary>
        WeaponPresetSlot,
        /// <summary>외형 프리셋 칸 하나 더(12-15, 최대 5칸).</summary>
        CosmeticPresetSlot,
        /// <summary>결제 연결 전이거나 다음 단계에서 여는 상품 자리("준비 중").</summary>
        Placeholder
    }

    internal enum ShopTab { Cosmetics, Fragments, Convenience, Packages }

    /// <summary>상점 상품 하나(12-14 재화 단계).</summary>
    internal sealed class ShopOffer
    {
        public ShopOfferKind Kind;
        public ShopTab Tab;
        public string Name;
        public string Detail;
        public CosmeticSet Set;
        public CosmeticItem[] Items = System.Array.Empty<CosmeticItem>();
        /// <summary>Placeholder 중 현금으로만 파는 상품(광고 패스 등).</summary>
        public bool CashOnly;
        /// <summary>줄 왼쪽과 위쪽 미리보기에 보일 상품 그림. 외형 상품은 외형 그림을 쓰므로 비워 둔다.</summary>
        public ShopPicture Picture;

        public ShopOffer WithPicture(ShopPicture picture)
        {
            Picture = picture;
            return this;
        }
    }

    /// <summary>
    /// 상점 상품 목록과 구매 규칙(12-14). 화면(CleanupHud.Shop)은 목록을 그리고, 구매는 여기서 한다.
    /// 가격은 CleanupPrices(임시 값). 현금 결제 상품은 Codex의 결제 작업이 연결하기 전까지 "준비 중"이다.
    /// </summary>
    internal static class CleanupShop
    {
        private static readonly List<ShopOffer>[] byTab = { new(), new(), new(), new() };

        public static IReadOnlyList<ShopOffer> Offers(ShopTab tab) => byTab[(int)tab];

        public static readonly string[] TabNames = { "외형", "조각 교환", "편의", "패키지" };

        /// <summary>개발 빌드 무료 충전을 보여 줄지. 테스트가 바꿔 볼 수 있다.</summary>
        public static bool? DevChargeOverride;
        public static bool DevChargeEnabled => DevChargeOverride ?? UnityEngine.Debug.isDebugBuild;

        static CleanupShop()
        {
            // 외형: 유료 세트, 유료 낱개.
            foreach (CosmeticSet set in CleanupCosmetics.Sets)
                if (CleanupCosmetics.CellPrice(set) > 0)
                    Add(ShopTab.Cosmetics, ShopOfferKind.CosmeticCells, $"{set.Name} 세트", "색상 · 문양 · 무늬 · 오라 한 벌", set, set.Items);
            foreach (CosmeticItem item in CleanupCosmetics.All)
                if (item.Source == CosmeticSource.Paid)
                    Add(ShopTab.Cosmetics, ShopOfferKind.CosmeticCells, item.Name, ItemDetail(item), null, item);

            // 조각 교환: 조각 전용 세트, 조각 전용 낱개, 유료 낱개.
            foreach (CosmeticSet set in CleanupCosmetics.Sets)
                if (set.Items[0].Source == CosmeticSource.Fragment)
                    Add(ShopTab.Fragments, ShopOfferKind.CosmeticFragments, $"{set.Name} 세트", "조각 전용 · 빠진 외형만 바꾼다", set, set.Items);
            foreach (CosmeticItem item in CleanupCosmetics.All)
                if (item.Source == CosmeticSource.Fragment)
                    Add(ShopTab.Fragments, ShopOfferKind.CosmeticFragments, item.Name, ItemDetail(item), null, item);
            foreach (CosmeticItem item in CleanupCosmetics.All)
                if (item.Source == CosmeticSource.Paid)
                    Add(ShopTab.Fragments, ShopOfferKind.CosmeticFragments, item.Name, ItemDetail(item), null, item);

            // 편의.
            Add(ShopTab.Convenience, ShopOfferKind.InstantScrap, "고철 즉시 받기",
                $"지금 속도로 {CleanupPrices.InstantScrapMinutes / 60}시간 동안 벌 고철을 바로 받아요.").WithPicture(ShopPicture.InstantScrap);
            Add(ShopTab.Convenience, ShopOfferKind.Booster, "출격 부스터",
                $"{CleanupPrices.BoosterSeconds / 60d:0}분 동안 고철 ×{CleanupPrices.BoosterScrap:0}. 자리를 비운 동안에도 이어져요.").WithPicture(ShopPicture.Booster);
            Add(ShopTab.Convenience, ShopOfferKind.Placeholder, "정산 연장 기간권", "자리를 비운 동안 정산 시간이 늘어나요. 셀로도 살 수 있어요.")
                .WithPicture(ShopPicture.OfflinePass);
            Add(ShopTab.Convenience, ShopOfferKind.WeaponPresetSlot, "무기 프리셋 칸",
                $"장착 조합을 저장해 한 번에 바꿔요. 기본 {CleanupPresets.BaseSlots}칸, 최대 {CleanupPresets.MaxSlots}칸.").WithPicture(ShopPicture.WeaponSlot);
            Add(ShopTab.Convenience, ShopOfferKind.CosmeticPresetSlot, "외형 프리셋 칸",
                $"외형·칭호 조합을 저장해 한 번에 바꿔요. 기본 {CleanupPresets.BaseSlots}칸, 최대 {CleanupPresets.MaxSlots}칸.").WithPicture(ShopPicture.CosmeticSlot);

            // 패키지(현금). 결제는 Codex 작업에서 연결한다.
            Add(ShopTab.Packages, ShopOfferKind.Placeholder, "에너지 셀 300", "에너지 셀 충전").WithPicture(ShopPicture.CellSmall).CashOnly = true;
            Add(ShopTab.Packages, ShopOfferKind.Placeholder, "에너지 셀 1,000", "에너지 셀 충전 · 보너스 포함").WithPicture(ShopPicture.CellMedium).CashOnly = true;
            Add(ShopTab.Packages, ShopOfferKind.Placeholder, "에너지 셀 3,000", "에너지 셀 충전 · 큰 보너스 포함").WithPicture(ShopPicture.CellLarge).CashOnly = true;
            Add(ShopTab.Packages, ShopOfferKind.Placeholder, "광고 패스", "광고 없이 추가 보상을 받아요. 현금 결제 전용.").WithPicture(ShopPicture.AdPass).CashOnly = true;
            Add(ShopTab.Packages, ShopOfferKind.Placeholder, "챕터 돌파 패스", "처음 돌파한 챕터마다 추가 보상을 받아요.").WithPicture(ShopPicture.ChapterPass).CashOnly = true;
            Add(ShopTab.Packages, ShopOfferKind.Placeholder, "성장 패키지", "연구 칩·무기 부품을 정해진 양만 담은 한정 상품.").WithPicture(ShopPicture.GrowthPack).CashOnly = true;
            Add(ShopTab.Packages, ShopOfferKind.DevCharge, "개발용 충전",
                $"에너지 셀 +{CleanupPrices.DevCharge:N0} · 외형 조각 +{CleanupPrices.DevCharge / 10:N0} (개발 빌드 전용)").WithPicture(ShopPicture.CellSmall);
        }

        private static string ItemDetail(CosmeticItem item) =>
            item.Set >= 0
                ? $"{CleanupCosmetics.KindNames[(int)item.Kind]} · {CleanupCosmetics.Sets[item.Set].Name}"
                : $"{CleanupCosmetics.KindNames[(int)item.Kind]} · 낱개";

        private static ShopOffer Add(ShopTab tab, ShopOfferKind kind, string name, string detail, CosmeticSet set = null,
            params CosmeticItem[] items)
        {
            var offer = new ShopOffer { Kind = kind, Tab = tab, Name = name, Detail = detail, Set = set, Items = items ?? System.Array.Empty<CosmeticItem>() };
            byTab[(int)tab].Add(offer);
            return offer;
        }

        /// <summary>셀 가격(셀 상품이 아니면 0).</summary>
        public static int CellPrice(ShopOffer offer) => offer.Kind switch
        {
            ShopOfferKind.CosmeticCells => offer.Set != null ? CleanupCosmetics.CellPrice(offer.Set) : CleanupCosmetics.CellPrice(offer.Items[0]),
            ShopOfferKind.InstantScrap => CleanupPrices.InstantScrapCells,
            ShopOfferKind.Booster => CleanupPrices.BoosterCells,
            ShopOfferKind.WeaponPresetSlot or ShopOfferKind.CosmeticPresetSlot => CleanupPrices.PresetSlotCells,
            _ => 0
        };

        /// <summary>조각 가격. 세트는 아직 없는 외형 값의 합(조각 상품이 아니면 0).</summary>
        public static int FragmentPrice(ShopOffer offer, CleanupRun run)
        {
            if (offer.Kind != ShopOfferKind.CosmeticFragments)
                return 0;
            int total = 0;
            foreach (CosmeticItem item in offer.Items)
                if (!run.Wardrobe.Owns(item, run.BestStage))
                    total += CleanupCosmetics.FragmentPrice(item);
            return total;
        }

        public static bool OwnsAll(ShopOffer offer, CleanupRun run)
        {
            if (offer.Items.Length == 0)
                return false;
            foreach (CosmeticItem item in offer.Items)
                if (!run.Wardrobe.Owns(item, run.BestStage))
                    return false;
            return true;
        }

        /// <summary>지금 살 수 있는가(가격·잔액·상한). 이미 가진 외형은 false.</summary>
        public static bool CanBuy(ShopOffer offer, CleanupRun run) => offer.Kind switch
        {
            ShopOfferKind.CosmeticCells => !OwnsAll(offer, run) && run.Wallet.Cells >= CellPrice(offer),
            ShopOfferKind.CosmeticFragments => !OwnsAll(offer, run) && run.Wallet.Fragments >= FragmentPrice(offer, run),
            ShopOfferKind.InstantScrap => run.Wallet.Cells >= CellPrice(offer),
            ShopOfferKind.Booster => run.Wallet.Cells >= CellPrice(offer) &&
                run.BoostSeconds + CleanupPrices.BoosterSeconds <= CleanupPrices.BoosterMaxSeconds + 1e-6,
            ShopOfferKind.DevCharge => DevChargeEnabled,
            ShopOfferKind.WeaponPresetSlot => run.Presets.CanBuyWeaponSlot && run.Wallet.Cells >= CellPrice(offer),
            ShopOfferKind.CosmeticPresetSlot => run.Presets.CanBuyCosmeticSlot && run.Wallet.Cells >= CellPrice(offer),
            _ => false
        };

        /// <summary>프리셋 칸 상품이 이미 최대(5칸)인가.</summary>
        public static bool SlotsMaxed(ShopOffer offer, CleanupRun run) => offer.Kind switch
        {
            ShopOfferKind.WeaponPresetSlot => !run.Presets.CanBuyWeaponSlot,
            ShopOfferKind.CosmeticPresetSlot => !run.Presets.CanBuyCosmeticSlot,
            _ => false
        };

        /// <summary>산다. 성공하면 true. 외형은 산 뒤 입는 것은 호출자가 한다.</summary>
        public static bool Buy(ShopOffer offer, CleanupRun run)
        {
            if (!CanBuy(offer, run))
                return false;
            switch (offer.Kind)
            {
                case ShopOfferKind.CosmeticCells:
                    return run.Wardrobe.BuyWithCells(offer.Items, CellPrice(offer), run.Wallet, run.BestStage);
                case ShopOfferKind.CosmeticFragments:
                {
                    bool any = false;
                    foreach (CosmeticItem item in offer.Items)
                        any |= run.Wardrobe.Exchange(item, run.Wallet, run.BestStage);
                    return any;
                }
                case ShopOfferKind.InstantScrap:
                {
                    double scrap = run.ScrapForMinutes(CleanupPrices.InstantScrapMinutes);
                    if (scrap <= 0d || !run.Wallet.TrySpendCells(CellPrice(offer)))
                        return false;
                    run.GrantScrap(scrap);
                    return true;
                }
                case ShopOfferKind.Booster:
                    if (!run.Wallet.TrySpendCells(CellPrice(offer)))
                        return false;
                    run.AddBoost(CleanupPrices.BoosterSeconds);
                    return true;
                case ShopOfferKind.WeaponPresetSlot:
                    return run.Presets.BuyWeaponSlot(run.Wallet);
                case ShopOfferKind.CosmeticPresetSlot:
                    return run.Presets.BuyCosmeticSlot(run.Wallet);
                case ShopOfferKind.DevCharge:
                    run.Wallet.AddCells(CleanupPrices.DevCharge);
                    run.Wallet.AddFragments(CleanupPrices.DevCharge / 10);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>가격 글자(목록 오른쪽).</summary>
        public static string PriceText(ShopOffer offer, CleanupRun run)
        {
            if (OwnsAll(offer, run))
                return "보유";
            if (SlotsMaxed(offer, run))
                return "최대";
            return offer.Kind switch
            {
                ShopOfferKind.WeaponPresetSlot or ShopOfferKind.CosmeticPresetSlot => UiIcons.Cells(CellPrice(offer)),
                ShopOfferKind.CosmeticCells or ShopOfferKind.InstantScrap or ShopOfferKind.Booster => UiIcons.Cells(CellPrice(offer)),
                ShopOfferKind.CosmeticFragments => UiIcons.Fragments(FragmentPrice(offer, run)),
                ShopOfferKind.DevCharge => DevChargeEnabled ? "무료" : "",
                _ => offer.CashOnly ? "현금 · 준비 중" : "준비 중"
            };
        }
    }
}
