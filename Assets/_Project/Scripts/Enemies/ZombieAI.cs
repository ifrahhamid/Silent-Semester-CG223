using System.Collections;
using SilentSemester.Combat;
using SilentSemester.Systems;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Enemies
{
    /// <summary>
    /// NavMesh zombie controller for Silent Semester.
    /// States: Idle -> Investigating (Alarm-Clock Decoy) / Chasing -> Attacking -> Dead.
    /// Triggers the Attack animation first, then applies player damage at the swing impact frame.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Health))]
    public class ZombieAI : MonoBehaviour
    {
        public enum ZombieState
        {
            Idle,
            Investigating,
            Chasing,
            Dead
        }

        [Header("Detection Settings")]
        [Tooltip("Distance at which the zombie spots the player in the corridor (meters).")]
        [SerializeField] private float sightRange = 13f;

        [Tooltip("Obstacle layers that block the zombie's line-of-sight.")]
        [SerializeField] private LayerMask obstacleLayer;

        [Header("Combat Settings")]
        [Tooltip("Distance at which the zombie starts an attack swing (meters).")]
        [SerializeField] private float attackRange = 1.9f;

        [Tooltip("Damage dealt to the player when the attack swing connects.")]
        [SerializeField] private float attackDamage = 20f;

        [Tooltip("Delay from starting the Attack animation until the hit connects (seconds).")]
        [SerializeField] private float attackImpactDelay = 0.42f;

        [Tooltip("Total seconds between consecutive attack swings.")]
        [SerializeField] private float attackCooldown = 1.25f;

        [Header("Navigation & Death")]
        [Tooltip("How often the NavMesh destination refreshes while chasing (seconds).")]
        [SerializeField] private float repathInterval = 0.15f;

        [Tooltip("Seconds to leave the fallen zombie visible before destroying it.")]
        [SerializeField] private float deathDestroyDelay = 3.0f;

        [Tooltip("Optional dark material applied when no Animator is present (prototype fallback).")]
        [SerializeField] private Material deadMaterial;

        [Tooltip("Visual child root (contains the rigged zombie model and Animator).")]
        [SerializeField] private Transform modelRoot;

        private NavMeshAgent _agent;
        private Health _health;
        private Collider _collider;
        private Animator _animator;
        private Transform _playerTransform;
        private Health _playerHealth;

        private float _nextRepathTime;
        private float _nextAttackTime;
        private bool _isAttacking;
        private Vector3 _decoyTarget;
        private float _decoyUntilTime;
        private Coroutine _attackRoutine;

        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimAttack = Animator.StringToHash("Attack");
        private static readonly int AnimHit = Animator.StringToHash("Hit");
        private static readonly int AnimDead = Animator.StringToHash("Dead");

        /// <summary>Current AI state of this zombie.</summary>
        public ZombieState CurrentState { get; private set; } = ZombieState.Idle;

        /// <summary>True while an attack swing wind-up is in progress.</summary>
        public bool IsAttacking => _isAttacking;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<Health>();
            _collider = GetComponent<Collider>();

            if (modelRoot == null)
            {
                modelRoot = transform.Find("Model");
            }

            _animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            _health.OnDamaged += HandleDamaged;
            _health.OnDied += HandleDied;
            SubscribeNoise(true);
        }

        private void OnDisable()
        {
            _health.OnDamaged -= HandleDamaged;
            _health.OnDied -= HandleDied;
            SubscribeNoise(false);

            if (_attackRoutine != null)
            {
                StopCoroutine(_attackRoutine);
                _attackRoutine = null;
            }
            _isAttacking = false;
        }

        private void Start()
        {
            SubscribeNoise(true);

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                _playerTransform = playerObj.transform;
                _playerHealth = playerObj.GetComponent<Health>();
            }
        }

        private void SubscribeNoise(bool subscribe)
        {
            if (NoiseSystem.Instance == null)
                return;

            NoiseSystem.Instance.OnNoiseEmitted -= HandleNoiseEmitted;
            NoiseSystem.Instance.OnDecoyEmitted -= HandleDecoyEmitted;
            if (subscribe)
            {
                NoiseSystem.Instance.OnNoiseEmitted += HandleNoiseEmitted;
                NoiseSystem.Instance.OnDecoyEmitted += HandleDecoyEmitted;
            }
        }

        private void Update()
        {
            if (CurrentState == ZombieState.Dead || _playerTransform == null)
                return;

            if (_playerHealth != null && _playerHealth.IsDead)
            {
                if (_agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                }
                UpdateAnimatorSpeed(0f);
                return;
            }

            switch (CurrentState)
            {
                case ZombieState.Idle:
                    UpdateAnimatorSpeed(0f);
                    CheckForPlayerSight();
                    break;

                case ZombieState.Investigating:
                    UpdateInvestigateDecoy();
                    UpdateAnimatorSpeed(_agent.isOnNavMesh && !_agent.isStopped ? _agent.velocity.magnitude : 0f);
                    break;

                case ZombieState.Chasing:
                    UpdateChaseAndAttack();
                    UpdateAnimatorSpeed(_agent.isOnNavMesh && !_agent.isStopped ? _agent.velocity.magnitude : 0f);
                    break;
            }
        }

        private void CheckForPlayerSight()
        {
            Vector3 toPlayer = _playerTransform.position - transform.position;
            if (toPlayer.sqrMagnitude > sightRange * sightRange)
                return;

            Vector3 eyeOrigin = transform.position + Vector3.up * 1.2f;
            Vector3 targetPoint = _playerTransform.position + Vector3.up * 1.0f;
            Vector3 dir = targetPoint - eyeOrigin;

            if (!Physics.Raycast(eyeOrigin, dir.normalized, dir.magnitude, obstacleLayer, QueryTriggerInteraction.Ignore))
            {
                AlertZombie();
            }
        }

        private void UpdateInvestigateDecoy()
        {
            if (Time.time >= _decoyUntilTime)
            {
                CurrentState = ZombieState.Chasing;
                return;
            }

            if (_agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                if (Time.time >= _nextRepathTime)
                {
                    _agent.SetDestination(_decoyTarget);
                    _nextRepathTime = Time.time + repathInterval;
                }
            }
        }

        private void UpdateChaseAndAttack()
        {
            float distanceToPlayer = Vector3.Distance(transform.position, _playerTransform.position);

            if (distanceToPlayer <= attackRange || _isAttacking)
            {
                if (_agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                }

                // Face the player cleanly during the attack swing.
                Vector3 lookDir = _playerTransform.position - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(lookDir.normalized, Vector3.up),
                        Time.deltaTime * 12f);
                }

                if (!_isAttacking && distanceToPlayer <= attackRange && Time.time >= _nextAttackTime)
                {
                    _nextAttackTime = Time.time + attackCooldown;
                    _attackRoutine = StartCoroutine(PerformAttackSwing());
                }
            }
            else
            {
                if (_agent.isOnNavMesh)
                {
                    _agent.isStopped = false;
                    if (Time.time >= _nextRepathTime)
                    {
                        _agent.SetDestination(_playerTransform.position);
                        _nextRepathTime = Time.time + repathInterval;
                    }
                }
            }
        }

        /// <summary>
        /// Plays the Attack animation first, then deals damage when the swing connects
        /// (only if the zombie is still alive and the player hasn't backed out of reach).
        /// </summary>
        private IEnumerator PerformAttackSwing()
        {
            _isAttacking = true;

            if (_animator != null)
            {
                _animator.SetTrigger(AnimAttack);
            }

            // Wait for the arm swing to reach its impact frame.
            yield return new WaitForSeconds(attackImpactDelay);

            if (CurrentState != ZombieState.Dead && _playerTransform != null && _playerHealth != null && !_playerHealth.IsDead)
            {
                float distAtImpact = Vector3.Distance(transform.position, _playerTransform.position);
                if (distAtImpact <= attackRange + 0.55f)
                {
                    _playerHealth.TakeDamage(attackDamage);
                }
            }

            // Brief follow-through before resuming chase.
            yield return new WaitForSeconds(0.28f);
            _isAttacking = false;
            _attackRoutine = null;
        }

        public void AlertZombie()
        {
            if (CurrentState == ZombieState.Idle)
            {
                CurrentState = ZombieState.Chasing;
            }
        }

        private void HandleNoiseEmitted(Vector3 noisePosition, float hearingRadius)
        {
            if (CurrentState != ZombieState.Idle)
                return;

            float sqrDist = (noisePosition - transform.position).sqrMagnitude;
            if (sqrDist <= hearingRadius * hearingRadius)
            {
                AlertZombie();
            }
        }

        private void HandleDecoyEmitted(Vector3 decoyPosition, float hearingRadius, float duration)
        {
            if (CurrentState == ZombieState.Dead)
                return;

            float sqrDist = (decoyPosition - transform.position).sqrMagnitude;
            if (sqrDist <= hearingRadius * hearingRadius)
            {
                _decoyTarget = decoyPosition;
                _decoyUntilTime = Time.time + duration;
                CurrentState = ZombieState.Investigating;
            }
        }

        private void HandleDamaged(float amount)
        {
            AlertZombie();
            if (_animator != null && CurrentState != ZombieState.Dead)
            {
                _animator.SetTrigger(AnimHit);
            }
        }

        private void UpdateAnimatorSpeed(float speed)
        {
            if (_animator != null)
            {
                _animator.SetFloat(AnimSpeed, speed);
            }
        }

        private void HandleDied()
        {
            CurrentState = ZombieState.Dead;
            _isAttacking = false;
            if (_attackRoutine != null)
            {
                StopCoroutine(_attackRoutine);
                _attackRoutine = null;
            }

            if (_agent != null)
            {
                if (_agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                }
                _agent.enabled = false;
            }

            if (_collider != null)
            {
                _collider.enabled = false;
            }

            if (_animator != null)
            {
                _animator.SetFloat(AnimSpeed, 0f);
                _animator.SetBool(AnimDead, true);
            }
            else if (modelRoot != null)
            {
                modelRoot.localRotation = Quaternion.Euler(-85f, 0f, 0f);
                modelRoot.localPosition = new Vector3(0f, 0.25f, 0f);

                if (deadMaterial != null)
                {
                    Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>();
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        renderers[i].sharedMaterial = deadMaterial;
                    }
                }
            }

            Destroy(gameObject, deathDestroyDelay);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.85f, 0.23f, 0.23f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, sightRange);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
