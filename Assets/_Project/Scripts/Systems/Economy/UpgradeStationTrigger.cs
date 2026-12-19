using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSemester.Systems.Economy
{
    /// <summary>
    /// Placed on the imported PF_SM_UpgradeStation prop.
    /// Shows an interaction prompt when the player approaches and opens the Upgrade Shop on [E].
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class UpgradeStationTrigger : MonoBehaviour
    {
        public static event Action<bool> OnStationProximityChanged;
        public static event Action OnShopToggleRequested;

        private bool _playerInside;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                _playerInside = true;
                OnStationProximityChanged?.Invoke(true);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                _playerInside = false;
                OnStationProximityChanged?.Invoke(false);
            }
        }

        private void Update()
        {
            if (_playerInside && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                OnShopToggleRequested?.Invoke();
            }
        }
    }
}
