using System;
using UnityEngine;

namespace SilentSemester.Combat
{
    /// <summary>
    /// Reusable health component shared by both the Player and Enemies.
    /// Fires C# events so UI, audio, and AI can react without tight coupling.
    /// </summary>
    public class Health : MonoBehaviour
    {
        [Header("Health Settings")]
        [Tooltip("Maximum hit points for this character.")]
        [SerializeField] private float maxHealth = 100f;

        /// <summary>Current hit points remaining.</summary>
        public float CurrentHealth { get; private set; }

        /// <summary>Maximum hit points configured in the Inspector.</summary>
        public float MaxHealth => maxHealth;

        /// <summary>True once health has reached zero.</summary>
        public bool IsDead { get; private set; }

        /// <summary>Normalized health value from 0 to 1 (useful for UI bars).</summary>
        public float NormalizedHealth => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;

        /// <summary>Fired whenever health changes: (currentHealth, maxHealth).</summary>
        public event Action<float, float> OnHealthChanged;

        /// <summary>Fired whenever damage is taken: (damageAmount).</summary>
        public event Action<float> OnDamaged;

        /// <summary>Fired once when health reaches zero.</summary>
        public event Action OnDied;

        private void Awake()
        {
            ResetHealth();
        }

        /// <summary>
        /// Restores health to full and clears the dead state.
        /// Useful on spawn or when recycling pooled enemies.
        /// </summary>
        public void ResetHealth()
        {
            CurrentHealth = maxHealth;
            IsDead = false;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>
        /// Updates maximum health (used by EnemyData ScriptableObjects and Shop Health upgrades).
        /// </summary>
        public void SetMaxHealth(float newMaxHealth, bool refill = true)
        {
            maxHealth = Mathf.Max(1f, newMaxHealth);
            if (refill)
            {
                CurrentHealth = maxHealth;
                IsDead = false;
            }
            else
            {
                CurrentHealth = Mathf.Min(CurrentHealth, maxHealth);
            }
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>
        /// Restores health points (used by Med-kit pickups).
        /// </summary>
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f)
                return;

            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>
        /// Applies damage to this entity and triggers death if health reaches zero.
        /// </summary>
        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f)
                return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            OnDamaged?.Invoke(amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth <= 0f)
            {
                IsDead = true;
                OnDied?.Invoke();
            }
        }
    }
}
