using UnityEngine;

namespace SilentSemester.Core
{
    /// <summary>
    /// Trigger zone placed at the Emergency Exit / Stairwell of each campus level.
    /// Completes the level once its waves or fuse objective is satisfied.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class LevelExitZone : MonoBehaviour
    {
        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player") && LevelManager.Instance != null)
            {
                LevelManager.Instance.TryCompleteAtExit();
            }
        }
    }
}
