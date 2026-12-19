// Silent Semester - drives the player Animator Controllers (first-person viewmodel + optional third-person body).
// Parameters: Speed (m/s), Shoot (trigger), Dead (bool); TP also RunSpeedMultiplier (= speed / 3.0, the authored run speed).
using UnityEngine;

namespace SilentSemester
{
    public class SSPlayerAnimDriver : MonoBehaviour
    {
        [Tooltip("Viewmodel animator (AC_Player_FP).")] public Animator fpAnimator;
        [Tooltip("Optional full-body animator (AC_Player_TP) - shadow body, other players, cut-scenes.")] public Animator tpAnimator;
        [Tooltip("Weapon_Muzzle bone of the viewmodel (muzzle flash / raycast origin).")] public Transform muzzle;
        [Tooltip("Optional muzzle-flash effect, spawned at the muzzle for each shot.")] public GameObject muzzleFlashPrefab;
        [Tooltip("Speed the Run clips were authored for (m/s). Stance feet move at exactly this speed.")] public float authoredRunSpeed = 3.0f;
        [Tooltip("Minimum time between shots (s). The Shoot clips last 0.4 s; recoil is settled after 0.3 s.")] public float fireInterval = 0.18f;
        [Tooltip("Smoothing of the Speed parameter (s).")] public float speedDamp = 0.08f;

        CharacterController cc;
        Vector3 lastPos;
        float nextShot;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int ShootId = Animator.StringToHash("Shoot");
        static readonly int DeadId = Animator.StringToHash("Dead");
        static readonly int RunMulId = Animator.StringToHash("RunSpeedMultiplier");
        public bool IsDead { get; private set; }

        void Awake() { cc = GetComponent<CharacterController>(); lastPos = transform.position; }

        void Update()
        {
            Vector3 v = cc ? cc.velocity : (transform.position - lastPos) / Mathf.Max(Time.deltaTime, 1e-5f);
            lastPos = transform.position;
            float speed = new Vector3(v.x, 0, v.z).magnitude;
            foreach (var a in new[] { fpAnimator, tpAnimator })
            {
                if (!a) continue;
                a.SetFloat(SpeedId, IsDead ? 0f : speed, speedDamp, Time.deltaTime);
            }
            if (tpAnimator) tpAnimator.SetFloat(RunMulId, Mathf.Clamp(speed / authoredRunSpeed, 0.6f, 1.6f));
        }

        /// Call from your weapon code when a shot is fired. Returns false while dead or between shots.
        public bool Fire()
        {
            if (IsDead || Time.time < nextShot) return false;
            nextShot = Time.time + fireInterval;
            if (fpAnimator) fpAnimator.SetTrigger(ShootId);
            if (tpAnimator) tpAnimator.SetTrigger(ShootId);
            if (muzzleFlashPrefab && muzzle)
            {
                var fx = Instantiate(muzzleFlashPrefab, muzzle.position, muzzle.rotation, muzzle);
                Destroy(fx, 0.25f);
            }
            return true;
        }

        public void Die()
        {
            if (IsDead) return;
            IsDead = true;
            foreach (var a in new[] { fpAnimator, tpAnimator })
                if (a) a.SetBool(DeadId, true);
            if (tpAnimator && tpAnimator.layerCount > 1) tpAnimator.SetLayerWeight(1, 0f);   // stop the upper-body shoot layer
        }

        public void Revive()
        {
            IsDead = false;
            foreach (var a in new[] { fpAnimator, tpAnimator })
                if (a) { a.SetBool(DeadId, false); a.Rebind(); }
            if (tpAnimator && tpAnimator.layerCount > 1) tpAnimator.SetLayerWeight(1, 1f);
        }
    }
}
