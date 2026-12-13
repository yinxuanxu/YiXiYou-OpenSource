using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.NpcMind;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 九重天全部 9 位活人剧情 NPC 专属唐宋 3D 生活场所（铁匠铺 / 晾药棚 / 观星雅座 / 玉庭品香轩 / 天禄书斋 / 建木石灯憩所 / 寒峰营火棚 / 八卦法坛 / 南天门仪仗台）
    /// + 精准 2-Bone Arm IK 器物触点驱动 + 黑神话式「活态劳作 → 走近停手迎客」系统：
    /// 1. 零改 .unity 场景：按 npcId 在 NPC 立足点 (0,0,0) 自动生成专属开放式 L/U 形唐宋生活工坊（WS01..WS09），
    ///    前后分区独立 BoxCollider 绝不困住 NPC 与悟空，同时自动锁定原地守台防穿模；
    /// 2. 真实 2-Bone 解析手臂 IK + 工具世界轴精瞄（直接读取工坊 FBX 内嵌 Marker_PrimaryTarget / Marker_SecondaryTarget 毫米级触点）：
    ///    - 赤冶（铁匠铺）：左手火钳稳稳夹住铁砧炽红铁胚，右手锻锤大铁头高举疾落精准砸中铁胚（落锤瞬间炸裂炽金火星！）
    ///    - 青囊（晾药棚）：身体稳健绝不乱晃，左手稳扶高脚石药臼沿，右手玉杵沿臼心竖直上下捣研（捣药起草药灵雾！）
    ///    - 墨尘（天禄书斋）：狼毫笔尖朝下真实在史卷上挥毫行笔并定时右移蘸端砚墨池，左手低执竹简不挡脸！
    ///    - 云袖 / 玄衡 / 枯荣老翁 / 霜客 / 震虚 / 引路星官：全员与专属居所器物精准互动！
    /// 3. 玩家走近（<= 4.6m）或对话时平滑收手（0.45s 阻尼）、回归自然待机转头迎客，离开后自动转身续工！
    /// </summary>
    [DefaultExecutionOrder(245)]
    public sealed class NineHeavenV4NpcProps : MonoBehaviour
    {
        struct PropMountSpec
        {
            public string propId;
            public string boneName;
            public Vector3 localOffsetMeters;
            public Vector3 localEuler;
            public float uniformScale;
            public bool isCommonPropFolder;
        }

        public enum WorkstationVfxKind
        {
            None, ForgeSparks, HerbMist, StarIncense, TeaIncense, ScholarMotes, JianmuFireflies, BrazierFire, BaguaSparks, ImperialGold
        }

        struct WorkstationSpec
        {
            public string wsId;
            public float scale;
            public WorkstationVfxKind vfxKind;
            public bool hasWarmLight;
            public Color lightColor;
            public float lightRange;
            public float lightIntensity;
            public Vector3 fallbackPrimaryLocal;
            public Vector3 fallbackSecondaryLocal;
            public Vector3 fallbackVfxLocal;
            public Vector3 museumOffsetLocal;
            public float museumYawOffset;
        }

        string npcId;
        Transform visualRoot;
        NineHeavenV4BonePoseKeeper poseKeeper;
        NpcAutonomousAgent cachedAgent;
        Transform cachedPlayer;

        readonly List<Transform> mountedProps = new List<Transform>();
        readonly List<string> mountedNames = new List<string>();

        Transform workstationRoot;
        Transform markerPrimary;
        Transform markerSecondary;
        Transform markerVfx;
        Transform markerLight;
        string workstationId = "";
        WorkstationVfxKind activeVfxKind = WorkstationVfxKind.None;
        ParticleSystem ambientVfx;
        ParticleSystem impactBurstVfx;
        Light workLight;
        float workLightBaseIntensity;
        Vector3 homeForward = Vector3.forward;
        bool hasHomeForward;
        float workWeight = 1f;
        float prevWorkCyclePhase;

        Transform rightArmBone, rightForeArmBone, rightHandBone;
        Transform leftArmBone, leftForeArmBone, leftHandBone;
        Transform spine2Bone, headBone;
        // 第五夜 30 根五指握持骨缓存：[0..4] = Thumb/Index/Middle/Ring/Pinky，每指 3 节 (1..3)
        Transform[,] rightFingers;
        Transform[,] leftFingers;
        bool hasFiveFingerRig;

        // 需精确世界轴瞄准或微动效的手持器物缓存
        Transform hammerTransform, tongsTransform, pestleTransform, brushTransform, swordTransform, slipTransform;
        Transform astrolabeTransform, fanTransform, bellTransform, sachetTransform, gourdTransform;
        Quaternion hammerBaseRot = Quaternion.identity;
        Quaternion tongsBaseRot = Quaternion.identity;
        Quaternion pestleBaseRot = Quaternion.identity;
        Quaternion brushBaseRot = Quaternion.identity;
        Quaternion swordBaseRot = Quaternion.identity;
        Quaternion slipBaseRot = Quaternion.identity;
        Quaternion astrolabeBaseRot = Quaternion.identity;
        Quaternion fanBaseRot = Quaternion.identity;
        Quaternion bellBaseRot = Quaternion.identity;
        Quaternion sachetBaseRot = Quaternion.identity;
        Quaternion gourdBaseRot = Quaternion.identity;
        float seed;

        static Material cachedSoftGlowMat;
        static Texture2D cachedSoftGlowTex;

        public int MountedPropCount => mountedProps.Count;
        public string MountedPropSummary => mountedNames.Count > 0 ? string.Join("+", mountedNames) : "NONE";
        public string WorkstationId => workstationId;
        public Transform WorkstationTransform => workstationRoot;
        public Transform PrimaryTargetMarker => markerPrimary;
        public float CurrentWorkWeight => workWeight;

        public void ConfigureForNpc(string id, Transform visRoot, bool spawnWorkstation = true)
        {
            npcId = string.IsNullOrEmpty(id) ? "npc_t1_warden" : id;
            visualRoot = visRoot;
            seed = UnityEngine.Random.Range(0f, 100f);
            mountedProps.Clear();
            mountedNames.Clear();
            if (visualRoot == null) return;
            if (Application.isPlaying)
                poseKeeper = NineHeavenV4BonePoseKeeper.GetOrAdd(visualRoot);

            homeForward = transform.forward;
            homeForward.y = 0f;
            if (homeForward.sqrMagnitude < 1e-4f) homeForward = Vector3.forward;
            homeForward.Normalize();
            hasHomeForward = true;

            if (string.Equals(npcId, "npc_t9_julingshen", StringComparison.OrdinalIgnoreCase))
                return;

            // 复用 12_Mochen 骨架扮演枯荣老翁或重新装配墨尘时，隐藏 Prefab 自带旧右手玉简，改由专属槽位统一挂载
            if (string.Equals(npcId, "npc_z3_jianmu_elder", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(npcId, "npc_t8_chronicler", StringComparison.OrdinalIgnoreCase))
            {
                var oldBook = FindChildByPrefix(visualRoot, "Mounted_P06_SkyBookSlip");
                if (oldBook != null) oldBook.gameObject.SetActive(false);
            }

            rightArmBone = FindBone(visualRoot, "RightArm");
            rightForeArmBone = FindBone(visualRoot, "RightForeArm");
            rightHandBone = FindBone(visualRoot, "RightHand");
            leftArmBone = FindBone(visualRoot, "LeftArm");
            leftForeArmBone = FindBone(visualRoot, "LeftForeArm");
            leftHandBone = FindBone(visualRoot, "LeftHand");
            spine2Bone = FindBone(visualRoot, "Spine2") ?? FindBone(visualRoot, "Spine");
            headBone = FindBone(visualRoot, "Head");
            CacheFingerBones();

            var specs = GetSpecsForNpc(npcId);
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                Transform bone = FindBone(visualRoot, sp.boneName);
                if (bone == null && sp.boneName == "RightHand") bone = FindBone(visualRoot, "WeaponSocket_R");
                if (bone == null && sp.boneName == "LeftHand") bone = FindBone(visualRoot, "ShieldSocket_L");
                if (bone == null) continue;

                string resPath = (sp.isCommonPropFolder ? "NineHeavenV4/Props/" : "NineHeavenV4/NpcProps/") + sp.propId;
                var prefab = Resources.Load<GameObject>(resPath);
                if (prefab == null) continue;

                Transform mounted = MountPropOnBone(bone, prefab, sp);
                if (mounted != null)
                {
                    mountedProps.Add(mounted);
                    mountedNames.Add(sp.propId);
                    switch (sp.propId)
                    {
                        case "NP06_ForgeHammer":      hammerTransform = mounted;    hammerBaseRot = mounted.localRotation; break;
                        case "NP07_ForgeTongs":       tongsTransform = mounted;     tongsBaseRot = mounted.localRotation; break;
                        case "NP04_JadePestle":       pestleTransform = mounted;    pestleBaseRot = mounted.localRotation; break;
                        case "NP14_CalligraphyBrush": brushTransform = mounted;     brushBaseRot = mounted.localRotation; break;
                        case "NP08_FrostSword":       swordTransform = mounted;     swordBaseRot = mounted.localRotation; break;
                        case "P06_SkyBookSlip":       slipTransform = mounted;      slipBaseRot = mounted.localRotation; break;
                        case "NP01_Astrolabe":        astrolabeTransform = mounted; astrolabeBaseRot = mounted.localRotation; break;
                        case "NP12_JadeFan":          fanTransform = mounted;       fanBaseRot = mounted.localRotation; break;
                        case "NP10_ThunderBell":      bellTransform = mounted;      bellBaseRot = mounted.localRotation; break;
                        case "NP13_Sachet":           sachetTransform = mounted;    sachetBaseRot = mounted.localRotation; break;
                        case "NP09_WineGourd":        gourdTransform = mounted;     gourdBaseRot = mounted.localRotation; break;
                    }
                }
            }

            if (spawnWorkstation)
                SpawnDedicatedWorkstation();
        }

        void SpawnDedicatedWorkstation()
        {
            if (workstationRoot != null) return;
            if (!TryGetWorkstationSpec(npcId, out var ws)) return;

            var wsPrefab = Resources.Load<GameObject>("NineHeavenV4/NpcProps/" + ws.wsId);
            if (wsPrefab == null) return;

            // 博物馆级 220k 重雕工坊均以自身几何中心为原点、雕刻正面朝向局部 +Z；
            // 有内嵌 Marker_PrimaryTarget 时沿用旧对齐，否则直接按 museumOffsetLocal / museumYawOffset 落位在 NPC 前方或身侧（零穿模、正面朝向玩家！）
            Vector3 fwd = homeForward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            Vector3 basePos = transform.position;

            var inst = Instantiate(wsPrefab);
            inst.name = $"[V4_LivingShop] {ws.wsId}_{npcId}";
            if (transform.parent != null)
                inst.transform.SetParent(transform.parent, true);
            else if (gameObject.scene.IsValid())
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(inst, gameObject.scene);

            inst.transform.localScale = Vector3.one * ws.scale;
            markerPrimary = FindBone(inst.transform, "Marker_PrimaryTarget");
            markerSecondary = FindBone(inst.transform, "Marker_SecondaryTarget");
            markerVfx = FindBone(inst.transform, "Marker_Vfx");
            markerLight = FindBone(inst.transform, "Marker_Light");

            Vector3 targetPos;
            if (markerPrimary != null)
            {
                targetPos = basePos - (npcId == "npc_t2_herb_boy" ? fwd * 0.11f : Vector3.zero);
                inst.transform.position = targetPos;
                inst.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                Vector3 rel = markerPrimary.position - targetPos;
                if (Vector3.Dot(rel, fwd) < 0f)
                    inst.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 180f, 0f);
            }
            else
            {
                // 220k 博物馆级精雕工坊：精准落位于 NPC 前/侧方且雕刻正面面向玩家与工匠，100% 告别穿进炉灶/茶几/御案！
                targetPos = basePos + right * ws.museumOffsetLocal.x + Vector3.up * ws.museumOffsetLocal.y + fwd * ws.museumOffsetLocal.z;
                inst.transform.position = targetPos;
                inst.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, ws.museumYawOffset, 0f);
            }

            if (Application.isPlaying && NineHeavenV4VisualBridge.TrySampleGroundBelow(targetPos, transform, out float gy) && Mathf.Abs(gy - transform.position.y) < 1.25f)
                targetPos.y = gy;
            else
                targetPos.y = transform.position.y;
            inst.transform.position = new Vector3(inst.transform.position.x, targetPos.y, inst.transform.position.z);

            // 精校底部零浮空贴地（仅微调 Y，绝对不偏移 X/Z，保持 (0,0,0) = NPC 脚下！）
            var rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                inst.transform.position += Vector3.up * (targetPos.y - b.min.y);
            }

            // 仅在前方核心器物组加紧凑 BoxCollider（第五夜彻底拆除大背景假墙与塑料底板，不再留后方空气墙挡窄桥！）
            if (inst.GetComponentInChildren<Collider>() == null)
            {
                Vector3 primaryPos = GetPrimaryTargetWS(ws);
                var frontColGo = new GameObject("Collider_WorkFront");
                frontColGo.transform.SetParent(inst.transform, false);
                frontColGo.transform.position = new Vector3(primaryPos.x, targetPos.y + 0.38f, primaryPos.z);
                frontColGo.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                var bcFront = frontColGo.AddComponent<BoxCollider>();
                bool narrowBridge = string.Equals(npcId, "npc_t2_herb_boy", StringComparison.OrdinalIgnoreCase);
                bcFront.size = narrowBridge ? new Vector3(0.56f, 0.72f, 0.44f) : new Vector3(0.72f, 0.78f, 0.48f);
            }

            workstationRoot = inst.transform;
            workstationId = ws.wsId;
            activeVfxKind = ws.vfxKind;

            // 锁定原地守台（对标《黑神话：悟空》六六村工匠）：防止随机踱步穿进自己的炉灶或书柜！
            cachedAgent = GetComponent<NpcAutonomousAgent>();
            if (cachedAgent != null)
                cachedAgent.enableLocalStroll = false;

            BuildWorkstationVfxAndLight(inst.transform, ws);
        }

        Vector3 GetPrimaryTargetWS(WorkstationSpec ws)
        {
            if (markerPrimary != null) return markerPrimary.position;
            return transform.TransformPoint(ws.fallbackPrimaryLocal);
        }

        Vector3 GetSecondaryTargetWS(WorkstationSpec ws)
        {
            if (markerSecondary != null) return markerSecondary.position;
            return transform.TransformPoint(ws.fallbackSecondaryLocal);
        }

        void BuildWorkstationVfxAndLight(Transform wsRoot, WorkstationSpec ws)
        {
            if (ws.vfxKind == WorkstationVfxKind.None) return;

            var fxHost = new GameObject("WorkstationVfx");
            fxHost.transform.SetParent(wsRoot, false);
            if (markerVfx != null)
                fxHost.transform.position = markerVfx.position;
            else
                fxHost.transform.position = transform.TransformPoint(ws.fallbackVfxLocal);

            Material pMat = GetSoftGlowParticleMat();

            // 1) 持续氛围微特效（铁匠火星 / 草药雾 / 檀香烟 / 篝火火星 / 建木萤火 / 八卦雷芒 / 金诏浮光）
            ambientVfx = fxHost.AddComponent<ParticleSystem>();
            ambientVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ambientVfx.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var em = ambientVfx.emission;
            var shape = ambientVfx.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;

            var colLife = ambientVfx.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();

            var sizeLife = ambientVfx.sizeOverLifetime;
            sizeLife.enabled = true;

            switch (ws.vfxKind)
            {
                case WorkstationVfxKind.ForgeSparks:
                    main.duration = 2.0f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.10f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.16f, 0.42f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.040f);
                    main.gravityModifier = -0.14f;
                    em.rateOverTime = 7f;
                    shape.radius = 0.08f;
                    grad.SetKeys(
                        new[] { new GradientColorKey(new Color(1.0f, 0.80f, 0.32f), 0f), new GradientColorKey(new Color(1.0f, 0.36f, 0.05f), 0.7f), new GradientColorKey(new Color(0.45f, 0.08f, 0.02f), 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.12f), new GradientAlphaKey(0f, 1f) });
                    // 落锤精准砸中炽红铁胚瞬间炸裂炽金火星！
                    var burstGo = new GameObject("AnvilHammerSparks");
                    burstGo.transform.SetParent(fxHost.transform, false);
                    impactBurstVfx = burstGo.AddComponent<ParticleSystem>();
                    impactBurstVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var bm = impactBurstVfx.main;
                    bm.loop = false; bm.playOnAwake = false; bm.duration = 0.75f;
                    bm.simulationSpace = ParticleSystemSimulationSpace.World;
                    bm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
                    bm.startSpeed = new ParticleSystem.MinMaxCurve(1.15f, 2.75f);
                    bm.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.048f);
                    bm.gravityModifier = 0.78f;
                    var bem = impactBurstVfx.emission; bem.rateOverTime = 0f;
                    var bsh = impactBurstVfx.shape; bsh.shapeType = ParticleSystemShapeType.Hemisphere; bsh.radius = 0.045f;
                    bsh.rotation = new Vector3(-90f, 0f, 0f);
                    var bcol = impactBurstVfx.colorOverLifetime; bcol.enabled = true; bcol.color = grad;
                    var brend = impactBurstVfx.GetComponent<ParticleSystemRenderer>();
                    brend.sharedMaterial = pMat;
                    brend.renderMode = ParticleSystemRenderMode.Stretch;
                    brend.velocityScale = 0.06f;
                    brend.lengthScale = 1.65f;
                    break;

                case WorkstationVfxKind.HerbMist:
                    main.duration = 3.0f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.2f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.20f);
                    main.gravityModifier = -0.05f;
                    em.rateOverTime = 5.5f;
                    shape.radius = 0.07f;
                    grad.SetKeys(
                        new[] { new GradientColorKey(new Color(0.55f, 0.92f, 0.68f), 0f), new GradientColorKey(new Color(0.75f, 0.96f, 0.85f), 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.26f, 0.30f), new GradientAlphaKey(0f, 1f) });
                    // 每次玉杵落臼轻激一缕草药灵雾！
                    var hBurstGo = new GameObject("MortarPoundMist");
                    hBurstGo.transform.SetParent(fxHost.transform, false);
                    impactBurstVfx = hBurstGo.AddComponent<ParticleSystem>();
                    impactBurstVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var hm = impactBurstVfx.main;
                    hm.loop = false; hm.playOnAwake = false; hm.duration = 0.9f;
                    hm.simulationSpace = ParticleSystemSimulationSpace.World;
                    hm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
                    hm.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                    hm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                    hm.gravityModifier = -0.06f;
                    var hem = impactBurstVfx.emission; hem.rateOverTime = 0f;
                    var hsh = impactBurstVfx.shape; hsh.shapeType = ParticleSystemShapeType.Hemisphere; hsh.radius = 0.06f;
                    hsh.rotation = new Vector3(-90f, 0f, 0f);
                    var hcol = impactBurstVfx.colorOverLifetime; hcol.enabled = true; hcol.color = grad;
                    impactBurstVfx.GetComponent<ParticleSystemRenderer>().sharedMaterial = pMat;
                    break;

                case WorkstationVfxKind.StarIncense:
                case WorkstationVfxKind.TeaIncense:
                    bool isStar = ws.vfxKind == WorkstationVfxKind.StarIncense;
                    main.duration = 3.5f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
                    main.gravityModifier = -0.04f;
                    em.rateOverTime = 5f;
                    shape.radius = 0.04f;
                    grad.SetKeys(
                        new[] { new GradientColorKey(isStar ? new Color(0.95f, 0.88f, 0.68f) : new Color(0.92f, 0.94f, 0.90f), 0f), new GradientColorKey(new Color(0.78f, 0.84f, 0.86f), 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.24f, 0.25f), new GradientAlphaKey(0f, 1f) });
                    break;

                case WorkstationVfxKind.BrazierFire:
                    main.duration = 2.5f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.085f);
                    main.gravityModifier = -0.18f;
                    em.rateOverTime = 14f;
                    shape.radius = 0.14f;
                    grad.SetKeys(
                        new[] { new GradientColorKey(new Color(1.0f, 0.84f, 0.34f), 0f), new GradientColorKey(new Color(1.0f, 0.36f, 0.05f), 0.55f), new GradientColorKey(new Color(0.40f, 0.08f, 0.02f), 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.18f), new GradientAlphaKey(0f, 1f) });
                    break;

                case WorkstationVfxKind.JianmuFireflies:
                case WorkstationVfxKind.BaguaSparks:
                case WorkstationVfxKind.ScholarMotes:
                case WorkstationVfxKind.ImperialGold:
                    Color cA = ws.vfxKind == WorkstationVfxKind.JianmuFireflies ? new Color(0.35f, 0.95f, 0.52f)
                             : ws.vfxKind == WorkstationVfxKind.BaguaSparks     ? new Color(0.46f, 0.74f, 1.0f)
                             : new Color(1.0f, 0.84f, 0.42f);
                    main.duration = 3.0f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.5f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.052f);
                    main.gravityModifier = -0.03f;
                    em.rateOverTime = 6f;
                    shape.radius = 0.18f;
                    grad.SetKeys(
                        new[] { new GradientColorKey(cA, 0f), new GradientColorKey(cA * 0.75f, 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.80f, 0.35f), new GradientAlphaKey(0f, 1f) });
                    break;
            }

            colLife.color = grad;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.15f)));
            var vel = ambientVfx.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            vel.y = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);

            var rend = ambientVfx.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = pMat;
            ambientVfx.Play();

            if (ws.hasWarmLight)
            {
                var lgo = new GameObject("WorkstationLight");
                lgo.transform.SetParent(wsRoot, false);
                if (markerLight != null)
                    lgo.transform.position = markerLight.position;
                else
                    lgo.transform.position = fxHost.transform.position + Vector3.up * 0.22f;
                workLight = lgo.AddComponent<Light>();
                workLight.type = LightType.Point;
                workLight.color = ws.lightColor;
                workLight.range = ws.lightRange;
                workLight.intensity = ws.lightIntensity;
                workLight.shadows = LightShadows.None;
                workLightBaseIntensity = ws.lightIntensity;
            }
        }

        static bool TryGetWorkstationSpec(string id, out WorkstationSpec spec)
        {
            switch (id)
            {
                case "npc_t4_smith": // 赤冶：220k 博物馆级唐宋石砌锻炉与木墩铁砧（赤冶立于铁砧与敞口炉膛侧前方，零穿烟囱！）
                    spec = new WorkstationSpec
                    {
                        wsId = "WS01_ForgeAnvil", scale = 0.88f, vfxKind = WorkstationVfxKind.ForgeSparks,
                        hasWarmLight = true, lightColor = new Color(1.0f, 0.50f, 0.14f), lightRange = 4.2f, lightIntensity = 2.0f,
                        fallbackPrimaryLocal = new Vector3(0.08f, 0.855f, 0.60f), fallbackSecondaryLocal = new Vector3(-0.05f, 0.840f, 0.59f),
                        fallbackVfxLocal = new Vector3(0.08f, 0.865f, 0.60f),
                        museumOffsetLocal = new Vector3(-0.56f, 0f, 0.56f), museumYawOffset = -28f
                    };
                    return true;

                case "npc_t2_herb_boy": // 青囊：220k 博物馆级唐宋莲瓣整石药臼、玉杵、编织药篓与双陶罐
                    spec = new WorkstationSpec
                    {
                        wsId = "WS02_HerbMortarTable", scale = 1.0f, vfxKind = WorkstationVfxKind.HerbMist,
                        hasWarmLight = false,
                        fallbackPrimaryLocal = new Vector3(0.04f, 0.60f, 0.54f), fallbackSecondaryLocal = new Vector3(-0.10f, 0.66f, 0.46f),
                        fallbackVfxLocal = new Vector3(0.04f, 0.66f, 0.54f),
                        museumOffsetLocal = new Vector3(0.04f, 0f, 0.58f), museumYawOffset = 0f
                    };
                    return true;

                case "npc_t1_warden": // 玄衡：220k 博物馆级紫檀雕云观星案与青铜龙首浑天仪
                    spec = new WorkstationSpec
                    {
                        wsId = "WS03_StarChartLectern", scale = 1.0f, vfxKind = WorkstationVfxKind.StarIncense,
                        hasWarmLight = true, lightColor = new Color(1.0f, 0.84f, 0.48f), lightRange = 3.0f, lightIntensity = 0.85f,
                        fallbackPrimaryLocal = new Vector3(0.06f, 1.02f, 0.62f), fallbackSecondaryLocal = new Vector3(-0.28f, 1.18f, 0.36f),
                        fallbackVfxLocal = new Vector3(0.28f, 1.08f, 0.68f),
                        museumOffsetLocal = new Vector3(0.12f, 0f, 0.76f), museumYawOffset = -14f
                    };
                    return true;

                case "npc_z7_jade_keeper": // 云袖：220k 博物馆级宋制紫檀嵌玉茶几、青铜博山炉与汝窑青瓷瓶（云袖立于几后零穿裙！）
                    spec = new WorkstationSpec
                    {
                        wsId = "WS04_IncenseTeaStand", scale = 0.90f, vfxKind = WorkstationVfxKind.TeaIncense,
                        hasWarmLight = true, lightColor = new Color(1.0f, 0.70f, 0.36f), lightRange = 3.2f, lightIntensity = 1.05f,
                        fallbackPrimaryLocal = new Vector3(0.16f, 0.94f, 0.56f), fallbackSecondaryLocal = new Vector3(-0.12f, 0.86f, 0.54f),
                        fallbackVfxLocal = new Vector3(0.12f, 1.06f, 0.64f),
                        museumOffsetLocal = new Vector3(0.02f, 0f, 0.68f), museumYawOffset = 0f
                    };
                    return true;

                case "npc_t8_chronicler": // 墨尘：220k 博物馆级唐宋雕花朱漆史案、展卷、铜虎镇纸与笔架（墨尘立于案后挥毫！）
                    spec = new WorkstationSpec
                    {
                        wsId = "WS05_ScholarDesk", scale = 0.96f, vfxKind = WorkstationVfxKind.ScholarMotes,
                        hasWarmLight = true, lightColor = new Color(1.0f, 0.76f, 0.38f), lightRange = 3.4f, lightIntensity = 1.15f,
                        fallbackPrimaryLocal = new Vector3(0.04f, 0.84f, 0.58f), fallbackSecondaryLocal = new Vector3(0.32f, 0.85f, 0.60f),
                        fallbackVfxLocal = new Vector3(0.04f, 0.90f, 0.64f),
                        museumOffsetLocal = new Vector3(0.02f, 0f, 0.70f), museumYawOffset = 0f
                    };
                    return true;

                case "npc_z3_jianmu_elder": // 枯荣老翁：220k 博物馆级唐制青石莲瓣建木古根石钵与石宫灯
                    spec = new WorkstationSpec
                    {
                        wsId = "WS06_JianmuRootShrine", scale = 1.0f, vfxKind = WorkstationVfxKind.JianmuFireflies,
                        hasWarmLight = true, lightColor = new Color(0.42f, 0.86f, 0.56f), lightRange = 3.2f, lightIntensity = 0.95f,
                        fallbackPrimaryLocal = new Vector3(-0.08f, 0.94f, 0.62f), fallbackSecondaryLocal = new Vector3(0.28f, 1.02f, 0.32f),
                        fallbackVfxLocal = new Vector3(0.02f, 0.96f, 0.72f),
                        museumOffsetLocal = new Vector3(0.12f, 0f, 0.76f), museumYawOffset = -10f
                    };
                    return true;

                case "npc_t5_frost_wanderer": // 霜客：220k 博物馆级唐代玄铁兽首三足炭炉、暗红炭木与磨刀石柴捆
                    spec = new WorkstationSpec
                    {
                        wsId = "WS07_FrostBrazier", scale = 1.0f, vfxKind = WorkstationVfxKind.BrazierFire,
                        hasWarmLight = true, lightColor = new Color(1.0f, 0.46f, 0.14f), lightRange = 4.6f, lightIntensity = 2.15f,
                        fallbackPrimaryLocal = new Vector3(-0.06f, 0.88f, 0.62f), fallbackSecondaryLocal = new Vector3(0.34f, 0.88f, 0.30f),
                        fallbackVfxLocal = new Vector3(0.06f, 0.76f, 0.76f),
                        museumOffsetLocal = new Vector3(0.08f, 0f, 0.78f), museumYawOffset = 0f
                    };
                    return true;

                case "npc_t6_thunder_sage": // 震虚：220k 博物馆级唐宋八角雕木嵌青铜八卦罗盘祭案与三清铃
                    spec = new WorkstationSpec
                    {
                        wsId = "WS08_BaguaCompassAltar", scale = 1.0f, vfxKind = WorkstationVfxKind.BaguaSparks,
                        hasWarmLight = true, lightColor = new Color(0.42f, 0.70f, 1.0f), lightRange = 3.4f, lightIntensity = 1.15f,
                        fallbackPrimaryLocal = new Vector3(0.04f, 0.94f, 0.66f), fallbackSecondaryLocal = new Vector3(-0.28f, 1.16f, 0.38f),
                        fallbackVfxLocal = new Vector3(0.02f, 0.96f, 0.74f),
                        museumOffsetLocal = new Vector3(0.02f, 0f, 0.76f), museumYawOffset = 0f
                    };
                    return true;

                case "npc_t9_taibai_envoy": // 引路星官：220k 博物馆级汉白玉莲瓣须弥座朱漆鎏金敕诏御案（使者立于案后零穿模！）
                    spec = new WorkstationSpec
                    {
                        wsId = "WS09_CelestialScrollStand", scale = 0.88f, vfxKind = WorkstationVfxKind.ImperialGold,
                        hasWarmLight = true, lightColor = new Color(1.0f, 0.84f, 0.42f), lightRange = 3.8f, lightIntensity = 1.20f,
                        fallbackPrimaryLocal = new Vector3(0.04f, 1.06f, 0.64f), fallbackSecondaryLocal = new Vector3(-0.24f, 1.02f, 0.52f),
                        fallbackVfxLocal = new Vector3(0.02f, 1.08f, 0.74f),
                        museumOffsetLocal = new Vector3(0.02f, 0f, 0.78f), museumYawOffset = 0f
                    };
                    return true;

                default:
                    spec = default;
                    return false;
            }
        }

        static PropMountSpec[] GetSpecsForNpc(string id)
        {
            switch (id)
            {
                case "npc_t1_warden":
                    return new[]
                    {
                        new PropMountSpec { propId = "NP01_Astrolabe", boneName = "LeftHand",  localOffsetMeters = new Vector3(-0.02f, 0.03f, 0.04f), localEuler = new Vector3(10f, 20f, 6f), uniformScale = 0.88f },
                        new PropMountSpec { propId = "NP02_Fuchen",    boneName = "RightHand", localOffsetMeters = new Vector3(0.03f, -0.01f, 0.04f), localEuler = new Vector3(44f, -26f, -44f), uniformScale = 0.86f },
                    };
                case "npc_t2_herb_boy":
                    return new[]
                    {
                        // 背篓锚在胸椎中背高度（-0.20m，0.72x 缩放），稳贴青囊后背，绝不高耸压在头顶！
                        new PropMountSpec { propId = "NP03_HerbBasket", boneName = "Spine2",   localOffsetMeters = new Vector3(0.00f, -0.20f, -0.20f), localEuler = new Vector3(8f, 0f, 0f), uniformScale = 0.72f },
                        // 玉杵粗捣头位于 -Y (-0.14m)，保持自然竖直朝下，干活时由 2-Bone IK 精准垂直伸入石臼中心！
                        new PropMountSpec { propId = "NP04_JadePestle", boneName = "RightHand",localOffsetMeters = new Vector3(0.00f, 0.00f, 0.02f),  localEuler = new Vector3(6f, 0f, -6f), uniformScale = 1.04f },
                    };
                case "npc_z3_jianmu_elder":
                    return new[]
                    {
                        new PropMountSpec { propId = "NH01_ElderBambooHat", boneName = "Head",      localOffsetMeters = new Vector3(0.00f, 0.09f, 0.00f), localEuler = new Vector3(6f, 0f, 2f), uniformScale = 1.00f },
                        new PropMountSpec { propId = "NP05_AncientStaff",   boneName = "RightHand", localOffsetMeters = new Vector3(-0.14f, 0.16f, 0.08f), localEuler = new Vector3(10f, 22f, 16f), uniformScale = 0.96f },
                    };
                case "npc_t4_smith":
                    return new[]
                    {
                        // 铁锤大锤头位于 +Y (+0.34m)、打击面垂直于柄 (+Z/-Z)，默认前伸平握，干活时由精确打击姿态世界轴驱动！
                        new PropMountSpec { propId = "NP06_ForgeHammer", boneName = "RightHand", localOffsetMeters = new Vector3(0.00f, 0.00f, 0.02f),  localEuler = new Vector3(84f, 0f, 0f), uniformScale = 1.06f },
                        // 火钳夹口位于 +Y (+0.48m)，默认向前平指，干活时精准对准炽红铁胚！
                        new PropMountSpec { propId = "NP07_ForgeTongs",  boneName = "LeftHand",  localOffsetMeters = new Vector3(0.00f, 0.00f, 0.02f),  localEuler = new Vector3(88f, 0f, 0f), uniformScale = 1.00f },
                    };
                case "npc_t5_frost_wanderer":
                    return new[]
                    {
                        new PropMountSpec { propId = "NH02_FrostSwordsmanHat", boneName = "Head",      localOffsetMeters = new Vector3(0.00f, 0.09f, 0.01f),  localEuler = new Vector3(9f, 0f, -3f), uniformScale = 1.02f },
                        // 寒铁长剑垂持于身侧，绝不捅进火盆炭火里！
                        new PropMountSpec { propId = "NP08_FrostSword",        boneName = "RightHand", localOffsetMeters = new Vector3(0.02f, 0.00f, 0.02f),  localEuler = new Vector3(168f, -12f, 18f), uniformScale = 0.94f },
                        new PropMountSpec { propId = "NP09_WineGourd",         boneName = "Hips",      localOffsetMeters = new Vector3(-0.20f, -0.02f, 0.05f), localEuler = new Vector3(6f, 18f, -12f), uniformScale = 0.90f },
                    };
                case "npc_t6_thunder_sage":
                    return new[]
                    {
                        new PropMountSpec { propId = "NH03_ThunderTaoCrown", boneName = "Head",      localOffsetMeters = new Vector3(0.00f, 0.14f, -0.02f), localEuler = new Vector3(4f, 0f, 0f), uniformScale = 0.96f },
                        new PropMountSpec { propId = "NP10_ThunderBell",     boneName = "LeftHand",  localOffsetMeters = new Vector3(-0.01f, 0.03f, 0.04f), localEuler = new Vector3(10f, 14f, 8f), uniformScale = 1.04f },
                        new PropMountSpec { propId = "NP11_PeachSword",      boneName = "RightHand", localOffsetMeters = new Vector3(0.02f, 0.01f, 0.04f),  localEuler = new Vector3(72f, -14f, -12f), uniformScale = 0.94f },
                    };
                case "npc_z7_jade_keeper":
                    return new[]
                    {
                        new PropMountSpec { propId = "NP12_JadeFan", boneName = "RightHand", localOffsetMeters = new Vector3(0.01f, 0.02f, 0.03f), localEuler = new Vector3(26f, -24f, -16f), uniformScale = 0.94f },
                        new PropMountSpec { propId = "NP13_Sachet",  boneName = "Hips",      localOffsetMeters = new Vector3(0.18f, -0.02f, 0.07f), localEuler = new Vector3(4f, 0f, 8f), uniformScale = 0.96f },
                    };
                case "npc_t8_chronicler":
                    return new[]
                    {
                        // 左手竹简低持案侧，不挡真容；右手狼毫笔尖(+Y=+0.298m)翻转向斜下方写字！
                        new PropMountSpec { propId = "P06_SkyBookSlip",       boneName = "LeftHand",  localOffsetMeters = new Vector3(-0.02f, -0.02f, 0.02f), localEuler = new Vector3(68f, 16f, -12f), uniformScale = 0.44f, isCommonPropFolder = true },
                        new PropMountSpec { propId = "NP14_CalligraphyBrush", boneName = "RightHand", localOffsetMeters = new Vector3(0.00f, 0.00f, 0.02f),   localEuler = new Vector3(156f, 0f, -12f), uniformScale = 1.02f },
                    };
                case "npc_t9_taibai_envoy":
                    return new[]
                    {
                        new PropMountSpec { propId = "NH04_ImperialOfficialHat", boneName = "Head",      localOffsetMeters = new Vector3(0.00f, 0.07f, -0.01f), localEuler = new Vector3(3f, 0f, 0f), uniformScale = 1.00f },
                        new PropMountSpec { propId = "NP15_JadeHuTablet",        boneName = "RightHand", localOffsetMeters = new Vector3(-0.05f, 0.04f, 0.05f), localEuler = new Vector3(14f, -10f, 10f), uniformScale = 0.98f },
                    };
                default:
                    return new[]
                    {
                        new PropMountSpec { propId = "NP02_Fuchen", boneName = "RightHand", localOffsetMeters = new Vector3(0.00f, 0.01f, 0.03f), localEuler = new Vector3(20f, -12f, -14f), uniformScale = 0.92f },
                    };
            }
        }

        Transform MountPropOnBone(Transform bone, GameObject prefab, PropMountSpec sp)
        {
            Vector3 ps = bone.lossyScale;
            float avgScale = (Mathf.Abs(ps.x) + Mathf.Abs(ps.y) + Mathf.Abs(ps.z)) / 3f;
            float invScale = 1f / Mathf.Max(avgScale, 1e-5f);

            // 若挂载于五指手骨 (RightHand/LeftHand)，自动计算真实卷握掌心窝中心，彻底消灭道具插穿手腕与空握！
            Vector3 anchorPos = bone.position + visualRoot.TransformDirection(sp.localOffsetMeters);
            bool isRightHand = string.Equals(sp.boneName, "RightHand", StringComparison.OrdinalIgnoreCase);
            bool isLeftHand  = string.Equals(sp.boneName, "LeftHand",  StringComparison.OrdinalIgnoreCase);
            if (isRightHand || isLeftHand)
            {
                string pfx = isRightHand ? "RightHand" : "LeftHand";
                Transform mid1 = FindBone(bone, pfx + "Middle1");
                Transform mid2 = FindBone(bone, pfx + "Middle2");
                Transform mid3 = FindBone(bone, pfx + "Middle3");
                Transform thm1 = FindBone(bone, pfx + "Thumb1");
                if (mid1 != null && mid2 != null)
                {
                    Quaternion s1 = mid1.localRotation, s2 = mid2.localRotation;
                    Quaternion s3 = mid3 != null ? mid3.localRotation : Quaternion.identity;
                    mid1.localRotation = s1 * Quaternion.Euler(62f, 0f, 0f);
                    mid2.localRotation = s2 * Quaternion.Euler(74f, 0f, 0f);
                    if (mid3 != null) mid3.localRotation = s3 * Quaternion.Euler(48f, 0f, 0f);

                    Vector3 cup = mid1.position * 0.40f + mid2.position * 0.34f
                                + (mid3 != null ? mid3.position : mid2.position) * 0.14f
                                + (thm1 != null ? thm1.position : bone.position) * 0.12f;

                    mid1.localRotation = s1;
                    mid2.localRotation = s2;
                    if (mid3 != null) mid3.localRotation = s3;

                    // 仅保留小幅道具微调偏移（避免把道具拉回手腕后方）
                    Vector3 fineOff = new Vector3(
                        Mathf.Clamp(sp.localOffsetMeters.x, -0.025f, 0.025f) * 0.45f,
                        Mathf.Clamp(sp.localOffsetMeters.y, -0.025f, 0.025f) * 0.45f,
                        Mathf.Clamp(sp.localOffsetMeters.z, -0.025f, 0.025f) * 0.35f);
                    anchorPos = cup + visualRoot.TransformDirection(fineOff);
                }
            }

            var holder = new GameObject($"MountedNpcProp_{sp.propId}");
            holder.transform.position = anchorPos;
            holder.transform.rotation = visualRoot.rotation * Quaternion.Euler(sp.localEuler);
            holder.transform.localScale = Vector3.one * sp.uniformScale;
            holder.transform.SetParent(bone, true);

            var inst = Instantiate(prefab, holder.transform);
            inst.name = sp.propId;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            if (float.IsNaN(holder.transform.localScale.x) || holder.transform.localScale.sqrMagnitude < 1e-10f)
                holder.transform.localScale = Vector3.one * (invScale * sp.uniformScale);
            return holder.transform;
        }

        /// <summary>供编辑器合影/近景触点检视/20fps动图显式驱动干活姿态与粒子步进。</summary>
        public void EvaluatePreviewStance(float phaseSec = 1.2f, float forcedWorkWeight = 1.0f)
        {
            workWeight = Mathf.Clamp01(forcedWorkWeight);
            ResetDynamicToolsToBase();
            ApplySignatureMicroMotion(phaseSec);
            ApplyWorkstationCraftMotion(phaseSec, workWeight, isPreview: true);
            if (hasFiveFingerRig) ApplyFiveFingerGripPose(workWeight);
            if (ambientVfx != null) ambientVfx.Simulate(phaseSec + 1.5f, true, true);
            if (impactBurstVfx != null && npcId == "npc_t4_smith")
            {
                float cyc = Mathf.Repeat(phaseSec * 0.72f, 1f);
                if (cyc >= 0.42f && cyc <= 0.85f)
                {
                    impactBurstVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    impactBurstVfx.Emit(18);
                    impactBurstVfx.Simulate((cyc - 0.42f) * 0.82f, true, false);
                }
            }
            else if (impactBurstVfx != null && npcId == "npc_t2_herb_boy")
            {
                float cyc = Mathf.Repeat(phaseSec * 1.15f, 1f);
                if (cyc >= 0.48f && cyc <= 0.90f)
                {
                    impactBurstVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    impactBurstVfx.Emit(6);
                    impactBurstVfx.Simulate((cyc - 0.48f) * 0.65f, true, false);
                }
            }
        }

        void LateUpdate()
        {
            if (visualRoot == null) return;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
            float t = Time.unscaledTime + seed;

            // 1) 判断进入「干活模式」还是「收手迎客模式」（玩家 <= 4.6m 或对话打开时平滑停手迎客！）
            bool wantWork = workstationRoot != null && !DialogueManager.IsOpen;
            if (wantWork)
            {
                if (cachedAgent != null && cachedAgent.CurrentState == NpcAutonomousAgent.BehaviorState.CombatReact)
                    wantWork = false;
                else
                {
                    var player = ResolvePlayer();
                    if (player != null)
                    {
                        float dist = Vector3.Distance(player.position, transform.position);
                        if (dist <= 4.6f) wantWork = false;
                        else if (dist < 5.6f && workWeight < 0.5f) wantWork = false;
                    }
                }
            }

            workWeight = Mathf.MoveTowards(workWeight, wantWork ? 1f : 0f, dt * 2.2f);

            // 干活时平滑转回面向工坊前方核心器物
            if (wantWork && hasHomeForward && workWeight > 0.35f)
            {
                Quaternion homeQ = Quaternion.LookRotation(homeForward, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, homeQ, 1f - Mathf.Exp(-3.8f * dt));
            }

            ResetDynamicToolsToBase();

            if (mountedProps.Count > 0)
                ApplySignatureMicroMotion(t);

            if (workWeight > 0.01f)
                ApplyWorkstationCraftMotion(t, workWeight, isPreview: false);
            if (hasFiveFingerRig)
                ApplyFiveFingerGripPose(workWeight);

            // 工坊暖火光微幅呼吸摇曳
            if (workLight != null)
            {
                float flick = 0.88f + 0.12f * Mathf.Sin(t * 7.3f) + 0.06f * Mathf.Cos(t * 13.1f);
                workLight.intensity = workLightBaseIntensity * flick;
            }
        }

        void ResetDynamicToolsToBase()
        {
            if (hammerTransform != null) hammerTransform.localRotation = hammerBaseRot;
            if (tongsTransform != null) tongsTransform.localRotation = tongsBaseRot;
            if (pestleTransform != null) pestleTransform.localRotation = pestleBaseRot;
            if (brushTransform != null) brushTransform.localRotation = brushBaseRot;
            if (swordTransform != null) swordTransform.localRotation = swordBaseRot;
            if (slipTransform != null) slipTransform.localRotation = slipBaseRot;
        }

        void ApplySignatureMicroMotion(float t)
        {
            if (astrolabeTransform != null)
                astrolabeTransform.localRotation = astrolabeBaseRot * Quaternion.Euler(0f, (t * 24f) % 360f, 0f);
            if (fanTransform != null)
                fanTransform.localRotation = fanBaseRot * Quaternion.Euler(Mathf.Sin(t * 2.4f) * (6f + 10f * workWeight), Mathf.Cos(t * 1.4f) * 5f, 0f);
            if (bellTransform != null)
            {
                float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 0.9f)), 4f);
                bellTransform.localRotation = bellBaseRot * Quaternion.Euler(Mathf.Sin(t * 14f) * (8f + 10f * workWeight) * pulse, 0f, 0f);
            }
            if (sachetTransform != null)
                sachetTransform.localRotation = sachetBaseRot * Quaternion.Euler(Mathf.Sin(t * 1.5f) * 4f, 0f, Mathf.Cos(t * 1.2f) * 3.5f);
            if (gourdTransform != null)
                gourdTransform.localRotation = gourdBaseRot * Quaternion.Euler(Mathf.Sin(t * 1.2f) * 3.5f, 0f, Mathf.Cos(t * 1.0f) * 3.5f);
        }

        /// <summary>
        /// 解析 2-Bone 手臂 IK + 工具世界空间触点精瞄：
        /// 每个工匠的手与器具均直接锁定 FBX 内嵌 Marker_PrimaryTarget / Marker_SecondaryTarget 毫米级世界坐标！
        /// </summary>
        void ApplyWorkstationCraftMotion(float t, float w, bool isPreview)
        {
            if (w < 0.01f) return;
            if (!TryGetWorkstationSpec(npcId, out var ws)) return;

            Vector3 charRight = transform.right;
            Vector3 charUp = transform.up;
            Vector3 charFwd = transform.forward;
            Vector3 pPrimary = GetPrimaryTargetWS(ws);
            Vector3 pSecondary = GetSecondaryTargetWS(ws);

            // 自然解剖学肘部极向量：向后、向下、略微向外（绝不反关节、绝不架鸡翅！）
            Vector3 rightElbowPole = (-charUp * 0.62f - charFwd * 0.52f + charRight * 0.58f).normalized;
            Vector3 leftElbowPole  = (-charUp * 0.62f - charFwd * 0.52f - charRight * 0.58f).normalized;

            switch (npcId)
            {
                case "npc_t4_smith":
                {
                    // 【赤冶·天工铁匠铺真打铁】：1.38s/锤真实铁匠节奏
                    // 0.00..0.34: 稳健蓄力举锤（铁锤头清晰可见于右肩前上方，绝不冲出画面）
                    // 0.34..0.44: 爆发疾落砸中炽红铁胚！（锤面毫米级紧贴 pPrimary + 炽金火花四溅！）
                    // 0.44..0.60: 锤头短促回弹
                    // 0.60..1.00: 轻放回位、端详火候准备下一锤
                    float cyc = Mathf.Repeat(t * 0.72f, 1f);
                    float lift01, pitchDeg, spineLean;
                    if (cyc < 0.34f)
                    {
                        float u = Mathf.SmoothStep(0f, 1f, cyc / 0.34f);
                        lift01 = Mathf.Lerp(0.18f, 1.0f, u);
                        pitchDeg = Mathf.Lerp(10f, 52f, u);
                        spineLean = Mathf.Lerp(6f, -2f, u);
                    }
                    else if (cyc < 0.44f)
                    {
                        float u = (cyc - 0.34f) / 0.10f;
                        float u2 = u * u;
                        lift01 = Mathf.Lerp(1.0f, 0.0f, u2);
                        pitchDeg = Mathf.Lerp(52f, 0f, u2);
                        spineLean = Mathf.Lerp(-2f, 10f, u);
                    }
                    else if (cyc < 0.60f)
                    {
                        float u = Mathf.SmoothStep(0f, 1f, (cyc - 0.44f) / 0.16f);
                        lift01 = Mathf.Lerp(0.0f, 0.22f, u);
                        pitchDeg = Mathf.Lerp(0f, 14f, u);
                        spineLean = Mathf.Lerp(10f, 6f, u);
                    }
                    else
                    {
                        float u = (cyc - 0.60f) / 0.40f;
                        lift01 = 0.22f - Mathf.Sin(u * Mathf.PI) * 0.04f;
                        pitchDeg = 14f - Mathf.Sin(u * Mathf.PI) * 4f;
                        spineLean = 6f;
                    }

                    if (!isPreview && impactBurstVfx != null && prevWorkCyclePhase < 0.43f && cyc >= 0.43f)
                        impactBurstVfx.Emit(18);
                    prevWorkCyclePhase = cyc;

                    RotateBoneWorld(spine2Bone, charRight, spineLean * w);
                    RotateBoneWorld(headBone, charRight, 15f * w);

                    // 1) 右手锻锤精确几何解算：NP06_ForgeHammer 局部 +Y 为柄->锤头(0.34m)，局部 +Z 为大铁锤打击面(0.105m)！
                    Vector3 anvilDir = (charFwd * 0.90f - charRight * 0.42f).normalized;
                    Vector3 swingSideAxis = Vector3.Cross(charUp, anvilDir).normalized;
                    Vector3 handleDir = (Quaternion.AngleAxis(-pitchDeg, swingSideAxis) * anvilDir).normalized;
                    Vector3 strikeDown = Vector3.Cross(swingSideAxis, handleDir).normalized;
                    if (Vector3.Dot(strikeDown, -charUp) < 0f) strikeDown = -strikeDown;

                    // 落锤点 (lift01=0, pitchDeg=0)：右手位于铁胚后上方，确保锤头底面(hand + handleDir*0.34 + strikeDown*0.105)精准命中 pPrimary！
                    Vector3 impactHandWS = pPrimary - anvilDir * 0.34f + charUp * 0.105f;
                    Vector3 rightHandGoal = impactHandWS + charUp * (lift01 * 0.34f) - anvilDir * (lift01 * 0.12f) + charRight * (lift01 * 0.06f);
                    SolveTwoBoneArmIK(rightArmBone, rightForeArmBone, rightHandBone, rightHandGoal, rightElbowPole, w);

                    if (hammerTransform != null)
                    {
                        // LookRotation(forward=+Z=strikeDown, up=+Y=handleDir) -> 铁锤大头清晰水平横置、打击面直冲炽红铁胚！
                        Quaternion targetHammerRot = Quaternion.LookRotation(strikeDown, handleDir);
                        hammerTransform.rotation = Quaternion.Slerp(hammerTransform.rotation, targetHammerRot, w);
                    }

                    // 2) 左手火钳精确解算：NP07_ForgeTongs 局部 +Y 为夹口方向(0.46m)，稳稳夹住炽红铁胚左侧！
                    float tongRoll = Mathf.Sin(t * 1.1f) * 8f;
                    Vector3 leftHandGoal = pSecondary - charFwd * 0.36f - charRight * 0.11f + charUp * 0.085f;
                    SolveTwoBoneArmIK(leftArmBone, leftForeArmBone, leftHandBone, leftHandGoal, leftElbowPole, w);
                    if (tongsTransform != null && leftHandBone != null)
                    {
                        Vector3 toBillet = (pSecondary - tongsTransform.position).normalized;
                        Vector3 tongsFlatUp = Vector3.ProjectOnPlane(charUp, toBillet).normalized;
                        if (tongsFlatUp.sqrMagnitude < 1e-4f) tongsFlatUp = charUp;
                        tongsFlatUp = Quaternion.AngleAxis(tongRoll, toBillet) * tongsFlatUp;
                        // LookRotation(forward=+Z=tongsFlatUp, up=+Y=toBillet) -> 钳口直指铁胚、钳片自然平夹！
                        Quaternion targetTongsRot = Quaternion.LookRotation(tongsFlatUp, toBillet);
                        tongsTransform.rotation = Quaternion.Slerp(tongsTransform.rotation, targetTongsRot, w);
                    }
                    break;
                }

                case "npc_t2_herb_boy":
                {
                    // 【青囊·晾药棚整石药臼真捣药】：躯干稳健绝不乱晃，右手玉杵沿臼心严格竖直上下捣研，左手稳扶石臼沿！
                    float cyc = Mathf.Repeat(t * 1.15f, 1f);
                    float lift01, grindTwistDeg;
                    if (cyc < 0.36f)
                    {
                        lift01 = Mathf.SmoothStep(0f, 1f, cyc / 0.36f);
                        grindTwistDeg = 0f;
                    }
                    else if (cyc < 0.50f)
                    {
                        float u = (cyc - 0.36f) / 0.14f;
                        lift01 = 1f - u * u; // 干脆利落竖直捣下！
                        grindTwistDeg = 0f;
                    }
                    else if (cyc < 0.80f)
                    {
                        float u = (cyc - 0.50f) / 0.30f;
                        lift01 = 0.02f * Mathf.Sin(u * Mathf.PI); // 臼底扎实轻研半圈！
                        grindTwistDeg = Mathf.Sin(u * Mathf.PI * 2f) * 20f;
                    }
                    else
                    {
                        float u = (cyc - 0.80f) / 0.20f;
                        lift01 = Mathf.Lerp(0f, 0.08f, u);
                        grindTwistDeg = 0f;
                    }

                    if (!isPreview && impactBurstVfx != null && prevWorkCyclePhase < 0.49f && cyc >= 0.49f)
                        impactBurstVfx.Emit(6);
                    prevWorkCyclePhase = cyc;

                    // 稳健专注的微倾姿态（零来回摇晃！微倾 11° 让 1.48m 青囊肩部前移，手臂舒适直达石臼正中心）
                    RotateBoneWorld(spine2Bone, charRight, (11f + (1f - lift01) * 1.2f) * w);
                    RotateBoneWorld(headBone, charRight, 16f * w);

                    // 右手直接沿石臼中心竖直轴运动：NP04_JadePestle 粗捣头在 -Y(-0.14m)
                    // 臼底点 handY = pPrimary.y + 0.115 -> 玉杵捣头正好深入高脚石臼正中央草药堆！
                    // 提杵点 handY = pPrimary.y + 0.275 -> 玉杵捣头刚好悬于石臼沿正上方，严格同轴零跑偏！
                    Vector3 rightHandGoal = pPrimary + charUp * (0.115f + lift01 * 0.160f);
                    SolveTwoBoneArmIK(rightArmBone, rightForeArmBone, rightHandBone, rightHandGoal, rightElbowPole, w);
                    if (pestleTransform != null)
                    {
                        Vector3 pestleUp = (charUp + charFwd * 0.04f).normalized;
                        Vector3 pestleFwd = Vector3.ProjectOnPlane(charFwd, pestleUp).normalized;
                        pestleFwd = Quaternion.AngleAxis(grindTwistDeg, pestleUp) * pestleFwd;
                        Quaternion targetPestleRot = Quaternion.LookRotation(pestleFwd, pestleUp);
                        pestleTransform.rotation = Quaternion.Slerp(pestleTransform.rotation, targetPestleRot, w);
                    }

                    // 左手自然稳扶石药臼左侧边缘
                    Vector3 leftHandGoal = pSecondary + charUp * 0.025f;
                    SolveTwoBoneArmIK(leftArmBone, leftForeArmBone, leftHandBone, leftHandGoal, leftElbowPole, w);
                    break;
                }

                case "npc_t8_chronicler":
                {
                    // 【墨尘·天禄书斋伏案挥毫】：NP14_CalligraphyBrush 狼毫笔尖位于 +Y(+0.298m)！
                    // 笔尖朝下斜贴史卷行笔写字 + 定时右移蘸端砚墨池，左手低执竹简稳按卷角（绝不挡脸！）
                    float cyc = Mathf.Repeat(t * 0.28f, 1f);
                    Vector3 tipGoal;
                    if (cyc < 0.20f)
                    {
                        float u = Mathf.Sin((cyc / 0.20f) * Mathf.PI);
                        tipGoal = Vector3.Lerp(pPrimary + charRight * 0.12f, pSecondary, u) + charUp * (0.045f * (1f - u) + 0.010f);
                    }
                    else
                    {
                        float u = (cyc - 0.20f) / 0.80f;
                        float colShift = Mathf.Lerp(-0.10f, 0.12f, u);
                        float strokeZ = Mathf.Sin(u * Mathf.PI * 8f) * 0.055f;
                        float strokeX = Mathf.Cos(u * Mathf.PI * 12f) * 0.020f;
                        tipGoal = pPrimary + charRight * (colShift + strokeX) + charFwd * strokeZ + charUp * 0.012f;
                    }

                    RotateBoneWorld(spine2Bone, charRight, 9f * w);
                    RotateBoneWorld(headBone, charRight, 17f * w);

                    // 狼毫笔尖方向(+Y)：斜向下直落纸面
                    Vector3 brushTipDir = (-charUp * 0.86f + charFwd * 0.42f - charRight * 0.26f).normalized;
                    Vector3 rightHandGoal = tipGoal - brushTipDir * 0.275f;
                    SolveTwoBoneArmIK(rightArmBone, rightForeArmBone, rightHandBone, rightHandGoal, rightElbowPole, w);
                    if (brushTransform != null)
                    {
                        Vector3 brushSide = Vector3.ProjectOnPlane(charFwd, brushTipDir).normalized;
                        Quaternion targetBrushRot = Quaternion.LookRotation(brushSide, brushTipDir);
                        brushTransform.rotation = Quaternion.Slerp(brushTransform.rotation, targetBrushRot, w);
                    }

                    // 左手低垂案左沿稳按竹简，完全露出真容！
                    Vector3 leftHandGoal = pPrimary - charRight * 0.28f - charFwd * 0.06f + charUp * 0.09f;
                    SolveTwoBoneArmIK(leftArmBone, leftForeArmBone, leftHandBone, leftHandGoal, leftElbowPole, w);
                    if (slipTransform != null)
                    {
                        Vector3 slipUp = (charFwd * 0.65f + charUp * 0.72f + charRight * 0.22f).normalized;
                        Vector3 slipFwd = Vector3.ProjectOnPlane(charUp, slipUp).normalized;
                        slipTransform.rotation = Quaternion.Slerp(slipTransform.rotation, Quaternion.LookRotation(slipFwd, slipUp), w);
                    }
                    break;
                }

                case "npc_z7_jade_keeper":
                {
                    // 【云袖·玉庭月窗品香轩】：右手在博山香炉旁优雅轻摇青玉纨扇，左手端庄护茶盏（零僵直侧伸！）
                    float fanWave = Mathf.Sin(t * 2.6f);
                    RotateBoneWorld(spine2Bone, charRight, (5f + Mathf.Sin(t * 1.1f) * 1.2f) * w);
                    RotateBoneWorld(headBone, charRight, 11f * w);
                    RotateBoneWorld(headBone, charFwd, Mathf.Sin(t * 1.1f) * 3.0f * w);

                    Vector3 rightHandGoal = pPrimary + charRight * (0.14f + fanWave * 0.055f) - charFwd * 0.14f + charUp * (0.04f + Mathf.Cos(t * 2.6f) * 0.025f);
                    SolveTwoBoneArmIK(rightArmBone, rightForeArmBone, rightHandBone, rightHandGoal, rightElbowPole, w);
                    Vector3 leftHandGoal = pSecondary - charRight * 0.06f - charFwd * 0.14f + charUp * 0.04f;
                    SolveTwoBoneArmIK(leftArmBone, leftForeArmBone, leftHandBone, leftHandGoal, leftElbowPole, w);
                    break;
                }

                case "npc_t1_warden":
                {
                    // 【玄衡·观星雅座】：保广袖飘展自然！前臂优雅托转黄金星盘、右手拂尘轻点星图经案
                    float sweep = Mathf.Sin(t * 1.35f);
                    float lift = Mathf.Cos(t * 1.35f);
                    RotateBoneWorld(spine2Bone, charRight, (4.5f + lift * 1.4f) * w);
                    RotateBoneWorld(headBone, charRight, (11f + sweep * 2.5f) * w);
                    RotateBoneWorld(leftArmBone, charRight, -14f * w);
                    RotateBoneWorld(leftForeArmBone, charRight, -24f * w);
                    RotateBoneWorld(rightArmBone, charRight, (-12f + lift * 5f) * w);
                    RotateBoneWorld(rightForeArmBone, charRight, (-24f + sweep * 10f) * w);
                    RotateBoneWorld(rightForeArmBone, charUp, sweep * 10f * w);
                    break;
                }

                case "npc_z3_jianmu_elder":
                {
                    // 【枯荣老翁·建木古根石灯憩所】：右手稳拄古木灵杖，左手轻探古石盆抚护翠绿建木嫩芽！
                    float gentle = Mathf.Sin(t * 1.15f);
                    RotateBoneWorld(spine2Bone, charRight, (7f + gentle * 1.5f) * w);
                    RotateBoneWorld(headBone, charRight, 14f * w);
                    Vector3 leftHandGoal = pPrimary + charUp * (0.05f + gentle * 0.035f) + charRight * (Mathf.Cos(t * 0.9f) * 0.04f);
                    SolveTwoBoneArmIK(leftArmBone, leftForeArmBone, leftHandBone, leftHandGoal, leftElbowPole, w);
                    break;
                }

                case "npc_t5_frost_wanderer":
                {
                    // 【霜客·寒峰避风营火棚】：左手稳伸三足铸铁篝火盆上方烤火取暖，右手垂持寒铁剑于右身侧（绝不戳进炭火！）
                    float warm = Mathf.Sin(t * 1.8f);
                    RotateBoneWorld(spine2Bone, charRight, 7f * w);
                    RotateBoneWorld(headBone, charRight, 12f * w);

                    Vector3 leftHandGoal = pPrimary + charUp * (warm * 0.025f) + charRight * (Mathf.Cos(t * 1.2f) * 0.035f);
                    SolveTwoBoneArmIK(leftArmBone, leftForeArmBone, leftHandBone, leftHandGoal, leftElbowPole, w);

                    // 右手持剑安稳立于右身侧外沿，剑尖斜指青石地面！
                    Vector3 rightHandGoal = pSecondary;
                    SolveTwoBoneArmIK(rightArmBone, rightForeArmBone, rightHandBone, rightHandGoal, rightElbowPole, w);
                    if (swordTransform != null)
                    {
                        Vector3 bladeDir = (-charUp * 0.90f + charRight * 0.34f - charFwd * 0.25f).normalized;
                        Vector3 flatSide = Vector3.ProjectOnPlane(charFwd, bladeDir).normalized;
                        swordTransform.rotation = Quaternion.Slerp(swordTransform.rotation, Quaternion.LookRotation(flatSide, bladeDir), w);
                    }
                    break;
                }

                case "npc_t6_thunder_sage":
                {
                    // 【震虚·雷泽八卦法坛】：左手轻振三清雷铃，右手桃木剑在八卦铜案罗盘上方划动雷符（保广袖舒展！）
                    float traceX = Mathf.Sin(t * 2.1f);
                    float traceY = Mathf.Cos(t * 1.7f);
                    RotateBoneWorld(spine2Bone, charRight, 4.5f * w);
                    RotateBoneWorld(headBone, charRight, 11f * w);
                    RotateBoneWorld(leftArmBone, charRight, -14f * w);
                    RotateBoneWorld(leftForeArmBone, charRight, (-24f + Mathf.Sin(t * 4.5f) * 6f) * w);
                    RotateBoneWorld(rightArmBone, charRight, (-14f + traceY * 5f) * w);
                    RotateBoneWorld(rightForeArmBone, charRight, (-24f + traceY * 8f) * w);
                    RotateBoneWorld(rightForeArmBone, charUp, traceX * 14f * w);
                    break;
                }

                case "npc_t9_taibai_envoy":
                {
                    // 【引路星官·南天门敕诏仪仗台】：威严肃立白玉丹陛敕诏高座前，捧玉笏端详天庭金诏！
                    float calm = Mathf.Sin(t * 0.95f);
                    RotateBoneWorld(spine2Bone, charRight, (3.5f + calm * 1.2f) * w);
                    RotateBoneWorld(headBone, charRight, (9f + calm * 2.0f) * w);
                    RotateBoneWorld(rightArmBone, charRight, -14f * w);
                    RotateBoneWorld(rightForeArmBone, charRight, -28f * w);
                    break;
                }
            }
        }

        void SolveTwoBoneArmIK(Transform upper, Transform lower, Transform hand, Vector3 targetWS, Vector3 elbowPoleDirWS, float weight)
        {
            if (upper == null || lower == null || hand == null || weight < 0.01f) return;
            if (!GuardBone(upper) || !GuardBone(lower)) return;

            Vector3 pA = upper.position;
            Vector3 pB = lower.position;
            Vector3 pC = hand.position;
            float len1 = Vector3.Distance(pA, pB);
            float len2 = Vector3.Distance(pB, pC);
            if (len1 < 0.02f || len2 < 0.02f) return;

            Vector3 goalWS = Vector3.Lerp(pC, targetWS, Mathf.Clamp01(weight));
            Vector3 toGoal = goalWS - pA;
            if (toGoal.sqrMagnitude < 1e-6f) return;
            float minReach = Mathf.Abs(len1 - len2) + 0.025f;
            float maxReach = (len1 + len2) * 0.985f;
            float dist = Mathf.Clamp(toGoal.magnitude, minReach, maxReach);
            Vector3 dirT = toGoal.normalized;

            float cosA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float angA = Mathf.Acos(cosA);

            Vector3 pole = Vector3.ProjectOnPlane(elbowPoleDirWS, dirT);
            if (pole.sqrMagnitude < 1e-4f) pole = Vector3.ProjectOnPlane(pB - pA, dirT);
            if (pole.sqrMagnitude < 1e-4f) pole = Vector3.down;
            pole.Normalize();

            Vector3 desiredElbow = pA + (dirT * Mathf.Cos(angA) + pole * Mathf.Sin(angA)) * len1;
            Quaternion rotUpper = Quaternion.FromToRotation((pB - pA).normalized, (desiredElbow - pA).normalized);
            upper.rotation = rotUpper * upper.rotation;

            Vector3 newB = lower.position;
            Vector3 newC = hand.position;
            Vector3 curLower = newC - newB;
            Vector3 desLower = goalWS - newB;
            if (curLower.sqrMagnitude > 1e-6f && desLower.sqrMagnitude > 1e-6f)
            {
                Quaternion rotLower = Quaternion.FromToRotation(curLower.normalized, desLower.normalized);
                lower.rotation = rotLower * lower.rotation;
            }
        }

        bool GuardBone(Transform bone)
        {
            if (bone == null) return false;
            if (!Application.isPlaying) return true;
            if (poseKeeper == null && visualRoot != null)
                poseKeeper = NineHeavenV4BonePoseKeeper.GetOrAdd(visualRoot);
            return poseKeeper != null && poseKeeper.RecordBeforeModify(bone);
        }

        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        void CacheFingerBones()
        {
            rightFingers = new Transform[5, 3];
            leftFingers = new Transform[5, 3];
            int found = 0;
            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 3; j++)
                {
                    var rf = FindBone(visualRoot, $"RightHand{FingerNames[f]}{j + 1}");
                    var lf = FindBone(visualRoot, $"LeftHand{FingerNames[f]}{j + 1}");
                    rightFingers[f, j] = rf;
                    leftFingers[f, j] = lf;
                    if (rf != null) found++;
                    if (lf != null) found++;
                }
            }
            hasFiveFingerRig = found >= 10;
        }

        void CurlFinger(Transform[,] hand, int fingerIdx, float deg1, float deg2, float deg3, float spreadY = 0f)
        {
            if (hand == null) return;
            Transform b1 = hand[fingerIdx, 0];
            Transform b2 = hand[fingerIdx, 1];
            Transform b3 = hand[fingerIdx, 2];
            if (b1 != null && GuardBone(b1))
                b1.localRotation *= Quaternion.Euler(deg1, spreadY, 0f);
            if (b2 != null && GuardBone(b2))
                b2.localRotation *= Quaternion.Euler(deg2, 0f, 0f);
            if (b3 != null && GuardBone(b3))
                b3.localRotation *= Quaternion.Euler(deg3, 0f, 0f);
        }

        void ApplyHandPowerGrip(Transform[,] hand, float grip, float thumbSign)
        {
            // grip=0: 自然松弛真人手指微曲阶梯（彻底告别僵直假人摊平掌！）; grip=1: 紧实包裹器物柄握持！
            float g = Mathf.Clamp01(grip);
            CurlFinger(hand, 0, Mathf.Lerp(14f, 44f, g), Mathf.Lerp(10f, 38f, g), Mathf.Lerp(8f, 28f, g), thumbSign * Mathf.Lerp(10f, 24f, g));
            CurlFinger(hand, 1, Mathf.Lerp(14f, 62f, g), Mathf.Lerp(18f, 74f, g), Mathf.Lerp(12f, 48f, g));
            CurlFinger(hand, 2, Mathf.Lerp(18f, 66f, g), Mathf.Lerp(22f, 78f, g), Mathf.Lerp(14f, 50f, g));
            CurlFinger(hand, 3, Mathf.Lerp(22f, 68f, g), Mathf.Lerp(26f, 80f, g), Mathf.Lerp(16f, 52f, g));
            CurlFinger(hand, 4, Mathf.Lerp(26f, 70f, g), Mathf.Lerp(30f, 80f, g), Mathf.Lerp(18f, 54f, g));
        }

        void ApplyFiveFingerGripPose(float w)
        {
            // 按职业区分真实 5 指握持（铁锤/火钳/玉杵/狼毫执笔/青玉团扇/拂尘星盘），待机对话时同样保持自然真人松弛指姿！
            switch (npcId)
            {
                case "npc_t4_smith":
                    ApplyHandPowerGrip(rightFingers, Mathf.Lerp(0.86f, 1.0f, w), +1f);
                    ApplyHandPowerGrip(leftFingers,  Mathf.Lerp(0.82f, 1.0f, w), -1f);
                    break;
                case "npc_t2_herb_boy":
                    ApplyHandPowerGrip(rightFingers, Mathf.Lerp(0.84f, 1.0f, w), +1f);
                    ApplyHandPowerGrip(leftFingers,  Mathf.Lerp(0.18f, 0.56f, w), -1f);
                    break;
                case "npc_t8_chronicler":
                    // 宋代三指执笔势：拇指+食指+中指轻捏笔杆，无名指与小指雅致半曲
                    CurlFinger(rightFingers, 0, 32f, 26f, 18f, +18f);
                    CurlFinger(rightFingers, 1, 44f, 54f, 34f);
                    CurlFinger(rightFingers, 2, 48f, 56f, 36f);
                    CurlFinger(rightFingers, 3, 36f, 44f, 26f);
                    CurlFinger(rightFingers, 4, 40f, 46f, 28f);
                    ApplyHandPowerGrip(leftFingers, Mathf.Lerp(0.45f, 0.62f, w), -1f);
                    break;
                case "npc_z7_jade_keeper":
                    // 宫女轻执青玉团扇（五指紧贴扇柄自然包握）+ 左手兰花微舒
                    CurlFinger(rightFingers, 0, 38f, 32f, 22f, +18f);
                    CurlFinger(rightFingers, 1, 56f, 68f, 42f);
                    CurlFinger(rightFingers, 2, 60f, 72f, 44f);
                    CurlFinger(rightFingers, 3, 52f, 62f, 38f);
                    CurlFinger(rightFingers, 4, 38f, 44f, 26f);
                    CurlFinger(leftFingers,  0, 14f, 10f, 8f, -10f);
                    CurlFinger(leftFingers,  1, 14f, 18f, 12f);
                    CurlFinger(leftFingers,  2, 24f, 30f, 18f);
                    CurlFinger(leftFingers,  3, 30f, 36f, 22f);
                    CurlFinger(leftFingers,  4, 18f, 22f, 12f);
                    break;
                case "npc_t1_warden":
                case "npc_t6_thunder_sage":
                case "npc_t9_taibai_envoy":
                    ApplyHandPowerGrip(rightFingers, Mathf.Lerp(0.76f, 0.92f, w), +1f);
                    ApplyHandPowerGrip(leftFingers,  Mathf.Lerp(0.42f, 0.58f, w), -1f);
                    break;
                default:
                    ApplyHandPowerGrip(rightFingers, Mathf.Lerp(0.74f, 0.88f, w), +1f);
                    ApplyHandPowerGrip(leftFingers,  Mathf.Lerp(0.18f, 0.34f, w), -1f);
                    break;
            }
        }

        void RotateBoneWorld(Transform bone, Vector3 worldAxis, float angleDeg)
        {
            if (bone == null || Mathf.Abs(angleDeg) < 0.05f) return;
            if (!GuardBone(bone)) return;
            bone.rotation = Quaternion.AngleAxis(angleDeg, worldAxis) * bone.rotation;
            poseKeeper?.ClampRotationDeviation(bone, 42f);
        }

        Transform ResolvePlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        static Material GetSoftGlowParticleMat()
        {
            if (cachedSoftGlowMat != null) return cachedSoftGlowMat;
            if (cachedSoftGlowTex == null)
            {
                const int N = 64;
                cachedSoftGlowTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N * 2f - 1f;
                        float v = (y + 0.5f) / N * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                        px[y * N + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                cachedSoftGlowTex.SetPixels(px);
                cachedSoftGlowTex.Apply();
            }
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            cachedSoftGlowMat = new Material(sh) { name = "V4_NpcWorkstationVfx_Mat" };
            if (cachedSoftGlowMat.HasProperty("_BaseMap")) cachedSoftGlowMat.SetTexture("_BaseMap", cachedSoftGlowTex);
            if (cachedSoftGlowMat.HasProperty("_MainTex")) cachedSoftGlowMat.SetTexture("_MainTex", cachedSoftGlowTex);
            if (cachedSoftGlowMat.HasProperty("_Surface")) cachedSoftGlowMat.SetFloat("_Surface", 1f);
            if (cachedSoftGlowMat.HasProperty("_Blend")) cachedSoftGlowMat.SetFloat("_Blend", 2f);
            if (cachedSoftGlowMat.HasProperty("_ZWrite")) cachedSoftGlowMat.SetFloat("_ZWrite", 0f);
            cachedSoftGlowMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            cachedSoftGlowMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            cachedSoftGlowMat.renderQueue = 3000;
            return cachedSoftGlowMat;
        }

        void OnDestroy()
        {
            if (workstationRoot != null)
                Destroy(workstationRoot.gameObject);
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

        static Transform FindChildByPrefix(Transform root, string prefix)
        {
            if (root == null) return null;
            if (root.name.StartsWith(prefix, StringComparison.Ordinal)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindChildByPrefix(root.GetChild(i), prefix);
                if (f != null) return f;
            }
            return null;
        }
    }
}
