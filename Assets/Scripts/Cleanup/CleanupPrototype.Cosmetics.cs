using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 외형 부품(12-14). 로봇에 장착한 색상·문양·무늬·오라를 입히고, 외형 탭·상점의 장착과 개발용 구매를 처리한다.
    /// 여정 보상을 새로 얻으면 보스 배너가 끝난 뒤 띠로 알리고 외형 탭에 "!"를 단다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private SpriteRenderer robotBody;
        private SpriteRenderer robotPattern;
        private SpriteRenderer robotEmblem;
        private SpriteRenderer robotAura;
        private float auraAge;
        /// <summary>띠 알림 차례(새 외형, 임무 완료, 업적, 칭호). 다른 연출이 끝난 뒤 하나씩 보여 준다.</summary>
        private readonly Queue<(string Text, Color Color)> notices = new();

        /// <summary>몸체 위 겹침(무늬·문양)과 로봇 뒤 오라를 만들고 장착한 외형을 입힌다.</summary>
        private void CreateCosmeticParts(SpriteRenderer body)
        {
            robotBody = body;
            if (!robotBody)
                return;
            robotPattern = AddRobotPart("Pattern", null, Vector2.zero, Vector2.one, Color.white, 7);
            robotEmblem = AddRobotPart("Emblem", null, Vector2.zero, Vector2.one, Color.white, 7);
            // 잔해(2)보다 뒤에 그려 오라가 잔해를 가리지 않는다.
            robotAura = AddRobotPart("Aura", null, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.9f), 1);
            ApplyCosmetics();
        }

        private void ApplyCosmetics()
        {
            if (!robotBody)
                return;
            CleanupWardrobe wardrobe = run.Wardrobe;
            int best = run.BestStage;
            robotBody.sprite = CleanupArt.Cosmetic(wardrobe.Worn(CosmeticKind.Color, best)) ?? CleanupArt.RobotBody;
            robotPattern.sprite = CleanupArt.Cosmetic(wardrobe.Worn(CosmeticKind.Pattern, best));
            robotEmblem.sprite = CleanupArt.Cosmetic(wardrobe.Worn(CosmeticKind.Emblem, best));
            robotAura.sprite = CleanupArt.Cosmetic(wardrobe.Worn(CosmeticKind.Aura, best));
        }

        private void TickCosmetics(float delta)
        {
            if (robotAura && robotAura.sprite)
            {
                auraAge += delta;
                robotAura.transform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(auraAge * 2.2f));
                robotAura.transform.rotation = Quaternion.Euler(0f, 0f, auraAge * 8f);
            }
            // 복귀 요약·임무 창 같은 창이 떠 있으면 띠가 창 뒤에 가려지므로 닫힐 때까지 기다린다(12-15 AND-T09).
            // 무기 공개 카드가 떠 있거나 기다려도 카드 제목과 겹치므로 기다린다(12-20 AND-T24).
            if (notices.Count == 0 || SplashShowing || pendingSummary != null || settling != null ||
                (celebration && celebration.IsShowing) || hud.StripShowing || VisitorShowing || ArrivalShowing || !hud.CanShowHint ||
                (reveal && CleanupNoticeRules.WeaponCardBlocksStrip(reveal.IsShowing, reveal.Pending)))
                return;
            (string text, Color color) = notices.Dequeue();
            hud.ShowStrip(text, color);
        }

        /// <summary>최고 기록이 올라 새로 얻은 여정 외형을 알린다(온라인 격파와 오프라인 정산 모두).</summary>
        private void NoteCosmetics(int bestBefore)
        {
            bool any = false;
            foreach (CosmeticItem item in CleanupCosmetics.NewlyEarned(bestBefore, run.BestStage))
            {
                notices.Enqueue(($"새 외형 · {item.Name}", new Color(1f, 0.84f, 0.42f)));
                any = true;
            }
            if (any)
                hud.MarkWardrobeNew();
        }

        private void EquipCosmetic(CosmeticItem item)
        {
            if (!run.Wardrobe.Equip(item, run.BestStage))
                return;
            ApplyCosmetics();
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        /// <summary>상점 구매. 셀·조각을 쓰고 효과를 준 뒤, 새로 산 외형은 곧바로 입는다. 현금 상품은 결제 연결 전까지 사지 못한다.</summary>
        private void BuyShopOffer(ShopOffer offer)
        {
            if (!CleanupShop.Buy(offer, run))
                return;
            if (offer.Kind is ShopOfferKind.CosmeticCells or ShopOfferKind.CosmeticFragments)
                foreach (CosmeticItem item in offer.Items)
                    run.Wardrobe.Equip(item, run.BestStage);
            ApplyCosmetics();
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }
    }
}
