// Silent Semester - applies the viewmodel's FP_Camera bone animation (shot kick, death fall) to the camera.
// Hierarchy: CameraHolder (mouse look) > MainCamera (this) and CameraHolder > FP_Viewmodel (local transform zero).
// Only the bone's motion relative to its rest pose is applied, so axis conventions do not matter, and there is
// no feedback loop because the viewmodel is a sibling of the camera, not its child.
using UnityEngine;

namespace SilentSemester
{
    [DefaultExecutionOrder(1000)]
    public class SSFPCameraFollow : MonoBehaviour
    {
        public Transform viewmodelRoot;
        public Transform cameraBone;
        [Range(0f, 1f)] public float strength = 1f;
        Vector3 restPos; Quaternion restRot; Vector3 basePos; Quaternion baseRot; bool ok;

        void Start()
        {
            ok = viewmodelRoot && cameraBone;
            if (!ok) { Debug.LogWarning("SSFPCameraFollow: assign viewmodelRoot and cameraBone (FP_Camera)."); return; }
            // rest pose of the bone in viewmodel space, taken from the bind pose (no animation sampled yet)
            restPos = viewmodelRoot.InverseTransformPoint(cameraBone.position);
            restRot = Quaternion.Inverse(viewmodelRoot.rotation) * cameraBone.rotation;
            basePos = transform.localPosition; baseRot = transform.localRotation;
        }

        /// Call after respawn if the camera holder was re-parented.
        public void Recalibrate() { Start(); }

        void LateUpdate()
        {
            if (!ok) return;
            var p = viewmodelRoot.InverseTransformPoint(cameraBone.position) - restPos;
            var r = (Quaternion.Inverse(viewmodelRoot.rotation) * cameraBone.rotation) * Quaternion.Inverse(restRot);
            transform.localPosition = basePos + p * strength;
            transform.localRotation = Quaternion.Slerp(Quaternion.identity, r, strength) * baseRot;
        }
    }
}
