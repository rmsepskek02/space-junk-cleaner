using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupPrototype : MonoBehaviour
    {
        private const float BeamDuration = 0.12f;
        private const float PulseDuration = 0.2f;
        private readonly CleanupShots shots = new();
        private const float WarpDuration = 1f;
        private const float WarpRise = 3.5f;
        private static readonly Color Violet = new(0.66f, 0.55f, 1f);
        private static readonly Color Gold = new(1f, 0.84f, 0.42f);
        private static readonly Color Danger = new(1f, 0.55f, 0.6f);
        // 파편은 예고 1초 가운데 마지막 0.4초 동안 포물선으로 날아간다.
        private const float ArcTime = 0.4f;
        // 정체 판정(F2·F6). 한 스테이지가 2.5분을 넘거나 직전 세 스테이지 평균의 2배를 넘으면 귀환 버튼을 강조한다.
        private const float SlowStageSeconds = 150f;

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
        private static readonly Color FuelBlast = new(1f, 0.55f, 0.22f);
        private static readonly Color CratePartsColor = new(1f, 0.72f, 0.36f);
        private static readonly Color DataChipColor = new(0.66f, 0.55f, 1f);
        private static readonly Color Amber = new(1f, 0.74f, 0.38f);
        private Vector2Int cell;
        private Vector2Int target;
        private Vector2Int waypoint;
        private Transform robot;
        private SpriteRenderer engine;
        private CleanupEffects effects;
        private CleanupCelebration celebration;
        private CleanupWeaponReveal reveal;
        private CleanupSplash splash;
        private bool updateNoticePending;
        private SpriteRenderer lens;
        private SpriteRenderer beam;
        private SpriteRenderer pulseFlash;
        private SpriteRenderer cutterFlash;
        private static readonly Color CutterColor = new(1f, 0.66f, 0.36f);
        private int cutterSweptFrame = -1;
        private float twinSide = 1f;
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
        // 나눠 진행 중인 오프라인 정산(F4). 끝날 때까지 청소를 멈추고 "정산 중"을 보여 준다.
        private CleanupOffline.Session settling;
        private long settleNow;
        private string settleFrom;
        private double settleCredited;
        private bool settleCapped;
        private double settleBoostOverflow;
        // 한 프레임에 정산에 쓰는 시간(밀리초). 목표 프레임 간격의 60%(60fps 10ms, 30fps 20ms)이고 8ms보다 작지 않다.
        // 정산 중에는 "정산 중" 화면만 보이므로 프레임을 조금 더 정산에 쓴다(AND-T22).
        private static double SettleBudgetMs => CleanupOffline.FrameBudgetMs(Application.targetFrameRate);
        private double combatTime;
        private float timer;
        private float beamTime;
        private float pulseTime;
        private Phase phase;
        private Vector3 warpOrigin;
        private int warpChips;
        private CleanupBossView bossView;
        // 분열한 뒤 두 번째 작은 보스 화면과 두 화면이 가리키는 칸. 앞쪽이 쓰러지면 남은 쪽이 bossView가 된다.
        private CleanupBossView twinView;
        private Vector2Int bossViewCell;
        private Vector2Int twinViewCell;
        private bool chargeShown;
        private float bossTime;
        private int volley;
        private bool telegraphing;
        private bool arcsLaunched;
        private bool fragmentsLanded;
        // 보스 도전은 로봇이 처음 보스를 조준할 때 시작한다. 그때부터 60초와 파편 낙하를 잰다.
        private bool bossEngaged;
        private BossKind bossKind;
        // 지금 보스전의 규칙 상태(오프라인 정산과 같은 객체). 보스전이 아니면 null.
        private CleanupBossFight bossFight;
        // 달 보스 장벽 잔해는 무거운 잔해 그림을 푸르스름한 돌빛으로 칠한다(전용 그림 전까지).
        private static readonly Color BarrierTint = new(0.72f, 0.78f, 0.95f);
        private static readonly Color BombTint = new(1f, 0.45f, 0.4f);
        // 분열한 작은 보스 그림 크기(큰 보스 3칸 대비).
        private const float SplitViewScale = 0.5f;
        // 시한 폭탄 그림의 원래 크기. 시간이 3초 남으면 부풀었다 줄어들며 깜빡인다.
        private readonly Dictionary<Vector2Int, Vector3> bombScales = new();
        private bool reflectShown;
        private bool rampageShown;
        private CleanupBackdrop backdrop;
        private bool shieldShown;
        private float healSoundTime;
        private List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> volleyPicks = new();
        private readonly HashSet<Vector2Int> forbidden = new();
        private readonly System.Random volleyRandom = new();
        private readonly Queue<float> recentStages = new();
        private float stageElapsed;
        private bool stalledGlow;
        private float shakeTime;
        private Transition transition;

        // 스테이지 완료 띠(또는 보스 실패 띠) 뒤에 할 일.
        private enum Transition { Next, Fail, RetryBoss, RepeatFarm, ContinueFarm }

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

            // 설정 창의 프레임·화면 꺼짐 방지(12-15).
            CleanupSettings.Current.ApplyDisplay();
            CleanupSettings.Changed += OnSettingsChanged;

            // 시작 제목 화면. 가장 먼저 만들어 HUD와 오프라인 정산 화면을 덮는다(약 2초, 누르면 사라짐).
            splash = new GameObject("Cleanup splash").AddComponent<CleanupSplash>();
            splash.transform.SetParent(transform, false);

            worldCamera.orthographic = true;
            worldCamera.orthographicSize = BaseOrthographicSize;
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
                backdrop = new GameObject("Cleanup backdrop").AddComponent<CleanupBackdrop>();
                backdrop.transform.SetParent(transform, false);
                backdrop.Build(worldCamera, CleanupStage.MapWidth, CleanupStage.MaxHeight);
            }
            else
            {
                CreateStars();
            }
            saveSlots = new CleanupSaveSlots(Application.persistentDataPath);
            save = saveSlots.OpenActive();
            // 앞선 실행에서 계정 삭제를 마쳤으면 남은 손님 저장을 불러오지 않고 새 진행으로 첫 로그인 화면을 띄운다.
            bool newGameAfterDeletion = saveSlots.AwaitingNewGameOnStartup;
            CleanupSaveData restored = newGameAfterDeletion ? null : save.Load();
            lastLocalSaveAt = restored?.savedAtUtcMs ?? UtcNow();
            int stageIndex = restored?.stage ?? 1;
            grid = CleanupStage.Build(stageIndex, restored?.layoutVersion);
            run = new CleanupRun(restored, grid.Remaining);
            if (splash)
                splash.Dress(run.Wardrobe, run.BestStage);
            cell = restored?.cell ?? run.Info.StartCell;
            if (restored != null)
            {
                removed.AddRange(restored.removed);
                foreach (Vector2Int cleared in removed)
                    grid.RemoveRestoredDebris(cleared);
            }

            // 효과음·배경음악. HUD의 켜기/끄기 버튼이 쓰므로 HUD보다 먼저 만든다.
            new GameObject("Cleanup audio").AddComponent<CleanupAudio>().transform.SetParent(transform, false);
            hud = new CleanupHud(transform, BuyUpgrade, EquipWeapon, DrawWeapon, ToggleAutoDraw, ToggleAutoMerge, MergeNow,
                BuyResearch, RequestReturn, ConfirmReturn, ClaimMission);
            hud.ConfigureOfflineBonus(ClaimOfflineBonus);
            hud.CosmeticEquipped += EquipCosmetic;
            hud.ShopBought += BuyShopOffer;
            BindPresets();
            HookDaily();
            HookAchievements();
            hud.ConfigureQa(QaJump, QaStrengthen, QaResources, QaWeapons, QaRewind, QaResetHints);
            hud.ConfigureSettings(ReplayHints, ResetProgress);
            if (TestPurchaseCloudCode.Enabled)
                hud.BuildTestPurchase(BuyTestCredit, RetryTestPurchase);
            var authentication = PlayGamesAuthentication.Instance;
            bool requiresLogin = authentication && (newGameAfterDeletion ||
                (!saveSlots.AccountDeletionBlocksPlay && (restored == null || saveSlots.ActivePlayer.Length == 0)));
            hud.BuildAccountPanel(requiresLogin, newGameAfterDeletion, splash, () =>
            {
                if (settling == null)
                    SaveProgress(UtcNow());
            }, OpenPlayGamesAccount, SynchronizeAccountSave, () => saveSlots.ActivePlayer.Length != 0);
            if (authentication)
                ConfigureAccountDeletion();
            StartCoroutine(PlayUpdateCheck.Check(() => updateNoticePending = true));
            hud.RefreshAudioToggles();
            // 시작 화면은 HUD보다 먼저 떠 있다. 첫 프레임 전에 생기는 띠(예: "4-5 보스")도 막는다(AND-003).
            hud.QuietStrips = SplashShowing;
            // 시작 화면이 덮고 있는 동안은 HUD를 그리지 않는다. 시작 화면이 사라지기 시작하면 함께 드러난다.
            hud.Visible = !(splash && splash.Covering);
            // 시작 화면 동안에는 배경음악만 들린다. 사라지기 시작하면 게임 효과음이 함께 난다.
            if (CleanupAudio.Instance)
                CleanupAudio.Instance.Muted = splash && splash.Covering;
            if (restored != null && !requiresLogin && !saveSlots.AccountDeletionBlocksPlay)
                ApplyOffline(restored.savedAtUtcMs, UtcNow());
            else
                SaveProgress(UtcNow());

            if (backdrop)
                backdrop.Show(run.Info.Definition);
            CreateDebrisViews();
            CreateRobot();
            UpdateLens();
            effects = new GameObject("Cleanup effects").AddComponent<CleanupEffects>();
            effects.transform.SetParent(transform, false);
            celebration = new GameObject("Cleanup celebration").AddComponent<CleanupCelebration>();
            celebration.transform.SetParent(transform, false);
            reveal = new GameObject("Cleanup weapon reveal").AddComponent<CleanupWeaponReveal>();
            reveal.transform.SetParent(transform, false);
            reveal.Target = hud.WeaponTabScreenPoint;
            reveal.GradeColor = CleanupHud.GradeColor;
            reveal.Arrived += hud.WeaponArrived;
            reveal.Blocked = () => celebration.IsShowing || SplashShowing || hud.IsReturnSummaryOpen || hud.IsOfflineRewardDelivering ||
                travelMapPending || hud.IsTravelMapOpen || hud.IsMissionOpen || hud.IsShopOpen || hud.IsOddsOpen || hud.IsQaOpen || hud.IsSettingsOpen;
            // 오프라인에서 보스를 격파했으면 복귀 요약을 닫은 뒤 배너만 짧게 띄운다(F8).
            hud.SummaryClosed += lastBoss =>
            {
                offlineBonus = null;
                if (lastBoss != null)
                    celebration.Show($"보스 {lastBoss} 격파!", "자리를 비운 동안", 2f);
            };
            phase = Phase.Seeking;
            BeginStage();
            hud.Refresh(run);
            FollowRobot();
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (saveSlots.AccountDeletionBlocksPlay)
            {
                hud.Visible = !(splash && splash.Covering);
                return;
            }
            // 시작 화면 동안에는 띠를 띄우지 않고, 사라지면 미룬 복귀 요약을 연다(AND-003).
            hud.QuietStrips = SplashShowing;
            // 무기 공개 카드가 떠 있으면 바로 뜨는 띠(보스 도전·패턴 등)도 카드 제목 위로 올린다(12-20 AND-T24).
            hud.StripRaised = reveal && reveal.IsShowing;
            // 시작 화면이 덮고 있는 동안은 HUD를 그리지 않는다. 시작 화면이 사라지기 시작하면 함께 드러난다.
            hud.Visible = !(splash && splash.Covering);
            // 시작 화면 동안에는 배경음악만 들린다. 사라지기 시작하면 게임 효과음이 함께 난다.
            if (CleanupAudio.Instance)
                CleanupAudio.Instance.Muted = splash && splash.Covering;
            ShowPendingSummary();
            // 배너가 떠 있는 동안 창을 열면 배너를 닫아 창 내용을 가리지 않는다(AND-T19).
            if (celebration.IsShowing && hud.IsWindowOpen)
                celebration.Hide();
            TickTravelMap();
            TickHints();
            TickCosmetics(delta);
            TickTitle(delta);
            TickDaily(delta);
            TickBossLoadout();
            // 출격 부스터는 실제 시각으로 줄어든다. 정산 중에는 정산 계산이 줄인다.
            if (settling == null)
                run.ConsumeBoost(delta);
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
            hud.RefreshAccountPanel();
            TryShowUpdateNotice();
            CheckPlayGamesAccountOnStartup();
            TickTestPurchase();
            if (!hud.IsAccountChoicePending)
                TryAutoBackup();
            if (hud.IsAccountChoicePending || cloudSyncInProgress)
                return;
            if (phase == Phase.Warping)
            {
                Warp(delta);
                return;
            }
            if (settling != null)
            {
                if (settling.Step(SettleBudgetMs))
                {
                    FinishOffline();
                    ResumeAfterOffline();
                }
                return;
            }
            // 귀환 확인 창, 복귀 요약, 칩 지급 화면이 떠 있어도 청소는 계속한다.
            if (pausedAt.HasValue)
                return;

            combatTime += delta;
            run.AdvanceBossRetryWait(delta);
            if (run.AutoDraw && run.CanDraw)
            {
                SpendAndAnnounce();
                RefreshWeaponProgress();
                UpdateLens();
            }

            if (phase is Phase.Seeking or Phase.Flying or Phase.Cleaning or Phase.Departing)
            {
                stageElapsed += delta;
                UpdateStallGlow();
                if (run.InBossFight && grid.HasBoss && bossEngaged)
                {
                    TickBoss(delta);
                    if (phase == Phase.StageClear)
                        return;
                }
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
            if (phase == Phase.Warping)
                return;
            FollowRobot(snap: false);
            if (shakeTime > 0f && CleanupSettings.Current.ReduceEffects)
                shakeTime = 0f;
            if (shakeTime > 0f)
            {
                // 보스 격파 화면 흔들림 0.3초.
                shakeTime -= Time.deltaTime;
                float strength = 0.18f * Mathf.Clamp01(shakeTime / 0.3f);
                worldCamera.transform.position += (Vector3)(UnityEngine.Random.insideUnitCircle * strength);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (run == null || saveSlots.AccountDeletionBlocksPlay || hud.IsAccountChoicePending || cloudSyncInProgress || showingRewardAd)
                return;

            if (paused)
            {
                if (pausedAt.HasValue)
                    return;

                // 정산 도중에 다시 나가면 남은 정산을 마저 끝내고 저장한다.
                if (settling != null)
                {
                    settling.Step(double.PositiveInfinity);
                    FinishOffline();
                    ResumeAfterOffline();
                }
                pausedAt = UtcNow();
                // 귀환은 이미 저장됐으므로 연출만 끝낸다. 확인 창은 복귀 뒤 다시 누르게 닫는다.
                if (phase == Phase.Warping)
                    FinishWarp();
                hud.CloseReturnConfirm();
                if (run.InBossFight && grid.HasBoss)
                {
                    // 살아 있는 보스의 도전 상태는 처음부터 시작하는 상태로 되돌린 뒤 오프라인 정산한다.
                    // 잔해 화면은 복귀할 때 새 격자로 다시 만든다.
                    RestartStage();
                    hitViewColors.Clear();
                }
                else
                {
                    grid.ResetDamage();
                    foreach (var hit in hitViewColors)
                        debrisViews[hit.Key].color = hit.Value;
                    hitViewColors.Clear();
                }
                SaveProgress(pausedAt.Value);
                return;
            }

            if (pausedAt is not long since)
                return;

            pausedAt = null;
            ApplyOffline(since, UtcNow());
            RequestCloudCheck();
            if (settling == null)
                ResumeAfterOffline();
        }

        /// <summary>정산이 끝난 뒤 화면을 새 격자로 다시 만들고 청소를 이어 간다(보스 파편처럼 배치가 달라졌을 수 있다).</summary>
        private void ResumeAfterOffline()
        {
            RebuildStageViews();

            robot.position = ToWorld(cell);
            beam.enabled = false;
            pulseFlash.enabled = false;
            cutterFlash.enabled = false;
            shots.Reset();
            engine.color = mint;
            phase = Phase.Seeking;
            BeginStage();
            hud.Refresh(run);
            UpdateLens();
            FollowRobot();
        }

        private void OnApplicationQuit()
        {
            if (run != null && settling != null)
            {
                settling.Step(double.PositiveInfinity);
                FinishOffline();
            }
            if (run != null && !pausedAt.HasValue)
                SaveProgress(UtcNow());
        }

        private void ApplyOffline(long since, long now)
        {
            // 기기 시각이 저장 시각보다 이전이면 정산하지 않고 기준 시각만 새로 저장한다.
            double elapsed = (now - since) / 1000d;
            if (elapsed <= 0d)
            {
                SaveProgress(now);
                return;
            }

            settleFrom = run.Info.Name;
            settleCredited = run.CreditedScrap;
            settleBest = run.BestStage;
            settleLevels = CleanupOffline.Levels(run);
            settleNow = now;
            settleCapped = elapsed > run.Research.OfflineCapSeconds;
            settling = new CleanupOffline.Session(grid, run, removed, cell,
                System.Math.Min(elapsed, run.Research.OfflineCapSeconds));
            // 정산 상한을 넘은 시간도 출격 부스터는 실제 시각대로 줄어든다(정산 끝에 함께 반영).
            settleBoostOverflow = System.Math.Max(0d, elapsed - run.Research.OfflineCapSeconds);
            // 대부분은 첫 프레임 안에 끝난다. 끝나지 않으면 Update에서 프레임마다 이어 계산하고 "정산 중"을 보여 준다.
            if (settling.Step(SettleBudgetMs))
                FinishOffline();
            else
                hud.ShowSettling(true);
        }

        private void FinishOffline()
        {
            grid = settling.Grid;
            cell = settling.Cell;
            CleanupOffline.Result result = settling.Result;
            // 개발 빌드에서만 정산 시간을 남긴다(실기기 Build and Run의 로그로 확인).
            if (Debug.isDebugBuild)
                Debug.Log($"Offline settlement {settling.TotalMs:0.0} ms over {settling.Steps} frames, {result.Debris} debris.");
            settling = null;
            hud.ShowSettling(false);
            // 오프라인이 보스전 도중에 끝났으면 보스전은 처음부터 다시 시작한다.
            if (run.InBossFight && grid.HasBoss && (grid.Remaining != CleanupStage.Build(run.Stage, run.LayoutVersion).Remaining || removed.Count > 0))
                RestartStage();

            run.ConsumeBoost(settleBoostOverflow);
            settleBoostOverflow = 0d;
            SaveProgress(settleNow);
            NoteJourney(settleBest);
            NoteCosmetics(settleBest);
            bool spent = result.AcquiredWeapons != 0 || result.UpgradeScrap > 0d || result.Draws > 0 || result.Merges > 0;
            if (result.Debris > 0 || result.StagesCleared > 0 || result.BossFails > 0 || spent)
            {
                // 복귀 요약. 시작 화면이 보이는 동안에는 미뤘다가 시작 화면이 완전히 사라진 뒤 연다(AND-003).
                double earned = run.CreditedScrap - settleCredited;
                int[] upgradesAfter = run.Upgrades.Levels;
                int[] levelsAfter = CleanupOffline.Levels(run);
                NoteTraitResearch(settleLevels, levelsAfter);
                string from = settleFrom, to = run.Info.Name;
                bool capped = settleCapped;
                int capMinutes = (int)(run.Research.OfflineCapSeconds / 60d);
                bool farming = run.Farming, canReturn = run.CanReturn;
                pendingSummary = () =>
                {
                    hud.ShowReturnSummary(result, earned, upgradesAfter, levelsAfter, from, to, capped, capMinutes, farming, canReturn);
                    PresentOfflineBonus(System.Math.Max(0d, earned), result.Chips + result.CrateParts, result.Chips + result.CrateChips);
                };
                ShowPendingSummary();
            }
            if (result.BossFails > 0)
            {
                run.Hints.NoteBossFail();
                stalledGlow = true;
            }
        }

        private void SaveProgress(long now)
        {
            if (!saveSlots.AccountDeletionBlocksPlay && !hud.IsAccountChoicePending && save.Write(run, grid, removed, cell, now))
                lastLocalSaveAt = now;
        }

        /// <summary>시작 화면이 떠 있는가. 그동안은 복귀 요약·띠·새 무기 카드를 띄우지 않는다(AND-003).</summary>
        private bool SplashShowing => splash && splash.IsShowing;

        private void TryShowUpdateNotice()
        {
            if (!updateNoticePending || SplashShowing || pendingSummary != null || !hud.CanShowUpdateNotice)
                return;

            updateNoticePending = false;
            hud.ShowUpdateNotice();
        }

        private System.Action pendingSummary;

        private void ShowPendingSummary()
        {
            if (pendingSummary == null || SplashShowing)
                return;
            System.Action show = pendingSummary;
            pendingSummary = null;
            show();
        }

        private void RestartStage()
        {
            grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            run.RestartStage(grid.Remaining);
            removed.Clear();
            cell = run.Info.StartCell;
        }
        private static long UtcNow() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private void FindNextTarget()
        {
            fragmentsLanded = false;
            if (grid.Remaining == 0)
            {
                // 스테이지 완료. 띠를 잠깐 보여 준 뒤 다음으로 넘어간다.
                // 반복 청소 중이면 피해량이 기준을 넘으면 보스에 재도전하고, 아니면 챕터의 반복 청소를 이어 간다.
                phase = Phase.StageClear;
                timer = CleanupBalance.StageClearPause;
                engine.color = mint;
                if (run.Farming)
                {
                    // 보스 앞(N-4)이 아니면 다음 스테이지로, 보스 앞이면 재도전하거나 챕터 첫 스테이지부터 다시 청소한다.
                    if (!run.AtBossGate)
                    {
                        transition = Transition.ContinueFarm;
                        int left = CleanupStage.StagesPerChapter - 1 - run.Info.Sub;
                        hud.ShowStrip($"{run.Info.Name} 완료 · 보스까지 {left}스테이지", Gold);
                    }
                    else
                    {
                        bool retryBoss = run.CanRetryBoss;
                        transition = retryBoss ? Transition.RetryBoss : Transition.RepeatFarm;
                        hud.ShowStrip(retryBoss ? "보스 재도전!" : $"강화 부족 · {run.Info.ChapterStartName}부터 다시 청소",
                            retryBoss ? Gold : Danger);
                    }
                    CleanupAudio.Play(Sfx.StageClear);
                }
                else
                {
                    transition = Transition.Next;
                    // 보스 격파 배너가 떠 있으면 완료 띠는 겹치므로 띄우지 않는다.
                    if (!celebration.IsShowing)
                    {
                        hud.ShowStageClear(run.Info.Name);
                        CleanupAudio.Play(Sfx.StageClear);
                    }
                }
                return;
            }

            if (!grid.TryFindTarget(cell, path, out target))
            {
                phase = Phase.Stalled;
                Debug.LogError("Cleanup Prototype has debris with no reachable attack position.");
                hud.Refresh(run, stalled: true);
                return;
            }

            if (run.InBossFight && !bossEngaged && grid.IsBoss(target))
            {
                // 주변 잔해를 다 치우고 처음 보스를 조준했다. 여기서부터 60초와 파편 낙하를 잰다.
                bossEngaged = true;
                hud.ShowStrip($"보스 도전!  {run.Research.BossTimeLimit:0}초 · {CleanupBoss.Hint(bossKind)}", Danger);
                // 처음 만나는 패턴이면 띠 아래에 설명(12-15). 타이틀 화면이 덮고 있으면 다음 도전으로 미룬다.
                if (!hud.QuietStrips)
                    hud.ShowBossExplain(run.MeetBossPatterns());
                CleanupAudio.Play(Sfx.BossWarning);
                hud.SetBossTimer(run.Research.BossTimeLimit, run.Research.BossTimeLimit);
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
            // 특수 잔해 연출은 온라인 사격 동안에만 받는다(오프라인 정산에서는 비어 있다).
            CleanupCombat.Exploded = ShowExplosion;
            CleanupCombat.CrateOpened = ShowCrate;
            CleanupCombat.CriticalFired = ShowCritical;
            try
            {
                shots.FireDue(combatTime, grid, run, removed, cell, target, ShowHit, OnDebrisCleared, ShowPulse);
            }
            finally
            {
                // 예외가 나도 정적 연출 연결을 풀어, 사라진 화면을 오프라인 정산이 부르지 않게 한다.
                CleanupCombat.Exploded = null;
                CleanupCombat.CrateOpened = null;
                CleanupCombat.CriticalFired = null;
            }
            if (removed.Count != clearedBefore)
            {
                SpendAndAnnounce();
                RefreshWeaponProgress();
                UpdateLens();
            }
            if (bossView && bossFight != null && bossEngaged && grid.HasBoss)
            {
                // 충전 끊기와 분열(오프라인은 사격 뒤 같은 함수).
                if (bossFight.ChargeHit(grid, bossTime))
                {
                    hud.ShowStrip($"충전 차단! {CleanupBoss.ChargeBrokenSeconds:0}초 동안 피해 2배", mint);
                    CleanupAudio.Play(Sfx.ShieldDown);
                }
                if (bossFight.TrySplit(grid))
                    ShowSplit();
            }
            if (bossView)
            {
                if (grid.HasBoss)
                    SetBossHealth();
                else
                    BossDefeated();
            }
            if (!grid.ContainsDebris(target))
            {
                phase = Phase.Departing;
                timer = CleanupBalance.DepartureTime;
            }
            else if (fragmentsLanded && grid.IsBoss(target))
            {
                // 보스를 쏘는 동안 파편이 떨어지면 주변 잔해부터 치우도록 다시 조준한다.
                phase = Phase.Departing;
                timer = CleanupBalance.DepartureTime;
            }
        }

        private void ShowHit(CleanupWeapon weapon, Vector2Int from, Vector2Int coordinate)
        {
            // 무기마다 다른 발사음. 관통·범위 공격처럼 한 번에 여러 곳을 맞혀도 같은 소리는 짧은 간격 안에 한 번만 난다.
            CleanupAudio.Play(CleanupAudio.WeaponSound(weapon));
            Vector3 end = ToWorld(coordinate);
            // 보스는 잔해 화면이 없고 CleanupBossView가 맞은 표시를 한다.
            if (debrisViews.TryGetValue(coordinate, out SpriteRenderer view))
            {
                hitViewColors.TryAdd(coordinate, view.color);
                Color hitColor = view.sprite == debrisSprite ? Color.white : LaserHeat;
                view.color = Color.Lerp(view.color, hitColor, 0.28f);
            }
            else if (bossView && grid.IsBoss(coordinate))
            {
                if (twinView && grid.IsSplit && coordinate == twinViewCell)
                    twinView.Hit();
                else
                    bossView.Hit();
            }
            if (weapon == CleanupWeapon.Cutter)
            {
                // 한 번 휘두를 때 여러 잔해를 맞혀도 휩쓰는 연출은 한 번만 보여 준다.
                if (cutterSweptFrame == Time.frameCount)
                    return;
                cutterSweptFrame = Time.frameCount;
                if (effects.HasCutterArt)
                {
                    effects.PlayCutter(robot.position, robot.up, CutterColor, 0.24f);
                    return;
                }
                cutterFlash.transform.position = robot.position;
                cutterFlash.transform.rotation = robot.rotation;
                cutterTime = PulseDuration;
                cutterFlash.enabled = true;
                return;
            }

            if (ShowArmsHit(weapon, from, coordinate))
                return;

            if (weapon == CleanupWeapon.Chain && effects.HasBoltArt)
            {
                // 연쇄 방전기는 로봇 발사구에서 첫 잔해로, 그다음 잔해끼리 번개가 이어진다.
                Vector3 boltStart = from == cell ? robot.position + robot.up * 0.36f : ToWorld(from);
                effects.PlayBolt(boltStart, end, ShotColor(weapon), 0.18f);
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
            if (weapon == CleanupWeapon.Twin && from == cell)
            {
                // 쌍발 레이저는 로봇 양옆 두 발사구에서 번갈아 나간다.
                twinSide = -twinSide;
                start = robot.position + robot.up * 0.28f + robot.right * (0.22f * twinSide);
            }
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
            if (CleanupArt.FxRing)
            {
                effects.PlayShockwave(ToWorld(coordinate), Lilac);
                return;
            }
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
            if (!CleanupSettings.Current.HideNumbers)
                effects.PlayScrap(position, reward);
            CleanupAudio.Play(CleanupAudio.BreakSound(kind));
            CleanupAudio.Play(Sfx.Scrap);
        }

        // 연료통 폭발: 주황 충격파 두 겹, 큰 파괴 연출, 짧은 화면 흔들림.
        private void ShowExplosion(Vector2Int coordinate)
        {
            Vector3 position = ToWorld(coordinate);
            effects.PlayShockwave(position, FuelBlast);
            effects.PlayBreak(position, CleanupBalance.DebrisKind.Heavy);
            CleanupAudio.Play(Sfx.Explosion);
            shakeTime = Mathf.Max(shakeTime, 0.18f);
        }

        // 보급 상자 "+1 부품", 데이터 칩 보관함 "+N 칩". 반복 청소에서 게이지만 찼으면 "부품 2/4"처럼 보여 준다.
        private void ShowCrate(Vector2Int coordinate, DebrisSpecial special, SpecialPayout payout)
        {
            CleanupAudio.Play(Sfx.CrateOpen);
            bool chip = special == DebrisSpecial.DataChip;
            string label = payout.Parts > 0 ? UiIcons.Parts(payout.Parts, true)
                : payout.Chips > 0 ? UiIcons.Chips(payout.Chips, true)
                : $"{(chip ? UiIcons.Chip : UiIcons.Part)} {payout.Charge}/{run.Research.RepeatChargeSteps}";
            effects.PlayLabel(ToWorld(coordinate) + Vector3.up * 0.4f, label, chip ? DataChipColor : CratePartsColor);
        }

        private void ShowCritical(Vector2Int coordinate) =>
            effects.PlayLabel(ToWorld(coordinate) + Vector3.up * 0.55f, "치명타!", new Color(1f, 0.45f, 0.35f));

        private void RemoveDebrisView(Vector2Int coordinate)
        {
            if (!debrisViews.TryGetValue(coordinate, out SpriteRenderer view))
                return;
            Destroy(view.gameObject);
            debrisViews.Remove(coordinate);
            hitViewColors.Remove(coordinate);
            bombScales.Remove(coordinate);
        }

        /// <summary>새 스테이지를 시작할 때 부른다. 보스전이면 보스 화면과 시간을 준비하고 시작 띠를 보여 준다.</summary>
        private void BeginStage()
        {
            hud.EndBossTimer();
            stageElapsed = 0f;
            bossTime = 0f;
            volley = 1;
            telegraphing = false;
            arcsLaunched = false;
            fragmentsLanded = false;
            bossEngaged = false;
            shieldShown = false;
            reflectShown = false;
            rampageShown = false;
            grid.BossDamageScale = 1d;
            bossKind = CleanupBoss.Kind(run.Info);
            bossFight = null;
            if (bossView)
                Destroy(bossView.gameObject);
            bossView = null;
            if (twinView)
                Destroy(twinView.gameObject);
            twinView = null;
            chargeShown = false;
            hud.HideBossBar();
            if (!run.InBossFight || !grid.HasBoss)
                return;

            bossView = CreateBossView(grid.BossCenter, 1f);
            bossFight = new CleanupBossFight(run.Info, run.Research, grid);
            hud.ShowBossBar(CleanupBoss.Name(run.Info));
            SetBossHealth();
            hud.ShowStrip($"{run.Info.Name} 보스", Danger);
            CleanupAudio.Play(Sfx.BossAlarm);
        }

        /// <summary>보스전 시간, 보호막(정거장), 드론 회복(화물선), 파편·드론 낙하(폐위성·화물선).</summary>
        private void TickBoss(float delta)
        {
            bossTime += delta;
            hud.SetBossTimer(run.Research.BossTimeLimit - bossTime, run.Research.BossTimeLimit);
            if (bossTime >= run.Research.BossTimeLimit)
            {
                grid.BossDamageScale = 1d;
                FailBossFight();
                return;
            }

            // 보호막. 이 프레임의 사격에 배율이 적용된다(오프라인도 사격 시각의 배율을 쓴다).
            bossFight ??= new CleanupBossFight(run.Info, run.Research, grid);
            if (twinView)
                twinView.Mirror(bossView);
            bool shield = bossFight.ShieldUp(bossTime);
            grid.BossDamageScale = bossFight.DamageScale(bossTime);
            if (shield != shieldShown)
            {
                shieldShown = shield;
                bossView.SetShield(shield);
                hud.SetBossState(shield, grid.DroneCount > 0);
                CleanupAudio.Play(shield ? Sfx.ShieldUp : Sfx.ShieldDown);
            }

            // 반사막(금성). 켜지고 꺼질 때 보스 화면을 바꾸고, 지난 프레임 사격으로 맞힌 만큼 파편을 놓는다.
            bool reflect = bossFight.ReflectUp(bossTime);
            if (reflect != reflectShown)
            {
                reflectShown = reflect;
                bossView.SetReflect(reflect);
                CleanupAudio.Play(reflect ? Sfx.ShieldUp : Sfx.ShieldDown);
            }
            UpdateForbidden();
            IReadOnlyList<Vector2Int> reflected = bossFight.Reflect(grid, bossTime, forbidden, volleyRandom);
            if (reflected.Count > 0)
                ShowLanded(reflected, Sfx.Fragment);

            // 시한 폭탄(화성)·좌우 이동(목성). 시간이 된 사건을 처리하고 화면을 고친다.
            CleanupBossFight.Changes changes = bossFight.Advance(grid, bossTime, forbidden);
            if (changes.Any)
                ShowBossChanges(changes);
            PulseBombs();

            // 충전 공격. 핵 빛(끊기까지 채운 만큼 줄어든다)과 끊은 뒤 피해 2배 표시.
            bossView.SetCoreCharge(bossFight.Charging, (float)bossFight.ChargeProgress(grid));
            bossView.SetExposed(bossFight.ChargeBroken(bossTime));

            // 폭주(수성). 남은 시간 20초부터 붉게 달아오른다.
            bool rampage = bossFight.Rampaging(bossTime);
            if (rampage != rampageShown)
            {
                rampageShown = rampage;
                bossView.SetRampage(rampage);
                if (rampage)
                    hud.ShowStrip("보스 폭주! 체력을 회복해요", Danger);
            }

            // 회복. 살아 있는 드론마다 초당 최대 체력의 0.5%, 폭주 중 초당 2%(연구로 줄어든다).
            int drones = grid.DroneCount;
            bossView.SetHealing(drones > 0 || rampage);
            hud.SetBossState(shieldShown || reflectShown, drones > 0 || rampage);
            double heal = bossFight.HealBetween(grid, bossTime - delta, bossTime);
            if (heal > 0d)
            {
                grid.HealBoss(heal);
                SetBossHealth();
                if ((healSoundTime -= delta) <= 0f)
                {
                    healSoundTime = 1f;
                    CleanupAudio.Play(Sfx.Heal);
                }
            }

            float landing = CleanupBoss.LandingTime(bossKind, volley);
            if (!telegraphing && bossTime >= landing - CleanupBoss.Telegraph)
            {
                telegraphing = true;
                arcsLaunched = false;
                UpdateForbidden();
                volleyPicks = CleanupBoss.PickVolley(run.Info, grid, forbidden, volleyRandom, CleanupBoss.VolleyReduction(bossKind, run.Research));
                foreach ((Vector2Int pick, _) in volleyPicks)
                    effects.PlayWarning(ToWorld(pick), CleanupBoss.Telegraph);
                if (volleyPicks.Count > 0)
                    CleanupAudio.Play(Sfx.BossWarning, 0.6f);
            }
            if (!telegraphing)
                return;

            bossView.SetCharge(1f - (landing - bossTime) / CleanupBoss.Telegraph);
            if (!arcsLaunched && bossTime >= landing - ArcTime)
            {
                arcsLaunched = true;
                foreach ((Vector2Int pick, CleanupBalance.DebrisKind kind) in volleyPicks)
                {
                    if (bossKind == BossKind.Gravity)
                        continue;
                    Sprite art = bossKind == BossKind.TimeBomb ? (CleanupArt.DebrisBomb ? CleanupArt.DebrisBomb : CleanupArt.DebrisFuel)
                        : bossKind == BossKind.Barrier ? CleanupArt.DebrisBarrier : null;
                    if (!art)
                        art = bossKind == BossKind.Cargo ? CleanupArt.BossDrone : run.Info.Boss?.fragment;
                    if (!art)
                        art = CleanupArt.Debris(kind, pick) ?? debrisSprite;
                    effects.PlayArc(ToWorld(grid.BossCenter), ToWorld(pick), art, ArcTime, DebrisArtScale);
                }
            }
            if (bossTime < landing)
                return;

            telegraphing = false;
            bossView.SetCharge(0f);
            UpdateForbidden();
            if (bossKind == BossKind.Gravity)
            {
                volley++;
                ShowPulled(CleanupBoss.Pull(grid, volleyPicks, forbidden));
                return;
            }
            List<Vector2Int> landed = CleanupBoss.Land(bossKind, grid, run.Info, volleyPicks, forbidden, run.Research.BarrierHealthScale);
            bossFight.ArmBombs(grid, landed, bossTime);
            volley++;
            if (landed.Count == 0)
                return;
            ShowLanded(landed, bossKind == BossKind.Cargo ? Sfx.DroneLaunch : Sfx.Fragment);
        }

        private void PulseBombs()
        {
            foreach (KeyValuePair<Vector2Int, double> bomb in bossFight.Bombs)
            {
                if (grid.SpecialAt(bomb.Key) != DebrisSpecial.Bomb || !debrisViews.TryGetValue(bomb.Key, out SpriteRenderer view))
                    continue;
                if (!bombScales.TryGetValue(bomb.Key, out Vector3 size))
                    bombScales[bomb.Key] = size = view.transform.localScale;
                double left = bomb.Value - bossTime;
                float pulse = left < 3d ? 1f + 0.18f * Mathf.Abs(Mathf.Sin((float)left * (left < 1d ? 18f : 9f))) : 1f;
                view.transform.localScale = size * pulse;
            }
        }

        /// <summary>중력장(소행성대): 끌려온 잔해를 보스 둘레로 날려 옮긴다. 잔해 수는 그대로.</summary>
        private void ShowPulled(IReadOnlyList<(Vector2Int From, Vector2Int To)> pulled)
        {
            if (pulled.Count == 0)
                return;
            foreach ((Vector2Int from, Vector2Int to) in pulled)
            {
                Sprite art = debrisViews.TryGetValue(from, out SpriteRenderer old) ? old.sprite : debrisSprite;
                RemoveDebrisView(from);
                if (grid.TryGetDebris(to, out CleanupGrid.Debris moved))
                    CreateDebrisView(to, moved);
                effects.PlayArc(ToWorld(from), ToWorld(to), art, 0.25f, DebrisArtScale);
            }
            CleanupAudio.Play(Sfx.Fragment);
            fragmentsLanded = true;
            RetargetIfLost();
        }

        /// <summary>시한 폭탄이 터져 쌓인 잔해, 보스 회복, 보스 이동을 화면에 반영한다.</summary>
        private void ShowBossChanges(CleanupBossFight.Changes changes)
        {
            if (changes.ChargeStarted && !hud.QuietStrips)
            {
                hud.ShowStrip("보스 충전! 세게 때려 끊어요", Danger);
                CleanupAudio.Play(Sfx.BossWarning, 0.7f);
            }
            if (changes.ChargeFailed && !hud.QuietStrips)
                hud.ShowStrip("충전 완료… 보스가 회복했어요", Danger);
            foreach (Vector2Int cell in changes.Removed)
                RemoveDebrisView(cell);
            foreach (Vector2Int cell in changes.Added)
            {
                if (grid.TryGetDebris(cell, out CleanupGrid.Debris debris))
                    CreateDebrisView(cell, debris);
                effects.PlayBreak(ToWorld(cell), CleanupBalance.DebrisKind.Heavy);
            }
            int net = changes.Added.Count - changes.Removed.Count;
            if (net != 0)
                run.AddDebris(net);
            if (changes.Added.Count > 0)
            {
                CleanupAudio.Play(Sfx.Explosion);
                fragmentsLanded = true;
                hud.Refresh(run);
            }
            if (changes.Healed)
                SetBossHealth();
            if (changes.BossMoved)
            {
                bossView.MoveTo(ToWorld(grid.BossCenter));
                if (grid.IsBoss(target) || !grid.ContainsDebris(target))
                    fragmentsLanded = true;
            }
            RetargetIfLost();
        }

        // 조준하던 잔해가 사라졌거나(이동·폭발) 보스를 쏘던 중 주변이 바뀌면 다시 조준한다.
        private void RetargetIfLost()
        {
            if (phase != Phase.Cleaning)
                return;
            if (!grid.ContainsDebris(target) || (fragmentsLanded && grid.IsBoss(target)))
            {
                phase = Phase.Departing;
                timer = CleanupBalance.DepartureTime;
            }
        }

        /// <summary>보스가 새로 놓은 잔해(파편·드론·장벽·반사 파편)를 그리고 셈에 넣는다.</summary>
        private void ShowLanded(IReadOnlyList<Vector2Int> landed, Sfx sound)
        {
            foreach (Vector2Int fragment in landed)
            {
                foreach (var entry in grid.DebrisCells)
                    if (entry.Key == fragment)
                    {
                        CreateDebrisView(entry.Key, entry.Value);
                        break;
                    }
                effects.PlayBreak(ToWorld(fragment), CleanupBalance.DebrisKind.Light);
            }
            run.AddDebris(landed.Count);
            CleanupAudio.Play(sound);
            fragmentsLanded = true;
            hud.Refresh(run);
            hud.SetBossTimer(run.Research.BossTimeLimit - bossTime, run.Research.BossTimeLimit);
        }

        // 파편이 떨어지면 안 되는 칸. 로봇이 있는 칸과 가는 길.
        private void UpdateForbidden()
        {
            forbidden.Clear();
            forbidden.Add(cell);
            if (phase == Phase.Flying)
                forbidden.Add(waypoint);
            foreach (Vector2Int step in path)
                forbidden.Add(step);
        }

        private void FailBossFight()
        {
            hud.EndBossTimer();
            phase = Phase.StageClear;
            timer = CleanupBalance.StageClearPause;
            transition = Transition.Fail;
            engine.color = mint;
            hud.ShowStrip($"보스 도전 실패 · {run.Info.ChapterStartName}부터 다시 청소", Danger);
            run.Hints.NoteBossFail();
            CleanupAudio.Play(Sfx.BossFail);
            stalledGlow = true;
            hud.SetReturnGlow(run.CanReturn);
        }

        /// <summary>보스 균열(보스 화면)과 HUD 체력 바를 함께 고친다. 분열한 뒤에는 작은 보스마다 자기 체력, 쓰러진 쪽 화면은 치운다.</summary>
        private void SetBossHealth()
        {
            double ratio = grid.BossHealth / grid.BossMaxHealth;
            hud.SetBossHealth(ratio);
            if (!grid.IsSplit)
            {
                bossView.SetHealth(ratio);
                return;
            }
            if (twinView && !grid.IsBoss(twinViewCell))
            {
                BreakPartView(twinView);
                twinView = null;
            }
            if (bossView && !grid.IsBoss(bossViewCell) && twinView)
            {
                BreakPartView(bossView);
                bossView = twinView;
                bossViewCell = twinViewCell;
                twinView = null;
            }
            if (bossView && grid.IsBoss(bossViewCell))
                bossView.SetHealth(grid.PartHealthRatio(bossViewCell));
            if (twinView)
                twinView.SetHealth(grid.PartHealthRatio(twinViewCell));
        }

        private void BreakPartView(CleanupBossView view)
        {
            Vector3 center = view.transform.position;
            Destroy(view.gameObject);
            for (int i = 0; i < 3; i++)
                effects.PlayBreak(center + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.5f), CleanupBalance.DebrisKind.Heavy);
            CleanupAudio.Play(Sfx.BreakHeavy);
            shakeTime = 0.15f;
        }

        private CleanupBossView CreateBossView(Vector2Int cell, float scale)
        {
            CleanupBossView view = new GameObject("Cleanup boss").AddComponent<CleanupBossView>();
            view.transform.SetParent(transform, false);
            view.Build(ToWorld(cell), run.Info, pixel, scale);
            return view;
        }

        /// <summary>분열(토성 고리·해왕성): 큰 보스 화면을 깨고 작은 보스 둘을 그 자리에 세운다.</summary>
        private void ShowSplit()
        {
            Vector3 center = bossView.transform.position;
            Destroy(bossView.gameObject);
            for (int i = 0; i < 5; i++)
                effects.PlayBreak(center + (Vector3)(UnityEngine.Random.insideUnitCircle * 1.1f), CleanupBalance.DebrisKind.Heavy);
            var parts = new List<Vector2Int>(grid.BossParts);
            bossViewCell = parts[0];
            bossView = CreateBossView(bossViewCell, SplitViewScale);
            if (parts.Count > 1)
            {
                twinViewCell = parts[1];
                twinView = CreateBossView(twinViewCell, SplitViewScale);
                twinView.Mirror(bossView);
            }
            run.AddDebris(1);
            CleanupAudio.Play(Sfx.Explosion);
            shakeTime = 0.3f;
            if (!hud.QuietStrips)
                hud.ShowStrip("보스 분열! 둘 다 부숴요", Danger);
            fragmentsLanded = true;
            hud.Refresh(run);
        }

        private void BossDefeated()
        {
            hud.EndBossTimer();
            Vector3 center = bossView.transform.position;
            Destroy(bossView.gameObject);
            bossView = null;
            if (twinView)
                Destroy(twinView.gameObject);
            twinView = null;
            hud.HideBossBar();
            for (int i = 0; i < 6; i++)
                effects.PlayBreak(center + (Vector3)(UnityEngine.Random.insideUnitCircle * 1.2f), CleanupBalance.DebrisKind.Heavy);
            effects.PlayCelebration(center);
            CleanupAudio.Play(Sfx.BossKill);
            shakeTime = 0.3f;
            // 창을 연 채 격파하면 배너는 띄우지 않는다(효과음·연출은 그대로, AND-T19).
            if (!hud.IsWindowOpen)
                celebration.Show("보스 격파!", $"{run.Info.Name}  {CleanupBoss.Name(run.Info)}", 1.6f);
            hud.Refresh(run);
        }

        private void UpdateStallGlow()
        {
            float average = 0f;
            foreach (float seconds in recentStages)
                average += seconds;
            average = recentStages.Count > 0 ? average / recentStages.Count : 0f;
            bool slow = stageElapsed > SlowStageSeconds || (recentStages.Count == 3 && stageElapsed > 2f * average);
            hud.SetReturnGlow(stalledGlow || slow);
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
            effects.PlayUpgrade(robot, run.LaserTier, $"{CleanupUpgrades.Name(kind)} Lv. {CleanupNumber.Format(run.Upgrades.Level(kind))}");
            CleanupAudio.Play(Sfx.Upgrade);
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
                string level = kind == ResearchKind.AutoUpgrade ? "" : $" Lv. {CleanupNumber.Format(run.Research.Level(kind))}";
                effects.PlayUpgrade(robot, run.LaserTier, $"{CleanupResearch.Name(kind)}{level}");
                CleanupAudio.Play(Sfx.Upgrade);
            }

            SpendAndAnnounce();
            SaveProgress(UtcNow());
            hud.Refresh(run, stalled: phase == Phase.Stalled);
            UpdateLens();
        }

        // 귀환 버튼. 스테이지 전환·워프 중에는 열지 않는다(전환 중 칩 적립을 놓치지 않게).
        private void RequestReturn()
        {
            if (!run.CanReturn || phase is Phase.Warping or Phase.Stalled)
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
            // 확인 창이 떠 있는 사이 스테이지를 깼으면 넘어가던 스테이지를 먼저 마무리해 그 칩도 받는다.
            if (phase == Phase.StageClear)
                NextStage();
            if (!run.CanReturn || phase is Phase.Warping or Phase.Stalled)
                return;

            // 워프 좌표(12-15): 확인 창에서 고른 챕터 1스테이지에서 출발한다.
            int chapter = Mathf.Clamp(hud.SelectedWarpChapter, 1, run.MaxWarpChapter);
            CleanupGrid first = CleanupStage.Build(CleanupWarp.StartStage(chapter));
            warpChips = run.Return(first.Remaining, chapter);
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
            CleanupAudio.Play(Sfx.Warp);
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
            stalledGlow = false;
            recentStages.Clear();
            BeginStage();
            hud.ShowChipGain(warpChips, run.Chips);
            CleanupAudio.Play(Sfx.ChipGain);
            hud.OpenResearchTab();
            hud.Refresh(run);
            UpdateLens();
            phase = Phase.Seeking;
        }

        private void NextStage()
        {
            switch (transition)
            {
                case Transition.Fail:
                    // 보스 실패. 챕터 첫 스테이지부터 보스 앞까지 반복 청소하며 고철을 모은다.
                    grid = CleanupStage.Build(run.ChapterStart);
                    run.FailBoss(grid.Remaining);
                    break;
                case Transition.ContinueFarm:
                    grid = CleanupStage.Build(run.Stage + 1);
                    run.ContinueFarm(grid.Remaining);
                    break;
                case Transition.RepeatFarm:
                    grid = CleanupStage.Build(run.ChapterStart);
                    run.RepeatFarm(grid.Remaining);
                    break;
                default:
                    if (!run.Farming)
                    {
                        recentStages.Enqueue(stageElapsed);
                        while (recentStages.Count > 3)
                            recentStages.Dequeue();
                        stalledGlow = false;
                    }
                    grid = CleanupStage.Build(run.Stage + 1);
                    int bestBefore = run.BestStage;
                    run.AdvanceStage(grid.Remaining);
                    NoteJourney(bestBefore);
                    NoteLap(bestBefore);
                    NoteCosmetics(bestBefore);
                    break;
            }
            transition = Transition.Next;
            removed.Clear();
            cell = run.Info.StartCell;
            RebuildStageViews();
            BeginStage();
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
            bombScales.Clear();
            if (backdrop)
                backdrop.Show(run.Info.Definition);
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
            int[] before = CleanupOffline.Levels(run);
            if (run.TryDraw() == CleanupWeapon.Laser)
                return;
            if (run.AutoMerge)
                run.MergeAll();
            AnnounceWeapons(before);
            RefreshWeaponProgress();
        }

        private void ToggleAutoDraw()
        {
            run.ToggleAutoDraw();
            SpendAndAnnounce();
            RefreshWeaponProgress();
            UpdateLens();
        }

        private void ToggleAutoMerge()
        {
            run.ToggleAutoMerge();
            SpendAndAnnounce();
            RefreshWeaponProgress();
        }

        // 자동 합성을 끈 경우 무기 탭의 "합성하기"로 직접 합친다.
        private void MergeNow()
        {
            int[] before = CleanupOffline.Levels(run);
            if (run.MergeAll() == 0)
                return;
            AnnounceWeapons(before);
            RefreshWeaponProgress();
        }

        /// <summary>자동 소비(업그레이드·뽑기·합성)를 하고 새 무기·레벨 상승을 알린다.</summary>
        private void SpendAndAnnounce()
        {
            int[] before = CleanupOffline.Levels(run);
            run.SpendAutomatically();
            AnnounceWeapons(before);
        }

        // 새로 얻은 무기와 오른 레벨을 공개 카드로 차례로 보여 준다(새 무기 먼저). 소리는 카드가 뜰 때 난다.
        private void AnnounceWeapons(int[] before)
        {
            int[] after = CleanupOffline.Levels(run);
            bool changed = false;
            for (int i = 0; i < after.Length; i++)
            {
                if (after[i] <= before[i])
                    continue;
                changed = true;
                reveal?.Enqueue((CleanupWeapon)(i + 1), before[i], after[i]);
            }
            NoteTraitResearch(before, after);
            if (changed)
                UpdateLens();
        }

        /// <summary>
        /// 무기가 처음 Lv.9에 닿으면 특성 연구가 열렸다고 알린다(12-15). 레벨은 귀환해도 줄지 않으므로 한 번만 뜬다.
        /// 온라인 레벨 상승과 오프라인 정산 모두 부른다.
        /// </summary>
        private void NoteTraitResearch(int[] before, int[] after)
        {
            string text = TraitResearchNotice(before, after);
            if (text != null)
                Notify(text, new Color(0.84f, 0.62f, 1f));
        }

        /// <summary>
        /// 새로 열린 특성 연구 알림 문구. 여러 무기가 한 번에 열리면 띠 하나로 묶는다(12-22 AND-T27: 알림 상한 6개에 걸려 일부가 사라짐).
        /// 열린 것이 없으면 null.
        /// </summary>
        internal static string TraitResearchNotice(int[] before, int[] after)
        {
            string first = null;
            int count = 0;
            for (int i = 0; i < after.Length; i++)
                if (CleanupCombat.TraitTier(before[i]) < CleanupResearch.TraitResearchFromTier &&
                    CleanupCombat.TraitTier(after[i]) >= CleanupResearch.TraitResearchFromTier)
                {
                    first ??= CleanupCombat.Name((CleanupWeapon)(i + 1));
                    count++;
                }
            return count == 0 ? null : count == 1 ? $"{first} 특성 연구가 열렸어요" : $"{first} 외 {count - 1}개 특성 연구가 열렸어요";
        }

        // 임무 창에서 보상 받기. 칩·부품을 더하고 저장한다(부품이 생기면 자동 뽑기가 바로 쓸 수 있다).
        private void ClaimMission(bool repeat, int index)
        {
            if (!run.Missions.TryClaim(run, repeat, index, out _, out _))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            SpendAndAnnounce();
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
            _ => ArmsColor(weapon) ?? CleanupEffects.LaserColor(run.LaserTier)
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

        // 화면비에 따른 카메라 크기(반응형). 기본 세로 반폭 5.3(9:16에서 가로 약 6칸)이고,
        // 세로로 긴 화면에서는 가로가 최소 그만큼 보이도록 세로 크기를 늘린다. 넓은 화면은 5.3 그대로라 옆이 더 보인다.
        private const float BaseOrthographicSize = 5.3f;
        private const float MinHalfWidth = BaseOrthographicSize * 9f / 16f;

        private void FitCamera()
        {
            float aspect = worldCamera.aspect;
            if (aspect <= 0f)
                return;
            worldCamera.orthographicSize = Mathf.Max(BaseOrthographicSize, MinHalfWidth / aspect);
        }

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
            float view = halfHeight * 2f;
            float visibleCenter = (bottom + (1f - top)) * 0.5f;
            float offset = (visibleCenter - 0.5f) * view;
            var target = new Vector2(robot.position.x, robot.position.y - offset);
            // 너무 멀리 떨어졌으면(순간 이동 등) 따라가지 않고 바로 맞춘다.
            if (snap || !cameraReady || (target - cameraFocus).sqrMagnitude > view * view)
            {
                cameraFocus = target;
                cameraVelocity = Vector2.zero;
                cameraReady = true;
            }
            else
            {
                cameraFocus = Vector2.SmoothDamp(cameraFocus, target, ref cameraVelocity, CameraSmoothTime,
                    Mathf.Infinity, Time.deltaTime);
            }
            // Keep one world unit around the robot inside the visible playfield.
            const float edgeClearance = 1f;
            float limitX = Mathf.Max(0f, halfHeight * worldCamera.aspect - edgeClearance);
            float limitY = Mathf.Max(0f, halfHeight * (1f - bottom - top) - edgeClearance);
            var boundedFocus = new Vector2(
                Mathf.Clamp(cameraFocus.x, target.x - limitX, target.x + limitX),
                Mathf.Clamp(cameraFocus.y, target.y - limitY, target.y + limitY));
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
                _ when debris.IsFragment => run.Info.Boss?.fragment,
                _ when debris.Kind == CleanupBalance.DebrisKind.Heavy => run.Info.Definition?.heavyDebris,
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

        private void OnSettingsChanged()
        {
            CleanupSettings.Current.ApplyDisplay();
            hud?.RefreshAudioToggles();
        }

        private void OnDestroy()
        {
            CleanupSettings.Changed -= OnSettingsChanged;
            testPurchase?.Dispose();
            ReleaseSprite(pixel);
            ReleaseSprite(debrisSprite);
            ReleaseSprite(hullSprite);
            ReleaseSprite(pulseSprite);
            ReleaseSprite(cutterSprite);
            if (robotTitle)
                Destroy(robotTitle.gameObject);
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
