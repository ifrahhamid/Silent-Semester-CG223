using SilentSemester.Combat;
using SilentSemester.Systems;
using SilentSemester.Systems.Persistence;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSemester.Player
{
    /// <summary>
    /// Responsive First-Person character controller using Unity's CharacterController
    /// and New Input System (WASD/Arrows to move, Left Shift to sprint, C/Ctrl to crouch, Mouse to look).
    /// Drives a CameraPivot transform at eye height that Cinemachine follows smoothly, plus surface-aware footsteps
    /// and player damage audio/camera punch feedback.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [Tooltip("Standard walking speed in meters per second.")]
        [SerializeField] private float walkSpeed = 4.2f;

        [Tooltip("Sprinting speed when holding Left Shift.")]
        [SerializeField] private float sprintSpeed = 6.5f;

        [Tooltip("Crouched stealth movement speed.")]
        [SerializeField] private float crouchSpeed = 2.4f;

        [Tooltip("Downward gravity acceleration to keep the player grounded.")]
        [SerializeField] private float gravity = -20f;

        [Header("Crouch Settings")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.15f;
        [SerializeField] private float crouchPivotY = 1.02f;
        [SerializeField] private float crouchTransitionSpeed = 10f;

        [Header("Mouse Look Settings")]
        [Tooltip("Child transform at eye height (~1.62m) rotated vertically and tracked by Cinemachine.")]
        [SerializeField] private Transform cameraPivot;

        [Tooltip("Mouse look sensitivity multiplier.")]
        [SerializeField] private float mouseSensitivity = 0.14f;

        [Tooltip("Maximum upward and downward camera pitch in degrees.")]
        [SerializeField] private float maxPitchAngle = 80f;

        [Header("Headbob & Footstep Feedback")]
        [SerializeField] private bool enableHeadbob = true;
        [SerializeField] private float bobFrequency = 9f;
        [SerializeField] private float bobAmplitude = 0.04f;
        [SerializeField] private float walkStepInterval = 0.46f;
        [SerializeField] private float sprintStepInterval = 0.31f;
        [SerializeField] private float crouchStepInterval = 0.62f;

        private CharacterController _controller;
        private Health _health;
        private AudioSource _footstepAudio;
        private CinemachineImpulseSource _damageImpulse;
        private InputAction _moveAction;

        private float _pitch;
        private float _verticalVelocity;
        private float _defaultPivotY = 1.62f;
        private float _currentPivotBaseY = 1.62f;
        private float _bobTimer;
        private float _stepTimer;
        private float _speedBonus;
        private float _stamina = 1f;
        private bool _crouchToggled;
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

        /// <summary>True when the player is currently crouched.</summary>
        public bool IsCrouching { get; private set; }

        /// <summary>True when horizontal movement input is active.</summary>
        public bool IsMoving { get; private set; }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _health = GetComponent<Health>();
            _damageImpulse = GetComponent<CinemachineImpulseSource>();

            if (_health != null)
            {
                // Brief player invulnerability frames prevent instant deletion when surrounded.
                _health.SetInvulnerabilityDuration(0.45f);
            }

            // Dedicated 2D AudioSource for player footsteps and hurt/death vocal cues.
            _footstepAudio = gameObject.AddComponent<AudioSource>();
            _footstepAudio.spatialBlend = 0f;
            _footstepAudio.playOnAwake = false;

            if (_controller != null && _controller.height > 0.5f)
            {
                standingHeight = _controller.height;
            }

            if (cameraPivot == null)
            {
                cameraPivot = transform.Find("CameraPivot");
            }

            if (cameraPivot != null)
            {
                _defaultPivotY = cameraPivot.localPosition.y;
                _currentPivotBaseY = _defaultPivotY;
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
                _health.OnDamagedFrom += HandlePlayerDamaged;
                _health.OnDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            if (_health != null)
            {
                _health.OnDamagedFrom -= HandlePlayerDamaged;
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
            HandleCrouchInput();
            HandleMovement();
            UpdateFootsteps();
            CheckFallRecovery();
        }

        private void HandleCrouchInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.cKey.wasPressedThisFrame)
                _crouchToggled = !_crouchToggled;

            bool wantsCrouch = _crouchToggled || kb.leftCtrlKey.isPressed;

            // If trying to sprint forward, auto-uncrouch if headroom allows.
            if (wantsCrouch && kb.leftShiftKey.isPressed && IsMoving && CanStandUp())
            {
                _crouchToggled = false;
                wantsCrouch = false;
            }

            if (!wantsCrouch && IsCrouching && !CanStandUp())
                wantsCrouch = true;

            IsCrouching = wantsCrouch;

            float targetHeight = IsCrouching ? crouchHeight : standingHeight;
            if (_controller != null && Mathf.Abs(_controller.height - targetHeight) > 0.005f)
            {
                float nextH = Mathf.Lerp(_controller.height, targetHeight, Time.deltaTime * crouchTransitionSpeed);
                _controller.height = nextH;
                _controller.center = new Vector3(0f, nextH * 0.5f, 0f);
            }

            float targetPivotY = IsCrouching ? crouchPivotY : _defaultPivotY;
            _currentPivotBaseY = Mathf.Lerp(_currentPivotBaseY, targetPivotY, Time.deltaTime * crouchTransitionSpeed);
        }

        private bool CanStandUp()
        {
            if (_controller == null) return true;
            float radius = Mathf.Max(0.18f, _controller.radius * 0.85f);
            Vector3 origin = transform.position + Vector3.up * (_controller.height - radius);
            float checkDist = Mathf.Max(0.05f, standingHeight - _controller.height + 0.05f);
            int envMask = 1 << LayerMask.NameToLayer("Environment");
            if (envMask == 0) envMask = ~0;
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, checkDist, envMask, QueryTriggerInteraction.Ignore);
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
            bool canSprint = _stamina > 0.05f && !IsCrouching;
            IsSprinting = IsMoving && sprintPressed && input.y > 0.1f && canSprint;

            if (IsSprinting)
                _stamina = Mathf.Max(0f, _stamina - 0.28f * Time.deltaTime);
            else
                _stamina = Mathf.Min(1f, _stamina + 0.22f * Time.deltaTime);

            float baseSpeed = IsCrouching ? crouchSpeed : (IsSprinting ? sprintSpeed : walkSpeed);
            float speed = baseSpeed + _speedBonus;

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
            if (cameraPivot == null)
                return;

            Vector3 pos = cameraPivot.localPosition;
            if (enableHeadbob && IsMoving && _controller.isGrounded)
            {
                float freq = IsSprinting ? bobFrequency * 1.35f : (IsCrouching ? bobFrequency * 0.7f : bobFrequency);
                float amp = IsSprinting ? bobAmplitude * 1.35f : (IsCrouching ? bobAmplitude * 0.55f : bobAmplitude);
                _bobTimer += Time.deltaTime * freq;
                pos.y = _currentPivotBaseY + Mathf.Sin(_bobTimer) * amp;
            }
            else
            {
                _bobTimer = 0f;
                pos.y = Mathf.Lerp(pos.y, _currentPivotBaseY, Time.deltaTime * 10f);
            }
            cameraPivot.localPosition = pos;
        }

        private void UpdateFootsteps()
        {
            if (_footstepAudio == null || !IsMoving || !_controller.isGrounded)
            {
                _stepTimer = 0.08f;
                return;
            }

            _stepTimer -= Time.deltaTime;
            if (_stepTimer > 0f) return;

            _stepTimer = IsSprinting ? sprintStepInterval : (IsCrouching ? crouchStepInterval : walkStepInterval);

            string surfaceHint = DetectGroundSurface();
            AudioClip clip = ProceduralSfx.GetFootstep(surfaceHint);
            float vol = (IsSprinting ? 0.42f : (IsCrouching ? 0.16f : 0.28f)) * SaveManager.SfxVolume;
            if (clip != null && vol > 0.005f)
            {
                _footstepAudio.pitch = Random.Range(0.92f, 1.09f);
                _footstepAudio.PlayOneShot(clip, vol);
            }
        }

        private string DetectGroundSurface()
        {
            Vector3 origin = transform.position + Vector3.up * 0.35f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null)
                {
                    string n = hit.collider.gameObject.name;
                    var mr = hit.collider.GetComponent<Renderer>();
                    if (mr != null && mr.sharedMaterial != null)
                        n += " " + mr.sharedMaterial.name;
                    return n;
                }
            }
            return "Tile";
        }

        private void HandlePlayerDamaged(float amount, Vector3? sourcePos)
        {
            if (_footstepAudio != null)
            {
                float vol = 0.65f * SaveManager.SfxVolume;
                if (vol > 0.005f)
                {
                    _footstepAudio.pitch = Random.Range(0.95f, 1.06f);
                    _footstepAudio.PlayOneShot(ProceduralSfx.GetPlayerHurt(), vol);
                }
            }

            if (_damageImpulse != null)
            {
                _damageImpulse.GenerateImpulseWithForce(0.22f);
            }
        }

        private void HandlePlayerDied()
        {
            if (_footstepAudio != null)
            {
                float vol = 0.80f * SaveManager.SfxVolume;
                if (vol > 0.005f)
                {
                    _footstepAudio.pitch = 1f;
                    _footstepAudio.PlayOneShot(ProceduralSfx.GetPlayerDeath(), vol);
                }
            }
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
