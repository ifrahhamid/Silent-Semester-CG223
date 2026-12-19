using SilentSemester.Systems;
using UnityEngine;
using UnityEngine.AI;

namespace SilentSemester.Enemies.FSM
{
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
            _patrolStartTime = Time.time + _enemy.Data.idleWaitSeconds;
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

    /// <summary>Roams freely across the entire walkable NavMesh (corridors & side rooms) while scanning for the player.</summary>
    public class EnemyPatrolState : IEnemyState
    {
        private readonly EnemyController _enemy;
        private float _repathDeadline;
        private float _nextGroanTime;

        public string StateName => "Patrol";

        public EnemyPatrolState(EnemyController enemy) => _enemy = enemy;

        public void Enter()
        {
            _enemy.SetMoveSpeed(_enemy.Data.patrolSpeed);
            _nextGroanTime = Time.time + Random.Range(3.5f, 10.5f);
            PickNextFreeRoamDestination();
        }

        private void PickNextFreeRoamDestination()
        {
            float roamRadius = Mathf.Max(8f, _enemy.Data.patrolRadius);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                Vector3 randomOffset = Random.insideUnitSphere * roamRadius;
                randomOffset.y = 0f;
                // Sample freely from the zombie's CURRENT position so it explores across the whole map!
                Vector3 anchor = attempt < 4 ? _enemy.transform.position : _enemy.SpawnOrigin;
                Vector3 candidate = anchor + randomOffset;

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, roamRadius, NavMesh.AllAreas))
                {
                    if (Vector3.Distance(hit.position, _enemy.transform.position) >= 2.2f || attempt == 4)
                    {
                        _enemy.MoveTo(hit.position);
                        _repathDeadline = Time.time + Random.Range(5.5f, 9.5f);
                        return;
                    }
                }
            }
            _repathDeadline = Time.time + 2f;
        }

        public void Tick()
        {
            if (_enemy.CanSeePlayer())
            {
                _enemy.FSM.ChangeState(_enemy.ChaseState);
                return;
            }

            _enemy.SetAnimSpeed(_enemy.CurrentVelocityMagnitude);

            if (Time.time >= _nextGroanTime)
            {
                _enemy.PlayAmbientGroanSfx();
                _nextGroanTime = Time.time + Random.Range(7f, 14f);
            }

            if (Time.time >= _repathDeadline || _enemy.HasReachedDestination(0.75f))
            {
                // Brief pause or immediately keep roaming freely
                if (Random.value < 0.35f)
                    _enemy.FSM.ChangeState(_enemy.IdleState);
                else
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
                _enemy.FSM.ChangeState(_enemy.ScreamState);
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

            // Non-boss zombies return to roaming if the player moves far away out of sight
            if (_enemy.Data.archetype != EnemyArchetype.ProctorBoss &&
                _enemy.DistanceToPlayer() > _enemy.Data.sightRange * 1.9f &&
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

            if (Time.time >= _nextRepath)
            {
                _enemy.MoveTo(_enemy.PlayerPosition);
                _nextRepath = Time.time + 0.15f;
            }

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
                if (_enemy.DistanceToPlayer() <= _enemy.Data.attackRange + 0.6f)
                {
                    float dmg = _enemy.Data.attackDamage * (_enemy.BossPhase >= 3 ? 1.35f : 1f);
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
}
