using System.Collections.Generic;
using UnityEngine;

namespace SilentSemester.Systems.Pooling
{
    /// <summary>
    /// Central Object Pool manager for Silent Semester.
    /// Reuses frequently spawned objects (projectiles, hit sparks, zombies, coins)
    /// to eliminate runtime Instantiate/Destroy garbage collection spikes.
    /// </summary>
    public class PoolManager : MonoBehaviour
    {
        public static PoolManager Instance { get; private set; }

        private readonly Dictionary<int, Queue<GameObject>> _pools = new Dictionary<int, Queue<GameObject>>();
        private readonly Dictionary<int, int> _instanceToPrefabKey = new Dictionary<int, int>();
        private Transform _poolRoot;

        /// <summary>Total number of currently active pooled objects spawned in the scene.</summary>
        public int ActiveCount { get; private set; }

        /// <summary>Total number of inactive objects waiting in queues ready for instant reuse.</summary>
        public int AvailableCount { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            var rootObj = new GameObject("PooledObjects");
            rootObj.transform.SetParent(transform, false);
            _poolRoot = rootObj.transform;
        }

        /// <summary>
        /// Pre-creates a batch of inactive instances during scene startup so gameplay has zero hitches.
        /// </summary>
        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0)
                return;

            Queue<GameObject> queue = GetOrCreateQueue(prefab);
            int key = prefab.GetInstanceID();

            for (int i = 0; i < count; i++)
            {
                GameObject obj = CreatePooledInstance(prefab, key);
                obj.SetActive(false);
                queue.Enqueue(obj);
                AvailableCount++;
            }
        }

        /// <summary>
        /// Retrieves a pooled object (or creates one if the queue is empty), places it, and activates it.
        /// </summary>
        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
                return null;

            Queue<GameObject> queue = GetOrCreateQueue(prefab);
            int key = prefab.GetInstanceID();

            GameObject obj = null;
            while (queue.Count > 0 && obj == null)
            {
                obj = queue.Dequeue();
                AvailableCount = Mathf.Max(0, AvailableCount - 1);
            }

            if (obj == null)
            {
                obj = CreatePooledInstance(prefab, key);
            }

            obj.transform.SetPositionAndRotation(position, rotation);
            obj.SetActive(true);
            ActiveCount++;

            NotifySpawned(obj);
            return obj;
        }

        /// <summary>
        /// Generic convenience overload that returns the requested component directly.
        /// </summary>
        public T Spawn<T>(T prefabComponent, Vector3 position, Quaternion rotation) where T : Component
        {
            if (prefabComponent == null)
                return null;

            GameObject go = Spawn(prefabComponent.gameObject, position, rotation);
            return go != null ? go.GetComponent<T>() : null;
        }

        /// <summary>
        /// Deactivates an object and returns it to its pool for future reuse.
        /// Falls back to Destroy if the object did not originate from PoolManager.
        /// </summary>
        public void Despawn(GameObject instance)
        {
            if (instance == null)
                return;

            int instanceId = instance.GetInstanceID();
            if (!_instanceToPrefabKey.TryGetValue(instanceId, out int prefabKey) || !_pools.TryGetValue(prefabKey, out Queue<GameObject> queue))
            {
                Destroy(instance);
                return;
            }

            if (!instance.activeSelf)
                return;

            NotifyReturned(instance);
            instance.SetActive(false);
            instance.transform.SetParent(_poolRoot, false);
            queue.Enqueue(instance);

            ActiveCount = Mathf.Max(0, ActiveCount - 1);
            AvailableCount++;
        }

        private Queue<GameObject> GetOrCreateQueue(GameObject prefab)
        {
            int key = prefab.GetInstanceID();
            if (!_pools.TryGetValue(key, out Queue<GameObject> queue))
            {
                queue = new Queue<GameObject>();
                _pools[key] = queue;
            }
            return queue;
        }

        private GameObject CreatePooledInstance(GameObject prefab, int prefabKey)
        {
            GameObject obj = Instantiate(prefab, _poolRoot);
            _instanceToPrefabKey[obj.GetInstanceID()] = prefabKey;
            return obj;
        }

        private static void NotifySpawned(GameObject obj)
        {
            var poolables = obj.GetComponentsInChildren<IPoolable>(true);
            for (int i = 0; i < poolables.Length; i++)
            {
                poolables[i].OnSpawnedFromPool();
            }
        }

        private static void NotifyReturned(GameObject obj)
        {
            var poolables = obj.GetComponentsInChildren<IPoolable>(true);
            for (int i = 0; i < poolables.Length; i++)
            {
                poolables[i].OnReturnedToPool();
            }
        }
    }
}
