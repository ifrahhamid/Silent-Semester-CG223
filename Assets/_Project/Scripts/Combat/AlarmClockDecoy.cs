using SilentSemester.Systems;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using UnityEngine;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Throwable Alarm-Clock Decoy (per Silent Semester GDD).
    /// Uses Rigidbody throw physics, arms briefly after landing, then rings loudly
    /// to attract nearby zombies away from the player without raising the Siren meter.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class AlarmClockDecoy : MonoBehaviour, IPoolable
    {
        [Header("Decoy Settings")]
        [SerializeField] private float armDelay = 0.8f;
        [SerializeField] private float ringDuration = 6.0f;
        [SerializeField] private float lureRadius = 20f;
        [SerializeField] private float pulseInterval = 0.8f;
        [SerializeField] private Light pulseLight;

        private Rigidbody _rb;
        private AudioSource _audio;
        private float _armTime;
        private float _endTime;
        private float _nextPulseTime;
        private bool _ringing;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _audio = GetComponent<AudioSource>();
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 1f;
                _audio.maxDistance = 24f;
                _audio.volume = 0.7f;
            }
        }

        public void OnSpawnedFromPool()
        {
            _ringing = false;
            _armTime = Time.time + armDelay;
            _endTime = _armTime + ringDuration;
            _nextPulseTime = 0f;

            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            if (pulseLight != null)
            {
                pulseLight.enabled = false;
            }
        }

        public void OnReturnedToPool()
        {
            _ringing = false;
            if (pulseLight != null) pulseLight.enabled = false;
            if (_audio != null) _audio.Stop();
        }

        /// <summary>
        /// Launches the decoy forward using real Rigidbody impulse force.
        /// </summary>
        public void Throw(Vector3 velocity)
        {
            OnSpawnedFromPool();
            if (_rb != null)
            {
                _rb.AddForce(velocity, ForceMode.VelocityChange);
                _rb.AddTorque(Random.insideUnitSphere * 4f, ForceMode.VelocityChange);
            }
        }

        private void Update()
        {
            if (Time.time < _armTime)
                return;

            if (!_ringing)
            {
                _ringing = true;
            }

            if (Time.time >= _endTime)
            {
                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(gameObject);
                else
                    Destroy(gameObject);
                return;
            }

            // Visual ring shake + flashing amber light
            if (pulseLight != null)
            {
                pulseLight.enabled = Mathf.Sin(Time.time * 24f) > 0f;
            }

            if (Time.time >= _nextPulseTime)
            {
                _nextPulseTime = Time.time + pulseInterval;
                if (_audio != null)
                {
                    _audio.PlayOneShot(ProceduralSfx.GetAlarmRing(), SaveManager.SfxVolume);
                }

                if (NoiseSystem.Instance != null)
                {
                    NoiseSystem.Instance.EmitDecoyNoise(transform.position, lureRadius, 2.5f);
                }
            }
        }
    }
}
