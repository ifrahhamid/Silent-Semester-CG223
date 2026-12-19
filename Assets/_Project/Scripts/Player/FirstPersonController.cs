using SilentSemester.Combat;
using SilentSemester.Systems.Persistence;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSemester.Player
{
    /// <summary>
    /// Responsive First-Person character controller using Unity's CharacterController
    /// and New Input System (WASD/Arrows to move, Left Shift to sprint, Mouse to look).
    /// Drives a CameraPivot transform at eye height that Cinemachine follows smoothly.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [Tooltip("Standard walking speed in meters per second.")]
        [SerializeField] private float walkSpeed = 4.2f;

        [Tooltip("Sprinting speed when holding Left Shift.")]
        [SerializeField] private float sprintSpeed = 6.5f;

        [Tooltip("Downward gravity acceleration to keep the player grounded.")]
        [SerializeField] private float gravity = -20f;

        [Header("Mouse Look Settings")]
        [Tooltip("Child transform at eye height (~1.62m) rotated vertically and tracked by Cinemachine.")]
        [SerializeField] private Transform cameraPivot;

        [Tooltip("Mouse look sensitivity multiplier.")]
        [SerializeField] private float mouseSensitivity = 0.14f;

        [Tooltip("Maximum upward and downward camera pitch in degrees.")]
        [SerializeField] private float maxPitchAngle = 80f;

        [Header("Headbob Feedback")]
        [SerializeField] private bool enableHeadbob = true;
        [SerializeField] private float bobFrequency = 9f;
        [SerializeField] private float bobAmplitude = 0.04f;

        private CharacterController _controller;
        private Health _health;
        private InputAction _moveAction;

        private float _pitch;
        private float _verticalVelocity;
        private float _defaultPivotY = 1.62f;
        private float _bobTimer;
        private float _speedBonus;
        private float _stamina = 1f;
        private Vector3 _lastSafeGroundedPos;
        private bool _hasSafePos;

        /// <summary>Transform at eye level tracked by the First-Person Cinemachine camera.</summary>
        public Transform CameraPivot => cameraPivot;

        /// <summary>Normalized stamina from 0 to 1 for the tactical HUD stamina bar.</summary>
        public float NormalizedStamina => _stamina;

        /// <summary>Applies movement speed bonus from Shop Speed upgrades.</summary>
        public void SetSpeedBonus(float bonusMetersPerSec) => _speedBonus = Mathf.Max(0f, bonusMetersPerSec);

        /// <summary>Allows UI screens (Settings/Pause) to adjust mouse sensitivity live.</summary>
        public void SetMouseSensitivity(float sensitivity) => mouseSensitivity = Mathf.Clamp(sensitivity, 0.03f, 0.6f);

        public void SetHeadbobEnabled(bool enabled) => enableHeadbob = enabled;

        public void ApplySavedSettings()
        {
            mouseSensitivity = SaveManager.MouseSensitivity;
            enableHeadbob = SaveManager.HeadbobEnabled;
            var cm = FindFirstObjectByType<CinemachineCamera>();
            if (cm != null) cm.Lens.FieldOfView = SaveManager.FieldOfView;
            if (Camera.main != null) Camera.main.fieldOfView = SaveManager.FieldOfView;
        }

        /// <summary>True when the player is holding Sprint while moving.</summary>
        public bool IsSprinting { get; private set; }

        /// <summary>True when horizontal movement input is active.</summary>
        public bool IsMoving { get; private set; }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _health = GetComponent<Health>();

            if (cameraPivot == null)
            {
                cameraPivot = transform.Find("CameraPivot");
            }

            if (cameraPivot != null)
            {
                _defaultPivotY = cameraPivot.localPosition.y;
            }

            // Self-contained WASD + Arrow keys movement binding via New Input System.
            _moveAction = new InputAction("FPSMove", InputActionType.Value);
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
            if (_health != null)
            {
                _health.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            if (_health != null)
            {
                _health.OnDied -= HandlePlayerDied;
            }
            UnlockCursor();
        }

        private void OnDestroy()
        {
            _moveAction?.Dispose();
        }

        private void Start()
        {
            _lastSafeGroundedPos = transform.position;
            _hasSafePos = true;
            ApplySavedSettings();
            LockCursor();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
                return;

            if (_health != null && _health.IsDead)
            {
                IsMoving = false;
                IsSprinting = false;
                return;
            }

            HandleCursorToggle();
            HandleMouseLook();
            HandleMovement();
            CheckFallRecovery();
        }

        /// <summary>
        /// Safety net: if the player ever slips off an edge below Y = -1.5m,
        /// immediately returns them to their last safe grounded position.
        /// </summary>
        private void CheckFallRecovery()
        {
            if (_controller.isGrounded && transform.position.y > -0.25f)
            {
                _lastSafeGroundedPos = transform.position;
                _hasSafePos = true;
            }
            else if (_hasSafePos && transform.position.y < -1.5f)
            {
                _controller.enabled = false;
                transform.position = _lastSafeGroundedPos + Vector3.up * 0.25f;
                _verticalVelocity = 0f;
                _controller.enabled = true;
            }
        }

        /// <summary>
        /// Press Escape to free the mouse cursor; left-click back into the game to re-lock it.
        /// </summary>
        private void HandleCursorToggle()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UnlockCursor();
            }
            else if (Cursor.lockState != CursorLockMode.Locked &&
                     Mouse.current != null &&
                     Mouse.current.leftButton.wasPressedThisFrame)
            {
                LockCursor();
            }
        }

        private void HandleMouseLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked || Mouse.current == null)
                return;

            Vector2 delta = Mouse.current.delta.ReadValue();
            float yawDelta = delta.x * mouseSensitivity;
            float pitchDelta = delta.y * mouseSensitivity;

            // Rotate player body horizontally (Yaw) and CameraPivot vertically (Pitch).
            transform.Rotate(Vector3.up * yawDelta, Space.Self);

            _pitch = Mathf.Clamp(_pitch - pitchDelta, -maxPitchAngle, maxPitchAngle);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleMovement()
        {
            Vector2 input = _moveAction.ReadValue<Vector2>();
            Vector3 moveDir = transform.right * input.x + transform.forward * input.y;
            moveDir = Vector3.ClampMagnitude(moveDir, 1f);

            IsMoving = moveDir.sqrMagnitude > 0.01f;
            bool sprintPressed = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
            bool canSprint = _stamina > 0.05f;
            IsSprinting = IsMoving && sprintPressed && input.y > 0.1f && canSprint;

            if (IsSprinting)
                _stamina = Mathf.Max(0f, _stamina - 0.28f * Time.deltaTime);
            else
                _stamina = Mathf.Min(1f, _stamina + 0.22f * Time.deltaTime);

            float speed = (IsSprinting ? sprintSpeed : walkSpeed) + _speedBonus;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = moveDir * speed;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);

            UpdateHeadbob();
        }

        private void UpdateHeadbob()
        {
            if (!enableHeadbob || cameraPivot == null)
                return;

            Vector3 pos = cameraPivot.localPosition;
            if (IsMoving && _controller.isGrounded)
            {
                float freq = IsSprinting ? bobFrequency * 1.35f : bobFrequency;
                float amp = IsSprinting ? bobAmplitude * 1.35f : bobAmplitude;
                _bobTimer += Time.deltaTime * freq;
                pos.y = _defaultPivotY + Mathf.Sin(_bobTimer) * amp;
            }
            else
            {
                _bobTimer = 0f;
                pos.y = Mathf.Lerp(pos.y, _defaultPivotY, Time.deltaTime * 10f);
            }
            cameraPivot.localPosition = pos;
        }

        private void HandlePlayerDied()
        {
            UnlockCursor();
        }

        public static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
