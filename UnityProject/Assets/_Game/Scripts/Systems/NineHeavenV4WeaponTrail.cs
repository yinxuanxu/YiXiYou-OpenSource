using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 级 Boss/小怪武器刀光拖尾 + 蓄力破招刃光（NineHeavenV4WeaponTrail）：
    /// - 绑定在宣花斧 / 古石长刀 / 鎏金长戟真实刃根与刃尖两点，挥击时动态生成 18 段双边宽幅水墨金芒/昆仑青光刀风网格；
    /// - 蓄力/破招前摇自动点亮武器刃口 URP _EmissionColor 脉动流光；
    /// - 巨灵神触发二阶段破招断斧（ArmorBrokenStagger）时，在斧刃处炸出裂刃火星、断片飞溅与金裂流光。
    /// </summary>
    public sealed class NineHeavenV4WeaponTrail : MonoBehaviour
    {
        const int MaxSlices = 24;
        const int SubDiv = 4;
        const int MaxPts = (MaxSlices - 1) * SubDiv + 1;

        Transform bladeBase;
        Transform bladeTip;
        Renderer[] weaponRenderers;
        MaterialPropertyBlock weaponMpb;

        GameObject trailGo;
        Mesh trailMesh;
        MeshRenderer trailMr;
        ParticleSystem bladeEmbers;

        struct Slice
        {
            public Vector3 baseWS;
            public Vector3 tipWS;
            public float birthTime;
        }

        readonly Slice[] ring = new Slice[MaxSlices];
        int sliceCount;
        // 3A 写实刀风三层共用同一套高精 Catmull-Rom 气切弧面：
        // 子网格 0 = AlphaBlend 物理气切/压缩尘雾/暗墨涡流 | 子网格 1 = Additive 克制断裂刃芒 | 子网格 2 = 屏幕气压折射
        readonly Vector3[] verts = new Vector3[MaxPts * 2];
        readonly Vector3[] norms = new Vector3[MaxPts * 2];
        readonly Vector2[] uvs = new Vector2[MaxPts * 2];
        readonly Vector2[] uvs2 = new Vector2[MaxPts * 2];
        readonly Color[] cols = new Color[MaxPts * 2];
        readonly int[] trisBody = new int[(MaxPts - 1) * 6];
        readonly Vector3[] ptBase = new Vector3[MaxPts];
        readonly Vector3[] ptTip = new Vector3[MaxPts];
        readonly float[] ptBirth = new float[MaxPts];
        ParticleSystem bladeMist;
        Vector3 lastEmittedTipWS;
        bool hasLastTip;
        string activeCharId = "";
        float activeCharHeight = 2f;

        Color trailColor = new Color(1.0f, 0.78f, 0.34f, 0.92f);
        Color trailDeepColor = new Color(0.55f, 0.18f, 0.04f, 1f);
        Color chargeGlowColor = new Color(1.1f, 0.72f, 0.18f);
        float trailLifetime = 0.24f;
        bool emitting;
        float chargeGlow01;
        int phaseIgnition = 1;
        bool brokenAxeActive;
        float nextBrokenSparkAt;
        float nextPhaseEmberAt;

        static Texture2D slashTex;
        static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int PropEmissionMapColor = Shader.PropertyToID("_EmissionMapColor");

        public bool IsConfigured => bladeBase != null && bladeTip != null;

        public void ConfigureForWeapon(Transform mountedWeaponRoot, string charId, float charHeight)
        {
            if (mountedWeaponRoot == null) return;
            weaponRenderers = mountedWeaponRoot.GetComponentsInChildren<Renderer>(true);
            weaponMpb = new MaterialPropertyBlock();

            // 严密按 GripPivot 局部坐标系提取真实刃根（+Y 上段 52% 处）与宽弧刃尖（+Y 顶端 + 刃口 +Z 外缘），绝不会错挂到柄尾！
            var mf = mountedWeaponRoot.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Transform anchorSpace = mountedWeaponRoot.Find("GripPivot") ?? mountedWeaponRoot;
            var meshVerts = mf.sharedMesh.vertices;
            Matrix4x4 m2a = anchorSpace.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < meshVerts.Length; i++)
            {
                Vector3 p = m2a.MultiplyPoint3x4(meshVerts[i]);
                mn = Vector3.Min(mn, p);
                mx = Vector3.Max(mx, p);
            }
            activeCharId = charId;
            activeCharHeight = Mathf.Max(charHeight, 1f);
            // 长戟只从真实戟刃段（62%~101%）出刀风，紧贴钢刃绝不悬空多出一截；宣花重斧覆盖宽月斧头（40%~104%）
            float rootFrac = charId == "03_CelestialGuard" ? 0.62f : (charId == "01_Julingshen" ? 0.40f : 0.36f);
            float bladeRootY = Mathf.Lerp(mn.y, mx.y, rootFrac);
            float bladeTipY = mx.y + (mx.y - mn.y) * (charId == "01_Julingshen" ? 0.04f : 0.01f);
            float bladeEdgeZ = mx.z * 0.52f;
            float midX = (mn.x + mx.x) * 0.5f;

            var bGo = new GameObject("Trail_BladeBase");
            bGo.transform.SetParent(anchorSpace, false);
            bGo.transform.localPosition = new Vector3(midX, bladeRootY, bladeEdgeZ * 0.18f);
            bladeBase = bGo.transform;

            var tGo = new GameObject("Trail_BladeTip");
            tGo.transform.SetParent(anchorSpace, false);
            tGo.transform.localPosition = new Vector3(midX, bladeTipY, bladeEdgeZ);
            bladeTip = tGo.transform;

            if (charId == "01_Julingshen")
            {
                trailColor = new Color(1.0f, 0.74f, 0.30f, 1f);
                trailDeepColor = new Color(0.45f, 0.16f, 0.05f, 1f);
                chargeGlowColor = new Color(0.52f, 0.30f, 0.07f);
                trailLifetime = 0.28f;
            }
            else if (charId == "02_StoneConstruct")
            {
                trailColor = new Color(0.42f, 0.88f, 0.96f, 1f);
                trailDeepColor = new Color(0.06f, 0.24f, 0.34f, 1f);
                chargeGlowColor = new Color(0.14f, 0.42f, 0.48f);
                trailLifetime = 0.24f;
            }
            else
            {
                trailColor = new Color(0.98f, 0.86f, 0.56f, 1f);
                trailDeepColor = new Color(0.42f, 0.26f, 0.12f, 1f);
                chargeGlowColor = new Color(0.46f, 0.34f, 0.11f);
                trailLifetime = 0.20f;
            }

            CreateTrailMeshObject(charId);
            CreateBladeEmbers(charId);
            // 仅重型巨斧/重刀带起轻微空气尘雾，轻利长戟保持冷冽干净钢风
            if (charId == "01_Julingshen") CreateBladeMist(charId);
        }

        void CreateTrailMeshObject(string charId)
        {
            trailGo = new GameObject($"AAA_WeaponTrail_{charId}");
            // 放世界根空间（在 OnDestroy 时随主体销毁），彻底避免父节点旋转拖尾变形
            var mf = trailGo.AddComponent<MeshFilter>();
            trailMr = trailGo.AddComponent<MeshRenderer>();
            trailMesh = new Mesh { name = $"SlashMesh_{charId}" };
            trailMesh.MarkDynamic();
            trailMesh.subMeshCount = 3;
            mf.sharedMesh = trailMesh;

            Material[] mats;
            if (NineHeavenV4VfxAAA.SlashAvailable)
            {
                mats = NineHeavenV4VfxAAA.CreateSlashMaterials(charId);
            }
            else if (NineHeavenV4VfxAAA.Available)
            {
                var body = NineHeavenV4VfxAAA.CreateVfxMaterial(1, NineHeavenV4VfxAAA.StreakTex, 1.4f, $"Mat_SlashBody_{charId}");
                body.SetFloat("_SoftFade", 0f);
                body.SetFloat("_AlphaPower", 1.25f);
                var edge = NineHeavenV4VfxAAA.CreateVfxMaterial(1, NineHeavenV4VfxAAA.EdgeTex, 1.5f, $"Mat_SlashEdge_{charId}");
                edge.SetFloat("_SoftFade", 0f);
                var distort = NineHeavenV4VfxAAA.CreateVfxMaterial(2, NineHeavenV4VfxAAA.StreakTex, 1f, $"Mat_SlashHeat_{charId}");
                var noise = NineHeavenV4VfxAAA.NoiseTex;
                if (noise != null) distort.SetTexture("_NoiseTex", noise);
                distort.SetFloat("_DistortStrength", 0.016f);
                distort.SetFloat("_SoftFade", 0f);
                mats = new[] { body, edge, distort };
            }
            else
            {
                EnsureSlashTexture();
                Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
                var mat = new Material(sh) { name = $"Mat_Slash_{charId}" };
                mat.mainTexture = slashTex;
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 1.6f);
                mats = new[] { mat, mat, mat };
            }
            trailMr.sharedMaterials = mats;
            trailMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trailMr.receiveShadows = false;
            trailMr.enabled = false;

            for (int i = 0; i < MaxPts - 1; i++)
            {
                int b = i * 2;
                int t = i * 6;
                trisBody[t] = b; trisBody[t + 1] = b + 2; trisBody[t + 2] = b + 1;
                trisBody[t + 3] = b + 1; trisBody[t + 4] = b + 2; trisBody[t + 5] = b + 3;
            }
        }

        /// <summary>刃尖切风飞溅的极细金属火星（按刃尖位移发射，细锐拉丝绝不成大黄点）。</summary>
        void CreateBladeEmbers(string charId)
        {
            if (!NineHeavenV4VfxAAA.Available || bladeTip == null) return;
            var go = new GameObject("AAA_BladeEmbers");
            go.SetActive(false);
            go.transform.SetParent(bladeTip, false);
            bladeEmbers = go.AddComponent<ParticleSystem>();
            bladeEmbers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = bladeEmbers.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.032f);
            main.startColor = Color.Lerp(trailColor, Color.white, 0.42f);
            main.gravityModifier = 0.85f;
            main.maxParticles = 180;
            var em = bladeEmbers.emission;
            em.enabled = false;
            em.rateOverTime = 0f;
            em.rateOverDistance = 11f;
            var sh = bladeEmbers.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.05f;
            var col = bladeEmbers.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(trailColor, 0.35f), new GradientColorKey(trailDeepColor, 1f) },
                      new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.068f;
            pr.lengthScale = 2.0f;
            pr.maxParticleSize = 1.5f;
            var mat = NineHeavenV4VfxAAA.CreateVfxMaterial(1, NineHeavenV4VfxAAA.SparkTex, 3.2f, $"Mat_BladeEmber_{charId}");
            mat.SetFloat("_SoftFade", 0f);
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(true);
            if (Application.isPlaying) bladeEmbers.Play();
        }

        /// <summary>重兵器高速劈空带起的极淡受光气雾涡团（Houdini 8x8 轻烟贴图，让刀风与真实空气融为一体）。</summary>
        void CreateBladeMist(string charId)
        {
            if (!NineHeavenV4VfxAAA.Available || bladeTip == null) return;
            var mistMat = NineHeavenV4VfxAAA.BladeMistMat;
            if (mistMat == null) return;
            var go = new GameObject("AAA_BladeMist");
            go.SetActive(false);
            go.transform.SetParent(bladeTip, false);
            bladeMist = go.AddComponent<ParticleSystem>();
            bladeMist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = bladeMist.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.1f);
            float sBase = Mathf.Clamp(activeCharHeight * 0.14f, 0.24f, 0.62f);
            main.startSize = new ParticleSystem.MinMaxCurve(sBase * 0.7f, sBase * 1.35f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.84f, 0.82f, 0.78f, 0.34f);
            main.maxParticles = 72;
            var em = bladeMist.emission;
            em.enabled = false;
            em.rateOverTime = 0f;
            em.rateOverDistance = 3.2f;
            var sh = bladeMist.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = sBase * 0.25f;
            var sol = bladeMist.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 1.65f));
            var col = bladeMist.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.83f, 0.8f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var tsa = bladeMist.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 8; tsa.numTilesY = 8;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = mistMat;
            pr.maxParticleSize = 3f;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2,
                ParticleSystemVertexStream.AnimBlend,
            });
            go.SetActive(true);
            if (Application.isPlaying) bladeMist.Play();
        }

        void OnDestroy()
        {
            if (trailGo != null) DestroySmart(trailGo);
            if (trailMesh != null) DestroySmart(trailMesh);
        }

        static void DestroySmart(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void SetTrailActive(bool active)
        {
            if (active && !emitting)
            {
                sliceCount = 0;
                hasLastTip = false;
            }
            emitting = active;
            if (bladeEmbers != null)
            {
                var em = bladeEmbers.emission;
                em.enabled = active;
                if (active && Application.isPlaying && !bladeEmbers.isPlaying) bladeEmbers.Play();
            }
            if (bladeMist != null)
            {
                var em = bladeMist.emission;
                em.enabled = active;
                if (active && Application.isPlaying && !bladeMist.isPlaying) bladeMist.Play();
            }
        }

        public void SetChargeGlow(float strength01, Color? overrideColor = null)
        {
            chargeGlow01 = Mathf.Clamp01(strength01);
            if (overrideColor.HasValue) chargeGlowColor = overrideColor.Value;
        }

        /// <summary>巨灵神三阶段宣花斧符文燃火控制（1=冷钢 / 2=二阶段烈炎熔金符文 / 3=三阶段雷霆神威炽金符文+常驻火星）。</summary>
        public void SetPhaseIgnition(int phase)
        {
            phaseIgnition = Mathf.Clamp(phase, 1, 3);
        }

        /// <summary>回旋飞斧出手期间暂时隐藏手部持斧渲染，接斧瞬间精准复现。</summary>
        public void SetWeaponVisualHidden(bool hidden)
        {
            if (weaponRenderers == null) return;
            for (int i = 0; i < weaponRenderers.Length; i++)
                if (weaponRenderers[i] != null)
                    weaponRenderers[i].enabled = !hidden;
            if (hidden) SetTrailActive(false);
        }

        public void SetBrokenAxeState(bool broken)
        {
            if (broken && !brokenAxeActive && bladeTip != null && Application.isPlaying)
            {
                // 巨灵神破招断斧视觉炸裂：白热闪光 + 高能火星 + 飞溅青铜碎刃！
                Vector3 p = Vector3.Lerp(bladeBase.position, bladeTip.position, 0.7f);
                if (NineHeavenV4VfxAAA.Available)
                    NineHeavenV4VfxAAA.SpawnMetalBurst(p, trailColor);
                else
                {
                    Vfx.HitSpark(p, InkGoldUI.GoldBright, 22, 5.2f);
                    NineHeavenV4ImpactFx.SpawnFlyingDebris(p, 10, 0.14f, isMetal: true);
                }
            }
            brokenAxeActive = broken;
        }

        public Vector3 GetBladeCenterWS()
        {
            if (bladeBase == null || bladeTip == null) return transform.position + Vector3.up * 1.4f;
            return Vector3.Lerp(bladeBase.position, bladeTip.position, 0.65f);
        }

        /// <summary>供巨灵神近身物理斧刃逐帧扫描判定使用：返回真实 30k 宣花斧刃根→刃尖的世界空间线段（零 GC）。</summary>
        public bool TryGetBladeSegmentWS(out Vector3 baseWS, out Vector3 tipWS)
        {
            if (bladeBase == null || bladeTip == null)
            {
                baseWS = Vector3.zero;
                tipWS = Vector3.zero;
                return false;
            }
            baseWS = bladeBase.position;
            tipWS = bladeTip.position;
            return true;
        }

        /// <summary>供编辑器预览截图显式写入一帧刀光弧线、步进切风火星与微雾并刷新刃口蓄力光。</summary>
        public void RecordPreviewSlice(float fakeTime)
        {
            if (bladeBase == null || bladeTip == null || trailMesh == null) return;
            emitting = true;
            Vector3 curTip = bladeTip.position;
            Vector3 curBase = bladeBase.position;
            float dtStep = sliceCount > 0 ? Mathf.Clamp(fakeTime - ring[0].birthTime, 0.008f, 0.04f) : 0.015f;
            PushSlice(curBase, curTip, fakeTime);

            // 预览同步发射沿刃尖切线飘散的极细金属火星与轻薄空气微雾（与实机完全一致！）
            if (hasLastTip)
            {
                Vector3 delta = curTip - lastEmittedTipWS;
                float dist = delta.magnitude;
                if (dist > 0.06f)
                {
                    Vector3 tang = delta / dist;
                    Vector3 bladeOut = (curTip - curBase).normalized;
                    if (bladeEmbers != null)
                    {
                        bladeEmbers.Simulate(dtStep, false, false, false);
                        int sparks = Mathf.Clamp(Mathf.RoundToInt(dist * 3.5f), 1, 5);
                        for (int k = 0; k < sparks; k++)
                        {
                            float frac = (k + 0.5f) / sparks;
                            var ep = new ParticleSystem.EmitParams
                            {
                                position = Vector3.Lerp(lastEmittedTipWS, curTip, frac) + bladeOut * UnityEngine.Random.Range(-0.18f, 0.04f),
                                velocity = (-tang * UnityEngine.Random.Range(1.2f, 3.6f)) + bladeOut * UnityEngine.Random.Range(0.4f, 1.8f) + Vector3.up * UnityEngine.Random.Range(0.1f, 0.9f),
                                startSize = UnityEngine.Random.Range(0.014f, 0.032f) * Mathf.Clamp(activeCharHeight * 0.45f, 0.8f, 1.6f),
                                startLifetime = UnityEngine.Random.Range(0.16f, 0.34f),
                                startColor = Color.Lerp(trailColor, Color.white, UnityEngine.Random.Range(0.25f, 0.72f))
                            };
                            bladeEmbers.Emit(ep, 1);
                        }
                    }
                    if (bladeMist != null && dist > 0.14f)
                    {
                        bladeMist.Simulate(dtStep, false, false, false);
                        var mp = new ParticleSystem.EmitParams
                        {
                            position = Vector3.Lerp(curBase, curTip, UnityEngine.Random.Range(0.55f, 0.95f)),
                            velocity = (-tang * 0.65f) + bladeOut * 0.45f + Vector3.up * 0.25f,
                            startSize = Mathf.Clamp(activeCharHeight * 0.15f, 0.25f, 0.65f) * UnityEngine.Random.Range(0.8f, 1.25f),
                            startLifetime = UnityEngine.Random.Range(0.20f, 0.36f),
                            startColor = new Color(0.84f, 0.82f, 0.78f, 0.28f)
                        };
                        bladeMist.Emit(mp, 1);
                    }
                }
            }
            lastEmittedTipWS = curTip;
            hasLastTip = true;

            RebuildMesh(fakeTime);
            UpdateWeaponEmission(fakeTime);
        }

        public void DestroyPreviewTrail()
        {
            if (trailGo != null) { DestroySmart(trailGo); trailGo = null; }
            if (trailMesh != null) { DestroySmart(trailMesh); trailMesh = null; }
        }

        void LateUpdate()
        {
            if (bladeBase == null || bladeTip == null || trailMesh == null) return;
            float now = Time.time;

            if (emitting)
                PushSlice(bladeBase.position, bladeTip.position, now);

            // 过期切片自动淡出清理
            while (sliceCount > 0 && now - ring[sliceCount - 1].birthTime > trailLifetime)
                sliceCount--;

            RebuildMesh(now);
            UpdateWeaponEmission(now);
        }

        void PushSlice(Vector3 bWS, Vector3 tWS, float now)
        {
            // 若和上一帧几乎重合则跳过，防停顿产生零面积尖刺
            if (sliceCount > 0 && (ring[0].tipWS - tWS).sqrMagnitude < 0.0012f)
            {
                ring[0].birthTime = now;
                return;
            }
            // 反向折回保护：若兵器急停折返（点积 < 0.18，如天兵二连斩换向），干净切断旧段重起新弧，彻底杜绝丑陋的尖锐 `<` 折角！
            if (sliceCount >= 2)
            {
                Vector3 prevDir = ring[0].tipWS - ring[1].tipWS;
                Vector3 curDir = tWS - ring[0].tipWS;
                if (prevDir.sqrMagnitude > 1e-5f && curDir.sqrMagnitude > 1e-5f)
                {
                    float cosA = Vector3.Dot(prevDir.normalized, curDir.normalized);
                    if (cosA < 0.18f)
                    {
                        sliceCount = 1;
                    }
                }
            }
            int limit = Mathf.Min(sliceCount, MaxSlices - 1);
            for (int i = limit; i > 0; i--)
                ring[i] = ring[i - 1];
            ring[0] = new Slice { baseWS = bWS, tipWS = tWS, birthTime = now };
            if (sliceCount < MaxSlices) sliceCount++;
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        /// <summary>
        /// 3A 写实气切刀风网格重建：
        /// - Catmull-Rom 样条平滑插值 + 真实弧长 UV2.y（跨兵器统一流体尺度）+ 实时刃尖线速度 UV2.x（慢挥自动隐去）；
        /// - 连续世界法线供 SlashAAA 着色器计算真实天光受光与掠射角柔化；
        /// - 气浪中段微幅离心外扩 + 尾段自然新月收窄，绝非僵硬发光灯管。
        /// </summary>
        void RebuildMesh(float now)
        {
            if (sliceCount < 2)
            {
                if (trailMr != null) trailMr.enabled = false;
                return;
            }
            if (trailMr != null) trailMr.enabled = true;

            // 1) 样条细分
            int n = 0;
            for (int i = 0; i < sliceCount - 1 && n < MaxPts - 1; i++)
            {
                int i0 = Mathf.Max(0, i - 1), i2 = i + 1, i3 = Mathf.Min(sliceCount - 1, i + 2);
                for (int s = 0; s < SubDiv && n < MaxPts - 1; s++)
                {
                    float t = s / (float)SubDiv;
                    ptBase[n] = CatmullRom(ring[i0].baseWS, ring[i].baseWS, ring[i2].baseWS, ring[i3].baseWS, t);
                    ptTip[n] = CatmullRom(ring[i0].tipWS, ring[i].tipWS, ring[i2].tipWS, ring[i3].tipWS, t);
                    ptBirth[n] = Mathf.Lerp(ring[i].birthTime, ring[i2].birthTime, t);
                    n++;
                }
            }
            ptBase[n] = ring[sliceCount - 1].baseWS;
            ptTip[n] = ring[sliceCount - 1].tipWS;
            ptBirth[n] = ring[sliceCount - 1].birthTime;
            n++;

            float cumArc = 0f;
            Vector3 prevNorm = Vector3.up;
            for (int j = 0; j < n; j++)
            {
                float k = j / (float)Mathf.Max(1, n - 1); // 0 = 刃口当前位置, 1 = 最旧尾端
                float age01 = Mathf.Clamp01((now - ptBirth[j]) / Mathf.Max(trailLifetime, 0.05f));
                float life = Mathf.Clamp01(1f - Mathf.Max(age01 * 0.96f, k * 0.90f));

                // 累计弧长 + 局部切线与刃尖速率
                Vector3 tang;
                float segSpeed;
                if (j == 0)
                {
                    tang = ptTip[0] - ptTip[1];
                    float dt = Mathf.Max(ptBirth[0] - ptBirth[1], 0.004f);
                    segSpeed = tang.magnitude / dt;
                }
                else
                {
                    Vector3 dPrev = ptTip[j - 1] - ptTip[j];
                    cumArc += dPrev.magnitude;
                    float dt = Mathf.Max(ptBirth[j - 1] - ptBirth[j], 0.004f);
                    segSpeed = dPrev.magnitude / dt;
                    tang = (j < n - 1) ? (ptTip[j - 1] - ptTip[j + 1]) : dPrev;
                }
                if (tang.sqrMagnitude < 1e-6f) tang = Vector3.forward;
                tang.Normalize();

                // 兵器越长参考速度略高；低于 2.2m/s 的慢抬手自动淡出
                float refSpeed = Mathf.Lerp(9.5f, 18.0f, Mathf.Clamp01((activeCharHeight - 1.8f) / 3.0f));
                float speed01 = Mathf.SmoothStep(0.12f, 0.95f, segSpeed / refSpeed);

                // 弯折角抑制：即便样条内部出现急转也自动柔化淡出，杜绝折纸角
                float bendFade = 1f;
                if (j > 0 && j < n - 1)
                {
                    Vector3 dA = (ptTip[j - 1] - ptTip[j]).normalized;
                    Vector3 dB = (ptTip[j] - ptTip[j + 1]).normalized;
                    bendFade = Mathf.SmoothStep(-0.1f, 0.65f, Vector3.Dot(dA, dB));
                }

                // 离心气浪微幅外扩 + 尾段向刃尖收束成自然新月气尾
                Vector3 bladeVec = ptTip[j] - ptBase[j];
                float bladeLen = bladeVec.magnitude;
                Vector3 bladeDir = bladeLen > 1e-4f ? (bladeVec / bladeLen) : Vector3.up;
                float swell = Mathf.Sin(k * Mathf.PI) * 0.14f * bladeLen * (0.4f + 0.6f * speed01);
                float innerShrink = Mathf.Clamp01(0.05f + 0.34f * age01 + 0.18f * k);
                Vector3 tip = ptTip[j] + bladeDir * swell;
                Vector3 baseP = Vector3.Lerp(ptBase[j], ptTip[j], innerShrink);

                // 一致平滑法线（避免双面反转导致光照跳变）
                Vector3 norm = Vector3.Cross(tang, bladeDir);
                if (norm.sqrMagnitude < 1e-5f) norm = prevNorm;
                else norm.Normalize();
                if (j > 0 && Vector3.Dot(norm, prevNorm) < 0f) norm = -norm;
                prevNorm = norm;

                float alpha = Mathf.Pow(life, 1.12f) * bendFade;
                Color c = Color.Lerp(trailDeepColor, trailColor, Mathf.Clamp01(life * 1.25f));

                verts[j * 2] = baseP;
                verts[j * 2 + 1] = tip;
                norms[j * 2] = norm;
                norms[j * 2 + 1] = norm;
                uvs[j * 2] = new Vector2(k, 0f);
                uvs[j * 2 + 1] = new Vector2(k, 1f);
                uvs2[j * 2] = new Vector2(speed01, cumArc);
                uvs2[j * 2 + 1] = new Vector2(speed01, cumArc);
                cols[j * 2] = new Color(c.r, c.g, c.b, alpha);
                cols[j * 2 + 1] = new Color(c.r, c.g, c.b, alpha);
            }

            // 退化未使用顶点
            Vector3 last = verts[(n - 1) * 2 + 1];
            for (int j = n; j < MaxPts; j++)
            {
                verts[j * 2] = last; verts[j * 2 + 1] = last;
                norms[j * 2] = prevNorm; norms[j * 2 + 1] = prevNorm;
                uvs[j * 2] = new Vector2(1f, 0f); uvs[j * 2 + 1] = new Vector2(1f, 1f);
                uvs2[j * 2] = Vector2.zero; uvs2[j * 2 + 1] = Vector2.zero;
                cols[j * 2] = Color.clear; cols[j * 2 + 1] = Color.clear;
            }

            trailMesh.vertices = verts;
            trailMesh.normals = norms;
            trailMesh.uv = uvs;
            trailMesh.uv2 = uvs2;
            trailMesh.colors = cols;
            if (trailMesh.subMeshCount != 3) trailMesh.subMeshCount = 3;
            trailMesh.SetTriangles(trisBody, 0, false);
            trailMesh.SetTriangles(trisBody, 1, false);
            trailMesh.SetTriangles(trisBody, 2, false);
            trailMesh.RecalculateBounds();
        }

        void UpdateWeaponEmission(float now)
        {
            if (weaponRenderers == null || weaponMpb == null) return;
            float pulse = 0.72f + 0.28f * Mathf.Sin(now * 16f);
            Color emis = Color.black;
            Color runeEmis = Color.black;
            if (phaseIgnition >= 3)
            {
                float p3 = 0.85f + 0.30f * Mathf.Sin(now * 22f);
                runeEmis = new Color(3.4f, 2.05f, 0.55f, 1f) * p3;
                if (Application.isPlaying && now >= nextPhaseEmberAt && bladeEmbers != null)
                {
                    nextPhaseEmberAt = now + 0.14f;
                    bladeEmbers.Emit(3);
                }
            }
            else if (phaseIgnition == 2)
            {
                float p2 = 0.80f + 0.25f * Mathf.Sin(now * 14f);
                runeEmis = new Color(2.4f, 1.15f, 0.22f, 1f) * p2;
                if (Application.isPlaying && now >= nextPhaseEmberAt && bladeEmbers != null)
                {
                    nextPhaseEmberAt = now + 0.26f;
                    bladeEmbers.Emit(2);
                }
            }

            if (brokenAxeActive)
            {
                // 克制的灼热青铜裂纹微光（绝不压平斧面 2K 写实青铜浮雕贴图！）
                emis = new Color(0.42f, 0.21f, 0.06f) * (0.65f + 0.35f * Mathf.Sin(now * 26f));
                if (Application.isPlaying && now >= nextBrokenSparkAt)
                {
                    nextBrokenSparkAt = now + 0.28f;
                    if (bladeEmbers != null) bladeEmbers.Emit(4);
                    else Vfx.HitSpark(GetBladeCenterWS(), InkGoldUI.GoldBright, 5, 2.2f);
                }
            }
            else if (chargeGlow01 > 0.02f)
            {
                emis = chargeGlowColor * (chargeGlow01 * pulse);
                runeEmis = Color.Lerp(runeEmis, new Color(3.8f, 2.3f, 0.65f, 1f), chargeGlow01);
            }

            for (int i = 0; i < weaponRenderers.Length; i++)
            {
                var r = weaponRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(weaponMpb);
                weaponMpb.SetColor(PropEmissionColor, emis);
                weaponMpb.SetColor(PropEmissionMapColor, runeEmis);
                r.SetPropertyBlock(weaponMpb);
                var sm = r.sharedMaterial;
                if (sm != null && (emis.maxColorComponent > 0.01f || runeEmis.maxColorComponent > 0.01f))
                    sm.EnableKeyword("_EMISSION");
            }
        }

        static void EnsureSlashTexture()
        {
            if (slashTex != null) return;
            int W = 128, H = 128;
            slashTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (float)y / (H - 1); // 0 = base, 1 = razor tip
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / (W - 1); // 0 = leading edge, 1 = faded tail
                    float lead = Mathf.Pow(1f - u, 1.32f);
                    float edge = Mathf.SmoothStep(0.04f, 0.85f, v) * (1f - Mathf.SmoothStep(0.92f, 1.0f, v));
                    // 书法飞白水墨笔触噪波（多层高频丝缕，模拟黑神话写意刀风！）
                    float brush1 = 0.65f + 0.35f * Mathf.Sin(v * 42f + u * 12f + Mathf.Sin(v * 15f) * 2.2f);
                    float brush2 = 0.72f + 0.28f * Mathf.Cos(v * 78f - u * 19f);
                    float brushMask = Mathf.Lerp(brush1 * brush2, 1f, Mathf.Exp(-u * 5f));
                    float razorHot = Mathf.Exp(-Mathf.Pow((v - 0.86f) * 10.5f, 2f)) * Mathf.Pow(1f - u, 1.15f);
                    float innerCore = Mathf.Exp(-Mathf.Pow((v - 0.56f) * 4.5f, 2f)) * lead * 0.48f;
                    float a = Mathf.Clamp01((lead * edge * brushMask + innerCore) * 0.92f + razorHot * 0.88f);
                    float bright = Mathf.Lerp(0.70f, 1.48f, razorHot);
                    px[y * W + x] = new Color(bright, bright * 0.96f, bright * 0.86f, a);
                }
            }
            slashTex.SetPixels(px);
            slashTex.Apply();
        }
    }
}
