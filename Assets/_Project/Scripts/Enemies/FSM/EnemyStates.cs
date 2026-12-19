using SilentSemester.Systems;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Enemies.FSM
{
    /// <summary>
    /// Room emergence state: guides a newly spawned zombie naturally out through its room's doorway
    /// into the corridor/hall before handing off cleanly to Patrol, Chase, or Scream.
    /// </summary>
    public class EnemyEmergeState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _emergeDeadline;

        public string StateName => "Emerge";

        public EnemyEmergeState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            float emergeSpeed = _enemy.Data.archetype == EnemyArchetype.Runner || _enemy.PendingForceChaseAfterEmerge
                ? _enemy.ComputeCurrentChaseSpeed()
                : (_enemy.Data.archetype == EnemyArchetype.Screamer
                    ? 1.15f
                    : Mathf.Max(1.1f, _enemy.Data.patrolSpeed * 1.15f));

            _enemy.SetMoveSpeed(emergeSpeed);
            _enemy.MoveTo(_enemy.DoorwayExitPoint);
            _emergeDeadline = Time.time + 4.5f;
        }

        public void Tick()
        {
            if (_enemy.IsPlayerDead)
            {
                _enemy.HasEmergedFromRoom = true;
                _enemy.FSM.ChangeState(_enemy.IdleState);
                return;
            }

            // If a Runner/Walker/Boss spots the player right in the doorway, react immediately!
            if (_enemy.CanSeePlayer() && _enemy.DistanceToPlayer() <= _enemy.Data.sightRange)
            {
                _enemy.HasEmergedFromRoom = true;
                _enemy.FSM.ChangeState(_enemy.Data.archetype == EnemyArchetype.Screamer
                    ? (IEnemyState)_enemy.ScreamState
                    : _enemy.ChaseState);
                return;
            }

            _enemy.SetAnimSpeed(_enemy.CurrentVelocityMagnitude);
            _enemy.CheckAntiJamDetour(_enemy.DoorwayExitPoint);

            bool arrived = _enemy.HasReachedDestination(0.7f);
            bool timedOut = Time.time >= _emergeDeadline;

            if (arrived || timedOut)
            {
                _enemy.HasEmergedFromRoom = true;

                if (_enemy.Data.archetype == EnemyArchetype.Screamer)
                {
                    _enemy.FSM.ChangeState(_enemy.ScreamState);
                }
                else if (_enemy.PendingForceChaseAfterEmerge || _enemy.Data.archetype == EnemyArchetype.ProctorBoss)
                {
                    _enemy.FSM.ChangeState(_enemy.ChaseState);
                }
                else if (_enemy.Data.canPatrol && _enemy.Data.patrolSpeed > 0.05f)
                {
                    _enemy.FSM.ChangeState(_enemy.PatrolState);
                }
                else
                {
                    _enemy.FSM.ChangeState(_enemy.IdleState);
                }
            }
        }

        public void Exit() { }
    }

    /// <summary>Waits in place, scans for player sight, or transitions to Patrol / Screamer Scream.</summary>
    public class EnemyIdleState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _patrolStartTime;

        public string StateName => "Idle";

        public EnemyIdleState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.StopMovement();
            _enemy.SetAnimSpeed(0f);
            // Keep zombies roaming right away instead of freezing in place!
            _patrolStartTime = Time.time + 0.05f;
        }

        public void Tick()
        {
            // Screamers begin screaming & raising noise as soon as they are active in the room (per GDD).
            if (_enemy.Data.archetype == EnemyArchetype.Screamer)
            {
                if (_enemy.CanSeePlayer() || _enemy.DistanceToPlayer() <= _enemy.Data.sightRange * 1.25f)
                {
                    _enemy.FSM.ChangeState(_enemy.ScreamState);
                    return;
                }
            }

            if (_enemy.CanSeePlayer())
            {
                _enemy.FSM.ChangeState(_enemy.ChaseState);
                return;
            }

            if (_enemy.Data.canPatrol && _enemy.Data.patrolSpeed > 0.05f && Time.time >= _patrolStartTime)
            {
                _enemy.FSM.ChangeState(_enemy.PatrolState);
            }
        }

        public void Exit() { }
    }

    /// <summary>Roams continuously across the entire walkable NavMesh (corridors & side rooms) — never stops or freezes!</summary>
    public class EnemyPatrolState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _repathDeadline;
        private float _nextGroanTime;
        private float _stallTimer;
        private Vector3 _lastRoamGoal;

        public string StateName => "Patrol";

        public EnemyPatrolState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.SetMoveSpeed(Mathf.Max(1.3f, _enemy.Data.patrolSpeed));
            _nextGroanTime = Time.time + Random.Range(3.5f, 10.5f);
            _stallTimer = 0f;
            PickNextFreeRoamDestination();
        }

        private void PickNextFreeRoamDestination()
        {
            float roamRadius = Mathf.Max(10f, _enemy.Data.patrolRadius);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 randomOffset = Random.insideUnitSphere * roamRadius;
                randomOffset.y = 0f;
                Vector3 anchor = attempt < 6 ? _enemy.transform.position : _enemy.SpawnOrigin;
                Vector3 candidate = anchor + randomOffset;

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, roamRadius, NavMesh.AllAreas))
                {
                    if (Vector3.Distance(hit.position, _enemy.transform.position) >= 3.2f || attempt >= 6)
                    {
                        _lastRoamGoal = hit.position;
                        _enemy.MoveTo(hit.position);
                        _repathDeadline = Time.time + Random.Range(4.5f, 8.0f);
                        _stallTimer = 0f;
                        return;
                    }
                }
            }
            _repathDeadline = Time.time + 1.0f;
        }

        public void Tick()
        {
            if (_enemy.CanSeePlayer())
            {
                _enemy.FSM.ChangeState(_enemy.ChaseState);
                return;
            }

            float vel = _enemy.CurrentVelocityMagnitude;
            _enemy.SetAnimSpeed(vel);
            _enemy.CheckAntiJamDetour(_lastRoamGoal);

            // Never let a roaming zombie stop dead — if stalled for 0.65s, immediately pick a fresh route!
            if (vel < 0.2f)
                _stallTimer += Time.deltaTime;
            else
                _stallTimer = 0f;

            if (Time.time >= _nextGroanTime)
            {
                _enemy.PlayAmbientGroanSfx();
                _nextGroanTime = Time.time + Random.Range(7f, 14f);
            }

            if (_stallTimer >= 0.65f || Time.time >= _repathDeadline || _enemy.HasReachedDestination(0.95f))
            {
                PickNextFreeRoamDestination();
            }
        }

        public void Exit() { }
    }

    /// <summary>Moves to investigate an Alarm-Clock Decoy or heard gunshot.</summary>
    public class EnemyInvestigateState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _nextRepath;

        public string StateName => "Investigate";

        public EnemyInvestigateState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.SetMoveSpeed(_enemy.ComputeCurrentChaseSpeed());
            _nextRepath = 0f;
        }

        public void Tick()
        {
            if (Time.time >= _enemy.InvestigateUntilTime)
            {
                _enemy.FSM.ChangeState(_enemy.ChaseState);
                return;
            }

            if (Time.time >= _nextRepath)
            {
                _enemy.MoveTo(_enemy.InvestigatePoint);
                _nextRepath = Time.time + 0.25f;
            }

            _enemy.SetAnimSpeed(_enemy.CurrentVelocityMagnitude);
        }

        public void Exit() { }
    }

    /// <summary>Pursues the player along the NavMesh; updates Boss Proctor speed dynamically with Noise.</summary>
    public class EnemyChaseState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _nextRepath;

        public string StateName => "Chase";

        public EnemyChaseState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _nextRepath = 0f;
            if (_enemy.Data.archetype == EnemyArchetype.Screamer)
            {
                _enemy.PlayScreamSfx();
                return;
            }
            // Subtle breathy aggro snarl when spotting the player (throttled so zombies don't overlap harshly)
            _enemy.PlayAttackGrowlSfx(0.45f, isAggroOnly: true);
        }

        public void Tick()
        {
            if (_enemy.IsPlayerDead)
            {
                _enemy.FSM.ChangeState(_enemy.IdleState);
                return;
            }

            // Boss Proctor speed dynamically scales with the Campus Noise Meter & boss phase!
            _enemy.SetMoveSpeed(_enemy.ComputeCurrentChaseSpeed());

            // Green-Head Screamer emits continuous noise while persistently stalking the player & triggers Toxic Spore Burst up close!
            if (_enemy.Data.archetype == EnemyArchetype.Screamer)
            {
                if (_enemy.Data.continuousNoisePerSecond > 0f && NoiseSystem.Instance != null)
                    NoiseSystem.Instance.AddNoise(_enemy.Data.continuousNoisePerSecond * Time.deltaTime, _enemy.transform.position, 0f);

                if (_enemy.CanScreamerToxicBurst && _enemy.DistanceToPlayer() <= _enemy.Data.toxicBurstRadius * 1.15f)
                {
                    _enemy.FSM.ChangeState(_enemy.ScreamerToxicBurstState);
                    return;
                }
            }

            // Special infected (Runner, Screamer) and Boss are far more persistent than ordinary Walkers!
            float leashMult = _enemy.Data.archetype == EnemyArchetype.Walker ? 1.9f : 3.2f;
            if (_enemy.Data.archetype != EnemyArchetype.ProctorBoss &&
                _enemy.DistanceToPlayer() > _enemy.Data.sightRange * leashMult &&
                !_enemy.CanSeePlayer())
            {
                _enemy.FSM.ChangeState(_enemy.PatrolState);
                return;
            }

            if (_enemy.DistanceToPlayer() <= _enemy.Data.attackRange)
            {
                _enemy.FSM.ChangeState(_enemy.AttackState);
                return;
            }

            // Boss Proctor Special Attacks: Phase 3 Ground Slam (close-mid) & Phase 2+ Bull Charge (mid-range)
            if (_enemy.Data.archetype == EnemyArchetype.ProctorBoss)
            {
                float dist = _enemy.DistanceToPlayer();
                if (_enemy.CanBossSlam && dist <= _enemy.Data.slamRadius * 1.1f)
                {
                    _enemy.FSM.ChangeState(_enemy.BossSlamState);
                    return;
                }
                if (_enemy.CanBossCharge && dist >= 3.5f && dist <= 13f && _enemy.CanSeePlayer())
                {
                    _enemy.FSM.ChangeState(_enemy.BossChargeState);
                    return;
                }
            }

            if (Time.time >= _nextRepath)
            {
                _enemy.MoveTo(_enemy.GetFlankApproachTarget());
                _nextRepath = Time.time + 0.22f;
            }

            _enemy.CheckAntiJamDetour(_enemy.PlayerPosition);
            _enemy.SetAnimSpeed(_enemy.CurrentVelocityMagnitude);
        }

        public void Exit() { }
    }

    /// <summary>Plays Attack animation first, then deals damage at the impact frame if player stays in range.</summary>
    public class EnemyAttackState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _impactTime;
        private float _finishTime;
        private bool _hitDealt;

        public string StateName => "Attack";

        public EnemyAttackState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.StopMovement();
            _enemy.SetAnimSpeed(0f);
            _enemy.TriggerAttackAnim();
            _enemy.PlayAttackGrowlSfx(1.0f); // Snarl/growl sound on every zombie attack!
            _hitDealt = false;

            float speedScale = _enemy.BossPhase >= 3 ? 0.78f : 1f;
            _impactTime = Time.time + _enemy.Data.attackImpactDelay * speedScale;
            _finishTime = Time.time + _enemy.Data.attackCooldown * speedScale;
        }

        public void Tick()
        {
            if (_enemy.IsPlayerDead)
            {
                _enemy.FSM.ChangeState(_enemy.IdleState);
                return;
            }

            _enemy.FaceTarget(_enemy.PlayerPosition, 12f);

            if (!_hitDealt && Time.time >= _impactTime)
            {
                _hitDealt = true;
                if (_enemy.Data.archetype == EnemyArchetype.Runner)
                {
                    // Red-Shorts Berserker Runner lunges forward heavily into its strike!
                    Vector3 lunge = (_enemy.PlayerPosition - _enemy.transform.position);
                    lunge.y = 0f;
                    if (lunge.sqrMagnitude > 0.01f)
                        _enemy.MoveAgentDirect(lunge.normalized * 0.42f);
                }

                if (_enemy.DistanceToPlayer() <= _enemy.Data.attackRange + 0.65f)
                {
                    float dmg = _enemy.Data.attackDamage * (_enemy.BossPhase >= 3 ? 1.35f : 1f);
                    if (_enemy.Data.archetype == EnemyArchetype.Runner)
                        _enemy.TriggerRunnerHeavyHitFeedback();
                    else
                        _enemy.PlayHitImpactSfx();
                    _enemy.DamagePlayer(dmg);
                }
            }

            if (Time.time >= _finishTime)
            {
                if (_enemy.DistanceToPlayer() <= _enemy.Data.attackRange)
                {
                    // Start next swing cleanly
                    Enter();
                }
                else
                {
                    _enemy.FSM.ChangeState(_enemy.ChaseState);
                }
            }
        }

        public void Exit() { }
    }

    /// <summary>
    /// Green-Head Screamer signature ability: readable 1.1s bioluminescent glow + shriek telegraph,
    /// followed by a Toxic Spore Nova AoE (3.8m) + noise spike that players can sprint out of!
    /// </summary>
    public class ScreamerToxicBurstState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _burstTime;
        private float _finishTime;
        private bool _detonated;

        public string StateName => "ToxicBurst";

        public ScreamerToxicBurstState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.ConsumeToxicBurstCooldown();
            _enemy.StopMovement();
            _enemy.SetAnimSpeed(0f);
            _enemy.TriggerAttackAnim();
            _enemy.PlayScreamSfx();
            _enemy.SetToxicHeadGlowIntensity(3.8f);
            _detonated = false;

            float telegraph = _enemy.Data != null ? _enemy.Data.toxicBurstTelegraph : 1.1f;
            _burstTime = Time.time + telegraph;
            _finishTime = _burstTime + 0.6f;

            if (_enemy.DistanceToPlayer() <= (_enemy.Data != null ? _enemy.Data.toxicBurstRadius + 2.5f : 6.0f))
                Systems.Economy.EconomyManager.Instance?.NotifyToast("TOXIC SPORE BURST — GET BACK!");
        }

        public void Tick()
        {
            if (_enemy.IsPlayerDead)
            {
                _enemy.SetToxicHeadGlowIntensity(1f);
                _enemy.FSM.ChangeState(_enemy.IdleState);
                return;
            }

            _enemy.FaceTarget(_enemy.PlayerPosition, 8f);

            if (!_detonated)
            {
                // Pulse green glow rapidly during telegraph so player clearly reads the incoming burst!
                float pulse = 2.6f + 2.2f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
                _enemy.SetToxicHeadGlowIntensity(pulse);
            }

            if (!_detonated && Time.time >= _burstTime)
            {
                _detonated = true;
                _enemy.SetToxicHeadGlowIntensity(1f);
                _enemy.ExecuteToxicSporeBurstVfx();

                float radius = _enemy.Data != null ? _enemy.Data.toxicBurstRadius : 3.8f;
                float dmg = _enemy.Data != null ? _enemy.Data.toxicBurstDamage : 24f;
                float noise = _enemy.Data != null ? _enemy.Data.toxicBurstNoise : 12f;

                if (NoiseSystem.Instance != null && noise > 0f)
                    NoiseSystem.Instance.AddNoise(noise, _enemy.transform.position, 18f);

                if (_enemy.DistanceToPlayer() <= radius)
                    _enemy.DamagePlayer(dmg);
            }

            if (Time.time >= _finishTime)
            {
                _enemy.FSM.ChangeState(_enemy.ChaseState);
            }
        }

        public void Exit()
        {
            _enemy.SetToxicHeadGlowIntensity(1f);
        }
    }

    /// <summary>Screamer-exclusive state: stands still, screams periodically, and adds +4 noise/sec while alive (GDD).</summary>
    public class EnemyScreamState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _nextScreamTime;

        public string StateName => "Scream";

        public EnemyScreamState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.StopMovement();
            _enemy.SetAnimSpeed(0f);
            _nextScreamTime = 0f;
        }

        public void Tick()
        {
            if (_enemy.IsPlayerDead)
            {
                _enemy.FSM.ChangeState(_enemy.IdleState);
                return;
            }

            _enemy.FaceTarget(_enemy.PlayerPosition, 6f);

            // Continuously raise the Campus Noise Meter while alive (+4/sec per GDD).
            if (NoiseSystem.Instance != null && _enemy.Data.continuousNoisePerSecond > 0f)
            {
                NoiseSystem.Instance.AddContinuousNoise(
                    _enemy.Data.continuousNoisePerSecond * Time.deltaTime,
                    _enemy.transform.position);
            }

            if (Time.time >= _nextScreamTime)
            {
                _nextScreamTime = Time.time + _enemy.Data.screamAnimInterval;
                _enemy.TriggerAttackAnim(); // AC_Zombie_Screamer maps the Attack trigger to the Scream state!
                _enemy.PlayScreamSfx();
            }
        }

        public void Exit() { }
    }

    /// <summary>Plays Death animation, disables collision/NavMesh, awards coins, and returns to PoolManager.</summary>
    public class EnemyDeadState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _despawnTime;

        public string StateName => "Dead";

        public EnemyDeadState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.DisableForDeath();
            _despawnTime = Time.time + _enemy.Data.deathDespawnDelay;
        }

        public void Tick()
        {
            if (Time.time >= _despawnTime)
            {
                _enemy.ReturnToPool();
            }
        }

        public void Exit() { }
    }

    /// <summary>
    /// Boss Proctor Phase 2+ Attack: telegraphs with a loud roar & HUD warning, then bull-charges
    /// straight toward the player's locked position. Stuns briefly if slamming into a wall!
    /// </summary>
    public class BossChargeState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _chargeStartTime;
        private float _chargeEndTime;
        private float _stunEndTime;
        private Vector3 _chargeDir;
        private bool _charging;
        private bool _stunned;
        private bool _hitPlayer;

        public string StateName => "BossCharge";
        public BossChargeState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.ConsumeChargeCooldown();
            _enemy.StopMovement();
            _enemy.SetAnimSpeed(0f);
            _enemy.PlayScreamSfx();
            Systems.Economy.EconomyManager.Instance?.NotifyToast("! THE PROCTOR IS CHARGING — DODGE SIDEWAYS !");

            _charging = false;
            _stunned = false;
            _hitPlayer = false;
            _chargeStartTime = Time.time + _enemy.Data.chargeTelegraphDuration;
            _chargeEndTime = _chargeStartTime + _enemy.Data.chargeDuration;
        }

        public void Tick()
        {
            if (_enemy.IsPlayerDead) { _enemy.FSM.ChangeState(_enemy.IdleState); return; }

            if (_stunned)
            {
                _enemy.SetAnimSpeed(0f);
                if (Time.time >= _stunEndTime) _enemy.FSM.ChangeState(_enemy.ChaseState);
                return;
            }

            if (!_charging)
            {
                _enemy.FaceTarget(_enemy.PlayerPosition, 14f);
                if (Time.time >= _chargeStartTime)
                {
                    _charging = true;
                    _chargeDir = (_enemy.PlayerPosition - _enemy.transform.position);
                    _chargeDir.y = 0f;
                    _chargeDir = _chargeDir.sqrMagnitude > 0.01f ? _chargeDir.normalized : _enemy.transform.forward;
                    _enemy.PlayAttackGrowlSfx(1.0f);
                }
                return;
            }

            float speed = _enemy.ComputeCurrentChaseSpeed() * _enemy.Data.chargeSpeedMultiplier;
            _enemy.SetAnimSpeed(speed);

            // Check for wall collision ahead -> brief stun opening!
            if (Physics.Raycast(_enemy.transform.position + Vector3.up * 1.1f, _chargeDir, 0.95f, _enemy.ObstacleLayerMask, QueryTriggerInteraction.Ignore))
            {
                _stunned = true;
                _stunEndTime = Time.time + 1.1f;
                _enemy.ExecuteBossShockwaveVfx();
                Systems.Economy.EconomyManager.Instance?.NotifyToast("PROCTOR STUNNED! AIM FOR THE HEAD!");
                return;
            }

            _enemy.MoveAgentDirect(_chargeDir * (speed * Time.deltaTime));

            if (!_hitPlayer && _enemy.DistanceToPlayer() <= 1.85f)
            {
                _hitPlayer = true;
                _enemy.PlayHitImpactSfx();
                _enemy.DamagePlayer(_enemy.Data.chargeDamage);
            }

            if (Time.time >= _chargeEndTime)
                _enemy.FSM.ChangeState(_enemy.ChaseState);
        }

        public void Exit() { }
    }

    /// <summary>
    /// Boss Proctor Phase 3 Attack: telegraphs for 1s with a roar & warning, then slams the floor
    /// creating a 4.2m shockwave + camera shake + +15 noise burst!
    /// </summary>
    public class BossSlamState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _slamTime;
        private float _finishTime;
        private bool _slammed;

        public string StateName => "BossSlam";
        public BossSlamState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.ConsumeSlamCooldown();
            _enemy.StopMovement();
            _enemy.SetAnimSpeed(0f);
            _enemy.PlayScreamSfx();
            Systems.Economy.EconomyManager.Instance?.NotifyToast("! GROUND SLAM INCOMING — GET BACK !");

            _slammed = false;
            _slamTime = Time.time + _enemy.Data.slamTelegraphDuration;
            _finishTime = _slamTime + 0.65f;
        }

        public void Tick()
        {
            if (_enemy.IsPlayerDead) { _enemy.FSM.ChangeState(_enemy.IdleState); return; }

            _enemy.FaceTarget(_enemy.PlayerPosition, 10f);

            if (!_slammed && Time.time >= _slamTime)
            {
                _slammed = true;
                _enemy.TriggerAttackAnim();
                _enemy.ExecuteBossShockwaveVfx();
                NoiseSystem.Instance?.AddNoise(15f, _enemy.transform.position, 24f);

                if (_enemy.DistanceToPlayer() <= _enemy.Data.slamRadius)
                {
                    _enemy.DamagePlayer(_enemy.Data.slamDamage);
                }
            }

            if (Time.time >= _finishTime)
                _enemy.FSM.ChangeState(_enemy.ChaseState);
        }

        public void Exit() { }
    }
}
