using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// Zero-dependency Unity Built-in cinematic post-processing:
    /// Zero-extra-pass Half-Res Depth SSAO + 4-level silky pyramid Bloom (zero ghosting) + Linear-aware HDR ACES Filmic.
    /// Uses DepthTextureMode.Depth (free in Deferred Shading — avoids re-rendering all scene geometry for DepthNormals).
    /// </summary>
    [ExecuteInEditMode]
    [RequireComponent(typeof(Camera))]
    public sealed class UnderworldCinematicFX : MonoBehaviour
    {
        [Range(0.7f, 2.0f)] public float exposure = 1.18f;
        [Range(0.85f, 1.30f)] public float contrast = 1.05f;
        [Range(0f, 1.0f)] public float bloomIntensity = 0.34f;
        [Range(0.3f, 1.5f)] public float bloomThreshold = 0.80f;
        [Range(0f, 0.6f)] public float vignette = 0.22f;
        [Header("Screen-Space Ambient Occlusion")]
        [Range(0f, 1.0f)] public float aoStrength = 0.68f;
        [Range(0.15f, 1.5f)] public float aoRadius = 0.58f;

        Material mat;
        Camera cam;

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            if (cam)
            {
                // Strip DepthNormals if previously set (it forces an extra full-scene geometry pass in Deferred!).
                cam.depthTextureMode &= ~DepthTextureMode.DepthNormals;
                cam.depthTextureMode |= DepthTextureMode.Depth;
            }
            var sh = Resources.Load<Shader>("Shaders/UnderworldCinematicFX")
                  ?? Shader.Find("Hidden/YiXiYou/CinematicGrading");
            if (sh && sh.isSupported)
                mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }

        void OnDisable()
        {
            if (mat) DestroyImmediate(mat);
            mat = null;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!mat)
            {
                Graphics.Blit(src, dst);
                return;
            }
            if (cam)
            {
                if ((cam.depthTextureMode & DepthTextureMode.DepthNormals) != 0)
                    cam.depthTextureMode &= ~DepthTextureMode.DepthNormals;
                if ((cam.depthTextureMode & DepthTextureMode.Depth) == 0)
                    cam.depthTextureMode |= DepthTextureMode.Depth;
            }

            float isLin = QualitySettings.activeColorSpace == ColorSpace.Linear ? 1.0f : 0.0f;
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_BloomIntensity", bloomIntensity);
            mat.SetFloat("_BloomThreshold", bloomThreshold);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_AOStrength", aoStrength);
            mat.SetFloat("_AORadius", aoRadius);
            mat.SetFloat("_IsLinear", isLin);

            // 4-step smooth downsample/upsample pyramid bloom (silky halo, zero square ghosting!)
            var fmt = RenderTextureFormat.DefaultHDR;
            int w1 = Mathf.Max(2, src.width / 2), h1 = Mathf.Max(2, src.height / 2);
            int w2 = Mathf.Max(2, src.width / 4), h2 = Mathf.Max(2, src.height / 4);
            int w3 = Mathf.Max(2, src.width / 8), h3 = Mathf.Max(2, src.height / 8);

            var rt1 = RenderTexture.GetTemporary(w1, h1, 0, fmt);
            var rt2 = RenderTexture.GetTemporary(w2, h2, 0, fmt);
            var rt3 = RenderTexture.GetTemporary(w3, h3, 0, fmt);
            var rtUp = RenderTexture.GetTemporary(w2, h2, 0, fmt);

            Graphics.Blit(src, rt1, mat, 0);          // Pass 0: Threshold prefilter
            mat.SetFloat("_BlurSpread", 1.25f);
            Graphics.Blit(rt1, rt2, mat, 1);         // Pass 1: Downsample blur 1/4
            mat.SetFloat("_BlurSpread", 1.65f);
            Graphics.Blit(rt2, rt3, mat, 1);         // Pass 1: Downsample blur 1/8
            mat.SetFloat("_BlurSpread", 1.35f);
            Graphics.Blit(rt3, rtUp, mat, 1);        // Pass 1: Smooth upsample 1/4

            // Half-res Depth-only SSAO + single smooth blur pass (zero extra geometry pass!)
            RenderTexture rtAoRaw = null, rtAoBlur = null;
            if (aoStrength > 0.001f)
            {
                rtAoRaw = RenderTexture.GetTemporary(w1, h1, 0, RenderTextureFormat.R8);
                rtAoBlur = RenderTexture.GetTemporary(w1, h1, 0, RenderTextureFormat.R8);
                Graphics.Blit(src, rtAoRaw, mat, 2); // Pass 2: Half-res opposing-pair Depth SSAO
                mat.SetFloat("_BlurSpread", 1.0f);
                Graphics.Blit(rtAoRaw, rtAoBlur, mat, 1); // Smooth half-res AO
                mat.SetTexture("_AOTex", rtAoBlur);
            }
            else
            {
                mat.SetTexture("_AOTex", Texture2D.whiteTexture);
            }

            mat.SetTexture("_BloomTex", rtUp);
            Graphics.Blit(src, dst, mat, 3);         // Pass 3: Final composite

            if (rtAoRaw) RenderTexture.ReleaseTemporary(rtAoRaw);
            if (rtAoBlur) RenderTexture.ReleaseTemporary(rtAoBlur);
            RenderTexture.ReleaseTemporary(rt1);
            RenderTexture.ReleaseTemporary(rt2);
            RenderTexture.ReleaseTemporary(rt3);
            RenderTexture.ReleaseTemporary(rtUp);
        }
    }
}
