using UnityEngine;

namespace SilentSemester.Environment
{
    /// <summary>Gentle up/down bob for pickups. Moves the transform it sits on, so the
    /// tool puts it on the visual mesh child, not on the prefab root.</summary>
    public class SSBobber : MonoBehaviour
    {
        public float height = 0.08f;
        public float speed = 2f;
        public float baseOffset = 0.35f; // pickups float above the floor
        private Vector3 _start;

        private void Start() { _start = transform.localPosition; }

        private void Update()
        {
            var p = _start;
            p.y += baseOffset + Mathf.Sin(Time.time * speed) * height;
            transform.localPosition = p;
        }
    }
}
