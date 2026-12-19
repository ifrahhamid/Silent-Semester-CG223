using UnityEngine;

namespace SilentSemester.Combat
{
    public enum WeaponKind
    {
        Firearm,
        Melee
    }

    /// <summary>
    /// Data-driven weapon configuration asset (ScriptableObject).
    /// Supports starter Pistol, Silent Cricket Bat, Micro SMG, Assault Rifle,
    /// and future drop-in 3D weapon prefabs without modifying gameplay code.
    /// </summary>
    [CreateAssetMenu(fileName = "WPN_NewWeapon", menuName = "Silent Semester/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId = "pistol";
        public string displayName = "Campus Pistol";
        public WeaponKind weaponKind = WeaponKind.Firearm;

        [Header("Combat Stats")]
        [Tooltip("True for full-auto firearms (SMG, Assault Rifle); false for semi-auto Pistol and Cricket Bat.")]
        public bool isAutomatic = false;

        [Tooltip("Base damage dealt per shot or melee swing.")]
        public float damage = 10f;

        [Tooltip("Attacks per second (e.g. Pistol = 2.5, Micro SMG = 6, Rifle = 4, Bat = 1.5).")]
        public float fireRate = 2.5f;

        [Tooltip("Effective range in meters (Firearms ~60m, Melee ~2.5m).")]
        public float range = 60f;

        [Tooltip("Random aim cone spread in degrees (0 = laser accurate).")]
        public float spreadDegrees = 0.5f;

        [Tooltip("Melee sweep radius (used only when weaponKind is Melee).")]
        public float meleeRadius = 0.55f;

        [Tooltip("Physical knockback impulse applied to hit zombies (scaled by enemy knockbackResistance).")]
        public float knockbackForce = 3.2f;

        [Header("Ammunition & Reloading (Firearms Only)")]
        [Tooltip("Rounds per magazine (ignored for Melee weapons).")]
        public int magazineSize = 12;

        [Tooltip("Reserve rounds granted at level start.")]
        public int startingReserveAmmo = 48;

        [Tooltip("Maximum reserve rounds carried.")]
        public int maxReserveAmmo = 72;

        [Tooltip("Reload time in seconds.")]
        public float reloadDuration = 1.4f;

        [Header("Noise & Feedback (GDD Rules)")]
        [Tooltip("Noise added to the Campus Noise Meter per attack (0 for Silent Cricket Bat).")]
        public float noisePerShot = 2f;

        [Tooltip("How far away zombies hear this weapon (0 for silent melee).")]
        public float hearingRadius = 24f;

        [Tooltip("Cinemachine Impulse camera shake strength.")]
        public float impulseForce = 0.16f;

        [Tooltip("First-person visual kickback distance (or swing angle for Melee).")]
        public float visualKick = 0.06f;

        [Header("Shop & Progression")]
        public int unlockCost = 0;
        public bool unlockedByDefault = true;
        [Tooltip("Earliest level number where this weapon can be purchased or equipped (L1=Bat/Pistol, L2=SMG, L3=Rifle).")]
        public int minUnlockLevel = 1;

        [Header("Visuals & Audio (Drop-In Ready)")]
        [Tooltip("Optional 3D weapon prefab instantiated under the FPS WeaponHolder when equipped.")]
        public GameObject viewModelPrefab;

        [Tooltip("Optional AnimatorOverrideController applied to SK_FP_Arms when this weapon is equipped.")]
        public RuntimeAnimatorController fpAnimatorOverride;

        [Tooltip("Local position offset inside WeaponHolder for the 3D model.")]
        public Vector3 viewModelOffset = Vector3.zero;

        [Tooltip("Local Euler rotation inside WeaponHolder for the 3D model.")]
        public Vector3 viewModelEuler = Vector3.zero;

        [Tooltip("Local scale multiplier inside WeaponHolder for the 3D model.")]
        public Vector3 viewModelScale = Vector3.one;

        [Tooltip("Muzzle flash tint color.")]
        public Color muzzleColor = new Color(1f, 0.67f, 0.27f, 1f);

        [Tooltip("Optional custom fire/swing AudioClip; falls back to procedural SFX if empty.")]
        public AudioClip fireClip;

        [Tooltip("Pitch used by procedural audio fallback.")]
        public float synthPitch = 1.0f;
    }
}
