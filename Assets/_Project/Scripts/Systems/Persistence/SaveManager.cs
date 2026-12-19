using System;
using UnityEngine;

namespace SilentSemester.Systems.Persistence
{
    /// <summary>
    /// Centralized PlayerPrefs persistence wrapper for Silent Semester.
    /// Safely saves and loads coins, zombie kill count, purchased upgrade levels,
    /// unlocked weapons, unlocked levels (1..10), star ratings, and settings.
    /// Handles missing or corrupted saved values without throwing exceptions.
    /// </summary>
    public static class SaveManager
    {
        private const string KeyCoins = "SS_Coins";
        private const string KeyTotalKills = "SS_TotalKills";
        private const string KeyHighestLevel = "SS_HighestUnlockedLevel";
        private const string KeySelectedLevel = "SS_SelectedLevel";
        private const string KeyMasterVolume = "SS_MasterVolume";
        private const string KeyMusicVolume = "SS_MusicVolume";
        private const string KeySfxVolume = "SS_SfxVolume";
        private const string KeySubtitles = "SS_Subtitles";
        private const string KeyHeadbob = "SS_Headbob";
        private const string KeyFov = "SS_Fov";
        private const string KeyQuality = "SS_Quality";
        private const string KeyMouseSensitivity = "SS_MouseSensitivity";
        private const string KeyPlayerName = "SS_PlayerName";
        private const string KeyLocalLeaderboard = "SS_LocalLeaderboardJson";
        private const string PrefixUpgrade = "SS_Upgrade_";
        private const string PrefixWeapon = "SS_WeaponUnlocked_";
        private const string PrefixStars = "SS_LevelStars_";
        private const string PrefixBestTime = "SS_LevelBestTime_";

        public static int Coins
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(KeyCoins, 0));
            set { PlayerPrefs.SetInt(KeyCoins, Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        public static int TotalKills
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(KeyTotalKills, 0));
            set { PlayerPrefs.SetInt(KeyTotalKills, Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        public static int HighestUnlockedLevel
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyHighestLevel, 1), 1, 10);
            set { PlayerPrefs.SetInt(KeyHighestLevel, Mathf.Clamp(value, 1, 10)); PlayerPrefs.Save(); }
        }

        public static int SelectedLevelNumber
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeySelectedLevel, 1), 1, 10);
            set { PlayerPrefs.SetInt(KeySelectedLevel, Mathf.Clamp(value, 1, 10)); PlayerPrefs.Save(); }
        }

        public static float MasterVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVolume, 1.0f));
            set { PlayerPrefs.SetFloat(KeyMasterVolume, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static float MusicVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVolume, 0.25f));
            set { PlayerPrefs.SetFloat(KeyMusicVolume, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, 0.70f));
            set { PlayerPrefs.SetFloat(KeySfxVolume, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static bool SubtitlesEnabled
        {
            get => PlayerPrefs.GetInt(KeySubtitles, 1) == 1;
            set { PlayerPrefs.SetInt(KeySubtitles, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool HeadbobEnabled
        {
            get => PlayerPrefs.GetInt(KeyHeadbob, 1) == 1;
            set { PlayerPrefs.SetInt(KeyHeadbob, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static float FieldOfView
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KeyFov, 68f), 55f, 90f);
            set { PlayerPrefs.SetFloat(KeyFov, Mathf.Clamp(value, 55f, 90f)); PlayerPrefs.Save(); }
        }

        public static int QualityLevelIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            set { PlayerPrefs.SetInt(KeyQuality, Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        public static string PlayerName
        {
            get => PlayerPrefs.GetString(KeyPlayerName, "Student");
            set { PlayerPrefs.SetString(KeyPlayerName, string.IsNullOrWhiteSpace(value) ? "Student" : value.Trim()); PlayerPrefs.Save(); }
        }

        public static string LocalLeaderboardJson
        {
            get => PlayerPrefs.GetString(KeyLocalLeaderboard, "");
            set { PlayerPrefs.SetString(KeyLocalLeaderboard, value ?? ""); PlayerPrefs.Save(); }
        }

        public static void ResetSettingsToDefaults()
        {
            MasterVolume = 1.0f;
            MusicVolume = 0.25f;
            SfxVolume = 0.70f;
            SubtitlesEnabled = true;
            HeadbobEnabled = true;
            MouseSensitivity = 0.14f;
            FieldOfView = 68f;
        }

        public static float MouseSensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KeyMouseSensitivity, 0.14f), 0.03f, 0.6f);
            set { PlayerPrefs.SetFloat(KeyMouseSensitivity, Mathf.Clamp(value, 0.03f, 0.6f)); PlayerPrefs.Save(); }
        }

        public static int GetUpgradeLevel(string upgradeId)
        {
            if (string.IsNullOrEmpty(upgradeId)) return 0;
            return Mathf.Max(0, PlayerPrefs.GetInt(PrefixUpgrade + upgradeId, 0));
        }

        public static void SetUpgradeLevel(string upgradeId, int level)
        {
            if (string.IsNullOrEmpty(upgradeId)) return;
            PlayerPrefs.SetInt(PrefixUpgrade + upgradeId, Mathf.Max(0, level));
            PlayerPrefs.Save();
        }

        public static bool IsWeaponUnlocked(string weaponId, bool unlockedByDefault)
        {
            if (unlockedByDefault) return true;
            if (string.IsNullOrEmpty(weaponId)) return false;
            return PlayerPrefs.GetInt(PrefixWeapon + weaponId, 0) == 1;
        }

        public static void UnlockWeapon(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return;
            PlayerPrefs.SetInt(PrefixWeapon + weaponId, 1);
            PlayerPrefs.Save();
        }

        public static int GetLevelStars(int levelNumber)
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(PrefixStars + levelNumber, 0), 0, 3);
        }

        public static void RecordLevelCompletion(int levelNumber, int starsEarned, float clearSeconds)
        {
            int prevStars = GetLevelStars(levelNumber);
            if (starsEarned > prevStars)
                PlayerPrefs.SetInt(PrefixStars + levelNumber, Mathf.Clamp(starsEarned, 0, 3));

            float prevBest = PlayerPrefs.GetFloat(PrefixBestTime + levelNumber, float.MaxValue);
            if (clearSeconds > 0f && clearSeconds < prevBest)
                PlayerPrefs.SetFloat(PrefixBestTime + levelNumber, clearSeconds);

            if (levelNumber + 1 > HighestUnlockedLevel && levelNumber < 10)
                HighestUnlockedLevel = levelNumber + 1;

            PlayerPrefs.Save();
        }

        public static float GetLevelBestTime(int levelNumber)
        {
            float v = PlayerPrefs.GetFloat(PrefixBestTime + levelNumber, -1f);
            return (float.IsNaN(v) || float.IsInfinity(v)) ? -1f : v;
        }

        /// <summary>Resets all progression keys cleanly (useful for New Game or testing).</summary>
        public static void ResetAllProgress()
        {
            PlayerPrefs.DeleteKey(KeyCoins);
            PlayerPrefs.DeleteKey(KeyTotalKills);
            PlayerPrefs.DeleteKey(KeyHighestLevel);
            PlayerPrefs.DeleteKey(KeySelectedLevel);

            foreach (var id in new[] { "damage", "health", "speed", "firerate" })
                PlayerPrefs.DeleteKey(PrefixUpgrade + id);

            foreach (var w in new[] { "cricket_bat", "micro_smg", "assault_rifle" })
                PlayerPrefs.DeleteKey(PrefixWeapon + w);

            for (int i = 1; i <= 10; i++)
            {
                PlayerPrefs.DeleteKey(PrefixStars + i);
                PlayerPrefs.DeleteKey(PrefixBestTime + i);
            }
            PlayerPrefs.Save();
        }
    }
}
