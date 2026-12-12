using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 성운과 별 3겹으로 된 배경. 먼 겹일수록 카메라를 많이 따라가 천천히 움직여 보인다(시차).
    /// 고정 시드로 배치해 매 실행 같은 하늘이 나오며, 게임 규칙에는 관여하지 않는다.
    /// 카메라 추적(CleanupPrototype.LateUpdate) 뒤에 위치를 갱신한다.
    /// </summary>
    [DefaultExecutionOrder(100)]
    internal sealed class CleanupBackdrop : MonoBehaviour
    {
        private readonly List<Layer> layers = new();
        private readonly List<Twinkle> twinkles = new();
        private Camera worldCamera;
        private SpriteRenderer destination;
        private ChapterStage current;

        private struct Layer
        {
            public Transform Root;
            // 0이면 잔해와 같이 움직이고, 1에 가까울수록 카메라에 붙어 멀리 있는 것처럼 보인다.
            public float Depth;
        }

        private struct Twinkle
        {
            public SpriteRenderer View;
            public float Alpha;
            public float Speed;
            public float Phase;
        }

        public void Build(Camera camera, int width, int height)
        {
            worldCamera = camera;
            var random = new System.Random(5113);
            Sprite[] nebulae = CleanupArt.BackdropNebulae;
            Sprite dot = CleanupArt.BackdropStarDot;
            Sprite glint = CleanupArt.BackdropStarGlint;

            Transform nebulaLayer = AddLayer("Nebula layer", 0.85f);
            Fill(nebulaLayer, 0.85f, width, height, 1f / 36f, random, (position, i) =>
            {
                Sprite sprite = nebulae[i % nebulae.Length];
                float scale = Range(random, 4f, 6.5f);
                float alpha = Range(random, 0.28f, 0.42f);
                SpriteRenderer view = Add(nebulaLayer, sprite, position, scale, new Color(1f, 1f, 1f, alpha), -10);
                view.transform.Rotate(0f, 0f, Range(random, 0f, 360f));
            });

            Transform far = AddLayer("Far stars", 0.7f);
            Fill(far, 0.7f, width, height, 0.25f, random, (position, _) =>
                Add(far, dot, position, Range(random, 1f, 1.6f), new Color(0.55f, 0.68f, 0.85f, Range(random, 0.25f, 0.45f)), -9));

            Transform mid = AddLayer("Mid stars", 0.45f);
            Fill(mid, 0.45f, width, height, 0.12f, random, (position, _) =>
                Add(mid, dot, position, Range(random, 1.5f, 2.3f), new Color(0.66f, 0.8f, 0.94f, Range(random, 0.45f, 0.65f)), -8));

            Transform near = AddLayer("Near stars", 0.2f);
            Fill(near, 0.2f, width, height, 0.05f, random, (position, i) =>
            {
                float alpha = Range(random, 0.65f, 0.9f);
                SpriteRenderer view = Add(near, glint, position, Range(random, 1f, 1.6f), new Color(0.8f, 0.92f, 1f, alpha), -7);
                if (i % 3 == 0)
                    twinkles.Add(new Twinkle { View = view, Alpha = alpha, Speed = Range(random, 1.2f, 2.6f), Phase = Range(random, 0f, 6.28f) });
            });

            destination = Add(transform, null, Vector3.zero, 1f, Color.white, -6);
            destination.enabled = false;
            LateUpdate();
        }

        public void Show(ChapterStage stage)
        {
            current = stage;
            destination.sprite = stage?.backdrop;
            destination.enabled = destination.sprite;
        }

        private void LateUpdate()
        {
            if (!worldCamera)
                return;
            Vector3 cameraPosition = worldCamera.transform.position;
            foreach (Layer layer in layers)
                layer.Root.position = new Vector3(cameraPosition.x * layer.Depth, cameraPosition.y * layer.Depth, 0f);

            if (current != null && destination && destination.sprite)
            {
                float height = worldCamera.orthographicSize * 2f;
                float width = height * worldCamera.aspect;
                destination.transform.position = new Vector3(cameraPosition.x + current.backdropOffset.x * width,
                    cameraPosition.y + current.backdropOffset.y * height, 0f);
                destination.transform.localScale = Vector3.one * (height * current.backdropHeight / destination.sprite.bounds.size.y);
            }

            float time = Time.time;
            foreach (Twinkle twinkle in twinkles)
            {
                Color color = twinkle.View.color;
                color.a = twinkle.Alpha * (0.55f + 0.45f * Mathf.Sin(time * twinkle.Speed + twinkle.Phase));
                twinkle.View.color = color;
            }
        }

        private Transform AddLayer(string name, float depth)
        {
            Transform root = new GameObject(name).transform;
            root.SetParent(transform, false);
            layers.Add(new Layer { Root = root, Depth = depth });
            return root;
        }

        // 겹이 카메라를 따라 밀리는 만큼 넓은 영역에 고르게 흩뿌려, 맵 어디서 보든 빈 곳이 없게 한다.
        private void Fill(Transform layer, float depth, int width, int height, float density, System.Random random,
            System.Action<Vector3, int> place)
        {
            // 카메라는 맵 끝에서도 로봇을 가운데에 두어 맵 밖으로 나간다. 긴 화면(세로 크기가 커짐)과
            // Editor의 가로 Game 뷰까지 비지 않도록, 시작 때 화면 크기와 관계없이 여유를 넉넉히 둔다.
            float halfY = Mathf.Max(worldCamera.orthographicSize, 9f) + 3f;
            float halfX = Mathf.Max(worldCamera.orthographicSize * 2f, 11f) + 1f;
            float minX = -0.5f * (1f - depth) - halfX;
            float maxX = (width - 0.5f) * (1f - depth) + halfX;
            float minY = -0.5f * (1f - depth) - halfY;
            float maxY = (height - 0.5f) * (1f - depth) + halfY;
            int count = Mathf.CeilToInt((maxX - minX) * (maxY - minY) * density);
            for (int i = 0; i < count; i++)
                place(new Vector3(Range(random, minX, maxX), Range(random, minY, maxY), 0f), i);
        }

        private static SpriteRenderer Add(Transform parent, Sprite sprite, Vector3 position, float scale, Color color, int order)
        {
            var view = new GameObject("Backdrop").AddComponent<SpriteRenderer>();
            view.transform.SetParent(parent, false);
            view.transform.localPosition = position;
            view.transform.localScale = Vector3.one * scale;
            view.sprite = sprite;
            view.color = color;
            view.sortingOrder = order;
            return view;
        }

        private static float Range(System.Random random, float min, float max) =>
            min + (float)random.NextDouble() * (max - min);
    }
}
