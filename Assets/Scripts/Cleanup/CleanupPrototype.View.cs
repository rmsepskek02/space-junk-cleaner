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

        private readonly CleanupCameraFraming cameraFraming = new();

        private bool FramePatternBoss => bossView && bossFight != null && grid.HasBoss &&
            (bossFight.Has(BossKind.Twin) || bossFight.Has(BossKind.Resonance) || bossFight.Has(BossKind.IceShell));

        // 화면 오브젝트에서 입력을 읽고 계산 결과를 실제 카메라에 적용한다.
        private void FollowRobot(bool snap = true)
        {
            (float bottom, float top) = hud != null ? hud.ObscuredFractions() : (0f, 0f);
            bool glare = bossFight != null && bossFight.Has(BossKind.Glare);
            Bounds? glareBounds = bossView && glare && grid.HasBoss ? bossView.GlareBodyBounds : null;
            (Vector2 Center, float RobotWeight)? sharedFocus = bossEngaged && bossFight != null && bossFight.SharedView && grid.HasBoss
                ? (grid.BossCenter, glare ? 0.4f : 0.5f) : null;

            Bounds? patternBounds = null;
            if (FramePatternBoss)
            {
                Bounds bounds = bossView.PatternBounds;
                if (twinView)
                    bounds.Encapsulate(twinView.PatternBounds);
                patternBounds = bounds;
            }

            var frame = cameraFraming.Step(robot.position, worldCamera.aspect, worldCamera.orthographicSize,
                bottom, top, glareBounds, sharedFocus, Time.deltaTime, snap, patternBounds,
                glareBounds.HasValue || patternBounds.HasValue ? null : NearBoss());
            worldCamera.orthographicSize = frame.HalfHeight;
            worldCamera.transform.position = new Vector3(frame.Center.x, frame.Center.y, -10f);
        }

        /// <summary>싸우는 중인 보스의 몸(분열했으면 둘 다). 화면 밖으로 잘리지 않게 카메라가 로봇과 함께 담는다.</summary>
        private Bounds? NearBoss()
        {
            if (!bossEngaged || !bossView || !grid.HasBoss)
                return null;
            Bounds bounds = bossView.FrameBounds;
            if (twinView)
                bounds.Encapsulate(twinView.FrameBounds);
            return bounds;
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
