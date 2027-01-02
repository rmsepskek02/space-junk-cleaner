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
        // 보스와 로봇을 함께 담는 거리(칸). 로봇이 보스 옆(ArriveDistance)에 닿으면 담기 시작한다. 날아가는 동안 화면이 멀어졌다
        // 돌아오며 출렁이지 않게 한다. 그 뒤에는 파편이나 폭탄을 치우러 떨어져도(NearDistance까지) 둘 다 온전히 담고,
        // 더 멀어질수록 로봇만 따라가는 구도로 돌아간다.
        internal const float ArriveDistance = 3f;
        internal const float NearDistance = 5f;
        internal const float FarDistance = 9f;
        private const float NearTime = 0.6f;

        private float farView;
        private Vector2 center;
        private Vector2 velocity;
        private bool ready;
        private float nearView;
        private Bounds nearBounds;

        public (Vector2 Center, float HalfHeight) Step(Vector2 robot, float aspect, float currentHalfHeight,
            float bottom, float top, Bounds? glareBounds, (Vector2 Center, float RobotWeight)? sharedFocus,
            float deltaTime, bool snap, Bounds? patternBounds = null, Bounds? nearBoss = null)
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
            float near = NearWeight(robot, nearBoss, deltaTime, snap);
            bool frameNear = !frameBoss && near > 0f && aspect > 0f;
            Bounds subjects = default;
            if (frameBoss || frameNear)
            {
                subjects = frameBoss ? bossBounds.Value : nearBounds;
                subjects.Encapsulate(new Bounds(robot, new Vector3(2f, 2f, 0f)));
                subjects.Expand(new Vector3(0.4f, 0.4f, 0f));
                float fit = Mathf.Max(halfHeight,
                    Mathf.Max(subjects.extents.x / aspect, subjects.extents.y / visibleHeight));
                halfHeight = frameBoss ? fit : Mathf.Lerp(halfHeight, fit, near);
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
            if (frameNear)
                focus = Vector2.Lerp(focus, new Vector2(subjects.center.x, subjects.center.y - offset), near);

            if (snap || !ready || (focus - center).sqrMagnitude > view * view)
            {
                center = focus;
                velocity = Vector2.zero;
                ready = true;
            }
            else
                center = Vector2.SmoothDamp(center, focus, ref velocity, SmoothTime, Mathf.Infinity, deltaTime);

            if (frameNear)
            {
                // 가까이서는 보스와 로봇이 함께 들어오는 범위를 넘지 않는다. 그 밖에서는 아래 로봇 범위까지 서서히 넓어진다.
                float roomX = Mathf.Lerp(halfHeight * aspect, Mathf.Max(0f, halfHeight * aspect - subjects.extents.x), near);
                float roomY = Mathf.Lerp(halfHeight * visibleHeight, Mathf.Max(0f, halfHeight * visibleHeight - subjects.extents.y), near);
                center = Bound(center, focus, roomX, roomY);
            }

            float limitX = Mathf.Max(0f, halfHeight * aspect - 1f);
            float limitY = Mathf.Max(0f, halfHeight * (1f - bottom - top) - 1f);
            Vector2 limitCenter = target;
            if (frameBoss)
            {
                limitX = Mathf.Max(0f, halfHeight * aspect - subjects.extents.x);
                limitY = Mathf.Max(0f, halfHeight * visibleHeight - subjects.extents.y);
                limitCenter = focus;
            }

            center = Bound(center, limitCenter, limitX, limitY);
            return (center, halfHeight);
        }

        /// <summary>보스와 로봇을 함께 담는 정도(0~1). 보스가 사라지면 마지막 자리에서 서서히 풀린다.</summary>
        private float NearWeight(Vector2 robot, Bounds? nearBoss, float deltaTime, bool snap)
        {
            if (nearBoss.HasValue)
                nearBounds = nearBoss.Value;
            float distance = Mathf.Max(Mathf.Abs(robot.x - nearBounds.center.x), Mathf.Abs(robot.y - nearBounds.center.y));
            float goal = nearBoss.HasValue && (snap || nearView > 0f || distance <= ArriveDistance) ? 1f : 0f;
            nearView = snap ? goal : Mathf.MoveTowards(nearView, goal, deltaTime / NearTime);
            return Mathf.SmoothStep(0f, 1f, nearView) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(NearDistance, FarDistance, distance));
        }

        private Vector2 Bound(Vector2 point, Vector2 middle, float roomX, float roomY)
        {
            var bounded = new Vector2(
                Mathf.Clamp(point.x, middle.x - roomX, middle.x + roomX),
                Mathf.Clamp(point.y, middle.y - roomY, middle.y + roomY));
            if (bounded.x != point.x)
                velocity.x = 0f;
            if (bounded.y != point.y)
                velocity.y = 0f;
            return bounded;
        }
    }
}
