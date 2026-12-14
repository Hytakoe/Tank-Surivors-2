using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Метка принадлежности заспавненного объекта к конкретному префаб-пулу.
    /// </summary>
    public sealed class PooledObjectTag : MonoBehaviour
    {
        [HideInInspector] public GameObject PrefabKey;
        [HideInInspector] public bool IsInPool;
    }

    /// <summary>
    /// Менеджер пулинга объектов без аллокаций и перезагрузки сцены.
    /// </summary>
    public sealed class PoolService : MonoBehaviour
    {
        private sealed class PoolBucket
        {
            public GameObject Prefab;
            public Stack<GameObject> Inactive = new Stack<GameObject>(64);
            public List<GameObject> Active = new List<GameObject>(128);
        }

        private readonly Dictionary<GameObject, PoolBucket> _buckets = new Dictionary<GameObject, PoolBucket>(64);
        private Transform _poolRoot;

        private void Awake()
        {
            var rootGo = new GameObject("PoolContainer");
            rootGo.transform.SetParent(transform, false);
            _poolRoot = rootGo.transform;
        }

        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;
            var bucket = GetOrCreateBucket(prefab);
            int toCreate = count - bucket.Inactive.Count;
            for (int i = 0; i < toCreate; i++)
            {
                GameObject instance = CreateNew(prefab, bucket);
                instance.SetActive(false);
                instance.transform.SetParent(_poolRoot, false);
                var tag = instance.GetComponent<PooledObjectTag>();
                tag.IsInPool = true;
                bucket.Inactive.Push(instance);
            }
        }

        public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null) return null;
            var bucket = GetOrCreateBucket(prefab);
            GameObject instance = null;

            while (bucket.Inactive.Count > 0 && instance == null)
            {
                instance = bucket.Inactive.Pop();
            }

            if (instance == null)
            {
                instance = CreateNew(prefab, bucket);
            }

            var tag = instance.GetComponent<PooledObjectTag>();
            tag.IsInPool = false;

            Transform tr = instance.transform;
            tr.SetParent(parent, false);
            tr.SetPositionAndRotation(position, rotation);
            tr.localScale = prefab.transform.localScale;

            instance.SetActive(true);
            bucket.Active.Add(instance);
            return instance;
        }

        public T Get<T>(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            GameObject go = Get(prefab, position, rotation, parent);
            return go != null ? go.GetComponent<T>() : null;
        }

        public void Release(GameObject instance)
        {
            if (instance == null) return;
            var tag = instance.GetComponent<PooledObjectTag>();
            if (tag == null)
            {
                instance.SetActive(false);
                return;
            }
            if (tag.IsInPool) return;

            if (tag.PrefabKey != null && _buckets.TryGetValue(tag.PrefabKey, out var bucket))
            {
                bucket.Active.Remove(instance);
                tag.IsInPool = true;
                instance.SetActive(false);
                instance.transform.SetParent(_poolRoot, false);
                bucket.Inactive.Push(instance);
            }
            else
            {
                instance.SetActive(false);
            }
        }

        public void ReleaseAllActive()
        {
            foreach (var kv in _buckets)
            {
                var bucket = kv.Value;
                for (int i = bucket.Active.Count - 1; i >= 0; i--)
                {
                    GameObject go = bucket.Active[i];
                    if (go == null) continue;
                    var tag = go.GetComponent<PooledObjectTag>();
                    if (tag != null) tag.IsInPool = true;
                    go.SetActive(false);
                    go.transform.SetParent(_poolRoot, false);
                    bucket.Inactive.Push(go);
                }
                bucket.Active.Clear();
            }
        }

        private PoolBucket GetOrCreateBucket(GameObject prefab)
        {
            if (!_buckets.TryGetValue(prefab, out var bucket))
            {
                bucket = new PoolBucket { Prefab = prefab };
                _buckets[prefab] = bucket;
            }
            return bucket;
        }

        private GameObject CreateNew(GameObject prefab, PoolBucket bucket)
        {
            GameObject go = Instantiate(prefab);
            var tag = go.GetComponent<PooledObjectTag>();
            if (tag == null) tag = go.AddComponent<PooledObjectTag>();
            tag.PrefabKey = bucket.Prefab;
            tag.IsInPool = false;
            return go;
        }
    }
}
