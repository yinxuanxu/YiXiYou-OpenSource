using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.AI;

namespace Zaomeng
{
    /// <summary>
    /// 敌方元素羽弹/投射物：沿发射方向高速飞旋，附带元素拖尾与命中元素效果回调。
    /// 支持悟空「棍花」零 GC 实时拦截并金光反弹出击原阵营敌人！
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        public static readonly List<EnemyProjectile> ActiveProjectiles = new List<EnemyProjectile>(32);

        public float speed = 14f;
        public float damage = 10f;
        public float knockback = 5f;
        public float life = 3.5f;
        public float hitRadius = 0.48f;

        GameObject owner;
        Vector3 dir;
        float born;
        bool spent;
        bool deflectedByPlayer;
        Color fxColor = new Color(1f, 0.35f, 0.25f);
        Action<Damageable, Vector3, Vector3> onHitTarget;
        static readonly Collider[] hitOverlapBuf = new Collider[16];

        public bool IsSpent => spent;
        public bool IsDeflectedByPlayer => deflectedByPlayer;
        public GameObject Owner => owner;
        public Vector3 Direction => dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            ActiveProjectiles.Clear();
        }

        void OnEnable()
        {
            if (!ActiveProjectiles.Contains(this))
                ActiveProjectiles.Add(this);
        }

        void OnDisable()
        {
            ActiveProjectiles.Remove(this);
        }

        void OnDestroy()
        {
            ActiveProjectiles.Remove(this);
        }

        /// <summary>供悟空「棍花」拦截偏转：将敌方投射物转为熔金反击弹道射向敌人并大幅提速增伤。</summary>
        public bool TryDeflect(Vector3 newDirection, GameObject deflector, float speedMultiplier = 1.50f, float damageMultiplier = 2.0f)
        {
            if (spent || deflectedByPlayer) return false;
            deflectedByPlayer = true;
            Vector3 d = newDirection.sqrMagnitude > 1e-4f ? newDirection.normalized : -dir;
            dir = d;
            owner = deflector;
            speed = Mathf.Max(speed * speedMultiplier, 22f);
            damage = Mathf.Max(damage * damageMultiplier, 22f);
            knockback = Mathf.Max(knockback * 1.4f, 8f);
            born = Time.time;
            life = 2.6f;
            fxColor = new Color(1f, 0.84f, 0.28f, 1f);
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            var mr = GetComponent<MeshRenderer>();
            if (mr != null)
                mr.sharedMaterial = RuntimeMaterials.CreateEmissive(fxColor, fxColor * 3.2f);
            var tr = GetComponent<TrailRenderer>();
            if (tr != null)
            {
                tr.startColor = new Color(1f, 0.88f, 0.38f, 0.95f);
                tr.endColor = new Color(1f, 0.52f, 0.14f, 0f);
                tr.Clear();
            }
            Vfx.HitSpark(transform.position, fxColor, 10, 5.2f);
            return true;
        }

        public static EnemyProjectile Spawn(Vector3 pos, Vector3 direction, GameObject owner,
                                            float speed, float damage, Color color, float size = 0.22f)
        {
            return Spawn(pos, direction, owner, speed, damage, color, size, null);
        }

        public static EnemyProjectile Spawn(Vector3 pos, Vector3 direction, GameObject owner,
                                            float speed, float damage, Color color, float size,
                                            Action<Damageable, Vector3, Vector3> onHit)
        {
            Vector3 d = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.back;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FeatherBlade";
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            go.transform.localScale = new Vector3(size * 1.15f, size * 0.72f, size * 3.6f);

            var col = go.GetComponent<Collider>();
            if (col != null) col.enabled = false;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = RuntimeMaterials.CreateEmissive(color, color * 2.4f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.startWidth = size * 1.15f;
            tr.endWidth = 0f;
            tr.minVertexDistance = 0.08f;
            var trailSh = RuntimeMaterials.PreferredAdditiveParticleShader;
            if (trailSh != null)
            {
                var tMat = RuntimeMaterials.CreateUrpParticleMaterial(color, additive: true);
                Vfx.ApplyColor(tMat, color);
                tr.material = tMat;
            }
            tr.startColor = new Color(color.r, color.g, color.b, 0.85f);
            tr.endColor = new Color(color.r, color.g, color.b, 0f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var p = go.AddComponent<EnemyProjectile>();
            p.dir = d;
            p.owner = owner;
            p.speed = speed;
            p.damage = damage;
            p.fxColor = color;
            p.onHitTarget = onHit;
            p.born = Time.time;
            return p;
        }

        void Update()
        {
            if (spent) return;
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;
            float dt = Time.deltaTime;
            transform.position += dir * speed * dt;
            transform.Rotate(Vector3.forward, 540f * dt, Space.Self);

            if (Time.time - born > life) { Destroy(gameObject); return; }

            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, hitRadius, hitOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var col = hitOverlapBuf[i];
                if (col == null) continue;
                var d = col.GetComponentInParent<Damageable>();
                if (d == null || !d.IsAlive) continue;
                if (owner != null && d.gameObject == owner) continue;
                if (!deflectedByPlayer)
                {
                    if (d.GetComponent<TravelEnemyAI>() != null || d.GetComponent<MythEnemyBase>() != null || d.GetComponent<EnemyAI>() != null)
                        continue;
                }
                else
                {
                    if (d.GetComponent<TravelController>() != null) continue;
                }

                Vector3 hitPt = transform.position;
                d.TakeDamage(new DamageInfo(damage, hitPt, dir * knockback, owner, deflectedByPlayer));
                if (deflectedByPlayer)
                {
                    var myth = d.GetComponent<MythEnemyBase>();
                    if (myth != null) myth.AddPostureDamage(24f, "棍花反弹破势");
                }
                Vfx.HitSpark(hitPt, fxColor, deflectedByPlayer ? 10 : 6, deflectedByPlayer ? 5.0f : 4.0f);
                if (!deflectedByPlayer && onHitTarget != null) onHitTarget(d, hitPt, dir);
                spent = true;
                Destroy(gameObject);
                return;
            }
        }
    }
}
