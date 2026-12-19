using System;
using SilentSemester.Enemies;
using SilentSemester.Player;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Full First-Person weapon & arms controller for Silent Semester:
    /// - Drives imported SK_FP_Arms + AC_FP_Weapons / AOC_* override controllers (Idle, Run, Shoot, Reload, Inspect, Dead).
    /// - Parents all 4 weapons cleanly to Weapon_R bone so hands visibly grip & swing every weapon (including Cricket Bat).
    /// - Finite magazines, reserve ammo, [R] manual reload + auto-reload on empty click (Melee stays infinite/silent).
    /// - Smooth mouse weapon sway + walk/sprint bob, Cinemachine impulse recoil, pooled projectiles/blood/sparks/muzzle flash.
    /// </summary>
    public class FirstPersonWeapon : MonoBehaviour
    {
        [Header("Loadout (ScriptableObjects)")]
        [Tooltip("Ordered weapon slots bound to keys 1..4 (1 Bat, 2 Pistol, 3 SMG, 4 Rifle).")]
        [SerializeField] private WeaponData[] weapons;

        [Tooltip("When true, ignores SaveManager locks (keep false for progression).")]
        [SerializeField] private bool unlockAllForTesting = false;

        [Header("First-Person Arms Rig (SK_FP_Arms)")]
        [SerializeField] private Animator fpArmsAnimator;
        [SerializeField] private Transform fpArmsRoot;
        [SerializeField] private float swayAmount = 0.016f;
        [SerializeField] private float swaySmooth = 9f;

        [Header("Pooling & Prefabs")]
        [SerializeField] private Projectile projectilePrefab;
        [SerializeField] private GameObject hitSparkPrefab;
        [SerializeField] private GameObject bloodVfxPrefab;
        [SerializeField] private GameObject muzzleFlashVfxPrefab;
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
        private CharacterController _characterController;
        private AudioSource _audioSource;
        private GameObject _activeViewModel;
        private GameObject _fallbackPlaceholderModel;
        private Transform _weaponRBone;
        private Transform _refMuzzleBone;
        private Transform _refSlideBone;
        private Transform _rightArmBone;
        private Transform _activeMuzzleSocket;

        private int _currentIndex;
        private int[] _magAmmo;
        private int[] _reserveAmmo;
        private bool _isReloading;
        private float _reloadEndTime;
        private float _nextFireTime;
        private float _nextDecoyTime;
        private float _nextDryFireToastTime;
        private float _muzzleFlashTimer;
        private Vector3 _weaponRestLocalPos;
        private Quaternion _weaponRestLocalRot;
        private Vector3 _armsRestLocalPos;
        private Quaternion _armsRestLocalRot;
        private Vector3 _currentSwayOffset;
        private float _swingOffsetAngle;
        private float _damageMultiplier = 1f;
        private float _fireRateMultiplier = 1f;
        private float _bobPhase;

        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimShoot = Animator.StringToHash("Shoot");
        private static readonly int AnimReload = Animator.StringToHash("Reload");
        private static readonly int AnimInspect = Animator.StringToHash("Inspect");
        private static readonly int AnimDead = Animator.StringToHash("Dead");

        public WeaponData[] Weapons => weapons;
        public WeaponData CurrentWeapon => (weapons != null && weapons.Length > 0) ? weapons[_currentIndex] : null;
        public int CurrentSlotNumber => _currentIndex + 1;
        public float DecoyCooldownRemaining => Mathf.Max(0f, _nextDecoyTime - Time.time);
        public bool IsReloading => _isReloading;
        public int CurrentMagAmmo => (_magAmmo != null && _currentIndex < _magAmmo.Length) ? _magAmmo[_currentIndex] : 0;
        public int CurrentReserveAmmo => (_reserveAmmo != null && _currentIndex < _reserveAmmo.Length) ? _reserveAmmo[_currentIndex] : 0;

        public event Action OnShotFired;
        public event Action<WeaponData, int> OnWeaponChanged;
        public event Action<int, int, bool, bool> OnAmmoChanged; // (mag, reserve, isMelee, isReloading)

        public void SetUpgradeMultipliers(float damageMult, float fireRateMult)
        {
            _damageMultiplier = Mathf.Max(0.25f, damageMult);
            _fireRateMultiplier = Mathf.Max(0.25f, fireRateMult);
        }

        private void Awake()
        {
            _playerHealth = GetComponent<Health>();
            _characterController = GetComponent<CharacterController>();

            if (impulseSource == null)
                impulseSource = GetComponent<CinemachineImpulseSource>();

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.spatialBlend = 0f;
                _audioSource.volume = 0.6f;
            }

            if (weaponVisualRoot != null)
            {
                _weaponRestLocalPos = weaponVisualRoot.localPosition;
                _weaponRestLocalRot = weaponVisualRoot.localRotation;
                Transform fallback = weaponVisualRoot.Find("Placeholder_Gun");
                if (fallback != null) _fallbackPlaceholderModel = fallback.gameObject;
            }

            CacheArmsRigBones();
            InitAmmoPools();

            if (muzzleFlashLight != null)
                muzzleFlashLight.enabled = false;
        }

        private void CacheArmsRigBones()
        {
            if (fpArmsRoot == null)
            {
                Transform camPivot = transform.Find("CameraPivot");
                if (camPivot != null) fpArmsRoot = camPivot.Find("FP_ArmsRig");
            }
            if (fpArmsRoot != null)
            {
                _armsRestLocalPos = fpArmsRoot.localPosition;
                _armsRestLocalRot = fpArmsRoot.localRotation;
                if (fpArmsAnimator == null)
                    fpArmsAnimator = fpArmsRoot.GetComponentInChildren<Animator>(true);

                _weaponRBone = FindDeep(fpArmsRoot, "Weapon_R");
                _refMuzzleBone = FindDeep(fpArmsRoot, "Weapon_Muzzle");
                _refSlideBone = FindDeep(fpArmsRoot, "Weapon_Slide");
                _rightArmBone = FindDeep(fpArmsRoot, "mixamorig:RightForeArm");

                foreach (var r in fpArmsRoot.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void InitAmmoPools()
        {
            int count = weapons != null ? weapons.Length : 0;
            _magAmmo = new int[count];
            _reserveAmmo = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (weapons[i] == null || weapons[i].weaponKind == WeaponKind.Melee) continue;
                _magAmmo[i] = Mathf.Max(1, weapons[i].magazineSize);
                _reserveAmmo[i] = Mathf.Max(0, weapons[i].startingReserveAmmo);
            }
        }

        private void Start()
        {
            if (aimCamera == null) aimCamera = Camera.main;

            if (PoolManager.Instance != null)
            {
                if (projectilePrefab != null) PoolManager.Instance.Prewarm(projectilePrefab.gameObject, projectilePrewarmCount);
                if (hitSparkPrefab != null) PoolManager.Instance.Prewarm(hitSparkPrefab, sparkPrewarmCount);
                if (bloodVfxPrefab != null) PoolManager.Instance.Prewarm(bloodVfxPrefab, 16);
                if (muzzleFlashVfxPrefab != null) PoolManager.Instance.Prewarm(muzzleFlashVfxPrefab, 8);
                if (decoyPrefab != null) PoolManager.Instance.Prewarm(decoyPrefab.gameObject, 3);
            }

            if (_playerHealth != null)
                _playerHealth.OnDied += HandlePlayerDied;

            if (weapons != null && weapons.Length > 0)
            {
                // Always equip Campus Pistol as the player's default starting firearm!
                int startSlot = -1;
                for (int i = 0; i < weapons.Length; i++)
                {
                    if (weapons[i] != null && weapons[i].weaponId == "pistol" && CanEquip(i))
                    {
                        startSlot = i;
                        break;
                    }
                }
                if (startSlot < 0)
                {
                    startSlot = 0;
                    for (int i = 0; i < weapons.Length; i++)
                    {
                        if (CanEquip(i)) { startSlot = i; break; }
                    }
                }
                EquipWeapon(startSlot);
            }

            if (EconomyManager.Instance != null)
                EconomyManager.Instance.OnWeaponUnlocked += HandleWeaponUnlocked;
        }

        private void OnDestroy()
        {
            if (_playerHealth != null)
                _playerHealth.OnDied -= HandlePlayerDied;
            if (EconomyManager.Instance != null)
                EconomyManager.Instance.OnWeaponUnlocked -= HandleWeaponUnlocked;
        }

        private void HandlePlayerDied()
        {
            _isReloading = false;
            if (fpArmsAnimator != null) fpArmsAnimator.SetBool(AnimDead, true);
        }

        private void HandleWeaponUnlocked(string unlockedWeaponId)
        {
            if (weapons == null || string.IsNullOrEmpty(unlockedWeaponId)) return;
            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i] != null && weapons[i].weaponId == unlockedWeaponId && CanEquip(i))
                {
                    EquipWeapon(i);
                    break;
                }
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            UpdateVisualFeedback();
            UpdateArmsAnimatorSpeed();

            if (_playerHealth != null && _playerHealth.IsDead) return;

            UpdateReloadTimer();
            HandleFlashlightToggle();
            HandleWeaponSwitchInput();
            HandleReloadAndInspectInput();
            HandleDecoyInput();
            HandleFireInput();
        }

        private void LateUpdate()
        {
            // Additive bat swing arc on the right forearm/hand so the hands visibly swing the Cricket Bat!
            if (_swingOffsetAngle > 0.25f && CurrentWeapon != null && CurrentWeapon.weaponKind == WeaponKind.Melee)
            {
                if (_rightArmBone != null)
                    _rightArmBone.localRotation *= Quaternion.Euler(-_swingOffsetAngle * 0.65f, -_swingOffsetAngle * 0.45f, _swingOffsetAngle * 0.35f);
            }
        }

        private void UpdateArmsAnimatorSpeed()
        {
            if (fpArmsAnimator == null) return;
            float speed = 0f;
            if (_characterController != null)
            {
                Vector3 v = _characterController.velocity;
                v.y = 0f;
                speed = v.magnitude;
            }
            bool dead = _playerHealth != null && _playerHealth.IsDead;
            fpArmsAnimator.SetFloat(AnimSpeed, dead ? 0f : speed, 0.08f, Time.deltaTime);
        }

        private void HandleFlashlightToggle()
        {
            if (flashlight != null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                flashlight.enabled = !flashlight.enabled;
        }

        private void HandleWeaponSwitchInput()
        {
            if (weapons == null || weapons.Length == 0) return;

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

        private void HandleReloadAndInspectInput()
        {
            if (Keyboard.current == null || Cursor.lockState != CursorLockMode.Locked) return;

            if (Keyboard.current.rKey.wasPressedThisFrame)
                TryStartReload();

            if (Keyboard.current.iKey.wasPressedThisFrame && !_isReloading && fpArmsAnimator != null && CurrentWeapon != null && CurrentWeapon.weaponKind == WeaponKind.Firearm)
                fpArmsAnimator.SetTrigger(AnimInspect);
        }

        public bool TryStartReload()
        {
            WeaponData w = CurrentWeapon;
            if (w == null || w.weaponKind == WeaponKind.Melee || _isReloading) return false;
            if (_magAmmo[_currentIndex] >= w.magazineSize) return false;
            if (_reserveAmmo[_currentIndex] <= 0) return false;

            _isReloading = true;
            _reloadEndTime = Time.time + Mathf.Max(0.4f, w.reloadDuration);

            if (fpArmsAnimator != null) fpArmsAnimator.SetTrigger(AnimReload);
            if (_audioSource != null) _audioSource.PlayOneShot(ProceduralSfx.GetReloadStart(), SaveManager.SfxVolume);

            BroadcastAmmo();
            return true;
        }

        private void UpdateReloadTimer()
        {
            if (!_isReloading) return;
            if (Time.time < _reloadEndTime) return;

            WeaponData w = CurrentWeapon;
            if (w != null && w.weaponKind == WeaponKind.Firearm)
            {
                int needed = Mathf.Max(0, w.magazineSize - _magAmmo[_currentIndex]);
                int taken = Mathf.Min(needed, _reserveAmmo[_currentIndex]);
                _magAmmo[_currentIndex] += taken;
                _reserveAmmo[_currentIndex] -= taken;

                if (_audioSource != null) _audioSource.PlayOneShot(ProceduralSfx.GetReloadFinish(), SaveManager.SfxVolume);
            }

            _isReloading = false;
            BroadcastAmmo();
        }

        public void RefillReserveAmmo(float fractionOfMax = 0.5f)
        {
            if (weapons == null || _reserveAmmo == null) return;
            for (int i = 0; i < weapons.Length; i++)
            {
                var w = weapons[i];
                if (w == null || w.weaponKind == WeaponKind.Melee) continue;
                int add = Mathf.Max(w.magazineSize, Mathf.RoundToInt(w.maxReserveAmmo * fractionOfMax));
                _reserveAmmo[i] = Mathf.Min(w.maxReserveAmmo, _reserveAmmo[i] + add);
            }
            BroadcastAmmo();
        }

        private void BroadcastAmmo()
        {
            WeaponData w = CurrentWeapon;
            bool isMelee = w == null || w.weaponKind == WeaponKind.Melee;
            OnAmmoChanged?.Invoke(CurrentMagAmmo, CurrentReserveAmmo, isMelee, _isReloading);
        }

        private void CycleWeapon(int delta)
        {
            int len = weapons.Length;
            for (int step = 1; step <= len; step++)
            {
                int candidate = (_currentIndex + delta * step + len * 4) % len;
                if (CanEquip(candidate)) { EquipWeapon(candidate); return; }
            }
        }

        public bool IsWeaponAvailableInCurrentLevel(int index)
        {
            if (weapons == null || index < 0 || index >= weapons.Length || weapons[index] == null)
                return false;
            if (unlockAllForTesting) return true;

            int curLevel = Core.LevelManager.Instance != null && Core.LevelManager.Instance.CurrentLevel != null
                ? Core.LevelManager.Instance.CurrentLevel.levelNumber
                : SaveManager.SelectedLevelNumber;

            if (curLevel < weapons[index].minUnlockLevel) return false;
            return SaveManager.IsWeaponUnlocked(weapons[index].weaponId, weapons[index].unlockedByDefault);
        }

        private bool CanEquip(int index) => IsWeaponAvailableInCurrentLevel(index);

        public bool EquipWeapon(int index)
        {
            if (weapons == null || index < 0 || index >= weapons.Length || weapons[index] == null)
                return false;

            if (!CanEquip(index))
            {
                int reqLvl = weapons[index].minUnlockLevel;
                int curLvl = Core.LevelManager.Instance != null && Core.LevelManager.Instance.CurrentLevel != null
                    ? Core.LevelManager.Instance.CurrentLevel.levelNumber
                    : SaveManager.SelectedLevelNumber;
                string msg = curLvl < reqLvl
                    ? $"{weapons[index].displayName.ToUpperInvariant()} UNLOCKS ON LEVEL {reqLvl}+"
                    : $"{weapons[index].displayName.ToUpperInvariant()} LOCKED — COLLECT {weapons[index].unlockCost} COINS & BUY IN SHOP [B]";
                EconomyManager.Instance?.NotifyToast(msg);
                return false;
            }

            _isReloading = false;
            _currentIndex = index;
            WeaponData w = weapons[_currentIndex];
            RebuildViewModel(w);
            OnWeaponChanged?.Invoke(w, CurrentSlotNumber);
            BroadcastAmmo();
            return true;
        }

        private void RebuildViewModel(WeaponData w)
        {
            if (_activeViewModel != null)
            {
                _activeViewModel.SetActive(false);
                Destroy(_activeViewModel);
                _activeViewModel = null;
            }
            _activeMuzzleSocket = null;

            bool useArmsRig = fpArmsAnimator != null && _weaponRBone != null;

            if (useArmsRig)
            {
                if (_fallbackPlaceholderModel != null) _fallbackPlaceholderModel.SetActive(false);

                if (w.fpAnimatorOverride != null)
                {
                    fpArmsAnimator.runtimeAnimatorController = w.fpAnimatorOverride;
                    fpArmsAnimator.Rebind();
                    fpArmsAnimator.Update(0f);
                }

                if (w.viewModelPrefab != null)
                {
                    _activeViewModel = Instantiate(w.viewModelPrefab, _weaponRBone);
                    _activeViewModel.name = "Equipped_" + w.weaponId;

                    if (w.weaponKind == WeaponKind.Firearm && _refMuzzleBone != null && _refSlideBone != null)
                    {
                        // Align firearms cleanly to the SK_FP_Arms Weapon_R / Weapon_Muzzle / Weapon_Slide grip basis!
                        Vector3 up = (_refSlideBone.position - _weaponRBone.position).normalized;
                        Vector3 fwd = Vector3.ProjectOnPlane(_refMuzzleBone.position - _weaponRBone.position, up).normalized;
                        if (fwd.sqrMagnitude > 0.001f && up.sqrMagnitude > 0.001f)
                            _activeViewModel.transform.SetPositionAndRotation(_weaponRBone.position, Quaternion.LookRotation(fwd, up));
                        else
                        {
                            _activeViewModel.transform.localPosition = Vector3.zero;
                            _activeViewModel.transform.localRotation = Quaternion.identity;
                        }
                        // Flip barrel if model's Socket_Muzzle points along -Z
                        _activeViewModel.transform.localRotation *= Quaternion.Euler(w.viewModelEuler);
                        _activeViewModel.transform.localScale = w.viewModelScale;
                    }
                    else
                    {
                        // Cricket Bat gripped upright in the right hand
                        _activeViewModel.transform.localPosition = w.viewModelOffset;
                        _activeViewModel.transform.localRotation = Quaternion.Euler(w.viewModelEuler);
                        _activeViewModel.transform.localScale = w.viewModelScale;
                    }

                    CleanViewModelComponents(_activeViewModel);
                    _activeMuzzleSocket = FindDeep(_activeViewModel.transform, "Socket_Muzzle");
                }
                return;
            }

            // Fallback path when no SK_FP_Arms rig is attached
            if (weaponVisualRoot == null) return;
            if (w.viewModelPrefab != null)
            {
                if (_fallbackPlaceholderModel != null) _fallbackPlaceholderModel.SetActive(false);
                _activeViewModel = Instantiate(w.viewModelPrefab, weaponVisualRoot);
                _activeViewModel.name = "Equipped_" + w.weaponId;
                _activeViewModel.transform.localPosition = w.viewModelOffset;
                _activeViewModel.transform.localRotation = Quaternion.Euler(w.viewModelEuler);
                _activeViewModel.transform.localScale = w.viewModelScale;
                CleanViewModelComponents(_activeViewModel);
                _activeMuzzleSocket = FindDeep(_activeViewModel.transform, "Socket_Muzzle");
            }
            else if (_fallbackPlaceholderModel != null)
            {
                _fallbackPlaceholderModel.SetActive(true);
                _fallbackPlaceholderModel.transform.localScale = w.viewModelScale;
            }
        }

        private static void CleanViewModelComponents(GameObject go)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var rot in go.GetComponentsInChildren<SilentSemester.Environment.SSRotator>(true)) rot.enabled = false;
            foreach (var bob in go.GetComponentsInChildren<SilentSemester.Environment.SSBobber>(true)) bob.enabled = false;
        }

        private void HandleDecoyInput()
        {
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
                ThrowDecoy();
        }

        public bool ThrowDecoy()
        {
            if (decoyPrefab == null || aimCamera == null || Time.time < _nextDecoyTime) return false;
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
            if (Cursor.lockState != CursorLockMode.Locked || Mouse.current == null) return;

            WeaponData w = CurrentWeapon;
            if (w == null || _isReloading) return;

            bool triggerActive = w.isAutomatic
                ? Mouse.current.leftButton.isPressed
                : Mouse.current.leftButton.wasPressedThisFrame;

            if (!triggerActive || Time.time < _nextFireTime) return;

            if (w.weaponKind == WeaponKind.Firearm)
            {
                if (_magAmmo[_currentIndex] <= 0)
                {
                    if (_reserveAmmo[_currentIndex] > 0)
                    {
                        TryStartReload();
                    }
                    else if (Time.time >= _nextDryFireToastTime)
                    {
                        _nextDryFireToastTime = Time.time + 1.4f;
                        if (_audioSource != null) _audioSource.PlayOneShot(ProceduralSfx.GetDryFireClick(), SaveManager.SfxVolume);
                        EconomyManager.Instance?.NotifyToast("OUT OF AMMO — FIND AMMO OR SWITCH TO CRICKET BAT [1]!");
                    }
                    return;
                }
            }

            Fire();
            float effectiveRate = Mathf.Max(0.1f, w.fireRate * _fireRateMultiplier);
            _nextFireTime = Time.time + (1f / effectiveRate);
        }

        public void Fire()
        {
            WeaponData w = CurrentWeapon;
            if (w == null || aimCamera == null) return;

            if (w.weaponKind == WeaponKind.Melee)
            {
                PerformMeleeSwing(w);
            }
            else
            {
                if (_magAmmo[_currentIndex] <= 0) return;
                _magAmmo[_currentIndex]--;
                PerformFirearmShot(w);
                BroadcastAmmo();
            }

            if (impulseSource != null && w.impulseForce > 0f)
                impulseSource.GenerateImpulseWithForce(w.impulseForce);

            if (w.noisePerShot > 0f && NoiseSystem.Instance != null)
                NoiseSystem.Instance.AddNoise(w.noisePerShot, transform.position, w.hearingRadius);

            OnShotFired?.Invoke();
        }

        private void PerformFirearmShot(WeaponData w)
        {
            if (projectilePrefab == null) return;

            if (fpArmsAnimator != null) fpArmsAnimator.SetTrigger(AnimShoot);

            Ray centerRay = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 targetPoint = centerRay.origin + centerRay.direction * w.range;
            if (Physics.Raycast(centerRay, out RaycastHit aimHit, w.range, hitLayers, QueryTriggerInteraction.Ignore))
                targetPoint = aimHit.point;

            Vector3 spawnPos = _activeMuzzleSocket != null
                ? _activeMuzzleSocket.position
                : (muzzlePoint != null ? muzzlePoint.position : aimCamera.transform.position + aimCamera.transform.forward * 0.6f);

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

            bullet.Initialize(w.damage * _damageMultiplier, hitLayers, hitSparkPrefab, bloodVfxPrefab, w.knockbackForce);

            if (muzzleFlashVfxPrefab != null && PoolManager.Instance != null)
                PoolManager.Instance.Spawn(muzzleFlashVfxPrefab, spawnPos, Quaternion.LookRotation(fireDir));

            if (weaponVisualRoot != null)
                weaponVisualRoot.localPosition = _weaponRestLocalPos - Vector3.forward * w.visualKick;

            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.transform.position = spawnPos;
                muzzleFlashLight.color = w.muzzleColor;
                muzzleFlashLight.enabled = true;
                _muzzleFlashTimer = muzzleFlashDuration;
            }

            AudioClip clip = w.fireClip != null ? w.fireClip : ProceduralSfx.GetGunshot(w.synthPitch);
            if (_audioSource != null && clip != null)
                _audioSource.PlayOneShot(clip, SaveManager.SfxVolume);
        }

        private void PerformMeleeSwing(WeaponData w)
        {
            _swingOffsetAngle = w.visualKick > 1f ? w.visualKick : 58f;
            if (fpArmsAnimator != null) fpArmsAnimator.SetTrigger(AnimShoot);

            AudioClip clip = w.fireClip != null ? w.fireClip : ProceduralSfx.GetMeleeSwing();
            if (_audioSource != null && clip != null)
                _audioSource.PlayOneShot(clip, SaveManager.SfxVolume);

            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.SphereCast(ray, w.meleeRadius, out RaycastHit hit, w.range, enemyLayer, QueryTriggerInteraction.Ignore))
            {
                var hitbox = hit.collider.GetComponent<ZombieHitbox>();
                var enemy = hitbox != null ? hitbox.Owner : hit.collider.GetComponentInParent<EnemyController>();
                if (enemy != null && !enemy.IsDead)
                {
                    bool isHead = hitbox != null && hitbox.IsHead;
                    enemy.ApplyHitImpact(w.damage * _damageMultiplier, ray.direction, w.knockbackForce * 1.4f, isHead);
                    if (_audioSource != null) _audioSource.PlayOneShot(ProceduralSfx.GetBatImpact(), SaveManager.SfxVolume);

                    GameObject fx = bloodVfxPrefab != null ? bloodVfxPrefab : hitSparkPrefab;
                    if (fx != null && PoolManager.Instance != null)
                        PoolManager.Instance.Spawn(fx, hit.point, Quaternion.LookRotation(hit.normal));
                }
            }
        }

        private void UpdateVisualFeedback()
        {
            if (_swingOffsetAngle > 0.01f)
                _swingOffsetAngle = Mathf.Lerp(_swingOffsetAngle, 0f, Time.deltaTime * kickbackReturnSpeed);

            if (weaponVisualRoot != null)
            {
                weaponVisualRoot.localPosition = Vector3.Lerp(weaponVisualRoot.localPosition, _weaponRestLocalPos, Time.deltaTime * kickbackReturnSpeed);
                Quaternion targetRot = _weaponRestLocalRot * Quaternion.Euler(_swingOffsetAngle, -_swingOffsetAngle * 0.35f, 0f);
                weaponVisualRoot.localRotation = Quaternion.Slerp(weaponVisualRoot.localRotation, targetRot, Time.deltaTime * kickbackReturnSpeed);
            }

            // Subtle mouse weapon sway + gentle movement bob on FP_ArmsRig
            if (fpArmsRoot != null)
            {
                Vector2 mouseDelta = (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
                    ? Mouse.current.delta.ReadValue()
                    : Vector2.zero;

                Vector3 targetSway = new Vector3(
                    Mathf.Clamp(-mouseDelta.x * 0.00055f, -swayAmount, swayAmount),
                    Mathf.Clamp(-mouseDelta.y * 0.00055f, -swayAmount, swayAmount),
                    0f);

                // Subtle figure-8 movement bob when walking/sprinting
                Vector3 bobOffset = Vector3.zero;
                if (_characterController != null && _characterController.isGrounded)
                {
                    Vector3 hv = _characterController.velocity; hv.y = 0f;
                    float spd = hv.magnitude;
                    if (spd > 0.4f)
                    {
                        _bobPhase += Time.deltaTime * (spd * 2.0f);
                        bobOffset.x = Mathf.Cos(_bobPhase) * 0.008f;
                        bobOffset.y = Mathf.Abs(Mathf.Sin(_bobPhase)) * -0.009f;
                    }
                }

                _currentSwayOffset = Vector3.Lerp(_currentSwayOffset, targetSway + bobOffset, Time.deltaTime * swaySmooth);
                fpArmsRoot.localPosition = _armsRestLocalPos + _currentSwayOffset;
                fpArmsRoot.localRotation = _armsRestLocalRot;
            }

            if (muzzleFlashLight != null && muzzleFlashLight.enabled)
            {
                _muzzleFlashTimer -= Time.deltaTime;
                if (_muzzleFlashTimer <= 0f) muzzleFlashLight.enabled = false;
            }
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            if (root == null) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeep(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
