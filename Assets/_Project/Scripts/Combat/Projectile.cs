using SilentSemester.Enemies;
using SilentSemester.Systems.Pooling;
using UnityEngine;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Pooled projectile moved forward with a per-frame raycast step so fast bullets
    /// never tunnel through enemies or corridor walls.
    /// Supports ZombieHitbox headshots, NavMesh-safe knockback, pooled Blood VFX on zombies,
    /// HitSparkVFX on walls, and optional TrailRenderer bullet tracers.
    /// </summary>
    public class Projectile : MonoBehaviour, IPoolable
    {
        [Header("Projectile Settings")]
        [SerializeField] private float speed = 42f;
        [SerializeField] private float lifetime = 1.8f;
        [SerializeField] private LayerMask hitLayers;

        private float _damage = 10f;
        private float _knockbackForce = 3.0f;
        private float _spawnTime;
        private GameObject _hitSparkPrefab;
        private GameObject _bloodVfxPrefab;
        private TrailRenderer _trail;

        private void Awake()
        {
            _trail = GetComponent<TrailRenderer>();
        }

        public void Initialize(float damageAmount, LayerMask layersToHit, GameObject hitSparkPrefab = null, GameObject bloodVfxPrefab = null, float knockbackForce = 3.0f)
        {
            _damage = damageAmount;
            hitLayers = layersToHit;
            _hitSparkPrefab = hitSparkPrefab;
            _bloodVfxPrefab = bloodVfxPrefab;
            _knockbackForce = knockbackForce;
            _spawnTime = Time.time;
            if (_trail != null) _trail.Clear();
        }

        public void OnSpawnedFromPool()
        {
            _spawnTime = Time.time;
            if (_trail != null) _trail.Clear();
        }

        public void OnReturnedToPool()
        {
            _hitSparkPrefab = null;
            _bloodVfxPrefab = null;
            if (_trail != null) _trail.Clear();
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

            if (Physics.Raycast(currentPos, direction, out RaycastHit hit, stepDistance, hitLayers, QueryTriggerInteraction.Ignore))
            {
                bool hitEnemy = false;
                var hitbox = hit.collider.GetComponent<ZombieHitbox>();
                var enemy = hitbox != null ? hitbox.Owner : hit.collider.GetComponentInParent<EnemyController>();

                if (enemy != null && !enemy.IsDead)
                {
                    hitEnemy = true;
                    bool isHeadshot = hitbox != null && hitbox.IsHead;
                    enemy.ApplyHitImpact(_damage, direction, _knockbackForce, isHeadshot);
                }
                else
                {
                    Health targetHealth = hit.collider.GetComponentInParent<Health>();
                    if (targetHealth != null && !targetHealth.IsDead)
                    {
                        hitEnemy = true;
                        targetHealth.TakeDamage(_damage, currentPos);
                    }
                }

                GameObject vfxPrefab = (hitEnemy && _bloodVfxPrefab != null) ? _bloodVfxPrefab : _hitSparkPrefab;
                if (vfxPrefab != null && PoolManager.Instance != null)
                {
                    PoolManager.Instance.Spawn(vfxPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                }

                DespawnSelf();
                return;
            }

            transform.position = currentPos + direction * stepDistance;
        }

        private void DespawnSelf()
        {
            if (PoolManager.Instance != null)
                PoolManager.Instance.Despawn(gameObject);
            else
                Destroy(gameObject);
        }
    }
}
