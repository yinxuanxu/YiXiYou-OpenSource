using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 巨灵神三阶段法相「金轮神环 + 四象悬空金斧阵」实时驱动器（独立单类 MonoScript，0-GC，支持 0.55s 威仪展环起势与四象依次出鞘）：
    /// - 觉醒时暗铜双日轮从脊背缓缓旋开、4 柄真宣花斧依序向外扇形展开（绝无一帧突兀硬弹出！）；
    /// - 三阶段「四象金斧齐射」时，4 柄幻斧依序脱离神环锁定悟空高速俯冲轰炸，随后在金光中重聚！
    /// </summary>
    public sealed class NineHeavenV4CelestialHaloDriver : MonoBehaviour
    {
        static readonly Collider[] HitBuf = new Collider[12];
        static readonly int PropAlphaGain = Shader.PropertyToID("_AlphaGain");

        Transform haloRing;
        MeshRenderer[] haloRenderers;
        float[] haloBaseAlphas;
        Transform[] phantomAxes;
        Vector3[] restLocalOffsets;
        bool[] axeLaunched;
        float[] axeTimer;
        Vector3[] axeStartWS;
        Vector3[] axeVelWS;
        Light haloRimLight;
        float baseLightIntensity = 2.6f;
        MaterialPropertyBlock mpb;

        Transform volleyTarget;
        GameObject ownerGo;
        float volleyDamage = 20f;
        int pendingLaunchIdx = -1;
        float nextLaunchAt;
        float rotPhase;

        public void Initialize(Transform ring, Transform[] axes, Vector3[] offsets)
        {
            haloRing = ring;
            phantomAxes = axes;
            restLocalOffsets = offsets;
            int n = axes != null ? axes.Length : 0;
            axeLaunched = new bool[n];
            axeTimer = new float[n];
            axeStartWS = new Vector3[n];
            axeVelWS = new Vector3[n];

            mpb = new MaterialPropertyBlock();
            if (ring != null)
            {
                haloRenderers = ring.GetComponentsInChildren<MeshRenderer>(true);
                haloBaseAlphas = new float[haloRenderers.Length];
                for (int i = 0; i < haloRenderers.Length; i++)
                {
                    var r = haloRenderers[i];
                    haloBaseAlphas[i] = (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(PropAlphaGain))
                        ? r.sharedMaterial.GetFloat(PropAlphaGain)
                        : -1f;
                }
            }
            haloRimLight = GetComponentInChildren<Light>(true);
            if (haloRimLight != null) baseLightIntensity = haloRimLight.intensity;
            EvaluatePreview(0f);
        }

        /// <summary>供运行期起势与编辑器实机 GIF 录制共用：0..0.55s 日轮舒展 + 四斧依序扇开 + 柔和背光点亮。</summary>
        public void EvaluatePreview(float t)
        {
            t = Mathf.Max(0f, t);
            float ringU = Mathf.Clamp01(t / 0.48f);
            float ringEase = 1f - Mathf.Pow(1f - ringU, 3f);

            if (haloRing != null)
            {
                haloRing.localScale = Vector3.one * Mathf.Lerp(0.16f, 1.0f, ringEase);
                haloRing.localRotation = Quaternion.Euler(0f, 0f, -65f * (1f - ringEase) + t * 38f);
            }
            if (haloRenderers != null && mpb != null)
            {
                for (int i = 0; i < haloRenderers.Length; i++)
                {
                    if (haloBaseAlphas[i] < 0f || haloRenderers[i] == null) continue;
                    haloRenderers[i].GetPropertyBlock(mpb);
                    mpb.SetFloat(PropAlphaGain, haloBaseAlphas[i] * ringEase);
                    haloRenderers[i].SetPropertyBlock(mpb);
                }
            }
            if (haloRimLight != null)
                haloRimLight.intensity = baseLightIntensity * ringEase * (0.92f + 0.08f * Mathf.Sin(t * 7.5f));

            if (phantomAxes == null) return;
            for (int i = 0; i < phantomAxes.Length; i++)
            {
                var ax = phantomAxes[i];
                if (ax == null || (axeLaunched != null && i < axeLaunched.Length && axeLaunched[i])) continue;

                // 内侧两斧先展、外侧两斧后展（阶梯式威仪展开）
                float delay = (i == 1 || i == 2) ? 0.10f : 0.22f;
                float au = Mathf.Clamp01((t - delay) / 0.34f);
                float aEase = 1f - Mathf.Pow(1f - au, 3f);
                float bob = Mathf.Sin(t * 2.8f + i * 1.57f) * 0.11f * aEase;
                Vector3 foldedPos = new Vector3(restLocalOffsets[i].x * 0.25f, restLocalOffsets[i].y * 0.35f - 0.35f, restLocalOffsets[i].z - 0.18f);
                ax.localPosition = Vector3.Lerp(foldedPos, restLocalOffsets[i], aEase) + new Vector3(0f, bob, 0f);
                ax.localScale = Vector3.one * Mathf.Lerp(0.05f, 1.0f, aEase);
                float fanTilt = (i - 1.5f) * 26f * aEase;
                ax.localRotation = Quaternion.Euler(0f, 0f, -fanTilt + Mathf.Sin(t * 2.1f + i) * 4.5f * aEase);
            }
        }

        public void FirePhantomAxeVolley(Transform target, GameObject owner, float damagePerAxe)
        {
            if (phantomAxes == null || phantomAxes.Length == 0) return;
            volleyTarget = target;
            ownerGo = owner;
            volleyDamage = damagePerAxe;
            pendingLaunchIdx = 0;
            nextLaunchAt = Time.time;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;

            float dt = Time.deltaTime;
            rotPhase += dt;
            EvaluatePreview(rotPhase);

            // 依序逐柄发射四象幻斧（每柄间隔 0.24s，类二郎神悬空神剑齐射！）
            if (pendingLaunchIdx >= 0 && phantomAxes != null && Time.time >= nextLaunchAt)
            {
                if (pendingLaunchIdx < phantomAxes.Length)
                {
                    int idx = pendingLaunchIdx;
                    var ax = phantomAxes[idx];
                    if (ax != null)
                    {
                        axeLaunched[idx] = true;
                        axeTimer[idx] = 0f;
                        axeStartWS[idx] = ax.position;
                        Vector3 aim = volleyTarget != null ? (volleyTarget.position + Vector3.up * 1.1f) : (transform.position + transform.forward * 14f);
                        Vector3 d = (aim - ax.position);
                        axeVelWS[idx] = (d.sqrMagnitude > 0.05f ? d.normalized : transform.forward) * 26f;
                        Sfx.Skill();
                        Vfx.HitSpark(ax.position, InkGoldUI.GoldBright, 10, 4.0f);
                    }
                    pendingLaunchIdx++;
                    nextLaunchAt = Time.time + 0.24f;
                }
                else
                {
                    pendingLaunchIdx = -1;
                }
            }

            if (phantomAxes == null) return;
            for (int i = 0; i < phantomAxes.Length; i++)
            {
                var ax = phantomAxes[i];
                if (ax == null || !axeLaunched[i]) continue;

                axeTimer[i] += dt;
                // 前 0.35s 轻度追踪悟空，随后直线高速劈刺！
                if (axeTimer[i] < 0.35f && volleyTarget != null)
                {
                    Vector3 want = (volleyTarget.position + Vector3.up * 1.05f) - ax.position;
                    if (want.sqrMagnitude > 0.2f)
                        axeVelWS[i] = Vector3.Slerp(axeVelWS[i].normalized, want.normalized, dt * 4.5f) * 27f;
                }

                ax.position += axeVelWS[i] * dt;
                ax.rotation = Quaternion.LookRotation(axeVelWS[i].normalized, Vector3.up) * Quaternion.Euler(axeTimer[i] * 920f, 0f, 0f);

                bool exploded = axeTimer[i] >= 1.15f || ax.position.y < (transform.position.y - 3.6f);
                if (!exploded)
                {
                    int n = Physics.OverlapSphereNonAlloc(ax.position, 1.25f, HitBuf, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                    {
                        var col = HitBuf[k];
                        if (col == null) continue;
                        var dm = col.GetComponentInParent<Damageable>();
                        if (dm == null || !dm.IsAlive) continue;
                        if (ownerGo != null && dm.gameObject == ownerGo) continue;
                        if (dm.GetComponent<MythEnemyBase>() != null || dm.GetComponent<TravelEnemyAI>() != null) continue;
                        dm.TakeDamage(new DamageInfo(volleyDamage, ax.position, axeVelWS[i].normalized * 9f, ownerGo, heavy: false));
                        exploded = true;
                        break;
                    }
                }

                if (exploded)
                {
                    Vfx.HitSpark(ax.position, InkGoldUI.GoldBright, 12, 4.6f);
                    NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(ax.position, 1.8f, 0.45f, InkGoldUI.GoldBright);
                    axeLaunched[i] = false;
                    ax.localPosition = restLocalOffsets[i];
                }
            }
        }
    }
}
