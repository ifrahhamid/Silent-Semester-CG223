// Silent Semester - world weapon (pickup placed in a level, or a weapon the player dropped).
// On the root of PF_<Weapon>_World (built from SK_<Weapon>_World.fbx: one atlas material, convex UCX collider).
// Placed pickups float and spin like the environment pack's gameplay props; dropped weapons use physics.
using UnityEngine;

namespace SilentSemester
{
    [RequireComponent(typeof(Rigidbody))]
    public class SSWeaponPickup : MonoBehaviour
    {
        [Tooltip("First-person prefab given to the player (PF_<Weapon>_FP).")]
        public SSWeapon fpPrefab;
        public int ammoInMag = 15;
        public int ammoReserve = 30;
        [Tooltip("Placed pickups hover and spin until collected; dropped weapons lie on the floor.")]
        public bool displayMode = true;
        public float spinDegreesPerSecond = 45f;
        public float bobHeight = 0.05f;
        public float hoverHeight = 0.35f;

        Rigidbody rb;
        Vector3 basePos;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            basePos = transform.position;
            if (displayMode) { rb.isKinematic = true; transform.position = basePos + Vector3.up * hoverHeight; }
        }

        public void SetDropped()
        {
            displayMode = false;
            if (!rb) rb = GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        void Update()
        {
            if (!displayMode) return;
            transform.Rotate(0f, spinDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            transform.position = basePos + Vector3.up * (hoverHeight + Mathf.Sin(Time.time * 2f) * bobHeight);
        }
    }
}
