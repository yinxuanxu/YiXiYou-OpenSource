using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V53 Real-Time URP 14 Planar Reflection Controller for S4 Ghost Gate Rain-Slicked Basalt Floor.
    /// Mirrors the blazing bronze brazier, ajar Ghost Gate mist crack, Boss boots & flaming chains
    /// cleanly onto wet basalt puddles in both live Play Mode and offline Editor verification captures!
    /// </summary>
    [ExecuteAlways]
    public sealed class UnderworldWetFloorPlanarReflection : MonoBehaviour
    {
        public int textureSize = 512;
        public float clipPlaneOffset = 0.04f;
        public LayerMask reflectLayers = ~0;

        static readonly int PropPlanarTex = Shader.PropertyToID("_UW_WetFloorPlanarTex");
        static bool s_insideReflection;

        Camera reflCam;
        RenderTexture reflRT;
        Renderer floorRenderer;

        void OnEnable()
        {
            floorRenderer = GetComponentInChildren<Renderer>();
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            Cleanup();
        }

        void OnDestroy()
        {
            Cleanup();
        }

        void Cleanup()
        {
            if (reflCam != null)
            {
                reflCam.targetTexture = null;
                if (Application.isPlaying) Destroy(reflCam.gameObject);
                else DestroyImmediate(reflCam.gameObject);
                reflCam = null;
            }
            if (reflRT != null)
            {
                reflRT.Release();
                if (Application.isPlaying) Destroy(reflRT);
                else DestroyImmediate(reflRT);
                reflRT = null;
            }
        }

        void EnsureResources()
        {
            int sz = Mathf.Clamp(textureSize, 256, 1024);
            if (reflRT == null || reflRT.width != sz)
            {
                if (reflRT != null)
                {
                    reflRT.Release();
                    if (Application.isPlaying) Destroy(reflRT);
                    else DestroyImmediate(reflRT);
                }
                reflRT = new RenderTexture(sz, sz, 16, RenderTextureFormat.DefaultHDR);
                reflRT.name = "UW_WetFloorPlanarRT";
                reflRT.filterMode = FilterMode.Bilinear;
                reflRT.wrapMode = TextureWrapMode.Clamp;
                reflRT.Create();
            }

            if (reflCam == null)
            {
                var go = new GameObject("UW_WetFloorPlanarCam");
                go.hideFlags = HideFlags.HideAndDontSave;
                reflCam = go.AddComponent<Camera>();
                reflCam.enabled = false;
                reflCam.allowHDR = true;
                reflCam.allowMSAA = false;
                var uacd = reflCam.GetUniversalAdditionalCameraData();
                uacd.renderPostProcessing = false;
                uacd.renderShadows = false;
                uacd.requiresDepthOption = CameraOverrideOption.On;
            }
        }

        void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (s_insideReflection || cam == null || cam == reflCam) return;
            if (cam.cameraType == CameraType.Reflection || cam.cameraType == CameraType.Preview) return;
            if (!Application.isPlaying && cam.cameraType == CameraType.SceneView) return;
            // Only pay reflection cost when player/camera is within S4 Ghost Gate arena (< 42m)!
            if ((cam.transform.position - transform.position).sqrMagnitude > 42f * 42f) return;

            RenderReflection(ctx, cam, useImmediateRender: false);
        }

        /// <summary>
        /// Explicitly renders the planar reflection for an offline Camera.Render() showcase shot.
        /// </summary>
        public void RenderNowForCamera(Camera srcCam)
        {
            if (s_insideReflection || srcCam == null) return;
            RenderReflection(default, srcCam, useImmediateRender: true);
        }

        void RenderReflection(ScriptableRenderContext ctx, Camera srcCam, bool useImmediateRender)
        {
            EnsureResources();
            if (reflCam == null || reflRT == null) return;

            s_insideReflection = true;
            bool wasFloorEnabled = floorRenderer != null && floorRenderer.enabled;
            bool prevInvert = GL.invertCulling;
            try
            {
                if (floorRenderer != null) floorRenderer.enabled = false;

                Vector3 pos = transform.position;
                Vector3 normal = Vector3.up;
                float d = -Vector3.Dot(normal, pos) - clipPlaneOffset;
                Vector4 plane = new Vector4(normal.x, normal.y, normal.z, d);

                Matrix4x4 reflMat = CalcReflectionMatrix(plane);
                reflCam.CopyFrom(srcCam);
                reflCam.enabled = false;
                reflCam.cullingMask = reflectLayers & ~(1 << LayerMask.NameToLayer("UI"));
                reflCam.targetTexture = reflRT;
                reflCam.clearFlags = CameraClearFlags.SolidColor;
                reflCam.backgroundColor = new Color(0.012f, 0.020f, 0.022f, 1f);
                reflCam.worldToCameraMatrix = srcCam.worldToCameraMatrix * reflMat;

                Vector4 clipPlaneCam = CameraSpacePlane(reflCam, pos, normal, 1.0f);
                reflCam.projectionMatrix = srcCam.CalculateObliqueMatrix(clipPlaneCam);

                var uacd = reflCam.GetUniversalAdditionalCameraData();
                uacd.renderPostProcessing = false;
                uacd.renderShadows = false;
                uacd.requiresDepthOption = CameraOverrideOption.On;

                GL.invertCulling = true;
                if (useImmediateRender)
                    reflCam.Render();
                else
                    UniversalRenderPipeline.RenderSingleCamera(ctx, reflCam);

                Shader.SetGlobalTexture(PropPlanarTex, reflRT);
            }
            catch (Exception)
            {
                // Keep gameplay rock-solid even if a transient camera state occurs
            }
            finally
            {
                GL.invertCulling = prevInvert;
                if (floorRenderer != null) floorRenderer.enabled = wasFloorEnabled;
                s_insideReflection = false;
            }
        }

        static Matrix4x4 CalcReflectionMatrix(Vector4 p)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x;
            m.m01 = -2f * p.x * p.y;
            m.m02 = -2f * p.x * p.z;
            m.m03 = -2f * p.w * p.x;

            m.m10 = -2f * p.y * p.x;
            m.m11 = 1f - 2f * p.y * p.y;
            m.m12 = -2f * p.y * p.z;
            m.m13 = -2f * p.w * p.y;

            m.m20 = -2f * p.z * p.x;
            m.m21 = -2f * p.z * p.y;
            m.m22 = 1f - 2f * p.z * p.z;
            m.m23 = -2f * p.w * p.z;
            return m;
        }

        Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offsetPos = pos + normal * clipPlaneOffset;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cpos = m.MultiplyPoint(offsetPos);
            Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }
    }
}
