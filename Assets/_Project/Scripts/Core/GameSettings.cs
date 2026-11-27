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
    /// Live-tunable GOAP goal weight multipliers controlled from the AI Sandbox Lab.
    /// </summary>
    public static class GoapWeightConfig
    {
        public static float SurviveWeight = 1.0f;
        public static float CombatWeight = 1.0f;
        public static float InvestigateWeight = 1.0f;

        public static void Reset()
        {
            SurviveWeight = 1.0f;
            CombatWeight = 1.0f;
            InvestigateWeight = 1.0f;
        }
    }

    /// <summary>
    /// Persisted player preferences, difficulty multipliers, mutators, endless & per-sector best tracking via PlayerPrefs.
    /// </summary>
    public static class GameSettings
    {
        public const int MaxCampaignSectors = 5;

        private const string KeyDifficulty = "gp_difficulty";
        private const string KeySfxVolume = "gp_sfx_vol";
        private const string KeyAmbient = "gp_ambient";
        private const string KeyBloom = "gp_bloom";
        private const string KeyShake = "gp_shake";
        private const string KeyInspector = "gp_inspector";
        private const string KeyMutBlackout = "gp_mut_blackout";
        private const string KeyMutGhost = "gp_mut_ghost";
        private const string KeyMutSpeedrun = "gp_mut_speedrun";
        private const string KeyRankPrefix = "gp_rank_s";
        private const string KeyScorePrefix = "gp_score_s";
        private const string KeyTimePrefix = "gp_time_s";
        private const string KeyEndlessWave = "gp_endless_wave";
        private const string KeyEndlessScore = "gp_endless_score";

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

        public static bool MutatorBlackout
        {
            get => PlayerPrefs.GetInt(KeyMutBlackout, 0) == 1;
            set { PlayerPrefs.SetInt(KeyMutBlackout, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool MutatorGhostProtocol
        {
            get => PlayerPrefs.GetInt(KeyMutGhost, 0) == 1;
            set { PlayerPrefs.SetInt(KeyMutGhost, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool MutatorSpeedrun
        {
            get => PlayerPrefs.GetInt(KeyMutSpeedrun, 0) == 1;
            set { PlayerPrefs.SetInt(KeyMutSpeedrun, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static int EndlessBestWave => PlayerPrefs.GetInt(KeyEndlessWave, 0);
        public static int EndlessBestScore => PlayerPrefs.GetInt(KeyEndlessScore, 0);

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

        public static float GetBestTime(int sector) =>
            PlayerPrefs.GetFloat(KeyTimePrefix + sector, 0f);

        public static void RecordSectorResult(int sector, int score, string rank, float elapsedTime = 0f)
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

            if (elapsedTime > 0f)
            {
                float prevTime = GetBestTime(sector);
                if (prevTime <= 0f || elapsedTime < prevTime)
                {
                    PlayerPrefs.SetFloat(KeyTimePrefix + sector, elapsedTime);
                }
            }

            PlayerPrefs.Save();
        }

        public static void RecordEndlessResult(int waveCleared, int totalScore)
        {
            if (waveCleared > EndlessBestWave)
            {
                PlayerPrefs.SetInt(KeyEndlessWave, waveCleared);
            }
            if (totalScore > EndlessBestScore)
            {
                PlayerPrefs.SetInt(KeyEndlessScore, totalScore);
            }
            PlayerPrefs.Save();
        }

        public static void ResetProgression()
        {
            for (int s = 1; s <= MaxCampaignSectors; s++)
            {
                PlayerPrefs.DeleteKey(KeyRankPrefix + s);
                PlayerPrefs.DeleteKey(KeyScorePrefix + s);
                PlayerPrefs.DeleteKey(KeyTimePrefix + s);
            }
            PlayerPrefs.DeleteKey(KeyEndlessWave);
            PlayerPrefs.DeleteKey(KeyEndlessScore);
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
