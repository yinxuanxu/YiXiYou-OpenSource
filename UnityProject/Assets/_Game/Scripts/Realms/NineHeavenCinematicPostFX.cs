using UnityEngine;

namespace Zaomeng.Realms
{
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class NineHeavenCinematicPostFX : MonoBehaviour
    {
        public Shader postShader;

        [Header("HDR Bloom")]
        [Range(0.5f, 2.5f)] public float bloomThreshold = 0.92f;
        [Range(0.0f, 1.2f)] public float bloomIntensity = 0.34f;

        [Header("Aerial Perspective Depth Mist")]
        public Color aerialColor = new Color(0.68f, 0.76f, 0.84f, 1f);
        public Color aerialWarmColor = new Color(0.86f, 0.84f, 0.80f, 1f);
        public float aerialStart = 38f;
        public float aerialRange = 360f;
        [Range(0f, 0.88f)] public float aerialMax = 0.62f;

        [Header("World-Space Exponential Valley Height Fog (V5)")]
        public bool heightFogEnabled = false;
        public bool heightFogFollowCamera = false;
        public float heightFogCameraOffset = -10f;
        public Color heightFogColor = new Color(0.84f, 0.89f, 0.94f, 1f);
        public float heightFogBase = 6f;
        [Range(0.005f, 0.15f)] public float heightFogFalloff = 0.042f;
        [Range(0.0f, 0.04f)] public float heightFogDensity = 0.0095f;
        [Range(0.0f, 0.95f)] public float heightFogMax = 0.78f;

        [Header("Screen-Space Contact Shadows (SSAO)")]
        public bool ssaoEnabled = true;
        [Range(0.0f, 1.0f)] public float ssaoIntensity = 0.62f;
        [Range(0.3f, 3.5f)] public float ssaoRadius = 1.35f;
        [Range(0.02f, 0.30f)] public float ssaoBias = 0.08f;
        [Range(1.0f, 4.5f)] public float ssaoPower = 2.4f;

        [Header("ACES Filmic Grading")]
        [Range(0.6f, 1.8f)] public float postExposure = 1.08f;
        [Range(0.85f, 1.25f)] public float contrast = 1.05f;
        [Range(0.75f, 1.30f)] public float saturation = 1.08f;
        [Range(0.0f, 0.35f)] public float vignette = 0.14f;

        Material mat;
        Camera cam;

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            if (cam)
            {
                cam.allowHDR = true;
                cam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals;
            }
        }

        void OnDisable()
        {
            if (mat)
            {
                DestroyImmediate(mat);
                mat = null;
            }
        }

        void EnsureMaterial()
        {
            if (!postShader) postShader = Shader.Find("Hidden/Zaomeng/NineHeaven/CinematicPostFX");
            if (!mat && postShader && postShader.isSupported)
            {
                mat = new Material(postShader) { hideFlags = HideFlags.HideAndDontSave };
            }
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            EnsureMaterial();
            if (!mat)
            {
                Graphics.Blit(src, dst);
                return;
            }

            int bw = Mathf.Max(2, src.width / 4);
            int bh = Mathf.Max(2, src.height / 4);
            var format = RenderTextureFormat.DefaultHDR;
            var rtA = RenderTexture.GetTemporary(bw, bh, 0, format);
            var rtB = RenderTexture.GetTemporary(bw, bh, 0, format);
            var rtC = RenderTexture.GetTemporary(Mathf.Max(2, bw / 2), Mathf.Max(2, bh / 2), 0, format);
            var rtD = RenderTexture.GetTemporary(Mathf.Max(2, bw / 2), Mathf.Max(2, bh / 2), 0, format);
            rtA.filterMode = FilterMode.Bilinear;
            rtB.filterMode = FilterMode.Bilinear;
            rtC.filterMode = FilterMode.Bilinear;
            rtD.filterMode = FilterMode.Bilinear;

            // Pass 0: Prefilter HDR brights
            mat.SetFloat("_BloomThreshold", bloomThreshold);
            Graphics.Blit(src, rtA, mat, 0);

            // Pass 1: 1/4-res blur H+V
            mat.SetVector("_BlurDir", new Vector2(1.2f, 0f));
            Graphics.Blit(rtA, rtB, mat, 1);
            mat.SetVector("_BlurDir", new Vector2(0f, 1.2f));
            Graphics.Blit(rtB, rtA, mat, 1);

            // Wide 1/8-res blur H+V for silky halo
            Graphics.Blit(rtA, rtC);
            mat.SetVector("_BlurDir", new Vector2(1.8f, 0f));
            Graphics.Blit(rtC, rtD, mat, 1);
            mat.SetVector("_BlurDir", new Vector2(0f, 1.8f));
            Graphics.Blit(rtD, rtC, mat, 1);

            // Pass 3 & 4: Half-Res DepthNormals SSAO + Edge-Preserving Bilateral Blur
            RenderTexture aoA = null;
            RenderTexture aoB = null;
            if (ssaoEnabled && ssaoIntensity > 0.001f && cam != null)
            {
                int aw = Mathf.Max(2, src.width / 2);
                int ah = Mathf.Max(2, src.height / 2);
                aoA = RenderTexture.GetTemporary(aw, ah, 0, RenderTextureFormat.RGFloat);
                aoB = RenderTexture.GetTemporary(aw, ah, 0, RenderTextureFormat.RGFloat);
                aoA.filterMode = FilterMode.Bilinear;
                aoB.filterMode = FilterMode.Bilinear;

                Matrix4x4 proj = GL.GetGPUProjectionMatrix(cam.projectionMatrix, false);
                mat.SetMatrix("_InvProjMatrix", proj.inverse);
                mat.SetFloat("_SSAORadius", ssaoRadius);
                mat.SetFloat("_SSAOBias", ssaoBias);
                mat.SetFloat("_SSAOPower", ssaoPower);
                Graphics.Blit(src, aoA, mat, 3);

                mat.SetVector("_BlurDir", new Vector2(1.0f, 0f));
                Graphics.Blit(aoA, aoB, mat, 4);
                mat.SetVector("_BlurDir", new Vector2(0f, 1.0f));
                Graphics.Blit(aoB, aoA, mat, 4);

                mat.SetTexture("_SSAOTex", aoA);
                mat.SetFloat("_SSAOIntensity", ssaoIntensity);
            }
            else
            {
                mat.SetTexture("_SSAOTex", Texture2D.whiteTexture);
                mat.SetFloat("_SSAOIntensity", 0f);
            }

            // Pass 2: Composite SSAO + world-space valley height mist + aerial mist + bloom + ACES filmic + grading
            if (cam != null)
            {
                float halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float halfW = halfH * cam.aspect;
                mat.SetVector("_CamWorldPos", cam.transform.position);
                mat.SetVector("_CamForward", cam.transform.forward);
                mat.SetVector("_CamRightScaled", cam.transform.right * halfW);
                mat.SetVector("_CamUpScaled", cam.transform.up * halfH);
            }
            mat.SetFloat("_HeightFogEnabled", heightFogEnabled ? 1f : 0f);
            mat.SetColor("_HeightFogColor", heightFogColor.linear);
            float effectiveFogBase = (heightFogFollowCamera && cam != null) ? (cam.transform.position.y + heightFogCameraOffset) : heightFogBase;
            mat.SetFloat("_HeightFogBase", effectiveFogBase);
            mat.SetFloat("_HeightFogFalloff", heightFogFalloff);
            mat.SetFloat("_HeightFogDensity", heightFogDensity);
            mat.SetFloat("_HeightFogMax", heightFogMax);

            mat.SetTexture("_BloomTex", rtC);
            mat.SetColor("_AerialColor", aerialColor.linear);
            mat.SetColor("_AerialWarmColor", aerialWarmColor.linear);
            mat.SetFloat("_AerialStart", aerialStart);
            mat.SetFloat("_AerialRange", aerialRange);
            mat.SetFloat("_AerialMax", aerialMax);
            mat.SetFloat("_BloomIntensity", bloomIntensity);
            mat.SetFloat("_PostExposure", postExposure);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Vignette", vignette);
            Graphics.Blit(src, dst, mat, 2);

            if (aoA) RenderTexture.ReleaseTemporary(aoA);
            if (aoB) RenderTexture.ReleaseTemporary(aoB);
            RenderTexture.ReleaseTemporary(rtA);
            RenderTexture.ReleaseTemporary(rtB);
            RenderTexture.ReleaseTemporary(rtC);
            RenderTexture.ReleaseTemporary(rtD);
        }
    }
}
