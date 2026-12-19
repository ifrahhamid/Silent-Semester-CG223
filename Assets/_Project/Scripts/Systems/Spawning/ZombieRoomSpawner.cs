using System;
using System.Collections;
using System.Collections.Generic;
using SilentSemester.Enemies;
using SilentSemester.Systems.Pooling;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Systems.Spawning
{
    /// <summary>
    /// Intelligent room-based zombie spawning director shared by LevelManager (waves) and SirenSystem (6 Runners).
    /// Guarantees zombies emerge naturally from real university rooms instead of popping into open corridors:
    /// - Checks room availability, archetype permission, player room occupancy, minimum distance, camera FOV & LOS.
    /// - Validates NavMesh placement and NavMesh reachability to the player (zero-GC reusable NavMeshPath).
    /// - Applies room reuse cooldown + distinct-room distribution so waves & Siren hordes emerge from multiple rooms.
    /// - Staggers spawns and delays/retries cleanly if no room is currently valid rather than spawning in invalid spots.
    /// </summary>
    public class ZombieRoomSpawner : MonoBehaviour
    {
        public static ZombieRoomSpawner Instance { get; private set; }

        [Header("Registered Campus Rooms")]
        [SerializeField] private RoomSpawnPoint[] roomSpawnPoints;

        [Header("Population Cap & Fairness Rules")]
        [Tooltip("Maximum living zombies active at once (5-6 keeps every level fair & winnable while steadily sending reinforcements!).")]
        [SerializeField] private int maxSimultaneousEnemies = 6;

        [Tooltip("Preferred minimum horizontal distance from player for normal wave spawns.")]
        [SerializeField] private float preferredMinDistance = 6.0f;

        [Tooltip("Absolute minimum distance — zombies will NEVER spawn closer than this to the player.")]
        [SerializeField] private float hardMinDistance = 3.6f;

        [Tooltip("Seconds before the same room is preferred again (prevents repetitive same-room spawning).")]
        [SerializeField] private float roomReuseCooldown = 5.5f;

        [Tooltip("Half-angle (degrees) of player camera forward cone where visible spawns are rejected.")]
        [SerializeField] private float cameraRejectHalfAngle = 58f;

        [Tooltip("Delay before retrying when all rooms are currently occupied/visible/invalid.")]
        [SerializeField] private float retryDelaySeconds = 1.1f;

        [SerializeField] private LayerMask losObstacleMask;
        [SerializeField] private LayerMask enemyOverlapMask;

        private Transform _playerTransform;
        private Camera _playerCamera;
        private NavMeshPath _reusablePath;
        private NavMeshQueryFilter _navFilter;
        private RoomSpawnPoint _lastSelectedRoom;
        private readonly List<RoomSpawnPoint> _candidateBuffer = new List<RoomSpawnPoint>(16);

        public RoomSpawnPoint[] Rooms => roomSpawnPoints;
        public bool HasConfiguredRooms => roomSpawnPoints != null && roomSpawnPoints.Length > 0;
        public void SetMaxSimultaneousEnemies(int maxActive) => maxSimultaneousEnemies = Mathf.Clamp(maxActive, 3, 10);

        /// <summary>Diagnostic event fired whenever a zombie spawns from a room (useful for QA & atmosphere hooks).</summary>
        public event Action<RoomSpawnPoint, EnemyController> OnEnemySpawnedFromRoom;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            _reusablePath = new NavMeshPath();
            _navFilter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };

            if (losObstacleMask.value == 0)
            {
                int env = LayerMask.NameToLayer("Environment");
                losObstacleMask = env >= 0 ? (1 << env) : ~0;
            }

            if (enemyOverlapMask.value == 0)
            {
                int enemyLayer = LayerMask.NameToLayer("Enemy");
                enemyOverlapMask = enemyLayer >= 0 ? (1 << enemyLayer) : 0;
            }

            if (roomSpawnPoints == null || roomSpawnPoints.Length == 0)
            {
                roomSpawnPoints = FindObjectsByType<RoomSpawnPoint>(FindObjectsSortMode.None);
            }
        }

        private void Start()
        {
            CachePlayerAndCamera();
        }

        private void CachePlayerAndCamera()
        {
            if (_playerTransform == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerTransform = p.transform;
            }
            if (_playerCamera == null)
            {
                _playerCamera = Camera.main;
            }
        }

        /// <summary>
        /// Spawns a batch of zombies staggered over time from valid, unoccupied, out-of-view campus rooms.
        /// Uses PoolManager whenever available and delays/retries cleanly if no room is currently valid.
        /// </summary>
        public IEnumerator SpawnStaggeredBatch(
            GameObject prefab,
            EnemyArchetype archetype,
            int count,
            float staggerMin,
            float staggerMax,
            bool isSirenBonus,
            bool forceChaseAfterEmerge,
            bool preferNearForSiren,
            Func<bool> cancelPredicate = null,
            Action<EnemyController> onEachSpawned = null)
        {
            if (prefab == null || count <= 0) yield break;

            CachePlayerAndCamera();

            var usedInThisBatch = new HashSet<RoomSpawnPoint>();
            int spawned = 0;
            int consecutiveRetries = 0;

            while (spawned < count)
            {
                if (cancelPredicate != null && cancelPredicate()) yield break;

                // Enforce active population cap (max 7-8 living zombies at once; more emerge from rooms as you kill them!)
                // Boss Proctor is never blocked by the regular minion cap.
                if (archetype != EnemyArchetype.ProctorBoss && maxSimultaneousEnemies > 0)
                {
                    while (CountLivingEnemies() >= maxSimultaneousEnemies)
                    {
                        if (cancelPredicate != null && cancelPredicate()) yield break;
                        yield return new WaitForSeconds(0.4f);
                    }
                }

                // Once every eligible room has been used once in this wave/siren batch, reset batch exclusion so larger batches wrap smoothly.
                bool relaxBatchExclusion = usedInThisBatch.Count >= CountEligibleRooms(archetype);

                if (TrySelectBestRoom(
                    archetype,
                    preferNearForSiren,
                    relaxBatchExclusion ? null : usedInThisBatch,
                    allowSoftDistanceFallback: consecutiveRetries >= 2,
                    allowOccludedForwardFallback: consecutiveRetries >= 4,
                    out RoomSpawnPoint chosenRoom,
                    out Vector3 spawnPos,
                    out Quaternion spawnRot))
                {
                    consecutiveRetries = 0;
                    if (usedInThisBatch.Contains(chosenRoom))
                        usedInThisBatch.Clear();
                    chosenRoom.MarkUsed();
                    _lastSelectedRoom = chosenRoom;
                    usedInThisBatch.Add(chosenRoom);

                    GameObject go = PoolManager.Instance != null
                        ? PoolManager.Instance.Spawn(prefab, spawnPos, spawnRot)
                        : Instantiate(prefab, spawnPos, spawnRot);

                    var ctrl = go.GetComponent<EnemyController>();
                    if (ctrl != null)
                    {
                        ctrl.IsSirenBonusEnemy = isSirenBonus;
                        ctrl.AssignRoomEmergence(
                            chosenRoom.RoomId,
                            chosenRoom.transform.position,
                            chosenRoom.DoorwayExitPosition,
                            forceChaseAfterEmerge);
                        onEachSpawned?.Invoke(ctrl);
                        OnEnemySpawnedFromRoom?.Invoke(chosenRoom, ctrl);
                    }

                    spawned++;

                    if (spawned < count)
                    {
                        float wait = staggerMax > staggerMin
                            ? UnityEngine.Random.Range(staggerMin, staggerMax)
                            : Mathf.Max(0.1f, staggerMin);
                        yield return new WaitForSeconds(wait);
                    }
                }
                else
                {
                    // No room currently valid (e.g., player standing inside/looking directly into rooms) -> delay cleanly and retry!
                    consecutiveRetries++;
                    yield return new WaitForSeconds(retryDelaySeconds);
                }
            }
        }

        public static int CountLivingEnemies()
        {
            int alive = 0;
            var active = EnemyController.ActiveEnemies;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] != null && !active[i].IsDead) alive++;
            }
            return alive;
        }

        private int CountEligibleRooms(EnemyArchetype archetype)
        {
            if (roomSpawnPoints == null) return 0;
            int n = 0;
            for (int i = 0; i < roomSpawnPoints.Length; i++)
            {
                var r = roomSpawnPoints[i];
                if (r != null && r.IsAvailable && r.SupportsArchetype(archetype) && !r.IsBlockedByClosedManualDoor())
                    n++;
            }
            return n;
        }

        /// <summary>
        /// Evaluates all rooms and picks the highest-scoring valid NavMesh spawn point that respects
        /// occupancy, camera visibility, minimum distance, reachability, and anti-repeat cooldowns.
        /// </summary>
        public bool TrySelectBestRoom(
            EnemyArchetype archetype,
            bool preferNearForSiren,
            HashSet<RoomSpawnPoint> excludeRooms,
            bool allowSoftDistanceFallback,
            bool allowOccludedForwardFallback,
            out RoomSpawnPoint bestRoom,
            out Vector3 bestPos,
            out Quaternion bestRot)
        {
            bestRoom = null;
            bestPos = Vector3.zero;
            bestRot = Quaternion.identity;

            if (roomSpawnPoints == null || roomSpawnPoints.Length == 0)
                return false;

            CachePlayerAndCamera();
            Vector3 playerPos = _playerTransform != null ? _playerTransform.position : Vector3.zero;
            Vector3 camPos = _playerCamera != null ? _playerCamera.transform.position : (playerPos + Vector3.up * 1.6f);
            Vector3 camFwd = _playerCamera != null ? _playerCamera.transform.forward : Vector3.forward;
            float fovCos = Mathf.Cos(cameraRejectHalfAngle * Mathf.Deg2Rad);

            float minDist = allowSoftDistanceFallback ? hardMinDistance : preferredMinDistance;
            float bestScore = float.NegativeInfinity;

            _candidateBuffer.Clear();
            for (int i = 0; i < roomSpawnPoints.Length; i++)
            {
                var room = roomSpawnPoints[i];
                if (room == null || !room.IsAvailable) continue;
                if (!room.SupportsArchetype(archetype)) continue;
                if (room.IsBlockedByClosedManualDoor()) continue;
                if (_playerTransform != null && room.IsPlayerInsideRoom(playerPos)) continue;
                _candidateBuffer.Add(room);
            }

            // Evaluate every eligible room
            for (int i = 0; i < _candidateBuffer.Count; i++)
            {
                var room = _candidateBuffer[i];

                // Respect batch room distribution when multiple rooms are available
                bool isBatchExcluded = excludeRooms != null && excludeRooms.Contains(room);

                if (!room.TryGetValidNavMeshSpawn(out Vector3 candidatePos, out Quaternion candidateRot, enemyOverlapMask))
                    continue;

                float distToPlayer = _playerTransform != null
                    ? Vector3.Distance(candidatePos, playerPos)
                    : 12f;

                // Hard minimum distance rule: NEVER pop inside or right beside the player
                if (distToPlayer < hardMinDistance)
                    continue;

                if (distToPlayer < minDist && !allowSoftDistanceFallback)
                    continue;

                // Visibility / Line-of-Sight rule: NEVER spawn directly inside the player's camera view with clear LOS!
                bool hasDirectLos = false;
                bool inCameraCone = false;
                if (_playerTransform != null)
                {
                    Vector3 eyeTarget = candidatePos + Vector3.up * 1.25f;
                    Vector3 toSpawn = eyeTarget - camPos;
                    float toLen = toSpawn.magnitude;
                    if (toLen > 0.01f)
                    {
                        inCameraCone = Vector3.Dot(camFwd, toSpawn / toLen) >= fovCos;
                        hasDirectLos = !Physics.Linecast(camPos, eyeTarget, losObstacleMask, QueryTriggerInteraction.Ignore);
                    }

                    // Strict ban: never spawn in front of the player with unobstructed line of sight!
                    if (inCameraCone && hasDirectLos)
                        continue;

                    // Also avoid spawning directly in front of camera even behind thin cover unless fallback is needed
                    if (inCameraCone && !allowOccludedForwardFallback && distToPlayer < 8.5f)
                        continue;
                }

                // NavMesh reachability check to player (or doorway exit if player is still inside closed Level 1/3 spawn room!)
                if (!IsNavMeshReachable(candidatePos, room.DoorwayExitPosition, playerPos))
                    continue;

                // Score this valid candidate
                float score = 100f;

                // Strongly prefer rooms not used in the current batch & never back-to-back if alternatives exist
                if (isBatchExcluded) score -= 55f;
                if (room == _lastSelectedRoom) score -= 45f;

                // Anti-repeat cooldown bonus
                float sinceUsed = Time.time - room.LastUsedTime;
                if (sinceUsed < roomReuseCooldown)
                    score -= (roomReuseCooldown - sinceUsed) * 10f;
                else
                    score += 20f;

                // Strongly prefer rooms outside player's view & occluded by campus walls
                if (!inCameraCone) score += 28f;
                if (!hasDirectLos) score += 24f;

                // Distance shaping: Siren wants nearby-but-hidden doorway entrances; normal waves want atmospheric mid/far rooms
                if (preferNearForSiren)
                {
                    score += Mathf.Clamp(22f - distToPlayer, -10f, 18f);
                }
                else
                {
                    // Sweet spot 7m..18m
                    float distScore = distToPlayer >= 7f && distToPlayer <= 18f
                        ? 16f
                        : Mathf.Clamp(12f - Mathf.Abs(distToPlayer - 11f), -8f, 12f);
                    score += distScore;
                }

                // Slight organic randomness so room selection order never feels robotic
                score += UnityEngine.Random.Range(0f, 9f);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestRoom = room;
                    bestPos = candidatePos;
                    bestRot = candidateRot;
                }
            }

            return bestRoom != null;
        }

        private bool IsNavMeshReachable(Vector3 spawnPos, Vector3 doorwayExitPos, Vector3 playerPos)
        {
            // First verify the zombie can actually walk out of its room through its doorway exit
            if (NavMesh.SamplePosition(doorwayExitPos, out NavMeshHit exitHit, 2.0f, NavMesh.AllAreas))
            {
                if (!NavMesh.CalculatePath(spawnPos, exitHit.position, _navFilter, _reusablePath) ||
                    _reusablePath.status != NavMeshPathStatus.PathComplete)
                {
                    return false;
                }
            }

            // Then verify route toward the player (if the player isn't behind an unopened [E] spawn room door)
            if (_playerTransform != null && NavMesh.SamplePosition(playerPos, out NavMeshHit pHit, 2.0f, NavMesh.AllAreas))
            {
                if (NavMesh.CalculatePath(spawnPos, pHit.position, _navFilter, _reusablePath))
                {
                    // PathComplete is ideal; PathPartial is valid only when player is still inside closed Dorm 101 / L3 Staff Room!
                    return _reusablePath.status == NavMeshPathStatus.PathComplete ||
                           _reusablePath.status == NavMeshPathStatus.PathPartial;
                }
            }

            return true;
        }
    }
}
