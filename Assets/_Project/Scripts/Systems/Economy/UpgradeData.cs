using UnityEngine;

namespace SilentSemester.Systems.Economy
{
    public enum UpgradeStatType
    {
        WeaponDamageMultiplier,
        MaxHealthBonus,
        MoveSpeedBonus,
        FireRateMultiplier
    }

    /// <summary>
    /// Data-driven Shop Upgrade ScriptableObject (CG223 Rubric Section 5.1 & 5.2).
    /// Uses the GDD exponential cost curve: cost = round(baseCost * costMultiplier^(currentLevel)).
    /// </summary>
    [CreateAssetMenu(fileName = "UPG_NewUpgrade", menuName = "Silent Semester/Upgrade Data")]
    public class UpgradeData : ScriptableObject
    {
        [Header("Identity")]
        public string upgradeId = "damage";
        public string displayName = "Weapon Damage";
        [TextArea(1, 2)]
        public string description = "Increases all weapon damage by +20% per tier.";
        public UpgradeStatType statType = UpgradeStatType.WeaponDamageMultiplier;

        [Header("Scaling & Economy (GDD: 60 * 1.5^level)")]
        public int baseCost = 60;
        public float costMultiplier = 1.5f;
        public int maxLevel = 5;

        [Tooltip("Bonus granted per purchased level (e.g. 0.20 for +20% damage, 20 for +20 HP, 0.45 for +0.45 m/s).")]
        public float bonusPerLevel = 0.20f;

        /// <summary>Calculates the coin price for the next tier given currentLevel (0-based).</summary>
        public int GetCostForNextLevel(int currentLevel)
        {
            if (currentLevel >= maxLevel) return -1;
            return Mathf.RoundToInt(baseCost * Mathf.Pow(costMultiplier, currentLevel));
        }

        /// <summary>Total stat bonus granted at currentLevel.</summary>
        public float GetTotalBonus(int currentLevel)
        {
            return Mathf.Clamp(currentLevel, 0, maxLevel) * bonusPerLevel;
        }
    }
}
