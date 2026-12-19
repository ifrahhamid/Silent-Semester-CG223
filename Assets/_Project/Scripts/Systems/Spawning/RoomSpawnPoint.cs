using SilentSemester.Enemies;
using SilentSemester.Environment;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Systems.Spawning
{
    /// <summary>
    /// Marks an interior campus room (dorm, classroom, pantry, study alcove, server chamber, backstage room)
    /// as a believable zombie spawn origin. Zombies spawn strictly on valid NavMesh inside the room,
    /// face the doorway, and emerge naturally through <see cref="doorwayExitPoint"/> into the playable area.
    /// </summary>
    public class RoomSpawnPoint : MonoBehaviour
    {
        [Header("Room Identity")]
        [Tooltip("Human-readable campus room identifier (e.g., Dorm_102, Kitchen_Pantry, Backstage_East).")]
        [SerializeField] private string roomId = "Campus_Room";

        [Tooltip("Whether zombies are currently allowed to spawn inside this room.")]
        [SerializeField] private bool isAvailable = true;

        [Header("Room Occupancy Volume")]
        [Tooltip("Center of the room occupancy bounds relative to this spawn point.")]
        [SerializeField] private Vector3 roomBoundsLocalCenter = Vector3.zero;

        [Tooltip("Size of the room occupancy volume used to prevent spawning when the player is inside.")]
        [SerializeField] private Vector3 roomBoundsSize = new Vector3(3.8f, 3.0f, 3.8f);

        [Header("Doorway Emergence")]
        [Tooltip("Point just outside this room's doorway where emerging zombies step out into the corridor/hall.")]
        [SerializeField] private Transform doorwayExitPoint;

        [Tooltip("Optional InteractiveDoor guarding this room entrance (never spawns behind a locked manual door).")]
        [SerializeField] private InteractiveDoor associatedDoor;

        [Header("Allowed Zombie Archetypes")]
        [SerializeField] private bool allowWalkers = true;
        [SerializeField] private bool allowRunners = true;
        [SerializeField] private bool allowScreamers = true;
        [SerializeField] private bool allowBoss = false;

        [Header("Validation Settings")]
        [SerializeField] private float navSampleRadius = 1.35f;
        [SerializeField] private float spawnJitterRadius = 0.55f;

        private float _lastUsedTime = -999f;
        private int _totalSpawnsFromRoom;

        public string RoomId => roomId;
        public bool IsAvailable
        {
            get => isAvailable;
            set => isAvailable = value;
        }
        public Transform DoorwayExitTransform => doorwayExitPoint;
        public InteractiveDoor AssociatedDoor => associatedDoor;
        public Vector3 DoorwayExitPosition => doorwayExitPoint != null
            ? doorwayExitPoint.position
            : transform.position + transform.forward * 2.0f;
        public float LastUsedTime => _lastUsedTime;
        public int TotalSpawnsFromRoom => _totalSpawnsFromRoom;

        public void Configure(
            string id,
            Vector3 boundsCenterWorld,
            Vector3 boundsSize,
            Transform exitPoint,
            InteractiveDoor door = null,
            bool walkers = true,
            bool runners = true,
            bool screamers = true,
            bool boss = false)
        {
            roomId = id;
            roomBoundsLocalCenter = transform.InverseTransformPoint(boundsCenterWorld);
            roomBoundsSize = boundsSize;
            doorwayExitPoint = exitPoint;
            associatedDoor = door;
            allowWalkers = walkers;
            allowRunners = runners;
            allowScreamers = screamers;
            allowBoss = boss;
            isAvailable = true;
        }

        public bool SupportsArchetype(EnemyArchetype archetype)
        {
            switch (archetype)
            {
                case EnemyArchetype.Walker: return allowWalkers;
                case EnemyArchetype.Runner: return allowRunners;
                case EnemyArchetype.Screamer: return allowScreamers;
                case EnemyArchetype.ProctorBoss: return allowBoss;
                default: return allowWalkers;
            }
        }

        /// <summary>True if the room's associated door is a locked exterior door or an unopened manual [E] spawn door.</summary>
        public bool IsBlockedByClosedManualDoor()
        {
            if (associatedDoor == null) return false;
            if (associatedDoor.Behavior == DoorBehavior.LockedExteriorDoor) return true;
            if (associatedDoor.RequireInteractKey && !associatedDoor.IsOpen) return true;
            return false;
        }

        /// <summary>Returns world-space Bounds of this room volume.</summary>
        public Bounds GetWorldRoomBounds()
        {
            return new Bounds(transform.TransformPoint(roomBoundsLocalCenter), roomBoundsSize);
        }

        /// <summary>True when the player is inside or immediately hugging the threshold of this room.</summary>
        public bool IsPlayerInsideRoom(Vector3 playerPos, float margin = 0.65f)
        {
            Bounds b = GetWorldRoomBounds();
            b.Expand(new Vector3(margin * 2f, 1.0f, margin * 2f));
            return b.Contains(playerPos);
        }

        /// <summary>
        /// Samples a guaranteed valid NavMesh position inside this room (never inside walls/furniture/other zombies)
        /// oriented cleanly toward the doorway exit.
        /// </summary>
        public bool TryGetValidNavMeshSpawn(out Vector3 spawnPos, out Quaternion spawnRot, LayerMask enemyMask)
        {
            Bounds roomBounds = GetWorldRoomBounds();
            Vector3 exitPos = DoorwayExitPosition;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector3 candidate = transform.position;
                if (attempt > 0)
                {
                    float angle = (attempt * 67f + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
                    float dist = Random.Range(0.25f, spawnJitterRadius);
                    candidate += new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                }

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, navSampleRadius, NavMesh.AllAreas))
                    continue;

                // Ensure sampled point stays inside the room's floor footprint (never outside map or in another room)
                if (Mathf.Abs(hit.position.x - roomBounds.center.x) > roomBounds.extents.x + 0.35f ||
                    Mathf.Abs(hit.position.z - roomBounds.center.z) > roomBounds.extents.z + 0.35f)
                    continue;

                // Prevent stacking two zombies on the exact same spot inside a room
                if (enemyMask.value != 0)
                {
                    Vector3 capBot = hit.position + Vector3.up * 0.45f;
                    Vector3 capTop = hit.position + Vector3.up * 1.55f;
                    if (Physics.CheckCapsule(capBot, capTop, 0.34f, enemyMask, QueryTriggerInteraction.Ignore))
                        continue;
                }

                spawnPos = hit.position;
                Vector3 toDoor = exitPos - spawnPos;
                toDoor.y = 0f;
                spawnRot = toDoor.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(toDoor.normalized, Vector3.up)
                    : transform.rotation;
                return true;
            }

            spawnPos = transform.position;
            spawnRot = transform.rotation;
            return false;
        }

        public void MarkUsed()
        {
            _lastUsedTime = Time.time;
            _totalSpawnsFromRoom++;
        }

        private void OnDrawGizmosSelected()
        {
            Bounds b = GetWorldRoomBounds();
            Gizmos.color = isAvailable ? new Color(0.2f, 0.9f, 0.45f, 0.28f) : new Color(0.9f, 0.25f, 0.25f, 0.25f);
            Gizmos.DrawCube(b.center, b.size);
            Gizmos.color = new Color(0.25f, 0.95f, 0.5f, 0.9f);
            Gizmos.DrawWireCube(b.center, b.size);

            if (doorwayExitPoint != null)
            {
                Gizmos.color = new Color(1f, 0.72f, 0.2f, 0.95f);
                Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, doorwayExitPoint.position + Vector3.up * 0.5f);
                Gizmos.DrawWireSphere(doorwayExitPoint.position + Vector3.up * 0.5f, 0.28f);
            }
        }
    }
}
