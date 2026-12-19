using System;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Data-driven First-Person weapon controller (Option B: Left-Click to fire/swing,
    /// keys 1-4 or Scroll to switch weapons, G to throw Alarm-Clock Decoy, F for flashlight).
    /// Uses WeaponData ScriptableObjects and PoolManager for zero-GC projectiles and hit VFX.
    /// </summary>
    public class FirstPersonWeapon : MonoBehaviour
    {
        [Header("Loadout (ScriptableObjects)")]
        [Tooltip("Ordered weapon slots bound to keys 1..4.")]
        [SerializeField] private WeaponData[] weapons;

        [Tooltip("When true, ignores SaveManager locks (keep false for progression: earn guns by killing zombies).")]
        [SerializeField] private bool unlockAllForTesting = false;

        [Header("Pooling & Prefabs")]
        [SerializeField] private Projectile projectilePrefab;
        [SerializeField] private GameObject hitSparkPrefab;
        [SerializeField] private AlarmClockDecoy decoyPrefab;
        [SerializeField] private int projectilePrewarmCount = 24;
        [SerializeField] private int sparkPrewarmCount = 16;

        [Header("Decoy Throw (G Key)")]
        [SerializeField] private float decoyThrowSpeed = 9.5f;
        [SerializeField] private float decoyCooldown = 10f;

        [Header("Scene References")]
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform weaponVisualRoot;
        [SerializeField] private Light muzzleFlashLight;
        [SerializeField] private Light flashlight;
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private LayerMask hitLayers;

        [Header("Visual Recoil / Swing Feedback")]
        [SerializeField] private float kickbackReturnSpeed = 14f;
        [SerializeField] private float muzzleFlashDuration = 0.045f;

        private Health _playerHealth;
        private AudioSource _audioSource;
        private GameObject _activeViewModel;
        private GameObject _fallbackPlaceholderModel;

        private int _currentIndex;
        private float _nextFireTime;
        private float _nextDecoyTime;
        private float _muzzleFlashTimer;
        private Vector3 _weaponRestLocalPos;
        private Quaternion _weaponRestLocalRot;
        private float _swingOffsetAngle;
        private float _damageMultiplier = 1f;
        private float _fireRateMultiplier = 1f;

        /// <summary>All configured WeaponData assets in slot order (used by Shop UI).</summary>
        public WeaponData[] Weapons => weapons;

        /// <summary>Applies Shop upgrade multipliers for weapon damage and fire rate.</summary>
        public void SetUpgradeMultipliers(float damageMult, float fireRateMult)
        {
            _damageMultiplier = Mathf.Max(0.25f, damageMult);
            _fireRateMultiplier = Mathf.Max(0.25f, fireRateMult);
        }

        /// <summary>Currently equipped WeaponData ScriptableObject.</summary>
        public WeaponData CurrentWeapon => (weapons != null && weapons.Length > 0) ? weapons[_currentIndex] : null;

        /// <summary>1-based slot index of the equipped weapon.</summary>
        public int CurrentSlotNumber => _currentIndex + 1;

        /// <summary>Remaining seconds until the Alarm-Clock Decoy can be thrown again.</summary>
        public float DecoyCooldownRemaining => Mathf.Max(0f, _nextDecoyTime - Time.time);

        /// <summary>Fired whenever the weapon fires or swings (used by HUD crosshair feedback).</summary>
        public event Action OnShotFired;

        /// <summary>Fired whenever the equipped weapon changes: (weaponData, 1-based slot).</summary>
        public event Action<WeaponData, int> OnWeaponChanged;

        private void Awake()
        {
            _playerHealth = GetComponent<Health>();

            if (impulseSource == null)
                impulseSource = GetComponent<CinemachineImpulseSource>();

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.spatialBlend = 0f;
                _audioSource.volume = 0.55f;
            }

            if (weaponVisualRoot != null)
            {
                _weaponRestLocalPos = weaponVisualRoot.localPosition;
                _weaponRestLocalRot = weaponVisualRoot.localRotation;

                // Keep the original placeholder child (if any) as fallback when a WeaponData has no custom FBX yet.
                Transform fallback = weaponVisualRoot.Find("Placeholder_Gun");
                if (fallback != null)
                    _fallbackPlaceholderModel = fallback.gameObject;
            }

            if (muzzleFlashLight != null)
                muzzleFlashLight.enabled = false;
        }

        private void Start()
        {
            if (aimCamera == null)
                aimCamera = Camera.main;

            // Prewarm pools for zero runtime allocation spikes during combat.
            if (PoolManager.Instance != null)
            {
                if (projectilePrefab != null) PoolManager.Instance.Prewarm(projectilePrefab.gameObject, projectilePrewarmCount);
                if (hitSparkPrefab != null) PoolManager.Instance.Prewarm(hitSparkPrefab, sparkPrewarmCount);
                if (decoyPrefab != null) PoolManager.Instance.Prewarm(decoyPrefab.gameObject, 3);
            }

            if (weapons != null && weapons.Length > 0)
            {
                // Always start on the first unlocked slot (Slot 1: Cricket Bat).
                int startSlot = 0;
                for (int i = 0; i < weapons.Length; i++)
                {
                    if (CanEquip(i)) { startSlot = i; break; }
                }
                EquipWeapon(startSlot);
            }

            if (EconomyManager.Instance != null)
                EconomyManager.Instance.OnWeaponUnlocked += HandleWeaponUnlocked;
        }

        private void OnDestroy()
        {
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.OnWeaponUnlocked -= HandleWeaponUnlocked;
        }

        private void HandleWeaponUnlocked(string unlockedWeaponId)
        {
            if (weapons == null || string.IsNullOrEmpty(unlockedWeaponId)) return;
            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i] != null && weapons[i].weaponId == unlockedWeaponId)
                {
                    // Auto-equip newly earned firearm so the player immediately feels their kill progression!
                    EquipWeapon(i);
                    break;
                }
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
                return;

            UpdateVisualFeedback();

            if (_playerHealth != null && _playerHealth.IsDead)
                return;

            HandleFlashlightToggle();
            HandleWeaponSwitchInput();
            HandleDecoyInput();
            HandleFireInput();
        }

        private void HandleFlashlightToggle()
        {
            if (flashlight != null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                flashlight.enabled = !flashlight.enabled;
            }
        }

        private void HandleWeaponSwitchInput()
        {
            if (weapons == null || weapons.Length == 0)
                return;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) EquipWeapon(0);
                else if (Keyboard.current.digit2Key.wasPressedThisFrame) EquipWeapon(1);
                else if (Keyboard.current.digit3Key.wasPressedThisFrame) EquipWeapon(2);
                else if (Keyboard.current.digit4Key.wasPressedThisFrame) EquipWeapon(3);
            }

            if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (scrollY > 0.1f) CycleWeapon(1);
                else if (scrollY < -0.1f) CycleWeapon(-1);
            }
        }

        private void CycleWeapon(int delta)
        {
            int len = weapons.Length;
            for (int step = 1; step <= len; step++)
            {
                int candidate = (_currentIndex + delta * step + len * 4) % len;
                if (CanEquip(candidate))
                {
                    EquipWeapon(candidate);
                    return;
                }
            }
        }

        /// <summary>Returns true if this weapon slot is both unlocked AND allowed on the current level tier.</summary>
        public bool IsWeaponAvailableInCurrentLevel(int index)
        {
            if (weapons == null || index < 0 || index >= weapons.Length || weapons[index] == null)
                return false;
            if (unlockAllForTesting) return true;

            int curLevel = Core.LevelManager.Instance != null && Core.LevelManager.Instance.CurrentLevel != null
                ? Core.LevelManager.Instance.CurrentLevel.levelNumber
                : SaveManager.SelectedLevelNumber;

            // Level 1: strictly Bat [1] & Pistol [2] (max slot index 1)
            if (curLevel <= 1 && index >= 2) return false;
            // Level 2: strictly first 3 weapons: Bat [1], Pistol [2], Micro SMG [3] (max slot index 2)
            if (curLevel == 2 && index >= 3) return false;

            return SaveManager.IsWeaponUnlocked(weapons[index].weaponId, weapons[index].unlockedByDefault);
        }

        private bool CanEquip(int index) => IsWeaponAvailableInCurrentLevel(index);

        /// <summary>
        /// Equips the requested weapon slot if unlocked, swaps its 3D model, and notifies the HUD.
        /// </summary>
        public bool EquipWeapon(int index)
        {
            if (weapons == null || index < 0 || index >= weapons.Length || weapons[index] == null)
                return false;

            if (!CanEquip(index))
            {
                EconomyManager.Instance?.NotifyToast($"{weapons[index].displayName.ToUpperInvariant()} LOCKED — KILL ZOMBIES OR OPEN SHOP [B]");
                return false;
            }

            _currentIndex = index;
            WeaponData w = weapons[_currentIndex];
            RebuildViewModel(w);
            OnWeaponChanged?.Invoke(w, CurrentSlotNumber);
            return true;
        }

        private void RebuildViewModel(WeaponData w)
        {
            if (_activeViewModel != null)
            {
                Destroy(_activeViewModel);
                _activeViewModel = null;
            }

            if (weaponVisualRoot == null)
                return;

            if (w.viewModelPrefab != null)
            {
                if (_fallbackPlaceholderModel != null)
                    _fallbackPlaceholderModel.SetActive(false);

                _activeViewModel = Instantiate(w.viewModelPrefab, weaponVisualRoot);
                _activeViewModel.name = "Equipped_" + w.weaponId;
                _activeViewModel.transform.localPosition = w.viewModelOffset;
                _activeViewModel.transform.localRotation = Quaternion.Euler(w.viewModelEuler);
                _activeViewModel.transform.localScale = w.viewModelScale;

                // Disable any colliders or spin/bob scripts on held first-person viewmodels.
                foreach (var col in _activeViewModel.GetComponentsInChildren<Collider>(true))
                    col.enabled = false;
                foreach (var rot in _activeViewModel.GetComponentsInChildren<SilentSemester.Environment.SSRotator>(true))
                    rot.enabled = false;
                foreach (var bob in _activeViewModel.GetComponentsInChildren<SilentSemester.Environment.SSBobber>(true))
                    bob.enabled = false;
            }
            else if (_fallbackPlaceholderModel != null)
            {
                _fallbackPlaceholderModel.SetActive(true);
                _fallbackPlaceholderModel.transform.localScale = w.viewModelScale;
            }
        }

        private void HandleDecoyInput()
        {
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            {
                ThrowDecoy();
            }
        }

        /// <summary>
        /// Throws a Rigidbody Alarm-Clock Decoy forward to lure zombies away from the player.
        /// </summary>
        public bool ThrowDecoy()
        {
            if (decoyPrefab == null || aimCamera == null || Time.time < _nextDecoyTime)
                return false;

            _nextDecoyTime = Time.time + decoyCooldown;

            Vector3 spawnPos = aimCamera.transform.position + aimCamera.transform.forward * 0.75f - aimCamera.transform.up * 0.15f;
            AlarmClockDecoy decoy = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(decoyPrefab, spawnPos, Quaternion.identity)
                : Instantiate(decoyPrefab, spawnPos, Quaternion.identity);

            Vector3 throwVel = aimCamera.transform.forward * decoyThrowSpeed + Vector3.up * 2.2f;
            decoy.Throw(throwVel);
            return true;
        }

        private void HandleFireInput()
        {
            if (Cursor.lockState != CursorLockMode.Locked || Mouse.current == null)
                return;

            WeaponData w = CurrentWeapon;
            if (w == null)
                return;

            if (Mouse.current.leftButton.isPressed && Time.time >= _nextFireTime)
            {
                Fire();
                float effectiveRate = Mathf.Max(0.1f, w.fireRate * _fireRateMultiplier);
                _nextFireTime = Time.time + (1f / effectiveRate);
            }
        }

        /// <summary>
        /// Executes one attack with the currently equipped WeaponData (Firearm or Silent Melee).
        /// </summary>
        public void Fire()
        {
            WeaponData w = CurrentWeapon;
            if (w == null || aimCamera == null)
                return;

            if (w.weaponKind == WeaponKind.Melee)
            {
                PerformMeleeSwing(w);
            }
            else
            {
                PerformFirearmShot(w);
            }

            if (impulseSource != null && w.impulseForce > 0f)
            {
                impulseSource.GenerateImpulseWithForce(w.impulseForce);
            }

            if (w.noisePerShot > 0f && NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.AddNoise(w.noisePerShot, transform.position, w.hearingRadius);
            }

            OnShotFired?.Invoke();
        }

        private void PerformFirearmShot(WeaponData w)
        {
            if (projectilePrefab == null)
                return;

            Ray centerRay = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 targetPoint = centerRay.origin + centerRay.direction * w.range;
            if (Physics.Raycast(centerRay, out RaycastHit aimHit, w.range, hitLayers, QueryTriggerInteraction.Ignore))
            {
                targetPoint = aimHit.point;
            }

            Vector3 spawnPos = muzzlePoint != null
                ? muzzlePoint.position
                : aimCamera.transform.position + aimCamera.transform.forward * 0.6f;

            Vector3 fireDir = (targetPoint - spawnPos).normalized;
            if (w.spreadDegrees > 0.01f)
            {
                Quaternion spread = Quaternion.Euler(
                    UnityEngine.Random.Range(-w.spreadDegrees, w.spreadDegrees),
                    UnityEngine.Random.Range(-w.spreadDegrees, w.spreadDegrees),
                    0f);
                fireDir = (spread * fireDir).normalized;
            }

            Projectile bullet = PoolManager.Instance != null
                ? PoolManager.Instance.Spawn(projectilePrefab, spawnPos, Quaternion.LookRotation(fireDir))
                : Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(fireDir));

            bullet.Initialize(w.damage * _damageMultiplier, hitLayers, hitSparkPrefab);

            if (weaponVisualRoot != null)
            {
                weaponVisualRoot.localPosition = _weaponRestLocalPos - Vector3.forward * w.visualKick;
            }

            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.color = w.muzzleColor;
                muzzleFlashLight.enabled = true;
                _muzzleFlashTimer = muzzleFlashDuration;
            }

            AudioClip clip = w.fireClip != null ? w.fireClip : ProceduralSfx.GetGunshot(w.synthPitch);
            if (_audioSource != null && clip != null)
            {
                _audioSource.PlayOneShot(clip);
            }
        }

        private void PerformMeleeSwing(WeaponData w)
        {
            _swingOffsetAngle = w.visualKick > 1f ? w.visualKick : 55f;

            AudioClip clip = w.fireClip != null ? w.fireClip : ProceduralSfx.GetMeleeSwing();
            if (_audioSource != null && clip != null)
            {
                _audioSource.PlayOneShot(clip);
            }

            // Silent melee sweep straight ahead from camera eye.
            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.SphereCast(ray, w.meleeRadius, out RaycastHit hit, w.range, enemyLayer, QueryTriggerInteraction.Ignore))
            {
                Health targetHealth = hit.collider.GetComponentInParent<Health>();
                if (targetHealth != null && !targetHealth.IsDead)
                {
                    targetHealth.TakeDamage(w.damage * _damageMultiplier);
                    if (hitSparkPrefab != null && PoolManager.Instance != null)
                    {
                        PoolManager.Instance.Spawn(hitSparkPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                    }
                }
            }
        }

        private void UpdateVisualFeedback()
        {
            if (weaponVisualRoot != null)
            {
                weaponVisualRoot.localPosition = Vector3.Lerp(
                    weaponVisualRoot.localPosition,
                    _weaponRestLocalPos,
                    Time.deltaTime * kickbackReturnSpeed);

                _swingOffsetAngle = Mathf.Lerp(_swingOffsetAngle, 0f, Time.deltaTime * 12f);
                weaponVisualRoot.localRotation = _weaponRestLocalRot * Quaternion.Euler(_swingOffsetAngle, -_swingOffsetAngle * 0.45f, 0f);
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
