using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>카메라 추적 상태를 유지하고, 주어진 화면과 피사체로 다음 프레임의 구도를 계산한다.</summary>
    internal sealed class CleanupCameraFraming
    {
        internal const float BaseHalfHeight = 5.3f;
        private const float MinHalfWidth = BaseHalfHeight * 9f / 16f;
        private const float GlareZoom = 1.22f;
        private const float ZoomTime = 0.8f;
        private const float SmoothTime = 0.25f;

        private float farView;
        private Vector2 center;
        private Vector2 velocity;
        private bool ready;

        public (Vector2 Center, float HalfHeight) Step(Vector2 robot, float aspect, float currentHalfHeight,
            float bottom, float top, Bounds? glareBounds, (Vector2 Center, float RobotWeight)? sharedFocus,
            float deltaTime, bool snap, Bounds? patternBounds = null)
        {
            float halfHeight = currentHalfHeight;
            if (aspect > 0f)
            {
                farView = Mathf.MoveTowards(farView, glareBounds.HasValue ? 1f : 0f, deltaTime / ZoomTime);
                halfHeight = Mathf.Max(BaseHalfHeight, MinHalfWidth / aspect) *
                    Mathf.Lerp(1f, GlareZoom, Mathf.SmoothStep(0f, 1f, farView));
            }

            Bounds? bossBounds = glareBounds ?? patternBounds;
            bool frameBoss = bossBounds.HasValue && aspect > 0f;
            float visibleHeight = Mathf.Max(0.1f, 1f - bottom - top);
            Bounds subjects = default;
            if (frameBoss)
            {
                subjects = bossBounds.Value;
                subjects.Encapsulate(new Bounds(robot, new Vector3(2f, 2f, 0f)));
                subjects.Expand(new Vector3(0.4f, 0.4f, 0f));
                halfHeight = Mathf.Max(halfHeight,
                    Mathf.Max(subjects.extents.x / aspect, subjects.extents.y / visibleHeight));
            }

            float view = halfHeight * 2f;
            float visibleCenter = (bottom + (1f - top)) * 0.5f;
            float offset = (visibleCenter - 0.5f) * view;
            var target = new Vector2(robot.x, robot.y - offset);
            Vector2 focus = target;
            if (frameBoss)
                focus = new Vector2(subjects.center.x, subjects.center.y - offset);
            else if (sharedFocus is { } shared)
                focus = Vector2.Lerp(new Vector2(shared.Center.x, shared.Center.y - offset), target, shared.RobotWeight);

            if (snap || !ready || (focus - center).sqrMagnitude > view * view)
            {
                center = focus;
                velocity = Vector2.zero;
                ready = true;
            }
            else
                center = Vector2.SmoothDamp(center, focus, ref velocity, SmoothTime, Mathf.Infinity, deltaTime);

            float limitX = Mathf.Max(0f, halfHeight * aspect - 1f);
            float limitY = Mathf.Max(0f, halfHeight * (1f - bottom - top) - 1f);
            Vector2 limitCenter = target;
            if (frameBoss)
            {
                limitX = Mathf.Max(0f, halfHeight * aspect - subjects.extents.x);
                limitY = Mathf.Max(0f, halfHeight * visibleHeight - subjects.extents.y);
                limitCenter = focus;
            }

            var boundedCenter = new Vector2(
                Mathf.Clamp(center.x, limitCenter.x - limitX, limitCenter.x + limitX),
                Mathf.Clamp(center.y, limitCenter.y - limitY, limitCenter.y + limitY));
            if (boundedCenter.x != center.x)
                velocity.x = 0f;
            if (boundedCenter.y != center.y)
                velocity.y = 0f;
            center = boundedCenter;
            return (center, halfHeight);
        }
    }
}
