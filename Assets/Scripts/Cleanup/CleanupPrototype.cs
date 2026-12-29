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
        // 중력장(소행성대)의 새 파편은 보스 가운데에서 이만큼 떨어진 화면 밖에서 날아온다.
        private const float GravityArcDistance = 9f;
        // 옆으로 움직이는 보스(목성)에 밀린 로봇이 미끄러지는 속도(칸/초). 보스 그림(6)과 같다.
        private const float PushSpeed = 6f;
        // 정체 판정(F2·F6). 한 스테이지가 2.5분을 넘거나 직전 세 스테이지 평균의 2배를 넘으면 귀환 버튼을 강조한다.
        private const float SlowStageSeconds = 150f;

        private CleanupGrid grid;
        private readonly List<Vector2Int> removed = new();
        private readonly Queue<Vector2Int> path = new();
        private Vector2Int pierceEnd;
        private readonly Dictionary<Vector2Int, SpriteRenderer> debrisViews = new();
        /// <summary>연료통 연쇄로 늦춰 보여 줄 연출(남은 시간, 연출, 그때 지울 잔해 그림).</summary>
        private readonly List<(float wait, Action show, SpriteRenderer view)> blastShows = new();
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
        // 언 보조 무기 표시(명왕성 보스).
        private SpriteRenderer frost;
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
        // 쌍둥이 보스(아로코트)는 두 덩어리가 거의 맞닿게 조금 크게 그린다.
        private const float TwinViewScale = 0.66f;
        // 시한 폭탄 그림의 원래 크기. 시간이 3초 남으면 부풀었다 줄어들며 깜빡인다.
        private readonly Dictionary<Vector2Int, Vector3> bombScales = new();
        private bool reflectShown;
        private bool rampageShown;
        private CleanupBackdrop backdrop;
        private bool shieldShown;
        private int tunedShown = -1;
        private int shellShown;
        private int lampsShown;
        private int heatShown;
        private int dawnShown;
        private int dotsShown;
        private bool doorShown;
        private int cloudShown;
        private bool glareShown;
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
            int stageIndex = restored?.StageIndex ?? 1;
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
            HookChallenge();
            HookCollection();
            hud.ConfigureQa(QaJump, QaStrengthen, QaResources, QaWeapons, QaRewind, QaNotice, QaResetHints, QaVisitor);
            hud.ConfigureSettings(ReplayHints, ResetProgress, ToggleNotice);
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
                travelMapPending || hud.IsTravelMapOpen || hud.IsMissionOpen || hud.IsChallengeOpen || hud.IsShopOpen || hud.IsOddsOpen || hud.IsQaOpen || hud.IsSettingsOpen;
            // 오프라인에서 보스를 격파했으면 복귀 요약을 닫은 뒤 배너만 짧게 띄운다(F8).
            hud.SummaryClosed += lastBoss =>
            {
                offlineBonus = null;
                if (lastBoss != null)
                    celebration.Show($"보스 {lastBoss} 격파!", "자리를 비운 동안", 2f);
                AskNoticeAfterReward();
            };
            // 앞선 실행에서 예약한 알림을 정리한다.
            NoteNoticePause(false);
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
            // 안드로이드 뒤로 가기는 Esc 키로 들어온다. 맨 위 창 하나를 닫는다.
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true && !SplashShowing)
                hud.CloseTopWindow();
            ShowPendingSummary();
            // 배너가 떠 있는 동안 창을 열면 배너를 닫아 창 내용을 가리지 않는다(AND-T19).
            if (celebration.IsShowing && hud.IsWindowOpen)
                celebration.Hide();
            TickEnding(delta);
            TickTravelMap();
            TickArrival(delta);
            TickFriend(delta);
            TickHints();
            TickCosmetics(delta);
            TickTitle(delta);
            TickDaily(delta);
            TickVisitors(delta);
            TickBossLoadout();
            // 출격 부스터는 실제 시각으로 줄어든다. 정산 중에는 정산 계산이 줄이고, 보스 도전 중에는 원래 청소와 함께 멈춘다.
            if (settling == null && challenge == null)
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
            TickBlastShows(delta);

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

            // 새 주소에 모인 이웃들을 보는 동안에는 청소를 멈춘다.
            if (EndingPlaying)
                return;

            combatTime += delta;
            if (challenge == null)
                run.AdvanceBossRetryWait(delta);
            if (run.AutoDraw && run.CanDraw)
            {
                SpendAndAnnounce();
                RefreshWeaponProgress();
                UpdateLens();
            }

            if (phase is Phase.Seeking or Phase.Flying or Phase.Cleaning or Phase.Departing)
            {
                if (challenge == null)
                {
                    stageElapsed += delta;
                    UpdateStallGlow();
                }
                if (Battle.InBossFight && grid.HasBoss && bossEngaged)
                {
                    TickBoss(delta);
                    if (phase == Phase.StageClear)
                        return;
                }
            }

            shots.FarOnly = bossEngaged && bossFight != null && grid.HasBoss && bossFight.Glaring(bossTime);
            shots.FrozenSlot = bossEngaged && bossFight != null && grid.HasBoss ? bossFight.FrozenSlot : 0;
            if (bossEngaged && bossFight != null && grid.HasBoss)
                bossFight.Tune(shots, bossTime);
            else
                shots.TunedSlot = shots.CloudedSlot = -1;
            UpdateResonanceView();
            UpdateShellView();
            UpdateDuskView();
            UpdateHeatView();
            UpdateDawnView();
            UpdateDotsView();
            UpdateDoorView(delta);
            UpdateCloudView();
            UpdateGlareView();
            UpdateDustView();
            UpdateFrostView();
            UpdateChilledDebris();

            switch (phase)
            {
                case Phase.Seeking:
                    FindNextTarget();
                    break;
                case Phase.Flying:
                    Fly(Battle.FlightSpeed * delta);
                    break;
                case Phase.Cleaning when bossEngaged && bossFight != null && grid.IsBoss(target) && bossFight.WantsMove(grid, cell, bossTime):
                    // 낮인 쪽이 넘어갔다. 쏘지 않고 자리를 옮긴다.
                    FindNextTarget();
                    break;
                case Phase.Cleaning:
                    if (shots.Next(Battle) <= combatTime)
                        Fire();
                    break;
                case Phase.Departing:
                    // 보스에 밀렸으면 새 칸으로 미끄러진다. 평소에는 이미 그 칸에 있다.
                    robot.position = Vector3.MoveTowards(robot.position, ToWorld(cell), PushSpeed * delta);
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
            PlaceVisitor();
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
            if (run != null)
                NoteNoticePause(paused);
            if (!paused && hud != null)
                hud.RefreshNoticeSwitch();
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
                AbortChallenge();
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
            if (TakeNoticeDialog(UtcNow() - since))
            {
                ResumeAfterOffline();
                return;
            }
            ApplyOffline(since, UtcNow());
            RequestCloudCheck();
            if (settling == null)
                ResumeAfterOffline();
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

        private void SaveProgress(long now)
        {
            if (!saveSlots.AccountDeletionBlocksPlay && !hud.IsAccountChoicePending && save.Write(CaptureProgress(now)))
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

        private Color ShotColor(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => Lilac,
            CleanupWeapon.Focused => Amber,
            CleanupWeapon.Chain => new Color(0.43f, 0.72f, 1f),
            CleanupWeapon.Twin => new Color(1f, 0.6f, 0.84f),
            _ => ArmsColor(weapon) ?? CleanupEffects.LaserColor(run.LaserTier)
        };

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
