using System;
using UnityEngine;

namespace SilentSemester.Systems
{
    /// <summary>
    /// Tracks the global Campus Noise Meter (0 to 100) for Silent Semester.
    /// Exact GDD rules:
    /// - Gunshots add noise (+2 Pistol, +3 SMG, +5 Rifle) and alert nearby zombies.
    /// - Screamers add continuous noise (+4/sec) while alive.
    /// - Decays at 6/sec when not firing; Quiet Zones double decay to 12/sec.
    /// - Reaching 100 triggers the Campus Siren (spawning 6 fast Runners) and resets noise to 50.
    /// </summary>
    public class NoiseSystem : MonoBehaviour
    {
        public static NoiseSystem Instance { get; private set; }

        [Header("Noise Meter Settings (GDD Rules)")]
        [SerializeField] private float maxNoise = 100f;
        [SerializeField] private float decayPerSecond = 6f;
        [SerializeField] private float quietZoneDecayMultiplier = 2f;
        [SerializeField] private float decayDelay = 0.6f;

        [Header("Siren Rules (GDD)")]
        [Tooltip("When false (e.g. Level 1 tutorial), noise caps at 95 and cannot trigger the Siren.")]
        [SerializeField] private bool sirenEnabled = true;
        [SerializeField] private float noiseAfterSirenReset = 50f;
        [SerializeField] private float sirenRetriggerCooldown = 4f;

        public float CurrentNoise { get; private set; }
        public float MaxNoise => maxNoise;
        public float NormalizedNoise => maxNoise > 0f ? CurrentNoise / maxNoise : 0f;
        public bool IsInQuietZone => _quietZoneOverlapCount > 0;
        public int SirenTriggerCount { get; private set; }
        public bool IsSirenActive { get; private set; }

        public event Action<float, float> OnNoiseChanged;
        public event Action<Vector3, float> OnNoiseEmitted;
        public event Action<Vector3, float, float> OnDecoyEmitted;
        public event Action<bool> OnQuietZoneChanged;

        /// <summary>Fired whenever noise hits 100: passes (triggerWorldPosition, totalSirenCount).</summary>
        public event Action<Vector3, int> OnSirenTriggered;

        private float _lastNoiseTime = -999f;
        private float _nextAllowedSirenTime;
        private int _quietZoneOverlapCount;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            CurrentNoise = 0f;
            SirenTriggerCount = 0;
            OnNoiseChanged?.Invoke(CurrentNoise, maxNoise);
        }

        private void Update()
        {
            if (CurrentNoise > 0f && Time.time - _lastNoiseTime >= decayDelay)
            {
                float rate = decayPerSecond * (IsInQuietZone ? quietZoneDecayMultiplier : 1f);
                CurrentNoise = Mathf.Max(0f, CurrentNoise - rate * Time.deltaTime);
                OnNoiseChanged?.Invoke(CurrentNoise, maxNoise);
            }
        }

        /// <summary>
        /// Adds discrete noise (e.g. gunshots) and alerts zombies within hearingRadius.
        /// </summary>
        public void AddNoise(float amount, Vector3 sourcePosition, float hearingRadius = 18f)
        {
            if (amount <= 0f)
                return;

            _lastNoiseTime = Time.time;
            ApplyNoiseDelta(amount, sourcePosition);
            OnNoiseEmitted?.Invoke(sourcePosition, hearingRadius);
        }

        /// <summary>
        /// Adds continuous noise (e.g. Screamer zombie +4/sec while alive) without spamming impulse events.
        /// </summary>
        public void AddContinuousNoise(float amountThisFrame, Vector3 sourcePosition)
        {
            if (amountThisFrame <= 0f)
                return;

            _lastNoiseTime = Time.time;
            ApplyNoiseDelta(amountThisFrame, sourcePosition);
        }

        private void ApplyNoiseDelta(float amount, Vector3 sourcePosition)
        {
            float cap = sirenEnabled ? maxNoise : maxNoise - 5f;
            CurrentNoise = Mathf.Clamp(CurrentNoise + amount, 0f, cap);

            if (sirenEnabled && CurrentNoise >= maxNoise && Time.time >= _nextAllowedSirenTime)
            {
                _nextAllowedSirenTime = Time.time + sirenRetriggerCooldown;
                SirenTriggerCount++;
                CurrentNoise = noiseAfterSirenReset; // GDD: drops noise to 50 after triggering Siren!
                OnNoiseChanged?.Invoke(CurrentNoise, maxNoise);
                OnSirenTriggered?.Invoke(sourcePosition, SirenTriggerCount);
                return;
            }

            OnNoiseChanged?.Invoke(CurrentNoise, maxNoise);
        }

        /// <summary>
        /// Broadcasts an Alarm-Clock Decoy lure that pulls nearby zombies without raising the Siren meter.
        /// </summary>
        public void EmitDecoyNoise(Vector3 decoyPosition, float hearingRadius = 20f, float duration = 5f)
        {
            OnDecoyEmitted?.Invoke(decoyPosition, hearingRadius, duration);
        }

        public void EnterQuietZone()
        {
            bool wasQuiet = IsInQuietZone;
            _quietZoneOverlapCount++;
            if (!wasQuiet && IsInQuietZone)
                OnQuietZoneChanged?.Invoke(true);
        }

        public void ExitQuietZone()
        {
            bool wasQuiet = IsInQuietZone;
            _quietZoneOverlapCount = Mathf.Max(0, _quietZoneOverlapCount - 1);
            if (wasQuiet && !IsInQuietZone)
                OnQuietZoneChanged?.Invoke(false);
        }

        public void SetSirenActiveState(bool active)
        {
            IsSirenActive = active;
        }

        public void SetSirenEnabled(bool enabled)
        {
            sirenEnabled = enabled;
        }
    }
}
