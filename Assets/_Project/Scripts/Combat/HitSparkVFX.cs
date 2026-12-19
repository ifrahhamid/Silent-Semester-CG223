using SilentSemester.Systems.Pooling;
using UnityEngine;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Pooled impact spark effect spawned when bullets or melee strikes hit an enemy or wall.
    /// Automatically returns to PoolManager after its particle burst finishes.
    /// </summary>
    public class HitSparkVFX : MonoBehaviour, IPoolable
    {
        [SerializeField] private float lifetime = 0.35f;
        private ParticleSystem _particles;
        private float _despawnTime;

        private void Awake()
        {
            _particles = GetComponent<ParticleSystem>();
        }

        public void OnSpawnedFromPool()
        {
            _despawnTime = Time.time + lifetime;
            if (_particles != null)
            {
                _particles.Clear(true);
                _particles.Play(true);
            }
        }

        public void OnReturnedToPool()
        {
            if (_particles != null)
            {
                _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void OnEnable()
        {
            if (_despawnTime <= Time.time)
            {
                _despawnTime = Time.time + lifetime;
            }
        }

        private void Update()
        {
            if (Time.time >= _despawnTime)
            {
                if (PoolManager.Instance != null)
                    PoolManager.Instance.Despawn(gameObject);
                else
                    Destroy(gameObject);
            }
        }
    }
}
