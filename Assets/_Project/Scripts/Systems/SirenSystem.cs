using System;
using System.Collections;
using System.Collections.Generic;
using SilentSemester.Enemies;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using SilentSemester.Systems.Spawning;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Systems
{
    /// <summary>
    /// Responds to NoiseSystem hitting 100 (GDD Siren rule):
    /// 1. Finds the nearest door spawn point to the player.
    /// 2. Spawns 6 fast Runners via PoolManager and alerts all zombies to Chase.
    /// 3. Activates rotating red LIGHT_Siren spotlights on all PF_SM_Siren_Alarm props.
    /// 4. Plays the campus Siren alarm SFX and fires a Cinemachine Impulse tremor.
    /// </summary>
    public class SirenSystem : MonoBehaviour
    {
        public static SirenSystem Instance { get; private set; }

        [Header("Siren Horde Settings (GDD)")]
        [Tooltip("Runner zombie prefab spawned when the Siren triggers.")]
        [SerializeField] private GameObject runnerPrefab;

        [Tooltip("Number of fast Runners spawned per Siren event (GDD = 6).")]
        [SerializeField] private int runnersPerSiren = 6;

        [Tooltip("Room-based spawner used to distribute Siren Runners across multiple campus doorways.")]
        [SerializeField] private ZombieRoomSpawner roomSpawner;

        [Tooltip("Legacy fallback door positions if no RoomSpawnPoints are configured.")]
        [SerializeField] private Transform[] doorSpawnPoints;

        [Tooltip("Duration (seconds) the red rotating Siren lights and alarm stay active.")]
        [SerializeField] private float sirenDuration = 10f;

        [Tooltip("Delay between individual Runner spawns so they stream naturally out of the door.")]
        [SerializeField] private float spawnStagger = 0.25f;

        [Header("Feedback")]
        [SerializeField] private CinemachineImpulseSource sirenImpulse;

        private readonly List<Light> _sirenLights = new List<Light>();
        private AudioSource _audioSource;
        private Transform _playerTransform;
        private Coroutine _activeSirenRoutine;

        public bool IsSirenActive { get; private set; }
        public int SpawnedRunnersLastSiren { get; private set; }

        public event Action<bool> OnSirenStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.spatialBlend = 0f;
                _audioSource.volume = 0.55f;
            }

            if (sirenImpulse == null)
                sirenImpulse = GetComponent<CinemachineImpulseSource>();
            if (roomSpawner == null)
                roomSpawner = GetComponent<ZombieRoomSpawner>();
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) _playerTransform = player.transform;

            // Discover all LIGHT_Siren spotlights from imported PF_SM_Siren_Alarm props in the scene.
            _sirenLights.Clear();
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.gameObject.name.Contains("LIGHT_Siren"))
                {
                    light.enabled = false;
                    _sirenLights.Add(light);
                }
            }

            // Prewarm Runner pool so Siren waves spawn with zero frame hitch.
            if (runnerPrefab != null && PoolManager.Instance != null)
            {
                PoolManager.Instance.Prewarm(runnerPrefab, Mathf.Max(runnersPerSiren, 8));
            }

            if (NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.OnSirenTriggered -= HandleSirenTriggered;
                NoiseSystem.Instance.OnSirenTriggered += HandleSirenTriggered;
            }
        }

        private void OnDestroy()
        {
            if (NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.OnSirenTriggered -= HandleSirenTriggered;
            }
        }

        private void HandleSirenTriggered(Vector3 triggerPosition, int sirenCount)
        {
            if (_activeSirenRoutine != null)
            {
                StopCoroutine(_activeSirenRoutine);
            }
            _activeSirenRoutine = StartCoroutine(RunSirenEvent(triggerPosition));
        }

        private IEnumerator RunSirenEvent(Vector3 triggerPosition)
        {
            IsSirenActive = true;
            SpawnedRunnersLastSiren = 0;
            NoiseSystem.Instance?.SetSirenActiveState(true);
            OnSirenStateChanged?.Invoke(true);

            SetSirenLights(true);

            if (sirenImpulse != null)
                sirenImpulse.GenerateImpulseWithForce(0.35f);

            // Alert all currently active enemies to chase immediately (zero-GC registry!)
            var activeEnemies = EnemyController.ActiveEnemies;
            for (int i = 0; i < activeEnemies.Count; i++)
            {
                if (activeEnemies[i] != null && !activeEnemies[i].IsDead)
                    activeEnemies[i].ForceChasePlayer();
            }

            float endTime = Time.time + sirenDuration;
            float nextAlarmSound = 0f;

            if (_audioSource != null)
            {
                _audioSource.PlayOneShot(ProceduralSfx.GetSirenAlarm(), SaveManager.SfxVolume);
                nextAlarmSound = Time.time + 1.8f;
            }

            if (roomSpawner != null && roomSpawner.HasConfiguredRooms && runnerPrefab != null)
            {
                // Distribute the 6 Siren Runners across MULTIPLE valid campus rooms (CoD outbreak response!)
                yield return StartCoroutine(roomSpawner.SpawnStaggeredBatch(
                    runnerPrefab,
                    EnemyArchetype.Runner,
                    runnersPerSiren,
                    Mathf.Max(0.25f, spawnStagger),
                    Mathf.Max(0.45f, spawnStagger + 0.2f),
                    isSirenBonus: true,
                    forceChaseAfterEmerge: true,
                    preferNearForSiren: true,
                    cancelPredicate: () => !IsSirenActive,
                    onEachSpawned: _ =>
                    {
                        SpawnedRunnersLastSiren++;
                        if (Time.time >= nextAlarmSound && _audioSource != null)
                        {
                            _audioSource.PlayOneShot(ProceduralSfx.GetSirenAlarm(), SaveManager.SfxVolume);
                            nextAlarmSound = Time.time + 1.8f;
                        }
                    }));
            }
            else
            {
                // Legacy fallback if a scene has no RoomSpawnPoints
                Transform spawnDoor = FindNearestDoor(triggerPosition);
                Vector3 basePos = spawnDoor != null ? spawnDoor.position : triggerPosition;
                for (int i = 0; i < runnersPerSiren; i++)
                {
                    if (Time.time >= nextAlarmSound && _audioSource != null)
                    {
                        _audioSource.PlayOneShot(ProceduralSfx.GetSirenAlarm(), SaveManager.SfxVolume);
                        nextAlarmSound = Time.time + 1.8f;
                    }
                    SpawnOneRunner(basePos, i);
                    yield return new WaitForSeconds(spawnStagger);
                }
            }

            // Keep siren lights spinning and alarm pulsing for the remaining duration.
            while (Time.time < endTime)
            {
                if (Time.time >= nextAlarmSound && _audioSource != null)
                {
                    _audioSource.PlayOneShot(ProceduralSfx.GetSirenAlarm(), SaveManager.SfxVolume);
                    nextAlarmSound = Time.time + 1.8f;
                }
                yield return new WaitForSeconds(0.25f);
            }

            SetSirenLights(false);
            IsSirenActive = false;
            NoiseSystem.Instance?.SetSirenActiveState(false);
            OnSirenStateChanged?.Invoke(false);
            _activeSirenRoutine = null;
        }

        private void SpawnOneRunner(Vector3 doorPos, int index)
        {
            if (runnerPrefab == null)
                return;

            // Small radial offset so 6 runners don't stack on the exact same pixel.
            float angle = index * 60f * Mathf.Deg2Rad;
            Vector3 candidate = doorPos + new Vector3(Mathf.Cos(angle) * 0.65f, 0.1f, Mathf.Sin(angle) * 0.65f);
            Vector3 spawnPos = candidate;
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                spawnPos = hit.position;
            }

            GameObject runner = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(runnerPrefab, spawnPos, Quaternion.identity)
                : Instantiate(runnerPrefab, spawnPos, Quaternion.identity);

            var controller = runner.GetComponent<EnemyController>();
            if (controller != null)
            {
                controller.IsSirenBonusEnemy = true;
                controller.ForceChasePlayer();
            }

            SpawnedRunnersLastSiren++;
        }

        private Transform FindNearestDoor(Vector3 referencePos)
        {
            if (doorSpawnPoints == null || doorSpawnPoints.Length == 0)
                return null;

            Vector3 target = _playerTransform != null ? _playerTransform.position : referencePos;
            Transform best = doorSpawnPoints[0];
            float bestDist = float.MaxValue;

            for (int i = 0; i < doorSpawnPoints.Length; i++)
            {
                if (doorSpawnPoints[i] == null) continue;
                float d = (doorSpawnPoints[i].position - target).sqrMagnitude;
                // Prefer the nearest door that isn't literally standing on top of the player (>2.5m away if possible)
                if (d < bestDist && d > 6.25f)
                {
                    bestDist = d;
                    best = doorSpawnPoints[i];
                }
            }

            return best;
        }

        private void SetSirenLights(bool on)
        {
            for (int i = 0; i < _sirenLights.Count; i++)
            {
                if (_sirenLights[i] != null)
                    _sirenLights[i].enabled = on;
            }
        }
    }
}
