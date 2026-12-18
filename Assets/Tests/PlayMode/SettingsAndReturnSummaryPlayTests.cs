using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceJunkCleaner.Tests
{
    internal sealed class SettingsAndReturnSummaryPlayTests
    {
        private GameObject root;
        private CleanupHud hud;

        [SetUp]
        public void BuildHud()
        {
            root = new GameObject("Test HUD root");
            hud = new CleanupHud(root.transform, null, null, null, null, null, null, null, null, null, null);
        }

        [TearDown]
        public void DestroyHud() => Object.DestroyImmediate(root);

        [Test]
        public void WindowInputStaysInsideAndBackdropClosesSettings()
        {
            hud.OpenSettings();
            Canvas.ForceUpdateCanvases();
            var slider = GameObject.Find("효과음 slider").GetComponent<Slider>();
            GameObject window = GameObject.Find("Settings window");
            GameObject viewport = GameObject.Find("Settings viewport");
            GameObject backdrop = GameObject.Find("Settings backdrop");
            float original = CleanupSettings.Current.SfxVolume;
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            try
            {
                slider.SetValueWithoutNotify(0.75f);
                RectTransform track = (RectTransform)slider.handleRect.parent;
                var corners = new Vector3[4];
                track.GetWorldCorners(corners);
                pointer.position = RectTransformUtility.WorldToScreenPoint(null, Vector3.Lerp(corners[0], corners[2], 0.25f));
                ExecuteEvents.Execute(slider.gameObject, pointer, ExecuteEvents.dragHandler);
                Assert.Less(slider.value, 0.5f);
                ExecuteEvents.ExecuteHierarchy(slider.handleRect.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                ExecuteEvents.ExecuteHierarchy(viewport, pointer, ExecuteEvents.pointerClickHandler);
                Assert.IsTrue(hud.IsSettingsOpen);
                Assert.AreEqual(window.transform.parent, backdrop.transform.parent);
                ExecuteEvents.ExecuteHierarchy(backdrop, pointer, ExecuteEvents.pointerClickHandler);
                Assert.IsFalse(hud.IsSettingsOpen);

                hud.OpenSettings();
                ExecuteEvents.ExecuteHierarchy(GameObject.Find("Close settings"), pointer, ExecuteEvents.pointerClickHandler);
                Assert.IsFalse(hud.IsSettingsOpen);
            }
            finally
            {
                CleanupSettings.Current.SetSfxVolume(original);
            }
        }

        [TestCase(false, false, 0, "")]
        [TestCase(false, true, 1, "보스 격파 1")]
        [TestCase(true, false, 0, "반복 청소 중 · 공격력을 강화해요")]
        [TestCase(true, true, 1, "보스 격파 1   |   반복 청소 중 · 귀환해 영구 연구를 해요")]
        public void SummaryUsesFinalProgressAndAvailableAction(bool farming, bool canReturn, int kills, string expected)
        {
            var result = new CleanupOffline.Result { BossFails = 12, BossKills = kills };
            hud.ShowReturnSummary(result, 0d, null, null, "1-5", "1-5", false, 0, farming, canReturn);
            Assert.AreEqual(expected, GameObject.Find("Offline boss summary").GetComponent<TextMeshProUGUI>().text);
        }
    }
}
