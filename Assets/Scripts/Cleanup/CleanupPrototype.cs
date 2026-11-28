using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal sealed class CleanupPrototype : MonoBehaviour
    {
        private const int Width = 15;
        private const int Height = 27;
        private const float FlightSpeed = 5f;
        private const float ShotInterval = 0.66f;
        private const float BeamDuration = 0.12f;

        private readonly CleanupGrid grid = new(Width, Height);
        private readonly Queue<Vector2Int> path = new();
        private readonly Dictionary<Vector2Int, SpriteRenderer> debrisViews = new();
        private readonly Color mint = new(0.43f, 1f, 0.85f);
        private readonly Color muted = new(0.64f, 0.77f, 0.88f);
        private Vector2Int cell = new(7, 2);
        private Vector2Int target;
        private Vector2Int waypoint;
        private Transform robot;
        private SpriteRenderer engine;
        private SpriteRenderer beam;
        private Camera worldCamera;
        private Sprite pixel;
        private Sprite debrisSprite;
        private Sprite hullSprite;
        private TextMeshProUGUI scrapLabel;
        private TextMeshProUGUI progressLabel;
        private TextMeshProUGUI stateLabel;
        private RectTransform hud;
        private Rect safeArea;
        private Vector2Int screenSize;
        private int scrap;
        private int initialDebris;
        private float timer;
        private float beamTime;
        private Phase phase;

        private enum Phase { Seeking, Flying, Cleaning, Departing, Complete, Stalled }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InitializeMainScene()
        {
            if (SceneManager.GetActiveScene().name == "Main")
                new GameObject("Cleanup Prototype").AddComponent<CleanupPrototype>();
        }

        private void Awake()
        {
            worldCamera = Camera.main;
            if (!worldCamera)
            {
                Debug.LogError("Cleanup Prototype requires a camera tagged MainCamera.");
                enabled = false;
                return;
            }

            worldCamera.orthographic = true;
            worldCamera.orthographicSize = 5.3f;
            worldCamera.backgroundColor = new Color(0.026f, 0.043f, 0.086f);

            pixel = MakeSprite("Solid", new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }, 1);
            debrisSprite = MakeSprite("Debris", new Vector2[]
            {
                new(.06f,.28f), new(.34f,.04f), new(.83f,.12f), new(.96f,.63f),
                new(.72f,.93f), new(.24f,.78f)
            });
            hullSprite = MakeSprite("Hull", new Vector2[]
            {
                new(.05f,.14f), new(.08f,.55f), new(.37f,.92f), new(.63f,.92f),
                new(.92f,.55f), new(.95f,.14f), new(.70f,.23f), new(.30f,.23f)
            });

            CreateStars();
            CreateDebris();
            CreateRobot();
            CreateHud();
            RefreshHud("탐색 중");
            FollowRobot();
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (beam.enabled && (beamTime -= delta) <= 0f)
                beam.enabled = false;

            switch (phase)
            {
                case Phase.Seeking:
                    FindNextTarget();
                    break;
                case Phase.Flying:
                    Fly(FlightSpeed * delta);
                    break;
                case Phase.Cleaning:
                    if ((timer -= delta) <= 0f)
                        Fire();
                    break;
                case Phase.Departing:
                    if ((timer -= delta) <= 0f)
                        FindNextTarget();
                    break;
            }

            UpdateHudSafeArea();
        }

        private void LateUpdate() => FollowRobot();

        private void FindNextTarget()
        {
            if (grid.Remaining == 0)
            {
                phase = Phase.Complete;
                RefreshHud("구역 청소 완료");
                return;
            }

            if (!grid.TryFindTarget(cell, path, out target))
            {
                phase = Phase.Stalled;
                Debug.LogError("Cleanup Prototype has debris with no reachable attack position.");
                RefreshHud("경로 없음");
                return;
            }

            if (path.Count == 0)
            {
                BeginCleaning();
                return;
            }

            waypoint = path.Dequeue();
            phase = Phase.Flying;
            engine.color = mint;
            RefreshHud("이동 중");
        }

        private void Fly(float distance)
        {
            while (distance > 0f)
            {
                Vector3 destination = ToWorld(waypoint);
                Vector3 offset = destination - robot.position;
                Face(offset);
                if (offset.magnitude > distance)
                {
                    robot.position = Vector3.MoveTowards(robot.position, destination, distance);
                    return;
                }

                distance -= offset.magnitude;
                robot.position = destination;
                cell = waypoint;
                if (path.Count == 0)
                {
                    BeginCleaning();
                    return;
                }

                waypoint = path.Dequeue();
            }
        }

        private void BeginCleaning()
        {
            Face(ToWorld(target) - robot.position);
            engine.color = new Color(0.19f, 0.42f, 0.51f);
            phase = Phase.Cleaning;
            timer = 0.28f;
            RefreshHud("청소 중");
        }

        private void Fire()
        {
            Vector3 start = robot.position + robot.up * 0.36f;
            Vector3 end = ToWorld(target);
            Vector3 offset = end - start;
            beam.transform.position = (start + end) * 0.5f;
            beam.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
            beam.transform.localScale = new Vector3(offset.magnitude, 0.075f, 1f);
            beamTime = BeamDuration;
            beam.enabled = true;

            if (!grid.TryHit(target, out int reward))
            {
                debrisViews[target].color = Color.Lerp(debrisViews[target].color, Color.white, 0.28f);
                timer = ShotInterval;
                return;
            }

            Destroy(debrisViews[target].gameObject);
            debrisViews.Remove(target);
            scrap += reward;
            phase = Phase.Departing;
            timer = 0.2f;
            RefreshHud($"+{reward} 고철");
        }

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude > 0.0001f)
                robot.up = direction.normalized;
        }

        private void FollowRobot()
        {
            float halfHeight = worldCamera.orthographicSize;
            float halfWidth = halfHeight * worldCamera.aspect;
            Vector3 center = robot.position + Vector3.up * 1.05f;
            worldCamera.transform.position = new Vector3(
                ClampView(center.x, halfWidth, Width),
                ClampView(center.y, halfHeight, Height),
                -10f);
        }

        private static float ClampView(float center, float half, int size) =>
            half * 2f >= size ? (size - 1) * 0.5f : Mathf.Clamp(center, half - 0.5f, size - 0.5f - half);

        private static Vector3 ToWorld(Vector2Int coordinate) => new(coordinate.x, coordinate.y, 0f);

        private void CreateDebris()
        {
            AddCluster(7, 4, new Vector2Int[] { new(-1, 0), new(0, 0), new(1, 1), new(-1, 2) });
            AddCluster(4, 12, new Vector2Int[] { new(-1, 0), new(0, 0), new(1, 1), new(0, 2), new(2, 2) });
            AddCluster(10, 21, new Vector2Int[] { new(0, 0), new(1, 0), new(-1, 1), new(0, 2), new(2, 2) });
            initialDebris = grid.Remaining;

            foreach (var entry in grid.DebrisCells)
            {
                bool large = entry.Value.Large;
                SpriteRenderer view = CreateSprite("Debris", debrisSprite, ToWorld(entry.Key),
                    Vector2.one * (large ? 0.91f : 0.68f),
                    large ? new Color(0.84f, 0.49f, 0.25f) : new Color(0.45f, 0.57f, 0.67f), 2);
                view.transform.Rotate(0f, 0f, (entry.Key.x * 43 + entry.Key.y * 19) % 360);
                SpriteRenderer plate = CreateSprite("Debris plate", pixel, Vector3.zero, new Vector2(0.38f, 0.13f),
                    large ? new Color(1f, 0.71f, 0.38f) : new Color(0.76f, 0.84f, 0.87f), 3);
                plate.transform.SetParent(view.transform, false);
                debrisViews.Add(entry.Key, view);
            }
        }

        private void AddCluster(int x, int y, Vector2Int[] offsets)
        {
            for (int i = 0; i < offsets.Length; i++)
                grid.Add(new Vector2Int(x, y) + offsets[i], i == 1);
        }

        private void CreateRobot()
        {
            robot = new GameObject("Cleanup robot").transform;
            robot.SetParent(transform, false);
            robot.position = ToWorld(cell);
            AddRobotPart("Hull", hullSprite, Vector2.zero, new Vector2(0.95f, 1.05f), new Color(0.87f, 0.95f, 1f), 6);
            AddRobotPart("Canopy", pixel, new Vector2(0, 0.17f), new Vector2(0.28f, 0.34f), new Color(0.08f, 0.34f, 0.46f), 7);
            AddRobotPart("Left fin", pixel, new Vector2(-0.38f, -0.18f), new Vector2(0.17f, 0.13f), mint, 7);
            AddRobotPart("Right fin", pixel, new Vector2(0.38f, -0.18f), new Vector2(0.17f, 0.13f), mint, 7);
            engine = AddRobotPart("Engine", debrisSprite, new Vector2(0, -0.47f), new Vector2(0.23f, 0.45f), mint, 5);
            beam = CreateSprite("Laser", pixel, Vector3.zero, Vector2.one, mint, 8);
            beam.enabled = false;
        }

        private SpriteRenderer AddRobotPart(string label, Sprite sprite, Vector2 position, Vector2 scale, Color color, int order)
        {
            SpriteRenderer view = CreateSprite(label, sprite, position, scale, color, order);
            view.transform.SetParent(robot, false);
            return view;
        }

        private void CreateStars()
        {
            var random = new System.Random(31);
            for (int i = 0; i < 87; i++)
            {
                float size = i % 8 == 0 ? 0.055f : 0.026f;
                var position = new Vector3((float)random.NextDouble() * Width - 0.5f,
                    (float)random.NextDouble() * Height - 0.5f, 0f);
                CreateSprite("Star", pixel, position, Vector2.one * size,
                    new Color(0.46f, 0.64f, 0.77f, i % 8 == 0 ? 0.72f : 0.34f), 0);
            }
        }

        private SpriteRenderer CreateSprite(string label, Sprite sprite, Vector3 position, Vector2 scale, Color color, int order)
        {
            var view = new GameObject(label).AddComponent<SpriteRenderer>();
            view.transform.SetParent(transform, false);
            view.transform.localPosition = position;
            view.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            view.sprite = sprite;
            view.color = color;
            view.sortingOrder = order;
            return view;
        }

        private void CreateHud()
        {
            var canvas = new GameObject("Cleanup HUD", typeof(Canvas), typeof(CanvasScaler));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            scaler.matchWidthOrHeight = 0.3f;

            hud = new GameObject("Safe area", typeof(RectTransform)).GetComponent<RectTransform>();
            hud.SetParent(canvas.transform, false);
            AddLabel("섹터 01", UiFonts.Bold, new Vector2(0,1), new Vector2(20,-18), new Vector2(210,28), 17, muted);
            scrapLabel = AddLabel("", UiFonts.BoldOutline, new Vector2(1,1), new Vector2(-20,-17), new Vector2(230,42), 25, mint);
            scrapLabel.alignment = TextAlignmentOptions.Right;
            progressLabel = AddLabel("", UiFonts.Bold, new Vector2(0,1), new Vector2(20,-48), new Vector2(250,28), 17, Color.white);
            stateLabel = AddLabel("", UiFonts.Bold, new Vector2(.5f,0), new Vector2(0,20), new Vector2(340,30), 17, mint);
            stateLabel.alignment = TextAlignmentOptions.Center;
            UpdateHudSafeArea();
        }

        private TextMeshProUGUI AddLabel(string value, TMP_FontAsset font, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var label = new GameObject("HUD label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            RectTransform rect = label.rectTransform;
            rect.SetParent(hud, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            label.font = font;
            label.fontSize = fontSize;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        private void RefreshHud(string status)
        {
            scrapLabel.text = $"고철 {scrap}";
            progressLabel.text = $"청소 {initialDebris - grid.Remaining} / {initialDebris}";
            stateLabel.text = status;
        }

        private void UpdateHudSafeArea()
        {
            Vector2Int size = new(Screen.width, Screen.height);
            Rect area = Screen.safeArea;
            if (size == screenSize && area == safeArea)
                return;

            screenSize = size;
            safeArea = area;
            var dimensions = new Vector2(size.x, size.y);
            hud.anchorMin = Vector2.Scale(area.min, new Vector2(1f / dimensions.x, 1f / dimensions.y));
            hud.anchorMax = Vector2.Scale(area.max, new Vector2(1f / dimensions.x, 1f / dimensions.y));
            hud.offsetMin = hud.offsetMax = Vector2.zero;
        }

        private static Sprite MakeSprite(string label, Vector2[] polygon, int size = 48)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = label,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                var point = new Vector2((i % size + 0.5f) / size, (i / size + 0.5f) / size);
                bool inside = false;
                for (int a = 0, b = polygon.Length - 1; a < polygon.Length; b = a++)
                {
                    Vector2 from = polygon[a];
                    Vector2 to = polygon[b];
                    if ((from.y > point.y) != (to.y > point.y) &&
                        point.x < (to.x - from.x) * (point.y - from.y) / (to.y - from.y) + from.x)
                        inside = !inside;
                }
                pixels[i] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
        }

        private void OnDestroy()
        {
            ReleaseSprite(pixel);
            ReleaseSprite(debrisSprite);
            ReleaseSprite(hullSprite);
        }

        private static void ReleaseSprite(Sprite sprite)
        {
            if (!sprite)
                return;
            Destroy(sprite.texture);
            Destroy(sprite);
        }
    }
}
