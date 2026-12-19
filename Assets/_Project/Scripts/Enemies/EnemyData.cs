using UnityEngine;

namespace SilentSemester.Enemies
{
    public enum EnemyArchetype
    {
        Walker,
        Runner,
        Screamer,
        ProctorBoss
    }

    /// <summary>
    /// Data-driven configuration ScriptableObject for each zombie type in Silent Semester.
    /// Matches GDD stats: Walker (20 HP), Runner (12 HP), Screamer (15 HP, +4 noise/s),
    /// and Boss Proctor (600 HP, multi-phase, speed scales with noise meter).
    /// </summary>
    [CreateAssetMenu(fileName = "ENEMY_NewZombie", menuName = "Silent Semester/Enemy Data")]
    public class EnemyData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Walker";
        public EnemyArchetype archetype = EnemyArchetype.Walker;

        [Header("Core Stats (GDD)")]
        public float maxHealth = 20f;
        public float chaseSpeed = 2.2f;
        public float patrolSpeed = 1.1f;
        public float sightRange = 14f;
        public int coinReward = 2;

        [Header("Melee Attack")]
        public float attackDamage = 15f;
        public float attackRange = 1.9f;
        [Tooltip("Delay from starting the Attack animation until damage connects.")]
        public float attackImpactDelay = 0.42f;
        public float attackCooldown = 1.25f;

        [Header("Patrol Behavior")]
        public bool canPatrol = true;
        public float patrolRadius = 4.5f;
        public float idleWaitSeconds = 2.0f;

        [Header("Screamer Twist (GDD)")]
        [Tooltip("Noise points added per second while this Screamer is alive/screaming (GDD = +4/s).")]
        public float continuousNoisePerSecond = 0f;
        public float screamAnimInterval = 2.8f;

        [Header("Boss Proctor Mechanics (GDD)")]
        [Tooltip("When true, speed scales as baseSpeed * (1 + noise / 100) per GDD.")]
        public bool scaleSpeedWithNoise = false;
        [Range(0f, 1f)] public float phase2HealthRatio = 0.66f;
        [Range(0f, 1f)] public float phase3HealthRatio = 0.33f;
        public float phase2SpeedMultiplier = 1.2f;
        public float phase3SpeedMultiplier = 1.4f;
        public float phaseTransitionNoiseBurst = 15f;

        [Header("Combat & Hit Reactions")]
        [Tooltip("Damage multiplier when hit in the head hitbox (headshots bypass bodyDamageResistance!).")]
        public float headshotMultiplier = 2.0f;

        [Tooltip("Damage reduction (0..0.85) on ordinary non-headshot body hits (Runner=0.30, Screamer=0.45).")]
        [Range(0f, 0.85f)] public float bodyDamageResistance = 0f;

        [Tooltip("0 = full knockback, 1 = immune (Runner = 0.65, Screamer = 0.70, Boss = 0.85).")]
        [Range(0f, 1f)] public float knockbackResistance = 0f;

        [Tooltip("Brief movement stagger seconds when hit (0 for Boss).")]
        public float staggerDuration = 0.22f;

        [Header("Green-Head Screamer Special Ability (Toxic Spore Burst)")]
        public float toxicBurstCooldown = 6.5f;
        public float toxicBurstTelegraph = 1.1f;
        public float toxicBurstRadius = 3.8f;
        public float toxicBurstDamage = 24f;
        public float toxicBurstNoise = 12f;

        [Header("Boss Special Attacks (Phase 2+ Charge, Phase 3 Ground Slam)")]
        public float chargeCooldown = 8.5f;
        public float chargeTelegraphDuration = 0.85f;
        public float chargeDuration = 1.15f;
        public float chargeSpeedMultiplier = 2.4f;
        public float chargeDamage = 24f;
        public float slamCooldown = 10f;
        public float slamTelegraphDuration = 1.0f;
        public float slamRadius = 4.2f;
        public float slamDamage = 22f;

        [Header("Death & Pooling")]
        public float deathDespawnDelay = 3.0f;
    }
}
