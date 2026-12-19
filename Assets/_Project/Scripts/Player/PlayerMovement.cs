using SilentSemester.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSemester.Player
{
    /// <summary>
    /// Handles third-person keyboard movement (WASD / Arrow keys) using Unity's
    /// CharacterController and New Input System. Rotates smoothly toward either
    /// an active auto-aim target or the current movement direction.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Movement Settings")]
        [Tooltip("Horizontal movement speed in meters per second.")]
        [SerializeField] private float moveSpeed = 5.5f;

        [Tooltip("How fast the character turns toward movement or aim direction (degrees/sec).")]
        [SerializeField] private float rotationSpeed = 720f;

        [Tooltip("Downward gravity acceleration to keep the player grounded.")]
        [SerializeField] private float gravity = -20f;

        [Header("References")]
        [Tooltip("Optional camera transform used to align movement with the screen view. Defaults to Camera.main.")]
        [SerializeField] private Transform cameraTransform;

        private CharacterController _controller;
        private Health _health;
        private InputAction _moveAction;
        private float _verticalVelocity;

        /// <summary>
        /// Optional transform set by AutoWeapon so the player faces the zombie being shot.
        /// When null, the player faces their movement direction.
        /// </summary>
        public Transform OverrideLookTarget { get; set; }

        /// <summary>True while the player is providing movement input.</summary>
        public bool IsMoving { get; private set; }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _health = GetComponent<Health>();

            // Create a self-contained 2D Vector input action bound to WASD and Arrow keys
            // using Unity's New Input System (no manual wiring needed to start testing).
            _moveAction = new InputAction("Move", InputActionType.Value);
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
        }

        private void OnEnable()
        {
            _moveAction?.Enable();
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
        }

        private void OnDestroy()
        {
            _moveAction?.Dispose();
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Update()
        {
            // Stop movement if the player has died.
            if (_health != null && _health.IsDead)
            {
                IsMoving = false;
                return;
            }

            Vector2 input = _moveAction.ReadValue<Vector2>();
            Vector3 moveDirection = GetCameraRelativeDirection(input);
            IsMoving = moveDirection.sqrMagnitude > 0.01f;

            // Apply horizontal velocity and gravity so the player stays on the corridor floor.
            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = moveDirection * moveSpeed;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);

            UpdateRotation(moveDirection);
        }

        /// <summary>
        /// Converts 2D WASD input into a horizontal world direction aligned with the camera.
        /// </summary>
        private Vector3 GetCameraRelativeDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.001f)
                return Vector3.zero;

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;

            if (cameraTransform != null)
            {
                forward = cameraTransform.forward;
                forward.y = 0f;
                forward.Normalize();

                right = cameraTransform.right;
                right.y = 0f;
                right.Normalize();
            }

            Vector3 direction = forward * input.y + right * input.x;
            return Vector3.ClampMagnitude(direction, 1f);
        }

        /// <summary>
        /// Faces the current auto-aim target if locked on; otherwise faces the movement direction.
        /// </summary>
        private void UpdateRotation(Vector3 moveDirection)
        {
            Vector3 lookDirection = Vector3.zero;

            if (OverrideLookTarget != null)
            {
                lookDirection = OverrideLookTarget.position - transform.position;
                lookDirection.y = 0f;
            }
            else if (moveDirection.sqrMagnitude > 0.01f)
            {
                lookDirection = moveDirection;
            }

            if (lookDirection.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    rotationSpeed * Time.deltaTime);
            }
        }
    }
}
