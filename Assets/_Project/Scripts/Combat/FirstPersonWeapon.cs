using System;
using SilentSemester.Systems;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Classic First-Person weapon controller (Option B: Left-Click to shoot, F to toggle flashlight).
    /// Aims cleanly through the center screen crosshair, fires Projectile bolts from MuzzlePoint,
    /// triggers Cinemachine Impulse camera shake, flashes muzzle light, and emits gunshot noise
    /// to the Campus NoiseSystem.
    /// </summary>
    public class FirstPersonWeapon : MonoBehaviour
    {
        [Header("Weapon Stats (GDD Starting Pistol)")]
        [Tooltip("Shots per second when firing (GDD starter pistol = 2/s).")]
        [SerializeField] private float fireRate = 2.5f;

        [Tooltip("Damage dealt per shot.")]
        [SerializeField] private float damagePerShot = 10f;

        [Tooltip("Maximum raycast aim distance from center crosshair (meters).")]
        [SerializeField] private float maxAimRange = 60f;

        [Tooltip("Noise points added to the Campus Noise Meter per shot (GDD pistol = +2).")]
        [SerializeField] private float noisePerShot = 2f;

        [Tooltip("How far away zombies can hear a gunshot (meters).")]
        [SerializeField] private float gunshotHearingRadius = 24f;

        [Header("Scene & Prefab References")]
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform weaponVisualRoot;
        [SerializeField] private Projectile projectilePrefab;
        [SerializeField] private Light muzzleFlashLight;
        [SerializeField] private Light flashlight;
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private LayerMask hitLayers;

        [Header("Visual Recoil Settings")]
        [SerializeField] private float kickbackDistance = 0.06f;
        [SerializeField] private float kickbackReturnSpeed = 14f;
        [SerializeField] private float muzzleFlashDuration = 0.045f;
        [SerializeField] private float impulseForce = 0.18f;

        private Health _playerHealth;
        private float _nextFireTime;
        private float _muzzleFlashTimer;
        private Vector3 _weaponRestLocalPos;

        /// <summary>Fired whenever a shot is fired (used by HUD crosshair feedback).</summary>
        public event Action OnShotFired;

        private void Awake()
        {
            _playerHealth = GetComponent<Health>();

            if (impulseSource == null)
            {
                impulseSource = GetComponent<CinemachineImpulseSource>();
            }

            if (weaponVisualRoot != null)
            {
                _weaponRestLocalPos = weaponVisualRoot.localPosition;
            }

            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = false;
            }
        }

        private void Start()
        {
            if (aimCamera == null)
            {
                aimCamera = Camera.main;
            }
        }

        private void Update()
        {
            UpdateVisualFeedback();

            if (_playerHealth != null && _playerHealth.IsDead)
                return;

            HandleFlashlightToggle();
            HandleFireInput();
        }

        private void HandleFlashlightToggle()
        {
            if (flashlight != null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                flashlight.enabled = !flashlight.enabled;
            }
        }

        private void HandleFireInput()
        {
            // Only fire when cursor is locked in FPS gameplay mode.
            if (Cursor.lockState != CursorLockMode.Locked || Mouse.current == null)
                return;

            if (Mouse.current.leftButton.isPressed && Time.time >= _nextFireTime)
            {
                Fire();
                _nextFireTime = Time.time + (1f / Mathf.Max(0.1f, fireRate));
            }
        }

        /// <summary>
        /// Fires one projectile toward the exact center-crosshair world point, triggers recoil & noise.
        /// Can also be called by tests or future weapon skills.
        /// </summary>
        public void Fire()
        {
            if (projectilePrefab == null || aimCamera == null)
                return;

            // Cast from center of the screen so bullets fly accurately toward the crosshair.
            Ray centerRay = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 targetPoint = centerRay.origin + centerRay.direction * maxAimRange;
            if (Physics.Raycast(centerRay, out RaycastHit aimHit, maxAimRange, hitLayers, QueryTriggerInteraction.Ignore))
            {
                targetPoint = aimHit.point;
            }

            Vector3 spawnPos = muzzlePoint != null
                ? muzzlePoint.position
                : aimCamera.transform.position + aimCamera.transform.forward * 0.6f;

            Vector3 fireDir = (targetPoint - spawnPos).normalized;
            Projectile bullet = Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(fireDir));
            bullet.Initialize(damagePerShot, hitLayers);

            // Visual recoil + brief muzzle flash
            if (weaponVisualRoot != null)
            {
                weaponVisualRoot.localPosition = _weaponRestLocalPos - Vector3.forward * kickbackDistance;
            }

            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = true;
                _muzzleFlashTimer = muzzleFlashDuration;
            }

            // Cinemachine Impulse camera kick
            if (impulseSource != null)
            {
                impulseSource.GenerateImpulseWithForce(impulseForce);
            }

            // Emit gunshot noise to NoiseSystem
            if (NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.AddNoise(noisePerShot, transform.position, gunshotHearingRadius);
            }

            OnShotFired?.Invoke();
        }

        private void UpdateVisualFeedback()
        {
            if (weaponVisualRoot != null)
            {
                weaponVisualRoot.localPosition = Vector3.Lerp(
                    weaponVisualRoot.localPosition,
                    _weaponRestLocalPos,
                    Time.deltaTime * kickbackReturnSpeed);
            }

            if (muzzleFlashLight != null && muzzleFlashLight.enabled)
            {
                _muzzleFlashTimer -= Time.deltaTime;
                if (_muzzleFlashTimer <= 0f)
                {
                    muzzleFlashLight.enabled = false;
                }
            }
        }
    }
}
