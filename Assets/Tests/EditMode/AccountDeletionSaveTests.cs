using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    internal sealed class AccountDeletionSaveTests
    {
        [Test]
        public void ConfirmedDeletionErasesOnlyTheTargetSlotAndBlocksAutomaticRestart()
        {
            string root = Path.Combine(Path.GetTempPath(), "sjc-delete-" + Guid.NewGuid().ToString("N"));
            string[] stringKeys =
            {
                "cleanup.save.active-google-player", "cleanup.save.deleting-player", "cleanup.save.deleting-profile"
            };
            string[] intKeys =
            {
                "cleanup.save.scoped", "cleanup.save.server-deleted", "cleanup.save.awaiting-new-game"
            };
            var strings = new string[stringKeys.Length];
            var ints = new int?[intKeys.Length];
            for (int i = 0; i < stringKeys.Length; i++)
            {
                strings[i] = PlayerPrefs.HasKey(stringKeys[i]) ? PlayerPrefs.GetString(stringKeys[i]) : null;
                PlayerPrefs.DeleteKey(stringKeys[i]);
            }
            for (int i = 0; i < intKeys.Length; i++)
            {
                ints[i] = PlayerPrefs.HasKey(intKeys[i]) ? PlayerPrefs.GetInt(intKeys[i]) : null;
                PlayerPrefs.DeleteKey(intKeys[i]);
            }

            try
            {
                const string first = "qa-first";
                const string second = "qa-second";
                var slots = new CleanupSaveSlots(root);
                string firstPath = MakeSave(root, first);
                string secondPath = MakeSave(root, second);
                string legacyPath = Path.Combine(root, "cleanup-progress.json");
                File.WriteAllText(legacyPath, "legacy");

                CleanupSaveSlots.ActivateGoogle(first);
                Assert.Throws<InvalidOperationException>(() => slots.BeginAccountDeletion(second, "wrong-profile"));
                slots.BeginAccountDeletion(first, "qa-profile");
                Assert.IsTrue(new CleanupSaveSlots(root).AccountDeletionBlocksPlay);
                Assert.IsFalse(slots.AwaitingNewGameOnStartup, "삭제가 끝나지 않았으면 삭제 화면에서 이어 간다.");
                Assert.Throws<InvalidOperationException>(() => slots.CompleteAccountDeletion(first));
                Assert.IsTrue(File.Exists(firstPath));

                slots.MarkServerDeleted();
                Assert.Throws<InvalidOperationException>(() => slots.CompleteAccountDeletion(second));
                slots.CompleteAccountDeletion(first);
                Assert.IsFalse(File.Exists(firstPath));
                Assert.IsFalse(File.Exists(firstPath + ".bak"));
                Assert.IsFalse(File.Exists(firstPath + ".tmp"));
                Assert.IsTrue(File.Exists(secondPath));
                Assert.IsTrue(File.Exists(legacyPath));
                Assert.IsFalse(slots.HasUnassignedLegacy);
                Assert.IsEmpty(slots.ActivePlayer);
                Assert.IsTrue(slots.AwaitingNewGame);
                Assert.IsTrue(slots.AwaitingNewGameOnStartup, "삭제를 마친 뒤 다음 실행은 첫 로그인 화면으로 시작한다.");

                CleanupSaveSlots.ActivateGoogle(second);
                Assert.IsFalse(slots.AccountDeletionBlocksPlay);
                Assert.IsFalse(slots.AwaitingNewGameOnStartup);
                Assert.IsTrue(slots.OpenActive().HasFiles);
            }
            finally
            {
                for (int i = 0; i < stringKeys.Length; i++)
                {
                    if (strings[i] == null) PlayerPrefs.DeleteKey(stringKeys[i]);
                    else PlayerPrefs.SetString(stringKeys[i], strings[i]);
                }
                for (int i = 0; i < intKeys.Length; i++)
                {
                    if (ints[i].HasValue) PlayerPrefs.SetInt(intKeys[i], ints[i].Value);
                    else PlayerPrefs.DeleteKey(intKeys[i]);
                }
                PlayerPrefs.Save();
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static string MakeSave(string root, string player)
        {
            string directory = Path.Combine(root, "accounts", CleanupSaveSlots.GoogleDirectoryName(player));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "cleanup-progress.json");
            File.WriteAllText(path, "main");
            File.WriteAllText(path + ".bak", "backup");
            File.WriteAllText(path + ".tmp", "pending");
            return path;
        }
    }
}
