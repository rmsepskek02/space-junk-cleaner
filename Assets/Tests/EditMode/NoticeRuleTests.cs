using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>알림 띠 순서 규칙(12-20): 보스용 전환 띠(AND-T23)와 무기 공개 카드 뒤 띠(AND-T24).</summary>
    internal sealed class NoticeRuleTests
    {
        private static readonly object RunA = new();
        private static readonly object RunB = new();

        [Test]
        public void SameRunAnnouncesEachLoadoutChange()
        {
            var notice = new BossLoadoutNotice();
            Assert.IsNull(notice.Tick(RunA, false, false));
            Assert.AreEqual(BossLoadoutNotice.Swapped, notice.Tick(RunA, true, false));
            Assert.IsNull(notice.Tick(RunA, true, false), "같은 상태에서는 다시 알리지 않는다.");
            Assert.AreEqual(BossLoadoutNotice.Restored, notice.Tick(RunA, false, false));
            Assert.IsNull(notice.Tick(RunA, false, false));
        }

        [Test]
        public void ReloadedRunAlreadyOnBossLoadoutAnnouncesOnce()
        {
            // AND-T23: QA 이동·앱 재실행·클라우드 불러오기로 새로 읽은 진행이 처음부터 보스용 장착이다.
            var notice = new BossLoadoutNotice();
            Assert.IsNull(notice.Tick(RunA, false, false));
            Assert.AreEqual(BossLoadoutNotice.Swapped, notice.Tick(RunB, true, false));
            Assert.IsNull(notice.Tick(RunB, true, false));
            Assert.AreEqual(BossLoadoutNotice.Restored, notice.Tick(RunB, false, false), "보스전이 끝나면 돌아왔다고 알린다.");
        }

        [Test]
        public void FirstFrameOnBossLoadoutAnnounces()
        {
            // 앱을 보스 스테이지에서 다시 열면 첫 프레임부터 보스용 장착이다.
            Assert.AreEqual(BossLoadoutNotice.Swapped, new BossLoadoutNotice().Tick(RunA, true, false));
            Assert.IsNull(new BossLoadoutNotice().Tick(RunA, false, false));
        }

        [Test]
        public void ReloadedRunWithoutBossLoadoutStaysQuiet()
        {
            var notice = new BossLoadoutNotice();
            Assert.AreEqual(BossLoadoutNotice.Swapped, notice.Tick(RunA, true, false));
            Assert.IsNull(notice.Tick(RunB, false, false), "새로 읽은 진행이 보통 장착이면 돌아왔다고 하지 않는다.");
        }

        [Test]
        public void SettlementStaysQuietAndAnnouncesBossLoadoutAfterward()
        {
            var notice = new BossLoadoutNotice();
            Assert.IsNull(notice.Tick(RunA, false, true));
            Assert.IsNull(notice.Tick(RunA, true, true), "정산 중에는 알리지 않는다.");
            Assert.AreEqual(BossLoadoutNotice.Swapped, notice.Tick(RunA, true, false), "정산이 보스전에서 끝나면 한 번 알린다.");

            var other = new BossLoadoutNotice();
            Assert.AreEqual(BossLoadoutNotice.Swapped, other.Tick(RunA, true, false));
            Assert.IsNull(other.Tick(RunA, true, true));
            Assert.IsNull(other.Tick(RunA, false, true));
            Assert.IsNull(other.Tick(RunA, false, false), "정산 중 보스전이 끝났으면 복귀 요약이 알리므로 띠는 없다.");
        }

        [Test]
        public void LoadedBossStageRunIsAnnounced()
        {
            // 실제 진행: 보스용 프리셋을 정한 진행을 보스 스테이지(5)에서 새로 읽는다.
            CleanupSaveData data = TestRuns.Save(5);
            data.ownedWeapons = (1 << (int)CleanupWeapon.Pulse) | (1 << (int)CleanupWeapon.Focused) | (1 << (int)CleanupWeapon.Chain);
            data.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused };
            data.weaponPresetSlots = 2;
            data.weaponPresets = new[] { (int)CleanupWeapon.Chain, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
            data.bossPreset = 1;
            var before = new CleanupRun(TestRuns.Save(4), 10);
            var reloaded = new CleanupRun(data, 10);
            Assert.IsTrue(reloaded.BossLoadoutActive);

            var notice = new BossLoadoutNotice();
            Assert.IsNull(notice.Tick(before, before.BossLoadoutActive, false));
            Assert.AreEqual(BossLoadoutNotice.Swapped, notice.Tick(reloaded, reloaded.BossLoadoutActive, false));
        }

        [TestCase(false, 0, false)]
        [TestCase(true, 0, true)]
        [TestCase(false, 1, true)]
        [TestCase(true, 2, true)]
        public void WeaponCardHoldsStrip(bool showing, int pending, bool blocks)
        {
            // AND-T24: "레벨 상승!" 카드가 떠 있거나 기다리면 특성 연구 띠를 꺼내지 않는다.
            Assert.AreEqual(blocks, CleanupNoticeRules.WeaponCardBlocksStrip(showing, pending));
        }
    }
}
