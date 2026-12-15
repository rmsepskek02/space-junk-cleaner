using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>지갑·재화 아이콘(12-15)과 큰 값에서 위쪽 HUD가 겹치지 않는지(AND-T14).</summary>
    internal sealed class WalletIconPlayTests
    {
        private SaveSandbox sandbox;

        [SetUp]
        public void MoveSaveAside() => sandbox = SaveSandbox.Enter();

        [TearDown]
        public void RestoreSave() => sandbox.Exit();

        [UnityTest]
        public IEnumerator HudShowsCellsAndStageTextStaysClearOfCurrencies()
        {
            const int stageIndex = 236; // 해왕성 뒤 순찰. "순찰 N · 행성 · N바퀴"로 위쪽 글자가 가장 길다.
            var seed = new CleanupSaveData { version = CleanupSave.Version, stage = 1, drawSeed = 20261214, autoDraw = true, autoMerge = true };
            CleanupGrid grid = CleanupStage.Build(1, 0);
            var seedRun = new CleanupRun(seed, grid.Remaining);
            CleanupSaveData data = CleanupSave.Capture(seedRun, grid, new List<Vector2Int>(), seedRun.Info.StartCell,
                System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            CleanupQa.JumpTo(data, stageIndex);
            data.scrapValue = 1.2e36;
            data.parts = 99_999;
            data.energyCells = 12_345;
            Assert.IsTrue(new CleanupSaveSlots(Application.persistentDataPath).OpenActive().Write(data));

            SceneManager.LoadScene("Assets/Scenes/Main.unity");
            yield return null;
            typeof(CleanupPrototype).GetMethod("InitializeMainScene", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return null;
            yield return null;
            var prototype = Object.FindFirstObjectByType<CleanupPrototype>();
            Assert.AreEqual(stageIndex, prototype.QaRun.Stage);

            var cells = GameObject.Find("Cells HUD").GetComponent<TextMeshProUGUI>();
            Assert.AreEqual("12.3K", cells.text);
            var hud = (CleanupHud)typeof(CleanupPrototype).GetField("hud", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(prototype);
            var stage = (TextMeshProUGUI)typeof(CleanupHud).GetField("stage", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
            var cellsIcon = (RectTransform)typeof(CleanupHud).GetField("cellsIcon", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
            var scrap = (TextMeshProUGUI)typeof(CleanupHud).GetField("scrap", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
            Assert.LessOrEqual(scrap.text.Length, 7, scrap.text);
            Assert.IsNotNull(cellsIcon, "셀 아이콘이 있다.");

            stage.ForceMeshUpdate();
            Assert.Greater(stage.textInfo.characterCount, 0);
            TMP_CharacterInfo last = stage.textInfo.characterInfo[stage.textInfo.characterCount - 1];
            float stageRight = stage.rectTransform.TransformPoint(new Vector3(last.topRight.x, 0f, 0f)).x;
            var corners = new Vector3[4];
            cellsIcon.GetWorldCorners(corners);
            Assert.Less(stageRight, corners[0].x, "스테이지 글자가 셀 아이콘을 덮지 않는다.");

            // 셀이 바뀌면 다음 프레임에 위쪽 숫자가 바뀐다.
            prototype.QaRun.Wallet.AddCells(1_000_000 - 12_345);
            yield return null;
            Assert.AreEqual("1M", cells.text);

            // 글자 안의 아이콘 태그가 스프라이트로 그려진다(셀, 조각, 12-15부터 고철·칩·부품).
            Assert.IsNotNull(UiIcons.Asset);
            var probeCanvas = new GameObject("Icon probe canvas", typeof(Canvas));
            var probe = new GameObject("Icon probe", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            probe.transform.SetParent(probeCanvas.transform, false);
            probe.font = UiFonts.Bold;
            probe.spriteAsset = UiIcons.Asset;
            probe.text = $"{UiIcons.Cells(5)} {UiIcons.Fragments(7)} {UiIcons.Scraps(1200)} {UiIcons.RunChips(3, true)} {UiIcons.Parts(9)}";
            probe.ForceMeshUpdate();
            var sprites = new List<string>();
            for (int i = 0; i < probe.textInfo.characterCount; i++)
                if (probe.textInfo.characterInfo[i].elementType == TMP_TextElementType.Sprite)
                    sprites.Add(((TMP_SpriteCharacter)probe.textInfo.characterInfo[i].textElement).name);
            var dbg = new System.Text.StringBuilder();
            dbg.Append($"text={probe.text} count={probe.textInfo.characterCount} table={UiIcons.Asset.spriteCharacterTable.Count} glyphs={UiIcons.Asset.spriteGlyphTable.Count} idx={UiIcons.Asset.GetSpriteIndexFromName("cell")} fb={UiIcons.Asset.fallbackSpriteAssets?.Count} mat={UiIcons.Asset.material} tex={UiIcons.Asset.spriteSheet} ;");
            for (int i = 0; i < probe.textInfo.characterCount; i++)
                dbg.Append($"[{probe.textInfo.characterInfo[i].elementType}:{probe.textInfo.characterInfo[i].character}]");
            CollectionAssert.AreEqual(new[] { "cell", "fragment", "scrap", "chip", "parts" }, sprites, dbg.ToString());
        }
    }
}
