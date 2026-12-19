using UnityEngine;

namespace SilentSemester.Enemies
{
    /// <summary>
    /// Attached to bone-tracked hitbox colliders (e.g., mixamorig:Head on zombie prefabs)
    /// to support accurate headshot detection and damage multipliers.
    /// </summary>
    public class ZombieHitbox : MonoBehaviour
    {
        [SerializeField] private bool isHead = true;
        [SerializeField] private EnemyController owner;

        public bool IsHead => isHead;
        public EnemyController Owner => owner != null ? owner : (owner = GetComponentInParent<EnemyController>());

        public void Configure(EnemyController enemyOwner, bool head)
        {
            owner = enemyOwner;
            isHead = head;
        }
    }
}
