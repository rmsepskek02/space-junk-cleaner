using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>임무 창 출석 탭(12-26).</summary>
    internal sealed class AttendancePlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        [UnityTest]
        public IEnumerator OpensOnAttendanceAndClaimsOnce()
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261226 };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, 3);
            data.dailyDay = 1;
            data.attendanceClaimed = 6;
            data.attendanceDay = 1;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));
            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);
            CleanupRun run = prototype.QaRun;
            Assert.IsTrue(run.Daily.AttendanceReady);
            Assert.Greater(hud.MissionBadgeCount, 0, "배지에 센다.");

            typeof(CleanupHud).GetMethod("OpenMissions", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, null);
            yield return null;
            Assert.AreEqual(MissionTab.Attendance, hud.CurrentMissionTab, "받을 출석이 있으면 출석 탭이 열린다.");
            Transform list = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Single(rect => rect.name == "Attendance list");
            foreach (TextMeshProUGUI label in list.parent.parent.GetComponentsInChildren<TextMeshProUGUI>())
            {
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, $"글자가 넘친다: {label.text}");
            }
            Button claim = list.GetComponentsInChildren<Button>().Single(button => button.name == "Claim attendance");
            int cells = run.Wallet.Cells, fragments = run.Wallet.Fragments;
            claim.onClick.Invoke();
            claim.onClick.Invoke();
            // 받은 보상 글은 칸 글자와 겹치지 않는다(S22에서 겹쳐 보였다).
            var reward = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Single(rect => rect.name == "Mission reward float");
            var day = (RectTransform)list.Find("Attendance day 1");
            var corners = new Vector3[4];
            reward.GetWorldCorners(corners);
            float rewardBottom = corners[0].y;
            day.GetWorldCorners(corners);
            Assert.GreaterOrEqual(rewardBottom, corners[1].y);
            yield return null;
            Assert.AreEqual(cells + 10, run.Wallet.Cells, "두 번 눌러도 한 번만 받는다.");
            Assert.AreEqual(fragments + 20, run.Wallet.Fragments);
            Assert.AreEqual(7, run.Daily.AttendanceClaimed);
            Assert.IsFalse(claim.interactable);
            Assert.IsFalse(hud.CanClaimAllMissions);

            // 다른 탭으로 갔다 와도 그대로다.
            hud.SelectMissionTab(MissionTab.Daily);
            yield return null;
            Assert.IsFalse(list.gameObject.activeInHierarchy);
        }
    }
}
