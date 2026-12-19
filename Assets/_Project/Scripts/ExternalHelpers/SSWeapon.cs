// Silent Semester - one first-person weapon (pistol, SMG, rifle).
// Lives on the root of a weapon prefab built from SK_<Weapon>.fbx. Moving parts (slide/bolt, trigger, magazine,
// charging handle, selector) are bones of the weapon; this script moves them procedurally, so nothing is baked
// into the mesh. All offsets are in weapon-root space: +Z muzzle, +Y up, +X right, origin = right-hand grip.
using System.Collections;
using UnityEngine;

namespace SilentSemester
{
    /// Anything that can take damage from weapons (zombies, breakables).
    public interface ISSDamageable
    {
        void ApplyDamage(float amount, Vector3 point, Vector3 direction);
    }

    public class SSWeapon : MonoBehaviour
    {
        [Header("Identity")]
        public string weaponName = "Pistol";
        public string shortName = "Pistol";
        [Tooltip("Arms clips for this weapon (override of AC_FP_Weapons). Created by the editor tool.")]
        public AnimatorOverrideController armsOverride;
        [Tooltip("World / pickup prefab spawned when this weapon is dropped.")]
        public GameObject worldPrefab;

        [Header("Gameplay")]
        public float damage = 34f;
        public float fireRateRPM = 360f;
        public bool automatic = false;
        public int magazineSize = 15;
        public int reserveAmmo = 60;
        public float range = 60f;
        public float spreadDegrees = 0.9f;
        [Tooltip("Camera kick per shot (degrees).")] public float recoilPitch = 1.6f;
        public float recoilYaw = 0.35f;
        public float equipTime = 0.45f;
        public float reloadTime = 1.6f;
        public LayerMask hitMask = ~0;

        [Header("Moving parts (found by name)")]
        public string slideBone = "W_Slide";
        public float slideTravel = 0.028f;
        public string chargingBone = "";
        public float chargingTravel = 0f;
        public string selectorBone = "";
        public float triggerPullDegrees = 12f;

        [Header("Reload (must match the FP_<Weapon>_Reload clip)")]
        public Vector3 magDropDirection = new Vector3(0, -1, 0);
        public float magShowDistance = 0.25f;
        [Range(0, 1)] public float reloadMagDrop = 0.14f;
        [Range(0, 1)] public float reloadMagShow = 0.46f;
        [Range(0, 1)] public float reloadMagInsert = 0.70f;
        [Tooltip("Optional: physical magazine spawned when the old one drops (gets a Rigidbody).")]
        public GameObject droppedMagazinePrefab;

        [Header("Effects (optional)")]
        public GameObject muzzleFlashPrefab;
        public Light muzzleLight;
        public GameObject casingPrefab;
        public GameObject impactPrefab;
        public AudioSource audioSource;
        public AudioClip fireSound, emptySound, magOutSound, magInSound;

        // ---- runtime
        public int AmmoInMag { get; set; }
        public int AmmoReserve { get; set; }
        public bool IsReloading { get; private set; }
        public Transform Muzzle { get; private set; }
        public Transform Eject { get; private set; }
        public Transform MagWell { get; private set; }
        public Transform SupportHand { get; private set; }
        public Transform AdsPoint { get; private set; }
        public Transform RailTop { get; private set; }

        Transform slide, mag, trigger, charging, selector;
        Vector3 slideRest, magRest, chargingRest; Quaternion triggerRest, magRestRot;
        float nextShot, slideT = 1f, triggerT = 1f;
        bool slideLocked, magDropped;
        int pendingAmmo;
        Renderer[] renderers;

        void Awake()
        {
            slide = Find(slideBone); mag = Find("W_Mag"); trigger = Find("W_Trigger");
            charging = string.IsNullOrEmpty(chargingBone) ? null : Find(chargingBone);
            selector = string.IsNullOrEmpty(selectorBone) ? null : Find(selectorBone);
            Muzzle = Find("Socket_Muzzle"); Eject = Find("Socket_Eject"); MagWell = Find("Socket_MagWell");
            SupportHand = Find("Socket_Hand_L"); AdsPoint = Find("Socket_ADS"); RailTop = Find("Socket_Rail_Top");
            if (slide) slideRest = Local(slide.position);
            if (mag) { magRest = Local(mag.position); magRestRot = Quaternion.Inverse(transform.rotation) * mag.rotation; }
            if (charging) chargingRest = Local(charging.position);
            if (trigger) triggerRest = Quaternion.Inverse(transform.rotation) * trigger.rotation;
            renderers = GetComponentsInChildren<Renderer>(true);
            if (AmmoInMag == 0 && AmmoReserve == 0) { AmmoInMag = magazineSize; AmmoReserve = reserveAmmo; }
            if (muzzleLight) muzzleLight.enabled = false;
        }

        Transform Find(string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }
        Vector3 Local(Vector3 world) => transform.InverseTransformPoint(world);
        void SetLocal(Transform t, Vector3 local) { if (t) t.position = transform.TransformPoint(local); }

        public float FireInterval => 60f / Mathf.Max(1f, fireRateRPM);
        public bool CanFire => !IsReloading && AmmoInMag > 0 && Time.time >= nextShot;
        public bool CanReload => !IsReloading && AmmoInMag < magazineSize && AmmoReserve > 0;

        /// Fires one shot from the camera centre. Returns true if a shot was fired.
        public bool Fire(Camera cam)
        {
            if (IsReloading || Time.time < nextShot) return false;
            if (AmmoInMag <= 0)
            {
                nextShot = Time.time + 0.25f;
                if (audioSource && emptySound) audioSource.PlayOneShot(emptySound);
                return false;
            }
            nextShot = Time.time + FireInterval;
            AmmoInMag--;
            slideT = 0f; triggerT = 0f;
            slideLocked = AmmoInMag == 0 && shortName == "Pistol";      // pistol slide locks back on the last round
            if (audioSource && fireSound) audioSource.PlayOneShot(fireSound);
            if (muzzleFlashPrefab && Muzzle) Destroy(Instantiate(muzzleFlashPrefab, Muzzle.position, Muzzle.rotation, Muzzle), 0.1f);
            if (muzzleLight) StartCoroutine(Flash());
            if (casingPrefab && Eject)
            {
                var c = Instantiate(casingPrefab, Eject.position, Eject.rotation);
                if (c.TryGetComponent<Rigidbody>(out var rb))
                    rb.linearVelocity = transform.right * Random.Range(1.6f, 2.4f) + transform.up * Random.Range(0.8f, 1.4f) - transform.forward * 0.3f;
                Destroy(c, 4f);
            }
            // hit scan from the screen centre (with spread)
            if (cam)
            {
                Vector2 r = Random.insideUnitCircle * spreadDegrees;
                Vector3 dir = cam.transform.rotation * Quaternion.Euler(r.x, r.y, 0f) * Vector3.forward;
                if (Physics.Raycast(cam.transform.position, dir, out var hit, range, hitMask, QueryTriggerInteraction.Ignore))
                {
                    var dmg = hit.collider.GetComponentInParent<ISSDamageable>();
                    if (dmg != null) dmg.ApplyDamage(damage, hit.point, dir);
                    if (impactPrefab) Destroy(Instantiate(impactPrefab, hit.point, Quaternion.LookRotation(hit.normal)), 3f);
                }
            }
            return true;
        }

        IEnumerator Flash()
        {
            muzzleLight.enabled = true;
            yield return new WaitForSeconds(0.04f);
            muzzleLight.enabled = false;
        }

        // ---------------------------------------------------------------- reload (driven by the arms clip time)
        public void BeginReload()
        {
            IsReloading = true;
            magDropped = false;
            pendingAmmo = Mathf.Min(magazineSize, AmmoInMag + AmmoReserve);
        }

        /// t = normalised time of the arms Reload state (0..1). Same curve as the Blender clip:
        /// old magazine drops free at reloadMagDrop; new magazine appears magShowDistance below its seat at
        /// reloadMagShow and rises with an ease-out cubic until reloadMagInsert.
        public void UpdateReload(float t)
        {
            if (!mag) return;
            Vector3 dir = magDropDirection.normalized;
            if (t < reloadMagDrop)
            {
                SetLocal(mag, magRest);
            }
            else if (t < reloadMagShow)
            {
                if (!magDropped)
                {
                    magDropped = true;
                    if (audioSource && magOutSound) audioSource.PlayOneShot(magOutSound);
                    if (droppedMagazinePrefab)
                    {
                        var m = Instantiate(droppedMagazinePrefab, mag.position, mag.rotation);
                        if (!m.TryGetComponent<Rigidbody>(out _)) m.AddComponent<Rigidbody>();
                        Destroy(m, 20f);
                    }
                }
                float dt = (t - reloadMagDrop) * reloadTime;
                float fall = 0.5f * 9.81f * dt * dt + 0.4f * dt;
                SetLocal(mag, magRest + dir * (dt > 0.45f || droppedMagazinePrefab ? 5f : fall));   // far below = hidden
            }
            else if (t < reloadMagInsert)
            {
                float u = (t - reloadMagShow) / Mathf.Max(1e-4f, reloadMagInsert - reloadMagShow);
                float L = magShowDistance * Mathf.Pow(1f - u, 3f);
                SetLocal(mag, magRest + dir * L);
            }
            else
            {
                SetLocal(mag, magRest);
                if (IsReloading && AmmoInMag != pendingAmmo)
                {
                    int need = pendingAmmo - AmmoInMag;
                    AmmoReserve -= need;
                    AmmoInMag = pendingAmmo;
                    slideLocked = false;
                    slideT = 0.5f;                                   // slide/bolt goes home
                    if (audioSource && magInSound) audioSource.PlayOneShot(magInSound);
                }
            }
            if (mag) mag.rotation = transform.rotation * magRestRot;
        }

        public void EndReload()
        {
            IsReloading = false;
            if (mag) SetLocal(mag, magRest);
        }

        public void CancelReload()
        {
            IsReloading = false;
            if (mag) SetLocal(mag, magRest);
        }

        // ---------------------------------------------------------------- procedural parts
        void LateUpdate()
        {
            // slide / bolt: back in 35 ms, home in 70 ms (locked back when the pistol is empty)
            if (slide)
            {
                slideT = Mathf.Min(1f, slideT + Time.deltaTime / 0.105f);
                float s = slideLocked ? 1f : (slideT < 0.33f ? slideT / 0.33f : 1f - (slideT - 0.33f) / 0.67f);
                SetLocal(slide, slideRest + Vector3.back * slideTravel * Mathf.Clamp01(s));
            }
            if (trigger)
            {
                triggerT = Mathf.Min(1f, triggerT + Time.deltaTime / 0.12f);
                float a = triggerPullDegrees * (1f - triggerT);
                trigger.rotation = transform.rotation * Quaternion.AngleAxis(a, Vector3.right) * triggerRest;
            }
        }

        public void SetVisible(bool v) { foreach (var r in renderers) if (r) r.enabled = v; }

        public void SetLayerRecursively(int layer)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
