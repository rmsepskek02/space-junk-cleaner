using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 마지막 여행 챕터 보스를 처음 넘으면 여행 지도가 한 번 열리고 "순찰 시작"으로 닫힌 뒤 태양계 순찰 1(달)이 이어진다.
    /// 오프라인 정산으로 넘었으면 복귀 요약을 닫은 뒤에 열린다. 순찰 첫 바퀴의 해왕성을 넘으면 "태양계 순찰 2바퀴" 배너가 뜬다.
    /// </summary>
    internal sealed class TravelMapPlayTests
    {
        private const BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            sandbox.Exit();
        }

        private static CleanupSaveData StrongSave(int stage, long savedAt)
        {
            // 공격력 레벨은 int라 13-5 체력의 3배를 담지 못한다. 넘는 만큼은 영구 공격력 연구(1.25배씩)로 채운다.
            double damage = new StageInfo(stage).HealthMultiplier * 3d;
            int power = 0;
            while (damage / System.Math.Pow(1.25d, power) > 1e9d)
                power++;
            int attack = (int)System.Math.Round(damage / System.Math.Pow(1.25d, power));
            var research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.Power] = power;
            var data = new CleanupSaveData
            {
                version = CleanupSave.Version, layoutVersion = CleanupChapter.LatestLayout(CleanupStage.ChapterOf(stage)),
                StageIndex = stage, BestIndex = stage, RunClearedIndex = stage - 1, drawSeed = 7, autoDraw = true, autoMerge = true,
                removed = new Vector2Int[0], upgrades = new[] { attack, 20, 30, 5 }, research = research,
                savedAtUtcMs = savedAt,
                auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser },
                weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount],
            };
            data.cell = new StageInfo(stage).StartCell;
            return data;
        }

        private static void Start(CleanupSaveData data)
        {
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data), "저장을 쓰지 못했다.");
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
        }

        private static IEnumerator Boot(System.Action<CleanupPrototype, CleanupHud> found)
        {
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            Assert.IsNotNull(prototype);
            found(prototype, (CleanupHud)typeof(CleanupPrototype).GetField("hud", Instance).GetValue(prototype));
        }

        private static CleanupRun Run(CleanupPrototype prototype) => (CleanupRun)typeof(CleanupPrototype).GetField("run", Instance).GetValue(prototype);

        private static string Text(CleanupHud hud) =>
            ((TMPro.TextMeshProUGUI)typeof(CleanupHud).GetField("stripLabel", Instance).GetValue(hud)).text;

        private static void Press(string name)
        {
            GameObject button = GameObject.Find(name);
            Assert.IsNotNull(button, $"{name} 버튼이 없다.");
            button.GetComponent<Button>().onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator OnlineFinalBossClearOpensMapOnce()
        {
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            // 시작하는 동안 흐른 시간으로 오프라인 정산과 복귀 요약이 생기지 않게 저장 시각을 조금 뒤로 둔다.
            Start(StrongSave(CleanupJourney.FinalStage, now + 60_000L));
            CleanupPrototype prototype = null;
            CleanupHud hud = null;
            yield return Boot((p, h) => (prototype, hud) = (p, h));

            Time.timeScale = 4f;
            float deadline = Time.realtimeSinceStartup + 120f;
            bool neighborsSeen = false;
            while (!hud.IsTravelMapOpen && Time.realtimeSinceStartup < deadline)
            {
                neighborsSeen |= GameObject.Find("Neighbor 7") && Text(hud) == CleanupJourney.Letter(CleanupJourney.FinalChapter);
                Assert.IsFalse(hud.IsReturnSummaryOpen, "오프라인 정산이 돌았다(저장 시각 설정 확인).");
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(CleanupJourney.FinalStage + 1, Run(prototype).BestStage, "마지막 보스를 넘지 못했다.");
            Assert.IsTrue(hud.IsTravelMapOpen, "여행 지도가 열리지 않았다.");
            Assert.IsTrue(neighborsSeen, "새 주소의 이웃들을 만나지 못했다.");
            yield return null;
            Assert.IsNull(GameObject.Find("Neighbor 1"), "장면이 끝나면 돌아간다.");
            Assert.IsNotNull(GameObject.Find("새 주소에 도착했어요!"), "여정의 끝 안내가 없다.");
            Assert.IsNotNull(GameObject.Find("떠돌이 행성"));
            Assert.IsNull(GameObject.Find("해왕성"), "태양계 밖 쪽이 먼저 보인다.");
            Press("Solar tab");
            Assert.IsNull(GameObject.Find("떠돌이 행성"));
            Assert.IsNotNull(GameObject.Find("해왕성"));
            Assert.IsNotNull(GameObject.Find("명왕성"));
            Assert.IsNotNull(GameObject.Find("아로코트"));
            Assert.IsNotNull(GameObject.Find("태양권 경계"));
            Assert.IsNotNull(GameObject.Find("오르트 구름"));
            Assert.IsNotNull(GameObject.Find("지구 주변"));

            Press("Close travel map");
            yield return null;
            Assert.IsFalse(hud.IsTravelMapOpen, "순찰 시작으로 닫히지 않았다.");
            Assert.AreEqual("순찰 1", Run(prototype).Info.Name);
            Assert.AreEqual("달", Run(prototype).Info.ChapterName);
            for (int i = 0; i < 120; i++)
                yield return null;
            Assert.IsFalse(hud.IsTravelMapOpen, "닫은 뒤 다시 열렸다.");
        }

        [UnityTest]
        public IEnumerator SailOpensOnceOnFirstArrival()
        {
            int first = CleanupJourney.LastSolarChapter * CleanupStage.StagesPerChapter;
            Start(StrongSave(first, System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 60_000L));
            CleanupPrototype prototype = null;
            CleanupHud hud = null;
            yield return Boot((p, h) => (prototype, hud) = (p, h));
            Time.timeScale = 4f;
            float deadline = Time.realtimeSinceStartup + 60f;
            while (!GameObject.Find("Arrival") && Time.realtimeSinceStartup < deadline)
                yield return null;
            Time.timeScale = 1f;
            GameObject sail = GameObject.Find("Arrival");
            Assert.IsNotNull(sail, "돛이 펼쳐지지 않았다.");
            Assert.AreEqual(first + 1, Run(prototype).Stage);
            var view = sail.GetComponent<SpriteRenderer>();
            Assert.IsTrue(view.enabled);
            yield return new WaitForSeconds(1.5f);
            StringAssert.Contains("답장이 온 곳으로!", Text(hud), "도착 문구가 다른 알림에 밀렸다.");
            yield return new WaitForSeconds(1.8f);
            Assert.IsFalse(view.enabled, "돛이 접히지 않았다.");
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(view.enabled, "다시 펼쳐졌다.");
        }

        [UnityTest]
        public IEnumerator OfflineFinalBossClearOpensMapAfterSummary()
        {
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            Start(StrongSave(CleanupJourney.FinalStage, now - 3600L * 1000L));
            CleanupPrototype prototype = null;
            CleanupHud hud = null;
            yield return Boot((p, h) => (prototype, hud) = (p, h));

            float deadline = Time.realtimeSinceStartup + 120f;
            while (!hud.IsReturnSummaryOpen && Time.realtimeSinceStartup < deadline)
            {
                Assert.IsFalse(hud.IsTravelMapOpen, "복귀 요약보다 지도가 먼저 열렸다.");
                yield return null;
            }
            Assert.IsTrue(hud.IsReturnSummaryOpen, "복귀 요약이 열리지 않았다.");
            Assert.Greater(Run(prototype).BestStage, CleanupJourney.FinalStage, "오프라인에서 마지막 보스를 넘지 못했다.");
            for (int i = 0; i < 30; i++)
            {
                Assert.IsFalse(hud.IsTravelMapOpen, "복귀 요약이 열려 있는데 지도가 열렸다.");
                yield return null;
            }

            Assert.IsNull(GameObject.Find("Neighbor 1"), "복귀 요약보다 장면이 먼저 나왔다.");
            Press("Continue");
            deadline = Time.realtimeSinceStartup + 30f;
            bool neighborsSeen = false;
            while (!hud.IsTravelMapOpen && Time.realtimeSinceStartup < deadline)
            {
                neighborsSeen |= GameObject.Find("Neighbor 7") && Text(hud) == CleanupJourney.Letter(CleanupJourney.FinalChapter);
                yield return null;
            }
            Assert.IsTrue(neighborsSeen, "자리를 비운 사이 이겼어도 새 주소의 이웃들을 만난다.");
            Assert.IsTrue(hud.IsTravelMapOpen, "복귀 요약을 닫은 뒤 지도가 열리지 않았다.");
            Press("Close travel map");
            yield return null;
            Assert.IsFalse(hud.IsTravelMapOpen);
        }

        [UnityTest]
        public IEnumerator OnlinePatrolLapEndShowsLapBanner()
        {
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            int lapEnd = CleanupJourney.FinalStage + CleanupJourney.PatrolLapStages;
            Start(StrongSave(lapEnd, now + 60_000L));
            CleanupPrototype prototype = null;
            CleanupHud hud = null;
            yield return Boot((p, h) => (prototype, hud) = (p, h));
            var celebration = (CleanupCelebration)typeof(CleanupPrototype).GetField("celebration", Instance).GetValue(prototype);
            Assert.AreEqual("순찰 50", Run(prototype).Info.Name);

            Time.timeScale = 4f;
            string banner = CleanupPrototype.LapHeading(2);
            float deadline = Time.realtimeSinceStartup + 120f;
            while (!(celebration.IsShowing && celebration.Heading == banner) && Time.realtimeSinceStartup < deadline)
            {
                Assert.IsFalse(hud.IsTravelMapOpen, "여행 지도가 다시 열렸다.");
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(banner, celebration.Heading, "2바퀴 배너가 뜨지 않았다.");
            Assert.AreEqual(lapEnd + 1, Run(prototype).BestStage);
            Assert.AreEqual("순찰 51", Run(prototype).Info.Name);
            Assert.AreEqual("달", Run(prototype).Info.ChapterName);
        }
    }
}
