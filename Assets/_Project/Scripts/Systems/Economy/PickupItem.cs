using SilentSemester.Combat;
using SilentSemester.Systems.Pooling;
using UnityEngine;

namespace SilentSemester.Systems.Economy
{
    public enum PickupKind
    {
        Coin,
        HealthMedkit,
        Fuse,
        AmmoBox
    }

    /// <summary>
    /// Trigger-based collectible pickup (Coins, Health Medkits, and Computer Lab Fuses).
    /// Uses imported PF_SM_Pickup_* 3D prefabs and returns cleanly to PoolManager on collection.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PickupItem : MonoBehaviour, IPoolable
    {
        [SerializeField] private PickupKind pickupKind = PickupKind.Coin;
        [SerializeField] private int amount = 2;
        [SerializeField] private float magnetRadius = 2.4f;
        [SerializeField] private float magnetSpeed = 7.5f;

        private Transform _playerTransform;
        private bool _collected;

        public PickupKind Kind => pickupKind;

        private void Awake()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        public void Initialize(PickupKind kind, int value)
        {
            pickupKind = kind;
            amount = value;
            _collected = false;
        }

        public void OnSpawnedFromPool()
        {
            _collected = false;
        }

        public void OnReturnedToPool()
        {
            _collected = true;
        }

        private void Start()
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _playerTransform = p.transform;
        }

        private void Update()
        {
            if (_collected || _playerTransform == null)
                return;

            // Gentle magnetic pull for coins so walking near loot feels snappy!
            if (pickupKind == PickupKind.Coin)
            {
                Vector3 target = _playerTransform.position + Vector3.up * 0.6f;
                float sqrDist = (target - transform.position).sqrMagnitude;
                if (sqrDist <= magnetRadius * magnetRadius)
                {
                    transform.position = Vector3.MoveTowards(transform.position, target, magnetSpeed * Time.deltaTime);
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected || !other.CompareTag("Player"))
                return;

            Collect(other.gameObject);
        }

        public void Collect(GameObject playerObj)
        {
            if (_collected) return;
            _collected = true;

            switch (pickupKind)
            {
                case PickupKind.Coin:
                    EconomyManager.Instance?.AddCoins(amount);
                    break;

                case PickupKind.HealthMedkit:
                    var h = playerObj != null ? playerObj.GetComponent<Health>() : null;
                    h?.Heal(amount);
                    EconomyManager.Instance?.NotifyToast($"+{amount} HEALTH RESTORED");
                    break;

                case PickupKind.Fuse:
                    EconomyManager.Instance?.NotifyFuseCollected();
                    break;

                case PickupKind.AmmoBox:
                    var wpn = playerObj != null ? playerObj.GetComponent<FirstPersonWeapon>() : null;
                    if (wpn != null) wpn.RefillReserveAmmo(0.55f);
                    EconomyManager.Instance?.NotifyToast("+AMMO REFILLED");
                    break;
            }

            Systems.AudioManager.Instance?.PlayPickupSfx(pickupKind);

            if (PoolManager.Instance != null)
                PoolManager.Instance.Despawn(gameObject);
            else
                gameObject.SetActive(false);
        }
    }
}
