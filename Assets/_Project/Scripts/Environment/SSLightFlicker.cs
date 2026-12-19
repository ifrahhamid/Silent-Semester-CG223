using UnityEngine;

namespace SilentSemester.Environment
{
    /// <summary>Failing-fluorescent flicker: random short dropouts and buzzes.</summary>
    public class SSLightFlicker : MonoBehaviour
    {
        public float minIntensity = 0f;
        public float maxIntensity = 3f;
        [Range(0, 1)] public float flickerChance = 0.08f;
        private Light _light;
        private float _next;

        private void Awake() { _light = GetComponent<Light>(); }

        private void Update()
        {
            if (_light == null || Time.time < _next) return;
            bool off = Random.value < flickerChance;
            _light.intensity = off ? Random.Range(minIntensity, maxIntensity * 0.3f) : maxIntensity * Random.Range(0.85f, 1f);
            _next = Time.time + (off ? Random.Range(0.03f, 0.12f) : Random.Range(0.1f, 1.5f));
        }
    }
}
