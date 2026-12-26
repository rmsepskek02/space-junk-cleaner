using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>오른쪽 버튼 배치, 창에 가려지는 버튼, 뒤로 가기(12-26 초반 점검).</summary>
    internal sealed class HudWindowPlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        private static RectTransform Find(string name) =>
            Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(rect => rect.name == name);

        private static Rect Box(string name)
        {
            var corners = new Vector3[4];
            Find(name).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>그 버튼 가운데를 눌렀을 때 실제로 눌리는 버튼 이름.</summary>
        private static string Hit(string name)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Box(name).center }, hits);
            Button button = hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Button>() : null;
            return button ? button.name : "";
        }

        [UnityTest]
        public IEnumerator RailButtonsDoNotOverlapAndBackClosesTopWindow()
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261226 };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, 6);
            // 장면을 읽는 동안 오프라인 정산이 돌지 않게 저장 시각을 조금 뒤로 둔다.
            data.savedAtUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 60_000;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);
            hud.HideHint();
            Canvas.ForceUpdateCanvases();

            Rect mission = Box("Mission button"), settings = Box("Settings button"), shop = Box("Shop button");
            Assert.GreaterOrEqual(mission.yMin, settings.yMax, "설정은 임무 아래에 있다.");
            Assert.GreaterOrEqual(settings.yMin, shop.yMax, "상점은 설정 아래에 있고 겹치지 않는다.");

            // 첫 보스를 이겼으면 보스 도전 버튼이 상점 아래에 생기고 부스터 표시는 그 아래로 내려간다.
            Rect challenge = Box("Challenge button");
            Assert.IsTrue(Find("Challenge button").gameObject.activeInHierarchy);
            Assert.GreaterOrEqual(shop.yMin, challenge.yMax, "보스 도전은 상점 아래에 있고 겹치지 않는다.");
            Assert.GreaterOrEqual(challenge.yMin, Box("Booster tag").yMax, "부스터 표시는 보스 도전 아래에 있다.");

            Assert.IsFalse(hud.CloseTopWindow(), "열린 창이 없으면 아무 일도 없다.");

            // 귀환 확인 창이 열리면 뒤의 버튼은 가려진다.
            GameObject confirm = Find("Return confirm overlay").gameObject;
            confirm.SetActive(true);
            int cover = confirm.transform.GetSiblingIndex();
            foreach (string name in new[] { "Mission button", "Settings button", "Shop button", "Challenge button" })
            {
                Assert.Less(Find(name).GetSiblingIndex(), cover, $"{name}은 귀환 창보다 뒤에 있다.");
                Assert.AreNotEqual(name, Hit(name));
                Assert.Less(Find(name).GetSiblingIndex(), Find("Offline summary overlay").GetSiblingIndex());
            }

            // 설정 → 초기화 확인을 열고 하나씩 닫는다.
            hud.OpenSettings();
            GameObject.Find("저장 초기화 button").GetComponent<Button>().onClick.Invoke();
            GameObject reset = Find("Reset confirm overlay").gameObject;
            Assert.IsTrue(reset.activeSelf);
            Assert.IsTrue(hud.CloseTopWindow());
            Assert.IsFalse(reset.activeSelf);
            Assert.IsTrue(hud.IsSettingsOpen, "한 번에 창 하나만 닫는다.");
            Assert.IsTrue(hud.CloseTopWindow());
            Assert.IsFalse(hud.IsSettingsOpen);
            Assert.IsTrue(hud.IsReturnConfirmOpen);
            Assert.IsTrue(hud.CloseTopWindow());
            Assert.IsFalse(hud.IsReturnConfirmOpen);

            hud.OpenShop();
            Assert.IsTrue(hud.CloseTopWindow());
            Assert.IsFalse(hud.IsShopOpen);

            hud.OpenChallenge();
            Assert.IsTrue(hud.IsWindowOpen);
            Assert.IsTrue(hud.CloseTopWindow());
            Assert.IsFalse(hud.IsChallengeOpen);

            // 복귀 요약은 뒤로 가기로 닫지 않는다.
            GameObject summary = Find("Offline summary overlay").gameObject;
            summary.SetActive(true);
            Assert.IsFalse(hud.CloseTopWindow());
            Assert.IsTrue(summary.activeSelf);
            summary.SetActive(false);
            Assert.IsFalse(hud.IsWindowOpen);
        }
    }
}
