using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>무기·외형 프리셋 버튼(12-15): 칸 수만큼 보이고, 두 번 눌러 저장, 눌러 적용, 보스용 지정.</summary>
    internal sealed class PresetPlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        private static GameObject Find(string name)
        {
            foreach (RectTransform rect in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rect.name == name)
                    return rect.gameObject;
            return null;
        }

        private static void Click(string name)
        {
            GameObject target = Find(name);
            Assert.IsNotNull(target, name);
            Assert.IsTrue(target.activeInHierarchy, $"{name}이 보인다.");
            Button button = target.GetComponent<Button>();
            Assert.IsTrue(button.interactable, $"{name}을 누를 수 있다.");
            button.onClick.Invoke();
        }

        private static Rect World(GameObject target)
        {
            var corners = new Vector3[4];
            ((RectTransform)target.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [UnityTest]
        public IEnumerator PresetButtonsSaveApplyAndMarkBoss()
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261214, autoDraw = true, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, 3);
            data.ownedWeapons = (1 << (int)CleanupWeapon.Pulse) | (1 << (int)CleanupWeapon.Focused) | (1 << (int)CleanupWeapon.Chain);
            data.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused };
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));

            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            CleanupRun run = prototype.QaRun;
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);
            typeof(CleanupHud).GetMethod("ShowTab", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(hud, new object[] { System.Enum.Parse(typeof(CleanupHud).GetNestedType("Tab", BindingFlags.NonPublic), "Weapon") });
            yield return null;

            // 기본 2칸과 [+]만 보인다.
            Assert.IsTrue(Find("Weapon preset 1").activeInHierarchy);
            Assert.IsTrue(Find("Weapon preset 2").activeInHierarchy);
            Assert.IsFalse(Find("Weapon preset 3").activeInHierarchy);
            Assert.IsTrue(Find("Weapon preset plus").activeInHierarchy);
            // 프리셋 줄은 장착 칸과 겹치지 않는다.
            Rect band = World(Find("Weapon preset 1"));
            Rect slot = World(Find("Slot 1"));
            Assert.Greater(band.yMin, slot.yMax - 0.01f, "프리셋 버튼은 장착 칸 위에 있다.");

            // [저장]은 두 번 눌러야 저장된다.
            Click("Weapon preset save");
            Assert.IsFalse(run.Presets.HasWeaponPreset(0));
            Assert.AreEqual("저장 확인", Find("Weapon preset save").GetComponentInChildren<TextMeshProUGUI>().text);
            Click("Weapon preset save");
            Assert.IsTrue(run.Presets.HasWeaponPreset(0));

            // 장착을 바꾼 뒤 1번을 누르면 저장한 장착으로 돌아온다.
            Assert.IsTrue(run.Presets.SaveWeapons(1, new[] { CleanupWeapon.Chain, CleanupWeapon.Laser }));
            Assert.IsTrue(run.ApplyWeaponPreset(1));
            Click("Weapon preset 1");
            CollectionAssert.AreEqual(new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused }, run.Loadout);

            // [보스용]으로 고른 칸을 보스용으로 정하고 번호 칸에 "보스"가 보인다.
            Click("Weapon preset 2");
            Click("Weapon preset boss");
            Assert.AreEqual(1, run.Presets.BossPreset);
            StringAssert.Contains("보스", Find("Weapon preset 2").GetComponentInChildren<TextMeshProUGUI>().text);

            // 외형 탭: 미리보기 틀 안에 2칸과 [저장]. 두 번 눌러 저장한다.
            hud.OpenWardrobeTab();
            yield return null;
            GameObject frame = Find("Wardrobe preview frame");
            Rect frameRect = World(frame);
            foreach (string name in new[] { "Cosmetic preset 1", "Cosmetic preset 2", "Cosmetic preset plus", "Cosmetic preset save" })
            {
                Assert.IsTrue(Find(name).activeInHierarchy, name);
                Rect rect = World(Find(name));
                Assert.GreaterOrEqual(rect.xMin, frameRect.xMin - 0.01f, name);
                Assert.LessOrEqual(rect.xMax, frameRect.xMax + 0.01f, name);
            }
            Click("Cosmetic preset save");
            Click("Cosmetic preset save");
            Assert.IsTrue(run.Presets.HasCosmeticPreset(0));
            Click("Cosmetic preset 1");
            yield return null;
        }
    }
}
