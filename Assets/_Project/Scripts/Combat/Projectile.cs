using UnityEngine;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Moves a fired projectile forward and uses a per-frame raycast step so fast
    /// bullets never tunnel through enemies or corridor walls.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        [Header("Projectile Settings")]
        [SerializeField] private float speed = 26f;
        [SerializeField] private float lifetime = 2f;
        [SerializeField] private LayerMask hitLayers;

        private float _damage = 10f;
        private float _spawnTime;

        /// <summary>
        /// Configures damage and target layers right after spawning.
        /// </summary>
        public void Initialize(float damageAmount, LayerMask layersToHit)
        {
            _damage = damageAmount;
            hitLayers = layersToHit;
            _spawnTime = Time.time;
        }

        private void OnEnable()
        {
            _spawnTime = Time.time;
        }

        private void Update()
        {
            if (Time.time - _spawnTime >= lifetime)
            {
                Destroy(gameObject);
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

                Destroy(gameObject);
                return;
            }

            transform.position = currentPos + direction * stepDistance;
        }
    }
}
