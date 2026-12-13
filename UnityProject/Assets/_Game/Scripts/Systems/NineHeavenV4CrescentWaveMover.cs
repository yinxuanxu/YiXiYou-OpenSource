using UnityEngine;
using Zaomeng.Systems.AI;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 巨灵神 3A 罡风裂云金月斧波驱动器（独立单类 MonoScript，0-GC 非分配球体命中 + 起手平滑脱刃显形 + 动态火光随行 + 尾段墨烟消散）。
    /// </summary>
    public sealed class NineHeavenV4CrescentWaveMover : MonoBehaviour
    {
        static readonly Collider[] HitBuf = new Collider[12];
        static readonly int PropAlphaGain = Shader.PropertyToID("_AlphaGain");

        Vector3 startPos;
        Vector3 dir = Vector3.forward;
        float rollDeg = -14f;
        GameObject owner;
        float speed = 20f;
        float damage = 22f;
        float hitRadius = 1.65f;
        float lifetime = 1.85f;
        float elapsed;
        bool hasHitPlayer;
        Vector3 baseScale = Vector3.one;

        MeshRenderer[] renderers;
        float[] baseAlphas;
        Light waveLight;
        float baseLightIntensity = 3.8f;
        MaterialPropertyBlock mpb;

        public void Initialize(Vector3 direction, GameObject ownerGo, float spd, float dmg, float radius, float lifeSec, float rollAngleDeg = -14f)
        {
            startPos = transform.position;
            dir = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward;
            rollDeg = rollAngleDeg;
            owner = ownerGo;
            speed = Mathf.Max(spd, 6f);
            damage = dmg;
            hitRadius = Mathf.Clamp(radius, 0.8f, 3.5f);
            lifetime = Mathf.Clamp(lifeSec, 0.4f, 4.0f);
            baseScale = transform.localScale;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);

            mpb = new MaterialPropertyBlock();
            renderers = GetComponentsInChildren<MeshRenderer>(true);
            baseAlphas = new float[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                baseAlphas[i] = (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(PropAlphaGain))
                    ? r.sharedMaterial.GetFloat(PropAlphaGain)
                    : -1f;
            }
            waveLight = GetComponentInChildren<Light>(true);
            if (waveLight != null) baseLightIntensity = waveLight.intensity;
            EvaluateAt(0f, movePosition: false);
        }

        /// <summary>确定性求值：0..0.11s 从斧锋平滑脱刃展开，中段随气流延展，0.68..1.00 丝滑淡散熄光。</summary>
        public void EvaluateAt(float t, bool movePosition = true)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.01f, lifetime));
            if (movePosition)
                transform.position = startPos + dir * (speed * t);

            // 脱刃展开曲线（杜绝 1 帧 100% 硬弹出）+ 尾段柔化消散
            float emerge = Mathf.Clamp01(t / 0.11f);
            float emergeEase = 1f - Mathf.Pow(1f - emerge, 3f);
            float tailFade = u > 0.66f ? Mathf.Clamp01((1f - u) / 0.34f) : 1f;
            float tailEase = tailFade * tailFade * (3f - 2f * tailFade);

            float widthGrow = Mathf.Lerp(0.32f, 1.0f, emergeEase) * (1f + u * 0.42f);
            float depthGrow = Mathf.Lerp(0.24f, 1.0f, emergeEase) * Mathf.Lerp(0.65f, 1f, tailEase);
            transform.localScale = new Vector3(
                baseScale.x * widthGrow,
                baseScale.y * Mathf.Lerp(0.45f, 1f, emergeEase),
                baseScale.z * depthGrow);

            float alphaMul = emergeEase * tailEase;
            if (renderers != null && mpb != null)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (baseAlphas[i] < 0f || renderers[i] == null) continue;
                    renderers[i].GetPropertyBlock(mpb);
                    mpb.SetFloat(PropAlphaGain, baseAlphas[i] * alphaMul);
                    renderers[i].SetPropertyBlock(mpb);
                }
            }
            if (waveLight != null)
                waveLight.intensity = baseLightIntensity * alphaMul;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / lifetime);
            EvaluateAt(elapsed, movePosition: true);

            if (!hasHitPlayer && u < 0.88f)
            {
                int n = Physics.OverlapSphereNonAlloc(transform.position, hitRadius, HitBuf, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = HitBuf[i];
                    if (c == null) continue;
                    var dmgTarget = c.GetComponentInParent<Damageable>();
                    if (dmgTarget == null || !dmgTarget.IsAlive) continue;
                    if (owner != null && dmgTarget.gameObject == owner) continue;
                    if (dmgTarget.GetComponent<MythEnemyBase>() != null || dmgTarget.GetComponent<TravelEnemyAI>() != null) continue;

                    hasHitPlayer = true;
                    dmgTarget.TakeDamage(new DamageInfo(damage, transform.position, dir * 10f, owner, heavy: true));
                    Vfx.HitSpark(transform.position, InkGoldUI.GoldBright, 14, 4.8f);
                    break;
                }
            }

            if (elapsed >= lifetime)
                Destroy(gameObject);
        }
    }
}
