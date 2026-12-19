using SilentSemester.Combat;
using SilentSemester.Systems;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Enemies
{
    /// <summary>
    /// Basic NavMesh zombie controller for the Silent Semester prototype.
    /// States: Idle -> Chasing (when seeing the player, hearing gunshot noise, or taking damage) -> Dead.
    /// Structured cleanly so it can be expanded into a full multi-state FSM in Phase 2.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Health))]
    public class ZombieAI : MonoBehaviour
    {
        public enum ZombieState
        {
            Idle,
            Chasing,
            Dead
        }

        [Header("Detection Settings")]
        [Tooltip("Distance at which the zombie spots the player in the corridor (meters).")]
        [SerializeField] private float sightRange = 13f;

        [Tooltip("Obstacle layers that block the zombie's line-of-sight.")]
        [SerializeField] private LayerMask obstacleLayer;

        [Header("Combat Settings")]
        [Tooltip("Distance at which the zombie can strike the player (meters).")]
        [SerializeField] private float attackRange = 1.9f;

        [Tooltip("Damage dealt to the player per melee attack (20 = 5 hits to kill 100 HP player).")]
        [SerializeField] private float attackDamage = 20f;

        [Tooltip("Seconds between consecutive zombie melee attacks.")]
        [SerializeField] private float attackCooldown = 1.1f;

        [Header("Navigation & Death")]
        [Tooltip("How often the NavMesh destination refreshes while chasing (seconds).")]
        [SerializeField] private float repathInterval = 0.15f;

        [Tooltip("Seconds to leave the fallen zombie visible before destroying it.")]
        [SerializeField] private float deathDestroyDelay = 1.5f;

        [Tooltip("Optional dark material applied when the zombie dies.")]
        [SerializeField] private Material deadMaterial;

        [Tooltip("Visual child root tipped over on death (swap Claude's FBX model here later).")]
        [SerializeField] private Transform modelRoot;

        private NavMeshAgent _agent;
        private Health _health;
        private Collider _collider;
        private Animator _animator;
        private Transform _playerTransform;
        private Health _playerHealth;

        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimAttack = Animator.StringToHash("Attack");
        private static readonly int AnimHit = Animator.StringToHash("Hit");
        private static readonly int AnimDead = Animator.StringToHash("Dead");

        private float _nextRepathTime;
        private float _nextAttackTime;

        /// <summary>Current AI state of this zombie.</summary>
        public ZombieState CurrentState { get; private set; } = ZombieState.Idle;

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

            if (NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.OnNoiseEmitted += HandleNoiseEmitted;
            }
        }

        private void OnDisable()
        {
            _health.OnDamaged -= HandleDamaged;
            _health.OnDied -= HandleDied;

            if (NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.OnNoiseEmitted -= HandleNoiseEmitted;
            }
        }

        private void Start()
        {
            // Ensure noise subscription works even if NoiseSystem initialized in Awake after OnEnable.
            if (NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.OnNoiseEmitted -= HandleNoiseEmitted;
                NoiseSystem.Instance.OnNoiseEmitted += HandleNoiseEmitted;
            }

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                _playerTransform = playerObj.transform;
                _playerHealth = playerObj.GetComponent<Health>();
            }
        }

        private void Update()
        {
            if (CurrentState == ZombieState.Dead || _playerTransform == null)
                return;

            // Stop chasing and attacking if the player is already dead.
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

                case ZombieState.Chasing:
                    UpdateChaseAndAttack();
                    UpdateAnimatorSpeed(_agent.isOnNavMesh && !_agent.isStopped ? _agent.velocity.magnitude : 0f);
                    break;
            }
        }

        /// <summary>
        /// Alerts the zombie if the player enters sight range without a wall blocking the view.
        /// </summary>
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

        /// <summary>
        /// Steers along the baked NavMesh toward the player and attacks when close enough.
        /// </summary>
        private void UpdateChaseAndAttack()
        {
            float distanceToPlayer = Vector3.Distance(transform.position, _playerTransform.position);

            if (distanceToPlayer <= attackRange)
            {
                if (_agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                }

                // Face the player during the attack.
                Vector3 lookDir = _playerTransform.position - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                }

                if (Time.time >= _nextAttackTime)
                {
                    if (_animator != null) _animator.SetTrigger(AnimAttack);
                    _playerHealth?.TakeDamage(attackDamage);
                    _nextAttackTime = Time.time + attackCooldown;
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
        /// Transitions the zombie from Idle into Chasing.
        /// </summary>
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

        private void HandleDamaged(float amount)
        {
            // Taking damage immediately alerts an idle zombie and triggers hit react animation.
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

            // Stop NavMesh navigation and disable collisions so auto-aim ignores the corpse.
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

            // Play real Humanoid death animation when an Animator is present;
            // otherwise keep the prototype capsule tip-over fallback.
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
