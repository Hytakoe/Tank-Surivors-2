using Game.Combat;
using Game.Core;
using Game.Enemies.Bosses;
using Game.Tank;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Лёгкий компонент для проезжаемых декоративных объектов (Decor_*).
    /// При наезде танка игрока или крупного босса объект скрывается до возврата в пул,
    /// проигрывает пулированные осколки/пыль и приглушённый звук разрушения.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class DestructibleProp : MonoBehaviour
    {
        [Header("Debris VFX (Pooled)")]
        [SerializeField, Range(0, 8)] private int debrisCount = 4;
        [SerializeField] private float debrisScale = 0.20f;
        [SerializeField] private Color debrisColor = new Color(0.55f, 0.48f, 0.40f, 1f);
        [SerializeField] private GameObject debrisPrefabOverride;

        [Header("Dust VFX (Pooled)")]
        [SerializeField] private Color dustColor = new Color(0.68f, 0.64f, 0.56f, 0.48f);
        [SerializeField] private float dustStartScale = 0.75f;
        [SerializeField] private float dustEndScale = 2.15f;
        [SerializeField] private float dustDuration = 0.38f;

        private Collider _triggerCollider;
        private bool _isDestroyed;

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Awake()
        {
            _triggerCollider = GetComponent<Collider>();
            if (_triggerCollider != null && !_triggerCollider.isTrigger)
            {
                _triggerCollider.isTrigger = true;
            }
        }

        private void OnEnable()
        {
            _isDestroyed = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_isDestroyed || other == null) return;
            bool isPlayer = IsPlayerActor(other);
            if (!isPlayer && other.GetComponentInParent<BossController3D>() == null) return;

            BreakProp(other.transform.position, isPlayer);
        }

        private static bool IsPlayerActor(Collider other)
        {
            if (other.CompareTag("Player")) return true;
            return other.GetComponentInParent<PlayerTankController3D>() != null;
        }

        private void BreakProp(Vector3 impactSourcePos, bool byPlayer)
        {
            _isDestroyed = true;

            Vector3 pos = transform.position;
            RunSessionController session = RunSessionController.Instance;
            GameBootstrapper boot = GameBootstrapper.Instance;

            TrackDustPool3D dustPool = session != null ? session.TrackDustPool : null;
            if (dustPool != null)
            {
                Vector3 dustPos = new Vector3(pos.x, 0.05f, pos.z);
                dustPool.Spawn(
                    dustPos,
                    Random.Range(0f, 360f),
                    dustStartScale,
                    dustEndScale,
                    dustDuration,
                    dustColor);
            }

            PoolService pools = boot != null ? boot.Pools : null;
            GameObject debrisPrefab = debrisPrefabOverride != null
                ? debrisPrefabOverride
                : (session != null ? session.EnemyDebrisPrefab : null);

            if (pools != null && debrisPrefab != null && debrisCount > 0)
            {
                Vector3 pushDir = pos - impactSourcePos;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude > 0.001f) pushDir.Normalize();
                else pushDir = Vector3.forward;

                Vector3 origin = new Vector3(pos.x, 0.30f, pos.z);
                for (int i = 0; i < debrisCount; i++)
                {
                    EnemyDebrisVfx3D shard = pools.Get<EnemyDebrisVfx3D>(debrisPrefab, origin, Random.rotation);
                    if (shard == null) continue;

                    float angle = (i / (float)debrisCount) * Mathf.PI * 2f + Random.Range(-0.5f, 0.5f);
                    float horizSpeed = Random.Range(2.4f, 5.0f);
                    Vector3 vel = new Vector3(
                        Mathf.Cos(angle) * horizSpeed + pushDir.x * 1.8f,
                        Random.Range(3.2f, 5.8f),
                        Mathf.Sin(angle) * horizSpeed + pushDir.z * 1.8f);
                    Vector3 angVel = new Vector3(
                        Random.Range(-480f, 480f),
                        Random.Range(-480f, 480f),
                        Random.Range(-480f, 480f));

                    shard.Launch(
                        pools,
                        vel,
                        angVel,
                        debrisScale * Random.Range(0.75f, 1.25f),
                        debrisColor,
                        0.32f);
                }
            }

            if (byPlayer && session != null && session.Achievements != null)
            {
                session.Achievements.NotifyDecorDestroyed();
            }

            boot?.Audio?.PlayPropBreak();
            gameObject.SetActive(false);
        }
    }
}
