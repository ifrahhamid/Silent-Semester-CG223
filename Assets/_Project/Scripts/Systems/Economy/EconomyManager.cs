using System;
using SilentSemester.Combat;
using SilentSemester.Enemies;
using SilentSemester.Player;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using UnityEngine;

namespace SilentSemester.Systems.Economy
{
    /// <summary>
    /// Manages coins, kill-based weapon unlocks, the 4 ScriptableObject Shop Upgrades,
    /// coin drops on enemy death, and persistent PlayerPrefs syncing.
    /// </summary>
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        [Header("Shop Upgrades (4 ScriptableObjects)")]
        [SerializeField] private UpgradeData[] upgrades;

        [Header("Kill-Based Weapon Unlocks (Level-Gated Progression)")]
        [Tooltip("Kills required to earn the Campus Pistol (slot 2, available from Level 1).")]
        [SerializeField] private int killsForPistol = 2;

        [Tooltip("Kills required to earn the Micro SMG (slot 3, unlocks from Level 2 onward).")]
        [SerializeField] private int killsForMicroSmg = 6;

        [Tooltip("Kills required to earn the Assault Rifle (slot 4, unlocks from Level 3 onward).")]
        [SerializeField] private int killsForAssaultRifle = 12;

        [Header("Loot Drop Prefabs")]
        [SerializeField] private GameObject coinPickupPrefab;
        [SerializeField] private GameObject ammoPickupPrefab;
        [Range(0f, 1f)] [SerializeField] private float ammoDropChance = 0.15f;
        [SerializeField] private int minKillsBetweenAmmoDrops = 4;
        [SerializeField] private float minSecondsBetweenAmmoDrops = 12f;

        private int _killsSinceAmmoDrop;
        private float _nextAllowedAmmoDropTime;

        public UpgradeData[] Upgrades => upgrades;
        public int Coins { get; private set; }
        public int TotalKills { get; private set; }
        public int FusesCollectedInLevel { get; private set; }

        public event Action<int> OnCoinsChanged;
        public event Action<int> OnKillsChanged;
        public event Action<int> OnFusesChanged;
        public event Action<UpgradeData, int> OnUpgradePurchased;
        public event Action<string> OnToastMessage;
        public event Action<string> OnWeaponUnlocked;

        private Health _playerHealth;
        private FirstPersonController _playerController;
        private FirstPersonWeapon _playerWeapon;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            EnemyController.OnAnyEnemyKilled += HandleEnemyKilled;
        }

        private void OnDisable()
        {
            EnemyController.OnAnyEnemyKilled -= HandleEnemyKilled;
        }

        private void Start()
        {
            Coins = SaveManager.Coins;
            TotalKills = SaveManager.TotalKills;
            FusesCollectedInLevel = 0;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _playerHealth = player.GetComponent<Health>();
                _playerController = player.GetComponent<FirstPersonController>();
                _playerWeapon = player.GetComponent<FirstPersonWeapon>();
            }

            if (coinPickupPrefab != null && PoolManager.Instance != null)
            {
                PoolManager.Instance.Prewarm(coinPickupPrefab, 20);
            }
            if (ammoPickupPrefab != null && PoolManager.Instance != null)
            {
                PoolManager.Instance.Prewarm(ammoPickupPrefab, 8);
            }

            ApplyAllUpgradesToPlayer();
            OnCoinsChanged?.Invoke(Coins);
            OnKillsChanged?.Invoke(TotalKills);
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            SaveManager.Coins = Coins;
            OnCoinsChanged?.Invoke(Coins);
        }

        public bool TryPurchaseUpgrade(UpgradeData upgrade)
        {
            if (upgrade == null) return false;

            int currentLevel = SaveManager.GetUpgradeLevel(upgrade.upgradeId);
            int cost = upgrade.GetCostForNextLevel(currentLevel);
            if (cost < 0 || Coins < cost)
                return false;

            Coins -= cost;
            SaveManager.Coins = Coins;
            int newLevel = currentLevel + 1;
            SaveManager.SetUpgradeLevel(upgrade.upgradeId, newLevel);

            ApplyAllUpgradesToPlayer();
            OnCoinsChanged?.Invoke(Coins);
            OnUpgradePurchased?.Invoke(upgrade, newLevel);
            NotifyToast($"{upgrade.displayName.ToUpperInvariant()} LVL {newLevel}!");
            return true;
        }

        public bool TryBuyWeaponUnlock(WeaponData weapon)
        {
            if (weapon == null) return false;
            int curLevel = Core.LevelManager.Instance != null && Core.LevelManager.Instance.CurrentLevel != null
                ? Core.LevelManager.Instance.CurrentLevel.levelNumber
                : SaveManager.SelectedLevelNumber;
            if (curLevel < weapon.minUnlockLevel)
                return false;

            if (SaveManager.IsWeaponUnlocked(weapon.weaponId, weapon.unlockedByDefault))
                return true;

            if (Coins < weapon.unlockCost)
                return false;

            Coins -= weapon.unlockCost;
            SaveManager.Coins = Coins;
            OnCoinsChanged?.Invoke(Coins);

            UnlockWeaponAndNotify(weapon.weaponId, weapon.displayName);
            return true;
        }

        public void NotifyFuseCollected()
        {
            FusesCollectedInLevel++;
            OnFusesChanged?.Invoke(FusesCollectedInLevel);
            NotifyToast($"FUSE COLLECTED ({FusesCollectedInLevel})");
        }

        public void NotifyToast(string msg)
        {
            OnToastMessage?.Invoke(msg);
        }

        public void ApplyAllUpgradesToPlayer()
        {
            if (upgrades == null) return;

            float dmgMult = 1f;
            float rateMult = 1f;
            float hpBonus = 0f;
            float speedBonus = 0f;

            foreach (var upg in upgrades)
            {
                if (upg == null) continue;
                int lvl = SaveManager.GetUpgradeLevel(upg.upgradeId);
                float total = upg.GetTotalBonus(lvl);

                switch (upg.statType)
                {
                    case UpgradeStatType.WeaponDamageMultiplier: dmgMult += total; break;
                    case UpgradeStatType.FireRateMultiplier: rateMult += total; break;
                    case UpgradeStatType.MaxHealthBonus: hpBonus += total; break;
                    case UpgradeStatType.MoveSpeedBonus: speedBonus += total; break;
                }
            }

            if (_playerHealth != null) _playerHealth.SetMaxHealth(100f + hpBonus, refill: false);
            if (_playerController != null) _playerController.SetSpeedBonus(speedBonus);
            if (_playerWeapon != null) _playerWeapon.SetUpgradeMultipliers(dmgMult, rateMult);
        }

        private void HandleEnemyKilled(EnemyController enemy)
        {
            TotalKills++;
            SaveManager.TotalKills = TotalKills;
            OnKillsChanged?.Invoke(TotalKills);

            // Drop pooled coin pickup right where the zombie died!
            int reward = enemy != null && enemy.Data != null ? enemy.Data.coinReward : 2;
            if (coinPickupPrefab != null && enemy != null)
            {
                Vector3 dropPos = enemy.transform.position + Vector3.up * 0.25f;
                GameObject coinObj = PoolManager.Instance != null
                    ? PoolManager.Instance.Spawn(coinPickupPrefab, dropPos, Quaternion.identity)
                    : Instantiate(coinPickupPrefab, dropPos, Quaternion.identity);

                var pickup = coinObj.GetComponent<PickupItem>();
                if (pickup != null) pickup.Initialize(PickupKind.Coin, reward);

                // Scarce tactical Ammo Box drops (never every zombie — enforces kill gap + cooldown + 15% chance!)
                _killsSinceAmmoDrop++;
                if (ammoPickupPrefab != null &&
                    _killsSinceAmmoDrop >= minKillsBetweenAmmoDrops &&
                    Time.time >= _nextAllowedAmmoDropTime &&
                    UnityEngine.Random.value <= ammoDropChance)
                {
                    _killsSinceAmmoDrop = 0;
                    _nextAllowedAmmoDropTime = Time.time + minSecondsBetweenAmmoDrops;
                    Vector3 ammoPos = enemy.transform.position + new Vector3(0.45f, 0.12f, 0.35f);
                    GameObject ammoObj = PoolManager.Instance != null
                        ? PoolManager.Instance.Spawn(ammoPickupPrefab, ammoPos, Quaternion.identity)
                        : Instantiate(ammoPickupPrefab, ammoPos, Quaternion.identity);
                    var ammoPick = ammoObj.GetComponent<PickupItem>();
                    if (ammoPick != null) ammoPick.Initialize(PickupKind.AmmoBox, 1);
                }
            }
            else
            {
                AddCoins(reward);
            }

            CheckKillBasedWeaponUnlocks();
        }

        private void CheckKillBasedWeaponUnlocks()
        {
            int curLevel = Core.LevelManager.Instance != null && Core.LevelManager.Instance.CurrentLevel != null
                ? Core.LevelManager.Instance.CurrentLevel.levelNumber
                : SaveManager.SelectedLevelNumber;

            // Level 1: Bat [1] -> Pistol [2] only!
            if (TotalKills >= killsForPistol && !SaveManager.IsWeaponUnlocked("pistol", false))
                UnlockWeaponAndNotify("pistol", "Campus Pistol [2]");

            // Level 2+: Micro SMG [3] unlocks (so Level 2 has Bat, Pistol, SMG — first 3 weapons!)
            if (curLevel >= 2 && TotalKills >= killsForMicroSmg && !SaveManager.IsWeaponUnlocked("micro_smg", false))
                UnlockWeaponAndNotify("micro_smg", "Micro SMG [3]");

            // Level 3+: Assault Rifle [4] unlocks
            if (curLevel >= 3 && TotalKills >= killsForAssaultRifle && !SaveManager.IsWeaponUnlocked("assault_rifle", false))
                UnlockWeaponAndNotify("assault_rifle", "Assault Rifle [4]");
        }

        private void UnlockWeaponAndNotify(string weaponId, string label)
        {
            SaveManager.UnlockWeapon(weaponId);
            OnWeaponUnlocked?.Invoke(weaponId);
            NotifyToast($"WEAPON UNLOCKED: {label.ToUpperInvariant()}!");
        }
    }
}
