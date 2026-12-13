using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 巨灵神 3A「裂地震岳三踏」线性涌出石柱群驱动器（独立单类 MonoScript，0-GC 先裂地预警 -> 逐波破土弹射 -> 冷却沉降消隐）。
    /// </summary>
    public sealed class NineHeavenV4StonePillarEruptor : MonoBehaviour
    {
        static readonly Collider[] HitBuf = new Collider[12];
        static readonly int PropAlphaGain = Shader.PropertyToID("_AlphaGain");

        Transform[] pillars;
        Transform[] fissures;
        MeshRenderer[] fissureRenderers;
        Vector3[] fissureTargetScale;
        float[] fissureBaseAlpha;
        Vector3[] pillarTargetPos;
        Vector3[] pillarTargetScale;
        float[] pillarDelay;
        bool[] pillarErupted;

        GameObject owner;
        float damage = 24f;
        float totalLife = 2.45f;
        float elapsed;
        MaterialPropertyBlock mpb;

        public void Initialize(
            Transform[] pillarObjs, Vector3[] targetPos, Vector3[] targetScale, float[] delays,
            GameObject ownerGo, float dmg, Transform[] fissureObjs = null)
        {
            pillars = pillarObjs;
            fissures = fissureObjs;
            pillarTargetPos = targetPos;
            pillarTargetScale = targetScale;
            pillarDelay = delays;
            int n = pillarObjs != null ? pillarObjs.Length : 0;
            pillarErupted = new bool[n];
            owner = ownerGo;
            damage = dmg;
            mpb = new MaterialPropertyBlock();

            if (fissures != null && fissures.Length > 0)
            {
                fissureRenderers = new MeshRenderer[fissures.Length];
                fissureTargetScale = new Vector3[fissures.Length];
                fissureBaseAlpha = new float[fissures.Length];
                for (int i = 0; i < fissures.Length; i++)
                {
                    if (fissures[i] == null) continue;
                    fissureTargetScale[i] = fissures[i].localScale;
                    var mr = fissures[i].GetComponent<MeshRenderer>();
                    fissureRenderers[i] = mr;
                    fissureBaseAlpha[i] = (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty(PropAlphaGain))
                        ? mr.sharedMaterial.GetFloat(PropAlphaGain)
                        : 0.85f;
                }
            }

            float maxD = 0f;
            if (delays != null)
                for (int i = 0; i < delays.Length; i++) if (delays[i] > maxD) maxD = delays[i];
            totalLife = maxD + 1.95f;
            EvaluateVisualAt(0f);
        }

        /// <summary>供运行期与编辑器实机 GIF 帧录制共用：逐波裂地预警(-0.12s..0s) -> 破土(0..0.20s) -> 沉降冷却(1.15..1.85s)。</summary>
        public void EvaluateVisualAt(float timeSec)
        {
            if (pillars == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();

            for (int i = 0; i < pillars.Length; i++)
            {
                float t = timeSec - pillarDelay[i];

                // 1) 地裂先兆平滑裂开 + 尾段冷却淡出（杜绝所有地裂第 0 帧凭空硬弹与硬消失！）
                if (fissures != null && i < fissures.Length && fissures[i] != null)
                {
                    float pre = Mathf.Clamp01((t + 0.13f) / 0.16f);
                    float preEase = 1f - Mathf.Pow(1f - pre, 2.5f);
                    float cool = t > 1.05f ? Mathf.Clamp01(1f - (t - 1.05f) / 0.80f) : 1f;
                    float fVis = preEase * cool * cool;
                    fissures[i].gameObject.SetActive(fVis > 0.004f);
                    if (fVis > 0.004f)
                    {
                        fissures[i].localScale = fissureTargetScale[i] * Mathf.Lerp(0.28f, 1.0f, preEase);
                        var mr = fissureRenderers[i];
                        if (mr != null)
                        {
                            mr.GetPropertyBlock(mpb);
                            mpb.SetFloat(PropAlphaGain, fissureBaseAlpha[i] * fVis);
                            mr.SetPropertyBlock(mpb);
                        }
                    }
                }

                // 2) 崩裂玄武岩石柱逐波破土 + 震颤滞留 + 沉降回缩
                var p = pillars[i];
                if (p == null) continue;
                if (t < 0f)
                {
                    p.gameObject.SetActive(false);
                    continue;
                }
                p.gameObject.SetActive(true);

                float rise = Mathf.Clamp01(t / 0.20f);
                float easeRise = 1f - Mathf.Pow(1f - rise, 3f);
                float sink = t > 1.15f ? Mathf.Clamp01((t - 1.15f) / 0.65f) : 0f;
                float hFactor = easeRise * (1f - sink * sink);

                Vector3 sc = pillarTargetScale[i];
                p.localScale = new Vector3(
                    sc.x * Mathf.Lerp(0.72f, 1f, easeRise) * (1f - sink * 0.24f),
                    Mathf.Max(0.02f, sc.y * hFactor),
                    sc.z * Mathf.Lerp(0.72f, 1f, easeRise) * (1f - sink * 0.24f));
                p.position = pillarTargetPos[i] + Vector3.down * ((1f - hFactor) * sc.y * 0.68f);
            }
        }

        void Update()
        {
            if (!Application.isPlaying || pillars == null) return;
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;

            elapsed += Time.deltaTime;
            EvaluateVisualAt(elapsed);

            for (int i = 0; i < pillars.Length; i++)
            {
                if (pillars[i] == null || pillarErupted[i]) continue;
                if (elapsed - pillarDelay[i] < 0f) continue;

                pillarErupted[i] = true;
                Vector3 wp = pillarTargetPos[i];
                if (i % 2 == 0) Sfx.Hit(0.65f);
                Vfx.HitSpark(wp + Vector3.up * 0.6f, InkGoldUI.GoldBright, 8, 3.6f);

                int n = Physics.OverlapSphereNonAlloc(wp + Vector3.up * 1.1f, 1.85f, HitBuf, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    var col = HitBuf[k];
                    if (col == null) continue;
                    var dm = col.GetComponentInParent<Damageable>();
                    if (dm == null || !dm.IsAlive) continue;
                    if (owner != null && dm.gameObject == owner) continue;
                    if (dm.GetComponent<MythEnemyBase>() != null || dm.GetComponent<TravelEnemyAI>() != null) continue;
                    dm.TakeDamage(new DamageInfo(damage, wp + Vector3.up * 0.8f, Vector3.up * 8f, owner, heavy: true));
                    break;
                }
            }

            if (elapsed >= totalLife)
                Destroy(gameObject);
        }
    }
}
