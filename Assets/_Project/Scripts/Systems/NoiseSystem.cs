using System;
using UnityEngine;

namespace SilentSemester.Systems
{
    /// <summary>
    /// Tracks the global Campus Noise Meter (0 to 100) for Silent Semester.
    /// Every gunshot adds noise and alerts nearby zombies; when the player stops
    /// making noise, the meter decays automatically at 6 units per second (per GDD).
    /// </summary>
    public class NoiseSystem : MonoBehaviour
    {
        public static NoiseSystem Instance { get; private set; }

        [Header("Noise Meter Settings (GDD Rules)")]
        [Tooltip("Maximum noise value (100 triggers the Siren in later milestones).")]
        [SerializeField] private float maxNoise = 100f;

        [Tooltip("How fast noise falls per second while the player is not firing.")]
        [SerializeField] private float decayPerSecond = 6f;

        [Tooltip("Short delay after a loud sound before noise starts decaying.")]
        [SerializeField] private float decayDelay = 0.6f;

        /// <summary>Current noise level (0 to MaxNoise).</summary>
        public float CurrentNoise { get; private set; }

        /// <summary>Maximum noise level (default 100).</summary>
        public float MaxNoise => maxNoise;

        /// <summary>Normalized noise value from 0 to 1 (useful for UI bars).</summary>
        public float NormalizedNoise => maxNoise > 0f ? CurrentNoise / maxNoise : 0f;

        /// <summary>Fired whenever the noise meter changes: (currentNoise, maxNoise).</summary>
        public event Action<float, float> OnNoiseChanged;

        /// <summary>Fired when a sound is emitted so zombies can hear it: (worldPosition, noiseRadius).</summary>
        public event Action<Vector3, float> OnNoiseEmitted;

        /// <summary>Fired when an Alarm-Clock Decoy rings: (worldPosition, hearingRadius, durationSeconds).</summary>
        public event Action<Vector3, float, float> OnDecoyEmitted;

        private float _lastNoiseTime = -999f;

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
            OnNoiseChanged?.Invoke(CurrentNoise, maxNoise);
        }

        private void Update()
        {
            // Decay noise automatically once the player stops firing.
            if (CurrentNoise > 0f && Time.time - _lastNoiseTime >= decayDelay)
            {
                CurrentNoise = Mathf.Max(0f, CurrentNoise - decayPerSecond * Time.deltaTime);
                OnNoiseChanged?.Invoke(CurrentNoise, maxNoise);
            }
        }

        /// <summary>
        /// Adds noise to the meter and broadcasts the sound position so enemies can hear it.
        /// </summary>
        /// <param name="amount">Noise points to add (e.g., +2 for the starting pistol).</param>
        /// <param name="sourcePosition">World position where the sound happened.</param>
        /// <param name="hearingRadius">How far away zombies can hear this sound (meters).</param>
        public void AddNoise(float amount, Vector3 sourcePosition, float hearingRadius = 18f)
        {
            if (amount <= 0f)
                return;

            _lastNoiseTime = Time.time;
            CurrentNoise = Mathf.Clamp(CurrentNoise + amount, 0f, maxNoise);
            OnNoiseChanged?.Invoke(CurrentNoise, maxNoise);
            OnNoiseEmitted?.Invoke(sourcePosition, hearingRadius);
        }

        /// <summary>
        /// Broadcasts an Alarm-Clock Decoy lure that pulls nearby zombies toward decoyPosition
        /// without filling the player's Siren meter (per GDD: decoy attracts walkers to a spot).
        /// </summary>
        public void EmitDecoyNoise(Vector3 decoyPosition, float hearingRadius = 20f, float duration = 5f)
        {
            OnDecoyEmitted?.Invoke(decoyPosition, hearingRadius, duration);
        }
    }
}
