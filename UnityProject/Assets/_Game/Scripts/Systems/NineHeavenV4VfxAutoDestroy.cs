using UnityEngine;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 特效平滑生命周期与淡入淡出/破土/动态火光驱动器（严格单类 MonoScript，0-GC MPB 淡入淡出，杜绝一帧硬切突兀感）。
    /// </summary>
    public sealed class NineHeavenV4VfxAutoDestroy : MonoBehaviour
    {
        public float life = 4f;
        public float fadeInSec = 0f;
        public float fadeOutSec = 0f;
        public bool riseFromGround = false;
        public float riseDepth = 0.85f;
        public bool scalePopIn = false;
        public float lightPeakIntensity = 0f;
        public float lightFlashDecaySec = 0.45f;

        static readonly int PropAlphaGain = Shader.PropertyToID("_AlphaGain");

        MeshRenderer[] cachedRenderers;
        float[] baseAlphaGains;
        Transform[] risingCraterRocks;
        Vector3[] rockRestLocalPos;
        Vector3[] rockRestLocalScale;
        Light[] childLights;
        Vector3 rootRestLocalPos;
        Vector3 rootRestLocalScale = Vector3.one;
        MaterialPropertyBlock mpb;
        bool initialized;
        float elapsed;

        void EnsureInit()
        {
            if (initialized) return;
            initialized = true;
            rootRestLocalPos = transform.localPosition;
            rootRestLocalScale = transform.localScale;
            mpb = new MaterialPropertyBlock();

            cachedRenderers = GetComponentsInChildren<MeshRenderer>(true);
            baseAlphaGains = new float[cachedRenderers.Length];
            int rockCount = 0;
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                var r = cachedRenderers[i];
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(PropAlphaGain))
                    baseAlphaGains[i] = r.sharedMaterial.GetFloat(PropAlphaGain);
                else
                    baseAlphaGains[i] = -1f;

                if (r != null && r.name.StartsWith("CraterFang_"))
                    rockCount++;
            }

            if (rockCount > 0)
            {
                risingCraterRocks = new Transform[rockCount];
                rockRestLocalPos = new Vector3[rockCount];
                rockRestLocalScale = new Vector3[rockCount];
                int idx = 0;
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    var r = cachedRenderers[i];
                    if (r != null && r.name.StartsWith("CraterFang_"))
                    {
                        risingCraterRocks[idx] = r.transform;
                        rockRestLocalPos[idx] = r.transform.localPosition;
                        rockRestLocalScale[idx] = r.transform.localScale;
                        idx++;
                    }
                }
            }

            childLights = GetComponentsInChildren<Light>(true);
        }

        void Start()
        {
            EnsureInit();
            if (fadeInSec > 0.001f || fadeOutSec > 0.001f || riseFromGround || lightPeakIntensity > 0.001f)
                EvaluateLifecycle(0f);
            if (Application.isPlaying)
                Destroy(gameObject, life);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (fadeInSec <= 0.001f && fadeOutSec <= 0.001f && !riseFromGround && lightPeakIntensity <= 0.001f) return;
            if (Time.timeScale <= 0.001f) return;

            elapsed += Time.deltaTime;
            EvaluateLifecycle(elapsed);
        }

        /// <summary>供运行期与编辑器实机 GIF 帧录制共用的确定性平滑淡入/破土/火光衰减求值器。</summary>
        public void EvaluateLifecycle(float t)
        {
            EnsureInit();
            t = Mathf.Max(0f, t);

            float inK = fadeInSec > 0.001f ? Mathf.Clamp01(t / fadeInSec) : 1f;
            float inEase = 1f - Mathf.Pow(1f - inK, 3f);

            float outK = 1f;
            if (fadeOutSec > 0.001f && life > fadeOutSec)
            {
                float rem = life - t;
                outK = Mathf.Clamp01(rem / fadeOutSec);
                outK = outK * outK * (3f - 2f * outK);
            }
            float vis = inEase * outK;

            if (cachedRenderers != null)
            {
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    if (baseAlphaGains[i] < 0f || cachedRenderers[i] == null) continue;
                    cachedRenderers[i].GetPropertyBlock(mpb);
                    mpb.SetFloat(PropAlphaGain, baseAlphaGains[i] * vis);
                    cachedRenderers[i].SetPropertyBlock(mpb);
                }
            }

            if (risingCraterRocks != null && risingCraterRocks.Length > 0)
            {
                float sinkK = (fadeOutSec > 0.001f && life > fadeOutSec)
                    ? Mathf.Clamp01((life - t) / fadeOutSec)
                    : 1f;
                float rockH = inEase * (sinkK * sinkK);
                for (int i = 0; i < risingCraterRocks.Length; i++)
                {
                    var rt = risingCraterRocks[i];
                    if (rt == null) continue;
                    Vector3 restSc = rockRestLocalScale[i];
                    Vector3 restPos = rockRestLocalPos[i];
                    rt.localScale = new Vector3(restSc.x * (0.72f + 0.28f * rockH), Mathf.Max(0.02f, restSc.y * rockH), restSc.z * (0.72f + 0.28f * rockH));
                    rt.localPosition = restPos + Vector3.down * ((1f - rockH) * restSc.y * 0.55f);
                }
            }
            else if (riseFromGround)
            {
                float lift = inEase * (0.35f + 0.65f * outK);
                transform.localPosition = rootRestLocalPos + Vector3.down * ((1f - lift) * riseDepth);
                if (scalePopIn)
                {
                    float sXZ = Mathf.Lerp(0.84f, 1f, inEase) * Mathf.Lerp(0.92f, 1f, outK);
                    float sY = Mathf.Lerp(0.18f, 1f, inEase) * Mathf.Lerp(0.75f, 1f, outK);
                    transform.localScale = new Vector3(rootRestLocalScale.x * sXZ, rootRestLocalScale.y * sY, rootRestLocalScale.z * sXZ);
                }
            }

            if (childLights != null && childLights.Length > 0 && lightPeakIntensity > 0.001f)
            {
                float decay = lightFlashDecaySec > 0.01f ? Mathf.Exp(-t / lightFlashDecaySec) : 1f;
                float pulse = 0.88f + 0.12f * Mathf.Sin(t * 28f);
                float inten = lightPeakIntensity * inEase * outK * (0.18f + 0.82f * decay) * pulse;
                for (int i = 0; i < childLights.Length; i++)
                    if (childLights[i] != null) childLights[i].intensity = inten;
            }
        }
    }
}
