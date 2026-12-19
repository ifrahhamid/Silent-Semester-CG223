using SilentSemester.Core;
using SilentSemester.Enemies;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Persistence;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSemester.Environment
{
    public enum DoorBehavior
    {
        /// <summary>Connects two real playable rooms; swings open smoothly when approached (or on [E] if requireInteractKey is set).</summary>
        PassableRoomDoor,
        /// <summary>Emergency Exit door; stays locked until the level objective is ready, then swings open to exit.</summary>
        LevelExitDoor,
        /// <summary>Outer building door with no room beyond; stays firmly locked closed so it never opens into void.</summary>
        LockedExteriorDoor
    }

    /// <summary>
    /// Attached to campus door leaves (PF_SM_Door_*).
    /// - Spawn room doors use requireInteractKey = true so the player opens them manually with [E]
    ///   (never swinging open on spawn!).
    /// - Regular connecting room doors open smoothly at close range (1.65m) using zero-GC EnemyController.ActiveEnemies.
    /// - Emergency Exit doors stay locked until the level objective is completed.
    /// </summary>
    public class InteractiveDoor : MonoBehaviour
    {
        [SerializeField] private DoorBehavior behavior = DoorBehavior.PassableRoomDoor;

        [Tooltip("When true (e.g. player's starting dorm door), stays closed until the player presses [E].")]
        [SerializeField] private bool requireInteractKey = false;

        [Tooltip("Distance at which a passable door opens or accepts [E].")]
        [SerializeField] private float openDistance = 1.75f;

        [Tooltip("Degrees to swing open around World Y.")]
        [SerializeField] private float openAngle = 88f;

        [Tooltip("Optional resting cracked-ajar angle (e.g. 22 deg) for eerie horror dorm doors; 0 = fully closed.")]
        [SerializeField] private float restingAjarAngle = 0f;

        [SerializeField] private float swingSpeed = 6f;

        [Tooltip("Optional NavMeshLink enabled only while this spawn door is opened so zombies enter once unlocked.")]
        [SerializeField] private NavMeshLink dynamicNavLink;

        private Quaternion _closedRotation;
        private Quaternion _openRotation;
        private Collider[] _colliders;
        private AudioSource _doorAudio;
        private Transform _player;
        private bool _isOpen;
        private bool _manualOpenState;
        private float _nextPromptTime;

        public DoorBehavior Behavior => behavior;
        public bool RequireInteractKey => requireInteractKey;
        public bool IsOpen => _isOpen;

        public void Configure(DoorBehavior doorBehavior, float customOpenAngle = 88f, bool manualInteract = false, NavMeshLink navLink = null, float ajarAngle = 0f)
        {
            behavior = doorBehavior;
            openAngle = customOpenAngle;
            requireInteractKey = manualInteract;
            dynamicNavLink = navLink;
            restingAjarAngle = (doorBehavior == DoorBehavior.PassableRoomDoor && !manualInteract) ? ajarAngle : 0f;
            if (manualInteract) openDistance = 2.15f;
        }

        private void Awake()
        {
            Quaternion baseClosed = transform.localRotation;
            _closedRotation = Mathf.Abs(restingAjarAngle) > 0.5f
                ? Quaternion.Euler(0f, restingAjarAngle, 0f) * baseClosed
                : baseClosed;
            _openRotation = Quaternion.Euler(0f, openAngle, 0f) * baseClosed;
            if (Mathf.Abs(restingAjarAngle) > 0.5f)
                transform.localRotation = _closedRotation;
            _colliders = GetComponentsInChildren<Collider>(true);
            if (dynamicNavLink != null && requireInteractKey)
                dynamicNavLink.enabled = false;

            if (behavior != DoorBehavior.LockedExteriorDoor)
            {
                _doorAudio = GetComponent<AudioSource>();
                if (_doorAudio == null) _doorAudio = gameObject.AddComponent<AudioSource>();
                _doorAudio.spatialBlend = 0.9f;
                _doorAudio.rolloffMode = AudioRolloffMode.Linear;
                _doorAudio.minDistance = 2f;
                _doorAudio.maxDistance = 16f;
                _doorAudio.playOnAwake = false;
            }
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

            bool shouldBeOpen = false;

            if (requireInteractKey && behavior == DoorBehavior.PassableRoomDoor)
            {
                if (_player != null && Vector3.Distance(transform.position, _player.position) <= openDistance)
                {
                    if (!_manualOpenState && Time.time >= _nextPromptTime)
                    {
                        _nextPromptTime = Time.time + 4.0f;
                        EconomyManager.Instance?.NotifyToast("PRESS [E] TO OPEN DOOR");
                    }

                    if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    {
                        _manualOpenState = !_manualOpenState;
                        AudioManager.Instance?.PlayUiClick();
                    }
                }
                shouldBeOpen = _manualOpenState;
            }
            else
            {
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
                                shouldBeOpen = true;
                            }
                            else if (playerDist <= 2.0f && Time.time >= _nextPromptTime)
                            {
                                _nextPromptTime = Time.time + 3.5f;
                                EconomyManager.Instance?.NotifyToast("EXIT LOCKED — COMPLETE THE LEVEL OBJECTIVE FIRST!");
                            }
                        }
                        else
                        {
                            shouldBeOpen = true;
                        }
                    }
                }

                // Zero-GC check against active roaming enemies (no FindObjectsByType allocation!)
                if (!shouldBeOpen && behavior == DoorBehavior.PassableRoomDoor)
                {
                    var activeEnemies = EnemyController.ActiveEnemies;
                    float openDistSqr = openDistance * openDistance;
                    for (int i = 0; i < activeEnemies.Count; i++)
                    {
                        var e = activeEnemies[i];
                        if (e != null && !e.IsDead && (transform.position - e.transform.position).sqrMagnitude <= openDistSqr)
                        {
                            shouldBeOpen = true;
                            break;
                        }
                    }
                }
            }

            if (shouldBeOpen != _isOpen)
            {
                _isOpen = shouldBeOpen;
                for (int i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null) _colliders[i].enabled = !_isOpen;
                }
                if (dynamicNavLink != null && requireInteractKey)
                    dynamicNavLink.enabled = _isOpen;

                if (_doorAudio != null)
                {
                    float vol = 0.45f * SaveManager.SfxVolume;
                    if (vol > 0.005f)
                    {
                        _doorAudio.pitch = _isOpen ? Random.Range(0.95f, 1.08f) : Random.Range(0.78f, 0.88f);
                        _doorAudio.PlayOneShot(ProceduralSfx.GetDoorCreak(), vol);
                    }
                }
            }

            Quaternion target = _isOpen ? _openRotation : _closedRotation;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, target, Time.deltaTime * swingSpeed);
        }
    }
}
