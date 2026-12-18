using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>무기·외형 프리셋과 보스용 자동 전환(12-15).</summary>
    internal sealed class PresetTests
    {
        private const int Owned = (1 << (int)CleanupWeapon.Pulse) | (1 << (int)CleanupWeapon.Focused) | (1 << (int)CleanupWeapon.Chain);

        /// <summary>stage에 서 있고 펄스·집중·연쇄를 가진 진행. 장착은 펄스·집중.</summary>
        private static CleanupSaveData Save(int stage)
        {
            CleanupSaveData data = TestRuns.Save(stage);
            data.ownedWeapons = Owned;
            data.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused };
            return data;
        }

        private static CleanupRun RoundTrip(CleanupRun run)
        {
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            return new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
        }

        [Test]
        public void BossRetryRequiresTenPercentMoreDamageAndSurvivesSave()
        {
            CleanupSaveData data = TestRuns.Save(5);
            data.upgrades[(int)UpgradeKind.Attack] = 19;
            data.scrapValue = 1e12;
            var run = new CleanupRun(data, 10);
            run.FailBoss(10);

            Assert.IsFalse(run.CanRetryBoss);
            Assert.AreEqual(1, run.TryBuyUpgrade(UpgradeKind.ScrapGain, 1));
            Assert.IsFalse(run.CanRetryBoss);
            Assert.AreEqual(1, run.TryBuyUpgrade(UpgradeKind.Attack, 1));
            Assert.IsFalse(run.CanRetryBoss);

            run = RoundTrip(run);
            Assert.IsFalse(run.CanRetryBoss);
            Assert.AreEqual(1, run.TryBuyUpgrade(UpgradeKind.Attack, 1));
            Assert.IsTrue(run.CanRetryBoss);
        }

        [Test]
        public void BossRetryTimeFallbackAfterThirtyMinutesAndSurvivesSave()
        {
            CleanupSaveData data = TestRuns.Save(5);
            data.upgrades[(int)UpgradeKind.Attack] = 19;
            var run = new CleanupRun(data, 10);
            run.FailBoss(10);
            Assert.IsFalse(run.CanRetryBoss);

            run.AdvanceBossRetryWait(CleanupRun.BossRetryWaitFallbackSeconds - 1d);
            Assert.IsFalse(run.CanRetryBoss);

            run = RoundTrip(run);
            Assert.IsFalse(run.CanRetryBoss);
            run.AdvanceBossRetryWait(1d);
            Assert.IsTrue(run.CanRetryBoss);
        }

        [Test]
        public void NewRunHasTwoEmptySlotsOfEachKind()
        {
            var run = new CleanupRun(null, 10);
            Assert.AreEqual(2, run.Presets.WeaponSlots);
            Assert.AreEqual(2, run.Presets.CosmeticSlots);
            Assert.IsFalse(run.Presets.HasWeaponPreset(0));
            Assert.IsFalse(run.Presets.HasCosmeticPreset(1));
            Assert.AreEqual(-1, run.Presets.BossPreset);
            Assert.IsFalse(run.ApplyWeaponPreset(0));
            Assert.IsFalse(run.Presets.ToggleBoss(0), "빈 칸은 보스용으로 정할 수 없다");
        }

        [Test]
        public void SavedWeaponPresetAppliesAndSurvivesSave()
        {
            var run = new CleanupRun(Save(3), 10);
            Assert.IsTrue(run.SaveWeaponPreset(0));
            Assert.IsTrue(run.Presets.SaveWeapons(1, new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }));
            Assert.IsTrue(run.ApplyWeaponPreset(1));
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }, run.Loadout);

            CleanupRun again = RoundTrip(run);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, again.Presets.WeaponPreset(0));
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }, again.Presets.WeaponPreset(1));
            Assert.IsTrue(again.ApplyWeaponPreset(0));
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, again.Loadout);
        }

        [Test]
        public void MissingOrDuplicateWeaponsBecomeEmptySlots()
        {
            var run = new CleanupRun(Save(3), 10);
            // 저장에 없는 무기(레일건)와 겹친 무기는 빈 슬롯으로 들어간다.
            Assert.IsTrue(run.Presets.SaveWeapons(0, new[] { CleanupWeapon.Railgun, CleanupWeapon.Chain }));
            Assert.IsTrue(run.ApplyWeaponPreset(0));
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Laser, CleanupWeapon.Chain }, run.Loadout);
            Assert.IsTrue(run.Presets.SaveWeapons(1, new[] { CleanupWeapon.Pulse, CleanupWeapon.Pulse }));
            Assert.IsTrue(run.ApplyWeaponPreset(1));
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Laser }, run.Loadout);
        }

        [Test]
        public void BossPresetSwapsInForBossFightAndRestoresAfterWin()
        {
            var run = new CleanupRun(Save(4), 10);
            Assert.IsTrue(run.Presets.SaveWeapons(1, new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }));
            Assert.IsTrue(run.Presets.ToggleBoss(1));
            Assert.IsFalse(run.BossLoadoutActive);

            run.AdvanceStage(10);
            Assert.IsTrue(run.InBossFight);
            Assert.IsTrue(run.BossLoadoutActive);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }, run.Loadout);

            run.AdvanceStage(10);
            Assert.IsFalse(run.InBossFight);
            Assert.IsFalse(run.BossLoadoutActive);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, run.Loadout);
        }

        [Test]
        public void BossPresetRestoresAfterFailure()
        {
            var run = new CleanupRun(Save(4), 10);
            Assert.IsTrue(run.Presets.SaveWeapons(0, new[] { CleanupWeapon.Chain, CleanupWeapon.Pulse }));
            Assert.IsTrue(run.Presets.ToggleBoss(0));
            run.AdvanceStage(10);
            Assert.IsTrue(run.BossLoadoutActive);
            run.FailBoss(10);
            Assert.IsFalse(run.BossLoadoutActive);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, run.Loadout);
        }

        [Test]
        public void ChangesDuringBossFightLastOnlyForThatFight()
        {
            var run = new CleanupRun(Save(4), 10);
            Assert.IsTrue(run.Presets.SaveWeapons(0, new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }));
            Assert.IsTrue(run.Presets.SaveWeapons(1, new[] { CleanupWeapon.Focused, CleanupWeapon.Chain }));
            Assert.IsTrue(run.Presets.ToggleBoss(0));
            run.AdvanceStage(10);
            Assert.IsTrue(run.ApplyWeaponPreset(1));
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Focused, CleanupWeapon.Chain }, run.Loadout);
            run.FailBoss(10);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, run.Loadout);
        }

        [Test]
        public void NoBossPresetLeavesLoadoutAlone()
        {
            var run = new CleanupRun(Save(4), 10);
            run.AdvanceStage(10);
            Assert.IsTrue(run.InBossFight);
            Assert.IsFalse(run.BossLoadoutActive);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, run.Loadout);
        }

        [Test]
        public void SaveDuringBossFightKeepsReturnLoadout()
        {
            var run = new CleanupRun(Save(4), 10);
            Assert.IsTrue(run.Presets.SaveWeapons(1, new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }));
            Assert.IsTrue(run.Presets.ToggleBoss(1));
            run.AdvanceStage(10);

            CleanupRun again = RoundTrip(run);
            Assert.IsTrue(again.InBossFight);
            Assert.IsTrue(again.BossLoadoutActive);
            Assert.AreEqual(1, again.Presets.BossPreset);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }, again.Loadout);
            again.FailBoss(10);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, again.Loadout);
        }

        [Test]
        public void LoadingAtBossStageAppliesBossPreset()
        {
            // 보스 스테이지에 저장돼 있었지만 아직 보스용이 아니던 진행(예: 보스용을 정하기 전 저장)도 읽을 때 맞춘다.
            CleanupSaveData data = Save(5);
            data.weaponPresetSlots = 2;
            data.weaponPresets = new[] { (int)CleanupWeapon.Chain, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
            data.bossPreset = 1;
            var run = new CleanupRun(data, 10);
            Assert.IsTrue(run.InBossFight);
            Assert.IsTrue(run.BossLoadoutActive);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }, run.Loadout);
        }

        [Test]
        public void CosmeticPresetSkipsMissingItems()
        {
            CleanupRun run = TestRuns.Run(36);
            Assert.IsTrue(run.Wardrobe.Equip(CleanupCosmetics.Find("color.mars"), run.BestStage));
            Assert.IsTrue(run.Wardrobe.Equip(CleanupCosmetics.Find("emblem.cloud"), run.BestStage));
            Assert.IsTrue(run.SaveCosmeticPreset(0));
            Assert.AreEqual("color.mars", run.Presets.CosmeticPreset(0)[(int)CosmeticKind.Color]);

            // 기본으로 돌아간 뒤 프리셋을 입으면 저장한 외형이 다시 입혀진다.
            Assert.IsTrue(run.Wardrobe.Equip(CleanupCosmetics.Default(CosmeticKind.Color), run.BestStage));
            (bool applied, bool skipped) = run.ApplyCosmeticPreset(0);
            Assert.IsTrue(applied);
            Assert.IsFalse(skipped);
            Assert.AreEqual("color.mars", run.Wardrobe.Worn(CosmeticKind.Color, run.BestStage).Id);

            // 가지지 않은 유료 외형과 칭호는 건너뛰고 지금 입은 것을 그대로 둔다.
            string[] look = run.Presets.CosmeticPreset(0);
            look[(int)CosmeticKind.Color] = "color.gold";
            Assert.IsTrue(run.Presets.SaveCosmetics(1, look.Take(CleanupCosmetics.KindCount).ToArray(), "없는 칭호"));
            (applied, skipped) = run.ApplyCosmeticPreset(1);
            Assert.IsTrue(applied);
            Assert.IsTrue(skipped);
            Assert.AreEqual("color.mars", run.Wardrobe.Worn(CosmeticKind.Color, run.BestStage).Id);
            Assert.AreEqual("emblem.cloud", run.Wardrobe.Worn(CosmeticKind.Emblem, run.BestStage).Id);

            CleanupRun again = RoundTrip(run);
            Assert.AreEqual("color.gold", again.Presets.CosmeticPreset(1)[(int)CosmeticKind.Color]);
            Assert.AreEqual("없는 칭호", again.Presets.CosmeticPreset(1)[CleanupCosmetics.KindCount]);
        }

        [Test]
        public void SlotsCostCellsAndStopAtFive()
        {
            var run = new CleanupRun(Save(3), 10);
            ShopOffer weaponSlot = CleanupShop.Offers(ShopTab.Convenience).Single(o => o.Kind == ShopOfferKind.WeaponPresetSlot);
            ShopOffer cosmeticSlot = CleanupShop.Offers(ShopTab.Convenience).Single(o => o.Kind == ShopOfferKind.CosmeticPresetSlot);
            Assert.IsFalse(CleanupShop.CanBuy(weaponSlot, run), "셀이 없으면 살 수 없다");
            run.Wallet.AddCells(1000);
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(CleanupShop.Buy(weaponSlot, run));
            Assert.AreEqual(5, run.Presets.WeaponSlots);
            Assert.AreEqual(700, run.Wallet.Cells);
            Assert.IsTrue(CleanupShop.SlotsMaxed(weaponSlot, run));
            Assert.IsFalse(CleanupShop.Buy(weaponSlot, run));
            Assert.AreEqual(700, run.Wallet.Cells);
            Assert.AreEqual("최대", CleanupShop.PriceText(weaponSlot, run));

            Assert.IsTrue(CleanupShop.Buy(cosmeticSlot, run));
            Assert.AreEqual(3, run.Presets.CosmeticSlots);
            Assert.AreEqual(600, run.Wallet.Cells);

            // 산 칸에 저장한 프리셋도 저장을 다시 읽으면 남는다.
            Assert.IsTrue(run.SaveWeaponPreset(4));
            CleanupRun again = RoundTrip(run);
            Assert.AreEqual(5, again.Presets.WeaponSlots);
            Assert.AreEqual(3, again.Presets.CosmeticSlots);
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, again.Presets.WeaponPreset(4));
        }
    }
}
