using System;
using UnityEngine;

namespace SilentSemester.Core
{
    public enum LevelObjectiveType
    {
        ClearWavesAndExit,
        CollectFusesAndExit,
        DefeatBoss
    }

    [Serializable]
    public struct WaveDefinition
    {
        [Tooltip("Seconds to wait before spawning this wave.")]
        public float delaySeconds;
        public int walkers;
        public int runners;
        public int screamers;
        public bool spawnBossProctor;
    }

    /// <summary>
    /// Data-driven Level configuration ScriptableObject (10 playable levels for CG223 individual project).
    /// Maps each level onto one of the 5 themed university campus environments with unique waves,
    /// Siren rules, objectives, target times, and coin rewards.
    /// </summary>
    [CreateAssetMenu(fileName = "LVL_01_NewLevel", menuName = "Silent Semester/Level Data")]
    public class LevelData : ScriptableObject
    {
        [Header("Level Identity")]
        [Range(1, 10)] public int levelNumber = 1;
        public string levelTitle = "Hostel Corridor";
        [Tooltip("Unity scene name in Build Settings (e.g. Level_01_HostelCorridor).")]
        public string sceneName = "Level_01_HostelCorridor";

        [Header("Objective & Rules")]
        public LevelObjectiveType objectiveType = LevelObjectiveType.ClearWavesAndExit;
        public string objectiveHint = "Clear the corridor zombies and reach the Exit.";
        public int requiredFuses = 0;
        public bool sirenEnabled = true;

        [Header("Scoring & Rewards (GDD)")]
        public float targetTimeSeconds = 150f;
        public int clearCoinReward = 20;

        [Header("Enemy Waves")]
        public WaveDefinition[] waves;

        public int GetTotalPlannedEnemies()
        {
            if (waves == null) return 0;
            int total = 0;
            for (int i = 0; i < waves.Length; i++)
            {
                total += waves[i].walkers + waves[i].runners + waves[i].screamers + (waves[i].spawnBossProctor ? 1 : 0);
            }
            return total;
        }
    }
}
