using UnityEngine;

namespace SilentSemester.Environment
{
    /// <summary>Spins an object around an axis (coins, pickups, the siren's rotating light).</summary>
    public class SSRotator : MonoBehaviour
    {
        public Vector3 axis = Vector3.up;
        public float degreesPerSecond = 90f;
        public bool onlyWhenLightEnabled = false;
        private Light _light;

        private void Awake() { _light = GetComponent<Light>(); }

        private void Update()
        {
            if (onlyWhenLightEnabled && _light != null && !_light.enabled) return;
            transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
