using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>오프라인 보상 알림의 화면 흐름(12-24). 나가면 예약, 돌아오면 취소, 첫 보상 뒤 권한 요청, 설정 스위치.</summary>
    internal sealed class OfflineNoticePlayTests
    {
        private sealed class FakeDevice : INoticeDevice
        {
            public DateTime? Scheduled;
            public int Asked, Opened;
            public Action Answered;
            public bool Allowed { get; set; }
            public bool CanAsk { get; set; } = true;
            public bool NeverAsked => Asked == 0 && !Allowed;
            public void Ask(Action answered) { Asked++; Answered = answered; }
            public void OpenSettings() => Opened++;
            public void Schedule(DateTime localTime, string title, string text) => Scheduled = localTime;
            public void Cancel() => Scheduled = null;
        }

        private static readonly string[] Keys = { "notice.offline-due", "notice.offline-shown" };
        private SaveSandbox sandbox;
        private INoticeDevice before;
        private FakeDevice device;
        private bool wasOn;
        private int[] kept;

        [SetUp]
        public void SetUp()
        {
            sandbox = SaveSandbox.Enter();
            before = NoticeDevice.Current;
            NoticeDevice.Current = device = new FakeDevice();
            wasOn = CleanupSettings.Current.Notifications;
            CleanupSettings.Current.SetNotifications(true);
            kept = Array.ConvertAll(Keys, key => PlayerPrefs.GetInt(key, 0));
            foreach (string key in Keys)
                PlayerPrefs.DeleteKey(key);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < Keys.Length; i++)
                PlayerPrefs.SetInt(Keys[i], kept[i]);
            CleanupSettings.Current.SetNotifications(wasOn);
            NoticeDevice.Current = before;
            sandbox.Exit();
        }

        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, args);

        private static void Click(string name) => GameObject.Find(name).GetComponent<Button>().onClick.Invoke();

        [UnityTest]
        public IEnumerator NoticeFollowsLeavingRewardAndSwitch()
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261224, autoDraw = true, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell, now);
            data.savedAtUtcMs = now + 60_000;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);

            // 권한이 없으면 예약하지 않는다.
            Call(prototype, "OnApplicationPause", true);
            Assert.IsNull(device.Scheduled);
            Call(prototype, "OnApplicationPause", false);
            Assert.AreEqual(0, device.Asked, "보상을 받기 전에는 권한을 묻지 않는다.");

            // 첫 오프라인 보상을 받으면 한 번 묻는다.
            prototype.QaRewind(1d);
            float until = Time.realtimeSinceStartup + 20f;
            while (!hud.IsReturnSummaryOpen && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.IsTrue(hud.IsReturnSummaryOpen, "복귀 요약이 열리지 않았다.");
            Assert.AreEqual(0, device.Asked);
            Click("Continue");
            until = Time.realtimeSinceStartup + 5f;
            while (device.Asked == 0 && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.AreEqual(1, device.Asked, "보상을 받은 뒤 권한을 묻는다.");

            // 권한 창 때문에 잠깐 멈춘 동안은 정산하지 않는다.
            Call(prototype, "OnApplicationPause", true);
            yield return new WaitForSecondsRealtime(1.5f);
            Call(prototype, "OnApplicationPause", false);
            yield return null;
            Assert.IsFalse(hud.IsReturnSummaryOpen, "권한 창에서 돌아왔는데 복귀 요약이 또 열렸다.");

            // 거절했으면 스위치가 꺼짐으로 보이고, 누르면 다시 묻거나 기기 설정을 연다.
            Click("Settings button");
            string Label() => GameObject.Find("오프라인 보상 알림 switch").GetComponentInChildren<TextMeshProUGUI>().text;
            Assert.AreEqual("꺼짐", Label());
            device.CanAsk = false;
            Click("오프라인 보상 알림 switch");
            Assert.AreEqual(1, device.Opened);
            device.CanAsk = true;
            Click("오프라인 보상 알림 switch");
            Assert.AreEqual(2, device.Asked);
            device.Allowed = true;
            device.Answered();
            Assert.AreEqual("켜짐", Label());

            // 나가면 예약하고 돌아오면 지운다. 스위치를 끄면 예약하지 않는다.
            Call(prototype, "OnApplicationPause", true);
            Assert.IsNotNull(device.Scheduled);
            Assert.Greater(device.Scheduled.Value, DateTime.Now.AddHours(7.9d));
            Call(prototype, "OnApplicationPause", false);
            Assert.IsNull(device.Scheduled);
            Click("오프라인 보상 알림 switch");
            Assert.AreEqual("꺼짐", Label());
            Call(prototype, "OnApplicationPause", true);
            Assert.IsNull(device.Scheduled);
            Call(prototype, "OnApplicationPause", false);
        }
    }
}
