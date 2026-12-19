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
        [Tooltip("Maximum horizontal distance from the Exit Door threshold required to finish the level.")]
        [SerializeField] private float maxCompleteDistance = 1.05f;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerStay(Collider other)
        {
            if (!other.CompareTag("Player") || LevelManager.Instance == null || LevelManager.Instance.IsLevelComplete)
                return;

            Vector2 p = new Vector2(other.transform.position.x, other.transform.position.z);
            Vector2 e = new Vector2(transform.position.x, transform.position.z);
            if (Vector2.Distance(p, e) <= maxCompleteDistance)
            {
                LevelManager.Instance.TryCompleteAtExit();
            }
        }
    }
}
