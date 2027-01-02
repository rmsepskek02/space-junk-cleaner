using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>목적지 보스 전용 패턴 1~3단계(12-15)를 화면 진행으로 확인한다: 첫 만남 설명, 장벽, 반사 파편, 폭주, 시한 폭탄, 중력장, 좌우 이동, 분열, 충전 공격.</summary>
    internal sealed class BossPatternPlayTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            sandbox.Exit();
        }

        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);

        /// <summary>stage(보스 스테이지)에서 시작한다. 보스를 레이저 약 20발에 잡을 공격력의 1/divide로 싸운다.</summary>
        private static IEnumerator Start(int stage, int divide, float speed = 8f)
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261214, autoDraw = false, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, stage);
            CleanupQa.Strengthen(data);
            data.upgrades[(int)UpgradeKind.Attack] = Mathf.Max(1, data.upgrades[(int)UpgradeKind.Attack] / divide);
            data.hintsSeen = ~0;
            // 장면을 불러오는 1초 안팎이 오프라인 정산으로 지나가면 지켜보기 전에 잔해가 치워진다. 저장 시각을 앞으로 둬 정산을 막는다.
            data.savedAtUtcMs += 60000;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            foreach (CleanupSplash splash in Object.FindObjectsByType<CleanupSplash>(FindObjectsSortMode.None))
                splash.Skip();
            yield return null;
            Time.timeScale = speed;
        }

        /// <summary>보스전 경과 시간이 seconds가 될 때까지(최대 realSeconds 실제 초) 기다린다.</summary>
        private static IEnumerator WaitBossTime(CleanupPrototype prototype, float seconds, float realSeconds = 40f)
        {
            float until = Time.realtimeSinceStartup + realSeconds;
            while (Time.realtimeSinceStartup < until &&
                   !(Field<bool>(prototype, "bossEngaged") && Field<float>(prototype, "bossTime") >= seconds))
                yield return null;
            Assert.IsTrue(Field<bool>(prototype, "bossEngaged"), "보스 도전이 시작되지 않았다.");
            Assert.GreaterOrEqual(Field<float>(prototype, "bossTime"), seconds, "보스전 시간이 흐르지 않았다.");
        }

        private static void AssertPatternFits(CleanupPrototype prototype, params Bounds[] subjects)
        {
            var camera = Field<Camera>(prototype, "worldCamera");
            var hud = Field<CleanupHud>(prototype, "hud");
            var follow = typeof(CleanupPrototype).GetMethod("FollowRobot", Private);
            float originalAspect = camera.aspect;
            try
            {
                foreach (float aspect in new[] { 1080f / 2340f, 1080f / 2520f, 1536f / 2048f })
                {
                    camera.aspect = aspect;
                    follow.Invoke(prototype, new object[] { false });
                    (float bottom, float top) = hud.ObscuredFractions();
                    foreach (Bounds bounds in subjects)
                    {
                        Vector3 min = camera.WorldToViewportPoint(bounds.min);
                        Vector3 max = camera.WorldToViewportPoint(bounds.max);
                        Assert.That(min.x, Is.GreaterThanOrEqualTo(0f));
                        Assert.That(max.x, Is.LessThanOrEqualTo(1f));
                        Assert.That(min.y, Is.GreaterThanOrEqualTo(bottom));
                        Assert.That(max.y, Is.LessThanOrEqualTo(1f - top));
                    }
                }
            }
            finally
            {
                camera.aspect = originalAspect;
                follow.Invoke(prototype, new object[] { true });
            }
        }

        // 로봇이 보스 옆에 선 뒤에는 어느 쪽에 서 있어도 보스 몸 전체가 체력 바와 하단 패널 사이에 보인다.
        [UnityTest]
        public IEnumerator BossStaysInViewDuringTheFight([Values(20, 45, 50, 70, 90, 95)] int stage)
        {
            yield return Start(stage, 10);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            yield return WaitBossTime(prototype, 4f, 60f);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            while (grid.HasBoss && Field<bool>(prototype, "bossEngaged") && Field<float>(prototype, "bossTime") < 12f)
            {
                var view = Field<CleanupBossView>(prototype, "bossView");
                var twin = Field<CleanupBossView>(prototype, "twinView");
                if (twin)
                    AssertPatternFits(prototype, view.FrameBounds, twin.FrameBounds);
                else
                    AssertPatternFits(prototype, view.FrameBounds);
                yield return null;
            }
        }

        private static Rect Box(string name)
        {
            var corners = new Vector3[4];
            GameObject.Find(name).GetComponent<RectTransform>().GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // 보스전 안내는 보스를 가리지 않게 하단 패널 바로 위에 뜨고, 이기든 지든 보스가 끝나면 첫 설명이 남지 않는다.
        [UnityTest]
        public IEnumerator BossNoticesStayOnThePanelAndEndWithTheBoss([Values(true, false)] bool win)
        {
            yield return Start(20, 10, 1f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            Time.timeScale = 8f;
            yield return WaitBossTime(prototype, 0.01f);
            Time.timeScale = 1f;
            StringAssert.StartsWith("암석 장벽:", hud.ExplainText);
            Assert.IsTrue(hud.StripShowing);
            Canvas.ForceUpdateCanvases();
            Assert.Greater(Box("Boss pattern explain").yMin, Box("Tab panel").yMax, "설명이 하단 패널 위에 있다.");
            Assert.GreaterOrEqual(Box("Stage clear strip").yMin + 0.5f, Box("Boss pattern explain").yMax, "띠는 설명 위에 있다.");
            Assert.Less(Box("Stage clear strip").center.y, Screen.height * CleanupHud.StripAnchorY - 1f, "띠가 보스 높이에 떴다.");

            if (win)
            {
                var grid = Field<CleanupGrid>(prototype, "grid");
                grid.TryHit(grid.BossCenter, grid.BossHealth * 0.999d, out _, out _, out _);
                Assert.IsTrue(grid.HasBoss, "마지막 한 발은 로봇이 쏜다.");
                float until = Time.realtimeSinceStartup + 10f;
                while (grid.HasBoss && Time.realtimeSinceStartup < until)
                    yield return null;
                Assert.IsFalse(grid.HasBoss, "보스가 쓰러지지 않았다.");
                Assert.Less(Field<float>(prototype, "bossTime"), 4f, "설명이 저절로 사라지기 전에 이겨야 한다.");
            }
            else
                typeof(CleanupPrototype).GetMethod("FailBossFight", Private).Invoke(prototype, null);
            yield return new WaitForSeconds(0.5f);
            Assert.IsNull(hud.ExplainText, "보스가 끝났는데 설명이 남았다.");
        }

        [UnityTest]
        public IEnumerator MoonMinerRaisesBarriers()
        {
            yield return Start(20, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("암석 장벽:", hud.ExplainText, "처음 만나면 설명이 뜬다.");
            yield return WaitBossTime(prototype, CleanupBoss.LandingTime(BossKind.Barrier, 1) + 0.2f);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.Greater(grid.BarrierCount, 0, "첫 장벽이 서지 않았다.");
        }

        [UnityTest]
        public IEnumerator PlutoDrillerFreezesAWeaponUntilIceBreaks()
        {
            yield return Start(70, 10);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            // 보조 무기가 있어야 언다. 피해가 약해 싸움 길이를 바꾸지 않는 1레벨 하나를 끼운다.
            var auxiliary = Field<CleanupWeapon[]>(prototype.QaRun, "auxiliary");
            auxiliary[0] = CleanupWeapon.Focused;
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("빙결:", hud.ExplainText);
            auxiliary[0] = CleanupWeapon.Focused;
            yield return WaitBossTime(prototype, CleanupBoss.FreezeFirst + 0.05f);
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            Assert.AreEqual(1, fight.FrozenSlot, "보조 무기 칸이 얼지 않았다.");
            yield return null;
            yield return null;
            Assert.IsTrue(Field<SpriteRenderer>(prototype, "frost").enabled, "언 표시가 보이지 않는다.");
            AssertViewsMatch(prototype, "얼음 조각이 떨어진 뒤");
            float until = Time.realtimeSinceStartup + 20f;
            while (fight.FrozenSlot != 0 && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.AreEqual(0, fight.FrozenSlot, "풀리지 않았다.");
            yield return null;
            yield return null;
            Assert.IsFalse(Field<SpriteRenderer>(prototype, "frost").enabled, "풀렸는데 언 표시가 남았다.");
        }

        [UnityTest]
        public IEnumerator VenusModuleReflectsFragments()
        {
            yield return Start(25, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("반사막:", hud.ExplainText);
            yield return WaitBossTime(prototype, CleanupBoss.ReflectPeriod - CleanupBoss.ReflectDuration);
            var grid = Field<CleanupGrid>(prototype, "grid");
            // 첫 반사막 3초 동안 로봇이 주변 잔해를 치우느라 보스를 못 맞힐 수 있어 두 번째 반사막까지 본다.
            int fragments = 0;
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && grid.HasBoss && fragments == 0 &&
                   Field<float>(prototype, "bossTime") < 2f * CleanupBoss.ReflectPeriod)
            {
                fragments = grid.FragmentCount;
                yield return null;
            }
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.Greater(fragments, 0, "반사막 동안 맞혔는데 파편이 생기지 않았다.");
        }

        [UnityTest]
        public IEnumerator MercurySatelliteRampagesInLastTwentySeconds()
        {
            yield return Start(30, 12);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            yield return WaitBossTime(prototype, CleanupBoss.TimeLimit - CleanupBoss.RampageSeconds - 1f, 60f);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.IsFalse(Field<bool>(prototype, "rampageShown"));
            yield return WaitBossTime(prototype, CleanupBoss.TimeLimit - CleanupBoss.RampageSeconds + 0.5f);
            Assert.IsTrue(Field<bool>(prototype, "rampageShown"), "남은 20초에 폭주하지 않았다.");
        }

        // 화면의 잔해 그림이 격자의 잔해(보스 제외)와 칸마다 맞는가. 폭탄 무더기·끌어당김·보스 이동 뒤에도 어긋나지 않아야 한다.
        private static void AssertViewsMatch(CleanupPrototype prototype, string when)
        {
            var grid = Field<CleanupGrid>(prototype, "grid");
            var views = Field<Dictionary<Vector2Int, SpriteRenderer>>(prototype, "debrisViews");
            var cells = new HashSet<Vector2Int>();
            foreach (var entry in grid.DebrisCells)
                if (!entry.Value.IsBoss)
                    cells.Add(entry.Key);
            CollectionAssert.AreEquivalent(cells, views.Keys, $"{when}: 잔해 그림이 격자와 다르다.");
        }

        /// <summary>터지면 두 단계로 이어지는 연료통(옆 연료통 둘레에 첫 폭발이 닿지 않는 잔해가 있는 것)을 조준시킨다.</summary>
        private static void AimAtFuelPair(CleanupPrototype prototype)
        {
            var grid = Field<CleanupGrid>(prototype, "grid");
            static bool Near(Vector2Int a, Vector2Int b) => a != b && Mathf.Abs(a.x - b.x) <= 1 && Mathf.Abs(a.y - b.y) <= 1;
            var cells = new List<Vector2Int>();
            foreach (var entry in grid.DebrisCells)
                cells.Add(entry.Key);
            foreach (Vector2Int first in cells)
                foreach (Vector2Int second in cells)
                {
                    if (!Near(first, second) || grid.SpecialAt(first) != DebrisSpecial.Fuel || grid.SpecialAt(second) != DebrisSpecial.Fuel ||
                        !cells.Exists(cell => Near(second, cell) && cell != first && !Near(first, cell)))
                        continue;
                    typeof(CleanupPrototype).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(prototype, first);
                    typeof(CleanupPrototype).GetMethod("BeginCleaning", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(prototype, null);
                    return;
                }
            Assert.Fail("맞닿은 연료통이 없다.");
        }

        [UnityTest]
        public IEnumerator FuelChainShowsOneAfterAnother()
        {
            // AND-T31: 4-3의 맞닿은 연료통. 격자에서는 한 번에 사라지고, 휘말린 잔해 그림은 단계마다 0.1초씩 늦게 터진다.
            // 연료통은 시작 칸 바로 위에 있어 금방 터진다. 조준할 때까지 시간을 멈춘다.
            Time.timeScale = 0f;
            yield return Start(18, 1, 0f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var shows = Field<List<(float wait, System.Action show, SpriteRenderer view)>>(prototype, "blastShows");
            // 로봇이 둘레를 먼저 치우면 한 단계로 끝나므로, 잔해가 다 있을 때 맞닿은 연료통을 바로 조준하게 한다.
            AimAtFuelPair(prototype);
            Time.timeScale = 1f;
            float until = Time.realtimeSinceStartup + 10f;
            float latest = 0f;
            while (Time.realtimeSinceStartup < until && latest < 0.11f)
            {
                yield return null;
                foreach (var entry in shows)
                    latest = Mathf.Max(latest, entry.wait);
            }
            Assert.Greater(latest, 0.11f, "연쇄가 두 단계로 늦춰지지 않았다.");
            Assert.LessOrEqual(latest, 0.5f);
            AssertViewsMatch(prototype, "연쇄 연출 중");
            var held = new List<SpriteRenderer>();
            foreach (var entry in shows)
                if (entry.view)
                    held.Add(entry.view);
            Assert.IsNotEmpty(held, "휘말린 잔해 그림이 폭발 전에 사라졌다.");
            yield return new WaitForSeconds(0.7f);
            foreach (SpriteRenderer view in held)
                Assert.IsFalse(view, "연출이 끝났는데 잔해 그림이 남았다.");
            AssertViewsMatch(prototype, "연쇄 연출 뒤");
        }

        [UnityTest]
        public IEnumerator MarsCarrierThrowsTimeBombs()
        {
            yield return Start(35, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("시한 폭탄:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            int bombs = 0;
            float landing = CleanupBoss.LandingTime(BossKind.TimeBomb, 1);
            yield return WaitBossTime(prototype, landing - 0.05f);
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && Field<float>(prototype, "bossTime") < landing + 1f && bombs == 0)
            {
                bombs = grid.BombCount;
                yield return null;
            }
            Assert.Greater(bombs, 0, "폭탄이 떨어지지 않았다.");
            AssertViewsMatch(prototype, "폭탄 낙하");
            yield return WaitBossTime(prototype, landing + 8.5f, 60f);
            AssertViewsMatch(prototype, "폭탄 시간 끝");
        }

        [UnityTest]
        public IEnumerator BeltSorterPullsDebrisIn()
        {
            yield return Start(40, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("중력:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.AreEqual(1, grid.Remaining, "로봇은 주변을 다 치운 뒤 보스에 도전한다.");
            float landing = CleanupBoss.LandingTime(BossKind.Gravity, 1);
            yield return WaitBossTime(prototype, landing - 0.05f);
            int pulled = 0;
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && Field<float>(prototype, "bossTime") < landing + 1f && pulled == 0)
            {
                pulled = grid.Remaining - 1;
                yield return null;
            }
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.Greater(pulled, 0, "보스를 가리는 잔해가 오지 않았다(AND-T32).");
            AssertViewsMatch(prototype, "끌어당김");
        }

        [UnityTest]
        public IEnumerator JupiterProbeSwaysAndViewFollows()
        {
            yield return Start(45, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("좌우 이동:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            // AND-T33: 로봇이 따라붙어도 양쪽 끝에 모두 닿는다. 로봇은 보스 칸에 들어가지 않는다.
            Time.timeScale = 4f;
            int left = grid.BossCenter.x, right = left;
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && grid.HasBoss && Field<float>(prototype, "bossTime") < 50f &&
                   (left > 2 || right < grid.Width - 3))
            {
                left = Mathf.Min(left, grid.BossCenter.x);
                right = Mathf.Max(right, grid.BossCenter.x);
                Assert.IsFalse(grid.IsBoss(Field<Vector2Int>(prototype, "cell")), "로봇이 보스와 겹쳤다.");
                yield return null;
            }
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            Assert.AreEqual(2, left, "보스가 왼쪽 끝에 닿지 않았다.");
            Assert.AreEqual(grid.Width - 3, right, "보스가 오른쪽 끝에 닿지 않았다.");
            yield return WaitBossTime(prototype, Field<float>(prototype, "bossTime") + 0.4f);
            var view = Field<CleanupBossView>(prototype, "bossView");
            Vector3 expected = (Vector3)typeof(CleanupPrototype).GetMethod("ToWorld", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { grid.BossCenter });
            Assert.Less(Mathf.Abs(view.transform.position.x - expected.x), 0.6f, "보스 그림이 새 자리를 따라가지 않았다.");
            AssertViewsMatch(prototype, "보스 이동");
        }

        [UnityTest]
        public IEnumerator SaturnRingMinerSplitsIntoTwoViews()
        {
            yield return Start(50, 2);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("분열:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            float until = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < until && grid.HasBoss && !grid.IsSplit)
                yield return null;
            Assert.IsTrue(grid.IsSplit, "체력 절반에서 나뉘지 않았다(공격력 조정 필요).");
            yield return null;
            var parts = new List<Vector2Int>(grid.BossParts);
            var first = Field<CleanupBossView>(prototype, "bossView");
            var second = Field<CleanupBossView>(prototype, "twinView");
            Assert.IsTrue(first, "작은 보스 화면이 없다.");
            if (parts.Count == 2)
                Assert.IsTrue(second, "두 번째 작은 보스 화면이 없다.");
            Assert.Less(first.transform.localScale.x, 0.9f, "작은 보스는 작게 그린다.");
            AssertViewsMatch(prototype, "분열");
            // 끝까지 싸우면 둘 다 부서져 다음 스테이지로 가거나, 시간이 다 되어 실패한다. 어느 쪽이든 화면이 남지 않는다.
            until = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < until && Field<bool>(prototype, "bossEngaged"))
                yield return null;
            Assert.IsFalse(Field<CleanupBossView>(prototype, "twinView"), "끝난 뒤 작은 보스 화면이 남았다.");
        }

        [UnityTest]
        public IEnumerator HeliopauseBeaconShowsWhoseTurnItIs()
        {
            yield return Start(80, 6);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            var shots = Field<CleanupShots>(prototype, "shots");
            Assert.AreEqual(-1, shots.TunedSlot, "보스를 조준하기 전이다.");
            yield return WaitBossTime(prototype, 0.5f);
            StringAssert.StartsWith("공명:", hud.ExplainText);
            Assert.AreEqual(0, shots.TunedSlot);
            var ring = GameObject.Find("Boss tune ring").GetComponent<SpriteRenderer>();
            var icon = GameObject.Find("Boss tune icon").GetComponent<SpriteRenderer>();
            Assert.IsTrue(ring.enabled);
            Assert.AreEqual(UiArt.WeaponIcon(CleanupWeapon.Laser), icon.sprite);
            Color laser = ring.color;
            AssertPatternFits(prototype, ring.bounds, icon.bounds);
            yield return WaitBossTime(prototype, CleanupBoss.ResonancePeriod + 0.5f);
            Assert.AreEqual(1, shots.TunedSlot);
            CleanupWeapon weapon = Field<CleanupRun>(prototype, "run").WeaponAt(1);
            Assert.AreNotEqual(laser, ring.color, "차례가 바뀌면 색도 바뀐다.");
            Assert.AreEqual(weapon != CleanupWeapon.Laser, icon.enabled, "빈 칸이면 그림이 없다.");
        }

        [UnityTest]
        public IEnumerator OortNucleusShellPeelsOff()
        {
            yield return Start(85, 6, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("얼음 껍질:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            var shell = GameObject.Find("Boss shell").GetComponent<SpriteRenderer>();
            Assert.IsFalse(shell.enabled);
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && grid.BossShell == 0)
                yield return null;
            Assert.Greater(grid.BossShell, 0, "껍질을 두르지 않았다(공격력 조정 필요).");
            double health = grid.BossHealth;
            yield return null;
            Assert.IsTrue(shell.enabled);
            AssertPatternFits(prototype, shell.bounds);
            StringAssert.Contains("겹", GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
            while (Time.realtimeSinceStartup < until && grid.BossShell > 0)
            {
                Assert.AreEqual(health, grid.BossHealth, "껍질이 있는데 피해를 입었다.");
                yield return null;
            }
            Assert.AreEqual(0, grid.BossShell, "껍질이 다 벗겨지지 않았다.");
            yield return null;
            Assert.IsFalse(shell && shell.enabled);
        }

        [UnityTest]
        public IEnumerator FriendComesWithTheReplyAfterTheLastDot()
        {
            yield return Start(105, 1, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            float until = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < until && Field<float>(prototype, "letterLeft") <= 0f)
                yield return null;
            Assert.Greater(Field<float>(prototype, "letterLeft"), 0f, "22-1에 들어섰는데 편지가 오지 않았다.");
            Assert.AreEqual(22, prototype.QaRun.Info.Chapter);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.5f);
            var friend = GameObject.Find("Friend").GetComponent<SpriteRenderer>();
            Assert.IsTrue(friend.enabled);
            Assert.Less((friend.transform.position - Field<Transform>(prototype, "robot").position).magnitude, 2.2f, "로봇 곁에 선다.");
            Time.timeScale = 4f;
            while (Time.realtimeSinceStartup < until && friend.enabled)
                yield return null;
            Assert.IsFalse(friend.enabled, "편지가 끝나면 돌아간다.");
        }

        [UnityTest]
        public IEnumerator EpsilonDustBuysTime()
        {
            yield return Start(125, 14, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("먼지 띠:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            double start = fight.TimeLimit;
            Assert.AreEqual(fight.StartLimit, start);
            Assert.Less(start, 60d);
            bool flew = false;
            float until = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < until && grid.HasBoss && Field<float>(prototype, "bossTime") < 9.8f)
            {
                flew |= GameObject.Find("Boss time gain");
                yield return null;
            }
            Assert.IsTrue(grid.HasBoss, "보스가 먼저 끝났다(공격력 조정 필요).");
            Assert.Greater(fight.TimeLimit, start, "먼지를 치우면 시간이 는다.");
            Assert.IsTrue(flew, "번 시간이 날아가지 않았다.");
            Assert.IsTrue(GameObject.Find("Boss dust").GetComponent<SpriteRenderer>().enabled);
            StringAssert.Contains("엡실론", Field<TMPro.TextMeshProUGUI>(hud, "stage").text);
            StringAssert.DoesNotContain("에리다누스", Field<TMPro.TextMeshProUGUI>(hud, "stage").text);
        }

        [UnityTest]
        public IEnumerator SiriusRobotStepsBackFromTheGlare()
        {
            yield return Start(120, 14, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("눈부심:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            int Away() => Mathf.Max(Mathf.Abs(Field<Vector2Int>(prototype, "cell").x - grid.BossCenter.x), Mathf.Abs(Field<Vector2Int>(prototype, "cell").y - grid.BossCenter.y)) - 1;
            yield return WaitBossTime(prototype, 6.7f);
            Assert.AreEqual(1, Away());
            yield return WaitBossTime(prototype, 9.5f);
            Assert.IsTrue(grid.HasBoss, "보스가 먼저 끝났다(공격력 조정 필요).");
            Assert.GreaterOrEqual(Away(), 3, "빛나는 동안 물러난다.");
            Assert.IsTrue(Field<CleanupShots>(prototype, "shots").FarOnly);
            StringAssert.Contains("눈부심 · 먼 무기만", GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
            Assert.IsTrue(GameObject.Find("Boss glare").GetComponent<SpriteRenderer>().enabled);
            Assert.IsTrue(GameObject.Find("Boss glare edge").GetComponent<LineRenderer>().enabled);
            yield return WaitBossTime(prototype, 13.5f);
            Assert.AreEqual(1, Away(), "빛이 꺼지면 다시 다가간다.");
            Assert.IsFalse(Field<CleanupShots>(prototype, "shots").FarOnly);
        }

        [UnityTest]
        public IEnumerator LuhmanMachineCloudsTheStrongestWeapon()
        {
            yield return Start(115, 14, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("구름 옷:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            yield return WaitBossTime(prototype, 9f);
            Assert.AreEqual(-1, fight.CloudedSlot);
            yield return WaitBossTime(prototype, 11.5f);
            Assert.IsTrue(grid.HasBoss, "보스가 먼저 끝났다(공격력 조정 필요).");
            double[] dealt = Field<CleanupShots>(prototype, "shots").BossDamageBySlot;
Assert.GreaterOrEqual(fight.CloudedSlot, 0, "가장 아프게 때린 무기를 구름이 막는다.");
            Assert.Greater(dealt[fight.CloudedSlot], 0d);
            StringAssert.Contains("구름 · ", GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
            Assert.IsTrue(GameObject.Find("Boss cloud").GetComponent<SpriteRenderer>().enabled);
            Assert.IsTrue(GameObject.Find("Boss cloud icon").GetComponent<SpriteRenderer>().enabled);
        }

        [UnityTest]
        public IEnumerator BarnardInnTurnsWeakShotsAway()
        {
            yield return Start(110, 14, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("두꺼운 문:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            yield return WaitBossTime(prototype, 6f);
            Assert.IsTrue(grid.HasBoss, "보스가 먼저 끝났다(공격력 조정 필요).");
            Assert.AreEqual(grid.BossMaxHealth * 0.001d, grid.BossArmor, grid.BossMaxHealth * 1e-9);
            StringAssert.Contains("두꺼운 문", GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
            var wear = GameObject.Find("Boss wear").GetComponent<SpriteRenderer>();
            Assert.IsTrue(wear.enabled);
            Assert.Less(wear.color.a, 1f);
        }

        [UnityTest]
        public IEnumerator AlphaCentauriDotsGoOutOneByOne()
        {
            yield return Start(105, 4, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("세 점:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            string Note() => GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text;
            StringAssert.Contains("첫째 점 · 어둠", Note());
            float until = Time.realtimeSinceStartup + 40f;
            for (int dot = 1; dot <= 2; dot++)
            {
                while (Time.realtimeSinceStartup < until && grid.HasBoss && fight.Dot < dot)
                    yield return null;
                Assert.IsTrue(grid.HasBoss, "점이 꺼지기 전에 보스전이 끝났다(공격력 조정 필요).");
                Assert.AreEqual(dot, fight.Dot);
                yield return null;
                yield return null;
                Assert.IsTrue(fight.Helping(Field<float>(prototype, "bossTime")));
                StringAssert.Contains("친구가 도와요", Note());
                Assert.IsTrue(GameObject.Find("Friend").GetComponent<SpriteRenderer>().enabled);
                AssertViewsMatch(prototype, "점이 꺼진 뒤");
                while (Time.realtimeSinceStartup < until && grid.HasBoss && fight.Helping(Field<float>(prototype, "bossTime")))
                    yield return null;
                yield return null;
                yield return null;
                if (grid.HasBoss)
                    StringAssert.Contains(dot == 1 ? "둘째 점 · 폭발" : "셋째 점 · 새벽", Note());
            }
        }

        [UnityTest]
        public IEnumerator ProximaBTowerLeadsTheRobotAround()
        {
            yield return Start(100, 20, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("새벽:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            var sides = new System.Collections.Generic.HashSet<int>();
            var robot = Field<Transform>(prototype, "robot");
            foreach (float at in new[] { 2.2f, 4.7f, 7.2f, 9.7f })
            {
                yield return WaitBossTime(prototype, at);
                Assert.IsTrue(grid.HasBoss, "보스가 먼저 끝났다(공격력 조정 필요).");
                int side = fight.DaySide(Field<float>(prototype, "bossTime"));
                sides.Add(side);
                Vector2 offset = (Vector2)robot.position - (Vector2)grid.BossCenter;
                Vector2 day = CleanupBoss.DaySides[side];
                Assert.Greater(Vector2.Dot(offset, day), 1.9f, $"{at}초: 낮인 쪽에 서 있어야 한다.");
                Assert.Less(Mathf.Abs(offset.x * day.y - offset.y * day.x), 1.05f, $"{at}초");
                Assert.AreEqual(1d, grid.BossDamageScale, 1e-9);
                Vector2 toRobot = robot.position - Camera.main.transform.position;
                Assert.Less(Mathf.Abs(toRobot.x), 2.6f, "로봇이 화면 안에 있다.");
            }
            Assert.AreEqual(4, sides.Count, "네 쪽을 모두 돈다.");
            Assert.IsTrue(GameObject.Find("Boss day").GetComponent<SpriteRenderer>().enabled);
        }

        [UnityTest]
        public IEnumerator ProximaReplierHeatsWithEveryFlare()
        {
            yield return Start(95, 12, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("폭발:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            var heat = GameObject.Find("Boss heat").GetComponent<SpriteRenderer>();
            Assert.IsFalse(heat.enabled);
            string Note() => GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text;
            yield return WaitBossTime(prototype, 8.1f);
            Assert.IsTrue(grid.HasBoss, "폭발 전에 보스가 끝났다(공격력 조정 필요).");
            Assert.AreEqual(1, fight.Heat);
            Assert.AreEqual(1.5d, grid.BossDamageScale, 1e-9);
            StringAssert.Contains("지금 약해요", Note());
            yield return WaitBossTime(prototype, 11.3f);
            Assert.IsTrue(grid.HasBoss, "폭발 전에 보스가 끝났다(공격력 조정 필요).");
            Assert.AreEqual(0.9d, grid.BossDamageScale, 1e-9);
            StringAssert.Contains("열 1단계", Note());
            Assert.IsTrue(heat.enabled);
            Assert.AreEqual(0.2f, heat.color.a, 0.02f);
        }

        [UnityTest]
        public IEnumerator RogueLighthouseDarkensUntilLampsBreak()
        {
            yield return Start(90, 6, 4f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.1f);
            StringAssert.StartsWith("어둠:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && !fight.Dark)
                yield return null;
            Assert.IsTrue(fight.Dark, "어두워지지 않았다(공격력 조정 필요).");
            yield return null;
            StringAssert.Contains("등불", GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
            while (Time.realtimeSinceStartup < until && fight.Dark && grid.HasBoss)
            {
                Assert.Less(grid.BossDamageScale, 1d, "어두운데 피해가 그대로다.");
                yield return null;
            }
            Assert.IsTrue(grid.HasBoss, "등불을 부수기 전에 보스가 끝났다(공격력 조정 필요).");
            Assert.IsFalse(fight.Dark, "등불을 부수지 못했다.");
            yield return null;
            Assert.AreEqual(1d, grid.BossDamageScale, 1e-9);
            StringAssert.DoesNotContain("등불", GameObject.Find("Boss bar").GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
        }

        [UnityTest]
        public IEnumerator ArrokothTwinRevivesWhenTheOtherSurvives()
        {
            yield return Start(75, 4, 5f);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            Assert.IsTrue(Field<CleanupBossView>(prototype, "bossView"), "덩어리 화면이 없다.");
            Assert.IsTrue(Field<CleanupBossView>(prototype, "twinView"), "두 번째 덩어리 화면이 없다.");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("쌍둥이:", hud.ExplainText);
            var grid = Field<CleanupGrid>(prototype, "grid");
            float until = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < until && grid.HasBoss && grid.DownPart == null)
                yield return null;
            Assert.IsNotNull(grid.DownPart, "하나도 부수지 못했다(공격력 조정 필요).");
            yield return null;
            Assert.IsTrue(Field<CleanupBossView>(prototype, "bossView"), "남은 덩어리 화면이 사라졌다.");
            Assert.IsFalse(Field<CleanupBossView>(prototype, "twinView"), "부서진 덩어리 화면이 남았다.");
            float broken = Field<float>(prototype, "bossTime");
            while (Time.realtimeSinceStartup < until && grid.HasBoss && grid.DownPart != null)
                yield return null;
            Assert.IsNull(grid.DownPart, "되살아나지 않았다.");
            Assert.IsTrue(grid.HasBoss, "되살아나기 전에 끝났다(공격력 조정 필요).");
            Assert.AreEqual(CleanupBoss.TwinWindow, Field<float>(prototype, "bossTime") - broken, 1.2f);
            yield return null;
            Assert.IsTrue(Field<CleanupBossView>(prototype, "twinView"), "되살아난 덩어리 화면이 없다.");
            AssertViewsMatch(prototype, "쌍둥이 부활");
            AssertPatternFits(prototype, Field<CleanupBossView>(prototype, "bossView").PatternBounds,
                Field<CleanupBossView>(prototype, "twinView").PatternBounds);
            until = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < until && Field<bool>(prototype, "bossEngaged"))
                yield return null;
            Assert.IsFalse(Field<CleanupBossView>(prototype, "twinView"), "끝난 뒤 덩어리 화면이 남았다.");
        }

        [UnityTest]
        public IEnumerator SaturnObservatoryChargesItsCore()
        {
            yield return Start(55, 8);
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = Field<CleanupHud>(prototype, "hud");
            yield return WaitBossTime(prototype, 0.01f);
            StringAssert.StartsWith("충전 공격:", hud.ExplainText);
            StringAssert.Contains("반사막:", hud.ExplainText, "조합 보스는 두 패턴을 함께 설명한다.");
            yield return WaitBossTime(prototype, CleanupBoss.ChargeFirst + 0.1f);
            var grid = Field<CleanupGrid>(prototype, "grid");
            Assert.IsTrue(grid.HasBoss, "보스가 너무 빨리 쓰러졌다(공격력 조정 필요).");
            var fight = Field<CleanupBossFight>(prototype, "bossFight");
            Assert.IsTrue(fight.Charging || fight.ChargeBroken(Field<float>(prototype, "bossTime")), "8초에 충전이 시작되지 않았다.");
            yield return WaitBossTime(prototype, CleanupBoss.ChargeFirst + CleanupBoss.ChargeDuration + 0.2f);
            Assert.IsFalse(fight.Charging, "3초가 지나도 충전이 끝나지 않았다.");
            AssertViewsMatch(prototype, "충전 끝");
        }
    }
}
