using System;
using System.Collections;
using SilentSemester.Combat;
using SilentSemester.Enemies;
using SilentSemester.Player;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Online;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using SilentSemester.Systems.Spawning;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SilentSemester.Core
{
    /// <summary>
    /// Drives level loading, wave spawning via PoolManager, objective tracking (Clear Waves,
    /// Collect Fuses, Defeat Boss Proctor), 3-star scoring, and progression across all 10 levels.
    /// </summary>
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }

        [Header("All 10 Playable Levels (ScriptableObjects)")]
        [SerializeField] private LevelData[] allLevels;

        [Header("Enemy Prefabs (Pooled)")]
        [SerializeField] private GameObject walkerPrefab;
        [SerializeField] private GameObject runnerPrefab;
        [SerializeField] private GameObject screamerPrefab;
        [SerializeField] private GameObject bossProctorPrefab;

        [Header("Scene Spawn Points (Room-Based Primary + Legacy Fallback)")]
        [SerializeField] private ZombieRoomSpawner roomSpawner;
        [SerializeField] private Transform[] enemySpawnPoints;

        public LevelData CurrentLevel { get; private set; }
        public int EnemiesKilledInLevel { get; private set; }
        public int TargetEnemyCount { get; private set; }
        public bool BossDefeated { get; private set; }
        public bool IsLevelComplete { get; private set; }
        public float ElapsedTime { get; private set; }

        public event Action<string, string> OnObjectiveUpdated;
        public event Action<LevelData, int, int, float> OnLevelCompleted;

        private bool _allWavesSpawned;
        private int _spawnCursor;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (roomSpawner == null) roomSpawner = GetComponent<ZombieRoomSpawner>();
        }

        private void OnEnable()
        {
            EnemyController.OnAnyEnemyKilled += HandleEnemyKilled;
        }

        private void OnDisable()
        {
            EnemyController.OnAnyEnemyKilled -= HandleEnemyKilled;
        }

        private void Start()
        {
            Time.timeScale = 1f;
            ResolveCurrentLevel();

            if (PoolManager.Instance != null)
            {
                if (walkerPrefab != null) PoolManager.Instance.Prewarm(walkerPrefab, 10);
                if (runnerPrefab != null) PoolManager.Instance.Prewarm(runnerPrefab, 8);
                if (screamerPrefab != null) PoolManager.Instance.Prewarm(screamerPrefab, 3);
            }

            if (CurrentLevel != null)
            {
                NoiseSystem.Instance?.SetSirenEnabled(CurrentLevel.sirenEnabled);
                TargetEnemyCount = CurrentLevel.GetTotalPlannedEnemies();

                // Progressive intensity scaling across Levels 1..10 (harder each level, always fair & playable!)
                if (roomSpawner != null)
                {
                    int lvl = CurrentLevel.levelNumber;
                    int activeCap = lvl <= 2 ? 4 : (lvl <= 5 ? 5 : (lvl <= 8 ? 6 : 7));
                    roomSpawner.SetMaxSimultaneousEnemies(activeCap);
                }

                if (EconomyManager.Instance != null)
                    EconomyManager.Instance.OnFusesChanged += HandleFusesChanged;

                BroadcastObjective();
                StartCoroutine(RunWavesRoutine());
                StartCoroutine(ShowLevelRuleTipRoutine());
            }
        }

        private static readonly string[] SurvivalRuleTips =
        {
            "RULE #1: CARDIO — HOLD [SHIFT] TO SPRINT, [C] TO CROUCH, CRICKET BAT IS SILENT!",
            "RULE #2: DOUBLE TAP — AIM FOR THE HEAD (2× DAMAGE) & PRESS [R] TO RELOAD!",
            "RULE #4: WATCH THE NOISE METER — 100% TRIGGERS THE CAMPUS SIREN & 6 RUNNERS!",
            "RULE #7: TRAVEL LIGHT — THROW [G] ALARM DECOYS TO LURE ZOMBIES AWAY FROM DOORS!",
            "RULE #11: USE QUIET ZONES — READING ALCOVES DRAIN YOUR NOISE METER 2× FASTER!",
            "RULE #14: SHOOT SCREAMERS FIRST — THEY SPIKE YOUR NOISE METER WHILE ALIVE!",
            "RULE #18: LIMBER UP — SPEND COINS AT THE [B] UPGRADE SHOP BETWEEN WAVES!",
            "RULE #22: WHEN IN DOUBT, KNOW YOUR WAY OUT — WATCH THE TOP EXIT COMPASS!",
            "RULE #31: CHECK THE BACK SEAT — LOOT GREEN AMMO CRATES & MEDKITS AROUND CAMPUS!",
            "RULE #32: ENJOY THE LITTLE THINGS — DODGE THE PROCTOR'S CHARGE & GROUND SLAM!"
        };

        private IEnumerator ShowLevelRuleTipRoutine()
        {
            yield return new WaitForSeconds(2.2f);
            if (IsLevelComplete || CurrentLevel == null) yield break;
            int idx = Mathf.Clamp(CurrentLevel.levelNumber - 1, 0, SurvivalRuleTips.Length - 1);
            EconomyManager.Instance?.NotifyToast(SurvivalRuleTips[idx]);
        }

        private void OnDestroy()
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.OnFusesChanged -= HandleFusesChanged;
        }

        private void Update()
        {
            if (!IsLevelComplete && Time.timeScale > 0f)
            {
                ElapsedTime += Time.deltaTime;
            }
        }

        private void ResolveCurrentLevel()
        {
            if (allLevels == null || allLevels.Length == 0)
                return;

            string activeSceneName = SceneManager.GetActiveScene().name;
            int selectedNum = SaveManager.SelectedLevelNumber;

            // Use SelectedLevelNumber if it matches the currently loaded campus scene.
            foreach (var lvl in allLevels)
            {
                if (lvl != null && lvl.levelNumber == selectedNum && lvl.sceneName == activeSceneName)
                {
                    CurrentLevel = lvl;
                    return;
                }
            }

            // Otherwise pick the first LevelData that belongs to this scene (great when hitting Play directly in Editor!).
            foreach (var lvl in allLevels)
            {
                if (lvl != null && lvl.sceneName == activeSceneName)
                {
                    CurrentLevel = lvl;
                    SaveManager.SelectedLevelNumber = lvl.levelNumber;
                    return;
                }
            }

            CurrentLevel = allLevels[0];
        }

        private IEnumerator RunWavesRoutine()
        {
            if (CurrentLevel == null || CurrentLevel.waves == null)
            {
                _allWavesSpawned = true;
                yield break;
            }

            for (int w = 0; w < CurrentLevel.waves.Length; w++)
            {
                WaveDefinition wave = CurrentLevel.waves[w];
                if (wave.delaySeconds > 0f)
                    yield return new WaitForSeconds(wave.delaySeconds);

                if (IsLevelComplete) yield break;

                if (roomSpawner != null && roomSpawner.HasConfiguredRooms)
                {
                    // Deliberate, staggered room-based wave emergence (CoD Zombies outbreak pacing!)
                    if (wave.walkers > 0 && walkerPrefab != null)
                        yield return StartCoroutine(roomSpawner.SpawnStaggeredBatch(
                            walkerPrefab, EnemyArchetype.Walker, wave.walkers,
                            0.55f, 1.05f, isSirenBonus: false, forceChaseAfterEmerge: false, preferNearForSiren: false,
                            cancelPredicate: () => IsLevelComplete));

                    if (wave.runners > 0 && runnerPrefab != null)
                        yield return StartCoroutine(roomSpawner.SpawnStaggeredBatch(
                            runnerPrefab, EnemyArchetype.Runner, wave.runners,
                            0.45f, 0.85f, isSirenBonus: false, forceChaseAfterEmerge: false, preferNearForSiren: false,
                            cancelPredicate: () => IsLevelComplete));

                    if (wave.screamers > 0 && screamerPrefab != null)
                        yield return StartCoroutine(roomSpawner.SpawnStaggeredBatch(
                            screamerPrefab, EnemyArchetype.Screamer, wave.screamers,
                            0.60f, 1.0f, isSirenBonus: false, forceChaseAfterEmerge: false, preferNearForSiren: false,
                            cancelPredicate: () => IsLevelComplete));

                    if (wave.spawnBossProctor && bossProctorPrefab != null)
                    {
                        yield return StartCoroutine(roomSpawner.SpawnStaggeredBatch(
                            bossProctorPrefab, EnemyArchetype.ProctorBoss, 1,
                            0.2f, 0.2f, isSirenBonus: false, forceChaseAfterEmerge: true, preferNearForSiren: false,
                            cancelPredicate: () => IsLevelComplete));
                        EconomyManager.Instance?.NotifyToast("BOSS ALERT: THE PROCTOR HAS EMERGED!");
                    }
                }
                else
                {
                    // Legacy fallback for scenes without RoomSpawnPoints
                    SpawnBatch(walkerPrefab, wave.walkers);
                    SpawnBatch(runnerPrefab, wave.runners);
                    SpawnBatch(screamerPrefab, wave.screamers);

                    if (wave.spawnBossProctor && bossProctorPrefab != null)
                    {
                        SpawnBatch(bossProctorPrefab, 1);
                        EconomyManager.Instance?.NotifyToast("BOSS ALERT: THE PROCTOR HAS ARRIVED!");
                    }
                }

                // Wait until this wave is almost cleared before spawning the next wave
                // so zombies never dump into an unplayable swarm all at once!
                if (w < CurrentLevel.waves.Length - 1)
                {
                    float maxWait = Time.time + 35f;
                    while (Time.time < maxWait && CountLivingEnemies() > 1 && !IsLevelComplete)
                    {
                        yield return new WaitForSeconds(0.5f);
                    }
                }
            }

            _allWavesSpawned = true;
            BroadcastObjective();
        }

        private void SpawnBatch(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = GetNextSpawnPoint(i);
                if (PoolManager.Instance != null)
                    PoolManager.Instance.Spawn(prefab, pos, Quaternion.Euler(0f, 90f, 0f));
                else
                    Instantiate(prefab, pos, Quaternion.Euler(0f, 90f, 0f));
            }
        }

        private Vector3 GetNextSpawnPoint(int salt)
        {
            Vector3 raw = Vector3.zero;
            if (enemySpawnPoints != null && enemySpawnPoints.Length > 0)
            {
                Transform t = enemySpawnPoints[_spawnCursor % enemySpawnPoints.Length];
                _spawnCursor++;
                if (t != null) raw = t.position;
            }

            float angle = (salt * 75f) * Mathf.Deg2Rad;
            Vector3 candidate = raw + new Vector3(Mathf.Cos(angle) * 0.5f, 0.1f, Mathf.Sin(angle) * 0.5f);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                return hit.position;
            return raw;
        }

        private int CountLivingEnemies()
        {
            int alive = 0;
            var active = EnemyController.ActiveEnemies;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] != null && !active[i].IsDead) alive++;
            }
            return alive;
        }

        private void HandleEnemyKilled(EnemyController enemy)
        {
            if (IsLevelComplete) return;

            // Only count main wave enemies toward TargetEnemyCount so Siren Runners never push display to e.g. 9/7!
            if (enemy == null || !enemy.IsSirenBonusEnemy)
                EnemiesKilledInLevel = Mathf.Min(TargetEnemyCount, EnemiesKilledInLevel + 1);

            if (enemy != null && enemy.Data != null && enemy.Data.archetype == EnemyArchetype.ProctorBoss)
            {
                BossDefeated = true;
                CompleteLevel();
                return;
            }

            BroadcastObjective();
        }

        private void HandleFusesChanged(int fuses)
        {
            BroadcastObjective();
        }

        public bool IsObjectiveReadyForExit()
        {
            if (CurrentLevel == null) return true;

            switch (CurrentLevel.objectiveType)
            {
                case LevelObjectiveType.CollectFusesAndExit:
                    int fuses = EconomyManager.Instance != null ? EconomyManager.Instance.FusesCollectedInLevel : 0;
                    return fuses >= CurrentLevel.requiredFuses;

                case LevelObjectiveType.DefeatBoss:
                    return BossDefeated;

                default: // ClearWavesAndExit -> Exploration escape: find & reach the Emergency Exit door!
                    return true;
            }
        }

        public void TryCompleteAtExit()
        {
            if (IsLevelComplete) return;

            if (!IsObjectiveReadyForExit())
            {
                string msg = CurrentLevel != null && CurrentLevel.objectiveType == LevelObjectiveType.CollectFusesAndExit
                    ? $"COLLECT {CurrentLevel.requiredFuses} FUSES BEFORE EXITING!"
                    : "CLEAR ALL ZOMBIES BEFORE EXITING!";
                EconomyManager.Instance?.NotifyToast(msg);
                return;
            }

            CompleteLevel();
        }

        public void CompleteLevel()
        {
            if (IsLevelComplete || CurrentLevel == null) return;
            IsLevelComplete = true;

            int stars = CalculateStars();
            EconomyManager.Instance?.AddCoins(CurrentLevel.clearCoinReward);
            SaveManager.RecordLevelCompletion(CurrentLevel.levelNumber, stars, ElapsedTime);

            // Submit run score to Task 9 Online/Offline Leaderboard automatically!
            int runScore = (CurrentLevel.levelNumber * 120) + (stars * 100) + (EnemiesKilledInLevel * 15);
            OnlineLeaderboardService.Instance?.SubmitScore(SaveManager.PlayerName, runScore, SaveManager.TotalKills, SaveManager.HighestUnlockedLevel);

            Time.timeScale = 0f;
            FirstPersonController.UnlockCursor();
            OnLevelCompleted?.Invoke(CurrentLevel, stars, CurrentLevel.clearCoinReward, ElapsedTime);
        }

        private int CalculateStars()
        {
            int stars = 1; // 1 star for finishing
            if (ElapsedTime <= CurrentLevel.targetTimeSeconds) stars++;
            int sirens = NoiseSystem.Instance != null ? NoiseSystem.Instance.SirenTriggerCount : 0;
            if (sirens == 0) stars++;
            return Mathf.Clamp(stars, 1, 3);
        }

        private void BroadcastObjective()
        {
            if (CurrentLevel == null) return;
            string header = $"LEVEL {CurrentLevel.levelNumber}/10  —  {CurrentLevel.levelTitle.ToUpperInvariant()}";
            string detail;

            if (CurrentLevel.objectiveType == LevelObjectiveType.CollectFusesAndExit)
            {
                int fuses = EconomyManager.Instance != null ? EconomyManager.Instance.FusesCollectedInLevel : 0;
                detail = fuses >= CurrentLevel.requiredFuses
                    ? "FUSES READY! REACH THE EMERGENCY EXIT"
                    : $"COLLECT FUSES: {fuses} / {CurrentLevel.requiredFuses}";
            }
            else if (CurrentLevel.objectiveType == LevelObjectiveType.DefeatBoss)
            {
                float bossMaxHp = 450f;
                if (bossProctorPrefab != null)
                {
                    var bc = bossProctorPrefab.GetComponent<EnemyController>();
                    if (bc != null && bc.Data != null) bossMaxHp = bc.Data.maxHealth;
                }
                detail = BossDefeated ? "THE PROCTOR DEFEATED!" : $"DEFEAT BOSS: THE PROCTOR ({bossMaxHp:0} HP)";
            }
            else
            {
                detail = $"FIND THE EMERGENCY EXIT  ({EnemiesKilledInLevel} ZOMBIES KILLED)";
            }

            OnObjectiveUpdated?.Invoke(header, detail);
        }

        /// <summary>Loads any of the 10 playable levels by number (1..10).</summary>
        public void LoadLevel(int levelNumber)
        {
            Time.timeScale = 1f;
            if (allLevels == null || allLevels.Length == 0) return;

            int clamped = Mathf.Clamp(levelNumber, 1, allLevels.Length);
            SaveManager.SelectedLevelNumber = clamped;
            LevelData target = allLevels[clamped - 1];
            if (target != null && !string.IsNullOrEmpty(target.sceneName))
            {
                SceneManager.LoadScene(target.sceneName);
            }
        }

        public void LoadNextLevel()
        {
            int next = CurrentLevel != null ? CurrentLevel.levelNumber + 1 : 2;
            if (next > 10) next = 1;
            LoadLevel(next);
        }
    }
}
