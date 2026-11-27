using UnityEngine;

namespace GoapSandbox.Core
{
    public enum DifficultyLevel
    {
        Scout = 0,
        Operative = 1,
        Netrunner = 2
    }

    /// <summary>
    /// Persisted player preferences, difficulty multipliers, and per-sector best rank/score tracking via PlayerPrefs.
    /// </summary>
    public static class GameSettings
    {
        private const string KeyDifficulty = "gp_difficulty";
        private const string KeySfxVolume = "gp_sfx_vol";
        private const string KeyAmbient = "gp_ambient";
        private const string KeyBloom = "gp_bloom";
        private const string KeyShake = "gp_shake";
        private const string KeyInspector = "gp_inspector";
        private const string KeyRankPrefix = "gp_rank_s";
        private const string KeyScorePrefix = "gp_score_s";

        public static DifficultyLevel Difficulty
        {
            get => (DifficultyLevel)Mathf.Clamp(PlayerPrefs.GetInt(KeyDifficulty, (int)DifficultyLevel.Operative), 0, 2);
            set { PlayerPrefs.SetInt(KeyDifficulty, (int)value); PlayerPrefs.Save(); }
        }

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, 0.55f));
            set { PlayerPrefs.SetFloat(KeySfxVolume, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static bool AmbientEnabled
        {
            get => PlayerPrefs.GetInt(KeyAmbient, 1) == 1;
            set { PlayerPrefs.SetInt(KeyAmbient, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static int BloomPreset
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyBloom, 1), 0, 2);
            set { PlayerPrefs.SetInt(KeyBloom, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }

        public static bool CameraShakeEnabled
        {
            get => PlayerPrefs.GetInt(KeyShake, 1) == 1;
            set { PlayerPrefs.SetInt(KeyShake, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool ShowInspectorOnStart
        {
            get => PlayerPrefs.GetInt(KeyInspector, 1) == 1;
            set { PlayerPrefs.SetInt(KeyInspector, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static float GetEnemyDamageMultiplier()
        {
            switch (Difficulty)
            {
                case DifficultyLevel.Scout: return 0.72f;
                case DifficultyLevel.Netrunner: return 1.28f;
                default: return 1.0f;
            }
        }

        public static float GetEnemySpeedMultiplier()
        {
            switch (Difficulty)
            {
                case DifficultyLevel.Scout: return 0.85f;
                case DifficultyLevel.Netrunner: return 1.15f;
                default: return 1.0f;
            }
        }

        public static float GetSightGraceSeconds()
        {
            switch (Difficulty)
            {
                case DifficultyLevel.Scout: return 0.55f;
                case DifficultyLevel.Netrunner: return 0.22f;
                default: return 0.35f;
            }
        }

        public static string GetBestRank(int sector) =>
            PlayerPrefs.GetString(KeyRankPrefix + sector, "—");

        public static int GetBestScore(int sector) =>
            PlayerPrefs.GetInt(KeyScorePrefix + sector, 0);

        public static void RecordSectorResult(int sector, int score, string rank)
        {
            int prevScore = GetBestScore(sector);
            if (score > prevScore)
            {
                PlayerPrefs.SetInt(KeyScorePrefix + sector, score);
            }

            string prevRank = GetBestRank(sector);
            if (RankWeight(rank) > RankWeight(prevRank))
            {
                PlayerPrefs.SetString(KeyRankPrefix + sector, rank);
            }

            PlayerPrefs.Save();
        }

        public static void ResetProgression()
        {
            for (int s = 1; s <= 4; s++)
            {
                PlayerPrefs.DeleteKey(KeyRankPrefix + s);
                PlayerPrefs.DeleteKey(KeyScorePrefix + s);
            }
            PlayerPrefs.Save();
        }

        private static int RankWeight(string rank)
        {
            switch (rank)
            {
                case "S": return 4;
                case "A": return 3;
                case "B": return 2;
                case "C": return 1;
                default: return 0;
            }
        }
    }
}
