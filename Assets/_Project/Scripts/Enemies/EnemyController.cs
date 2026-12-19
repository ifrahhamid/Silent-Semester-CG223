using System;
using SilentSemester.Combat;
using SilentSemester.Enemies.FSM;
using SilentSemester.Systems;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Enemies
{
    /// <summary>
    /// Production FSM + NavMesh + Poolable Enemy controller powering all 4 Silent Semester zombies:
    /// Walker, Runner, Screamer (+4 noise/sec), and multi-phase Boss Proctor (600 HP, noise-scaled speed).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Health))]
    public class EnemyController : MonoBehaviour, IPoolable
    {
        /// <summary>Global event fired whenever any enemy dies (used by WaveManager, Economy, HUD).</summary>
        public static event Action<EnemyController> OnAnyEnemyKilled;

        /// <summary>Global event fired whenever any player bullet or melee strike hits an enemy: (isHeadshot).</summary>
        public static event Action<bool> OnAnyHitConfirmed;

        /// <summary>Global event fired when Boss Proctor spawns so HUD activates the Boss Health Bar.</summary>
        public static event Action<EnemyController> OnBossActivated;

        /// <summary>Zero-GC live registry of active EnemyControllers (replaces per-frame FindObjectsByType calls).</summary>
        public static readonly System.Collections.Generic.List<EnemyController> ActiveEnemies = new System.Collections.Generic.List<EnemyController>(32);

        [Header("Data Configuration (ScriptableObject)")]
        [SerializeField] private EnemyData enemyData;

        [Header("Detection Layers")]
        [SerializeField] private LayerMask obstacleLayer;

        [Header("Boss & Special Infected VFX (Optional)")]
        [SerializeField] private GameObject bossShockwavePrefab;
        [SerializeField] private GameObject toxicBurstVfxPrefab;
        [SerializeField] private Light toxicHeadGlowLight;

        private NavMeshAgent _agent;
        private Health _health;
        private Collider _collider;
        private Collider[] _allColliders;
        private Animator _animator;
        private AudioSource _audioSource;
        private Transform _playerTransform;
        private Health _playerHealth;

        private Vector3 _knockbackVel;
        private float _knockbackEndTime;
        private float _staggerEndTime;
        private float _nextAllowedStaggerTime;
        private float _nextFootstepTime;
        private float _nextChargeTime;
        private float _nextSlamTime;
        private float _nextToxicBurstTime;
        private float _baseToxicGlowIntensity = 2.4f;
        private bool _initializedThisSpawn;
        private float _flankAngleDeg;
        private float _flankRadius;
        private Vector3 _stuckCheckPos;
        private float _nextStuckCheckTime;
        private float _detourUntilTime;
        private Vector3 _detourTarget;
        private static int _flankSlotCounter;

        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimAttack = Animator.StringToHash("Attack");
        private static readonly int AnimHit = Animator.StringToHash("Hit");
        private static readonly int AnimDead = Animator.StringToHash("Dead");

        public EnemyData Data => enemyData;
        public EnemyStateMachine FSM { get; private set; }
        public Vector3 SpawnOrigin { get; private set; }
        public Vector3 InvestigatePoint { get; private set; }
        public float InvestigateUntilTime { get; private set; }

        /// <summary>Boss phase (1, 2, or 3) for ProctorBoss; stays 1 for regular zombies.</summary>
        public int BossPhase { get; private set; } = 1;

        /// <summary>True when spawned as a Campus Siren penalty Runner (tracked separately from main wave kills).</summary>
        public bool IsSirenBonusEnemy { get; set; }

        /// <summary>Campus room ID this zombie emerged from (set by ZombieRoomSpawner).</summary>
        public string AssignedRoomId { get; private set; }

        /// <summary>World point just outside the spawn room doorway that the zombie walks through on emergence.</summary>
        public Vector3 DoorwayExitPoint { get; private set; }

        /// <summary>True once the zombie has stepped out of its spawn room into the main playable area.</summary>
        public bool HasEmergedFromRoom { get; set; } = true;

        /// <summary>True when this zombie should immediately Chase after emerging (e.g., Siren Runners or Boss).</summary>
        public bool PendingForceChaseAfterEmerge { get; private set; }

        public event Action<int> OnBossPhaseChanged;

        // Reusable pre-allocated state instances (zero GC per state transition!)
        public EnemyEmergeState EmergeState { get; private set; }
        public EnemyIdleState IdleState { get; private set; }
        public EnemyPatrolState PatrolState { get; private set; }
        public EnemyInvestigateState InvestigateState { get; private set; }
        public EnemyChaseState ChaseState { get; private set; }
        public EnemyAttackState AttackState { get; private set; }
        public EnemyScreamState ScreamState { get; private set; }
        public EnemyDeadState DeadState { get; private set; }
        public BossChargeState BossChargeState { get; private set; }
        public BossSlamState BossSlamState { get; private set; }
        public ScreamerToxicBurstState ScreamerToxicBurstState { get; private set; }

        public Health EnemyHealth => _health;
        public bool IsStaggered => Time.time < _staggerEndTime;
        public bool CanBossCharge => enemyData != null && enemyData.archetype == EnemyArchetype.ProctorBoss && BossPhase >= 2 && Time.time >= _nextChargeTime;
        public bool CanBossSlam => enemyData != null && enemyData.archetype == EnemyArchetype.ProctorBoss && BossPhase >= 3 && Time.time >= _nextSlamTime;
        public bool CanScreamerToxicBurst => enemyData != null && enemyData.archetype == EnemyArchetype.Screamer && Time.time >= _nextToxicBurstTime;
        public void ConsumeChargeCooldown() => _nextChargeTime = Time.time + (enemyData != null ? enemyData.chargeCooldown : 8.5f);
        public void ConsumeSlamCooldown() => _nextSlamTime = Time.time + (enemyData != null ? enemyData.slamCooldown : 10f);
        public void ConsumeToxicBurstCooldown() => _nextToxicBurstTime = Time.time + (enemyData != null ? enemyData.toxicBurstCooldown : 6.5f);
        public LayerMask ObstacleLayerMask => obstacleLayer.value != 0 ? obstacleLayer.value : (1 << LayerMask.NameToLayer("Environment"));

        public bool IsDead => _health != null && _health.IsDead;
        public bool IsPlayerDead => _playerHealth != null && _playerHealth.IsDead;
        public Vector3 PlayerPosition => _playerTransform != null ? _playerTransform.position : transform.position;
        public float CurrentVelocityMagnitude => (_agent != null && _agent.enabled && _agent.isOnNavMesh && !_agent.isStopped) ? _agent.velocity.magnitude : 0f;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<Health>();
            _collider = GetComponent<Collider>();
            _allColliders = GetComponentsInChildren<Collider>(true);
            _animator = GetComponentInChildren<Animator>();

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }
            _audioSource.spatialBlend = 0.85f;
            _audioSource.rolloffMode = AudioRolloffMode.Linear;
            _audioSource.minDistance = 3f;
            _audioSource.maxDistance = 26f;
            _audioSource.volume = 0.85f;

            FSM = new EnemyStateMachine();
            EmergeState = new EnemyEmergeState(this);
            IdleState = new EnemyIdleState(this);
            PatrolState = new EnemyPatrolState(this);
            InvestigateState = new EnemyInvestigateState(this);
            ChaseState = new EnemyChaseState(this);
            AttackState = new EnemyAttackState(this);
            ScreamState = new EnemyScreamState(this);
            DeadState = new EnemyDeadState(this);
            BossChargeState = new BossChargeState(this);
            BossSlamState = new BossSlamState(this);
            ScreamerToxicBurstState = new ScreamerToxicBurstState(this);
            if (toxicHeadGlowLight != null) _baseToxicGlowIntensity = toxicHeadGlowLight.intensity;
        }

        private void OnEnable()
        {
            if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
            _health.OnDamaged += HandleDamaged;
            _health.OnDied += HandleDied;
            SubscribeNoise(true);
        }

        private void OnDisable()
        {
            ActiveEnemies.Remove(this);
            _health.OnDamaged -= HandleDamaged;
            _health.OnDied -= HandleDied;
            SubscribeNoise(false);
        }

        private void Start()
        {
            CachePlayer();
            SubscribeNoise(true);
            if (!_initializedThisSpawn)
                InitializeRuntimeState();
        }

        public void OnSpawnedFromPool()
        {
            CachePlayer();
            SubscribeNoise(true);
            InitializeRuntimeState();
        }

        public void OnReturnedToPool()
        {
            _initializedThisSpawn = false;
            FSM?.Clear();
        }

        private void CachePlayer()
        {
            if (_playerTransform != null) return;
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _playerTransform = p.transform;
                _playerHealth = p.GetComponent<Health>();
            }
        }

        private void InitializeRuntimeState()
        {
            if (enemyData == null) return;
            _initializedThisSpawn = true;

            SpawnOrigin = transform.position;
            AssignedRoomId = null;
            DoorwayExitPoint = transform.position;
            HasEmergedFromRoom = true;
            PendingForceChaseAfterEmerge = false;
            BossPhase = 1;
            IsSirenBonusEnemy = false;
            _knockbackVel = Vector3.zero;
            _knockbackEndTime = 0f;
            _staggerEndTime = 0f;
            _nextAllowedStaggerTime = 0f;
            _nextFootstepTime = Time.time + UnityEngine.Random.Range(0.2f, 0.7f);
            _nextChargeTime = Time.time + 3.5f;
            _nextSlamTime = Time.time + 5.0f;
            _nextToxicBurstTime = Time.time + 2.5f;
            SetToxicHeadGlowIntensity(1f);
            _stuckCheckPos = transform.position;
            _nextStuckCheckTime = Time.time + 0.9f;
            _detourUntilTime = 0f;

            // Assign a unique flanking angle slot so zombies spread out around furniture & surround the player!
            int slot = _flankSlotCounter++;
            float[] anglePattern = { 0f, -48f, 48f, -88f, 88f, -125f, 125f, 22f, -22f };
            _flankAngleDeg = anglePattern[slot % anglePattern.Length];
            _flankRadius = UnityEngine.Random.Range(1.25f, 2.0f);
            _health.SetMaxHealth(enemyData.maxHealth, refill: true);

            if (enemyData.archetype == EnemyArchetype.ProctorBoss)
                OnBossActivated?.Invoke(this);

            if (_allColliders != null)
            {
                for (int i = 0; i < _allColliders.Length; i++)
                    if (_allColliders[i] != null) _allColliders[i].enabled = true;
            }
            else if (_collider != null) _collider.enabled = true;
            if (_agent != null)
            {
                _agent.enabled = true;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
                {
                    _agent.Warp(navHit.position);
                }
                _agent.speed = enemyData.chaseSpeed;
                _agent.radius = enemyData.archetype == EnemyArchetype.ProctorBoss ? 0.38f : 0.30f;
                _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                _agent.autoRepath = true;
                _agent.avoidancePriority = UnityEngine.Random.Range(30, 85);
                _agent.stoppingDistance = Mathf.Max(0.95f, enemyData.attackRange - 0.55f);
                if (_agent.isOnNavMesh)
                {
                    _agent.isStopped = false;
                    _agent.ResetPath();
                }
            }

            if (_animator != null)
            {
                _animator.Rebind();
                _animator.SetBool(AnimDead, false);
                _animator.SetFloat(AnimSpeed, 0f);
            }

            // Start ALL mobile zombies (including upgraded Green-Head Screamers!) actively roaming!
            if (enemyData.canPatrol && enemyData.patrolSpeed > 0.05f)
                FSM.ChangeState(PatrolState);
            else
                FSM.ChangeState(IdleState);
        }

        private void SubscribeNoise(bool subscribe)
        {
            if (NoiseSystem.Instance == null) return;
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
            if (enemyData == null) return;

            // NavMesh-safe physical knockback decay (never pushes zombies through walls or off NavMesh!)
            if (Time.time < _knockbackEndTime && _agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.Move(_knockbackVel * Time.deltaTime);
                _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, Time.deltaTime * 12f);
            }

            if (IsStaggered && !IsDead)
            {
                StopMovement();
                SetAnimSpeed(0f);
                return;
            }

            FSM.Tick();
            UpdateZombieFootsteps();
        }

        private void UpdateZombieFootsteps()
        {
            if (IsDead || _audioSource == null) return;
            float vel = CurrentVelocityMagnitude;
            if (vel < 0.45f) return;
            if (Time.time < _nextFootstepTime) return;

            float interval = Mathf.Clamp(0.68f / Mathf.Max(0.8f, vel), 0.24f, 0.75f);
            _nextFootstepTime = Time.time + interval;

            // Audible only when reasonably close (<= 9.5m) so distant zombies don't clutter audio
            if (DistanceToPlayer() <= 9.5f)
            {
                float vol = enemyData.archetype == EnemyArchetype.ProctorBoss ? 0.65f : 0.28f;
                _audioSource.pitch = (enemyData.archetype == EnemyArchetype.ProctorBoss ? 0.68f : 0.95f) + UnityEngine.Random.Range(-0.08f, 0.08f);
                _audioSource.PlayOneShot(ProceduralSfx.GetZombieFootstep(), vol * SaveManager.SfxVolume);
            }
        }

        /// <summary>
        /// Applies weapon damage with headshot multiplier, NavMesh-safe knockback, and brief hit stagger.
        /// </summary>
        public void ApplyHitImpact(float rawDamage, Vector3 hitDirection, float knockbackForce, bool isHeadshot)
        {
            if (IsDead || _health == null) return;

            float finalDamage;
            if (isHeadshot)
            {
                // Headshots bypass ordinary body resistance and apply the full headshot multiplier!
                float mult = enemyData != null ? Mathf.Max(1f, enemyData.headshotMultiplier) : 2f;
                finalDamage = rawDamage * mult;
            }
            else
            {
                // Special infected (Red-Shorts Runner & Green-Head Screamer) resist ordinary body shots!
                float bodyResist = enemyData != null ? Mathf.Clamp(enemyData.bodyDamageResistance, 0f, 0.85f) : 0f;
                finalDamage = rawDamage * (1f - bodyResist);
            }

            OnAnyHitConfirmed?.Invoke(isHeadshot);
            if (isHeadshot)
                AudioManager.Instance?.PlayOneShotSfx(ProceduralSfx.GetHeadshotPop(), 0.72f);

            // Apply NavMesh-safe knockback scaled by knockbackResistance
            float resist = enemyData != null ? enemyData.knockbackResistance : 0f;
            float effForce = knockbackForce * (1f - resist);
            if (effForce > 0.15f)
            {
                Vector3 flatDir = hitDirection; flatDir.y = 0f;
                if (flatDir.sqrMagnitude > 0.001f)
                {
                    _knockbackVel = flatDir.normalized * effForce;
                    _knockbackEndTime = Time.time + 0.16f;
                }
            }

            // Brief stagger interruption (respecting cooldown so rapid SMG doesn't permanently stunlock)
            float stagDur = enemyData != null ? enemyData.staggerDuration : 0f;
            if (stagDur > 0.02f && Time.time >= _nextAllowedStaggerTime && (isHeadshot || effForce >= 2.0f))
            {
                _staggerEndTime = Time.time + stagDur;
                _nextAllowedStaggerTime = Time.time + 0.95f;
            }

            _health.TakeDamage(finalDamage, PlayerPosition);
        }

        public void ExecuteBossShockwaveVfx()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = 0.95f;
                _audioSource.PlayOneShot(ProceduralSfx.GetBossSlam(), SaveManager.SfxVolume);
            }
            if (bossShockwavePrefab != null && PoolManager.Instance != null)
            {
                PoolManager.Instance.Spawn(bossShockwavePrefab, transform.position + Vector3.up * 0.12f, Quaternion.identity);
            }
            var imp = FindFirstObjectByType<Unity.Cinemachine.CinemachineImpulseSource>();
            if (imp != null) imp.GenerateImpulseWithForce(0.45f);
        }

        public void SetToxicHeadGlowIntensity(float multiplier)
        {
            if (toxicHeadGlowLight != null)
                toxicHeadGlowLight.intensity = _baseToxicGlowIntensity * Mathf.Max(0f, multiplier);
        }

        public void ExecuteToxicSporeBurstVfx()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                _audioSource.PlayOneShot(ProceduralSfx.GetToxicSporeBurst(), 0.95f * SaveManager.SfxVolume);
            }
            if (toxicBurstVfxPrefab != null && PoolManager.Instance != null)
            {
                PoolManager.Instance.Spawn(toxicBurstVfxPrefab, transform.position + Vector3.up * 1.15f, Quaternion.identity);
            }
            var imp = FindFirstObjectByType<Unity.Cinemachine.CinemachineImpulseSource>();
            if (imp != null) imp.GenerateImpulseWithForce(0.28f);
        }

        public void TriggerRunnerHeavyHitFeedback()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.86f, 0.98f);
                _audioSource.PlayOneShot(ProceduralSfx.GetRunnerHeavyHit(), 0.95f * SaveManager.SfxVolume);
            }
            var imp = FindFirstObjectByType<Unity.Cinemachine.CinemachineImpulseSource>();
            if (imp != null) imp.GenerateImpulseWithForce(0.24f);
        }

        public void MoveAgentDirect(Vector3 worldDisplacement)
        {
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.Move(worldDisplacement);
        }

        /// <summary>
        /// Computes live chase speed. For Boss Proctor, applies exact GDD formula:
        /// speed = baseSpeed * (1 + noise / 100) * phaseMultiplier.
        /// </summary>
        public float ComputeCurrentChaseSpeed()
        {
            if (enemyData == null) return 2f;

            float speed = enemyData.chaseSpeed;
            if (enemyData.scaleSpeedWithNoise && NoiseSystem.Instance != null)
            {
                speed *= (1f + NoiseSystem.Instance.CurrentNoise / 100f);
            }

            if (enemyData.archetype == EnemyArchetype.ProctorBoss)
            {
                if (BossPhase == 2) speed *= enemyData.phase2SpeedMultiplier;
                else if (BossPhase >= 3) speed *= enemyData.phase3SpeedMultiplier;
            }

            return speed;
        }

        public float DistanceToPlayer()
        {
            return _playerTransform != null
                ? Vector3.Distance(transform.position, _playerTransform.position)
                : float.MaxValue;
        }

        private static float _lastGlobalAggroSfxTime = -10f;

        public bool CanSeePlayer()
        {
            if (_playerTransform == null || IsPlayerDead || enemyData == null) return false;
            Vector3 toPlayer = _playerTransform.position - transform.position;
            float sqrDist = toPlayer.sqrMagnitude;
            if (sqrDist > enemyData.sightRange * enemyData.sightRange) return false;

            // Always block vision through walls and closed doors (Environment layer)
            int envMask = obstacleLayer.value != 0 ? obstacleLayer.value : (1 << LayerMask.NameToLayer("Environment"));
            Vector3 eye = transform.position + Vector3.up * 1.25f;
            Vector3 target = _playerTransform.position + Vector3.up * 1.1f;
            Vector3 dir = target - eye;
            if (Physics.Raycast(eye, dir.normalized, dir.magnitude, envMask, QueryTriggerInteraction.Ignore))
                return false;

            // Only aggro when the player comes genuinely close (or right in front within tight sight range)
            if (sqrDist <= 3.6f * 3.6f) return true;

            Vector3 flatToPlayer = toPlayer; flatToPlayer.y = 0f;
            if (flatToPlayer.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, flatToPlayer.normalized) < 0.15f)
                return false;

            return true;
        }

        public void MoveTo(Vector3 destination)
        {
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                _agent.SetDestination(destination);
            }
        }

        public void StopMovement()
        {
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }
        }

        public void SetMoveSpeed(float speed)
        {
            if (_agent != null && _agent.enabled)
                _agent.speed = speed;
        }

        public bool HasReachedDestination(float tolerance)
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return true;
            return !_agent.pathPending && _agent.remainingDistance <= tolerance;
        }

        public void FaceTarget(Vector3 worldPos, float turnSpeed)
        {
            Vector3 dir = worldPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(dir.normalized, Vector3.up),
                    Time.deltaTime * turnSpeed);
            }
        }

        public void ForceChasePlayer()
        {
            if (IsDead || enemyData == null) return;
            FSM.ChangeState(ChaseState);
        }

        public void DamagePlayer(float amount)
        {
            if (_playerHealth != null && !_playerHealth.IsDead)
                _playerHealth.TakeDamage(amount, transform.position);
        }

        public void SetAnimSpeed(float speed)
        {
            if (_animator != null) _animator.SetFloat(AnimSpeed, speed);
        }

        public void TriggerAttackAnim()
        {
            if (_animator != null) _animator.SetTrigger(AnimAttack);
        }

        public void PlayScreamSfx()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.94f, 1.08f);
                _audioSource.PlayOneShot(ProceduralSfx.GetZombieScream(), 0.95f * SaveManager.SfxVolume);
            }
        }

        public void PlayAttackGrowlSfx(float volumeScale = 1f, bool isAggroOnly = false)
        {
            if (_audioSource == null) return;
            if (isAggroOnly)
            {
                // Avoid stacking harsh overlapping sounds when multiple zombies spot you together
                if (Time.time - _lastGlobalAggroSfxTime < 1.2f) return;
                _lastGlobalAggroSfxTime = Time.time;
            }
            float basePitch = enemyData != null && enemyData.archetype == EnemyArchetype.ProctorBoss ? 0.78f
                : (enemyData != null && enemyData.archetype == EnemyArchetype.Runner ? 1.12f : 0.96f);
            _audioSource.pitch = basePitch + UnityEngine.Random.Range(-0.06f, 0.06f);
            _audioSource.PlayOneShot(ProceduralSfx.GetZombieAttackGrowl(), Mathf.Clamp01(volumeScale) * SaveManager.SfxVolume);
        }

        public void PlayHitImpactSfx()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.9f, 1.1f);
                _audioSource.PlayOneShot(ProceduralSfx.GetZombieHitImpact(), SaveManager.SfxVolume);
            }
        }

        public void PlayAmbientGroanSfx()
        {
            if (_audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.82f, 1.12f);
                _audioSource.PlayOneShot(ProceduralSfx.GetZombieAmbientGroan(), 0.55f * SaveManager.SfxVolume);
            }
        }

        public void DisableForDeath()
        {
            if (_agent != null)
            {
                if (_agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                }
                _agent.enabled = false;
            }

            if (_allColliders != null)
            {
                for (int i = 0; i < _allColliders.Length; i++)
                    if (_allColliders[i] != null) _allColliders[i].enabled = false;
            }
            else if (_collider != null) _collider.enabled = false;

            if (_animator != null)
            {
                _animator.SetFloat(AnimSpeed, 0f);
                _animator.SetBool(AnimDead, true);
            }

            OnAnyEnemyKilled?.Invoke(this);
        }

        public void ReturnToPool()
        {
            if (PoolManager.Instance != null)
                PoolManager.Instance.Despawn(gameObject);
            else
                Destroy(gameObject);
        }

        /// <summary>
        /// Assigns a campus spawn room and doorway exit target so this zombie visibly emerges
        /// out of the room doorway into the corridor before starting Patrol, Chase, or Scream.
        /// </summary>
        /// <summary>
        /// Computes a spread-out approach point around the player so zombies fan around tables/aisles
        /// instead of conga-lining into a single jammed doorway or furniture gap.
        /// </summary>
        public Vector3 GetFlankApproachTarget()
        {
            if (Time.time < _detourUntilTime)
                return _detourTarget;

            if (_playerTransform == null)
                return transform.position;

            float dist = DistanceToPlayer();
            if (dist <= 2.6f || Mathf.Abs(_flankAngleDeg) < 1f || enemyData.archetype == EnemyArchetype.ProctorBoss)
                return _playerTransform.position;

            Vector3 fromPlayer = transform.position - _playerTransform.position;
            fromPlayer.y = 0f;
            if (fromPlayer.sqrMagnitude < 0.01f) return _playerTransform.position;

            Vector3 dir = Quaternion.Euler(0f, _flankAngleDeg, 0f) * fromPlayer.normalized;
            Vector3 desired = _playerTransform.position + dir * _flankRadius;
            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                return hit.position;

            return _playerTransform.position;
        }

        /// <summary>
        /// Lightweight anti-jam detector: if a moving zombie barely progresses over 0.85s (wedged against
        /// furniture or another zombie), temporarily routes sideways around the obstacle on the NavMesh.
        /// </summary>
        public void CheckAntiJamDetour(Vector3 intendedGoal)
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh || _agent.isStopped) return;
            if (Time.time < _nextStuckCheckTime) return;

            _nextStuckCheckTime = Time.time + 0.85f;
            float movedSqr = (transform.position - _stuckCheckPos).sqrMagnitude;
            _stuckCheckPos = transform.position;

            if (movedSqr >= 0.08f) return; // Moving cleanly (> ~0.28m per 0.85s)

            // Wedged! Pick a lateral NavMesh detour to break the jam smoothly around furniture/crowds.
            Vector3 toGoal = intendedGoal - transform.position;
            toGoal.y = 0f;
            Vector3 right = toGoal.sqrMagnitude > 0.01f
                ? Vector3.Cross(Vector3.up, toGoal.normalized)
                : transform.right;

            float side = (_flankAngleDeg >= 0f ? 1f : -1f) * (UnityEngine.Random.value > 0.25f ? 1f : -1f);
            Vector3 candidate = transform.position + right * (side * 1.9f) + toGoal.normalized * 0.7f;
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.2f, NavMesh.AllAreas))
            {
                _detourTarget = hit.position;
                _detourUntilTime = Time.time + 0.75f;
                _agent.avoidancePriority = UnityEngine.Random.Range(20, 90);
                MoveTo(_detourTarget);
            }
        }

        public void AssignRoomEmergence(string roomId, Vector3 roomCenter, Vector3 doorwayExitWorldPos, bool forceChaseAfterEmerge)
        {
            AssignedRoomId = roomId;
            SpawnOrigin = roomCenter;
            DoorwayExitPoint = doorwayExitWorldPos;
            HasEmergedFromRoom = false;
            PendingForceChaseAfterEmerge = forceChaseAfterEmerge;

            if (!IsDead && FSM != null && EmergeState != null)
            {
                FSM.ChangeState(EmergeState);
            }
        }

        private void HandleNoiseEmitted(Vector3 noisePos, float hearingRadius)
        {
            if (IsDead) return;
            // Zombies in connected rooms hear loud gunshots slightly further through doorways
            float effectiveRadius = hearingRadius * 1.25f;
            if ((noisePos - transform.position).sqrMagnitude <= effectiveRadius * effectiveRadius)
            {
                if (FSM.CurrentState == IdleState || FSM.CurrentState == PatrolState || FSM.CurrentState == EmergeState)
                {
                    if (FSM.CurrentState == EmergeState)
                        PendingForceChaseAfterEmerge = true;
                    else
                        ForceChasePlayer();
                }
            }
        }

        private void HandleDecoyEmitted(Vector3 decoyPos, float hearingRadius, float duration)
        {
            if (IsDead || enemyData == null || enemyData.archetype == EnemyArchetype.Screamer) return;
            if ((decoyPos - transform.position).sqrMagnitude <= hearingRadius * hearingRadius)
            {
                InvestigatePoint = decoyPos;
                InvestigateUntilTime = Time.time + duration;
                FSM.ChangeState(InvestigateState);
            }
        }

        private void HandleDamaged(float amount)
        {
            if (IsDead) return;

            if (_animator != null) _animator.SetTrigger(AnimHit);

            if (FSM.CurrentState == IdleState || FSM.CurrentState == PatrolState)
            {
                ForceChasePlayer();
            }

            // Boss Proctor multi-phase transitions (Phase 1 -> 2 at 66% HP, Phase 2 -> 3 at 33% HP)
            if (enemyData != null && enemyData.archetype == EnemyArchetype.ProctorBoss)
            {
                float ratio = _health.NormalizedHealth;
                if (BossPhase == 1 && ratio <= enemyData.phase2HealthRatio)
                {
                    EnterBossPhase(2);
                }
                else if (BossPhase < 3 && ratio <= enemyData.phase3HealthRatio)
                {
                    EnterBossPhase(3);
                }
            }
        }

        private void EnterBossPhase(int phase)
        {
            BossPhase = phase;
            PlayScreamSfx();
            if (NoiseSystem.Instance != null && enemyData.phaseTransitionNoiseBurst > 0f)
            {
                NoiseSystem.Instance.AddNoise(enemyData.phaseTransitionNoiseBurst, transform.position, 30f);
            }
            OnBossPhaseChanged?.Invoke(BossPhase);
        }

        private void HandleDied()
        {
            FSM.ChangeState(DeadState);
        }
    }
}
