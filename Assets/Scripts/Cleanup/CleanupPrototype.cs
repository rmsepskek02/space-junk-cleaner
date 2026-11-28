using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    internal sealed class CleanupPrototype : MonoBehaviour
    {
        private const float BeamDuration = 0.12f;
        private const float PulseDuration = 0.2f;
        private readonly CleanupShots shots = new();
        private const float WarpDuration = 1f;
        private const float WarpRise = 3.5f;
        private static readonly Color Violet = new(0.66f, 0.55f, 1f);

        private CleanupGrid grid;
        private readonly List<Vector2Int> removed = new();
        private readonly Queue<Vector2Int> path = new();
        private Vector2Int pierceEnd;
        private readonly Dictionary<Vector2Int, SpriteRenderer> debrisViews = new();
        private readonly Dictionary<Vector2Int, Color> hitViewColors = new();
        private readonly Color mint = new(0.43f, 1f, 0.85f);
        private const float DebrisArtScale = 0.8f;
        private static readonly Color LaserHeat = new(1f, 0.45f, 0.32f);
        private static readonly Color Lilac = new(0.75f, 0.66f, 1f);
        private static readonly Color Amber = new(1f, 0.74f, 0.38f);
        private Vector2Int cell;
        private Vector2Int target;
        private Vector2Int waypoint;
        private Transform robot;
        private SpriteRenderer engine;
        private CleanupEffects effects;
        private CleanupCelebration celebration;
        private SpriteRenderer lens;
        private SpriteRenderer beam;
        private SpriteRenderer pulseFlash;
        private SpriteRenderer cutterFlash;
        private Sprite cutterSprite;
        private float cutterTime;
        private Camera worldCamera;
        private Sprite pixel;
        private Sprite debrisSprite;
        private Sprite hullSprite;
        private Sprite pulseSprite;
        private CleanupRun run;
        private CleanupHud hud;
        private CleanupSave save;
        private long? pausedAt;
        private double combatTime;
        private float timer;
        private float beamTime;
        private float pulseTime;
        private Phase phase;
        private Vector3 warpOrigin;
        private int warpChips;

        private enum Phase { Seeking, Flying, Cleaning, Departing, StageClear, Warping, Stalled }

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
            pulseSprite = MakeSprite("Pulse impact", new Vector2[]
            {
                new(.5f, 0f), new(.85f, .15f), new(1f, .5f), new(.85f, .85f),
                new(.5f, 1f), new(.15f, .85f), new(0f, .5f), new(.15f, .15f)
            });

            var arc = new Vector2[26];
            for (int i = 0; i <= 12; i++)
            {
                float angle = (i * 10f - 60f) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                arc[i] = Vector2.one * 0.5f + direction * 0.48f;
                arc[arc.Length - 1 - i] = Vector2.one * 0.5f + direction * 0.35f;
            }
            cutterSprite = MakeSprite("Cutter arc", arc, 96);

            if (CleanupArt.HasBackdrop)
            {
                var backdrop = new GameObject("Cleanup backdrop").AddComponent<CleanupBackdrop>();
                backdrop.transform.SetParent(transform, false);
                backdrop.Build(worldCamera, CleanupStage.MapWidth, CleanupStage.MaxHeight);
            }
            else
            {
                CreateStars();
            }
            save = new CleanupSave(Application.persistentDataPath);
            CleanupSaveData restored = save.Load();
            int stageIndex = restored?.stage ?? 1;
            grid = CleanupStage.Build(stageIndex);
            run = new CleanupRun(restored, grid.Remaining);
            cell = restored?.cell ?? run.Info.StartCell;
            if (restored != null)
            {
                removed.AddRange(restored.removed);
                foreach (Vector2Int cleared in removed)
                    grid.RemoveRestoredDebris(cleared);
            }

            hud = new CleanupHud(transform, BuyUpgrade, EquipWeapon, DrawWeapon, ToggleAutoDraw,
                BuyResearch, RequestReturn, ConfirmReturn);
            if (restored != null)
                ApplyOffline(restored.savedAtUtcMs, UtcNow());
            else
                SaveProgress(UtcNow());

            CreateDebrisViews();
            CreateRobot();
            UpdateLens();
            effects = new GameObject("Cleanup effects").AddComponent<CleanupEffects>();
            effects.transform.SetParent(transform, false);
            celebration = new GameObject("Cleanup celebration").AddComponent<CleanupCelebration>();
            celebration.transform.SetParent(transform, false);
            phase = Phase.Seeking;
            hud.Refresh(run);
            FollowRobot();
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (beam.enabled && (beamTime -= delta) <= 0f)
                beam.enabled = false;
            if (pulseFlash.enabled)
            {
                pulseTime -= delta;
                pulseFlash.enabled = pulseTime > 0f;
                pulseFlash.transform.localScale = Vector3.one * Mathf.Lerp(3f, 0.8f, pulseTime / PulseDuration);
            }

            if (cutterFlash.enabled && (cutterTime -= delta) <= 0f)
                cutterFlash.enabled = false;

            hud.UpdateSafeArea();
            hud.Tick(delta);
            if (phase == Phase.Warping)
            {
                Warp(delta);
                return;
            }
            if (pausedAt.HasValue || hud.IsReturnSummaryOpen || hud.IsReturnConfirmOpen || hud.IsChipGainShowing)
                return;

            combatTime += delta;
            if (run.AutoDraw && run.CanDraw)
            {
                run.SpendAutomatically();
                RefreshWeaponProgress();
                UpdateLens();
            }

            switch (phase)
            {
                case Phase.Seeking:
                    FindNextTarget();
                    break;
                case Phase.Flying:
                    Fly(run.FlightSpeed * delta);
                    break;
                case Phase.Cleaning:
                    if (shots.Next(run) <= combatTime)
                        Fire();
                    break;
                case Phase.Departing:
                    if ((timer -= delta) <= 0f)
                        FindNextTarget();
                    break;
                case Phase.StageClear:
                    if ((timer -= delta) <= 0f)
                        NextStage();
                    break;
            }

        }

        private void LateUpdate()
        {
            if (phase != Phase.Warping)
                FollowRobot();
        }

        private void OnApplicationPause(bool paused)
        {
            if (run == null)
                return;

            if (paused)
            {
                if (pausedAt.HasValue)
                    return;

                pausedAt = UtcNow();
                // 귀환은 이미 저장됐으므로 연출만 끝낸다. 확인 창은 복귀 뒤 다시 누르게 닫는다.
                if (phase == Phase.Warping)
                    FinishWarp();
                hud.CloseReturnConfirm();
                grid.ResetDamage();
                foreach (var hit in hitViewColors)
                    debrisViews[hit.Key].color = hit.Value;
                hitViewColors.Clear();
                SaveProgress(pausedAt.Value);
                return;
            }

            if (pausedAt is not long since)
                return;

            pausedAt = null;
            int previousStage = run.Stage;
            int previouslyRemoved = removed.Count;
            ApplyOffline(since, UtcNow());
            if (run.Stage != previousStage)
                RebuildStageViews();
            else
                for (int i = previouslyRemoved; i < removed.Count; i++)
                    RemoveDebrisView(removed[i]);

            robot.position = ToWorld(cell);
            beam.enabled = false;
            pulseFlash.enabled = false;
            cutterFlash.enabled = false;
            shots.Reset();
            engine.color = mint;
            phase = Phase.Seeking;
            hud.Refresh(run);
            UpdateLens();
            FollowRobot();
        }

        private void OnApplicationQuit()
        {
            if (run != null && !pausedAt.HasValue)
                SaveProgress(UtcNow());
        }

        private void ApplyOffline(long since, long now)
        {
            // 기기 시각이 저장 시각보다 이전이면 정산하지 않고 기준 시각만 새로 저장한다.
            string fromStage = run.Info.Name;
            double oldScrap = run.Scrap;
            double elapsed = (now - since) / 1000d;
            bool capped = elapsed > CleanupBalance.OfflineCapSeconds;
            CleanupOffline.Result result = default;
            if (elapsed > 0d)
                result = CleanupOffline.Advance(ref grid, run, removed, ref cell,
                    System.Math.Min(elapsed, CleanupBalance.OfflineCapSeconds));

            SaveProgress(now);
            if (result.Debris > 0 || result.StagesCleared > 0 || result.AcquiredWeapons != 0 || result.UpgradeScrap > 0d)
                hud.ShowReturnSummary(result.Debris, run.Scrap - oldScrap + result.DrawScrap + result.UpgradeScrap,
                    result.DrawScrap, result.UpgradeScrap, result.AcquiredWeapons, result.Chips, fromStage, run.Info.Name, capped);
        }

        private void SaveProgress(long now) => save.Write(run, removed, cell, now);
        private static long UtcNow() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private void FindNextTarget()
        {
            if (grid.Remaining == 0)
            {
                // 스테이지 완료. 완료 띠를 잠깐 보여 준 뒤 다음 스테이지로 넘어간다.
                // 보스 격파 축하(CleanupCelebration)는 3단계 보스 스테이지에서 쓴다.
                phase = Phase.StageClear;
                timer = CleanupBalance.StageClearPause;
                engine.color = mint;
                hud.ShowStageClear(run.Info.Name);
                return;
            }

            if (!grid.TryFindTarget(cell, path, out target))
            {
                phase = Phase.Stalled;
                Debug.LogError("Cleanup Prototype has debris with no reachable attack position.");
                hud.Refresh(run, stalled: true);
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
            shots.Begin(combatTime, run.AimTime);
        }

        private void Fire()
        {
            int clearedBefore = removed.Count;
            shots.FireDue(combatTime, grid, run, removed, cell, target, ShowHit, OnDebrisCleared, ShowPulse);
            if (removed.Count != clearedBefore)
            {
                run.SpendAutomatically();
                RefreshWeaponProgress();
                UpdateLens();
            }
            if (!grid.ContainsDebris(target))
            {
                phase = Phase.Departing;
                timer = CleanupBalance.DepartureTime;
            }
        }

        private void ShowHit(CleanupWeapon weapon, Vector2Int from, Vector2Int coordinate)
        {
            Vector3 end = ToWorld(coordinate);
            SpriteRenderer view = debrisViews[coordinate];
            hitViewColors.TryAdd(coordinate, view.color);
            Color hitColor = view.sprite == debrisSprite ? Color.white : LaserHeat;
            view.color = Color.Lerp(view.color, hitColor, 0.28f);
            if (weapon == CleanupWeapon.Cutter)
            {
                cutterFlash.transform.position = robot.position;
                cutterFlash.transform.rotation = robot.rotation;
                cutterTime = PulseDuration;
                cutterFlash.enabled = true;
                return;
            }

            if (weapon == CleanupWeapon.Laser && from != cell)
            {
                if (coordinate != pierceEnd)
                {
                    Vector3 direction = (end - robot.position).normalized;
                    effects.PlayImpact(end - direction * 0.2f, direction);
                }
                return;
            }

            Vector3 start = from == cell ? robot.position + robot.up * 0.36f : ToWorld(from);
            if (weapon == CleanupWeapon.Laser)
                pierceEnd = CleanupCombat.PierceEnd(grid, cell, coordinate, run.Research.PierceCells);
            Vector3 beamEnd = weapon == CleanupWeapon.Laser ? ToWorld(pierceEnd) : end;
            Color shotColor = ShotColor(weapon);
            if (effects.HasLaserArt)
            {
                effects.PlayLaser(start, beamEnd, BeamDuration, weapon == CleanupWeapon.Focused ? 4 : run.LaserTier, shotColor);
                if (weapon == CleanupWeapon.Laser && pierceEnd != coordinate)
                {
                    Vector3 direction = (beamEnd - start).normalized;
                    effects.PlayImpact(end - direction * 0.2f, direction);
                }
            }
            else
            {
                Vector3 offset = beamEnd - start;
                beam.transform.position = (start + beamEnd) * 0.5f;
                beam.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
                beam.transform.localScale = new Vector3(offset.magnitude, 0.075f, 1f);
                beam.color = shotColor;
                beamTime = BeamDuration;
                beam.enabled = true;
            }
        }

        private void ShowPulse(Vector2Int coordinate)
        {
            pulseFlash.transform.position = ToWorld(coordinate);
            pulseFlash.transform.localScale = Vector3.one * 0.8f;
            pulseTime = PulseDuration;
            pulseFlash.enabled = true;
        }

        private void OnDebrisCleared(Vector2Int coordinate, CleanupBalance.DebrisKind kind, double reward)
        {
            RemoveDebrisView(coordinate);
            Vector3 position = ToWorld(coordinate);
            effects.PlayBreak(position, kind);
            effects.PlayScrap(position, reward);
        }

        private void RemoveDebrisView(Vector2Int coordinate)
        {
            Destroy(debrisViews[coordinate].gameObject);
            debrisViews.Remove(coordinate);
            hitViewColors.Remove(coordinate);
        }

        private void BuyUpgrade(UpgradeKind kind)
        {
            if (phase is Phase.Stalled or Phase.Warping)
                return;
            int bought = run.TryBuyUpgrade(kind, hud.BuyCount);
            if (bought <= 0)
                return;

            SaveProgress(UtcNow());
            hud.Refresh(run);
            effects.PlayUpgrade(robot, run.LaserTier, $"{CleanupUpgrades.Name(kind)} Lv. {run.Upgrades.Level(kind)}");
            UpdateLens();
        }

        private void BuyResearch(ResearchKind kind)
        {
            if (phase == Phase.Warping)
                return;
            if (kind == ResearchKind.AutoUpgrade && run.Research.HasAutoUpgrade)
            {
                run.ToggleAutoUpgrade();
            }
            else
            {
                if (!run.TryBuyResearch(kind))
                    return;
                string level = kind == ResearchKind.AutoUpgrade ? "" : $" Lv. {run.Research.Level(kind)}";
                effects.PlayUpgrade(robot, run.LaserTier, $"{CleanupResearch.Name(kind)}{level}");
            }

            run.SpendAutomatically();
            SaveProgress(UtcNow());
            hud.Refresh(run, stalled: phase == Phase.Stalled);
            UpdateLens();
        }

        // 귀환 버튼. 스테이지 전환·워프 중에는 열지 않는다(전환 중 칩 적립을 놓치지 않게).
        private void RequestReturn()
        {
            if (!run.CanReturn || phase is Phase.StageClear or Phase.Warping or Phase.Stalled)
                return;
            hud.ShowReturnConfirm(run);
        }

        /// <summary>
        /// 귀환 확정. 칩 지급과 초기화를 먼저 한 번에 저장한 뒤 연출을 보여 준다.
        /// 연출 중 앱이 꺼져도 저장은 이미 귀환한 상태라 칩을 두 번 받지 않는다.
        /// </summary>
        private void ConfirmReturn()
        {
            hud.CloseReturnConfirm();
            if (!run.CanReturn || phase is Phase.StageClear or Phase.Warping or Phase.Stalled)
                return;

            CleanupGrid first = CleanupStage.Build(1);
            warpChips = run.Return(first.Remaining);
            grid = first;
            removed.Clear();
            cell = run.Info.StartCell;
            SaveProgress(UtcNow());

            beam.enabled = false;
            pulseFlash.enabled = false;
            engine.color = Violet;
            cutterFlash.enabled = false;
            shots.Reset();
            warpOrigin = robot.position;
            Face(Vector3.up);
            effects.PlayWarp(warpOrigin, Violet, 6f, WarpDuration + 0.3f);
            timer = WarpDuration;
            phase = Phase.Warping;
        }

        private void Warp(float delta)
        {
            timer -= delta;
            float t = Mathf.Clamp01(1f - timer / WarpDuration);
            robot.position = warpOrigin + Vector3.up * (WarpRise * t * t);
            robot.localScale = new Vector3(1f - 0.85f * t, 1f + 0.8f * t, 1f);
            if (timer <= 0f)
                FinishWarp();
        }

        private void FinishWarp()
        {
            robot.localScale = Vector3.one;
            engine.color = mint;
            RebuildStageViews();
            hud.ShowChipGain(warpChips, run.Chips);
            hud.OpenResearchTab();
            hud.Refresh(run);
            UpdateLens();
            phase = Phase.Seeking;
        }

        private void NextStage()
        {
            grid = CleanupStage.Build(run.Stage + 1);
            run.AdvanceStage(grid.Remaining);
            removed.Clear();
            cell = run.Info.StartCell;
            RebuildStageViews();
            SaveProgress(UtcNow());
            hud.Refresh(run);
            phase = Phase.Seeking;
        }

        private void RebuildStageViews()
        {
            foreach (SpriteRenderer view in debrisViews.Values)
                Destroy(view.gameObject);
            debrisViews.Clear();
            hitViewColors.Clear();
            CreateDebrisViews();
            robot.position = ToWorld(cell);
            FollowRobot();
        }

        private void EquipWeapon(int slot, CleanupWeapon weapon)
        {
            if (run.TryEquip(slot, weapon))
                RefreshWeaponProgress();
        }

        private void DrawWeapon()
        {
            if (run.TryDraw() != CleanupWeapon.Laser)
                RefreshWeaponProgress();
        }

        private void ToggleAutoDraw()
        {
            run.ToggleAutoDraw();
            run.SpendAutomatically();
            RefreshWeaponProgress();
            UpdateLens();
        }

        private void RefreshWeaponProgress()
        {
            SaveProgress(UtcNow());
            hud.Refresh(run, stalled: phase == Phase.Stalled);
        }

        private Color ShotColor(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => Lilac,
            CleanupWeapon.Focused => Amber,
            CleanupWeapon.Chain => new Color(0.43f, 0.72f, 1f),
            CleanupWeapon.Twin => new Color(1f, 0.6f, 0.84f),
            _ => CleanupEffects.LaserColor(run.LaserTier)
        };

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

        private void FollowRobot()
        {
            float halfHeight = worldCamera.orthographicSize;
            float halfWidth = halfHeight * worldCamera.aspect;
            // 상단 HUD와 하단 패널에 가리지 않은 영역의 가운데에 로봇이 오도록 카메라를 내린다.
            // 맵 아래·위 끝에서도 그렇게 되도록 가려진 만큼 맵 밖까지 카메라가 갈 수 있게 한다.
            (float bottom, float top) = hud != null ? hud.ObscuredFractions() : (0f, 0f);
            float view = halfHeight * 2f;
            float visibleCenter = (bottom + (1f - top)) * 0.5f;
            float offset = (visibleCenter - 0.5f) * view;
            float y = Mathf.Clamp(robot.position.y - offset,
                halfHeight - 0.5f - bottom * view, grid.Height - 0.5f - halfHeight + top * view);
            worldCamera.transform.position = new Vector3(ClampView(robot.position.x, halfWidth, grid.Width), y, -10f);
        }

        private static float ClampView(float center, float half, int size) =>
            half * 2f >= size ? (size - 1) * 0.5f : Mathf.Clamp(center, half - 0.5f, size - 0.5f - half);

        private static Vector3 ToWorld(Vector2Int coordinate) => new(coordinate.x, coordinate.y, 0f);

        private void CreateDebrisViews()
        {
            foreach (var entry in grid.DebrisCells)
            {
                (float size, Color shell, Color plateColor) = entry.Value.Kind switch
                {
                    CleanupBalance.DebrisKind.Light => (0.54f, new Color(0.44f, 0.62f, 0.71f), new Color(0.76f, 0.84f, 0.87f)),
                    CleanupBalance.DebrisKind.Metal => (0.72f, new Color(0.42f, 0.49f, 0.66f), new Color(0.68f, 0.76f, 0.9f)),
                    _ => (0.91f, new Color(0.84f, 0.49f, 0.25f), new Color(1f, 0.71f, 0.38f))
                };
                Sprite art = CleanupArt.Debris(entry.Value.Kind, entry.Key);
                SpriteRenderer view = art
                    ? CreateSprite("Debris", art, ToWorld(entry.Key), Vector2.one * DebrisArtScale, Color.white, 2)
                    : CreateSprite("Debris", debrisSprite, ToWorld(entry.Key), Vector2.one * size, shell, 2);
                view.transform.Rotate(0f, 0f, (entry.Key.x * 43 + entry.Key.y * 19) % 360);
                if (art)
                {
                    debrisViews.Add(entry.Key, view);
                    continue;
                }

                SpriteRenderer plate = CreateSprite("Debris plate", pixel, Vector3.zero, new Vector2(0.38f, 0.13f),
                    plateColor, 3);
                plate.transform.SetParent(view.transform, false);
                debrisViews.Add(entry.Key, view);
            }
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
                AddRobotPart("Body", body, Vector2.zero, Vector2.one, Color.white, 6);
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
            for (int i = 0; i < 280; i++)
            {
                float size = i % 8 == 0 ? 0.055f : 0.026f;
                var position = new Vector3((float)random.NextDouble() * CleanupStage.MapWidth - 0.5f,
                    (float)random.NextDouble() * CleanupStage.MaxHeight - 0.5f, 0f);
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

        private void OnDestroy()
        {
            ReleaseSprite(pixel);
            ReleaseSprite(debrisSprite);
            ReleaseSprite(hullSprite);
            ReleaseSprite(pulseSprite);
            ReleaseSprite(cutterSprite);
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
