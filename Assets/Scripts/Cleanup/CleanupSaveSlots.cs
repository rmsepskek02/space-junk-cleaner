using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed class CleanupSaveSlots
    {
        private const string ActivePlayerKey = "cleanup.save.active-google-player";
        private const string DeletingPlayerKey = "cleanup.save.deleting-player";
        private const string DeletingProfileKey = "cleanup.save.deleting-profile";
        private const string ServerDeletedKey = "cleanup.save.server-deleted";
        private const string AwaitingNewGameKey = "cleanup.save.awaiting-new-game";
        private readonly string root;

        public CleanupSaveSlots(string root) => this.root = root;

        public string ActivePlayer => PlayerPrefs.GetString(ActivePlayerKey, "");

        public string DeletingPlayer => PlayerPrefs.GetString(DeletingPlayerKey, "");
        public string DeletingProfile => PlayerPrefs.GetString(DeletingProfileKey, "");
        public bool ServerDeleted => PlayerPrefs.GetInt(ServerDeletedKey, 0) != 0;
        public bool AwaitingNewGame => PlayerPrefs.GetInt(AwaitingNewGameKey, 0) != 0;
        public bool AccountDeletionBlocksPlay => DeletingPlayer.Length != 0 || AwaitingNewGame;
        /// <summary>앞선 실행에서 계정 삭제를 마쳤다. 이번 실행은 설치 직후처럼 첫 로그인 화면으로 시작하되,
        /// 지운 계정이 자동 로그인으로 다시 만들어지지 않게 사용자가 "새 게임 시작"을 눌러야 로그인한다(12-21).</summary>
        public bool AwaitingNewGameOnStartup => AwaitingNewGame && DeletingPlayer.Length == 0;

        public void BeginAccountDeletion(string player, string profile)
        {
            if (ActivePlayer != player || string.IsNullOrWhiteSpace(player) || DeletingPlayer.Length != 0)
                throw new InvalidOperationException("The selected account cannot be deleted.");
            PlayerPrefs.SetString(DeletingPlayerKey, player);
            PlayerPrefs.SetString(DeletingProfileKey, profile);
            PlayerPrefs.Save();
        }

        public void MarkServerDeleted()
        {
            PlayerPrefs.SetInt(ServerDeletedKey, 1);
            PlayerPrefs.Save();
        }

        public void CompleteAccountDeletion(string player)
        {
            if (!ServerDeleted || DeletingPlayer != player || ActivePlayer != player)
                throw new InvalidOperationException("The selected account changed.");
            OpenGoogle(player).DeleteFiles();
            PlayerPrefs.DeleteKey(ActivePlayerKey);
            PlayerPrefs.DeleteKey(DeletingPlayerKey);
            PlayerPrefs.DeleteKey(DeletingProfileKey);
            PlayerPrefs.DeleteKey(ServerDeletedKey);
            // 기존 공유 저장 파일을 다음 로그인에 연결하지 않는다.
            PlayerPrefs.SetInt("cleanup.save.scoped", 1);
            PlayerPrefs.SetInt(AwaitingNewGameKey, 1);
            PlayerPrefs.Save();
        }

        public bool HasUnassignedLegacy => PlayerPrefs.GetInt("cleanup.save.scoped", 0) == 0 &&
            new CleanupSave(root).HasFiles;

        public CleanupSave OpenActive()
        {
            string player = ActivePlayer;
            if (player.Length != 0)
                return OpenGoogle(player);

            return HasUnassignedLegacy ? new CleanupSave(root) : OpenGuest();
        }

        public CleanupSave OpenGuest()
        {
            string generation = PlayerPrefs.GetString("cleanup.save.guest-generation", "");
            return new CleanupSave(Path.Combine(root, "accounts", generation.Length == 0 ? "guest" : "guest-" + generation));
        }

        public CleanupSave OpenGoogle(string player) =>
            new CleanupSave(Path.Combine(root, "accounts", GoogleDirectoryName(player)));

        internal static string GoogleDirectoryName(string player)
        {
            if (string.IsNullOrWhiteSpace(player))
                throw new ArgumentException("A player ID is required.", nameof(player));
            using var sha = SHA256.Create();
            byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(player));
            return "google-" + BitConverter.ToString(digest).Replace("-", "").ToLowerInvariant();
        }

        public static void ActivateGoogle(string player)
        {
            if (string.IsNullOrWhiteSpace(player))
                throw new ArgumentException("A player ID is required.", nameof(player));
            PlayerPrefs.SetString(ActivePlayerKey, player);
            PlayerPrefs.DeleteKey(AwaitingNewGameKey);
            PlayerPrefs.SetInt("cleanup.save.scoped", 1);
            PlayerPrefs.Save();
        }
    }
}
