using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>알림 띠 순서·높이 규칙(12-20): 보스용 전환 띠(AND-T23)와 무기 공개 카드를 피하는 띠(AND-T24).</summary>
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

        // 기준 해상도 540 폭에서 화면비별 캔버스 높이: 16:9(960), 19:9(1140), 19.5:9(1170), 21:9(1260).
        [TestCase(960f)]
        [TestCase(1140f)]
        [TestCase(1170f)]
        [TestCase(1260f)]
        public void RaisedStripSitsBetweenCardTitleAndBossBar(float canvasHeight)
        {
            // AND-T24: "보스 도전!"처럼 바로 뜨는 띠는 카드가 떠 있으면 올린 높이에 뜬다.
            // 카드 제목 위쪽 끝보다 위, 보스 체력 바 아래 끝보다 아래여야 둘 다 읽힌다. 안전 영역 여백은 실기기에서 본다.
            float titleTop = canvasHeight * CleanupWeaponReveal.CardAnchorY + CleanupWeaponReveal.TitleOffsetY +
                             CleanupWeaponReveal.TextHeight / 2f;
            float raisedCenter = canvasHeight * CleanupHud.StripRaisedAnchorY;
            Assert.Greater(raisedCenter - CleanupHud.StripHalfHeight, titleTop, "올린 띠가 카드 제목 위에 있다.");
            Assert.Less(raisedCenter + CleanupHud.StripHalfHeight, canvasHeight - CleanupHud.BossBarBottom, "올린 띠가 보스 체력 바 아래에 있다.");
            Assert.Less(canvasHeight * CleanupHud.StripAnchorY - CleanupHud.StripHalfHeight, titleTop,
                "원래 높이는 카드 제목과 겹친다(올려야 하는 이유).");
        }

        // 오른쪽 버튼 줄의 아래 끝(위에서 잰 거리): 상점 286, 보스 도전 346, 그 밑 부스터 표시 384. 하단 패널 위 끝은 아래에서 384.
        [TestCase(960f, 286f)]
        [TestCase(960f, 346f)]
        [TestCase(960f, 384f)]
        [TestCase(1140f, 346f)]
        [TestCase(1140f, 384f)]
        [TestCase(1170f, 286f)]
        [TestCase(1170f, 346f)]
        [TestCase(1170f, 384f)]
        [TestCase(1260f, 346f)]
        [TestCase(1260f, 384f)]
        public void StripStaysBelowTheRailButtons(float canvasHeight, float railBottom)
        {
            float anchor = CleanupHud.NoticeAnchor(canvasHeight, railBottom);
            float fromTop = canvasHeight * (1f - anchor);
            Assert.GreaterOrEqual(fromTop - CleanupHud.StripHalfHeight, railBottom, "띠가 오른쪽 버튼을 가린다.");
            Assert.Less(fromTop + CleanupHud.StripHalfHeight, canvasHeight - 384f, "띠가 하단 패널을 가린다.");
            Assert.LessOrEqual(anchor, CleanupHud.StripAnchorY, "원래 높이보다 올라가지 않는다.");
        }

        [Test]
        public void StripKeepsItsHeightWhenTheRailIsShort()
        {
            // 보스 도전이 열리기 전 긴 화면에서는 예전 높이 그대로다.
            Assert.AreEqual(CleanupHud.StripAnchorY, CleanupHud.NoticeAnchor(1170f, 286f));
            Assert.AreEqual(CleanupHud.StripAnchorY, CleanupHud.NoticeAnchor(0f, 286f), "화면 크기를 아직 모르면 원래 높이를 쓴다.");
        }

        // 하단 패널 위 끝(아래에서 잰 거리): 펴면 384, 접으면 80.
        [TestCase(960f, 384f)]
        [TestCase(960f, 80f)]
        [TestCase(1140f, 384f)]
        [TestCase(1170f, 384f)]
        [TestCase(1170f, 80f)]
        [TestCase(1260f, 384f)]
        public void BossStripSitsRightAboveThePanel(float canvasHeight, float panelTop)
        {
            float alone = canvasHeight * CleanupHud.PanelStripAnchor(canvasHeight, panelTop, 0f);
            Assert.AreEqual(panelTop + CleanupHud.PanelNoticeGap, alone - CleanupHud.StripHalfHeight, 0.01f, "띠가 하단 패널 바로 위에 있다.");
            float stacked = canvasHeight * CleanupHud.PanelStripAnchor(canvasHeight, panelTop, 64f);
            Assert.AreEqual(64f, stacked - alone, 0.01f, "설명이 떠 있으면 그 위에 얹는다.");
            Assert.Less(stacked + CleanupHud.StripHalfHeight, canvasHeight * CleanupHud.StripAnchorY - CleanupHud.StripHalfHeight,
                "보스가 있는 원래 높이보다 아래에 있다.");
        }

        [TestCase(1170f, 384f, 64f, true)]
        [TestCase(1140f, 384f, 64f, true)]
        [TestCase(960f, 80f, 64f, true)]
        [TestCase(960f, 384f, 0f, false)]
        public void BossStripLeavesThePanelOnlyWhenTheWeaponCardIsTooLow(float canvasHeight, float panelTop, float explain, bool stays)
        {
            // AND-T24: 긴 화면에서는 카드 글자가 패널 위 띠보다 높다. 짧은 화면에서는 겹치므로 예전처럼 카드 제목 위로 올린다.
            Assert.AreEqual(stays, CleanupHud.PanelStripClearsCard(canvasHeight, CleanupHud.PanelStripAnchor(canvasHeight, panelTop, explain)));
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
