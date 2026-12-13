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
        private readonly string root;

        public CleanupSaveSlots(string root) => this.root = root;

        public string ActivePlayer => PlayerPrefs.GetString(ActivePlayerKey, "");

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

        public static void ActivateGuest()
        {
            PlayerPrefs.DeleteKey(ActivePlayerKey);
            PlayerPrefs.Save();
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

        public static void ActivateGoogle(string player, bool retireGuest)
        {
            if (string.IsNullOrWhiteSpace(player))
                throw new ArgumentException("A player ID is required.", nameof(player));
            PlayerPrefs.SetString(ActivePlayerKey, player);
            PlayerPrefs.SetInt("cleanup.save.scoped", 1);
            if (retireGuest)
                PlayerPrefs.SetString("cleanup.save.guest-generation", Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
        }
    }
}
