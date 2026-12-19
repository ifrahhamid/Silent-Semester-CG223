using SilentSemester.Systems.Pooling;
using UnityEngine;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Pooled projectile moved forward with a per-frame raycast step so fast bullets
    /// never tunnel through enemies or corridor walls. Spawns pooled HitSparkVFX on impact.
    /// </summary>
    public class Projectile : MonoBehaviour, IPoolable
    {
        [Header("Projectile Settings")]
        [SerializeField] private float speed = 34f;
        [SerializeField] private float lifetime = 2f;
        [SerializeField] private LayerMask hitLayers;

        private float _damage = 10f;
        private float _spawnTime;
        private GameObject _hitSparkPrefab;

        /// <summary>
        /// Configures damage, collision layers, and optional pooled impact spark prefab.
        /// </summary>
        public void Initialize(float damageAmount, LayerMask layersToHit, GameObject hitSparkPrefab = null)
        {
            _damage = damageAmount;
            hitLayers = layersToHit;
            _hitSparkPrefab = hitSparkPrefab;
            _spawnTime = Time.time;
        }

        public void OnSpawnedFromPool()
        {
            _spawnTime = Time.time;
        }

        public void OnReturnedToPool()
        {
            _hitSparkPrefab = null;
        }

        private void OnEnable()
        {
            _spawnTime = Time.time;
        }

        private void Update()
        {
            if (Time.time - _spawnTime >= lifetime)
            {
                DespawnSelf();
                return;
            }

            float stepDistance = speed * Time.deltaTime;
            Vector3 currentPos = transform.position;
            Vector3 direction = transform.forward;

            // Cast along this frame's travel segment to guarantee accurate hits.
            if (Physics.Raycast(currentPos, direction, out RaycastHit hit, stepDistance, hitLayers, QueryTriggerInteraction.Ignore))
            {
                Health targetHealth = hit.collider.GetComponentInParent<Health>();
                if (targetHealth != null && !targetHealth.IsDead)
                {
                    targetHealth.TakeDamage(_damage);
                }

                if (_hitSparkPrefab != null && PoolManager.Instance != null)
                {
                    PoolManager.Instance.Spawn(_hitSparkPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                }

                DespawnSelf();
                return;
            }

            transform.position = currentPos + direction * stepDistance;
        }

        private void DespawnSelf()
        {
            if (PoolManager.Instance != null)
            {
                PoolManager.Instance.Despawn(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
