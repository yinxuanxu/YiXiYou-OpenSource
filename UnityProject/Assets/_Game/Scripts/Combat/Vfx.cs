using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 程序化战斗特效：命中火花、扩散冲击环、突进刀光。
    /// 全部用代码生成的网格 + 叠加混合材质，不依赖美术资源。
    /// </summary>
    public static class Vfx
    {
        static Material additiveMat;
        static Mesh ringMesh;
        static Mesh arcMesh;
        static Texture2D smashCrackTex;
        static Texture2D smashRingTex;
        static Texture2D smashDustTex;
        static Texture2D smashFlashTex;
        static Shader softSmokeShader;
        static Shader softAdditiveShader;

        static Material Mat()
        {
            if (additiveMat != null) return additiveMat;
            additiveMat = RuntimeMaterials.CreateUrpParticleMaterial(Color.white, additive: true);
            return additiveMat;
        }

        public static TrailRenderer CreateStaffTrail(Transform shaft, Vector3 localTip, float length)
        {
            var tip = new GameObject("Staff swing trail");
            tip.transform.SetParent(shaft, false);
            tip.transform.localPosition = localTip;
            var trail = tip.AddComponent<TrailRenderer>();
            trail.emitting = false;
            trail.sharedMaterial = Mat();
            trail.time = 0.09f;
            trail.minVertexDistance = length * 0.012f;
            trail.startWidth = length * 0.042f;
            trail.endWidth = 0f;
            // 克制乌金暗刃尾迹，告别霓虹亮橙纸片
            trail.startColor = new Color(0.88f, 0.68f, 0.30f, 0.68f);
            trail.endColor = new Color(0.14f, 0.12f, 0.10f, 0f);
            trail.numCapVertices = 3;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            return trail;
        }

        public static void ApplyColor(Material m, Color color)
        {
            // 不同 shader 用不同属性名，全都设一遍，保证颜色生效
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", color);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.color = color;
        }

        static void SetupRenderer(GameObject go, Color color)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            var m = new Material(Mat());
            ApplyColor(m, color);
            mr.material = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>命中火花：优先走 3A 写实重力弹跳铁火星 + 贴地扬尘，未加载时优雅回退。</summary>
        public static void HitSpark(Vector3 pos, Color color, int count = 6, float speed = 3.5f)
        {
            int tier = count >= 14 ? 2 : (count >= 9 ? 1 : 0);
            if (Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnStaffImpact3A(pos, Vector3.up, tier) != null)
                return;

            var root = new GameObject("VfxHit");
            root.transform.position = pos;
            var fx = root.AddComponent<AutoDestroy>();
            fx.life = 0.35f;

            for (int i = 0; i < count; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "spark";
                Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, false);
                q.transform.localScale = Vector3.one * Random.Range(0.06f, 0.13f);
                SetupRenderer(q, color);
                var d = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized;
                var dir = new Vector3(d.x, Random.Range(0.2f, 1f), d.y).normalized;
                fx.Add(q.transform, dir * speed * Random.Range(0.6f, 1.2f), 0.3f);
                q.transform.rotation = Quaternion.LookRotation(Camera.main != null ? Camera.main.transform.forward : Vector3.forward);
            }
        }

        /// <summary>扩散冲击环：贴地/贴身的圆环，快速放大并淡出。</summary>
        public static void RingBurst(Vector3 pos, float startRadius, float endRadius, Color color, float life = 0.45f, bool flat = true)
        {
            var go = new GameObject("VfxRing");
            go.transform.position = pos + Vector3.up * (flat ? 0.06f : 0f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetRingMesh();
            SetupRenderer(go, color);
            if (flat) go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var fx = go.AddComponent<AutoDestroy>();
            fx.life = life;
            fx.scaleFrom = startRadius;
            fx.scaleTo = endRadius;
        }

        /// <summary>突进刀光：一段圆弧，随冲刺快速划过并淡出。</summary>
        public static void SlashArc(Vector3 pos, Vector3 forward, Color color, float radius = 1.6f, float life = 0.28f)
        {
            var go = new GameObject("VfxSlash");
            go.transform.position = pos + Vector3.up * 1.0f;
            go.transform.rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, -60f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetArcMesh();
            SetupRenderer(go, color);

            var fx = go.AddComponent<AutoDestroy>();
            fx.life = life;
            fx.scaleFrom = radius;
            fx.scaleTo = radius * 1.35f;
            fx.spinSpeed = 180f;
        }

        /// <summary>火焰拖尾：沿冲刺路径留下一串火苗面片。</summary>
        public static void FireTrail(Vector3 pos, Color color, int count = 3)
        {
            var root = new GameObject("VfxFire");
            root.transform.position = pos;
            var fx = root.AddComponent<AutoDestroy>();
            fx.life = 0.45f;

            for (int i = 0; i < count; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.1f, 0.5f), Random.Range(-0.2f, 0.2f));
                q.transform.localScale = Vector3.one * Random.Range(0.35f, 0.75f);
                SetupRenderer(q, color);
                if (Camera.main != null) q.transform.rotation = Camera.main.transform.rotation;
                fx.Add(q.transform, Vector3.up * Random.Range(0.6f, 1.4f), 0.4f);
            }
        }

        /// <summary>火眼金睛：双眼位置的红色光斑 + 一道短光柱。</summary>
        public static void EyeFlash(Vector3 pos, Vector3 forward, Color color)
        {
            var root = new GameObject("VfxEye");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            var fx = root.AddComponent<AutoDestroy>();
            fx.life = 0.4f;

            // 双眼光斑
            for (int s = -1; s <= 1; s += 2)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = new Vector3(s * 0.11f, 0f, 0.02f);
                q.transform.localScale = Vector3.one * 0.22f;
                SetupRenderer(q, color);
            }

            // 前方光柱
            var beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 0f, 1.6f);
            beam.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            beam.transform.localScale = new Vector3(0.55f, 3.2f, 1f);
            SetupRenderer(beam, new Color(color.r, color.g, color.b, 0.55f));
        }

        static Texture2D LoadVfxTex(ref Texture2D cache, string resourceName)
        {
            if (cache == null) cache = Resources.Load<Texture2D>("Vfx/" + resourceName);
            return cache;
        }

        static Shader GetSoftSmokeShader()
        {
            if (softSmokeShader == null)
                softSmokeShader = RuntimeMaterials.PreferredSmokeParticleShader;
            return softSmokeShader;
        }

        static Shader GetSoftAdditiveShader()
        {
            if (softAdditiveShader == null)
                softAdditiveShader = RuntimeMaterials.PreferredAdditiveParticleShader;
            return softAdditiveShader;
        }

        static Material CreateTexturedMat(Shader shader, Texture2D tex, Color color, float intensityOrBoost = 1f)
        {
            var m = new Material(shader != null ? shader : RuntimeMaterials.UrpParticlesUnlitShader);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            ApplyColor(m, color);
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", intensityOrBoost);
            if (m.HasProperty("_AlphaBoost")) m.SetFloat("_AlphaBoost", intensityOrBoost);
            return m;
        }

        /// <summary>
        /// 克制、凝实的普攻第5段下砸重击特效：贴合斜坡的碎石裂纹、笔触金环、贴地烟尘、碎石块、瞬时核心闪光与火星。
        /// </summary>
        public static void HeavySmash(Vector3 groundPoint, Vector3 groundNormal, float radius = 2.0f)
        {
            Vector3 normal = groundNormal.sqrMagnitude > 0.001f ? groundNormal.normalized : Vector3.up;
            float r = Mathf.Clamp(radius, 1.4f, 2.4f);
            float randomYaw = Random.Range(0f, 360f);

            var root = new GameObject("HeavySmashVfx");
            root.transform.position = groundPoint;
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);

            var ctrl = root.AddComponent<HeavySmashController>();
            ctrl.totalLife = 0.75f;
            ctrl.groundNormal = normal;

            // 1. 贴合斜坡的碎石裂纹贴花
            var crackGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            crackGo.name = "CrackDecal";
            Object.Destroy(crackGo.GetComponent<Collider>());
            crackGo.transform.SetParent(root.transform, false);
            crackGo.transform.localPosition = new Vector3(0f, 0.032f, 0f);
            crackGo.transform.localRotation = Quaternion.Euler(90f, randomYaw, 0f);
            var crackMat = CreateTexturedMat(GetSoftSmokeShader(), LoadVfxTex(ref smashCrackTex, "SmashCrack"),
                                             new Color(1f, 0.98f, 0.95f, 0.88f), 1.0f);
            var crackMr = crackGo.GetComponent<MeshRenderer>();
            crackMr.sharedMaterial = crackMat;
            crackMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            crackMr.receiveShadows = false;
            ctrl.crackTr = crackGo.transform;
            ctrl.crackMat = crackMat;
            ctrl.crackTargetScale = r * 1.45f;
            ctrl.crackBaseColor = new Color(1f, 0.98f, 0.95f, 0.88f);
            ctrl.TrackMaterial(crackMat);

            // 2. 柔和笔触金色冲击环
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "ShockwaveRing";
            Object.Destroy(ringGo.GetComponent<Collider>());
            ringGo.transform.SetParent(root.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, randomYaw + 37f, 0f);
            var ringMat = CreateTexturedMat(GetSoftAdditiveShader(), LoadVfxTex(ref smashRingTex, "SmashRing"),
                                            new Color(1f, 0.78f, 0.34f, 0.72f), 1.15f);
            var ringMr = ringGo.GetComponent<MeshRenderer>();
            ringMr.sharedMaterial = ringMat;
            ringMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringMr.receiveShadows = false;
            ctrl.ringTr = ringGo.transform;
            ctrl.ringMat = ringMat;
            ctrl.ringEndScale = r * 2.15f;
            ctrl.ringBaseColor = new Color(1f, 0.78f, 0.34f, 0.72f);
            ctrl.TrackMaterial(ringMat);

            // 3. 贴地石尘气浪 (12颗柔和烟尘)
            var dustGo = new GameObject("DustRing");
            dustGo.transform.SetParent(root.transform, false);
            dustGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var dustPs = dustGo.AddComponent<ParticleSystem>();
            dustPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var dustMain = dustPs.main;
            dustMain.simulationSpace = ParticleSystemSimulationSpace.World;
            dustMain.playOnAwake = false;
            dustMain.loop = false;
            dustMain.duration = 0.6f;
            dustMain.startLifetime = new ParticleSystem.MinMaxCurve(0.34f, 0.52f);
            dustMain.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.9f);
            dustMain.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.68f);
            dustMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            dustMain.startColor = new Color(0.86f, 0.80f, 0.71f, 0.44f);
            var dustEm = dustPs.emission;
            dustEm.enabled = false;
            var dustShape = dustPs.shape;
            dustShape.enabled = true;
            dustShape.shapeType = ParticleSystemShapeType.Circle;
            dustShape.radius = 0.22f;
            dustShape.rotation = new Vector3(-90f, 0f, 0f);
            var dustLim = dustPs.limitVelocityOverLifetime;
            dustLim.enabled = true;
            dustLim.dampen = 0.22f;
            dustLim.limit = 0.5f;
            var dustSize = dustPs.sizeOverLifetime;
            dustSize.enabled = true;
            dustSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.75f), new Keyframe(1f, 1.45f)));
            var dustCol = dustPs.colorOverLifetime;
            dustCol.enabled = true;
            var dustGrad = new Gradient();
            dustGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0f, 1f) });
            dustCol.color = dustGrad;
            var dustPr = dustGo.GetComponent<ParticleSystemRenderer>();
            var dustMat = CreateTexturedMat(GetSoftSmokeShader(), LoadVfxTex(ref smashDustTex, "SmashDust"),
                                            Color.white, 0.95f);
            dustPr.sharedMaterial = dustMat;
            dustPr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dustPr.receiveShadows = false;
            ctrl.TrackMaterial(dustMat);
            dustPs.Emit(12);

            // 4. 小型石块碎屑 (6块风化灰石，原生 URP 14 Lit)
            var debrisMat = RuntimeMaterials.CreateInstanceLit(new Color(0.42f, 0.39f, 0.35f, 1f), smoothness: 0.10f, metallic: 0f);
            ctrl.TrackMaterial(debrisMat);

            int debrisCount = 6;
            for (int i = 0; i < debrisCount; i++)
            {
                var chip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chip.name = "StoneChip";
                Object.Destroy(chip.GetComponent<Collider>());
                chip.transform.SetParent(root.transform, false);
                float ang = (Mathf.PI * 2f * i) / debrisCount + Random.Range(-0.35f, 0.35f);
                Vector3 localRadial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                chip.transform.localPosition = localRadial * Random.Range(0.10f, 0.28f) + Vector3.up * 0.05f;
                chip.transform.localRotation = Random.rotation;
                Vector3 chipScale = new Vector3(
                    Random.Range(0.05f, 0.11f),
                    Random.Range(0.035f, 0.08f),
                    Random.Range(0.05f, 0.11f));
                chip.transform.localScale = chipScale;
                var chipMr = chip.GetComponent<MeshRenderer>();
                chipMr.sharedMaterial = debrisMat;
                chipMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                chipMr.receiveShadows = false;

                Vector3 worldRadial = root.transform.TransformDirection(localRadial);
                Vector3 vel = worldRadial * Random.Range(1.2f, 2.6f) + normal * Random.Range(2.6f, 4.4f);
                Vector3 spin = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized
                               * Random.Range(360f, 720f);
                ctrl.AddDebris(chip.transform, vel, spin, chipScale, Random.Range(0.42f, 0.52f));
            }

            // 5. 瞬时杖尖核心闪光 + 紧凑金色火星
            var flashGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flashGo.name = "CoreFlash";
            Object.Destroy(flashGo.GetComponent<Collider>());
            flashGo.transform.SetParent(root.transform, false);
            flashGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            var flashMat = CreateTexturedMat(GetSoftAdditiveShader(), LoadVfxTex(ref smashFlashTex, "SmashFlash"),
                                             new Color(1f, 0.90f, 0.62f, 0.85f), 1.35f);
            var flashMr = flashGo.GetComponent<MeshRenderer>();
            flashMr.sharedMaterial = flashMat;
            flashMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flashMr.receiveShadows = false;
            ctrl.flashTr = flashGo.transform;
            ctrl.flashMat = flashMat;
            ctrl.flashBaseColor = new Color(1f, 0.90f, 0.62f, 0.85f);
            ctrl.TrackMaterial(flashMat);

            var sparkGo = new GameObject("Sparks");
            sparkGo.transform.SetParent(root.transform, false);
            sparkGo.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            sparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sparkMain = sparkPs.main;
            sparkMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sparkMain.playOnAwake = false;
            sparkMain.loop = false;
            sparkMain.duration = 0.4f;
            sparkMain.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
            sparkMain.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 5.2f);
            sparkMain.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
            sparkMain.gravityModifier = 1.2f;
            sparkMain.startColor = new Color(1f, 0.82f, 0.38f, 0.9f);
            var sparkEm = sparkPs.emission;
            sparkEm.enabled = false;
            var sparkShape = sparkPs.shape;
            sparkShape.enabled = true;
            sparkShape.shapeType = ParticleSystemShapeType.Hemisphere;
            sparkShape.radius = 0.15f;
            sparkShape.rotation = new Vector3(-90f, 0f, 0f);
            var sparkCol = sparkPs.colorOverLifetime;
            sparkCol.enabled = true;
            var sparkGrad = new Gradient();
            sparkGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.65f, 0.2f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            sparkCol.color = sparkGrad;
            var sparkPr = sparkGo.GetComponent<ParticleSystemRenderer>();
            sparkPr.renderMode = ParticleSystemRenderMode.Stretch;
            sparkPr.lengthScale = 2.4f;
            sparkPr.velocityScale = 0.04f;
            var sparkMat = CreateTexturedMat(GetSoftAdditiveShader(), LoadVfxTex(ref smashFlashTex, "SmashFlash"),
                                             Color.white, 1.3f);
            sparkPr.sharedMaterial = sparkMat;
            sparkPr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sparkPr.receiveShadows = false;
            ctrl.TrackMaterial(sparkMat);
            sparkPs.Emit(9);

            ctrl.Step(0f);
        }

        /// <summary>极限闪避爆发：克制的金青色扩散环 + 核心星芒 + 10 颗金色光尘。</summary>
        public static void PerfectDodgeBurst(Vector3 pos)
        {
            var root = new GameObject("PerfectDodgeVfx");
            root.transform.position = pos + Vector3.up * 0.9f;
            var ctrl = root.AddComponent<HeavySmashController>();
            ctrl.totalLife = 0.38f;

            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ringGo.name = "DodgeRing";
            Object.Destroy(ringGo.GetComponent<Collider>());
            ringGo.transform.SetParent(root.transform, false);
            ringGo.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            var ringMat = CreateTexturedMat(GetSoftAdditiveShader(), LoadVfxTex(ref smashRingTex, "SmashRing"),
                                            new Color(1f, 0.86f, 0.42f, 0.78f), 1.25f);
            var ringMr = ringGo.GetComponent<MeshRenderer>();
            ringMr.sharedMaterial = ringMat;
            ringMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringMr.receiveShadows = false;
            ctrl.ringTr = ringGo.transform;
            ctrl.ringMat = ringMat;
            ctrl.ringEndScale = 2.4f;
            ctrl.ringBaseColor = new Color(1f, 0.86f, 0.42f, 0.78f);
            ctrl.TrackMaterial(ringMat);

            var flashGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flashGo.name = "DodgeFlash";
            Object.Destroy(flashGo.GetComponent<Collider>());
            flashGo.transform.SetParent(root.transform, false);
            var flashMat = CreateTexturedMat(GetSoftAdditiveShader(), LoadVfxTex(ref smashFlashTex, "SmashFlash"),
                                             new Color(0.85f, 0.96f, 1f, 0.85f), 1.35f);
            var flashMr = flashGo.GetComponent<MeshRenderer>();
            flashMr.sharedMaterial = flashMat;
            flashMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flashMr.receiveShadows = false;
            ctrl.flashTr = flashGo.transform;
            ctrl.flashMat = flashMat;
            ctrl.flashBaseColor = new Color(0.85f, 0.96f, 1f, 0.85f);
            ctrl.TrackMaterial(flashMat);

            var motesGo = new GameObject("DodgeMotes");
            motesGo.transform.SetParent(root.transform, false);
            var ps = motesGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.35f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
            main.startColor = new Color(1f, 0.86f, 0.42f, 0.92f);
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.92f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = motesGo.GetComponent<ParticleSystemRenderer>();
            var moteMat = CreateTexturedMat(GetSoftAdditiveShader(), LoadVfxTex(ref smashFlashTex, "SmashFlash"),
                                            Color.white, 1.3f);
            pr.sharedMaterial = moteMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ctrl.TrackMaterial(moteMat);
            ps.Emit(10);

            ctrl.Step(0f);
        }

        static bool IsAfterimageMicroDetailMesh(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("Hair_Cards", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("HairCard", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Eyelash", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Cornea", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Iris", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Teeth", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Tongue", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Oral", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("InnerScalp", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Whisker", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>从当前启用的主体网格生成全身残影，跳过隐藏旧骨架与纯碎发卡片，避免闪避飘出“假发残影”。</summary>
        public static void SpawnActiveAfterimage(Transform root, Color color, float life = 0.38f)
        {
            if (root == null) return;
            var allActive = new List<SkinnedMeshRenderer>(16);
            var bodyParts = new List<SkinnedMeshRenderer>(16);
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!smr.enabled || smr.forceRenderingOff || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null)
                    continue;
                allActive.Add(smr);
                if (!IsAfterimageMicroDetailMesh(smr.name))
                    bodyParts.Add(smr);
            }

            if (bodyParts.Count > 1)
            {
                Afterimage.SpawnComposite(root, bodyParts, color, life);
                return;
            }

            if (bodyParts.Count == 1)
            {
                Afterimage.Spawn(bodyParts[0], color, life);
                return;
            }

            SkinnedMeshRenderer best = null;
            int bestVerts = -1;
            for (int i = 0; i < allActive.Count; i++)
            {
                int vc = allActive[i].sharedMesh.vertexCount;
                if (vc > bestVerts)
                {
                    bestVerts = vc;
                    best = allActive[i];
                }
            }
            if (best != null) Afterimage.Spawn(best, color, life);
        }

        // ---------- 网格 ----------
        static Mesh GetRingMesh()
        {
            if (ringMesh != null) return ringMesh;
            const int seg = 48;
            float inner = 0.82f, outer = 1f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                verts.Add(new Vector3(cos * inner, sin * inner, 0f));
                verts.Add(new Vector3(cos * outer, sin * outer, 0f));
            }
            for (int i = 0; i < seg; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }
            ringMesh = new Mesh();
            ringMesh.name = "VfxRing";
            ringMesh.SetVertices(verts);
            ringMesh.SetTriangles(tris, 0);
            ringMesh.RecalculateNormals();
            return ringMesh;
        }

        static Mesh GetArcMesh()
        {
            if (arcMesh != null) return arcMesh;
            const int seg = 24;
            float span = Mathf.PI * 0.8f;      // 144°
            float inner = 0.25f, outer = 1f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = -span * 0.5f + span * (i / (float)seg);
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                // 中段更薄，两端稍宽，做成刀光形状
                float w = Mathf.Sin(i / (float)seg * Mathf.PI);
                float inn = Mathf.Lerp(inner * 2.2f, inner, w);
                verts.Add(new Vector3(cos * inn, sin * inn, 0f));
                verts.Add(new Vector3(cos * outer, sin * outer, 0f));
            }
            for (int i = 0; i < seg; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }
            arcMesh = new Mesh();
            arcMesh.name = "VfxArc";
            arcMesh.SetVertices(verts);
            arcMesh.SetTriangles(tris, 0);
            arcMesh.RecalculateNormals();
            return arcMesh;
        }
    }
}
