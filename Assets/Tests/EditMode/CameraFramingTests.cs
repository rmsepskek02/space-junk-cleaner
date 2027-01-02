using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    internal sealed class CameraFramingTests
    {
        [TestCase(9f / 16f, 5.3f)]
        [TestCase(1080f / 2340f, 6.459375f)]
        [TestCase(3f / 4f, 5.3f)]
        public void CentersRobotInTheVisibleArea(float aspect, float expectedSize)
        {
            var framing = new CleanupCameraFraming();
            var frame = framing.Step(new Vector2(2f, 3f), aspect, 1f, 0.3f, 0.1f, null, null, 0f, true);
            Assert.That(frame.HalfHeight, Is.EqualTo(expectedSize).Within(0.0001f));
            Assert.That(frame.Center.x, Is.EqualTo(2f));
            Assert.That(frame.Center.y, Is.EqualTo(3f - expectedSize * 0.2f).Within(0.0001f));
        }

        [Test]
        public void SmoothsSmallMovesAndSnapsAfterLargeMoves()
        {
            var framing = new CleanupCameraFraming();
            framing.Step(Vector2.zero, 1f, 5.3f, 0f, 0f, null, null, 0f, false);
            var following = framing.Step(Vector2.right, 1f, 5.3f, 0f, 0f, null, null, 0.05f, false);
            Assert.That(following.Center.x, Is.InRange(0.001f, 0.999f));
            var jumped = framing.Step(Vector2.right * 20f, 1f, 5.3f, 0f, 0f, null, null, 0.05f, false);
            Assert.That(jumped.Center, Is.EqualTo(Vector2.right * 20f));
        }

        [Test]
        public void SharesFocusBetweenBossAndRobot()
        {
            var framing = new CleanupCameraFraming();
            var frame = framing.Step(new Vector2(4f, 0f), 1f, 5.3f, 0f, 0f, null,
                (Vector2.zero, 0.5f), 0f, true);
            Assert.That(frame.Center, Is.EqualTo(new Vector2(2f, 0f)));
        }

        [Test]
        public void GlareKeepsBothSubjectsInViewWhenFollowing()
        {
            var framing = new CleanupCameraFraming();
            const float aspect = 1080f / 2520f;
            framing.Step(Vector2.right * 4f, aspect, 5.3f, 0.3f, 0.1f, null, null, 0f, true);
            var boss = new Bounds(new Vector3(-3f, 4f, 0f), new Vector3(4f, 4f, 0f));
            var frame = framing.Step(new Vector2(4f, -2f), aspect, 5.3f, 0.3f, 0.1f, boss, null, 0.05f, false);
            float halfWidth = frame.HalfHeight * aspect;
            Assert.That(frame.Center.x - halfWidth, Is.LessThanOrEqualTo(-5f));
            Assert.That(frame.Center.x + halfWidth, Is.GreaterThanOrEqualTo(5f));
            Assert.That(frame.Center.y - frame.HalfHeight * 0.4f, Is.LessThanOrEqualTo(-3f));
            Assert.That(frame.Center.y + frame.HalfHeight * 0.8f, Is.GreaterThanOrEqualTo(6f));
        }

        // 화면비와 하단 패널·상단 체력 바가 가리는 비율(HUD 높이 384, 170을 캔버스 높이로 나눈 값).
        private static readonly (float Aspect, float Bottom, float Top)[] Screens =
        {
            (1080f / 2340f, 384f / 1170f, 170f / 1170f), (1080f / 2280f, 384f / 1140f, 170f / 1140f),
            (1080f / 2520f, 384f / 1260f, 170f / 1260f), (1080f / 1920f, 0.4f, 170f / 960f), (1536f / 2048f, 0.4f, 170f / 960f)
        };

        // 3×3칸 보스의 몸과 흔들림이 닿는 끝(CleanupBossView.FrameBounds).
        private static readonly Bounds Boss = new(new Vector3(8f, 16f, 0f), new Vector3(3.25f, 3.25f, 0f));

        private static void AssertInside((Vector2 Center, float HalfHeight) frame, (float Aspect, float Bottom, float Top) screen, Bounds subject, string what)
        {
            const float slack = 0.001f;
            float halfWidth = frame.HalfHeight * screen.Aspect, height = frame.HalfHeight * 2f;
            Assert.GreaterOrEqual(subject.min.x, frame.Center.x - halfWidth - slack, what + " 왼쪽");
            Assert.LessOrEqual(subject.max.x, frame.Center.x + halfWidth + slack, what + " 오른쪽");
            Assert.GreaterOrEqual(subject.min.y, frame.Center.y - frame.HalfHeight + screen.Bottom * height - slack, what + " 아래");
            Assert.LessOrEqual(subject.max.y, frame.Center.y + frame.HalfHeight - screen.Top * height + slack, what + " 위");
        }

        [Test]
        public void NearBossAndRobotStayInViewFromEveryStandingCell()
        {
            // 보스 옆 공격 자리부터 시한 폭탄(보스 가운데에서 4칸)을 치우는 자리까지.
            foreach (var screen in Screens)
                for (int x = -5; x <= 5; x++)
                    for (int y = -5; y <= 3; y++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) < 2)
                            continue;
                        var robot = new Vector2(Boss.center.x + x, Boss.center.y + y);
                        var frame = new CleanupCameraFraming().Step(robot, screen.Aspect, 5.3f, screen.Bottom, screen.Top, null, null, 0f, true, null, Boss);
                        string at = $"화면비 {screen.Aspect:0.000}, 로봇 ({x}, {y})";
                        AssertInside(frame, screen, Boss, at + " 보스");
                        AssertInside(frame, screen, new Bounds(robot, new Vector3(2f, 2f, 0f)), at + " 로봇");
                    }
        }

        [Test]
        public void NearBossKeepsTheUsualZoomBesideTheBossOnPhones()
        {
            foreach (float aspect in new[] { 1080f / 2340f, 1080f / 2280f, 1080f / 2520f })
            {
                float canvas = 540f / aspect, bottom = 384f / canvas, top = 170f / canvas;
                float usual = new CleanupCameraFraming().Step(Vector2.zero, aspect, 5.3f, bottom, top, null, null, 0f, true).HalfHeight;
                foreach (Vector2 side in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                {
                    Vector2 robot = (Vector2)Boss.center + side * 2f;
                    Assert.That(new CleanupCameraFraming().Step(robot, aspect, 5.3f, bottom, top, null, null, 0f, true, null, Boss).HalfHeight,
                        Is.EqualTo(usual).Within(0.0001f), "휴대폰에서 보스 옆에 서면 화면이 멀어지지 않는다.");
                }
            }
        }

        [Test]
        public void FarRobotIsFollowedAsBeforeUntilItReachesTheBoss()
        {
            var screen = Screens[0];
            var before = new CleanupCameraFraming();
            var after = new CleanupCameraFraming();
            var robot = new Vector2(Boss.center.x, 2f);
            before.Step(robot, screen.Aspect, 5.3f, screen.Bottom, screen.Top, null, null, 0f, true);
            after.Step(robot, screen.Aspect, 5.3f, screen.Bottom, screen.Top, null, null, 0f, true);
            while (Boss.center.y - robot.y > CleanupCameraFraming.ArriveDistance + 0.2f)
            {
                robot.y += 0.1f;
                var old = before.Step(robot, screen.Aspect, 5.3f, screen.Bottom, screen.Top, null, null, 0.02f, false);
                var now = after.Step(robot, screen.Aspect, 5.3f, screen.Bottom, screen.Top, null, null, 0.02f, false, null, Boss);
                Assert.AreEqual(old.HalfHeight, now.HalfHeight);
                Assert.AreEqual(old.Center, now.Center);
            }
        }

        [Test]
        public void NearFramingReleasesSmoothlyAfterTheBossIsGone()
        {
            var screen = Screens[4];
            var framing = new CleanupCameraFraming();
            Vector2 robot = (Vector2)Boss.center + Vector2.down * 2f;
            float size = framing.Step(robot, screen.Aspect, 5.3f, screen.Bottom, screen.Top, null, null, 0f, true, null, Boss).HalfHeight;
            Assert.Greater(size, 5.3f, "태블릿에서는 조금 멀리서 본다.");
            for (int i = 0; i < 40; i++)
            {
                float next = framing.Step(robot, screen.Aspect, size, screen.Bottom, screen.Top, null, null, 0.02f, false).HalfHeight;
                Assert.LessOrEqual(next, size + 0.0001f);
                Assert.Less(size - next, 0.1f, "한 번에 당겨지지 않는다.");
                size = next;
            }
            Assert.That(size, Is.EqualTo(5.3f).Within(0.0001f));
        }

        [Test]
        public void GlareZoomReturnsToNormalAfterBossDisappears()
        {
            var framing = new CleanupCameraFraming();
            var wide = framing.Step(Vector2.zero, 1f, 5.3f, 0f, 0f, new Bounds(Vector3.zero, Vector3.one), null, 0.8f, true);
            Assert.That(wide.HalfHeight, Is.EqualTo(5.3f * 1.22f).Within(0.0001f));
            var restored = framing.Step(Vector2.zero, 1f, wide.HalfHeight, 0f, 0f, null, null, 0.8f, true);
            Assert.That(restored.HalfHeight, Is.EqualTo(5.3f).Within(0.0001f));
        }
    }
}
