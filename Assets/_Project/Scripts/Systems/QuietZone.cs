using UnityEngine;

namespace SilentSemester.Systems
{
    /// <summary>
    /// Trigger volume representing a Quiet Zone (e.g., Library aisles or insulated alcove).
    /// While the Player stands inside, NoiseSystem decays twice as fast (12/sec instead of 6/sec).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class QuietZone : MonoBehaviour
    {
        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player") && NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.EnterQuietZone();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player") && NoiseSystem.Instance != null)
            {
                NoiseSystem.Instance.ExitQuietZone();
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.16f, 0.66f, 0.61f, 0.22f);
            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawCube(box.center, box.size);
                Gizmos.color = new Color(0.16f, 0.66f, 0.61f, 0.8f);
                Gizmos.DrawWireCube(box.center, box.size);
            }
        }
    }
}
