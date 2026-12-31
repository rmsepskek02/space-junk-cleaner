using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    // 카메라와 화면 오브젝트 생성 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupPrototype
    {
        private void UpdateLens()
        {
            if (lens)
                lens.color = ShotColor(CleanupWeapon.Laser);
        }

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude > 0.0001f)
                robot.up = direction.normalized;
        }

        // 화면비에 따른 카메라 크기(반응형). 기본 세로 반폭 5.3(9:16에서 가로 약 6칸)이고,
        // 세로로 긴 화면에서는 가로가 최소 그만큼 보이도록 세로 크기를 늘린다. 넓은 화면은 5.3 그대로라 옆이 더 보인다.
        private const float BaseOrthographicSize = 5.3f;
        private const float MinHalfWidth = BaseOrthographicSize * 9f / 16f;

        private void FitCamera()
        {
            float aspect = worldCamera.aspect;
            if (aspect <= 0f)
                return;
            // 눈부심(시리우스)은 로봇이 4칸 물러나므로 그 보스전 동안만 조금 멀리서 본다. 켜질 때마다 당겼다 놓으면 어지러워 보스전 내내 둔다.
            bool wide = bossView && bossFight != null && bossFight.Has(BossKind.Glare) && grid.HasBoss;
            farView = Mathf.MoveTowards(farView, wide ? 1f : 0f, Time.deltaTime / 0.8f);
            worldCamera.orthographicSize = Mathf.Max(BaseOrthographicSize, MinHalfWidth / aspect) * Mathf.Lerp(1f, GlareZoom, Mathf.SmoothStep(0f, 1f, farView));
        }

        private const float GlareZoom = 1.22f;
        private float farView;

        // 카메라가 로봇을 따라가는 지연(초). 로봇이 움직이면 이만큼 늦게 부드럽게 따라간다.
        private const float CameraSmoothTime = 0.25f;
        private Vector2 cameraFocus;
        private Vector2 cameraVelocity;
        private bool cameraReady;

        /// <summary>
        /// 로봇을 보이는 영역(상단 HUD와 하단 패널 사이) 가운데에 둔다. 맵 끝에서도 멈추지 않고 로봇을 따라가며,
        /// 맵 밖은 배경(성운·별)이 이어진다. snap이면 지연 없이 바로 맞춘다(시작, 스테이지 전환).
        /// 보스 이름·체력 바는 HUD에 고정해 보여 주므로 카메라가 보스를 따로 비추지 않는다.
        /// </summary>
        private void FollowRobot(bool snap = true)
        {
            // 폴더블 접기·펴기처럼 화면 크기가 바뀌어도 매 프레임 맞춘다.
            FitCamera();
            float halfHeight = worldCamera.orthographicSize;
            (float bottom, float top) = hud != null ? hud.ObscuredFractions() : (0f, 0f);
            bool frameGlareBoss = bossView && bossFight != null && bossFight.Has(BossKind.Glare) && grid.HasBoss;
            Bounds subjects = default;
            float aspect = worldCamera.aspect;
            float visibleHeight = Mathf.Max(0.1f, 1f - bottom - top);
            if (frameGlareBoss && aspect > 0f)
            {
                subjects = bossView.GlareBodyBounds;
                subjects.Encapsulate(new Bounds(robot.position, new Vector3(2f, 2f, 0f)));
                subjects.Expand(new Vector3(0.4f, 0.4f, 0f));
                halfHeight = Mathf.Max(halfHeight,
                    Mathf.Max(subjects.extents.x / aspect, subjects.extents.y / visibleHeight));
                worldCamera.orthographicSize = halfHeight;
            }

            float view = halfHeight * 2f;
            float visibleCenter = (bottom + (1f - top)) * 0.5f;
            float offset = (visibleCenter - 0.5f) * view;
            var target = new Vector2(robot.position.x, robot.position.y - offset);
            // 보스 몸을 봐야 하는 보스전은 보스와 로봇 사이를 비춘다. 로봇만 따라가면 자리를 옮길 때마다 화면이 흔들린다.
            Vector2 focus = target;
            if (frameGlareBoss && aspect > 0f)
                focus = new Vector2(subjects.center.x, subjects.center.y - offset);
            else if (bossEngaged && bossFight != null && bossFight.SharedView && grid.HasBoss)
                focus = Vector2.Lerp(new Vector2(grid.BossCenter.x, grid.BossCenter.y - offset), target, bossFight.Has(BossKind.Glare) ? 0.4f : 0.5f);
            // 너무 멀리 떨어졌으면(순간 이동 등) 따라가지 않고 바로 맞춘다.
            if (snap || !cameraReady || (focus - cameraFocus).sqrMagnitude > view * view)
            {
                cameraFocus = focus;
                cameraVelocity = Vector2.zero;
                cameraReady = true;
            }
            else
            {
                cameraFocus = Vector2.SmoothDamp(cameraFocus, focus, ref cameraVelocity, CameraSmoothTime,
                    Mathf.Infinity, Time.deltaTime);
            }
            // Keep one world unit around the robot inside the visible playfield.
            const float edgeClearance = 1f;
            float limitX = Mathf.Max(0f, halfHeight * worldCamera.aspect - edgeClearance);
            float limitY = Mathf.Max(0f, halfHeight * (1f - bottom - top) - edgeClearance);
            var boundedFocus = new Vector2(
                Mathf.Clamp(cameraFocus.x, target.x - limitX, target.x + limitX),
                Mathf.Clamp(cameraFocus.y, target.y - limitY, target.y + limitY));
            if (frameGlareBoss && aspect > 0f)
            {
                float slackX = Mathf.Max(0f, halfHeight * aspect - subjects.extents.x);
                float slackY = Mathf.Max(0f, halfHeight * visibleHeight - subjects.extents.y);
                boundedFocus = new Vector2(Mathf.Clamp(cameraFocus.x, focus.x - slackX, focus.x + slackX),
                    Mathf.Clamp(cameraFocus.y, focus.y - slackY, focus.y + slackY));
            }
            if (boundedFocus.x != cameraFocus.x)
                cameraVelocity.x = 0f;
            if (boundedFocus.y != cameraFocus.y)
                cameraVelocity.y = 0f;
            cameraFocus = boundedFocus;
            worldCamera.transform.position = new Vector3(cameraFocus.x, cameraFocus.y, -10f);
        }

        private static Vector3 ToWorld(Vector2Int coordinate) => new(coordinate.x, coordinate.y, 0f);

        private void CreateDebrisViews()
        {
            foreach (var entry in grid.DebrisCells)
                if (!entry.Value.IsBoss)
                    CreateDebrisView(entry.Key, entry.Value);
        }

        // 전용 그림이 없어 다른 그림을 빌려 쓸 때만 색으로 구분한다(장벽 = 푸른빛, 폭탄 = 연료통에 붉은빛).
        private static Color ArtTint(CleanupGrid.Debris debris, Sprite art) =>
            debris.IsBarrier && art != CleanupArt.DebrisBarrier ? BarrierTint
            : debris.Special == DebrisSpecial.Bomb && art != CleanupArt.DebrisBomb ? BombTint
            : Color.white;

        private void CreateDebrisView(Vector2Int coordinate, CleanupGrid.Debris debris)
        {
            (float size, Color shell, Color plateColor) = debris.Kind switch
            {
                CleanupBalance.DebrisKind.Light => (0.54f, new Color(0.44f, 0.62f, 0.71f), new Color(0.76f, 0.84f, 0.87f)),
                CleanupBalance.DebrisKind.Metal => (0.72f, new Color(0.42f, 0.49f, 0.66f), new Color(0.68f, 0.76f, 0.9f)),
                _ => (0.91f, new Color(0.84f, 0.49f, 0.25f), new Color(1f, 0.71f, 0.38f))
            };
            Sprite art = debris.Special switch
            {
                DebrisSpecial.Bomb when CleanupArt.DebrisBomb => CleanupArt.DebrisBomb,
                DebrisSpecial.Fuel or DebrisSpecial.Bomb when CleanupArt.DebrisFuel => CleanupArt.DebrisFuel,
                _ when debris.IsBarrier && CleanupArt.DebrisBarrier => CleanupArt.DebrisBarrier,
                DebrisSpecial.Crate when CleanupArt.DebrisCrate => CleanupArt.DebrisCrate,
                DebrisSpecial.DataChip when CleanupArt.DebrisDataChip => CleanupArt.DebrisDataChip,
                _ when debris.IsDrone => CleanupArt.BossDrone,
                DebrisSpecial.Ice or DebrisSpecial.Lamp or DebrisSpecial.Dust => Battle.Info.Boss?.fragment,
                _ when debris.IsFragment => Battle.Info.Boss?.fragment,
                _ when Battle.Info.Definition?.OwnDebris(debris.Kind) is { } own => own[CleanupArt.VariantOf(coordinate, own.Length)],
                _ => null
            };
            if (!art)
                art = CleanupArt.Debris(debris.Kind, coordinate);
            SpriteRenderer view = art
                ? CreateSprite("Debris", art, ToWorld(coordinate), Vector2.one * DebrisArtScale, ArtTint(debris, art), 2)
                : CreateSprite("Debris", debrisSprite, ToWorld(coordinate), Vector2.one * size, shell, 2);
            view.transform.Rotate(0f, 0f, (coordinate.x * 43 + coordinate.y * 19) % 360);
            debrisViews.Add(coordinate, view);
            if (art)
                return;

            SpriteRenderer plate = CreateSprite("Debris plate", pixel, Vector3.zero, new Vector2(0.38f, 0.13f), plateColor, 3);
            plate.transform.SetParent(view.transform, false);
        }

        private void CreateRobot()
        {
            robot = new GameObject("Cleanup robot").transform;
            robot.SetParent(transform, false);
            robot.position = ToWorld(cell);
            Sprite body = CleanupArt.RobotBody;
            Sprite thruster = CleanupArt.RobotThruster;
            if (body && thruster)
            {
                // 본체 그림의 레이저 발사구는 중심에서 0.36칸 앞이다. 불꽃은 흰색 그림에 상태 색을 입힌다.
                CreateCosmeticParts(AddRobotPart("Body", body, Vector2.zero, Vector2.one, Color.white, 6));
                // 발사구 렌즈에 현재 레이저 레벨 색 빛을 겹친다.
                if (CleanupArt.BackdropStarDot)
                    lens = AddRobotPart("Lens", CleanupArt.BackdropStarDot, new Vector2(0f, 0.36f), Vector2.one * 2.2f, mint, 7);
                engine = AddRobotPart("Engine", thruster, new Vector2(0, -0.6f), Vector2.one, mint, 5);
            }
            else
            {
                AddRobotPart("Hull", hullSprite, Vector2.zero, new Vector2(0.95f, 1.05f), new Color(0.87f, 0.95f, 1f), 6);
                AddRobotPart("Canopy", pixel, new Vector2(0, 0.17f), new Vector2(0.28f, 0.34f), new Color(0.08f, 0.34f, 0.46f), 7);
                AddRobotPart("Left fin", pixel, new Vector2(-0.38f, -0.18f), new Vector2(0.17f, 0.13f), mint, 7);
                AddRobotPart("Right fin", pixel, new Vector2(0.38f, -0.18f), new Vector2(0.17f, 0.13f), mint, 7);
                engine = AddRobotPart("Engine", debrisSprite, new Vector2(0, -0.47f), new Vector2(0.23f, 0.45f), mint, 5);
            }
            beam = CreateSprite("Laser", pixel, Vector3.zero, Vector2.one, mint, 8);
            beam.enabled = false;
            pulseFlash = CreateSprite("Pulse flash", pulseSprite, Vector3.zero, Vector2.one,
                new Color(Lilac.r, Lilac.g, Lilac.b, 0.42f), 4);
            pulseFlash.enabled = false;
            cutterFlash = CreateSprite("Cutter arc", cutterSprite, Vector3.zero, Vector2.one * 4.2f,
                new Color(0.6f, 1f, 0.72f, 0.78f), 7);
            cutterFlash.enabled = false;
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
            // 카메라가 맵 밖까지 로봇을 따라가므로 맵 둘레에도 별을 깐다.
            const float margin = 12f;
            for (int i = 0; i < 900; i++)
            {
                float size = i % 8 == 0 ? 0.055f : 0.026f;
                var position = new Vector3((float)random.NextDouble() * (CleanupStage.MapWidth + margin * 2f) - 0.5f - margin,
                    (float)random.NextDouble() * (CleanupStage.MaxHeight + margin * 2f) - 0.5f - margin, 0f);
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
    }
}
