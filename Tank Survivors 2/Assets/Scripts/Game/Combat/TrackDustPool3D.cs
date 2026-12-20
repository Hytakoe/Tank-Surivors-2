using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Общий лёгкий Zero-Allocation Object Pool для Quad-эффектов пыли и следов гусениц.
    /// Кэширует ссылки на TrackDustVfx3D при предпрогреве (0 GetComponent и 0 аллокаций в Update).
    /// </summary>
    public sealed class TrackDustPool3D
    {
        private readonly Stack<TrackDustVfx3D> _inactive = new Stack<TrackDustVfx3D>(48);
        private readonly List<TrackDustVfx3D> _active = new List<TrackDustVfx3D>(48);

        private GameObject _prefab;
        private Transform _container;

        public bool IsEmissionEnabled { get; set; } = true;

        public void Prewarm(GameObject prefab, Transform parentRoot, int count)
        {
            if (prefab == null) return;
            _prefab = prefab;

            if (_container == null)
            {
                GameObject rootGo = new GameObject("TrackDustPool");
                if (parentRoot != null) rootGo.transform.SetParent(parentRoot, false);
                _container = rootGo.transform;
            }

            int toCreate = count - _inactive.Count;
            for (int i = 0; i < toCreate; i++)
            {
                TrackDustVfx3D item = CreateInstance();
                if (item == null) break;
                item.gameObject.SetActive(false);
                _inactive.Push(item);
            }
        }

        public void Spawn(
            Vector3 worldPos,
            float yawDeg,
            float startScale,
            float endScale,
            float duration,
            Color color)
        {
            if (!IsEmissionEnabled || _prefab == null) return;

            TrackDustVfx3D item = null;
            while (_inactive.Count > 0 && item == null)
            {
                item = _inactive.Pop();
            }

            if (item == null)
            {
                item = CreateInstance();
                if (item == null) return;
            }

            item.ActiveIndex = _active.Count;
            _active.Add(item);
            item.gameObject.SetActive(true);
            item.Play(this, worldPos, yawDeg, startScale, endScale, duration, color);
        }

        public void SpawnStepPuff(Vector3 worldPos, float startScale, float endScale, float duration, Color color)
        {
            Spawn(worldPos, Random.Range(0f, 360f), startScale, endScale, duration, color);
        }

        public void Release(TrackDustVfx3D item)
        {
            if (item == null) return;

            int idx = item.ActiveIndex;
            if (idx >= 0 && idx < _active.Count && _active[idx] == item)
            {
                int lastIdx = _active.Count - 1;
                if (idx != lastIdx)
                {
                    TrackDustVfx3D swapped = _active[lastIdx];
                    _active[idx] = swapped;
                    if (swapped != null) swapped.ActiveIndex = idx;
                }
                _active.RemoveAt(lastIdx);
            }

            item.ActiveIndex = -1;
            item.gameObject.SetActive(false);
            _inactive.Push(item);
        }

        public void ReleaseAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                TrackDustVfx3D item = _active[i];
                if (item == null) continue;
                item.ActiveIndex = -1;
                item.gameObject.SetActive(false);
                _inactive.Push(item);
            }
            _active.Clear();
        }

        private TrackDustVfx3D CreateInstance()
        {
            GameObject go = Object.Instantiate(_prefab, _container);
            TrackDustVfx3D vfx = go.GetComponent<TrackDustVfx3D>();
            if (vfx == null) vfx = go.AddComponent<TrackDustVfx3D>();
            vfx.ActiveIndex = -1;
            return vfx;
        }
    }
}
