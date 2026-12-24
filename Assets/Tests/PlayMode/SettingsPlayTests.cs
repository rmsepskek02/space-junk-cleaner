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
    /// <summary>설정 창(12-15). Main 씬에서 설정 버튼으로 창을 열고, 말풍선 다시 보기와 저장 초기화(게스트)를 실제로 눌러 본다.</summary>
    internal sealed class SettingsPlayTests
    {
        private SaveSandbox sandbox;
        private float sfxVolume;

        [SetUp]
        public void MoveSaveAside()
        {
            sandbox = SaveSandbox.Enter();
            sfxVolume = CleanupSettings.Current.SfxVolume;
        }

        [TearDown]
        public void RestoreSave()
        {
            CleanupSettings.Current.SetSfxVolume(sfxVolume);
            sandbox.Exit();
        }

        private static void Click(string name)
        {
            GameObject target = GameObject.Find(name);
            Assert.IsNotNull(target, $"{name} 버튼이 없다.");
            Button button = target.GetComponent<Button>();
            Assert.IsTrue(button.interactable, $"{name} 버튼이 눌리지 않는다.");
            button.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator SettingsWindowReplaysHintsAndResetsGuestProgress()
        {
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261214, autoDraw = true, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            data.hintsSeen = 7;
            // 저장 시각을 조금 뒤로 둔다. 장면을 읽는 동안 흐른 시간만큼 오프라인 정산이 돌면 복귀 요약이 떠
            // 저장 초기화가 거절되기 때문이다(느린 전체 실행에서 간헐 실패).
            data.savedAtUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 60_000;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));

            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);
            Assert.IsNull(GameObject.Find("Account button"), "계정 버튼은 설정 버튼으로 바뀌었다.");

            Click("Settings button");
            Assert.IsTrue(hud.IsSettingsOpen);
            Assert.IsFalse(hud.CanShowHint, "설정 창이 열려 있으면 말풍선을 띄우지 않는다.");
            Assert.IsNotNull(GameObject.Find("효과음 slider"));
            Assert.IsNotNull(GameObject.Find("배경음 slider"));
            // 문의 줄은 메일 주소가 길어도 한 줄로 버튼 안에 들어가고, 폰트에 없는 글자가 없어야 한다.
            GameObject contact = GameObject.Find($"문의 {CleanupLinks.ContactEmail} button");
            Assert.IsNotNull(contact, "문의 줄이 없다.");
            var contactLabel = contact.GetComponentInChildren<TextMeshProUGUI>();
            Canvas.ForceUpdateCanvases();
            Assert.LessOrEqual(contactLabel.GetPreferredValues(contactLabel.text, float.PositiveInfinity, 32f).x,
                ((RectTransform)contact.transform).rect.width, "문의 줄 글자가 버튼보다 길다.");
            Assert.IsTrue(contactLabel.font.HasCharacters(contactLabel.text, out uint[] _, true, false), "폰트에 없는 글자가 있다.");

            // 슬라이더 → 설정 값.
            GameObject.Find("효과음 slider").GetComponent<Slider>().value = 0.25f;
            Assert.AreEqual(0.25f, CleanupSettings.Current.SfxVolume, 1e-4);

            Click("말풍선 안내 다시 보기 button");
            yield return null;
            Assert.IsFalse(hud.IsSettingsOpen, "다시 보기를 누르면 창이 닫힌다.");
            Assert.AreEqual(0, CleanupSave.Capture(prototype.QaRun, grid, new List<Vector2Int>(), Vector2Int.zero, 0).hintsSeen);

            // 게스트 저장 초기화: 진행을 옮긴 뒤 초기화하면 1-1로 돌아간다.
            prototype.QaJump(21);
            yield return null;
            Assert.AreEqual(21, prototype.QaRun.Stage);
            Click("Settings button");
            Click("저장 초기화 button");
            Click("Reset accept");
            Assert.IsFalse(GameObject.Find("Reset accept").GetComponent<Button>().interactable, "두 번째 확인은 3초 동안 눌리지 않는다.");
            yield return new WaitForSecondsRealtime(3.2f);
            Click("Reset accept");
            float until = Time.realtimeSinceStartup + 5f;
            while (prototype.QaRun.Stage != 1 && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.AreEqual(1, prototype.QaRun.Stage, "초기화 뒤 1-1 새 진행이어야 한다.");
            Assert.AreEqual(1, prototype.QaRun.BestStage);
            Assert.AreEqual(1, prototype.QaRun.ResetCount, "초기화 표시(횟수)가 새 진행에 남아야 한다.");
        }
    }
}
