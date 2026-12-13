using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Realms;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 方案 2 · 真实二级物理弹簧骨飘带/盔缨/凤尾羽系统（NineHeavenV4SpringCloth）：
    /// - 专为巨灵神（赤红长盔缨+双赤金腰带）、巡阶天兵（战盔红缨+腰带）、玄衡（青白仙袂+玉带）、
    ///   云袖（月白青绫双仙帔披帛）、毕方影（三支赤尖长凤尾翎）提供独立 Verlet 弹簧物理丝带网格；
    /// - 实时读取 NineHeavenWindField 全局山风 + 角色转身/挥斧惯性 + 躯干防穿模胶囊推离；
    /// - 采用 UnscaledDeltaTime，即使在对话弹窗 Time.timeScale=0 时仙带仍迎风轻盈起伏；
    /// - 内置程序化唐宋织锦/马尾缨/火羽纹理与 URP 14 材质（零外部依赖、零粉红、零每帧 GC）。
    /// </summary>
    public sealed class NineHeavenV4SpringCloth : MonoBehaviour
    {
        public enum RibbonStyle { BrocadeSash, CelestialSilk, HorsehairPlume, PhoenixFeather }

        [Serializable]
        public struct RibbonSpec
        {
            public string name;
            public string boneName;
            public Vector3 restWorldOffsetFromBone; // 世界米制偏置（自动抵消 FBX 100x 骨缩放）
            public Vector3 launchDirLocal;          // 初始离体方向（防垂入躯干）
            public float lengthMeters;
            public float widthRoot;
            public float widthTip;
            public int segments;
            public float gravityScale;
            public float windScale;
            public float drag;
            public float waveFreq;
            public float waveAmp;
            public float initialSideRollDeg;        // 根部贴背/贴肩初始切面倾角（告别正面纸板宽面直对镜头！）
            public float tipTwistDeg;               // 沿飘带自然丝绸螺旋扭转角（营造柔和唐风披帛立体折光）
            public RibbonStyle style;
            public Color primaryColor;
            public Color accentColor;
        }

        sealed class RibbonRuntime
        {
            public RibbonSpec spec;
            public Transform bone;
            public Vector3 localAnchor;
            public Vector3[] pos;
            public Vector3[] prev;
            public float segLen;
            public float seed;
            public GameObject go;
            public Mesh mesh;
            public Vector3[] verts;
            public Vector3[] norms;
            public Vector4[] tangs;
            public Vector2[] uvs;
            public Color[] colors;
            public int[] tris;
            public bool initialized;
        }

        readonly List<RibbonRuntime> ribbons = new List<RibbonRuntime>();
        Transform bodyBottomBone;
        Transform bodyTopBone;
        Transform headColBone;
        Transform shoulderLBone;
        Transform shoulderRBone;
        float bodyCapsuleRadius = 0.25f;
        float headSphereRadius = 0.16f;
        float shoulderSphereRadius = 0.14f;
        float charHeight = 1.85f;
        float simClock;
        bool configured;

        public int ActiveColliderCount =>
            (bodyBottomBone != null ? 1 : 0) + (headColBone != null ? 1 : 0) +
            (shoulderLBone != null ? 1 : 0) + (shoulderRBone != null ? 1 : 0);

        // 静态缓存的唐宋织锦（含匹配切线法线图）/ 马尾缨 / 凤羽程序化纹理（全场景共享零重复内存）
        static Texture2D texSilk, texSilkNormal, texPlume, texFeather;
        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

        /// <summary>按角色 ID 自动装配对应规格的二级弹簧骨飘带/盔缨/凤羽。</summary>
        public void ConfigureForCharacter(string charId, Transform modelRoot, float heightMeters)
        {
            if (configured || modelRoot == null) return;
            configured = true;
            charHeight = Mathf.Max(heightMeters, 0.8f);
            bool isSlenderRobed = charId == "04_Xuanheng" || charId == "11_Yunxiu";
            // 第 7 项精修：纤细仙袍角色（玄衡/云袖）使用真实修身躯干半径（0.074H），杜绝旧版 0.135H 肥大胶囊把肩带狠狠推向两侧变成硬纸椅背！
            bodyCapsuleRadius = charHeight * (isSlenderRobed ? 0.074f : 0.132f);
            headSphereRadius = charHeight * 0.078f;
            shoulderSphereRadius = charHeight * (isSlenderRobed ? 0.044f : 0.052f);

            bodyBottomBone = FindBone(modelRoot, "Hips") ?? FindBone(modelRoot, "Pelvis") ?? modelRoot;
            bodyTopBone = FindBone(modelRoot, "Spine2") ?? FindBone(modelRoot, "Chest") ?? FindBone(modelRoot, "Neck1") ?? bodyBottomBone;
            headColBone = FindBone(modelRoot, "Head");
            shoulderLBone = FindBone(modelRoot, "LeftArm") ?? FindBone(modelRoot, "LeftShoulder");
            shoulderRBone = FindBone(modelRoot, "RightArm") ?? FindBone(modelRoot, "RightShoulder");

            var specs = BuildSpecsFor(charId, charHeight);
            if (specs == null || specs.Length == 0) return;

            EnsureTextures();
            for (int i = 0; i < specs.Length; i++)
                CreateRibbon(modelRoot, specs[i], i);
        }

        static RibbonSpec[] BuildSpecsFor(string charId, float H)
        {
            switch (charId)
            {
                case "01_Julingshen":
                    return new[]
                    {
                        new RibbonSpec
                        {
                            name = "Plume_Helmet", boneName = "Head",
                            restWorldOffsetFromBone = new Vector3(0f, 0.085f * H, -0.025f * H),
                            launchDirLocal = new Vector3(0f, 0.18f, -1f),
                            lengthMeters = 0.30f * H, widthRoot = 0.046f * H, widthTip = 0.072f * H,
                            segments = 8, gravityScale = 1.18f, windScale = 0.36f, drag = 0.82f,
                            waveFreq = 1.65f, waveAmp = 0.0065f * H,
                            style = RibbonStyle.HorsehairPlume,
                            primaryColor = new Color(0.58f, 0.12f, 0.10f, 1f),
                            accentColor = new Color(0.84f, 0.28f, 0.14f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "Sash_Left", boneName = "Hips",
                            restWorldOffsetFromBone = new Vector3(-0.10f * H, -0.01f * H, -0.02f * H),
                            launchDirLocal = new Vector3(-0.30f, -0.58f, -0.75f),
                            lengthMeters = 0.34f * H, widthRoot = 0.044f * H, widthTip = 0.060f * H,
                            segments = 8, gravityScale = 1.32f, windScale = 0.32f, drag = 0.80f,
                            waveFreq = 1.45f, waveAmp = 0.0055f * H,
                            style = RibbonStyle.BrocadeSash,
                            primaryColor = new Color(0.54f, 0.14f, 0.11f, 1f),
                            accentColor = new Color(0.86f, 0.68f, 0.30f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "Sash_Right", boneName = "Hips",
                            restWorldOffsetFromBone = new Vector3(0.10f * H, -0.01f * H, -0.02f * H),
                            launchDirLocal = new Vector3(0.30f, -0.58f, -0.75f),
                            lengthMeters = 0.33f * H, widthRoot = 0.042f * H, widthTip = 0.058f * H,
                            segments = 8, gravityScale = 1.32f, windScale = 0.34f, drag = 0.80f,
                            waveFreq = 1.52f, waveAmp = 0.0055f * H,
                            style = RibbonStyle.BrocadeSash,
                            primaryColor = new Color(0.54f, 0.14f, 0.11f, 1f),
                            accentColor = new Color(0.86f, 0.68f, 0.30f, 1f)
                        }
                    };

                case "03_CelestialGuard":
                    return new[]
                    {
                        new RibbonSpec
                        {
                            name = "Guard_Plume", boneName = "Head",
                            restWorldOffsetFromBone = new Vector3(0f, 0.09f * H, -0.025f * H),
                            launchDirLocal = new Vector3(0f, 0.15f, -1f),
                            lengthMeters = 0.28f * H, widthRoot = 0.036f * H, widthTip = 0.054f * H,
                            segments = 7, gravityScale = 1.18f, windScale = 0.36f, drag = 0.82f,
                            waveFreq = 1.72f, waveAmp = 0.0062f * H,
                            style = RibbonStyle.HorsehairPlume,
                            primaryColor = new Color(0.62f, 0.14f, 0.11f, 1f),
                            accentColor = new Color(0.86f, 0.30f, 0.16f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "Guard_SashL", boneName = "Hips",
                            restWorldOffsetFromBone = new Vector3(-0.085f * H, -0.01f * H, -0.03f * H),
                            launchDirLocal = new Vector3(-0.26f, -0.62f, -0.74f),
                            lengthMeters = 0.31f * H, widthRoot = 0.038f * H, widthTip = 0.050f * H,
                            segments = 7, gravityScale = 1.30f, windScale = 0.30f, drag = 0.80f,
                            waveFreq = 1.48f, waveAmp = 0.0052f * H,
                            style = RibbonStyle.BrocadeSash,
                            primaryColor = new Color(0.56f, 0.15f, 0.12f, 1f),
                            accentColor = new Color(0.88f, 0.72f, 0.34f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "Guard_SashR", boneName = "Hips",
                            restWorldOffsetFromBone = new Vector3(0.085f * H, -0.01f * H, -0.03f * H),
                            launchDirLocal = new Vector3(0.26f, -0.62f, -0.74f),
                            lengthMeters = 0.31f * H, widthRoot = 0.038f * H, widthTip = 0.050f * H,
                            segments = 7, gravityScale = 1.30f, windScale = 0.32f, drag = 0.80f,
                            waveFreq = 1.54f, waveAmp = 0.0052f * H,
                            style = RibbonStyle.BrocadeSash,
                            primaryColor = new Color(0.56f, 0.15f, 0.12f, 1f),
                            accentColor = new Color(0.88f, 0.72f, 0.34f, 1f)
                        }
                    };

                case "04_Xuanheng":
                    // 第 7 项重构：锚点隐蔽收入后领内侧肩胛缝（严格低于肩顶 0.78H），根部收束成细丝带（0.014H）沿背脊自然舒展垂落，
                    // 辅以 ±46° 贴背切面与 38° 丝绸自然螺旋扭转，彻底消除“肩后竖两块硬纸椅背”违和感！
                    return new[]
                    {
                        new RibbonSpec
                        {
                            name = "Immortal_RibbonL", boneName = "Spine2",
                            restWorldOffsetFromBone = new Vector3(-0.042f * H, 0.030f * H, -0.068f * H),
                            launchDirLocal = new Vector3(-0.14f, -0.84f, -0.52f),
                            lengthMeters = 0.58f * H, widthRoot = 0.014f * H, widthTip = 0.040f * H,
                            segments = 18, gravityScale = 1.32f, windScale = 0.28f, drag = 0.83f,
                            waveFreq = 1.32f, waveAmp = 0.0052f * H,
                            initialSideRollDeg = 46f, tipTwistDeg = 38f,
                            style = RibbonStyle.CelestialSilk,
                            primaryColor = new Color(0.46f, 0.58f, 0.55f, 1f),
                            accentColor = new Color(0.84f, 0.76f, 0.52f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "Immortal_RibbonR", boneName = "Spine2",
                            restWorldOffsetFromBone = new Vector3(0.042f * H, 0.030f * H, -0.068f * H),
                            launchDirLocal = new Vector3(0.14f, -0.84f, -0.52f),
                            lengthMeters = 0.56f * H, widthRoot = 0.014f * H, widthTip = 0.040f * H,
                            segments = 18, gravityScale = 1.32f, windScale = 0.30f, drag = 0.83f,
                            waveFreq = 1.42f, waveAmp = 0.0052f * H,
                            initialSideRollDeg = -46f, tipTwistDeg = -38f,
                            style = RibbonStyle.CelestialSilk,
                            primaryColor = new Color(0.46f, 0.58f, 0.55f, 1f),
                            accentColor = new Color(0.84f, 0.76f, 0.52f, 1f)
                        }
                    };

                case "11_Yunxiu":
                    // 第 7 项重构：敦煌唐风仙帔双披帛 — 隐蔽衔接后领肩胛内侧（低于肩顶），纤细入领、顺背与肘后飘逸舒展、柔和旋垂！
                    return new[]
                    {
                        new RibbonSpec
                        {
                            name = "Pibo_Left", boneName = "Spine2",
                            restWorldOffsetFromBone = new Vector3(-0.038f * H, 0.024f * H, -0.062f * H),
                            launchDirLocal = new Vector3(-0.12f, -0.86f, -0.49f),
                            lengthMeters = 0.64f * H, widthRoot = 0.015f * H, widthTip = 0.044f * H,
                            segments = 18, gravityScale = 1.34f, windScale = 0.26f, drag = 0.84f,
                            waveFreq = 1.26f, waveAmp = 0.0050f * H,
                            initialSideRollDeg = 50f, tipTwistDeg = 44f,
                            style = RibbonStyle.CelestialSilk,
                            primaryColor = new Color(0.79f, 0.84f, 0.81f, 1f),
                            accentColor = new Color(0.58f, 0.74f, 0.70f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "Pibo_Right", boneName = "Spine2",
                            restWorldOffsetFromBone = new Vector3(0.038f * H, 0.024f * H, -0.062f * H),
                            launchDirLocal = new Vector3(0.12f, -0.86f, -0.49f),
                            lengthMeters = 0.62f * H, widthRoot = 0.015f * H, widthTip = 0.044f * H,
                            segments = 18, gravityScale = 1.34f, windScale = 0.28f, drag = 0.84f,
                            waveFreq = 1.36f, waveAmp = 0.0050f * H,
                            initialSideRollDeg = -50f, tipTwistDeg = -44f,
                            style = RibbonStyle.CelestialSilk,
                            primaryColor = new Color(0.79f, 0.84f, 0.81f, 1f),
                            accentColor = new Color(0.58f, 0.74f, 0.70f, 1f)
                        }
                    };

                case "07_Bifang":
                    return new[]
                    {
                        new RibbonSpec
                        {
                            name = "TailPlume_C", boneName = "Tail1",
                            restWorldOffsetFromBone = Vector3.zero,
                            launchDirLocal = new Vector3(0f, 0.12f, -1f),
                            lengthMeters = 0.42f * H, widthRoot = 0.040f * H, widthTip = 0.064f * H,
                            segments = 8, gravityScale = 0.68f, windScale = 0.38f, drag = 0.82f,
                            waveFreq = 1.70f, waveAmp = 0.0068f * H,
                            style = RibbonStyle.PhoenixFeather,
                            primaryColor = new Color(0.24f, 0.32f, 0.38f, 1f),
                            accentColor = new Color(0.76f, 0.24f, 0.12f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "TailPlume_L", boneName = "Tail1",
                            restWorldOffsetFromBone = new Vector3(-0.025f * H, 0f, 0f),
                            launchDirLocal = new Vector3(-0.26f, 0.08f, -0.96f),
                            lengthMeters = 0.36f * H, widthRoot = 0.034f * H, widthTip = 0.054f * H,
                            segments = 8, gravityScale = 0.72f, windScale = 0.36f, drag = 0.82f,
                            waveFreq = 1.76f, waveAmp = 0.0065f * H,
                            style = RibbonStyle.PhoenixFeather,
                            primaryColor = new Color(0.22f, 0.30f, 0.36f, 1f),
                            accentColor = new Color(0.74f, 0.22f, 0.10f, 1f)
                        },
                        new RibbonSpec
                        {
                            name = "TailPlume_R", boneName = "Tail1",
                            restWorldOffsetFromBone = new Vector3(0.025f * H, 0f, 0f),
                            launchDirLocal = new Vector3(0.26f, 0.08f, -0.96f),
                            lengthMeters = 0.36f * H, widthRoot = 0.034f * H, widthTip = 0.054f * H,
                            segments = 8, gravityScale = 0.72f, windScale = 0.38f, drag = 0.82f,
                            waveFreq = 1.80f, waveAmp = 0.0065f * H,
                            style = RibbonStyle.PhoenixFeather,
                            primaryColor = new Color(0.22f, 0.30f, 0.36f, 1f),
                            accentColor = new Color(0.74f, 0.22f, 0.10f, 1f)
                        }
                    };

                default:
                    return null;
            }
        }

        void CreateRibbon(Transform modelRoot, RibbonSpec spec, int idx)
        {
            Transform bone = FindBone(modelRoot, spec.boneName) ?? bodyTopBone ?? modelRoot;
            int n = Mathf.Max(4, spec.segments);

            // 3 列立体微拱横截面（左缘 / 微拱中脊 / 右缘）：真实受光鼓风弧面，彻底告别平直纸片带！
            var rt = new RibbonRuntime
            {
                spec = spec,
                bone = bone,
                localAnchor = bone.InverseTransformPoint(bone.position + transform.TransformDirection(spec.restWorldOffsetFromBone)),
                pos = new Vector3[n],
                prev = new Vector3[n],
                segLen = spec.lengthMeters / (n - 1),
                seed = idx * 1.93f + UnityEngine.Random.Range(0f, 3.14f),
                verts = new Vector3[n * 3],
                norms = new Vector3[n * 3],
                tangs = new Vector4[n * 3],
                uvs = new Vector2[n * 3],
                colors = new Color[n * 3],
                tris = new int[(n - 1) * 12],
            };

            for (int i = 0; i < n; i++)
            {
                float v = (float)i / (n - 1);
                int b = i * 3;
                rt.uvs[b] = new Vector2(0f, v);
                rt.uvs[b + 1] = new Vector2(0.5f, v);
                rt.uvs[b + 2] = new Vector2(1f, v);
                // 顶点色 R/G 置 0，物理运动全部由 Verlet 实时算完，避免与顶点风摆二次叠加失真
                rt.colors[b] = new Color(0f, 0f, 0f, 1f);
                rt.colors[b + 1] = new Color(0f, 0f, 0f, 1f);
                rt.colors[b + 2] = new Color(0f, 0f, 0f, 1f);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int b = i * 3;
                int t = i * 12;
                // 左半幅
                rt.tris[t]     = b;     rt.tris[t + 1]  = b + 3; rt.tris[t + 2]  = b + 1;
                rt.tris[t + 3] = b + 1; rt.tris[t + 4]  = b + 3; rt.tris[t + 5]  = b + 4;
                // 右半幅
                rt.tris[t + 6] = b + 1; rt.tris[t + 7]  = b + 4; rt.tris[t + 8]  = b + 2;
                rt.tris[t + 9] = b + 2; rt.tris[t + 10] = b + 4; rt.tris[t + 11] = b + 5;
            }

            var go = new GameObject($"SpringRibbon_{spec.name}");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var mesh = new Mesh { name = $"RibbonMesh_{spec.name}" };
            mesh.MarkDynamic();
            mf.sharedMesh = mesh;
            mr.sharedMaterial = GetOrCreateRibbonMaterial(spec);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;

            rt.go = go;
            rt.mesh = mesh;
            ribbons.Add(rt);
        }

        void LateUpdate()
        {
            if (ribbons.Count == 0) return;
            // 用 unscaledDeltaTime，保证对话暂停战斗时仙带仍随山风自然翻飞
            float dt = Mathf.Clamp(Application.isPlaying ? Time.unscaledDeltaTime : 0.016f, 0.002f, 0.035f);
            StepSimulation(dt, GetLiveWindVector());
        }

        /// <summary>供编辑器验收截图显式步进物理，拍出真实迎风舒展与挥击甩尾弧线。</summary>
        public void SimulatePreview(int steps, float dt, Vector3 windVec)
        {
            for (int s = 0; s < steps; s++)
                StepSimulation(dt, windVec);
        }

        Vector3 GetLiveWindVector()
        {
            Vector3 raw;
            if (NineHeavenWindField.Instance != null)
                raw = NineHeavenWindField.Instance.GetCurrentWindVector(transform.position);
            else
            {
                // 兜底高山温润微风
                float gust = 0.72f + 0.28f * Mathf.Sin(simClock * 0.55f);
                raw = new Vector3(0.82f, -0.06f, 0.56f).normalized * (1.35f * gust);
            }
            // 硬上限软压缩钳制：无论山风阵风多猛，飘带吃风上限严格锁定在温润丝绸重力垂坠区间，杜绝狂风乱甩抽搐！
            float mag = raw.magnitude;
            if (mag < 1e-4f) return Vector3.zero;
            float clampedMag = Mathf.Min(1.75f, mag / (1f + mag * 0.38f) * 1.15f);
            return (raw / mag) * clampedMag;
        }

        void StepSimulation(float dt, Vector3 worldWind)
        {
            simClock += dt;
            float dtSq = dt * dt;

            Vector3 capA = bodyBottomBone != null ? bodyBottomBone.position : transform.position + Vector3.up * (charHeight * 0.45f);
            Vector3 capB = bodyTopBone != null ? bodyTopBone.position : transform.position + Vector3.up * (charHeight * 0.82f);
            bool hasHeadCol = headColBone != null;
            Vector3 headCenter = hasHeadCol ? (headColBone.position + Vector3.up * (headSphereRadius * 0.35f)) : Vector3.zero;
            bool hasShL = shoulderLBone != null;
            Vector3 shLCenter = hasShL ? shoulderLBone.position : Vector3.zero;
            bool hasShR = shoulderRBone != null;
            Vector3 shRCenter = hasShR ? shoulderRBone.position : Vector3.zero;

            for (int r = 0; r < ribbons.Count; r++)
            {
                var rt = ribbons[r];
                if (rt.bone == null || rt.go == null) continue;

                int n = rt.pos.Length;
                Vector3 anchorWS = rt.bone.TransformPoint(rt.localAnchor);
                Vector3 launchWS = transform.TransformDirection(rt.spec.launchDirLocal).normalized;

                if (!rt.initialized)
                {
                    rt.initialized = true;
                    Vector3 initDir = (launchWS * 0.55f + worldWind.normalized * 0.35f + Vector3.down * 0.45f).normalized;
                    for (int i = 0; i < n; i++)
                    {
                        rt.pos[i] = anchorWS + initDir * (rt.segLen * i);
                        rt.prev[i] = rt.pos[i];
                    }
                }

                // 1. 节点 0 严格铆死到骨骼挂点
                rt.pos[0] = anchorWS;
                rt.prev[0] = anchorWS;

                Vector3 windN = worldWind.sqrMagnitude > 1e-4f ? worldWind.normalized : Vector3.right;
                Vector3 flutterAxis = Vector3.Cross(Vector3.up, windN);
                if (flutterAxis.sqrMagnitude < 1e-4f) flutterAxis = Vector3.forward;
                flutterAxis.Normalize();

                // 2. Verlet 积分（厚重自然重力垂坠 + 钳制山风微拂 + 舒缓低频丝绸行波 + 轻柔首节离体撑力）
                for (int i = 1; i < n; i++)
                {
                    float frac = (float)i / (n - 1);
                    Vector3 cur = rt.pos[i];
                    Vector3 vel = (cur - rt.prev[i]) * rt.spec.drag;
                    // 单步速度软上限防瞬间转身甩飞
                    float maxStep = rt.segLen * 0.55f;
                    if (vel.sqrMagnitude > maxStep * maxStep)
                        vel = vel.normalized * maxStep;
                    rt.prev[i] = cur;

                    Vector3 acc = Vector3.down * (9.8f * rt.spec.gravityScale);
                    acc += worldWind * (rt.spec.windScale * (0.35f + 0.85f * frac));

                    float wave = Mathf.Sin(simClock * rt.spec.waveFreq - i * 0.55f + rt.seed);
                    float wave2 = Mathf.Cos(simClock * (rt.spec.waveFreq * 1.25f) - i * 0.85f + rt.seed);
                    acc += flutterAxis * (wave * rt.spec.waveAmp * 16f * frac);
                    acc += Vector3.up * (wave2 * rt.spec.waveAmp * 6f * frac);

                    if (i <= 2)
                        acc += launchWS * (2.8f * (3 - i));

                    rt.pos[i] = cur + vel + acc * dtSq;
                }

                // 3. 3 轮刚性节距约束 + 躯干防穿模推离
                for (int iter = 0; iter < 3; iter++)
                {
                    rt.pos[0] = anchorWS;
                    for (int i = 1; i < n; i++)
                    {
                        Vector3 diff = rt.pos[i] - rt.pos[i - 1];
                        float dist = diff.magnitude;
                        if (dist > 1e-5f)
                            rt.pos[i] = rt.pos[i - 1] + diff * (rt.segLen / dist);

                        // 防止飘带斜穿胸腹/骨盆 + 头盔/双肩防穿模推离（前 3 节平滑过渡半径，绝不把根部生硬折出 90° 椅背尖角！）
                        Vector3 closest = ClosestPointOnSegment(capA, capB, rt.pos[i]);
                        Vector3 outV = rt.pos[i] - closest;
                        float d2 = outV.sqrMagnitude;
                        float colRamp = i <= 3 ? Mathf.Lerp(0.55f, 1.0f, (i - 1) / 2f) : 1.0f;
                        float minR = bodyCapsuleRadius * colRamp;
                        if (d2 < minR * minR && d2 > 1e-6f)
                            rt.pos[i] = closest + outV.normalized * minR;

                        if (i >= 4)
                        {
                            if (hasHeadCol && rt.spec.boneName != "Head")
                                PushOutOfSphere(ref rt.pos[i], headCenter, headSphereRadius);
                            if (hasShL)
                                PushOutOfSphere(ref rt.pos[i], shLCenter, shoulderSphereRadius);
                            if (hasShR)
                                PushOutOfSphere(ref rt.pos[i], shRCenter, shoulderSphereRadius);
                        }
                    }
                }

                // 4. 更新 3 列立体微拱丝带网格（采用平行输运标架 Parallel Transport Frame + 自然贴背切面与丝绸螺旋扭转！）
                Matrix4x4 w2l = rt.go.transform.worldToLocalMatrix;
                Vector3 prevSide = transform.right;
                for (int i = 0; i < n; i++)
                {
                    float frac = (float)i / (n - 1);
                    Vector3 tangent = (i < n - 1) ? (rt.pos[i + 1] - rt.pos[i]) : (rt.pos[i] - rt.pos[i - 1]);
                    if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.down;
                    tangent.Normalize();

                    Vector3 side;
                    if (i == 0)
                    {
                        side = transform.right - Vector3.Dot(transform.right, tangent) * tangent;
                        if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(tangent, Vector3.forward);
                        side.Normalize();
                        if (Mathf.Abs(rt.spec.initialSideRollDeg) > 0.1f)
                            side = (Quaternion.AngleAxis(rt.spec.initialSideRollDeg, tangent) * side).normalized;
                    }
                    else
                    {
                        // 平行输运：沿切线连续投影，永不发生叉乘符号翻转导致蝴蝶结拧死！
                        side = prevSide - Vector3.Dot(prevSide, tangent) * tangent;
                        if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(tangent, Vector3.up);
                        side.Normalize();
                    }
                    prevSide = side;

                    float helicalTwist = rt.spec.tipTwistDeg * Mathf.SmoothStep(0f, 1f, frac);
                    float waveTwist = Mathf.Sin(simClock * 0.92f + i * 0.28f + rt.seed) * 11.5f * frac;
                    Vector3 renderSide = Quaternion.AngleAxis(helicalTwist + waveTwist, tangent) * side;
                    Vector3 normWS = Vector3.Cross(tangent, renderSide).normalized;

                    // 丝绸自然绽放宽度曲线：根部纤细收入衣领 -> 平滑舒展 -> 末端优雅长剑尖收尾
                    float taper;
                    if (frac < 0.34f)
                        taper = Mathf.Lerp(rt.spec.widthRoot, rt.spec.widthTip * 0.90f, Mathf.SmoothStep(0f, 1f, frac / 0.34f));
                    else if (frac < 0.74f)
                        taper = Mathf.Lerp(rt.spec.widthTip * 0.90f, rt.spec.widthTip, (frac - 0.34f) / 0.40f);
                    else
                        taper = Mathf.Lerp(rt.spec.widthTip, rt.spec.widthTip * 0.10f, Mathf.Pow((frac - 0.74f) / 0.26f, 1.35f));
                    float halfW = taper * 0.5f;
                    float billow = halfW * (0.20f + 0.08f * Mathf.Sin(simClock * 1.25f - i * 0.46f + rt.seed)) * Mathf.Sin(Mathf.Clamp01(frac * 1.15f) * Mathf.PI);

                    Vector3 pL = w2l.MultiplyPoint3x4(rt.pos[i] - renderSide * halfW);
                    Vector3 pC = w2l.MultiplyPoint3x4(rt.pos[i] + normWS * billow);
                    Vector3 pR = w2l.MultiplyPoint3x4(rt.pos[i] + renderSide * halfW);

                    Vector3 nL = w2l.MultiplyVector((normWS - renderSide * 0.22f).normalized).normalized;
                    Vector3 nC = w2l.MultiplyVector(normWS).normalized;
                    Vector3 nR = w2l.MultiplyVector((normWS + renderSide * 0.22f).normalized).normalized;
                    Vector3 tL = w2l.MultiplyVector(renderSide).normalized;
                    Vector4 tang4 = new Vector4(tL.x, tL.y, tL.z, 1f);

                    int b = i * 3;
                    rt.verts[b] = pL;     rt.verts[b + 1] = pC;     rt.verts[b + 2] = pR;
                    rt.norms[b] = nL;     rt.norms[b + 1] = nC;     rt.norms[b + 2] = nR;
                    rt.tangs[b] = tang4;  rt.tangs[b + 1] = tang4;  rt.tangs[b + 2] = tang4;
                }

                rt.mesh.vertices = rt.verts;
                rt.mesh.normals = rt.norms;
                rt.mesh.tangents = rt.tangs;
                if (rt.mesh.triangles == null || rt.mesh.triangles.Length == 0)
                {
                    rt.mesh.uv = rt.uvs;
                    rt.mesh.colors = rt.colors;
                    rt.mesh.triangles = rt.tris;
                }
                rt.mesh.RecalculateBounds();
            }
        }

        static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
            return a + ab * t;
        }

        static void PushOutOfSphere(ref Vector3 p, Vector3 center, float radius)
        {
            Vector3 d = p - center;
            float sq = d.sqrMagnitude;
            if (sq < radius * radius && sq > 1e-6f)
                p = center + d * (radius / Mathf.Sqrt(sq));
        }

        static Material GetOrCreateRibbonMaterial(RibbonSpec spec)
        {
            string key = $"{spec.style}_{ColorUtility.ToHtmlStringRGB(spec.primaryColor)}_{ColorUtility.ToHtmlStringRGB(spec.accentColor)}";
            if (matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Shader sh = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP") ?? Shader.Find("Zaomeng/NineHeaven/CharClothWind_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(sh) { name = $"Mat_{key}" };
            Texture2D tex = spec.style == RibbonStyle.HorsehairPlume ? texPlume
                          : (spec.style == RibbonStyle.PhoenixFeather ? texFeather : texSilk);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.Lerp(Color.white, spec.primaryColor, 0.90f));
            if (mat.HasProperty("_BumpMap") && (spec.style == RibbonStyle.CelestialSilk || spec.style == RibbonStyle.BrocadeSash) && texSilkNormal != null)
            {
                mat.SetTexture("_BumpMap", texSilkNormal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.68f);
            }
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.26f);
            if (mat.HasProperty("_UseMetallicMap")) mat.SetFloat("_UseMetallicMap", 0.0f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", spec.style == RibbonStyle.BrocadeSash ? 0.20f : 0.02f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", spec.style == RibbonStyle.CelestialSilk ? 0.22f : 0.20f);
            if (mat.HasProperty("_ClothSheen")) mat.SetFloat("_ClothSheen", spec.style == RibbonStyle.CelestialSilk ? 0.16f : 0.18f);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", 0.06f);
            if (mat.HasProperty("_SkinSSSStrength")) mat.SetFloat("_SkinSSSStrength", 0.0f);
            if (mat.HasProperty("_DetailNormalStrength")) mat.SetFloat("_DetailNormalStrength", 0.18f);
            if (mat.HasProperty("_ClothWindAmp")) mat.SetFloat("_ClothWindAmp", 0f);
            if (mat.HasProperty("_HairFlutterAmp")) mat.SetFloat("_HairFlutterAmp", 0f);
            if (spec.style == RibbonStyle.PhoenixFeather && mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", new Color(0.10f, 0.03f, 0.01f));
            matCache[key] = mat;
            return mat;
        }

        static void EnsureTextures()
        {
            if (texSilk != null) return;
            texSilk = BuildSilkTexture(out texSilkNormal);
            texPlume = BuildPlumeTexture();
            texFeather = BuildFeatherTexture();
        }

        static Texture2D BuildSilkTexture(out Texture2D normalMap)
        {
            int W = 256, H = 512;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            normalMap = new Texture2D(W, H, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            var hBuf = new float[W * H];

            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (W - 1);
                    float edge = Mathf.Min(u, 1f - u);
                    // 细密斜纹丝绸组织 + 柔和垂坠暗褶（告别纯色平面纸片！）
                    float twill = 0.94f + 0.06f * Mathf.Sin((x + y * 0.7f) * 1.35f) * Mathf.Cos((x - y * 0.5f) * 0.95f);
                    float fold = Mathf.Sin(v * 26f + Mathf.Sin(u * 9.5f) * 1.4f) * 0.5f
                               + Mathf.Cos(v * 11f - u * 6.2f) * 0.5f;
                    // 纤细雅致唐风暗金丝边（告别粗硬画框边缘！）+ 柔和云锦暗纹
                    bool outerGold = edge > 0.032f && edge < 0.056f;
                    bool innerGold = edge > 0.082f && edge < 0.094f;
                    float cloud = 0.09f * Mathf.Sin(u * 14f + Mathf.Sin(v * 24f) * 2.0f) * Mathf.Cos(v * 18f);
                    // 根部自然入领暗影（v=0..0.12），中段柔亮缎面，末端纤柔收尾
                    float rootTuckAo = Mathf.Lerp(0.68f, 1.0f, Mathf.SmoothStep(0f, 0.14f, v));
                    float shadeGrad = rootTuckAo * Mathf.Lerp(0.88f, 1.04f, Mathf.Sin(v * Mathf.PI * 0.85f)) * (0.91f + 0.09f * fold);

                    Color c;
                    if (outerGold || innerGold)
                        c = new Color(0.92f * twill * rootTuckAo, 0.82f * twill * rootTuckAo, 0.56f * twill * rootTuckAo, 1f);
                    else
                        c = new Color((twill + cloud) * shadeGrad, (twill + cloud) * shadeGrad, (twill + cloud * 0.92f) * shadeGrad, 1f);

                    float hVal = fold * 0.62f + (outerGold ? 0.28f : (innerGold ? 0.16f : 0f)) + cloud * 1.8f + (twill - 0.94f) * 1.8f;
                    hBuf[y * W + x] = hVal;

                    // 优雅长剑尖轻罗收尾
                    float edgeFade = edge < 0.028f ? edge / 0.028f : 1f;
                    float alpha = edgeFade;
                    if (v > 0.80f)
                    {
                        float tTip = (v - 0.80f) / 0.20f;
                        float halfAllow = Mathf.Lerp(0.50f, 0.02f, Mathf.Pow(tTip, 1.6f));
                        alpha *= Mathf.Clamp01((halfAllow - Mathf.Abs(u - 0.5f)) * 22f);
                    }
                    c.a = Mathf.Clamp01(alpha);
                    px[y * W + x] = c;
                }
            }

            // 由高度场生成标准切线空间法线贴图（给 CharClothWind_URP _BumpMap 呈现立体缎面折光）
            var npx = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                int ym = Mathf.Max(0, y - 1), yp = Mathf.Min(H - 1, y + 1);
                for (int x = 0; x < W; x++)
                {
                    int xm = Mathf.Max(0, x - 1), xp = Mathf.Min(W - 1, x + 1);
                    float dx = (hBuf[y * W + xp] - hBuf[y * W + xm]) * 1.8f;
                    float dy = (hBuf[yp * W + x] - hBuf[ym * W + x]) * 1.8f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    npx[y * W + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            t.SetPixels(px); t.Apply();
            normalMap.SetPixels(npx); normalMap.Apply();
            return t;
        }

        static Texture2D BuildPlumeTexture()
        {
            int W = 128, H = 256;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (W - 1);
                    float distC = Mathf.Abs(u - 0.5f) * 2f;
                    float strand = 0.72f + 0.28f * Mathf.Sin(u * 95f + Mathf.Sin(v * 11f) * 1.2f);
                    float hairLen = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(u * 41f + 0.7f)) * (1f - distC * 0.35f);
                    float alpha = (1f - Mathf.Clamp01((distC - 0.65f) / 0.35f)) * Mathf.Clamp01((hairLen - v) * 9f);
                    float tipGlow = Mathf.Lerp(0.82f, 1.15f, v);
                    px[y * W + x] = new Color(strand * tipGlow, strand * 0.78f, strand * 0.72f, Mathf.Clamp01(alpha));
                }
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static Texture2D BuildFeatherTexture()
        {
            int W = 128, H = 256;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (W - 1);
                    float d = Mathf.Abs(u - 0.5f) * 2f;
                    float quill = Mathf.Exp(-d * d * 180f);
                    float barb = 0.78f + 0.22f * Mathf.Sin((v * 55f - d * 16f) * Mathf.PI);
                    float profile = Mathf.Sin(Mathf.Pow(v, 0.75f) * Mathf.PI);
                    float notch = 0.85f + 0.15f * Mathf.Sin(v * 38f);
                    float alpha = Mathf.Clamp01((profile * notch - d) * 6f);
                    // 羽根青灰 -> 羽梢沉稳赤纹（与毕方青灰羽衣浑然一体，绝不塑料亮橙）
                    Color rootC = new Color(0.45f * barb, 0.56f * barb, 0.64f * barb, 1f);
                    Color tipC = new Color(0.88f * barb, 0.34f * barb, 0.18f * barb, 1f);
                    Color c = Color.Lerp(rootC, tipC, Mathf.SmoothStep(0.45f, 0.92f, v));
                    c = Color.Lerp(c, new Color(0.95f, 0.88f, 0.72f, 1f), quill * 0.5f);
                    c.a = alpha;
                    px[y * W + x] = c;
                }
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static Transform FindBone(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindBone(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
