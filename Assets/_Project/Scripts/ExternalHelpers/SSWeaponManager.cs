// Silent Semester - first-person weapon handling on the player.
// Hierarchy (built by Tools > Silent Semester > Weapons > Create FP Player Rig):
//   PF_Player_Weapons (CharacterController, this script)
//     CameraHolder            (eye height; your mouse-look rotates this)
//       MainCamera            (world; FP_Camera bone motion + recoil kick are applied here)
//         ViewmodelCamera     (URP overlay, FOV 50, renders only the Viewmodel layer)
//       SK_FP_Arms            (Animator: AC_FP_Weapons; local position/rotation zero; Viewmodel layer)
// Weapons are instantiated under the arms' Weapon_R bone and aligned with the Weapon_R / Weapon_Muzzle /
// Weapon_Slide reference bones, so the right hand sits on every weapon's grip.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SilentSemester
{
    public class SSWeaponManager : MonoBehaviour
    {
        [Header("References")]
        public Animator arms;
        public Transform cameraHolder;
        public Camera mainCamera;
        [Tooltip("Weapon prefabs the player starts with (PF_<Weapon>_FP).")]
        public List<SSWeapon> startingWeapons = new List<SSWeapon>();
        public int maxWeapons = 3;
        public string viewmodelLayer = "Viewmodel";

        [Header("Input (legacy Input Manager)")]
        public string fireButton = "Fire1";
        public KeyCode reloadKey = KeyCode.R, inspectKey = KeyCode.F, dropKey = KeyCode.G, pickupKey = KeyCode.E;
        public float pickupDistance = 2.5f;

        [Header("Recoil (camera)")]
        public float recoilReturnSpeed = 9f;
        public float recoilSnappiness = 18f;

        [Header("Feel")]
        public float swayAmount = 0.015f;
        public float swaySmooth = 8f;

        public SSWeapon Current { get; private set; }
        public bool IsDead { get; private set; }
        public IReadOnlyList<SSWeapon> Weapons => owned;

        readonly List<SSWeapon> owned = new List<SSWeapon>();
        int index = -1;
        bool switching;
        CharacterController cc;
        Transform weaponR, refMuzzle, refUp, fpCamera;
        Vector3 camRestPos; Quaternion camRestRot; Vector3 camBasePos; Quaternion camBaseRot;
        Vector3 recoilTarget, recoilCurrent;
        Vector3 armsBasePos; Vector2 sway;
        static readonly int SpeedId = Animator.StringToHash("Speed"), ShootId = Animator.StringToHash("Shoot"),
            ReloadId = Animator.StringToHash("Reload"), InspectId = Animator.StringToHash("Inspect"),
            UnequipId = Animator.StringToHash("Unequip"), DeadId = Animator.StringToHash("Dead");
        static readonly int ReloadState = Animator.StringToHash("Reload");

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (!mainCamera) mainCamera = Camera.main;
            weaponR = FindDeep(arms.transform, "Weapon_R");
            refMuzzle = FindDeep(arms.transform, "Weapon_Muzzle");
            refUp = FindDeep(arms.transform, "Weapon_Slide");
            fpCamera = FindDeep(arms.transform, "FP_Camera");
            if (fpCamera)
            {
                camRestPos = arms.transform.InverseTransformPoint(fpCamera.position);
                camRestRot = Quaternion.Inverse(arms.transform.rotation) * fpCamera.rotation;
            }
            camBasePos = mainCamera.transform.localPosition;
            camBaseRot = mainCamera.transform.localRotation;
            armsBasePos = arms.transform.localPosition;
            // the arms' own pistol-pack mesh (if any) is not used; weapons attach at runtime
        }

        void Start()
        {
            foreach (var w in startingWeapons) if (w) AddWeapon(w, null, false);
            if (owned.Count > 0) StartCoroutine(SwitchTo(0, true));
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r) return r; }
            return null;
        }

        // ---------------------------------------------------------------- inventory
        public SSWeapon AddWeapon(SSWeapon prefab, SSWeaponPickup from, bool equip = true)
        {
            var existing = owned.Find(w => w.weaponName == prefab.weaponName);
            if (existing)
            {
                existing.AmmoReserve += from ? from.ammoInMag + from.ammoReserve : prefab.magazineSize;
                return existing;
            }
            if (owned.Count >= maxWeapons) DropCurrent();
            var w = Instantiate(prefab, weaponR);
            w.name = prefab.name;
            Align(w);
            int layer = LayerMask.NameToLayer(viewmodelLayer);
            if (layer >= 0) w.SetLayerRecursively(layer);
            foreach (var r in w.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (from) { w.AmmoInMag = from.ammoInMag; w.AmmoReserve = from.ammoReserve; }
            w.gameObject.SetActive(false);
            owned.Add(w);
            if (equip) StartCoroutine(SwitchTo(owned.Count - 1, false));
            return w;
        }

        /// Places the weapon root on the arms' grip frame: origin at Weapon_R, forward toward Weapon_Muzzle,
        /// up toward Weapon_Slide (both reference bones sit on the shared weapon frame).
        void Align(SSWeapon w)
        {
            Vector3 up = (refUp.position - weaponR.position).normalized;
            Vector3 fwd = Vector3.ProjectOnPlane(refMuzzle.position - weaponR.position, up).normalized;
            w.transform.SetPositionAndRotation(weaponR.position, Quaternion.LookRotation(fwd, up));
        }

        public void DropCurrent()
        {
            if (!Current || !Current.worldPrefab) return;
            var go = Instantiate(Current.worldPrefab, mainCamera.transform.position + mainCamera.transform.forward * 0.6f - Vector3.up * 0.3f,
                                 mainCamera.transform.rotation);
            if (go.TryGetComponent<SSWeaponPickup>(out var p)) { p.ammoInMag = Current.AmmoInMag; p.ammoReserve = Current.AmmoReserve; p.SetDropped(); }
            if (go.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.isKinematic = false;
                rb.linearVelocity = (cc ? cc.velocity : Vector3.zero) + mainCamera.transform.forward * 3f + Vector3.up * 1.5f;
                rb.angularVelocity = Random.insideUnitSphere * 4f;
            }
            owned.Remove(Current);
            Destroy(Current.gameObject);
            Current = null;
            index = -1;
            if (owned.Count > 0) StartCoroutine(SwitchTo(0, true));
        }

        IEnumerator SwitchTo(int i, bool skipUnequip)
        {
            if (switching || i < 0 || i >= owned.Count || (i == index && Current)) yield break;
            switching = true;
            if (Current && !skipUnequip)
            {
                Current.CancelReload();
                arms.SetTrigger(UnequipId);
                yield return new WaitForSeconds(Current.equipTime);
                Current.gameObject.SetActive(false);
            }
            else if (Current) Current.gameObject.SetActive(false);
            index = i;
            Current = owned[i];
            Current.gameObject.SetActive(true);
            if (Current.armsOverride) arms.runtimeAnimatorController = Current.armsOverride;
            arms.ResetTrigger(UnequipId);
            arms.Play("Equip", 0, 0f);
            yield return new WaitForSeconds(Current.equipTime);
            switching = false;
        }

        // ---------------------------------------------------------------- per frame
        void Update()
        {
            if (IsDead) return;
            float speed = cc ? new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude : 0f;
            arms.SetFloat(SpeedId, speed, 0.08f, Time.deltaTime);
            for (int k = 0; k < Mathf.Min(9, owned.Count); k++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + k)) StartCoroutine(SwitchTo(k, false));
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (owned.Count > 1 && Mathf.Abs(wheel) > 0.01f)
                StartCoroutine(SwitchTo((index + (wheel > 0 ? 1 : owned.Count - 1)) % owned.Count, false));
            if (Input.GetKeyDown(pickupKey)) TryPickup();
            if (!Current || switching) return;
            if (Input.GetKeyDown(dropKey)) { DropCurrent(); return; }

            bool wantFire = Current.automatic ? Input.GetButton(fireButton) : Input.GetButtonDown(fireButton);
            if (wantFire && !Current.IsReloading && Current.Fire(mainCamera))
            {
                arms.SetTrigger(ShootId);
                recoilTarget += new Vector3(-Current.recoilPitch, Random.Range(-Current.recoilYaw, Current.recoilYaw), 0f);
            }
            else if (wantFire && Current.AmmoInMag == 0 && Current.CanReload) StartReload();
            if (Input.GetKeyDown(reloadKey) && Current.CanReload) StartReload();
            if (Input.GetKeyDown(inspectKey) && !Current.IsReloading) arms.SetTrigger(InspectId);

            // reload is driven by the Reload state's normalised time (the magazine follows the left hand)
            if (Current.IsReloading)
            {
                var st = arms.GetCurrentAnimatorStateInfo(0);
                var nx = arms.GetNextAnimatorStateInfo(0);
                bool inReload = st.shortNameHash == ReloadState || (arms.IsInTransition(0) && nx.shortNameHash == ReloadState);
                float t = st.shortNameHash == ReloadState ? st.normalizedTime : (nx.shortNameHash == ReloadState ? nx.normalizedTime : 1f);
                bool started = Time.time - reloadStart > 0.15f;          // give the Animator time to enter the state
                if (inReload) Current.UpdateReload(Mathf.Clamp01(t));
                if ((started && !inReload) || (st.shortNameHash == ReloadState && st.normalizedTime >= 0.98f)) Current.EndReload();
            }
        }

        float reloadStart;

        void StartReload()
        {
            reloadStart = Time.time;
            Current.BeginReload();
            arms.SetTrigger(ReloadId);
        }

        void LateUpdate()
        {
            // camera: FP_Camera bone motion (shot kick, death fall) + spring recoil
            recoilTarget = Vector3.Lerp(recoilTarget, Vector3.zero, recoilReturnSpeed * Time.deltaTime);
            recoilCurrent = Vector3.Lerp(recoilCurrent, recoilTarget, recoilSnappiness * Time.deltaTime);
            Vector3 p = camBasePos; Quaternion r = camBaseRot;
            if (fpCamera)
            {
                var bp = arms.transform.InverseTransformPoint(fpCamera.position) - camRestPos;
                var br = (Quaternion.Inverse(arms.transform.rotation) * fpCamera.rotation) * Quaternion.Inverse(camRestRot);
                p += bp; r = br * r;
            }
            mainCamera.transform.localPosition = p;
            mainCamera.transform.localRotation = Quaternion.Euler(recoilCurrent) * r;
            // weapon sway (mouse look lag) on the arms
            Vector2 look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            sway = Vector2.Lerp(sway, -look * swayAmount, swaySmooth * Time.deltaTime);
            arms.transform.localPosition = armsBasePos + new Vector3(sway.x, sway.y, 0f) * 0.5f;
        }

        void TryPickup()
        {
            if (!Physics.Raycast(mainCamera.transform.position, mainCamera.transform.forward, out var hit, pickupDistance,
                                 ~0, QueryTriggerInteraction.Collide)) return;
            var p = hit.collider.GetComponentInParent<SSWeaponPickup>();
            if (!p || !p.fpPrefab) return;
            AddWeapon(p.fpPrefab, p, true);
            Destroy(p.gameObject);
        }

        public void Die()
        {
            if (IsDead) return;
            IsDead = true;
            if (Current) Current.CancelReload();
            arms.SetBool(DeadId, true);
        }

        public void Revive()
        {
            IsDead = false;
            arms.SetBool(DeadId, false);
            arms.Play("Equip", 0, 0f);
        }
    }
}
