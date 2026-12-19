using SilentSemester.Core;
using SilentSemester.Enemies;
using SilentSemester.Systems.Economy;
using UnityEngine;

namespace SilentSemester.Environment
{
    public enum DoorBehavior
    {
        /// <summary>Connects two real playable rooms; swings open smoothly for Player and roaming Zombies.</summary>
        PassableRoomDoor,
        /// <summary>Emergency Exit door; stays locked until the level objective is ready, then swings open to exit.</summary>
        LevelExitDoor,
        /// <summary>Outer building door with no room beyond; stays firmly locked closed so it never opens into void.</summary>
        LockedExteriorDoor
    }

    /// <summary>
    /// Attached to campus door leaves (PF_SM_Door_*).
    /// Ensures every openable door leads into a real furnished room (or the unlocked Level Exit),
    /// while unused outer doors stay cleanly closed and locked.
    /// </summary>
    public class InteractiveDoor : MonoBehaviour
    {
        [SerializeField] private DoorBehavior behavior = DoorBehavior.PassableRoomDoor;

        [Tooltip("Distance at which a passable door automatically swings open.")]
        [SerializeField] private float openDistance = 2.8f;

        [Tooltip("Degrees to swing open around World Y.")]
        [SerializeField] private float openAngle = 88f;

        [SerializeField] private float swingSpeed = 6f;

        private Quaternion _closedRotation;
        private Quaternion _openRotation;
        private Collider[] _colliders;
        private Transform _player;
        private bool _isOpen;
        private float _nextLockedToastTime;

        public DoorBehavior Behavior => behavior;

        public void Configure(DoorBehavior doorBehavior, float customOpenAngle = 88f)
        {
            behavior = doorBehavior;
            openAngle = customOpenAngle;
        }

        private void Awake()
        {
            _closedRotation = transform.localRotation;
            _openRotation = Quaternion.Euler(0f, openAngle, 0f) * _closedRotation;
            _colliders = GetComponentsInChildren<Collider>(true);
        }

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }

        private void Update()
        {
            if (behavior == DoorBehavior.LockedExteriorDoor)
                return;

            bool someoneNear = false;

            if (_player != null)
            {
                float playerDist = Vector3.Distance(transform.position, _player.position);
                if (playerDist <= openDistance)
                {
                    if (behavior == DoorBehavior.LevelExitDoor)
                    {
                        bool unlocked = LevelManager.Instance == null || LevelManager.Instance.IsObjectiveReadyForExit();
                        if (unlocked)
                        {
                            someoneNear = true;
                        }
                        else if (playerDist <= 2.1f && Time.time >= _nextLockedToastTime)
                        {
                            _nextLockedToastTime = Time.time + 3.5f;
                            EconomyManager.Instance?.NotifyToast("EXIT LOCKED — COMPLETE THE LEVEL OBJECTIVE FIRST!");
                        }
                    }
                    else
                    {
                        someoneNear = true;
                    }
                }
            }

            // Allow roaming zombies to pass through real interior connecting doors too!
            if (!someoneNear && behavior == DoorBehavior.PassableRoomDoor)
            {
                var enemies = FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
                for (int i = 0; i < enemies.Length; i++)
                {
                    if (enemies[i] != null && !enemies[i].IsDead &&
                        Vector3.Distance(transform.position, enemies[i].transform.position) <= openDistance)
                    {
                        someoneNear = true;
                        break;
                    }
                }
            }

            if (someoneNear != _isOpen)
            {
                _isOpen = someoneNear;
                for (int i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null) _colliders[i].enabled = !_isOpen;
                }
            }

            Quaternion target = _isOpen ? _openRotation : _closedRotation;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, target, Time.deltaTime * swingSpeed);
        }
    }
}
