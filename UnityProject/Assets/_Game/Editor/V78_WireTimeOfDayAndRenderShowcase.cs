using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V78 Wires NineHeavenTimeOfDayController into Act 2 (T1-T2) & Act 3 (T3-T9), verifies 0 shader errors
    /// on all upgraded sky/cloud/PBR shaders, and renders a 12-shot 4x MSAA 4-period scenic showcase
    /// (Dawn 06:15 | Day 11:30 | Sunset 17:45 | Moonlit Starry Night 22:30 across T1 Wangyun, T5 Frost, T9 Palace)!
    /// </summary>
    public static class V78_WireTimeOfDayAndRenderShowcase
    {
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string OutDir    = @"./_local_artifacts";

        static readonly (string tag, float hour)[] Periods =
        {
            ("Dawn_0615",   6.25f),
            ("Day_1130",    11.50f),
            ("Sunset_1745", 17.75f),
            ("Night_2230",  22.50f),
        };

        public static void WireAndRenderShowcase()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            sb.AppendLine("=== V78 TIME-OF-DAY SYSTEM WIRING & 4-PERIOD SHOWCASE ===");

            // 1. Verify ALL upgraded shaders compile cleanly with 0 errors!
            string[] upgradedShaders =
            {
                "Zaomeng/NineHeaven/PanoramaSky_URP",
                "Zaomeng/NineHeaven/SoftCloudSea_URP",
                "Zaomeng/NineHeaven/VolumetricCloudWisp_URP",
                "Zaomeng/NineHeaven/RealistPBR_URP"
            };
            int shErrs = 0;
            foreach (var sn in upgradedShaders)
            {
                var sh = Shader.Find(sn);
                bool bad = sh == null || ShaderUtil.ShaderHasError(sh);
                if (bad) shErrs++;
                sb.AppendLine($"[SHADER] {sn}: {(bad ? "FAIL" : "OK")}");
                if (bad && sh != null)
                    foreach (var m in ShaderUtil.GetShaderMessages(sh))
                        sb.AppendLine($"    L{m.line}: {m.message}");
            }
            if (shErrs > 0)
            {
                File.WriteAllText(Path.Combine(OutDir, "v78_tod_report.txt"), sb.ToString());
                throw new Exception("V78 shader compilation failed!");
            }

            // 2. Wire Act 2 & render T1 WangyunVista across all 4 periods
            WireAndShootAct2(sb);

            // 3. Wire Act 3 & render T5 FrostPavilion + T9 ImperialPalace across all 4 periods
            WireAndShootAct3(sb);

            NineHeavenTimeOfDayController.ResetGlobalShaderUniforms();
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            AssetDatabase.SaveAssets();

            string rpt = Path.Combine(OutDir, "v78_tod_report.txt");
            File.WriteAllText(rpt, sb.ToString(), Encoding.UTF8);
            Debug.Log("[V78_TOD_DONE]\n" + sb);
        }

        static NineHeavenTimeOfDayController EnsureRig(Scene scene, float startHour, StringBuilder sb)
        {
            var existing = UnityEngine.Object.FindObjectOfType<NineHeavenTimeOfDayController>(true);
            GameObject go;
            NineHeavenTimeOfDayController tod;
            if (existing != null && existing.gameObject.scene == scene)
            {
                go = existing.gameObject;
                tod = existing;
            }
            else
            {
                go = new GameObject("V78_TimeOfDay_Rig");
                SceneManager.MoveGameObjectToScene(go, scene);
                tod = go.AddComponent<NineHeavenTimeOfDayController>();
            }
            tod.timeOfDayHours = startHour;
            tod.enableDayNightFlow = true;
            tod.dayLengthSeconds = 1080f; // 18 real minutes per full 24h cycle at 1x
            tod.timeSpeedMultiplier = 1.0f;
            tod.useCuratedDefault = false;
            tod.showTopShichenBadge = true;
            tod.realmController = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            tod.keyDirectionalLight = (tod.realmController && tod.realmController.keySun)
                ? tod.realmController.keySun
                : UnityEngine.Object.FindObjectsOfType<Light>(true).FirstOrDefault(l => l.type == LightType.Directional && l.gameObject.activeInHierarchy);
            tod.globalVolume = (tod.realmController && tod.realmController.globalVolume)
                ? tod.realmController.globalVolume
                : UnityEngine.Object.FindObjectsOfType<Volume>(true).FirstOrDefault(v => v.isGlobal && v.gameObject.activeInHierarchy);
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(tod);
            sb.AppendLine($"[WIRE] {scene.name}: '{go.name}' startHour={startHour:F2} keyLight={(tod.keyDirectionalLight ? tod.keyDirectionalLight.name : "null")} vol={(tod.globalVolume ? tod.globalVolume.name : "null")}");
            return tod;
        }

        static void WireAndShootAct2(StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            var tod = EnsureRig(scene, 9.5f, sb);

            // Save clean wired Act 2 BEFORE rendering temporary period captures (so disk VolumeProfile stays untouched!)
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct2);

            float savedVolExp = SavePostExposure(tod.globalVolume);
            var temp = new GameObject("V78_TempCam_A2");
            SceneManager.MoveGameObjectToScene(temp, scene);
            var cam = CreateCam(temp.transform, out var rt);
            SimulateParticles(3.0f);

            // T1 WangyunVista looking over pavilion, glowing lantern, cliff pines & cloud sea toward horizon sky!
            Vector3 eye = new Vector3(24.8f, 32.1f, 70.6f);
            Vector3 tgt = new Vector3(36.2f, 32.8f, 84.5f);
            foreach (var (tag, h) in Periods)
            {
                tod.ApplyTimeImmediate(h);
                RenderShot(cam, rt, $"T1_Wangyun_{tag}.png", eye, tgt, sb);
            }

            tod.RestoreCuratedDefault();
            RestorePostExposure(tod.globalVolume, savedVolExp);
            CleanupCam(cam, rt, temp);
            NineHeavenTimeOfDayController.ResetGlobalShaderUniforms();
        }

        static void WireAndShootAct3(StringBuilder sb)
        {
            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var tod = EnsureRig(scene, 9.5f, sb);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct3);

            var ctrl = tod.realmController;
            var anchors = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a && !string.IsNullOrEmpty(a.anchorId)) anchors[a.anchorId] = a;

            float savedVolExp = SavePostExposure(tod.globalVolume);
            var temp = new GameObject("V78_TempCam_A3");
            SceneManager.MoveGameObjectToScene(temp, scene);
            var cam = CreateCam(temp.transform, out var rt);

            void ActivateTier(int idx)
            {
                for (int j = 0; j < ctrl.profiles.Length; j++)
                    if (ctrl.profiles[j]?.tierRoot != null)
                        ctrl.profiles[j].tierRoot.SetActive(j == idx);
                ctrl.ApplyProfileImmediate(idx);
                SimulateParticles(3.0f);
            }

            // 1. T5 Frost Peak Pavilion across 4 periods (moonlit snow + glowing warm pavilion lantern!)
            if (anchors.TryGetValue("T5_A02_ShelterPavilion", out var aT5))
            {
                ActivateTier(2);
                Vector3 eye = aT5.transform.position + new Vector3(-11.8f, 5.2f, -12.8f);
                Vector3 tgt = aT5.transform.position + new Vector3(0.4f, 4.2f, 2.0f);
                foreach (var (tag, h) in Periods)
                {
                    tod.ApplyTimeImmediate(h);
                    RenderShot(cam, rt, $"T5_Frost_{tag}.png", eye, tgt, sb);
                }
            }

            // 2. T9 Imperial Changhe Palace Arena across 4 periods (clear framing free of foreground pillar, showing Moon/Sunset right above twin palaces!)
            if (anchors.TryGetValue("T9_A04_BossArena", out var aT9))
            {
                ActivateTier(6);
                Vector3 eye = aT9.transform.position + new Vector3(-5.8f, 3.8f, -11.5f);
                Vector3 tgt = aT9.transform.position + new Vector3(1.8f, 6.2f, 14.0f);
                foreach (var (tag, h) in Periods)
                {
                    tod.ApplyTimeImmediate(h);
                    RenderShot(cam, rt, $"T9_Palace_{tag}.png", eye, tgt, sb);
                }
            }

            // Restore Act 3 cleanly without saving temporary exposure edits
            tod.RestoreCuratedDefault();
            RestorePostExposure(tod.globalVolume, savedVolExp);
            for (int j = 0; j < ctrl.profiles.Length; j++)
                if (ctrl.profiles[j]?.tierRoot != null)
                    ctrl.profiles[j].tierRoot.SetActive(true);
            ctrl.ApplyProfileImmediate(0);
            CleanupCam(cam, rt, temp);
            NineHeavenTimeOfDayController.ResetGlobalShaderUniforms();
        }

        static float SavePostExposure(Volume v)
        {
            if (v && v.sharedProfile && v.sharedProfile.TryGet<ColorAdjustments>(out var ca))
                return ca.postExposure.value;
            return 0f;
        }

        static void RestorePostExposure(Volume v, float exp)
        {
            if (v && v.sharedProfile && v.sharedProfile.TryGet<ColorAdjustments>(out var ca))
            {
                ca.postExposure.Override(exp);
                EditorUtility.SetDirty(v.sharedProfile);
            }
        }

        static void SimulateParticles(float secs)
        {
            foreach (var ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>(false))
                if (ps && ps.gameObject.activeInHierarchy) ps.Simulate(secs, true, true, false);
        }

        static Camera CreateCam(Transform parent, out RenderTexture rt)
        {
            var go = new GameObject("V78_ShowcaseCam");
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.15f; cam.farClipPlane = 780f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            return cam;
        }

        static void RenderShot(Camera cam, RenderTexture rt, string fn, Vector3 eye, Vector3 tgt, StringBuilder sb)
        {
            cam.transform.position = eye;
            cam.transform.LookAt(tgt);
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            var px = tex.GetPixels32();
            double lum = 0; int mag = 0, hi = 0;
            for (int i = 0; i < px.Length; i++)
            {
                float r = px[i].r / 255f, g = px[i].g / 255f, b = px[i].b / 255f;
                float l = 0.299f * r + 0.587f * g + 0.114f * b;
                lum += l;
                if (l > 0.97f) hi++;
                if (r > 0.88f && b > 0.88f && g < 0.15f) mag++;
            }
            File.WriteAllBytes(Path.Combine(OutDir, fn), tex.EncodeToPNG());
            sb.AppendLine($"  SHOT {fn,-30} avgLum={lum / px.Length:F3} hiClip={100f * hi / px.Length:F2}% magenta={100f * mag / px.Length:F3}%");
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void CleanupCam(Camera cam, RenderTexture rt, GameObject temp)
        {
            if (cam) cam.targetTexture = null;
            if (rt) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            if (temp) UnityEngine.Object.DestroyImmediate(temp);
        }
    }
}
