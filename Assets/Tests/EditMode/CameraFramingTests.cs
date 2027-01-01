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
