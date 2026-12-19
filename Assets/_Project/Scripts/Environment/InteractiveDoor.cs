using UnityEngine;

namespace SilentSemester.Environment
{
    /// <summary>
    /// Attached to campus door leaves (PF_SM_Door_*).
    /// Smoothly swings doors open when the Player or a Zombie approaches so doorways
    /// never trap or block navigation between corridors and rooms.
    /// </summary>
    public class InteractiveDoor : MonoBehaviour
    {
        [Tooltip("Distance at which the door automatically swings open for the player.")]
        [SerializeField] private float openDistance = 2.8f;

        [Tooltip("Degrees to swing open around World Y.")]
        [SerializeField] private float openAngle = 88f;

        [SerializeField] private float swingSpeed = 6f;

        private Quaternion _closedRotation;
        private Quaternion _openRotation;
        private Collider[] _colliders;
        private Transform _player;
        private bool _isOpen;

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
            if (_player == null) return;

            float dist = Vector3.Distance(transform.position, _player.position);
            bool shouldBeOpen = dist <= openDistance;

            if (shouldBeOpen != _isOpen)
            {
                _isOpen = shouldBeOpen;
                // Disable solid door leaf colliders while open so player/zombies never snag on the swing arc.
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
