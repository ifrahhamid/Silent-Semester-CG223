using SilentSemester.Player;
using SilentSemester.Systems;
using UnityEngine;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Automatically detects the nearest living enemy within range and line-of-sight,
    /// aims the player toward it, fires projectiles at the configured fire rate,
    /// and emits gunshot noise to the NoiseSystem.
    /// </summary>
    public class AutoWeapon : MonoBehaviour
    {
        [Header("Weapon Stats (GDD Starting Pistol)")]
        [Tooltip("Maximum auto-targeting distance in meters.")]
        [SerializeField] private float targetingRange = 12f;

        [Tooltip("Shots fired per second (GDD starter pistol = 2 shots/sec).")]
        [SerializeField] private float fireRate = 2f;

        [Tooltip("Damage dealt per bullet (GDD starter pistol = 10 dmg).")]
        [SerializeField] private float damagePerShot = 10f;

        [Tooltip("Noise added to the Noise Meter per shot (GDD starter pistol = +2).")]
        [SerializeField] private float noisePerShot = 2f;

        [Tooltip("How far away zombies can hear gunshots (meters).")]
        [SerializeField] private float gunshotHearingRadius = 22f;

        [Header("References & Layers")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private Projectile projectilePrefab;
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private LayerMask obstacleLayer;

        private Health _playerHealth;
        private PlayerMovement _playerMovement;
        private float _nextFireTime;

        /// <summary>The enemy currently targeted by the auto-weapon, or null if none in range.</summary>
        public Health CurrentTarget { get; private set; }

        private void Awake()
        {
            _playerHealth = GetComponent<Health>();
            _playerMovement = GetComponent<PlayerMovement>();
        }

        private void Update()
        {
            // Stop targeting and firing if the player is dead.
            if (_playerHealth != null && _playerHealth.IsDead)
            {
                ClearTarget();
                return;
            }

            CurrentTarget = FindNearestVisibleEnemy();

            // Tell PlayerMovement to face the active zombie while locking on.
            if (_playerMovement != null)
            {
                _playerMovement.OverrideLookTarget = CurrentTarget != null ? CurrentTarget.transform : null;
            }

            if (CurrentTarget != null && Time.time >= _nextFireTime)
            {
                FireAt(CurrentTarget);
                _nextFireTime = Time.time + (1f / Mathf.Max(0.1f, fireRate));
            }
        }

        /// <summary>
        /// Searches within targetingRange for the closest living enemy with clear line-of-sight.
        /// </summary>
        private Health FindNearestVisibleEnemy()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, targetingRange, enemyLayer, QueryTriggerInteraction.Ignore);

            Health nearest = null;
            float shortestSqrDist = float.MaxValue;
            Vector3 eyeOrigin = transform.position + Vector3.up * 1.1f;

            for (int i = 0; i < hits.Length; i++)
            {
                Health candidate = hits[i].GetComponentInParent<Health>();
                if (candidate == null || candidate.IsDead)
                    continue;

                Vector3 targetPoint = candidate.transform.position + Vector3.up * 1.0f;
                Vector3 toTarget = targetPoint - eyeOrigin;
                float sqrDist = toTarget.sqrMagnitude;

                if (sqrDist >= shortestSqrDist)
                    continue;

                // Ensure no corridor wall or pillar is blocking the shot.
                if (Physics.Raycast(eyeOrigin, toTarget.normalized, Mathf.Sqrt(sqrDist), obstacleLayer, QueryTriggerInteraction.Ignore))
                    continue;

                shortestSqrDist = sqrDist;
                nearest = candidate;
            }

            return nearest;
        }

        /// <summary>
        /// Spawns a projectile aimed at the target and notifies the NoiseSystem.
        /// </summary>
        private void FireAt(Health target)
        {
            if (projectilePrefab == null)
                return;

            Vector3 spawnPos = firePoint != null
                ? firePoint.position
                : transform.position + Vector3.up * 1.05f + transform.forward * 0.7f;

            Vector3 aimPoint = target.transform.position + Vector3.up * 1.0f;
            Vector3 aimDir = (aimPoint - spawnPos).normalized;

            Projectile bullet = Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(aimDir));
            bullet.Initialize(damagePerShot, enemyLayer | obstacleLayer);

            if (NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.AddNoise(noisePerShot, transform.position, gunshotHearingRadius);
            }
        }

        private void ClearTarget()
        {
            CurrentTarget = null;
            if (_playerMovement != null)
            {
                _playerMovement.OverrideLookTarget = null;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.16f, 0.66f, 0.61f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, targetingRange);
        }
    }
}
