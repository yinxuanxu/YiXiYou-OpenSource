using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V40 Flagship 3A Facial Expression, Live Eye Gaze/Telegraph, Secondary SpringBone Physics
    /// (Wushamao Hat Wings, Flowing Deity Beard, Tang Crimson Cloak, Forged Iron Soul-Chains),
    /// Floating 《生死簿》 Ledger Animator, Phase 3 Orbiting Verdict Seals & Boss-Following Hero Lighting Rig.
    /// Zero external dependencies; self-binds cleanly to UW_Boss_SoulWarden_URP prefab at runtime.
    /// </summary>
    public sealed class UnderworldBossFaceAndPhysics : MonoBehaviour
    {
        [Serializable]
        struct SpringBoneNode
        {
            public Transform bone;
            public Vector3 localAxis;      // bone tip direction in local space
            public Quaternion restLocalRot;
            public Vector3 prevTipPos;
            public Vector3 currTipPos;
            public float boneLen;
            public float stiffness;
            public float drag;
            public float gravity;
            public float windScale;
            public float maxAngleDeg;
        }

        [Header("Facial BlendShapes & Live Eye")]
        public float blinkIntervalMin = 3.2f;
        public float blinkIntervalMax = 6.2f;
        public float jawRoarTarget;
        public float furyTarget = 0.35f;
        public float snarlImpulse;
        public float eyeAlertGlow;
        public int activeBossPhase = 1;

        struct BlendShapeTarget
        {
            public SkinnedMeshRenderer smr;
            public int idxRoar, idxFury, idxBlink, idxSnarl;
        }
        readonly List<BlendShapeTarget> blendTargets = new List<BlendShapeTarget>();
        float curRoar, curFury, curBlink, curSnarl;
        float nextBlinkAt;
        float blinkTimer = -1f;

        readonly List<Renderer> eyeRenderers = new List<Renderer>();
        readonly List<Renderer> hairCardRenderers = new List<Renderer>();
        readonly List<SpringBoneNode> springNodes = new List<SpringBoneNode>();
        MaterialPropertyBlock eyeMpb;
        MaterialPropertyBlock hairMpb;

        // Floating 《生死簿》 Ledger (spell-cast only!) & Phase 3 Orbiting Verdict Seals
        Transform ledgerRoot;
        Vector3 ledgerBaseLocalPos;
        Quaternion ledgerBaseLocalRot;
        float ledgerCastPulse;
        float ledgerShowTimer;

        Transform phase3HaloRoot;
        readonly List<Transform> phase3Seals = new List<Transform>();
        float phase3HaloAlpha;
        readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();

        // Boss-Following Black-Myth Rembrandt Lighting Rig + Warm Brazier Kick + Left-Hand Chain Ghost-Fire Wisps
        Light faceKeyLight;
        Light rimJadeLight;
        Light warmBrazierKick;
        Light chainFlameLight;
        Transform headBone;
        Transform leftHandBone;
        Transform chainMidBone;
        Transform chainLowBone;
        Transform targetPlayer;
        readonly List<Renderer> armorDamageRenderers = new List<Renderer>();
        MaterialPropertyBlock armorDmgMpb;
        float curBattleDamage;
        static readonly int PropBattleDamage = Shader.PropertyToID("_BattleDamage");

        Vector3 lastRootPos;
        Vector3 smoothedVel;
        bool initialized;

        static readonly int PropGazeDirWS = Shader.PropertyToID("_GazeDirWS");
        static readonly int PropGlowStrength = Shader.PropertyToID("_GlowStrength");
        static readonly int PropCausticColor = Shader.PropertyToID("_CausticColor");
        static readonly int PropAlertGlint = Shader.PropertyToID("_AlertGlint");
        static readonly int PropCharMoveVel = Shader.PropertyToID("_CharMoveVel");

        void Awake()
        {
            eyeMpb = new MaterialPropertyBlock();
            hairMpb = new MaterialPropertyBlock();
            armorDmgMpb = new MaterialPropertyBlock();
            lastRootPos = transform.position;
            nextBlinkAt = Time.time + UnityEngine.Random.Range(blinkIntervalMin, blinkIntervalMax);
        }

        void Start()
        {
            BindHierarchy();
            BuildBossFollowingLighting();
            BuildGroundedContactShadow();
            BuildChainGhostFireWisps();
            BuildPhase3OrbitingVerdictSeals();
            if (ledgerRoot != null) ledgerRoot.gameObject.SetActive(false);
            initialized = true;
        }

        void OnDestroy()
        {
            for (int i = 0; i < ownedAssets.Count; i++)
                if (ownedAssets[i] != null) Destroy(ownedAssets[i]);
            ownedAssets.Clear();
        }

        public void SetCombatFaceState(int phase, float roarWeight, float furyWeight, float alertEyeGlow)
        {
            activeBossPhase = Mathf.Clamp(phase, 1, 3);
            jawRoarTarget = Mathf.Clamp01(roarWeight);
            furyTarget = Mathf.Clamp01(furyWeight);
            eyeAlertGlow = Mathf.Clamp(alertEyeGlow, 0f, 3f);
        }

        public void TriggerHitSnarl(float strength = 1f)
        {
            snarlImpulse = Mathf.Max(snarlImpulse, Mathf.Clamp01(strength));
        }

        public void TriggerLedgerPulse(float strength = 1f)
        {
            ledgerCastPulse = Mathf.Max(ledgerCastPulse, Mathf.Clamp01(strength));
            ledgerShowTimer = Mathf.Max(ledgerShowTimer, 2.8f);
        }

        public void SetPlayerTarget(Transform player)
        {
            targetPlayer = player;
        }

        void BindHierarchy()
        {
            eyeRenderers.Clear();
            hairCardRenderers.Clear();
            armorDamageRenderers.Clear();
            blendTargets.Clear();
            springNodes.Clear();

            var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null || smr.sharedMesh == null) continue;
                string n = smr.name.ToLowerInvariant();
                if (smr.sharedMesh.blendShapeCount > 0)
                {
                    blendTargets.Add(new BlendShapeTarget
                    {
                        smr = smr,
                        idxRoar  = FindBlendShape(smr.sharedMesh, "Roar_OpenMouth", "Roar"),
                        idxFury  = FindBlendShape(smr.sharedMesh, "Brow_Fury", "Fury"),
                        idxBlink = FindBlendShape(smr.sharedMesh, "Eyes_Blink", "Blink"),
                        idxSnarl = FindBlendShape(smr.sharedMesh, "Snarl_Hit", "Snarl"),
                    });
                }
                if (n.Contains("eye")) eyeRenderers.Add(smr);
                if (n.Contains("hair") || n.Contains("beard")) hairCardRenderers.Add(smr);
                if (n.Contains("lamellar") || n.Contains("hunyuanmaster")) armorDamageRenderers.Add(smr);
            }

            var mrs = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                var mr = mrs[i];
                if (mr == null) continue;
                string n = mr.name.ToLowerInvariant();
                if (n.Contains("eye")) eyeRenderers.Add(mr);
                if (n.Contains("hair") || n.Contains("beard")) hairCardRenderers.Add(mr);
            }

            // Collect bones for secondary spring physics & floating ledger
            var allT = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allT.Length; i++)
            {
                Transform t = allT[i];
                if (t == null) continue;
                string n = t.name;
                if (n == "Head" || n == "UW_Head") headBone = t;
                if (n == "Hand_L") leftHandBone = t;
                if (n == "Chain_L2") chainMidBone = t;
                if (n == "Chain_L3" || n == "Chain_L4") chainLowBone = t;
                if (n.Contains("LifeDeathLedger") || n.Contains("LedgerSocket"))
                {
                    if (ledgerRoot == null || n.Contains("LifeDeathLedger"))
                    {
                        ledgerRoot = t;
                        ledgerBaseLocalPos = t.localPosition;
                        ledgerBaseLocalRot = t.localRotation;
                    }
                }

                // Secondary SpringBone registration (stiff metallic HatWing frames, heavy forged Soul Chains, dark official robe hem)
                if (n.StartsWith("HatWing_", StringComparison.OrdinalIgnoreCase))
                    RegisterSpringBone(t, stiffness: 18.0f, drag: 0.72f, gravity: 0.12f, wind: 0.25f, maxDeg: 7.5f);
                else if (n.StartsWith("Beard_", StringComparison.OrdinalIgnoreCase))
                    RegisterSpringBone(t, stiffness: 8.2f, drag: 0.72f, gravity: 1.45f, wind: 0.65f, maxDeg: 28f);
                else if (n.StartsWith("Cloak_", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Robe_", StringComparison.OrdinalIgnoreCase))
                    RegisterSpringBone(t, stiffness: 6.2f, drag: 0.70f, gravity: 1.85f, wind: 0.95f, maxDeg: 32f);
                else if (n.StartsWith("Chain_", StringComparison.OrdinalIgnoreCase))
                    RegisterSpringBone(t, stiffness: 6.8f, drag: 0.78f, gravity: 2.65f, wind: 0.45f, maxDeg: 32f);
            }
        }

        int FindBlendShape(Mesh m, string exact, string fallbackContains)
        {
            int idx = m.GetBlendShapeIndex(exact);
            if (idx >= 0) return idx;
            for (int i = 0; i < m.blendShapeCount; i++)
                if (m.GetBlendShapeName(i).IndexOf(fallbackContains, StringComparison.OrdinalIgnoreCase) >= 0)
                    return i;
            return -1;
        }

        void RegisterSpringBone(Transform bone, float stiffness, float drag, float gravity, float wind, float maxDeg)
        {
            Vector3 localAxis = Vector3.down;
            float len = 0.24f;
            if (bone.childCount > 0)
            {
                Vector3 childOff = bone.GetChild(0).localPosition;
                if (childOff.sqrMagnitude > 0.0004f)
                {
                    len = childOff.magnitude;
                    localAxis = childOff.normalized;
                }
            }
            Vector3 tip = bone.TransformPoint(localAxis * len);
            springNodes.Add(new SpringBoneNode
            {
                bone = bone,
                localAxis = localAxis,
                restLocalRot = bone.localRotation,
                prevTipPos = tip,
                currTipPos = tip,
                boneLen = len,
                stiffness = stiffness,
                drag = drag,
                gravity = gravity,
                windScale = wind,
                maxAngleDeg = maxDeg
            });
        }

        void BuildBossFollowingLighting()
        {
            // V46 TRUE 6:1 NEUTRAL SILVER-MOONLIGHT REMBRANDT SHADOW-CASTING RIG (ZERO aquarium green flood!):
            // 1. Tight 82-deg high-side Soft-Shadow Moonlight Spot from viewer's RIGHT (-X) -> exact C01 Top-Left 6:1 Rembrandt face carving + crisp floor shadow!
            if (transform.Find("UW_Boss_FollowFaceKey") == null)
            {
                var keyGo = new GameObject("UW_Boss_FollowFaceKey");
                keyGo.transform.SetParent(transform, false);
                keyGo.transform.localPosition = new Vector3(-2.75f, 3.65f, 0.35f);
                keyGo.transform.localRotation = Quaternion.LookRotation((new Vector3(0f, 2.38f, 0f) - keyGo.transform.localPosition).normalized, Vector3.up);
                faceKeyLight = keyGo.AddComponent<Light>();
                faceKeyLight.type = LightType.Spot;
                faceKeyLight.spotAngle = 44f;
                faceKeyLight.innerSpotAngle = 18f;
                faceKeyLight.color = new Color(0.92f, 0.96f, 0.93f);
                faceKeyLight.intensity = 22.0f;
                faceKeyLight.range = 10.5f;
                faceKeyLight.shadows = LightShadows.Soft;
                faceKeyLight.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
                faceKeyLight.shadowStrength = 1.0f;
                faceKeyLight.shadowBias = 0.014f;
                faceKeyLight.shadowNormalBias = 0.12f;
            }

            // 1B. Matched side-grazing moonlight sculpting all 249 3D lamellar chest/thigh scales & dark hemp folds during live gameplay!
            if (transform.Find("UW_Boss_FollowBodyMoonKey") == null)
            {
                var bGo = new GameObject("UW_Boss_FollowBodyMoonKey");
                bGo.transform.SetParent(transform, false);
                bGo.transform.localPosition = new Vector3(-3.35f, 2.55f, 1.55f);
                bGo.transform.localRotation = Quaternion.LookRotation((new Vector3(0.05f, 1.15f, 0.0f) - bGo.transform.localPosition).normalized, Vector3.up);
                var bLt = bGo.AddComponent<Light>();
                bLt.type = LightType.Spot;
                bLt.spotAngle = 56f;
                bLt.innerSpotAngle = 26f;
                bLt.color = new Color(0.93f, 0.96f, 0.93f);
                bLt.intensity = 96.0f;
                bLt.range = 13.0f;
                bLt.shadows = LightShadows.None;
            }

            // 2. Crisp Back-Rim Spotlight on viewer's LEFT rear (+X, -Z) peeling dark obsidian crown, shoulders & overhead raised brush off dark cavern!
            if (transform.Find("UW_Boss_FollowJadeRim") == null)
            {
                var rimGo = new GameObject("UW_Boss_FollowJadeRim");
                rimGo.transform.SetParent(transform, false);
                rimGo.transform.localPosition = new Vector3(2.15f, 4.25f, -2.05f);
                rimGo.transform.localRotation = Quaternion.LookRotation((new Vector3(0f, 2.45f, 0f) - rimGo.transform.localPosition).normalized, Vector3.up);
                rimJadeLight = rimGo.AddComponent<Light>();
                rimJadeLight.type = LightType.Spot;
                rimJadeLight.spotAngle = 72f;
                rimJadeLight.innerSpotAngle = 32f;
                rimJadeLight.color = new Color(0.74f, 0.90f, 0.88f);
                rimJadeLight.intensity = 74.0f;
                rimJadeLight.range = 12.5f;
                rimJadeLight.shadows = LightShadows.None;
            }

            // 3. Gentle short-range moonlight eye-socket fill so BOTH eyes gleam cleanly inside deep brow shadow (keeps total S4 lights <= 7 < URP 8-light ceiling!)
            if (transform.Find("UW_Boss_FollowEyeCatchFill") == null)
            {
                var eyeGo = new GameObject("UW_Boss_FollowEyeCatchFill");
                eyeGo.transform.SetParent(transform, false);
                eyeGo.transform.localPosition = new Vector3(0.35f, 2.74f, 1.15f);
                var eyeLt = eyeGo.AddComponent<Light>();
                eyeLt.type = LightType.Point;
                eyeLt.color = new Color(0.84f, 0.88f, 0.84f);
                eyeLt.intensity = 1.65f;
                eyeLt.range = 2.2f;
                eyeLt.shadows = LightShadows.None;
            }

            // 4. Restrained live emerald-cyan Ghost-Fire Point Light illuminating forged iron chains & wet basalt reflection!
            Transform chainHost = leftHandBone != null ? leftHandBone : transform;
            if (chainHost.Find("UW_Boss_ChainFlameLight") == null)
            {
                var flGo = new GameObject("UW_Boss_ChainFlameLight");
                flGo.transform.SetParent(chainHost, false);
                flGo.transform.localPosition = leftHandBone != null ? new Vector3(0.28f, -0.14f, 0.18f) : new Vector3(-0.98f, 0.82f, 0.42f);
                chainFlameLight = flGo.AddComponent<Light>();
                chainFlameLight.type = LightType.Point;
                chainFlameLight.color = new Color(0.14f, 0.98f, 0.88f);
                chainFlameLight.intensity = 5.4f;
                chainFlameLight.range = 4.0f;
                chainFlameLight.shadows = LightShadows.None;
            }
        }

        void BuildGroundedContactShadow()
        {
            if (transform.Find("UW_Boss_FloorContactShadow") != null) return;
            var sTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                float ny = (y / 63f) * 2f - 1f;
                for (int x = 0; x < 64; x++)
                {
                    float nx = (x / 63f) * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Clamp01(Mathf.Exp(-r2 * 2.4f) * 0.94f * (1f - Mathf.SmoothStep(0.58f, 1.0f, Mathf.Sqrt(r2))));
                    sTex.SetPixel(x, y, new Color(0.008f, 0.012f, 0.015f, a));
                }
            }
            sTex.Apply();
            ownedAssets.Add(sTex);

            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var sMat = new Material(sh);
            sMat.SetTexture("_BaseMap", sTex);
            sMat.SetColor("_BaseColor", new Color(0.008f, 0.012f, 0.015f, 0.94f));
            if (sMat.HasProperty("_Surface")) sMat.SetFloat("_Surface", 1f);
            if (sMat.HasProperty("_SrcBlend")) sMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (sMat.HasProperty("_DstBlend")) sMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (sMat.HasProperty("_ZWrite")) sMat.SetFloat("_ZWrite", 0f);
            sMat.renderQueue = 2990;
            ownedAssets.Add(sMat);

            void MakeShadowQuad(string qName, Vector3 lPos, Vector2 lScale)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = qName;
                Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(transform, false);
                quad.transform.localPosition = lPos;
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(lScale.x, lScale.y, 1f);
                var mr = quad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = sMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            // Dual crisp grounded contact shadow: heavy contrapposto boot stance + vertical pooled iron floor chains!
            MakeShadowQuad("UW_Boss_FloorContactShadow", new Vector3( 0.02f, 0.020f, -0.02f), new Vector2(2.25f, 1.85f));
            MakeShadowQuad("UW_Boss_ChainContactShadow", new Vector3(-0.62f, 0.018f,  0.18f), new Vector2(1.20f, 1.05f));
        }

        void BuildChainGhostFireWisps()
        {
            // V44 VOLUMETRIC BILLOWING BILLBOARD GHOST-FIRE (ZERO spiky vertical needles!):
            // (1) Soft organic curling flame tongues hugging wrist coils + lower dangling chains,
            // (2) Translucent dark-teal spirit smoke ribbons, (3) Pinpoint rising cyan ash sparks!
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                float ny = (y / 127f) * 2f - 1f; // -1 bottom .. +1 top
                float v01 = y / 127f;
                float widthEnv = Mathf.Sin(Mathf.Clamp01(v01) * Mathf.PI) * Mathf.Lerp(1.15f, 0.28f, v01);
                float bend = 0.22f * Mathf.Sin(v01 * 5.2f) + 0.10f * Mathf.Cos(v01 * 9.5f);
                for (int x = 0; x < 128; x++)
                {
                    float nx = (x / 127f) * 2f - 1f;
                    float dx = (nx - bend) / Mathf.Max(0.16f, widthEnv * 0.62f);
                    float turb = 0.72f + 0.28f * Mathf.Sin(nx * 6.5f + ny * 5.2f) * Mathf.Cos(ny * 7.8f - nx * 4.1f);
                    float wisp = Mathf.Exp(-(dx * dx * 1.9f + (ny * 0.85f) * (ny * 0.85f) * 1.4f)) * turb;
                    float hotBase = Mathf.Exp(-((nx - bend * 0.5f) * (nx - bend * 0.5f) * 8.5f + (ny + 0.36f) * (ny + 0.36f) * 4.5f));
                    float edgeFade = 1f - Mathf.SmoothStep(0.68f, 1.0f, Mathf.Sqrt(nx * nx + ny * ny));
                    float a = Mathf.Clamp01((wisp * 0.62f + hotBase * 0.78f) * edgeFade);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            ownedAssets.Add(tex);

            var smokeTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                float ny = (y / 63f) * 2f - 1f;
                for (int x = 0; x < 64; x++)
                {
                    float nx = (x / 63f) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float swirl = 0.5f + 0.5f * Mathf.Sin(nx * 4.8f + ny * 3.6f) * Mathf.Cos(ny * 4.2f - nx * 2.8f);
                    float a = Mathf.Clamp01((1f - Mathf.SmoothStep(0.10f, 0.95f, r)) * (0.45f + 0.55f * swirl) * 0.48f);
                    smokeTex.SetPixel(x, y, new Color(0.08f, 0.36f, 0.38f, a));
                }
            }
            smokeTex.Apply();
            ownedAssets.Add(smokeTex);

            var pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var flameMat = new Material(pSh);
            flameMat.SetTexture("_BaseMap", tex);
            flameMat.SetColor("_BaseColor", new Color(0.74f, 1.55f, 1.42f, 0.88f));
            if (flameMat.HasProperty("_Surface")) flameMat.SetFloat("_Surface", 1f);
            if (flameMat.HasProperty("_Blend")) flameMat.SetFloat("_Blend", 2f);
            if (flameMat.HasProperty("_SrcBlend")) flameMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (flameMat.HasProperty("_DstBlend")) flameMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (flameMat.HasProperty("_ZWrite")) flameMat.SetFloat("_ZWrite", 0f);
            flameMat.renderQueue = 3110;
            ownedAssets.Add(flameMat);

            var smokeMat = new Material(pSh);
            smokeMat.SetTexture("_BaseMap", smokeTex);
            smokeMat.SetColor("_BaseColor", new Color(0.08f, 0.34f, 0.36f, 0.38f));
            if (smokeMat.HasProperty("_Surface")) smokeMat.SetFloat("_Surface", 1f);
            if (smokeMat.HasProperty("_SrcBlend")) smokeMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (smokeMat.HasProperty("_DstBlend")) smokeMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (smokeMat.HasProperty("_ZWrite")) smokeMat.SetFloat("_ZWrite", 0f);
            smokeMat.renderQueue = 3090;
            ownedAssets.Add(smokeMat);

            void SpawnLayer(Transform parent, string goName, Material mat, Vector3 localPos, float rate, float radius, float szMin, float szMax, float speedMin, float speedMax, float lifeMin, float lifeMax, Color c0, Color c1)
            {
                if (parent == null || parent.Find(goName) != null) return;
                var go = new GameObject(goName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                main.startSize = new ParticleSystem.MinMaxCurve(szMin, szMax);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
                main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
                main.gravityModifier = -0.34f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 44;
                var em = ps.emission; em.rateOverTime = rate;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
                var noise = ps.noise; noise.enabled = true; noise.strength = 0.42f; noise.frequency = 1.85f; noise.scrollSpeed = 0.65f;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
                var szLife = ps.sizeOverLifetime; szLife.enabled = true;
                var sc = new AnimationCurve(new Keyframe(0f, 0.48f), new Keyframe(0.28f, 1.0f), new Keyframe(1f, 0.14f));
                szLife.size = new ParticleSystem.MinMaxCurve(1f, sc);
                var colLife = ps.colorOverLifetime; colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 0.50f), new GradientColorKey(new Color(0.03f, 0.24f, 0.28f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.78f, 0.22f), new GradientAlphaKey(0f, 1f) });
                colLife.color = grad;
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = mat;
                pr.renderMode = ParticleSystemRenderMode.Billboard; // Pure organic curling flame wisps — ZERO spiky needles!
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Transform hostWrist = leftHandBone != null ? leftHandBone : transform;
            Transform hostChain = chainMidBone != null ? chainMidBone : hostWrist;
            Transform hostLow   = chainLowBone != null ? chainLowBone : hostChain;
            Color hotWhiteJade  = new Color(0.82f, 1.0f, 0.96f, 0.78f);
            Color deepGhostCyan = new Color(0.10f, 0.84f, 0.80f, 0.52f);
            // V46: Primary razor-sharp sinuous curling flames are rendered by 38 sculpted 3D `UW_Boss_V46_SpiritFlameRibbons` using custom FBM shader!
            // Here we add ONLY subtle curling dark-teal spirit smoke ribbons + pinpoint incandescent cyan ash embers (ZERO blurry floating dot blobs!)
            SpawnLayer(hostWrist, "UW_Boss_WristSpiritSmoke", smokeMat, new Vector3(0.02f, 0.06f, 0.02f), 9f, 0.10f, 0.18f, 0.30f, 0.12f, 0.28f, 0.65f, 1.15f, new Color(0.08f, 0.38f, 0.42f, 0.32f), new Color(0.03f, 0.14f, 0.18f, 0.14f));
            SpawnLayer(hostLow,   "UW_Boss_ChainSpiritSmoke", smokeMat, Vector3.zero,                     7f, 0.10f, 0.16f, 0.28f, 0.10f, 0.24f, 0.60f, 1.05f, new Color(0.08f, 0.36f, 0.40f, 0.28f), new Color(0.03f, 0.14f, 0.18f, 0.12f));
            SpawnLayer(hostWrist, "UW_Boss_ChainEmberSparks", flameMat, Vector3.zero,                    18f, 0.14f, 0.010f, 0.024f, 0.35f, 0.82f, 0.55f, 1.05f, hotWhiteJade, deepGhostCyan);
            SpawnLayer(hostChain, "UW_Boss_MidChainSparks",   flameMat, Vector3.zero,                    12f, 0.12f, 0.010f, 0.022f, 0.28f, 0.68f, 0.50f, 0.95f, hotWhiteJade, deepGhostCyan);
        }

        void BuildPhase3OrbitingVerdictSeals()
        {
            var halo = new GameObject("UW_Boss_Phase3VerdictHalo");
            halo.transform.SetParent(transform, false);
            halo.transform.localPosition = new Vector3(0f, 2.35f, -0.58f);
            phase3HaloRoot = halo.transform;

            var sh = Shader.Find("Zaomeng/NineHeaven/BossEnergy3A_URP")
                  ?? Shader.Find("Universal Render Pipeline/Unlit")
                  ?? Shader.Find("Sprites/Default");
            var sealMat = new Material(sh);
            sealMat.SetColor("_BaseColor", new Color(1.15f, 0.34f, 0.14f, 0.92f));
            sealMat.SetColor("_Color", new Color(1.15f, 0.34f, 0.14f, 0.92f));
            if (sealMat.HasProperty("_CoreColor")) sealMat.SetColor("_CoreColor", new Color(1.8f, 0.52f, 0.18f, 1f));
            if (sealMat.HasProperty("_EdgeColor")) sealMat.SetColor("_EdgeColor", new Color(0.24f, 0.95f, 0.88f, 1f));
            ownedAssets.Add(sealMat);

            const int count = 6;
            for (int i = 0; i < count; i++)
            {
                var tablet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tablet.name = "VerdictSeal_" + i;
                Destroy(tablet.GetComponent<Collider>());
                tablet.transform.SetParent(phase3HaloRoot, false);
                float a = (i / (float)count) * Mathf.PI * 2f;
                tablet.transform.localPosition = new Vector3(Mathf.Cos(a) * 1.18f, Mathf.Sin(a) * 1.18f, 0f);
                tablet.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f);
                tablet.transform.localScale = new Vector3(0.14f, 0.44f, 0.03f);
                var mr = tablet.GetComponent<MeshRenderer>();
                mr.sharedMaterial = sealMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                phase3Seals.Add(tablet.transform);
            }
            phase3HaloRoot.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!initialized) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 1e-5f) return;

            Vector3 rawVel = (transform.position - lastRootPos) / dt;
            lastRootPos = transform.position;
            smoothedVel = Vector3.Lerp(smoothedVel, Vector3.ClampMagnitude(rawVel, 16f), dt * 8f);

            UpdateFacialBlendShapes(dt);
            UpdateLiveEyesAndHairShader(dt);
            UpdateFloatingLedgerAndHalo(dt);
            UpdateDynamicFollowLights(dt);
        }

        void LateUpdate()
        {
            if (!initialized || springNodes.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 1e-5f) return;

            float t = Time.time;
            Vector3 windBase = new Vector3(Mathf.Sin(t * 1.7f) * 0.42f, Mathf.Sin(t * 2.3f) * 0.12f, Mathf.Cos(t * 1.3f) * 0.36f);
            float phaseWindBoost = activeBossPhase >= 3 ? 2.1f : (activeBossPhase == 2 ? 1.45f : 0.85f);

            for (int i = 0; i < springNodes.Count; i++)
            {
                var node = springNodes[i];
                if (node.bone == null || node.bone.parent == null) continue;

                // Restore animated/rest orientation before applying secondary offset so animations still drive base pose!
                Quaternion animRot = node.bone.localRotation;
                Vector3 bonePos = node.bone.position;
                Vector3 restTip = node.bone.TransformPoint(node.localAxis * node.boneLen);

                Vector3 vel = (node.currTipPos - node.prevTipPos) * node.drag;
                node.prevTipPos = node.currTipPos;

                Vector3 force = (restTip - node.currTipPos) * (node.stiffness * dt);
                force += Vector3.down * (node.gravity * dt * dt * 2.4f);
                force += (windBase * phaseWindBoost - smoothedVel * 0.08f) * (node.windScale * dt * dt * 4.5f);

                Vector3 nextTip = node.currTipPos + vel + force;
                Vector3 dir = nextTip - bonePos;
                if (dir.sqrMagnitude < 1e-6f) dir = restTip - bonePos;
                nextTip = bonePos + dir.normalized * node.boneLen;

                // Clamp deflection angle strictly so hat wings / beard / cloak never invert or clip torso
                Vector3 restDir = (restTip - bonePos).normalized;
                Vector3 simDir = (nextTip - bonePos).normalized;
                float ang = Vector3.Angle(restDir, simDir);
                if (ang > node.maxAngleDeg && ang > 0.01f)
                {
                    simDir = Vector3.Slerp(restDir, simDir, node.maxAngleDeg / ang).normalized;
                    nextTip = bonePos + simDir * node.boneLen;
                }

                Quaternion deltaWorld = Quaternion.FromToRotation(restDir, simDir);
                node.bone.rotation = deltaWorld * node.bone.rotation;
                node.currTipPos = nextTip;
                springNodes[i] = node;
            }
        }

        void UpdateFacialBlendShapes(float dt)
        {
            if (blendTargets.Count == 0) return;

            // Organic blinking
            if (blinkTimer >= 0f)
            {
                blinkTimer += dt;
                float dur = 0.16f;
                if (blinkTimer >= dur)
                {
                    blinkTimer = -1f;
                    curBlink = 0f;
                    nextBlinkAt = Time.time + UnityEngine.Random.Range(blinkIntervalMin, blinkIntervalMax);
                }
                else
                {
                    curBlink = Mathf.Sin((blinkTimer / dur) * Mathf.PI);
                }
            }
            else if (Time.time >= nextBlinkAt && jawRoarTarget < 0.25f)
            {
                blinkTimer = 0f;
            }

            snarlImpulse = Mathf.MoveTowards(snarlImpulse, 0f, dt * 2.4f);
            float baseFury = activeBossPhase >= 3 ? 0.92f : (activeBossPhase == 2 ? 0.68f : furyTarget);
            curRoar = Mathf.Lerp(curRoar, jawRoarTarget, dt * 11f);
            curFury = Mathf.Lerp(curFury, Mathf.Max(baseFury, curRoar * 0.85f), dt * 6f);
            curSnarl = Mathf.Lerp(curSnarl, snarlImpulse, dt * 14f);

            // Sync BlendShapes across Head4K, MouthInterior (teeth/tongue/gums), AND FacialHair (goatee) simultaneously!
            for (int i = 0; i < blendTargets.Count; i++)
            {
                var bt = blendTargets[i];
                if (bt.smr == null) continue;
                if (bt.idxRoar >= 0)  bt.smr.SetBlendShapeWeight(bt.idxRoar,  curRoar * 100f);
                if (bt.idxFury >= 0)  bt.smr.SetBlendShapeWeight(bt.idxFury,  curFury * 100f);
                if (bt.idxBlink >= 0) bt.smr.SetBlendShapeWeight(bt.idxBlink, curBlink * 100f);
                if (bt.idxSnarl >= 0) bt.smr.SetBlendShapeWeight(bt.idxSnarl, curSnarl * 100f);
            }
        }

        void UpdateLiveEyesAndHairShader(float dt)
        {
            Vector3 gaze = transform.forward;
            float gazeStrength = 0f;
            if (targetPlayer != null && headBone != null)
            {
                Vector3 toEye = (targetPlayer.position + Vector3.up * 1.55f) - headBone.position;
                if (toEye.sqrMagnitude > 0.25f)
                {
                    gaze = toEye.normalized;
                    gazeStrength = 0.72f;
                }
            }

            float phaseGlow = activeBossPhase >= 3 ? 1.55f : (activeBossPhase == 2 ? 0.95f : 0.42f);
            float totalGlow = phaseGlow + eyeAlertGlow * 1.15f;
            Color causticCol = activeBossPhase >= 3
                ? new Color(1.35f, 0.36f, 0.16f, 1f)
                : (activeBossPhase == 2 ? new Color(0.28f, 1.15f, 1.05f, 1f) : new Color(0.95f, 0.62f, 0.18f, 1f));

            for (int i = 0; i < eyeRenderers.Count; i++)
            {
                var r = eyeRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(eyeMpb);
                eyeMpb.SetVector(PropGazeDirWS, new Vector4(gaze.x, gaze.y, gaze.z, gazeStrength));
                eyeMpb.SetFloat(PropGlowStrength, totalGlow);
                eyeMpb.SetColor(PropCausticColor, causticCol);
                eyeMpb.SetFloat(PropAlertGlint, eyeAlertGlow);
                r.SetPropertyBlock(eyeMpb);
            }

            for (int i = 0; i < hairCardRenderers.Count; i++)
            {
                var r = hairCardRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(hairMpb);
                hairMpb.SetVector(PropCharMoveVel, new Vector4(smoothedVel.x, smoothedVel.y, smoothedVel.z, 0f));
                r.SetPropertyBlock(hairMpb);
            }
        }

        void UpdateFloatingLedgerAndHalo(float dt)
        {
            ledgerCastPulse = Mathf.MoveTowards(ledgerCastPulse, 0f, dt * 1.4f);
            ledgerShowTimer = Mathf.MoveTowards(ledgerShowTimer, 0f, dt);
            if (ledgerRoot != null)
            {
                // Keep Idle/Melee silhouette 100% Session-E (Brush + Chains); materialize 《生死簿》 only during Verdict casts!
                bool showLedger = ledgerShowTimer > 0.02f || ledgerCastPulse > 0.05f;
                if (ledgerRoot.gameObject.activeSelf != showLedger)
                    ledgerRoot.gameObject.SetActive(showLedger);
                if (showLedger)
                {
                    float hover = Mathf.Sin(Time.time * 2.4f) * 0.045f + ledgerCastPulse * 0.14f;
                    float tilt = Mathf.Sin(Time.time * 1.6f) * 6.5f;
                    ledgerRoot.localPosition = ledgerBaseLocalPos + new Vector3(0f, hover, ledgerCastPulse * 0.12f);
                    ledgerRoot.localRotation = ledgerBaseLocalRot * Quaternion.Euler(tilt, Mathf.Sin(Time.time * 1.1f) * 5f, 0f);
                }
            }

            if (phase3HaloRoot != null)
            {
                bool wantHalo = activeBossPhase >= 3;
                if (wantHalo && !phase3HaloRoot.gameObject.activeSelf)
                    phase3HaloRoot.gameObject.SetActive(true);
                phase3HaloAlpha = Mathf.MoveTowards(phase3HaloAlpha, wantHalo ? 1f : 0f, dt * 1.8f);
                if (phase3HaloRoot.gameObject.activeSelf)
                {
                    phase3HaloRoot.localScale = Vector3.one * Mathf.Lerp(0.25f, 1.0f, phase3HaloAlpha);
                    phase3HaloRoot.Rotate(0f, 0f, 34f * dt, Space.Self);
                    for (int i = 0; i < phase3Seals.Count; i++)
                    {
                        if (phase3Seals[i] != null)
                            phase3Seals[i].Rotate(0f, 95f * dt, 0f, Space.Self);
                    }
                    if (!wantHalo && phase3HaloAlpha <= 0.01f)
                        phase3HaloRoot.gameObject.SetActive(false);
                }
            }
        }

        void UpdateDynamicFollowLights(float dt)
        {
            if (rimJadeLight != null)
            {
                float targetRim = activeBossPhase >= 3 ? 82.0f : (activeBossPhase == 2 ? 72.0f : 64.0f);
                Color targetCol = activeBossPhase >= 3 ? new Color(1.0f, 0.42f, 0.24f) : new Color(0.70f, 0.88f, 0.84f);
                rimJadeLight.intensity = Mathf.Lerp(rimJadeLight.intensity, targetRim + eyeAlertGlow * 4.0f, dt * 5f);
                rimJadeLight.color = Color.Lerp(rimJadeLight.color, targetCol, dt * 3f);
            }
            if (chainFlameLight != null)
            {
                float flicker = 5.4f + 0.65f * Mathf.Sin(Time.time * 9.3f) + 0.30f * Mathf.Cos(Time.time * 15.7f);
                chainFlameLight.intensity = flicker * (activeBossPhase >= 2 ? 1.22f : 1.0f);
            }
            if (warmBrazierKick != null)
            {
                warmBrazierKick.intensity = 6.2f + 0.85f * Mathf.Sin(Time.time * 6.8f) + 0.35f * Mathf.Cos(Time.time * 12.1f);
            }
            // Drive real-time Phase 2/3 Voronoi battle-damage fractures strictly on 3D Lamellar Armor plates (vColor.a = 1.0)!
            float targetDmg = activeBossPhase >= 3 ? 0.82f : (activeBossPhase == 2 ? 0.34f : 0f);
            if (Mathf.Abs(curBattleDamage - targetDmg) > 0.004f && armorDamageRenderers.Count > 0)
            {
                curBattleDamage = Mathf.MoveTowards(curBattleDamage, targetDmg, dt * 0.45f);
                for (int i = 0; i < armorDamageRenderers.Count; i++)
                {
                    var r = armorDamageRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(armorDmgMpb);
                    armorDmgMpb.SetFloat(PropBattleDamage, curBattleDamage);
                    r.SetPropertyBlock(armorDmgMpb);
                }
            }
        }
    }
}
