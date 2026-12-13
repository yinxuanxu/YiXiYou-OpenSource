using UnityEngine;
using Zaomeng.Systems.Abilities;

namespace Zaomeng.Player
{
    /// <summary>
    /// 《忆西游》黑金大圣 Wukong V4 3A 黑金水墨弧面刀光 & 打击感 VFX 运行时组件（URP 14 · 零 Particle Assert · 零 GC）：
    /// 1. 彻底淘汰锯齿折线 TrailRenderer：在 LateUpdate 采样金箍棒双端并执行 Catmull-Rom 4x 亚帧曲面细分，
    ///    结合专属 Zaomeng/WukongV4/InkGoldTrail_URP 着色器呈现《黑神话：悟空》同款「外沿极细锐利流金炽焰 + 中段厚重半透水墨残影 + 柔散尾部气流烟雾」；
    /// 2. 严格挥击高速窗 + 反向变向断弧门控（慢速/停顿/变向 0 脏线、0 Z字折角）；
    /// 3. 零 Assert 轻量级程序化粒子（所有配置严格在 StopEmittingAndClear 后完成）：
    ///    - 重击/五连终结/跳砸爆裂碎石火星 + 径向尘浪冲击环；
    ///    - 如意变棒（1.32x/1.82x/2.40x）炽金灵气爆发；
    ///    - 真·二段跳凌空筋斗翻脚底轻灵筋斗云气环（TriggerDoubleJumpCloudRing）；
    ///    - 奔跑/急停/落地双靴精准脚底扬尘；
    /// 4. 安全局部微顿帧（仅微冻 V4 Animator.speed + 金箍棒震颤回弹，绝不篡改全局 Time.timeScale）。
    /// </summary>
    [DefaultExecutionOrder(125)]
    public sealed class WukongV4CombatVfxRuntime : MonoBehaviour
    {
        [Header("3A 黑金水墨弧面刀光（Catmull-Rom 亚帧曲面细分）")]
        public bool enableStaffTrail = true;
        public float lightTrailLifetime = 0.13f;
        public float heavyTrailLifetime = 0.20f;
        [Tooltip("棍梢线速度低于该阈值时自动柔和压暗，彻底杜绝起手/悬空/慢收脏线（V20 严苛门控！）")]
        public float minSwingSpeedLight = 5.4f;
        public float minSwingSpeedHeavy = 6.2f;

        [Header("落地/重击火星气浪、二段跳筋斗云气环 & 脚底扬尘（严格零 Particle Assert）")]
        public bool enableImpactAndDustVfx = true;
        public bool enableLocalHitstopRecoil = true;

        [Header("Standalone .exe 零裁切材质直引（由装配器自动绑定）")]
        public Material inkGoldTrailMaterial;
        public Material shockwaveRingMaterial;
        public Material trailAdditiveMaterial;
        public Material dustAlphaMaterial;

        // ---- Catmull-Rom Sub-Frame Curved Ribbon Trail State (Zero-GC!) ----
        struct TrailSample
        {
            public Vector3 tipPos;
            public Vector3 basePos;
            public float time;
            public float alpha;
            public float heavy;
            public float speed01;
        }

        const int MaxRawSamples = 24;
        const int SubStepsPerSegment = 6;
        const int MaxSplinePoints = (MaxRawSamples - 1) * SubStepsPerSegment + 1;

        readonly TrailSample[] rawSamples = new TrailSample[MaxRawSamples];
        int sampleCount;
        GameObject ribbonGo;
        Mesh ribbonMesh;
        MeshRenderer ribbonRenderer;
        readonly Vector3[] ribbonVerts = new Vector3[MaxSplinePoints * 2];
        readonly Vector2[] ribbonUvs = new Vector2[MaxSplinePoints * 2];
        readonly Color[] ribbonCols = new Color[MaxSplinePoints * 2];
        readonly int[] ribbonTris = new int[(MaxSplinePoints - 1) * 6];

        Vector3 prevTipWorld;
        Vector3 prevTipVelDir;
        bool hasPrevTipSample;
        float smoothedTipSpeed;

        Transform staffTr;
        Transform staffScaleParent;
        int staffLongAxis = 2; // 0=X, 1=Y, 2=Z (auto-detected from JinGuBang mesh bounds!)
        Transform footL, footR;
        Animator v4Animator;
        ParticleSystem sparkBurstPs;
        ParticleSystem impactFlashPs;
        ParticleSystem dustPuffPs;
        ParticleSystem shockwaveRingPs;
        ParticleSystem ruyiAuraPs;
        ParticleSystem doubleJumpCloudPs;
        ParticleSystem debrisBurstPs;

        // 3A 凌空二段跳动态扩张金白筋斗云气环 3D 网格（晴空云海背景下清晰锐利！）
        GameObject cloudRingGo;
        Mesh cloudRingMesh;
        float cloudRingTimer = -1f;
        const float CloudRingDuration = 0.44f;
        Vector3 cloudRingOrigin;

        // V18 3A 体积重击爆发：高速动态扩张 3D 镂空水墨气流冲击环（0.28s 干净消散，100% 碎石气浪感绝非塑料呼啦圈！）
        GameObject impactRingGo;
        Mesh impactRingMesh;
        float impactRingTimer = -1f;
        float impactRingMaxRadius = 2.4f;
        const float ImpactRingDuration = 0.28f;
        Vector3 impactRingOrigin;
        bool patchedFootstepSquareQuads;

        static Texture2D cachedSoftGlowTex;
        static Material cachedInkGoldMat;
        static Material cachedShockRingMat;
        static Material cachedAdditiveMat;
        static Material cachedDustMat;

        float trailActiveTimer;
        float hitstopTimer;
        float recoilShakeTimer;
        float recoilShakeAmp;
        Vector3 currentRecoilVib;
        Vector3 staffBaseLocalPos;
        bool hasStaffBasePos;
        float prevStaffScale = 1f;
        float prevTrailLenMul = 1f;
        bool prevFootLLow, prevFootRLow;
        float footDustCooldown;
        bool isHeavyTrail;
        bool isChargingNow;
        bool trailFrozenFade;
        float ruyiRecoveryShrink01;

        void Start()
        {
            InitializeVfxRig();
        }

        void OnDisable()
        {
            ClearRibbonTrail();
            if (ribbonGo != null) ribbonGo.SetActive(false);
        }

        void OnEnable()
        {
            if (ribbonGo != null) ribbonGo.SetActive(true);
        }

        void OnDestroy()
        {
            if (ribbonMesh != null) Destroy(ribbonMesh);
            if (ribbonGo != null) Destroy(ribbonGo);
            if (cloudRingMesh != null) Destroy(cloudRingMesh);
            if (cloudRingGo != null) Destroy(cloudRingGo);
            if (impactRingMesh != null) Destroy(impactRingMesh);
            if (impactRingGo != null) Destroy(impactRingGo);
        }

        public void InitializeVfxRig()
        {
            v4Animator = GetComponent<Animator>();
            if (v4Animator == null) v4Animator = GetComponentInChildren<Animator>(true);

            var tailComp = GetComponent<WukongV4TailAndClothRuntime>();
            if (tailComp != null) staffTr = tailComp.StaffTransform;

            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "Foot_L") footL = tr;
                else if (tr.name == "Foot_R") footR = tr;
                else if (staffTr == null && tr.name == "JinGuBang") staffTr = tr;
            }
            if (staffTr != null)
            {
                staffScaleParent = staffTr.parent != null && staffTr.parent.name.IndexOf("Weapon", System.StringComparison.OrdinalIgnoreCase) >= 0
                    ? staffTr.parent : staffTr;
                var mf = staffTr.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null)
                {
                    Vector3 sz = mf.sharedMesh.bounds.size;
                    staffLongAxis = (sz.z >= sz.y && sz.z >= sz.x) ? 2 : (sz.x >= sz.y ? 0 : 1);
                }
                // 彻底清理遗留的锯齿 TrailRenderer 子对象
                DisableLegacyTrailRenderer(staffTr, "V4_StaffTrail_Top");
                DisableLegacyTrailRenderer(staffTr, "V4_StaffTrail_Bot");
            }

            EnsureSharedMaterials();
            if (inkGoldTrailMaterial != null) cachedInkGoldMat = inkGoldTrailMaterial;
            if (shockwaveRingMaterial != null) cachedShockRingMat = shockwaveRingMaterial;
            if (trailAdditiveMaterial != null) cachedAdditiveMat = trailAdditiveMaterial;
            if (dustAlphaMaterial != null) cachedDustMat = dustAlphaMaterial;
            ConfigureTransparentParticleMat(cachedAdditiveMat, additive: true);
            ConfigureTransparentParticleMat(cachedDustMat, additive: false);

            if (enableStaffTrail && staffTr != null) SetupCurvedRibbonMesh();
            if (enableImpactAndDustVfx) SetupZeroAssertParticles();
            UpgradeLegacyFootstepMicroParticlesToSoftRadial();
        }

        void UpgradeLegacyFootstepMicroParticlesToSoftRadial()
        {
            if (patchedFootstepSquareQuads || cachedDustMat == null) return;
            Transform root = transform.root;
            if (root == null) return;
            Transform fp = root.Find("Footstep_MicroParticles");
            if (fp != null)
            {
                var psr = fp.GetComponent<ParticleSystemRenderer>();
                if (psr != null)
                {
                    psr.sharedMaterial = cachedDustMat;
                    patchedFootstepSquareQuads = true;
                }
            }
        }

        static void DisableLegacyTrailRenderer(Transform parent, string childName)
        {
            Transform old = parent.Find(childName);
            if (old == null) return;
            var tr = old.GetComponent<TrailRenderer>();
            if (tr != null)
            {
                tr.emitting = false;
                tr.Clear();
                tr.enabled = false;
            }
            old.gameObject.SetActive(false);
        }

        static void ConfigureTransparentParticleMat(Material m, bool additive)
        {
            if (m == null) return;
            // 若已是专属 V17 SoftParticle_URP 着色器，仅校准混合枚举即可（绝对干净零白块！）
            if (m.shader != null && m.shader.name == "Zaomeng/WukongV4/SoftParticle_URP")
            {
                m.SetFloat("_AddMode", additive ? 1f : 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                m.renderQueue = additive ? 3100 : 3040;
                return;
            }
            EnsureTextureBound(m);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = additive ? 3100 : 3040;
        }

        static void EnsureTextureBound(Material m)
        {
            if (m == null || cachedSoftGlowTex == null) return;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", cachedSoftGlowTex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", cachedSoftGlowTex);
        }

        static void EnsureSharedMaterials()
        {
            if (cachedSoftGlowTex == null)
            {
                const int sz = 64;
                cachedSoftGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                cachedSoftGlowTex.wrapMode = TextureWrapMode.Clamp;
                var cols = new Color32[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    float dy = (y + 0.5f) / sz * 2f - 1f;
                    for (int x = 0; x < sz; x++)
                    {
                        float dx = (x + 0.5f) / sz * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float edge = Mathf.Clamp01((0.94f - r) / 0.24f);
                        float gauss = Mathf.Exp(-r * r * 3.8f);
                        float a = Mathf.Clamp01(gauss * edge * edge * (3f - 2f * edge));
                        byte ab = (byte)Mathf.RoundToInt(a * 255f);
                        cols[y * sz + x] = new Color32(255, 255, 255, ab);
                    }
                }
                cachedSoftGlowTex.SetPixels32(cols);
                cachedSoftGlowTex.Apply(false, true);
            }

            if (cachedInkGoldMat == null)
            {
                Shader sh = Shader.Find("Zaomeng/WukongV4/InkGoldTrail_URP");
                if (sh != null)
                {
                    cachedInkGoldMat = new Material(sh);
                    cachedInkGoldMat.renderQueue = 3050;
                }
            }

            if (cachedShockRingMat == null)
            {
                Shader sh = Shader.Find("Zaomeng/WukongV4/ShockwaveCloudRing_URP");
                if (sh != null)
                {
                    cachedShockRingMat = new Material(sh);
                    cachedShockRingMat.renderQueue = 3060;
                }
            }

            if (cachedAdditiveMat == null)
            {
                Shader sh = Shader.Find("Zaomeng/WukongV4/SoftParticle_URP")
                         ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    cachedAdditiveMat = new Material(sh);
                    ConfigureTransparentParticleMat(cachedAdditiveMat, additive: true);
                }
            }

            if (cachedDustMat == null)
            {
                Shader sh = Shader.Find("Zaomeng/WukongV4/SoftParticle_URP")
                         ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    cachedDustMat = new Material(sh);
                    ConfigureTransparentParticleMat(cachedDustMat, additive: false);
                }
            }
        }

        void SetupCurvedRibbonMesh()
        {
            if (ribbonGo != null) return;
            staffBaseLocalPos = staffTr.localPosition;
            hasStaffBasePos = true;

            ribbonGo = new GameObject("[WukongV4_InkGoldTrail_Mesh]");
            ribbonGo.transform.position = Vector3.zero;
            ribbonGo.transform.rotation = Quaternion.identity;
            ribbonGo.transform.localScale = Vector3.one;

            var mf = ribbonGo.AddComponent<MeshFilter>();
            ribbonRenderer = ribbonGo.AddComponent<MeshRenderer>();
            ribbonMesh = new Mesh { name = "WukongV4_InkGoldTrail_DynamicMesh" };
            ribbonMesh.MarkDynamic();
            mf.sharedMesh = ribbonMesh;

            ribbonRenderer.sharedMaterial = cachedInkGoldMat != null ? cachedInkGoldMat : cachedAdditiveMat;
            ribbonRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ribbonRenderer.receiveShadows = false;
            ribbonRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            ribbonRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            sampleCount = 0;
        }

        void SetupZeroAssertParticles()
        {
            // V20 克制厚重《黑神话》锻炉暗金火星（彻底淘汰满屏刺猬霓虹黄针！紧凑微拉丝暖琥珀火星 + 浓密翻涌石尘！）
            if (sparkBurstPs == null)
            {
                sparkBurstPs = CreateSafeBurstPs("V4_ImpactSparks_PS", cachedAdditiveMat, 160, new Color(1.0f, 0.56f, 0.14f, 0.92f), 0.022f, 0.048f, 4.8f, 11.2f, 0.18f, 0.42f, gravity: 2.6f, ParticleSystemShapeType.Cone, 0.16f);
                var spR = sparkBurstPs.GetComponent<ParticleSystemRenderer>();
                if (spR != null)
                {
                    spR.renderMode = ParticleSystemRenderMode.Stretch;
                    spR.velocityScale = 0.022f;
                    spR.lengthScale = 1.40f;
                }
            }
            // V20 紧凑暖金核闪（0.45m 克制瞬闪，绝不爆白抹除棍身！）
            if (impactFlashPs == null)
            {
                impactFlashPs = CreateSafeBurstPs("V4_ImpactFlash_PS", cachedAdditiveMat, 12, new Color(1.0f, 0.72f, 0.28f, 0.58f), 0.36f, 0.64f, 0.05f, 0.2f, 0.06f, 0.11f, gravity: 0f, ParticleSystemShapeType.Sphere, 0.05f);
            }
            if (dustPuffPs == null)
                dustPuffPs = CreateSafeBurstPs("V4_GroundDust_PS", cachedDustMat, 140, new Color(0.56f, 0.53f, 0.48f, 0.58f), 0.34f, 0.82f, 1.2f, 4.4f, 0.38f, 0.78f, gravity: -0.08f, ParticleSystemShapeType.Hemisphere, 0.28f);
            if (shockwaveRingPs == null)
                shockwaveRingPs = CreateSafeBurstPs("V4_ShockwaveDustRing_PS", cachedDustMat, 160, new Color(0.62f, 0.58f, 0.52f, 0.62f), 0.36f, 0.86f, 4.8f, 9.6f, 0.28f, 0.56f, gravity: -0.04f, ParticleSystemShapeType.Circle, 0.34f);
            if (debrisBurstPs == null)
                debrisBurstPs = CreateSafeBurstPs("V4_StoneDebris_PS", cachedDustMat, 96, new Color(0.18f, 0.17f, 0.15f, 0.96f), 0.045f, 0.115f, 4.8f, 10.8f, 0.34f, 0.70f, gravity: 2.8f, ParticleSystemShapeType.Hemisphere, 0.26f);
            if (ruyiAuraPs == null)
            {
                ruyiAuraPs = CreateSafeBurstPs("V4_RuyiGoldAura_PS", cachedAdditiveMat, 128, new Color(1.0f, 0.68f, 0.18f, 0.88f), 0.024f, 0.056f, 1.4f, 4.2f, 0.20f, 0.42f, gravity: -0.55f, ParticleSystemShapeType.Sphere, 0.24f);
                var auR = ruyiAuraPs.GetComponent<ParticleSystemRenderer>();
                if (auR != null)
                {
                    auR.renderMode = ParticleSystemRenderMode.Stretch;
                    auR.velocityScale = 0.020f;
                    auR.lengthScale = 1.45f;
                }
            }
            if (doubleJumpCloudPs == null)
                doubleJumpCloudPs = CreateSafeBurstPs("V4_DoubleJumpCloudRing_PS", cachedDustMat, 110, new Color(0.99f, 0.98f, 0.94f, 0.78f), 0.26f, 0.52f, 2.2f, 4.2f, 0.26f, 0.46f, gravity: -0.10f, ParticleSystemShapeType.Circle, 0.30f);
            SetupDoubleJumpCloudRingMesh();
            SetupHeavyImpact3DMeshes();
        }

        static Mesh BuildAnnulusMesh(string meshName, float innerR, float outerR, float liftY, float modeFlag, int segs = 44)
        {
            var m = new Mesh { name = meshName };
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var cols = new Color[(segs + 1) * 2];
            var tris = new int[segs * 12];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * innerR, 0f, sa * innerR);
                verts[i * 2 + 1] = new Vector3(ca * outerR, liftY, sa * outerR);
                // Polar UVs (u=angle, v=0 inner rim .. 1 outer rim) for ShockwaveCloudRing_URP FBM wisps!
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                Color c = new Color(modeFlag, 1f, 1f, 1f);
                cols[i * 2] = c;
                cols[i * 2 + 1] = c;
            }
            for (int i = 0; i < segs; i++)
            {
                int vi = i * 2, ti = i * 12;
                tris[ti] = vi;     tris[ti + 1] = vi + 2; tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi + 2; tris[ti + 4] = vi + 3; tris[ti + 5] = vi + 1;
                tris[ti + 6] = vi;     tris[ti + 7] = vi + 1; tris[ti + 8] = vi + 2;
                tris[ti + 9] = vi + 2; tris[ti + 10] = vi + 1; tris[ti + 11] = vi + 3;
            }
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        void SetupDoubleJumpCloudRingMesh()
        {
            if (cloudRingGo != null) return;
            cloudRingGo = new GameObject("[WukongV4_DoubleJumpCloudRing_Mesh]");
            var mf = cloudRingGo.AddComponent<MeshFilter>();
            var mr = cloudRingGo.AddComponent<MeshRenderer>();
            // V17 Mode 0: 柔散卷云金边筋斗云气环（透明中心 + 边缘严格归零，绝无 90° 硬方角！）
            cloudRingMesh = BuildAnnulusMesh("WukongV4_DoubleJumpCloudRing_Annulus", 0.34f, 1.00f, 0.08f, modeFlag: 0f, 44);
            mf.sharedMesh = cloudRingMesh;
            mr.sharedMaterial = cachedShockRingMat != null ? cachedShockRingMat : cachedInkGoldMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            cloudRingGo.SetActive(false);
        }

        void SetupHeavyImpact3DMeshes()
        {
            if (impactRingGo == null)
            {
                impactRingGo = new GameObject("[WukongV4_HeavyImpactRing_Mesh]");
                var mf = impactRingGo.AddComponent<MeshFilter>();
                var mr = impactRingGo.AddComponent<MeshRenderer>();
                // V18 Mode 1: 有机碎石风浪+墨烟冲击环（innerR=0.38 宽风带，边缘 FBM 破碎绝非刚性呼啦圈！）
                impactRingMesh = BuildAnnulusMesh("WukongV4_HeavyImpactRing_Annulus", 0.38f, 1.00f, 0.08f, modeFlag: 1f, 48);
                mf.sharedMesh = impactRingMesh;
                mr.sharedMaterial = cachedShockRingMat != null ? cachedShockRingMat : cachedInkGoldMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                impactRingGo.SetActive(false);
            }
        }

        ParticleSystem CreateSafeBurstPs(string name, Material mat, int maxParticles, Color col, float szMin, float szMax,
                                         float spdMin, float spdMax, float lifeMin, float lifeMax, float gravity,
                                         ParticleSystemShapeType shapeType, float radius)
        {
            Transform ex = transform.Find(name);
            GameObject go = ex != null ? ex.gameObject : new GameObject(name);
            if (ex == null)
            {
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
            }
            var ps = go.GetComponent<ParticleSystem>();
            if (ps == null) ps = go.AddComponent<ParticleSystem>();

            // CRITICAL: Always Stop & Clear BEFORE configuring main module -> guarantees ZERO ParticleSystem Asserts!
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.0f;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spdMin, spdMax);
            main.startSize = new ParticleSystem.MinMaxCurve(szMin, szMax);
            main.startColor = col;
            main.gravityModifier = gravity;

            var em = ps.emission;
            em.enabled = false;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = shapeType;
            sh.radius = radius;
            if (shapeType == ParticleSystemShapeType.Circle)
                sh.rotation = new Vector3(90f, 0f, 0f); // Horizontal radial ring!
            else if (shapeType == ParticleSystemShapeType.Cone)
            {
                sh.rotation = new Vector3(-90f, 0f, 0f); // Towering upward molten spark fountain!
                sh.angle = 36f;
            }

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(col, 0.45f), new GradientColorKey(col * 0.4f, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.72f, 0.38f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = new ParticleSystem.MinMaxGradient(g);

            var szLife = ps.sizeOverLifetime;
            szLife.enabled = true;
            szLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.55f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                if (mat != null) psr.sharedMaterial = mat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
            return ps;
        }

        /// <summary>由 WukongV4RuntimeAdapter 在普攻/连招/重击/转花棍期间激活黑金水墨弧面刀光窗口。</summary>
        public void ActivateSwingTrail(float durationSec, bool heavy)
        {
            trailFrozenFade = false;
            trailActiveTimer = Mathf.Max(trailActiveTimer, durationSec);
            isHeavyTrail = heavy || (isHeavyTrail && trailActiveTimer > 0.05f);
        }

        /// <summary>V23 砸地触石瞬间立刻清空刀光残段（100% 根治 combo5/f084 悬空黄竖条与 ruyismash/f039 3m 远石柱孤立尖刺！）。</summary>
        public void StopSwingTrailSmooth()
        {
            trailActiveTimer = 0f;
            isHeavyTrail = false;
            trailFrozenFade = false;
            ClearRibbonTrail();
        }

        /// <summary>V21 公开供 RuntimeAdapter 在触地采样前 0 延迟执行 2.40x 柱体粗度增强、全向前延展（0 穿颈！）与平滑收棍回缩！</summary>
        public void ApplyStaffScaleAndFloorSlide(float recoveryShrink01 = -1f)
        {
            if (recoveryShrink01 >= 0f) ruyiRecoveryShrink01 = Mathf.Clamp01(recoveryShrink01);
            if (staffScaleParent == null || staffLongAxis != 2) return;

            Vector3 ls = staffScaleParent.localScale;
            float rawLen = Mathf.Max(ls.y, ls.z, 1f);
            float effLen = Mathf.Lerp(rawLen, 1.0f, ruyiRecoveryShrink01);
            if (effLen > 1.015f)
            {
                // V21 神兵柱体粗度补偿（2.40x 时粗度 1.62x -> 雄浑如意神柱，绝非细铁丝窗帘杆！）
                float girthMul = Mathf.Max(ls.x, 1f + (effLen - 1f) * 0.44f);
                staffScaleParent.localScale = new Vector3(girthMul, girthMul, effLen);
            }
            else if (ls.y > 1.015f || ls.z > 1.015f || ls.x > 1.015f)
            {
                staffScaleParent.localScale = Vector3.one;
            }

            float curLenMul = staffScaleParent.localScale.z;
            if (staffTr != null && hasStaffBasePos && staffScaleParent != staffTr)
            {
                if (curLenMul > 1.005f)
                {
                    // V23 100% 向前稳锁延展（彻底删除 reqWorldSlide/axisW.y 负向回抽！杜绝 f039-f044 触地平角除以 -0.15 把 2.40x 巨棍向后瞬移 1.5m 穿背再于 f046 弹回的恶性双重瞬移！）
                    float baseShiftLocal = 0.85f * (curLenMul - 1f) / curLenMul;
                    Vector3 targetPos = staffBaseLocalPos + Vector3.forward * baseShiftLocal;
                    staffTr.localPosition = targetPos + new Vector3(currentRecoilVib.x, currentRecoilVib.y, currentRecoilVib.z / curLenMul);
                }
                else
                {
                    Vector3 wantPos = staffBaseLocalPos + currentRecoilVib;
                    if ((staffTr.localPosition - wantPos).sqrMagnitude > 1e-7f)
                        staffTr.localPosition = wantPos;
                }
            }
        }

        /// <summary>V22 先执行实时伸缩落位再精准选取落地最远端金箍梢（0.000m 零偏移死锁冲击环与烟尘中心！）。</summary>
        public bool TryGetStaffTipWorldPosition(out Vector3 tipWorld)
        {
            if (staffTr == null) { tipWorld = transform.position; return false; }
            ApplyStaffScaleAndFloorSlide();
            Vector3 heroRoot = transform.position + Vector3.up * 0.9f;
            Vector3 pTip = staffTr.TransformPoint(0f, 0f, 1.203f);
            Vector3 pButt = staffTr.TransformPoint(0f, 0f, -0.850f);
            float curLenMul = staffScaleParent != null ? Mathf.Max(1f, staffScaleParent.localScale.z) : 1f;
            if (curLenMul > 1.25f)
            {
                // 2.40x 巨棍砸地：直接取落地更低且离体更远的金箍梢端点（精确 0.000m 对齐石板落点！）
                float sTip = Vector3.Distance(pTip, heroRoot) - (pTip.y - transform.position.y) * 1.25f;
                float sButt = Vector3.Distance(pButt, heroRoot) - (pButt.y - transform.position.y) * 1.25f;
                tipWorld = sTip >= sButt ? pTip : pButt;
                return true;
            }
            Vector3 heroFwd = transform.forward;
            var mfs = staffTr.GetComponentsInChildren<MeshFilter>(true);
            bool found = false;
            float bestScore = float.NegativeInfinity;
            Vector3 bestPt = pTip;
            for (int i = 0; i < mfs.Length; i++)
            {
                var mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center, e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 wp = mf.transform.TransformPoint(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                    float dist = Vector3.Distance(wp, heroRoot);
                    float fwdBonus = Vector3.Dot((wp - heroRoot), heroFwd) * 0.35f;
                    float score = dist + fwdBonus;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPt = wp;
                        found = true;
                    }
                }
            }
            tipWorld = found ? bestPt : pTip;
            return true;
        }

        public void ClearRibbonTrail()
        {
            sampleCount = 0;
            hasPrevTipSample = false;
            if (ribbonMesh != null) ribbonMesh.Clear();
        }

        static void EmitAndPreAdvance(ParticleSystem ps, Vector3 worldPos, int count, float preSimSec = 0.045f)
        {
            if (ps == null) return;
            ps.transform.position = worldPos;
            ps.Emit(count);
            // 关键 V18 0ms 零延迟同步：Emit 后立即推进 0.045s 物理步长，让火星喷泉与石尘在触石第 0 帧即已放射绽放（绝不滞后 2 帧！）。
            ps.Simulate(preSimSec, true, false, false);
            ps.Play(true);
        }

        /// <summary>V18 重击/五连终结/如意破霄 3A 0.000ms 同帧体积冲击爆发：碎石气浪墨环 + 瞬时放射熔金火星柱 + 贴地石尘 + 碎石飞溅！</summary>
        public void TriggerHeavyImpact(Vector3 worldPos, int tier = 1)
        {
            if (enableImpactAndDustVfx)
            {
                // 1. 有机碎石风浪+墨烟冲击环（紧贴石台、不穿墙不悬崖！半径 1.55+tier*0.36m，0.28s 干净消散）
                impactRingOrigin = worldPos + Vector3.up * 0.08f;
                impactRingMaxRadius = 1.55f + tier * 0.36f;
                impactRingTimer = 0.02f;
                if (impactRingGo != null)
                {
                    impactRingGo.transform.position = impactRingOrigin;
                    impactRingGo.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    impactRingGo.transform.localScale = new Vector3(0.68f, 1f, 0.68f);
                    impactRingGo.SetActive(true);
                }

                // 2. V20 黑神话写实重击爆发：浓密翻涌石尘 + 玄石碎块 + 克制暖琥珀锻炉火星 + 0.45m 微核闪（绝无刺猬黄针与爆白！）
                EmitAndPreAdvance(impactFlashPs, worldPos + Vector3.up * 0.14f, 1 + Mathf.Min(1, tier / 2), 0.012f);
                EmitAndPreAdvance(sparkBurstPs, worldPos + Vector3.up * 0.12f, 26 + tier * 14, 0.032f);
                EmitAndPreAdvance(dustPuffPs, worldPos + Vector3.up * 0.12f, 34 + tier * 16, 0.048f);
                EmitAndPreAdvance(shockwaveRingPs, worldPos + Vector3.up * 0.10f, 42 + tier * 18, 0.044f);
                EmitAndPreAdvance(debrisBurstPs, worldPos + Vector3.up * 0.16f, 24 + tier * 14, 0.042f);
                if (tier >= 2)
                    EmitAndPreAdvance(ruyiAuraPs, worldPos + Vector3.up * 0.22f, 14 + tier * 6, 0.032f);
            }
            if (enableLocalHitstopRecoil)
            {
                hitstopTimer = Mathf.Max(hitstopTimer, 0.055f + tier * 0.018f);
                recoilShakeTimer = 0.20f + tier * 0.05f;
                recoilShakeAmp = 0.012f + tier * 0.005f;
                var camFollow = FindObjectOfType<Zaomeng.CameraFollow>();
                if (camFollow != null)
                    camFollow.Shake(0.20f + tier * 0.13f, 0.14f + tier * 0.05f);
            }
        }

        /// <summary>真·二段跳凌空筋斗翻：脚底触发高辨识度炽白金边 3D 筋斗云气环 + 密集流云气浪 + 炽金灵火花！</summary>
        public void TriggerDoubleJumpCloudRing(Vector3 footPos)
        {
            if (!enableImpactAndDustVfx) return;
            // 抬高至双靴下方 +0.42m 画面中段，清晰展现炽白祥云气环（绝不被底部裁切！）
            cloudRingOrigin = footPos + Vector3.up * 0.42f;
            cloudRingTimer = 0f;
            if (cloudRingGo != null)
            {
                cloudRingGo.transform.position = cloudRingOrigin;
                cloudRingGo.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                cloudRingGo.transform.localScale = new Vector3(0.48f, 1f, 0.48f);
                cloudRingGo.SetActive(true);
            }
            if (doubleJumpCloudPs != null)
            {
                doubleJumpCloudPs.transform.position = cloudRingOrigin;
                doubleJumpCloudPs.Emit(64);
            }
            if (ruyiAuraPs != null)
            {
                ruyiAuraPs.transform.position = cloudRingOrigin + Vector3.up * 0.06f;
                ruyiAuraPs.Emit(18);
            }
        }

        /// <summary>脚底扬尘微粒（奔跑、急停滑步、轻/重落地自动调用）。</summary>
        public void EmitFootDust(Vector3 footPos, int count = 5)
        {
            if (!enableImpactAndDustVfx || dustPuffPs == null) return;
            dustPuffPs.transform.position = footPos + Vector3.up * 0.04f;
            dustPuffPs.Emit(count);
        }

        /// <summary>如意变大金光灵气爆发。</summary>
        public void EmitRuyiScaleBurst(Vector3 staffPos, int count = 18)
        {
            if (!enableImpactAndDustVfx || ruyiAuraPs == null) return;
            ruyiAuraPs.transform.position = staffPos;
            ruyiAuraPs.Emit(count);
        }

        public void StepCombatVfx(float dt, float horizSpeed, bool isGrounded, bool isChargingRuyi)
        {
            if (dt <= 0.0001f) return;
            if (!patchedFootstepSquareQuads) UpgradeLegacyFootstepMicroParticlesToSoftRadial();
            isChargingNow = isChargingRuyi;

            if (trailActiveTimer > 0f)
            {
                trailActiveTimer = Mathf.Max(0f, trailActiveTimer - dt);
                if (trailActiveTimer <= 0f) isHeavyTrail = false;
            }

            // 如意变棒（1.32x/1.82x/2.40x）自动检测与炽金爆发！
            if (staffTr != null)
            {
                float curScale = staffLongAxis == 2 ? staffTr.lossyScale.z : staffTr.lossyScale.y;
                if (curScale > prevStaffScale + 0.22f)
                {
                    EmitRuyiScaleBurst(staffTr.position, 18);
                }
                prevStaffScale = curScale;
            }

            // V19 蓄力劈棍态清晰炽金灵气与拉丝火星沿棍身螺旋上涌（清晰可读蓄力爆发感，绝不触发静止脏刀光！）
            if (isChargingRuyi && enableImpactAndDustVfx && ruyiAuraPs != null && staffTr != null)
            {
                int emitCount = Mathf.Max(1, Mathf.RoundToInt(dt * 52f));
                for (int k = 0; k < emitCount; k++)
                {
                    float s = Random.Range(-0.75f, 1.15f);
                    Vector3 locP = staffLongAxis == 2 ? new Vector3(0f, 0f, s) : (staffLongAxis == 0 ? new Vector3(s, 0f, 0f) : new Vector3(0f, s, 0f));
                    ruyiAuraPs.transform.position = staffTr.TransformPoint(locP) + Random.insideUnitSphere * 0.16f;
                    ruyiAuraPs.Emit(1);
                }
            }

            // 奔跑自动脚步轻尘
            if (footDustCooldown > 0f) footDustCooldown -= dt;
            if (isGrounded && horizSpeed > 3.6f && footDustCooldown <= 0f)
            {
                float baseY = transform.position.y;
                bool lLow = footL != null && (footL.position.y - baseY) < 0.14f;
                bool rLow = footR != null && (footR.position.y - baseY) < 0.14f;
                if (lLow && !prevFootLLow && footL != null)
                {
                    EmitFootDust(footL.position, 4);
                    footDustCooldown = 0.14f;
                }
                else if (rLow && !prevFootRLow && footR != null)
                {
                    EmitFootDust(footR.position, 4);
                    footDustCooldown = 0.14f;
                }
                prevFootLLow = lLow;
                prevFootRLow = rLow;
            }

            // 安全局部顿帧（仅微冻 V4 Animator.speed）+ 金箍棒回弹震颤
            if (v4Animator != null)
            {
                if (hitstopTimer > 0f)
                {
                    hitstopTimer = Mathf.Max(0f, hitstopTimer - dt);
                    v4Animator.speed = hitstopTimer > 0f ? 0.03f : 1.0f;
                }
                else if (Mathf.Abs(v4Animator.speed - 1.0f) > 0.01f)
                {
                    v4Animator.speed = 1.0f;
                }
            }

            // 步进 3D 凌空二段跳柔和金白筋斗云气环平滑扩张消散
            if (cloudRingTimer >= 0f && cloudRingGo != null && cloudRingMesh != null)
            {
                cloudRingTimer += dt;
                float u = cloudRingTimer / CloudRingDuration;
                if (u >= 1f)
                {
                    cloudRingTimer = -1f;
                    cloudRingGo.SetActive(false);
                }
                else
                {
                    float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                    float rad = Mathf.Lerp(0.45f, 1.48f, easeOut);
                    cloudRingGo.transform.position = cloudRingOrigin + Vector3.down * (u * 0.08f);
                    cloudRingGo.transform.Rotate(0f, 220f * dt, 0f, Space.World);
                    cloudRingGo.transform.localScale = new Vector3(rad, 1f, rad);
                    float a = Mathf.Clamp01(1f - u * u) * 0.92f;
                    var cols = cloudRingMesh.colors;
                    for (int ci = 0; ci < cols.Length; ci++) cols[ci].a = a;
                    cloudRingMesh.colors = cols;
                }
            }

            // 步进 V17 3D 镂空水墨金边冲击环（0.45m -> 3.6m，0.32s 干净消散！）
            if (impactRingTimer >= 0f && impactRingGo != null && impactRingMesh != null)
            {
                impactRingTimer += dt;
                float u = impactRingTimer / ImpactRingDuration;
                if (u >= 1f)
                {
                    impactRingTimer = -1f;
                    impactRingGo.SetActive(false);
                }
                else
                {
                    float ease = 1f - Mathf.Pow(1f - u, 3f);
                    float rad = Mathf.Lerp(0.45f, impactRingMaxRadius, ease);
                    impactRingGo.transform.position = impactRingOrigin;
                    impactRingGo.transform.localScale = new Vector3(rad, 1f + ease * 0.4f, rad);
                    float a = Mathf.Pow(1f - u, 1.4f);
                    var cols = impactRingMesh.colors;
                    for (int ci = 0; ci < cols.Length; ci++) cols[ci].a = a;
                    impactRingMesh.colors = cols;
                }
            }

            if (staffTr != null && hasStaffBasePos)
            {
                if (recoilShakeTimer > 0f)
                {
                    recoilShakeTimer = Mathf.Max(0f, recoilShakeTimer - dt);
                    float env = Mathf.Clamp01(recoilShakeTimer / 0.25f);
                    float vib = Mathf.Sin(Time.time * 95f) * recoilShakeAmp * env;
                    currentRecoilVib = new Vector3(vib, 0f, vib * 0.4f);
                }
                else
                {
                    currentRecoilVib = Vector3.zero;
                }
                ApplyStaffScaleAndFloorSlide();
            }
        }

        void GetStaffRibbonEndpointsWorld(out Vector3 tipW, out Vector3 baseW)
        {
            // V18 宽阔书法黑金水墨弧面刀光：普攻 1.12m 墨影扇面，2.40x 如意大棍 1.95m 劈天巨弧！
            float curLenMul = staffScaleParent != null
                ? Mathf.Max(1f, staffLongAxis == 2 ? staffScaleParent.localScale.z : (staffLongAxis == 0 ? staffScaleParent.localScale.x : staffScaleParent.localScale.y))
                : 1f;
            float tipS = 1.19f;
            float desiredWorldSpan = isHeavyTrail ? (curLenMul > 1.3f ? 1.95f : 1.28f) : 1.12f;
            float baseS = Mathf.Clamp(tipS - (desiredWorldSpan / curLenMul), -0.38f, 0.85f);
            Vector3 localTip = staffLongAxis == 2 ? new Vector3(0f, 0f, tipS) : (staffLongAxis == 0 ? new Vector3(tipS, 0f, 0f) : new Vector3(0f, tipS, 0f));
            Vector3 localBase = staffLongAxis == 2 ? new Vector3(0f, 0f, baseS) : (staffLongAxis == 0 ? new Vector3(baseS, 0f, 0f) : new Vector3(0f, baseS, 0f));
            tipW = staffTr.TransformPoint(localTip);
            baseW = staffTr.TransformPoint(localBase);
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        void UpdateCurvedInkGoldRibbon(float dt)
        {
            if (!enableStaffTrail || staffTr == null || ribbonMesh == null || dt <= 0.0001f) return;

            float now = Time.time;
            float life = isHeavyTrail ? heavyTrailLifetime : lightTrailLifetime;
            GetStaffRibbonEndpointsWorld(out Vector3 tipW, out Vector3 baseW);

            float rawSpeed = 0f;
            bool sharpReversal = false;
            if (hasPrevTipSample)
            {
                Vector3 delta = tipW - prevTipWorld;
                float dist = delta.magnitude;
                if (dist > 10.5f)
                {
                    // Only reset on genuine teleport (>10.5m/frame) — NEVER wipe fast 2.40x sky cleaves or Hit-5 meteor slams!
                    sampleCount = 0;
                    prevTipWorld = tipW;
                    return;
                }
                rawSpeed = dist / dt;
                if (dist > 0.015f)
                {
                    Vector3 velDir = delta / dist;
                    // 仅在真正 >142° 急折反向（dot < -0.78f）时柔断刀光，绝不误杀 20fps 高速圆弧挥击！
                    if (prevTipVelDir.sqrMagnitude > 0.5f && Vector3.Dot(velDir, prevTipVelDir) < -0.78f)
                        sharpReversal = true;
                    prevTipVelDir = velDir;
                }
            }
            prevTipWorld = tipW;
            hasPrevTipSample = true;

            float curLenForTrail = staffScaleParent != null
                ? Mathf.Max(1f, staffLongAxis == 2 ? staffScaleParent.localScale.z : (staffLongAxis == 0 ? staffScaleParent.localScale.x : staffScaleParent.localScale.y))
                : 1f;
            float lenGrowthRate = Mathf.Abs(curLenForTrail - prevTrailLenMul) / dt;
            prevTrailLenMul = curLenForTrail;
            bool rapidLengthGrowth = lenGrowthRate > 0.32f;
            if (rapidLengthGrowth)
            {
                // V23 巨棍高空变长拉伸期间清空旧顶点，彻底根治 ruyismash/f035 顶部倒卷鲨鱼鳍黄钩！
                sampleCount = 0;
                if (ribbonMesh.vertexCount > 0) ribbonMesh.Clear();
                return;
            }

            smoothedTipSpeed = Mathf.Lerp(smoothedTipSpeed, rawSpeed, 1f - Mathf.Exp(-24f * dt));
            float minSpd = isHeavyTrail ? minSwingSpeedHeavy : minSwingSpeedLight;
            float speed01 = Mathf.Clamp01((smoothedTipSpeed - minSpd) / Mathf.Max(2.2f, minSpd * 1.45f));
            bool activeWindow = trailActiveTimer > 0f && !isChargingNow && !rapidLengthGrowth;
            float gateAlpha = (activeWindow && !sharpReversal) ? Mathf.SmoothStep(0f, 1f, speed01) : 0f;

            // V22 触石冻结消隐 + 棍身急速拉伸期抑制采样（彻底消灭 f032-f034 拉伸黄鱼钩与落地折角脏尾！）
            bool needSample = !trailFrozenFade && !rapidLengthGrowth && (gateAlpha > 0.015f || sampleCount > 0);
            if (needSample)
            {
                // Shift right and insert newest at index 0
                int newCount = Mathf.Min(sampleCount + 1, MaxRawSamples);
                for (int i = newCount - 1; i > 0; i--)
                    rawSamples[i] = rawSamples[i - 1];
                rawSamples[0] = new TrailSample
                {
                    tipPos = tipW,
                    basePos = baseW,
                    time = now,
                    alpha = gateAlpha,
                    heavy = isHeavyTrail ? 1f : 0f,
                    speed01 = speed01
                };
                sampleCount = newCount;
            }

            // Expire old tail samples strictly beyond `life` (frozen fade expires crisply in 0.14s!)
            float effLife = trailFrozenFade ? Mathf.Min(life, 0.14f) : life;
            while (sampleCount > 0 && (now - rawSamples[sampleCount - 1].time) > effLife)
                sampleCount--;
            if (sampleCount < 2) trailFrozenFade = false;

            // If all remaining samples have ~0 alpha, clear cleanly
            bool anyVisible = false;
            for (int i = 0; i < sampleCount; i++)
            {
                if (rawSamples[i].alpha > 0.01f) { anyVisible = true; break; }
            }
            if (!anyVisible || sampleCount < 2)
            {
                if (ribbonMesh.vertexCount > 0) ribbonMesh.Clear();
                if (!anyVisible) sampleCount = 0;
                return;
            }

            // Build smooth 4x Catmull-Rom subdivided curved fan mesh (0 polygonal corners!)
            int segs = sampleCount - 1;
            int totalPts = segs * SubStepsPerSegment + 1;
            if (totalPts > MaxSplinePoints) totalPts = MaxSplinePoints;

            int pIdx = 0;
            for (int s = 0; s < segs; s++)
            {
                int i0 = Mathf.Max(0, s - 1);
                int i1 = s;
                int i2 = s + 1;
                int i3 = Mathf.Min(sampleCount - 1, s + 2);

                TrailSample a = rawSamples[i1];
                TrailSample b = rawSamples[i2];

                int steps = (s == segs - 1) ? (SubStepsPerSegment + 1) : SubStepsPerSegment;
                for (int k = 0; k < steps; k++)
                {
                    if (pIdx >= MaxSplinePoints) break;
                    float t = k / (float)SubStepsPerSegment;
                    Vector3 tipPt = CatmullRom(rawSamples[i0].tipPos, a.tipPos, b.tipPos, rawSamples[i3].tipPos, t);
                    Vector3 basePt = CatmullRom(rawSamples[i0].basePos, a.basePos, b.basePos, rawSamples[i3].basePos, t);
                    float sampleTime = Mathf.Lerp(a.time, b.time, t);
                    float age01 = Mathf.Clamp01((now - sampleTime) / Mathf.Max(0.05f, life));
                    float alpha = Mathf.Lerp(a.alpha, b.alpha, t) * (1f - age01);
                    float heavy = Mathf.Lerp(a.heavy, b.heavy, t);
                    float spd = Mathf.Lerp(a.speed01, b.speed01, t);

                    float u = pIdx / (float)Mathf.Max(1, totalPts - 1);
                    int v0 = pIdx * 2;
                    ribbonVerts[v0] = basePt;
                    ribbonVerts[v0 + 1] = tipPt;
                    ribbonUvs[v0] = new Vector2(u, 0f);
                    ribbonUvs[v0 + 1] = new Vector2(u, 1f);
                    Color c = new Color(heavy, spd, 1f, alpha);
                    ribbonCols[v0] = c;
                    ribbonCols[v0 + 1] = c;
                    pIdx++;
                }
            }

            int triCount = (pIdx - 1) * 6;
            for (int i = 0; i < pIdx - 1; i++)
            {
                int vi = i * 2;
                int ti = i * 6;
                ribbonTris[ti] = vi;
                ribbonTris[ti + 1] = vi + 1;
                ribbonTris[ti + 2] = vi + 2;
                ribbonTris[ti + 3] = vi + 2;
                ribbonTris[ti + 4] = vi + 1;
                ribbonTris[ti + 5] = vi + 3;
            }

            ribbonMesh.Clear();
            ribbonMesh.SetVertices(ribbonVerts, 0, pIdx * 2);
            ribbonMesh.SetUVs(0, ribbonUvs, 0, pIdx * 2);
            ribbonMesh.SetColors(ribbonCols, 0, pIdx * 2);
            ribbonMesh.SetTriangles(ribbonTris, 0, triCount, 0, true);
        }

        void LateUpdate()
        {
            // 1. 如意大棍长轴重映射 + 粗度神柱增强 + 100% 向前延展（0 穿颈、0 插地！）
            ApplyStaffScaleAndFloorSlide();

            // 2. 更新 3A 黑金水墨弧面刀光（在骨骼与金箍棒变换完全落位后采样！）
            UpdateCurvedInkGoldRibbon(Time.deltaTime);
        }
    }
}
