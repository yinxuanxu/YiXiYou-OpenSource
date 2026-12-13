using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 九重天 · 沿途分重布景与机关完整施工器 (v4 写实精修版)。
    /// 菜单：Tools/造梦西游/⑩ 沿途分重布景与机关重建
    ///       Tools/造梦西游/⑪ 渲染九重天沿途九宫格实机图
    /// 功能：
    ///   1. 全 9 座 AI 天门统一应用双面渲染 Shader (Zaomeng/DoubleSidedStandard)，根治第7重等天门背面透空问题；
    ///   2. 所有沿途资产加载无缝 PBR 贴图+法线贴图，古松与古树采用 Alpha-Cutout 手绘枝叶卡与柔和丁达尔神光；
    ///   3. 精确对齐 Blender-Unity 左右坐标，彻底消灭穿模、重叠双桩与浮空纸片底座；
    ///   4. 所有机关统一周期预警+短暂定身+3.5秒脱困免疫，并保留三处真实可走入的侧向空间与奖励。
    /// </summary>
    [InitializeOnLoad]
    public static class RouteSceneryBuilder
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string RouteModelDir = "Assets/_Game/Models/Realms/Route";
        const string RouteMatDir = "Assets/_Game/Generated/RouteMats";
        const string RouteTexDir = "Assets/_Game/Generated/RouteTex";
        const string RootName = "九重天沿途分重布景";
        const string StampPath = "Assets/_Game/Generated/RouteScenery_v13.stamp";

        static RouteSceneryBuilder()
        {
            EditorApplication.delayCall += TryAutoBuildOnLoad;
        }

        static void TryAutoBuildOnLoad()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (File.Exists(StampPath)) return;
            if (!File.Exists(RouteModelDir + "/T7_AncientTreeCanopy.fbx")) return;

            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != ScenePath)
            {
                if (File.Exists(ScenePath))
                    EditorSceneManager.OpenScene(ScenePath);
                else
                    return;
            }

            Debug.Log("[RouteScenery v4] 检测到精修版沿途资产与双面天门着色器，开始自动重建场景...");
            BuildAll();
            CaptureNineTierSheet();
            Directory.CreateDirectory(Path.GetDirectoryName(StampPath));
            File.WriteAllText(StampPath, System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            AssetDatabase.Refresh();
        }

        [MenuItem("Tools/造梦西游/⑩ 沿途分重布景与机关重建", false, 10)]
        public static void BuildMenu()
        {
            BuildAll();
            CaptureNineTierSheet();
        }

        [MenuItem("Tools/造梦西游/⑪ 渲染九重天沿途九宫格实机图", false, 11)]
        public static void CaptureMenu()
        {
            CaptureNineTierSheet();
        }

        public static void BuildFromCommandLine()
        {
            EditorSceneManager.OpenScene(ScenePath);
            BuildAll();
            CaptureNineTierSheet();
            EditorApplication.Exit(0);
        }

        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            Directory.CreateDirectory(RouteMatDir);
            ConfigureRouteTextureImporters();
            ConfigureRouteFbxImporters();

            // 1. 修复全部 9 座 AI 天门的双面渲染（根治第7重等天门背面剔除透空！）
            FixAllGatesDoubleSided();

            // 2. 重建带精准开口/矮墩/第七重专属藤栏让位/第九重莲瓣矮栏的主路石阶
            StairBuilder.Build();

            // 3. 清理旧的重复亭子、所有粗糙占位地标(含TierLandmark_1..9)、白模方块与旧交替机关
            CleanLegacyPlaceholders();

            // 4. 重建分重布景根节点
            var oldRoot = GameObject.Find(RootName);
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);
            var root = new GameObject(RootName);

            // 5. 分段重构右侧护栏碰撞体，为 T2绕行阶[39.8,52.2]、T3玉台香庭[85.0,96.0]、T5避风亭[185.0,192.0]留出门洞
            RebuildSegmentedRightRailCollider(root.transform);

            // 6. 逐重布置精修资产、真实粒子特效、可走入碰撞与公平周期机关
            BuildTier1_CloudSea(root.transform);
            BuildTier2_StoneForest(root.transform);
            BuildTier3_JadeCourtyard(root.transform);
            BuildTier4_VolcanoBeacon(root.transform);
            BuildTier5_IcePeak(root.transform);
            BuildTier6_ThunderStorm(root.transform);
            BuildTier7_GreatForest(root.transform);
            BuildTier8_PalaceCorridor(root.transform);
            BuildTier9_GoldenSummit(root.transform);

            // 7. 挂载第九重登顶揭示运镜
            SetupSummitRevealCamera();

            // 8. 同步升级场景内 1~9 重妖鸟外貌、前啄骨骼动作与九重差异化元素效果
            int upgradedBirds = BuildTravelBattle.UpgradeTierEnemiesInSceneCore();

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[RouteScenery v4] 九重天写实精修布景、全双面天门、三层香炉真烟与 " + upgradedBirds + " 只九重妖鸟构建完成！");
        }

        static void FixAllGatesDoubleSided()
        {
            // 先调用 AIMaterialFixer 让所有 AIGateMat_1..9 切换到 Zaomeng/DoubleSidedStandard
            AIMaterialFixer.Fix();

            var dsShader = Shader.Find("Zaomeng/DoubleSidedStandard");
            for (int i = 1; i <= LevelLayout.TierCount; i++)
            {
                string mp = "Assets/_Game/Generated/AIMats/AIGateMat_" + i + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (mat != null && dsShader != null)
                {
                    mat.shader = dsShader;
                    mat.SetFloat("_BumpScale", 1.0f);
                    EditorUtility.SetDirty(mat);
                }

                // 确保场景里的 TierGate_1..9 实例材质与双面着色器实时同步
                var gate = GameObject.Find("TierGate_" + i + "_" + LevelLayout.TierNames[i - 1]);
                if (gate != null && mat != null)
                {
                    // 第6重雷门：替换为已彻底清除门洞悬空横条及两侧扁平翼底的 AIGate_6_Clean.fbx 网格
                    if (i == 6)
                    {
                        var cleanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RouteModelDir + "/AIGate_6_Clean.fbx");
                        var cleanMf = cleanPrefab != null ? cleanPrefab.GetComponentInChildren<MeshFilter>(true) : null;
                        var gateMf = gate.GetComponentInChildren<MeshFilter>(true);
                        if (cleanMf != null && cleanMf.sharedMesh != null && gateMf != null)
                        {
                            gateMf.sharedMesh = cleanMf.sharedMesh;
                            gate.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                            Physics.SyncTransforms();
                            RealmAssetPlacer.AlignGateToTerrace(gate, 5);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(gateMf);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(gate.transform);
                            Debug.Log("[RouteScenery v6] 已将第6重雷门替换为净空版 AIGate_6_Clean，彻底消除门洞中间悬空横条及两侧翼底。");
                        }
                    }

                    // 第7重天门：用修整根部的木门网格，精确落座在月台上
                    if (i == 7)
                    {
                        var trimmedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RouteModelDir + "/AIGate_7_TimberRepair.fbx");
                        var trimmedMf = trimmedPrefab != null ? trimmedPrefab.GetComponentInChildren<MeshFilter>(true) : null;
                        var gateMf = gate.GetComponentInChildren<MeshFilter>(true);
                        if (trimmedMf != null && trimmedMf.sharedMesh != null && gateMf != null)
                        {
                            gateMf.sharedMesh = trimmedMf.sharedMesh;
                            gate.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                            Physics.SyncTransforms();
                            RealmAssetPlacer.AlignGateToTerrace(gate, 6);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(gateMf);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(gate.transform);
                            Debug.Log("[RouteScenery v6] 已为第7重天门更新修整后的木柱和根部。");
                        }
                    }

                    RealmAssetPlacer.SyncGateColliders(gate, i - 1);
                    foreach (var r in gate.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                        r.sharedMaterials = mats;
                    }
                }
            }
            Debug.Log("[RouteScenery v4] 已将全部 9 座 AI 天门材质升级为双面 PBR 着色器（修复背面透空）。");
        }

        static void ConfigureRouteTextureImporters()
        {
            if (!Directory.Exists(RouteTexDir)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { RouteTexDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (p.EndsWith("_Normal.png"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_Occlusion.png") || p.EndsWith("_MetRough.png"))
                {
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                    if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                }
                else if (p.Contains("Card.png") || p.Contains("Sunbeam.png")
                      || p.Contains("Sheet.png") || p.Contains("Soft.png") || p.Contains("Orb.png"))
                {
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (ti.mipmapEnabled && p.Contains("Card.png") && !ti.mipMapsPreserveCoverage)
                    {
                        ti.mipMapsPreserveCoverage = true;
                        dirty = true;
                    }
                }
                else
                {
                    if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                }
                if (dirty) ti.SaveAndReimport();
            }
        }

        static void ConfigureRouteFbxImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { RouteModelDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".fbx")) continue;
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) continue;
                bool dirty = false;
                if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                {
                    imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    dirty = true;
                }
                if (imp.importNormals != ModelImporterNormals.Import)
                {
                    imp.importNormals = ModelImporterNormals.Import;
                    dirty = true;
                }
                if (dirty) imp.SaveAndReimport();
            }
        }

        static void CleanLegacyPlaceholders()
        {
            var oldPavilions = GameObject.Find("九重天沿途建筑");
            if (oldPavilions != null) oldPavilions.SetActive(false);

            var midground = GameObject.Find("Realm Midground");
            if (midground != null)
            {
                for (int i = 0; i < midground.transform.childCount; i++)
                {
                    var ch = midground.transform.GetChild(i);
                    if (!ch.name.Contains("mist") && !ch.name.Contains("Mist"))
                        ch.gameObject.SetActive(false);
                }
            }

            // 清除全部旧版粗糙占位地标 (TierLandmark_1..9，含第2重灰方块柱与第8重暗棕积木塔) 与旧机关
            string[] toRemovePrefixes =
            {
                "Hazard_Rockfall", "Hazard_LavaRift", "Hazard_ColdPool", "Hazard_ThunderDisk", "Hazard_Vines",
                "TierLandmark_"
            };
            var list = new List<GameObject>();
            foreach (var t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t == null) continue;
                foreach (var pre in toRemovePrefixes)
                {
                    if (t.name.StartsWith(pre))
                    {
                        list.Add(t.gameObject);
                        break;
                    }
                }
            }
            foreach (var go in list)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        static void RebuildSegmentedRightRailCollider(Transform parent)
        {
            var oldRight = GameObject.Find("RailRight");
            if (oldRight != null)
            {
                var col = oldRight.GetComponent<Collider>();
                if (col != null) col.enabled = false;
            }

            // 右侧主路护栏分段区间：精准让开 T2绕行阶[39.8, 52.2]、T3玉台香庭[85.0, 96.0]、T5避风亭[185.0, 192.0]
            float[,] segments = new float[,]
            {
                { LevelLayout.MeshStartZ, 39.8f },
                { 52.2f, 85.0f },
                { 96.0f, 185.0f },
                { 192.0f, LevelLayout.StairEndZ }
            };

            var segRoot = new GameObject("SegmentedRightRailColliders");
            segRoot.transform.SetParent(parent, false);
            float slopeDeg = LevelLayout.SlopeDeg;
            float slopeRad = slopeDeg * Mathf.Deg2Rad;
            float x = 5.5f * 0.5f + 0.2f;

            for (int i = 0; i < segments.GetLength(0); i++)
            {
                float zA = segments[i, 0];
                float zB = segments[i, 1];
                float span = zB - zA;
                float midZ = (zA + zB) * 0.5f;
                var seg = new GameObject("RailRight_Seg_" + i);
                seg.transform.SetParent(segRoot.transform, false);
                var bc = seg.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.4f, 2.6f, span / Mathf.Cos(slopeRad));
                seg.transform.position = new Vector3(x, LevelLayout.Y(midZ) + 1.1f, midZ);
                seg.transform.rotation = Quaternion.Euler(-slopeDeg, 0f, 0f);
            }
        }

        // =========================================================================
        // 第一重 · 云海浮岛：白玉石狮守门 + 左亭右松呼应 + 云纹石灯引路 + 云尘飘渺
        // =========================================================================
        static void BuildTier1_CloudSea(Transform root)
        {
            var g = CreateGroup(root, "T1_云海浮岛_石狮守门与松台");

            float lionZ = -1.2f;
            float lionY = LevelLayout.Y(lionZ);
            PlaceRouteModel("T1_StoneLion_L", "T1_石狮_左雄", g,
                new Vector3(-3.55f, lionY, lionZ), Quaternion.Euler(0f, 166f, 0f), 0.92f);
            PlaceRouteModel("T1_StoneLion_R", "T1_石狮_右雌", g,
                new Vector3(3.55f, lionY, lionZ), Quaternion.Euler(0f, 194f, 0f), 0.92f);

            // 沿阶云纹白玉石灯
            foreach (float lz in new[] { 4.2f, 13.5f, 22.8f })
            {
                float ly = LevelLayout.Y(lz) - 0.12f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var lamp = PlaceRouteModel("T1_CloudStoneLantern", $"T1_云纹石灯_{lz:0}_{(side < 0 ? "L" : "R")}", g,
                        new Vector3(side * 3.35f, ly, lz), Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f), 0.88f);
                    if (lamp != null && lz < 15f)
                    {
                        CreatePointLight(lamp.transform, "CloudLantern_Light",
                            new Vector3(0f, 1.85f, 0f), new Color(1.00f, 0.86f, 0.56f), 1.6f, 7.5f);
                    }
                }
            }

            // 左侧悬崖望云重檐小亭（与右侧松台形成左亭右松对称山水构图）
            float pavZ = 11.5f;
            PlaceRouteModel("T1_CloudPavilionMini", "T1_左侧悬崖望云小亭", g,
                new Vector3(-8.4f, LevelLayout.Y(pavZ) - 1.35f, pavZ), Quaternion.Euler(0f, 162f, 0f), 0.95f);

            // 右侧松台低于主路，迎客松枝向主路右侧(-X)优雅斜伸
            float pineZ = 12.2f;
            PlaceRouteModel("T1_PinePlatform", "T1_右侧望云松台", g,
                new Vector3(7.9f, LevelLayout.Y(pineZ) - 1.55f, pineZ), Quaternion.identity, 1.0f);

            // 过松枝才看见第一座精修悬岛（替换旧灰锥）
            float iz = 29.0f;
            PlaceRouteModel("T1_FloatingIsland", "T1_云海悬岛", g,
                new Vector3(21.5f, LevelLayout.Y(iz) + 4.8f, iz), Quaternion.Euler(0f, -22f, 0f), 1.05f);

            CreateAmbientParticles(g, "T1_CloudMotes", new Vector3(0f, LevelLayout.Y(10f) + 2.5f, 10f),
                new Vector3(11f, 4f, 22f), "SoftGlowOrb.png",
                new Color(0.95f, 0.92f, 0.85f, 0.34f), 0.14f, 0.28f, 0.25f, 6f, false);
        }

        // =========================================================================
        // 第二重 · 石林天阶：左崖断索悬石(-X) + 喀斯特剑峰石林 + 右侧古碑与绕行阶
        // =========================================================================
        static void BuildTier2_StoneForest(Transform root)
        {
            var g = CreateGroup(root, "T2_石林天阶_断桥悬石与绕行石阶");

            float steleZ = 38.8f;
            var mossStele = PlaceRouteModel("T2_MossStele", "T2_苔藓古碑", g,
                new Vector3(3.55f, LevelLayout.Y(steleZ), steleZ), Quaternion.Euler(0f, -24f, 0f), 0.95f);
            if (mossStele != null)
            {
                var lore = mossStele.GetComponent<LoreInteractable>() ?? mossStele.AddComponent<LoreInteractable>();
                lore.loreId = "stele_heaven_t2";
                lore.interactRadius = 3.0f;
            }

            // 喀斯特风化青苔剑峰石柱（左右崖外错落立峰，绝不侵入主阶或绕行阶）
            PlaceRouteModel("T2_KarstPillar", "T2_喀斯特石峰_左1", g,
                new Vector3(-6.4f, LevelLayout.Y(36.5f) - 2.6f, 36.5f), Quaternion.Euler(0f, 18f, 0f), 1.05f);
            PlaceRouteModel("T2_KarstPillar", "T2_喀斯特石峰_左2", g,
                new Vector3(-7.8f, LevelLayout.Y(56.5f) - 2.8f, 56.5f), Quaternion.Euler(0f, -52f, 0f), 1.22f);
            PlaceRouteModel("T2_KarstPillar", "T2_喀斯特石峰_右1", g,
                new Vector3(8.8f, LevelLayout.Y(57.5f) - 2.6f, 57.5f), Quaternion.Euler(0f, 110f, 0f), 1.15f);
            PlaceRouteModel("T2_KarstPillar", "T2_喀斯特石峰_左3", g,
                new Vector3(-5.6f, LevelLayout.Y(64.5f) - 2.4f, 64.5f), Quaternion.Euler(0f, 75f, 0f), 0.90f);

            float centerZ = 46.0f;
            PlaceRouteModel("T2_CliffBypassSet", "T2_断索悬石与右侧绕行阶", g,
                new Vector3(0f, LevelLayout.Y(centerZ), centerZ), Quaternion.identity, 1.0f);

            // 右侧贴崖绕行阶可走入碰撞与外围安全护栏
            float slopeDeg = LevelLayout.SlopeDeg;
            float slopeRad = slopeDeg * Mathf.Deg2Rad;
            AddWalkCollider(g, "T2_Bypass_SlopeFloor",
                new Vector3(3.92f, LevelLayout.Y(centerZ) - 0.32f, centerZ),
                new Vector3(2.35f, 0.65f, 12.8f / Mathf.Cos(slopeRad)),
                Quaternion.Euler(-slopeDeg, 0f, 0f));
            AddWalkCollider(g, "T2_Bypass_OuterWall",
                new Vector3(5.05f, LevelLayout.Y(centerZ) + 1.0f, centerZ),
                new Vector3(0.35f, 2.4f, 13.0f / Mathf.Cos(slopeRad)),
                Quaternion.Euler(-slopeDeg, 0f, 0f));
            AddWalkCollider(g, "T2_Bypass_StartGuard",
                new Vector3(4.0f, LevelLayout.Y(39.7f) + 1.0f, 39.7f),
                new Vector3(2.2f, 2.2f, 0.35f), Quaternion.identity);
            AddWalkCollider(g, "T2_Bypass_EndGuard",
                new Vector3(4.0f, LevelLayout.Y(52.3f) + 1.0f, 52.3f),
                new Vector3(2.2f, 2.2f, 0.35f), Quaternion.identity);

            SpawnRewardOrb(g, "T2_绕行灵蕴奖励", new Vector3(3.92f, LevelLayout.Y(centerZ) + 0.85f, centerZ), 25);

            var rockfall = PlaceRouteModel("T2_RockfallZone", "Hazard_Rockfall_2重", g,
                new Vector3(-1.05f, LevelLayout.Y(centerZ) + 0.02f, centerZ),
                Quaternion.Euler(-LevelLayout.SlopeDeg, 0f, 0f), 1.0f);
            if (rockfall != null)
            {
                AttachHazardTrigger(rockfall, 1, new Vector3(0f, 0.75f, 0f), new Vector3(2.8f, 1.7f, 4.2f));
                CreatePointLight(rockfall.transform, "Rockfall_Light",
                    new Vector3(-0.35f, 0.35f, 0f), new Color(1.00f, 0.62f, 0.20f), 0.55f, 5.0f);
                CreateAmbientParticles(rockfall.transform, "T2_RockfallDust",
                    new Vector3(-1.05f, LevelLayout.Y(centerZ) + 3.8f, centerZ),
                    new Vector3(2.4f, 1.0f, 3.2f), "SoftGlowOrb.png",
                    new Color(0.68f, 0.64f, 0.56f, 0.55f), 0.07f, 0.16f, -2.6f, 9f, false);
            }
        }

        // =========================================================================
        // 第三重 · 云台天宫：越过月台后的右侧可走入玉台香庭(z=85..96) + 香炉与月洞框景
        // =========================================================================
        static void BuildTier3_JadeCourtyard(Transform root)
        {
            var g = CreateGroup(root, "T3_云台天宫_玉台香庭与香炉");

            // 完全避开 Terrace_T3 (z=67.3..79.8)，稳稳接在主路右侧 z=85.0..96.0 开口处！
            float courtZ = 90.5f;
            float courtY = LevelLayout.Y(courtZ);

            PlaceRouteModel("T3_SideCourtyard", "T3_玉台香庭与月洞框景", g,
                new Vector3(2.85f, courtY, courtZ), Quaternion.identity, 1.0f);

            var censer = PlaceRouteModel("T3_JadeCenser", "T3_白玉香炉", g,
                new Vector3(8.10f, courtY, courtZ), Quaternion.Euler(0f, -90f, 0f), 1.05f);
            if (censer != null)
            {
                CreateIncenseSmokeParticles(censer.transform, new Vector3(0f, 1.50f, 0f));
            }

            // 左侧白玉经幢灯柱 + 鎏金仙幡（补足第3重左侧视野空白）+ 香庭伴灯
            foreach (float lz in new[] { 83.0f, 94.5f, 106.0f })
            {
                var colLamp = PlaceRouteModel("T3_CraneJadePillar", $"T3_白玉经幢_{lz:0}", g,
                    new Vector3(-3.45f, LevelLayout.Y(lz) - 0.15f, lz), Quaternion.identity, 0.94f);
                if (colLamp != null)
                {
                    CreatePointLight(colLamp.transform, "JadePillar_Light",
                        new Vector3(0f, 2.95f, 0f), new Color(1.00f, 0.88f, 0.54f), 1.8f, 8.5f);
                }
            }
            foreach (float bz in new[] { 88.5f, 100.0f, 110.5f })
            {
                PlaceRouteModel("T3_CelestialBanner", $"T3_云台仙幡_L_{bz:0}", g,
                    new Vector3(-3.65f, LevelLayout.Y(bz) - 0.12f, bz), Quaternion.identity, 0.95f);
            }
            var courtPillar = PlaceRouteModel("T3_CraneJadePillar", "T3_香庭经幢灯", g,
                new Vector3(11.4f, courtY, courtZ + 3.4f), Quaternion.identity, 0.92f);
            if (courtPillar != null)
            {
                CreatePointLight(courtPillar.transform, "CourtPillar_Light",
                    new Vector3(0f, 2.9f, 0f), new Color(1.00f, 0.86f, 0.52f), 2.1f, 9.5f);
            }
            PlaceRouteModel("T3_CelestialBanner", "T3_香庭仙幡", g,
                new Vector3(11.6f, courtY, courtZ - 3.6f), Quaternion.Euler(0f, 180f, 0f), 0.95f);

            // 侧庭入口过渡斜坡 + 水平庭院地面 + 三面防掉护栏
            AddWalkCollider(g, "T3_Court_EntryRamp",
                new Vector3(3.6f, courtY - 0.15f, courtZ),
                new Vector3(2.3f, 0.5f, 11.0f / Mathf.Cos(LevelLayout.SlopeDeg * Mathf.Deg2Rad)),
                Quaternion.Euler(-LevelLayout.SlopeDeg, 0f, 0f));
            AddWalkCollider(g, "T3_Court_Floor",
                new Vector3(8.15f, courtY - 0.12f, courtZ),
                new Vector3(10.6f, 0.35f, 10.8f), Quaternion.identity);
            AddWalkCollider(g, "T3_Court_WallSouth",
                new Vector3(8.15f, courtY + 1.1f, courtZ - 5.2f),
                new Vector3(10.6f, 2.4f, 0.4f), Quaternion.identity);
            AddWalkCollider(g, "T3_Court_WallNorth",
                new Vector3(8.15f, courtY + 1.1f, courtZ + 5.2f),
                new Vector3(10.6f, 2.4f, 0.4f), Quaternion.identity);
            AddWalkCollider(g, "T3_Court_WallEast",
                new Vector3(13.0f, courtY + 1.5f, courtZ),
                new Vector3(0.5f, 3.2f, 10.8f), Quaternion.identity);

            SpawnRewardOrb(g, "T3_香庭灵蕴奖励", new Vector3(6.2f, courtY + 0.85f, courtZ), 35);
        }

        // =========================================================================
        // 第四重 · 炽焰火山：右侧外崖肩无顶烽台（双梯朝内）+ 真实火焰火星粒子 + 斜火缝
        // =========================================================================
        static void BuildTier4_VolcanoBeacon(Transform root)
        {
            var g = CreateGroup(root, "T4_炽焰火山_临崖烽台与斜火缝");

            float beaconZ = 140.0f;
            float beaconY = LevelLayout.Y(beaconZ) - 0.95f;
            var beacon = PlaceRouteModel("T4_CliffBeacon", "T4_外崖无顶烽台", g,
                new Vector3(8.65f, beaconY, beaconZ), Quaternion.identity, 0.92f);
            if (beacon != null)
            {
                // 烽火铜盆里的真实跳动火焰与上升火星粒子（告别塑料黄三角锥！）
                CreateFlameParticles(beacon.transform, new Vector3(0.4f, 4.1f, 0f), 1.3f, 28);
            }

            CreatePointLight(g, "T4_崖下火海底光",
                new Vector3(6.2f, beaconY - 2.6f, beaconZ),
                new Color(1.00f, 0.32f, 0.06f), 5.0f, 25f);
            CreatePointLight(g, "T4_烽台火盆光",
                new Vector3(9.0f, beaconY + 4.4f, beaconZ),
                new Color(1.00f, 0.52f, 0.12f), 3.6f, 18f);

            float riftZ = 145.5f;
            float riftY = LevelLayout.Y(riftZ);
            var rift = PlaceRouteModel("T4_LavaFissure", "Hazard_LavaRift_4重", g,
                new Vector3(0.35f, riftY + 0.02f, riftZ),
                Quaternion.Euler(-LevelLayout.SlopeDeg, 0f, 0f), 1.0f);
            if (rift != null)
            {
                CreatePointLight(rift.transform, "LavaRift_Light",
                    new Vector3(0.4f, 0.6f, 0f), new Color(1.00f, 0.36f, 0.05f), 2.5f, 9f);
                AttachHazardTrigger(rift, 3, new Vector3(0.35f, 0.6f, 0f), new Vector3(3.4f, 1.5f, 4.0f));
            }

            // 左侧黑曜熔岩裂峰（平衡右侧烽台）+ 沿阶四座玄铁螭首火盆
            PlaceRouteModel("T4_LavaSpire", "T4_黑曜熔岩峰_L1", g,
                new Vector3(-6.8f, LevelLayout.Y(135.5f) - 2.4f, 135.5f), Quaternion.Euler(0f, 22f, 0f), 1.08f);
            PlaceRouteModel("T4_LavaSpire", "T4_黑曜熔岩峰_L2", g,
                new Vector3(-8.2f, LevelLayout.Y(152.5f) - 2.6f, 152.5f), Quaternion.Euler(0f, -35f, 0f), 1.24f);

            var brazierSpots = new[]
            {
                new Vector2(-3.38f, 130.0f), new Vector2(3.38f, 137.0f),
                new Vector2(-3.38f, 151.0f), new Vector2(3.38f, 156.5f)
            };
            for (int i = 0; i < brazierSpots.Length; i++)
            {
                float bx = brazierSpots[i].x, bz = brazierSpots[i].y;
                var br = PlaceRouteModel("T4_DragonBrazier", $"T4_螭首火盆_{i}", g,
                    new Vector3(bx, LevelLayout.Y(bz) - 0.12f, bz), Quaternion.Euler(0f, i * 45f, 0f), 0.94f);
                if (br != null)
                {
                    CreateFlameParticles(br.transform, new Vector3(0f, 1.32f, 0f), 0.52f, 16);
                    if (i % 2 == 0)
                        CreatePointLight(br.transform, "Brazier_Light", new Vector3(0f, 1.8f, 0f), new Color(1.00f, 0.45f, 0.10f), 2.2f, 8.5f);
                }
            }
            CreateAmbientParticles(g, "T4_LavaEmbers", new Vector3(0f, LevelLayout.Y(144f) + 2.0f, 144f),
                new Vector3(10f, 4f, 28f), "SoftGlowOrb.png",
                new Color(1.00f, 0.48f, 0.12f, 0.65f), 0.08f, 0.18f, 0.85f, 12f, true);
        }

        // =========================================================================
        // 第五重 · 冰晶雪峰：左背风雪墙与朝内冰簇 + 右冰宫灯安全道与独立可走入避风亭
        // =========================================================================
        static void BuildTier5_IcePeak(Transform root)
        {
            var g = CreateGroup(root, "T5_冰晶雪峰_背风雪墙与避风亭");

            float iceZ = 186.0f;
            float iceY = LevelLayout.Y(iceZ);

            // 左侧(-X)：风雕雪墙 + 冰晶簇向主路左半侧(+X)生长，周期爆发（绝不永冻！）
            var snowWall = PlaceRouteModel("T5_WindSnowWall", "Hazard_ColdPool_5重", g,
                new Vector3(-2.82f, iceY, iceZ),
                Quaternion.Euler(-LevelLayout.SlopeDeg, 0f, 0f), 1.0f);
            if (snowWall != null)
            {
                AttachHazardTrigger(snowWall, 4, new Vector3(1.20f, 0.85f, 0f), new Vector3(2.1f, 1.7f, 8.8f));
            }

            // 右侧(+X)安全道：两盏原稿冰晶宫灯，灯臂优雅探向主路内侧(-X)
            foreach (float lz in new[] { 181.5f, 194.0f })
            {
                var lantern = PlaceRouteModel("T5_IceLantern", "T5_冰晶宫灯_" + Mathf.RoundToInt(lz), g,
                    new Vector3(3.12f, LevelLayout.Y(lz), lz), Quaternion.identity, 1.0f);
                if (lantern != null)
                {
                    CreatePointLight(lantern.transform, "IceLantern_Light",
                        new Vector3(-0.68f, 1.85f, 0f), new Color(0.45f, 0.88f, 1.00f), 2.0f, 8.5f);
                }
            }

            // 右侧(+X)独立可走入的雪岭避风亭（与左侧雪墙彻底分开，零穿模！）
            float shelterZ = 188.5f;
            float shelterY = LevelLayout.Y(shelterZ);
            var shelter = PlaceRouteModel("T5_SnowShelter", "T5_右侧可走入雪岭避风亭", g,
                new Vector3(2.85f, shelterY, shelterZ), Quaternion.identity, 1.0f);
            if (shelter != null)
            {
                CreatePointLight(shelter.transform, "Shelter_WarmBrazierLight",
                    new Vector3(5.9f, 1.35f, 0f), new Color(1.00f, 0.66f, 0.20f), 3.4f, 12f);
                CreateFlameParticles(shelter.transform, new Vector3(5.9f, 0.72f, 0f), 0.48f, 14);
                var pg = shelter.AddComponent<ProximityGlow>();
                pg.triggerDistance = 18f;
                pg.fullBrightDistance = 7f;
                pg.baseEmission = new Color(1.00f, 0.66f, 0.20f);
            }

            AddWalkCollider(g, "T5_Shelter_BridgeFloor",
                new Vector3(4.35f, shelterY - 0.18f, shelterZ),
                new Vector3(3.2f, 0.4f, 3.5f), Quaternion.identity);
            AddWalkCollider(g, "T5_Shelter_DeckFloor",
                new Vector3(8.75f, shelterY - 0.22f, shelterZ),
                new Vector3(6.0f, 0.45f, 6.4f), Quaternion.identity);
            AddWalkCollider(g, "T5_Shelter_GuardSouth",
                new Vector3(7.3f, shelterY + 1.1f, shelterZ - 3.2f),
                new Vector3(8.9f, 2.4f, 0.35f), Quaternion.identity);
            AddWalkCollider(g, "T5_Shelter_GuardNorth",
                new Vector3(7.3f, shelterY + 1.1f, shelterZ + 3.2f),
                new Vector3(8.9f, 2.4f, 0.35f), Quaternion.identity);
            AddWalkCollider(g, "T5_Shelter_GuardEast",
                new Vector3(11.65f, shelterY + 1.1f, shelterZ),
                new Vector3(0.35f, 2.4f, 6.4f), Quaternion.identity);

            SpawnRewardOrb(g, "T5_避风亭灵蕴奖励", new Vector3(7.5f, shelterY + 0.85f, shelterZ), 40);

            // 沿阶两侧寒冰晶簇 + 全重细雪飘散粒子
            var crystalSpecs = new[]
            {
                new Vector3(-4.2f, 177.5f, 1.00f), new Vector3(3.9f, 176.5f, 0.92f),
                new Vector3(-4.5f, 197.5f, 1.15f), new Vector3(4.2f, 202.0f, 1.05f),
                new Vector3(-4.0f, 205.5f, 0.90f),
            };
            for (int i = 0; i < crystalSpecs.Length; i++)
            {
                float cx = crystalSpecs[i].x, cz = crystalSpecs[i].y, sc = crystalSpecs[i].z;
                PlaceRouteModel("T5_IceCrystalCluster", $"T5_寒冰晶簇_{i}", g,
                    new Vector3(cx, LevelLayout.Y(cz) - 0.35f, cz), Quaternion.Euler(0f, i * 67f, 0f), sc);
            }
            CreateAmbientParticles(g, "T5_SnowFlakes", new Vector3(0f, LevelLayout.Y(190f) + 5.5f, 190f),
                new Vector3(12f, 3.5f, 34f), "SnowFlakeSoft.png",
                new Color(0.90f, 0.96f, 1.00f, 0.45f), 0.14f, 0.28f, -1.15f, 18f, false);
        }

        // =========================================================================
        // 第六重 · 雷暴紫电：双引雷铜碑柱夹道 + 紫晶悬浮雷核 + 天雷劈柱导地预警阵
        // =========================================================================
        static void BuildTier6_ThunderStorm(Transform root)
        {
            var g = CreateGroup(root, "T6_雷暴紫电_双柱引雷台");

            float thZ = 232.0f;
            float thY = LevelLayout.Y(thZ);

            var pillarL = PlaceRouteModel("T6_ThunderPillar", "T6_引雷铜碑柱_左", g,
                new Vector3(-3.65f, thY, thZ), Quaternion.Euler(0f, 90f, 0f), 1.0f);
            var pillarR = PlaceRouteModel("T6_ThunderPillar", "T6_引雷铜碑柱_右", g,
                new Vector3(3.65f, thY, thZ), Quaternion.Euler(0f, -90f, 0f), 1.0f);
            if (pillarL != null)
            {
                var loreL = pillarL.GetComponent<LoreInteractable>() ?? pillarL.AddComponent<LoreInteractable>();
                loreL.loreId = "stele_heaven_t6_l";
                loreL.interactRadius = 3.1f;
            }
            if (pillarR != null)
            {
                var loreR = pillarR.GetComponent<LoreInteractable>() ?? pillarR.AddComponent<LoreInteractable>();
                loreR.loreId = "stele_heaven_t6_r";
                loreR.interactRadius = 3.1f;
            }

            var array = PlaceRouteModel("T6_ThunderArray", "Hazard_ThunderDisk_6重", g,
                new Vector3(0f, thY + 0.03f, thZ),
                Quaternion.Euler(-LevelLayout.SlopeDeg, 0f, 0f), 1.0f);
            if (array != null)
            {
                CreatePointLight(array.transform, "ThunderArray_Light",
                    new Vector3(0f, 0.8f, 0f), new Color(0.72f, 0.38f, 1.00f), 3.0f, 11f);
                var hv = AttachHazardTrigger(array, 5, new Vector3(0f, 0.8f, 0f), new Vector3(4.0f, 2.0f, 4.0f));
                if (pillarL != null && pillarR != null)
                    hv.conductPillars = new[] { pillarL.transform, pillarR.transform };
            }

            // 双主柱前后玄铁引雷桩护道 + 紫电火花粒子
            foreach (float sz in new[] { 221.0f, 240.5f, 249.0f })
            {
                float sy = LevelLayout.Y(sz) - 0.12f;
                for (int side = -1; side <= 1; side += 2)
                {
                    PlaceRouteModel("T6_ThunderStake", $"T6_玄铁引雷桩_{sz:0}_{(side < 0 ? "L" : "R")}", g,
                        new Vector3(side * 3.40f, sy, sz), Quaternion.identity, 0.92f);
                }
            }
            CreateAmbientParticles(g, "T6_VoltSparks", new Vector3(0f, LevelLayout.Y(233f) + 2.2f, 233f),
                new Vector3(9f, 4f, 28f), "SoftGlowOrb.png",
                new Color(0.76f, 0.42f, 1.00f, 0.60f), 0.08f, 0.16f, 0.35f, 10f, true);
        }

        // =========================================================================
        // 第七重 · 巨树森林：写实枝叶卡古树拱冠与根桥 + 柔和神光叶隙 + 专属缠藤扶手（零穿模！）
        // =========================================================================
        static void BuildTier7_GreatForest(Transform root)
        {
            var g = CreateGroup(root, "T7_巨树森林_写实古树根桥与叶隙窥殿");

            // 1. 沿途两侧原稿·七重缠藤古木扶手（StairBuilder 已为第7重让位，彻底告别双桩重叠！）
            for (int i = 0; i < 7; i++)
            {
                float pz = 264.5f + i * 4.5f;
                float py = LevelLayout.Y(pz);
                for (int side = -1; side <= 1; side += 2)
                {
                    PlaceRouteModel("T7_VinePost", $"T7_缠藤扶手_{side}_{i}", g,
                        new Vector3(side * 3.05f, py, pz),
                        Quaternion.Euler(-LevelLayout.SlopeDeg, 0f, 0f), 0.95f);
                }
            }

            // 2. 写实古树拱冠与高拱根桥（190片弯曲Alpha-Cutout叶片卡 + 柔和透明神光）
            float treeZ = 278.0f;
            PlaceRouteModel("T7_AncientTreeCanopy", "T7_写实遮天古树与根桥", g,
                new Vector3(0f, LevelLayout.Y(treeZ), treeZ), Quaternion.identity, 1.0f);

            // 注意：彻底删除此前放在 z=297 处穿进第8重月台台阶的 T7_叶隙远窥宫檐！
            // 透过叶隙看到的就是远方第8重高崖上的天宫主殿 T8_FarGrandHall，完全零穿模！

            // 3. 盘根棘藤机关（周期爆发，附带 3.5s 脱困免疫）
            float vineZ = 276.5f;
            var vines = PlaceRouteModel("T7_ThornVines", "Hazard_Vines_7重", g,
                new Vector3(-0.45f, LevelLayout.Y(vineZ) + 0.02f, vineZ),
                Quaternion.Euler(-LevelLayout.SlopeDeg, 0f, 0f), 1.0f);
            if (vines != null)
            {
                AttachHazardTrigger(vines, 6, new Vector3(0f, 0.7f, 0f), new Vector3(3.6f, 1.6f, 3.2f));
            }

            // 沿阶外侧盘根青苔灵菇石簇 + 飘叶与林间金萤火粒子
            var shroomSpots = new[]
            {
                new Vector3(-4.05f, 266.8f, 0.90f), new Vector3(4.10f, 270.2f, 1.00f),
                new Vector3(-4.35f, 275.5f, 1.12f), new Vector3(4.25f, 282.5f, 0.96f),
                new Vector3(-4.10f, 288.0f, 1.05f), new Vector3(4.05f, 294.5f, 0.88f),
            };
            for (int i = 0; i < shroomSpots.Length; i++)
            {
                float sx = shroomSpots[i].x, sz = shroomSpots[i].y, sc = shroomSpots[i].z;
                PlaceRouteModel("T7_ForestShroomRock", $"T7_灵菇古石_{i}", g,
                    new Vector3(sx, LevelLayout.Y(sz) - 0.25f, sz), Quaternion.Euler(0f, i * 54f, 0f), sc);
            }
            CreateAmbientParticles(g, "T7_FallingLeaves", new Vector3(0f, LevelLayout.Y(278f) + 6.5f, 278f),
                new Vector3(11f, 2.5f, 30f), "LeafPetalSoft.png",
                new Color(0.75f, 0.92f, 0.58f, 0.78f), 0.16f, 0.28f, -0.75f, 10f, false);
            CreateAmbientParticles(g, "T7_ForestFireflies", new Vector3(0f, LevelLayout.Y(278f) + 1.8f, 278f),
                new Vector3(10f, 3f, 28f), "SoftGlowOrb.png",
                new Color(0.68f, 1.00f, 0.45f, 0.75f), 0.07f, 0.14f, 0.20f, 11f, true);
        }

        // =========================================================================
        // 第八重 · 天宫楼阁：14盏青玉宫灯引路 + 栏外崖基近廊/三层侧楼/远景天宫主殿（零穿模！）
        // =========================================================================
        static void BuildTier8_PalaceCorridor(Transform root)
        {
            var g = CreateGroup(root, "T8_天宫楼阁_宫灯引路与三层显露");

            for (int i = 0; i < 7; i++)
            {
                float lz = 309.5f + i * 4.6f;
                float ly = LevelLayout.Y(lz);
                for (int side = -1; side <= 1; side += 2)
                {
                    var lantern = PlaceRouteModel("T8_JadeLantern", $"T8_青玉宫灯_{i}_{(side < 0 ? "L" : "R")}", g,
                        new Vector3(side * 3.18f, ly, lz),
                        Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f), 0.90f);
                    if (lantern != null)
                    {
                        if (i % 2 == 0)
                        {
                            CreatePointLight(lantern.transform, "JadeLantern_Light",
                                new Vector3(0f, 1.85f, 0f), new Color(1.00f, 0.84f, 0.42f), 2.1f, 9.5f);
                        }
                        var pg = lantern.AddComponent<ProximityGlow>();
                        pg.triggerDistance = 24f;
                        pg.fullBrightDistance = 10f;
                    }
                }
            }

            // 第一层 · 近廊：稳立在左侧栏外独立悬崖上 (x=-7.95)，与主路石阶保持 2.5m 净距，绝对不穿模！
            float corrZ = 317.5f;
            PlaceRouteModel("T8_NearCorridor", "T8_一层_左侧崖基近廊", g,
                new Vector3(-7.95f, LevelLayout.Y(corrZ) - 0.85f, corrZ), Quaternion.identity, 1.0f);

            // 第二层 · 侧楼：右侧中段三层琉璃重檐高楼，随登阶从坡后升起
            float towerZ = 328.5f;
            PlaceRouteModel("T8_MidTower", "T8_二层_右侧三层重檐楼", g,
                new Vector3(14.2f, LevelLayout.Y(towerZ) - 1.1f, towerZ), Quaternion.Euler(0f, -18f, 0f), 1.0f);

            // 第三层 · 远景天宫主殿（全新精修建筑，替换原暗棕方块塔，既可从第7重叶隙远眺又为第8重收尾！）
            float hallZ = 345.0f;
            PlaceRouteModel("T8_FarGrandHall", "T8_三层_远景天宫主殿", g,
                new Vector3(-16.5f, LevelLayout.Y(hallZ) + 1.8f, hallZ), Quaternion.Euler(0f, 24f, 0f), 1.0f);

            CreateAmbientParticles(g, "T8_PalaceGoldDust", new Vector3(0f, LevelLayout.Y(326f) + 2.4f, 326f),
                new Vector3(10f, 4f, 32f), "SoftGlowOrb.png",
                new Color(1.00f, 0.86f, 0.44f, 0.55f), 0.08f, 0.16f, 0.28f, 10f, true);
        }

        // =========================================================================
        // 第九重 · 金顶神光：仪仗盘龙华表金莲 + 崖基双阙与鎏金石狮守两翼 + 台心巫鹰轴线留空
        // =========================================================================
        static void BuildTier9_GoldenSummit(Transform root)
        {
            var g = CreateGroup(root, "T9_金顶神光_双阙瑞狮与登顶揭示");

            // 沿第9重天阶对称仪仗队列：盘龙鎏金华表柱 + 汉白玉金莲供灯座（全居主栏外，绝不挡视线）
            foreach (float hz in new[] { 359.0f, 369.5f, 380.0f })
            {
                float hy = LevelLayout.Y(hz) - 0.15f;
                for (int side = -1; side <= 1; side += 2)
                {
                    PlaceRouteModel("T9_GoldenHuabiao", $"T9_盘龙华表_{hz:0}_{(side < 0 ? "L" : "R")}", g,
                        new Vector3(side * 4.65f, hy, hz), Quaternion.identity, 0.88f);
                }
            }
            foreach (float lz in new[] { 364.2f, 374.8f, 384.5f })
            {
                float ly = LevelLayout.Y(lz) - 0.08f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var lotus = PlaceRouteModel("T9_LotusLamp", $"T9_金莲供灯_{lz:0}_{(side < 0 ? "L" : "R")}", g,
                        new Vector3(side * 3.30f, ly, lz), Quaternion.identity, 0.95f);
                    if (lotus != null && lz > 370f)
                    {
                        CreatePointLight(lotus.transform, "LotusLamp_Light",
                            new Vector3(0f, 1.45f, 0f), new Color(1.00f, 0.86f, 0.42f), 2.0f, 9.5f);
                    }
                }
            }
            CreateAmbientParticles(g, "T9_SummitRadiance", new Vector3(0f, LevelLayout.Y(375f) + 2.5f, 375f),
                new Vector3(11f, 5f, 32f), "SoftGlowOrb.png",
                new Color(1.00f, 0.90f, 0.48f, 0.65f), 0.09f, 0.20f, 0.55f, 12f, true);

            float entryZ = 389.2f;
            float entryY = LevelLayout.TopY;

            // 面向拾级而上的玩家 (-Z) 并微向中轴内扣，镇守金顶战台两翼
            PlaceRouteModel("T9_GoldenLion_L", "T9_金顶石狮_左雄", g,
                new Vector3(-4.15f, entryY - 0.08f, entryZ), Quaternion.Euler(0f, 165f, 0f), 1.0f);
            PlaceRouteModel("T9_GoldenLion_R", "T9_金顶石狮_右雌", g,
                new Vector3(4.15f, entryY - 0.08f, entryZ), Quaternion.Euler(0f, 195f, 0f), 1.0f);

            // 汉白玉鎏金双阙（带深云崖须弥底座，气势沉稳不悬空；左阙绕 Y 180° 使子阙朝向中轴）
            PlaceRouteModel("T9_GoldenQue", "T9_金顶天阙_左", g,
                new Vector3(-8.5f, entryY - 0.35f, entryZ + 1.6f), Quaternion.Euler(0f, 180f, 0f), 0.95f);
            PlaceRouteModel("T9_GoldenQue", "T9_金顶天阙_右", g,
                new Vector3(8.5f, entryY - 0.35f, entryZ + 1.6f), Quaternion.identity, 0.95f);
        }

        static void SetupSummitRevealCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var reveal = cam.GetComponent<SummitRevealCamera>();
            if (reveal == null) reveal = cam.gameObject.AddComponent<SummitRevealCamera>();
            var player = GameObject.Find("Player");
            if (player != null) reveal.player = player.transform;
            reveal.tpCam = cam.GetComponent<ThirdPersonCamera>();
            reveal.rawCam = cam;
        }

        // =========================================================================
        // 辅助方法：模型实例化 + 无缝 PBR 贴图与专属 Shader 材质注入
        // =========================================================================
        static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject PlaceRouteModel(string fbxName, string instanceName, Transform parent,
                                          Vector3 pos, Quaternion rot, float scale)
        {
            string path = RouteModelDir + "/" + fbxName + ".fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[RouteScenery v4] 模型未找到: " + path);
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = instanceName;
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = Vector3.one * scale;

            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            ApplyRouteMaterials(go);
            return go;
        }

        static void ApplyRouteMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string rawName = mats[i] != null ? mats[i].name.Replace(" (Instance)", "") : "M_StoneWarm";
                    mats[i] = GetOrCreateRouteMaterial(rawName);
                }
                r.sharedMaterials = mats;
            }
        }

        static Texture2D LoadRouteTex(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(RouteTexDir + "/" + fileName);
        }

        static Material GetOrCreateRouteMaterial(string matName)
        {
            string clean = matName;
            int dotIdx = clean.IndexOf('.');
            if (dotIdx > 0) clean = clean.Substring(0, dotIdx);

            string assetPath = RouteMatDir + "/" + clean + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard")) { name = clean };
                AssetDatabase.CreateAsset(m, assetPath);
            }

            ConfigureMaterialProperties(m, clean);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ConfigureMaterialProperties(Material m, string key)
        {
            // 1. 专属写实古松/古树枝叶卡材质 (Zaomeng/FoliageCutout + 1024px 逐叶法线贴图 + 立体AO + 微风摆动)
            if (key == "M_PineCard" || key == "M_LeafCard")
            {
                var fsh = Shader.Find("Zaomeng/FoliageCutout");
                if (fsh != null) m.shader = fsh;
                string cardBase = key == "M_PineCard" ? "PineNeedleCard" : "AncientLeafCard";
                m.SetTexture("_MainTex", LoadRouteTex(cardBase + ".png"));
                var cardNrm = LoadRouteTex(cardBase + "_Normal.png");
                if (cardNrm != null) m.SetTexture("_BumpMap", cardNrm);
                m.SetFloat("_BumpScale", 0.38f);
                m.SetColor("_Color", key == "M_PineCard" ? new Color(0.92f, 0.90f, 0.85f) : new Color(0.94f, 0.93f, 0.88f));
                m.SetFloat("_Cutoff", 0.30f);
                m.SetFloat("_Glossiness", 0.12f);
                m.SetFloat("_Translucency", key == "M_PineCard" ? 0.24f : 0.28f);
                m.SetFloat("_EdgeFadeMin", 0.14f);
                m.SetFloat("_EdgeFadeMax", 0.36f);
                m.SetFloat("_SwayAmp", 0.045f);
                m.SetFloat("_SwaySpeed", 1.40f);
                return;
            }

            // 2. 专属柔和透明丁达尔神光片 (Zaomeng/SoftAdditiveBeam)
            if (key == "M_SunBeamCard")
            {
                var bsh = Shader.Find("Zaomeng/SoftAdditiveBeam");
                if (bsh != null) m.shader = bsh;
                m.SetTexture("_MainTex", LoadRouteTex("SoftSunbeam.png"));
                m.SetColor("_Color", new Color(1.00f, 0.92f, 0.62f, 0.19f));
                return;
            }

            // 3. 常规写实 PBR 材质：全部挂载无缝 Albedo + NormalMap，告别纯色塑料感！
            m.shader = Shader.Find("Standard");
            Color col = Color.white;
            float metal = 0.04f;
            float gloss = 0.42f;
            Color emit = Color.black;
            string texBase = null;
            float bumpScale = 1.0f;

            switch (key)
            {
                case "M_PaleJade":
                case "M_MuttonFatJade":
                case "M_SummitJade":
                    texBase = "CarvedJade"; col = new Color(0.97f, 0.96f, 0.94f); metal = 0.03f; gloss = 0.66f; bumpScale = 0.7f; break;
                case "M_JadeRelief":
                case "M_JadeDeck":
                case "M_PaleJadeT8":
                    texBase = "CarvedJade"; col = new Color(0.88f, 0.90f, 0.87f); metal = 0.03f; gloss = 0.56f; bumpScale = 0.85f; break;
                case "M_CeladonJade":
                    texBase = "CeladonJade"; col = new Color(0.92f, 0.98f, 0.94f); metal = 0.05f; gloss = 0.68f; bumpScale = 0.8f; break;
                case "M_GlazedRoofTile":
                case "M_CyanGlaze":
                    texBase = "GlazedRoofTile"; col = new Color(0.84f, 0.96f, 0.92f); metal = 0.16f; gloss = 0.74f; bumpScale = 1.35f; break;
                case "M_ImperialCyanTile":
                    texBase = "GlazedRoofTile"; col = new Color(0.32f, 0.72f, 0.66f); metal = 0.18f; gloss = 0.78f; bumpScale = 1.45f; break;
                case "M_CrimsonWood":
                    texBase = "WoodPlank"; col = new Color(0.62f, 0.19f, 0.13f); metal = 0.08f; gloss = 0.46f; bumpScale = 1.05f; break;
                case "M_WarmWindowPaper":
                    col = new Color(1.00f, 0.78f, 0.36f); metal = 0.0f; gloss = 0.30f;
                    emit = new Color(0.96f, 0.62f, 0.18f) * 1.05f; break;
                case "M_Gold":
                case "M_SummitGold":
                    texBase = "BrushedGold"; col = new Color(1.00f, 0.95f, 0.86f); metal = 0.84f; gloss = 0.74f; bumpScale = 0.6f; break;
                case "M_GoldenRoof":
                    texBase = "GlazedRoofTile"; col = new Color(1.00f, 0.82f, 0.38f); metal = 0.68f; gloss = 0.74f; bumpScale = 1.25f; break;
                case "M_GoldGlow":
                    texBase = "BrushedGold"; col = new Color(0.96f, 0.78f, 0.30f); metal = 0.72f; gloss = 0.78f;
                    emit = new Color(0.86f, 0.62f, 0.18f) * 0.48f; break;
                case "M_StoneWarm":
                    texBase = "CarvedJade"; col = new Color(0.82f, 0.80f, 0.76f); metal = 0.02f; gloss = 0.34f; bumpScale = 0.9f; break;
                case "M_CliffStone":
                case "M_WeatheredStone":
                    texBase = "WeatheredStone"; col = new Color(0.95f, 0.96f, 0.94f); metal = 0.02f; gloss = 0.22f; bumpScale = 1.35f; break;
                case "M_DarkCarve":
                    texBase = "WeatheredStone"; col = new Color(0.55f, 0.58f, 0.56f); metal = 0.04f; gloss = 0.18f; bumpScale = 1.2f; break;
                case "M_Moss":
                case "M_ForestMoss":
                    texBase = "WeatheredStone"; col = new Color(0.56f, 0.78f, 0.38f); metal = 0.0f; gloss = 0.16f; bumpScale = 1.2f; break;
                case "M_RockfallGlow":
                    texBase = "WeatheredStone"; col = new Color(0.95f, 0.58f, 0.16f); metal = 0.05f; gloss = 0.45f;
                    emit = new Color(0.85f, 0.48f, 0.12f) * 0.35f; break;
                case "M_AncientBark":
                case "M_PineBark":
                    texBase = "AncientBark"; col = new Color(0.96f, 0.92f, 0.88f); metal = 0.0f; gloss = 0.16f; bumpScale = 1.55f; break;
                case "M_BridgeWood":
                case "M_WoodPlank":
                case "M_DarkTimber":
                    texBase = "WoodPlank"; col = new Color(0.94f, 0.88f, 0.82f); metal = 0.0f; gloss = 0.22f; bumpScale = 1.25f; break;
                case "M_LivingVine":
                    texBase = "AncientBark"; col = new Color(0.45f, 0.82f, 0.36f); metal = 0.0f; gloss = 0.28f; bumpScale = 1.0f; break;
                case "M_IronChain":
                    texBase = "ObsidianBronze"; col = new Color(0.42f, 0.46f, 0.50f); metal = 0.80f; gloss = 0.50f; break;
                case "M_VolcanicBasalt":
                case "M_DarkBasalt":
                    texBase = "VolcanicBasalt"; col = new Color(0.92f, 0.88f, 0.86f); metal = 0.08f; gloss = 0.24f; bumpScale = 1.45f; break;
                case "M_ScorchedRock":
                    texBase = "VolcanicBasalt"; col = new Color(1.00f, 0.74f, 0.62f); metal = 0.06f; gloss = 0.28f; bumpScale = 1.35f; break;
                case "M_LavaGlow":
                    texBase = "VolcanicBasalt"; col = new Color(1.00f, 0.36f, 0.06f); metal = 0.0f; gloss = 0.55f;
                    emit = new Color(1.00f, 0.34f, 0.05f) * 2.2f; break;
                case "M_WarmFire":
                    col = new Color(1.00f, 0.66f, 0.18f); metal = 0.1f; gloss = 0.65f;
                    emit = new Color(1.00f, 0.54f, 0.10f) * 2.0f; break;
                case "M_GlacierIce":
                case "M_CrystalIce":
                    texBase = "GlacierIce"; col = new Color(0.92f, 0.98f, 1.00f); metal = 0.14f; gloss = 0.88f; bumpScale = 1.15f;
                    emit = new Color(0.18f, 0.45f, 0.65f) * 0.35f; break;
                case "M_DriftedSnow":
                case "M_PureSnow":
                    texBase = "DriftedSnow"; col = new Color(0.98f, 0.99f, 1.00f); metal = 0.0f; gloss = 0.34f; bumpScale = 0.85f; break;
                case "M_IceCoreGlow":
                    texBase = "GlacierIce"; col = new Color(0.60f, 0.94f, 1.00f); metal = 0.05f; gloss = 0.90f;
                    emit = new Color(0.36f, 0.84f, 1.00f) * 2.1f; break;
                case "M_FrostStone":
                    texBase = "WeatheredStone"; col = new Color(0.76f, 0.86f, 0.94f); metal = 0.04f; gloss = 0.42f; bumpScale = 1.1f; break;
                case "M_ObsidianBronze":
                case "M_ObsidianRock":
                    texBase = "ObsidianBronze"; col = new Color(0.90f, 0.88f, 0.96f); metal = 0.28f; gloss = 0.50f; bumpScale = 1.2f; break;
                case "M_AncientBronze":
                    texBase = "BrushedGold"; col = new Color(0.45f, 0.64f, 0.54f); metal = 0.82f; gloss = 0.66f; bumpScale = 0.9f; break;
                case "M_VioletCrystal":
                    texBase = "GlacierIce"; col = new Color(0.48f, 0.24f, 0.78f); metal = 0.32f; gloss = 0.82f;
                    emit = new Color(0.35f, 0.15f, 0.62f) * 0.85f; break;
                case "M_PurpleVolt":
                    col = new Color(0.76f, 0.42f, 1.00f); metal = 0.10f; gloss = 0.85f;
                    emit = new Color(0.70f, 0.36f, 1.00f) * 2.4f; break;
                case "M_WarmLanternGlow":
                    col = new Color(1.00f, 0.88f, 0.52f); metal = 0.05f; gloss = 0.80f;
                    emit = new Color(1.00f, 0.80f, 0.38f) * 1.9f; break;
                case "M_CarvedStoneBrick":
                    texBase = "CarvedStoneBrick"; col = new Color(0.94f, 0.93f, 0.90f); metal = 0.02f; gloss = 0.36f; bumpScale = 1.25f; break;
                case "M_SilkBanner":
                    texBase = "SilkBanner"; col = new Color(0.95f, 0.96f, 0.96f); metal = 0.25f; gloss = 0.42f; bumpScale = 0.95f;
                    emit = new Color(0.18f, 0.22f, 0.14f) * 0.18f; break;
                case "M_GlowingShroom":
                    col = new Color(0.54f, 0.96f, 0.68f); metal = 0.02f; gloss = 0.60f;
                    emit = new Color(0.32f, 0.88f, 0.50f) * 1.55f; break;
            }

            m.SetColor("_Color", col);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Glossiness", gloss);

            if (!string.IsNullOrEmpty(texBase))
            {
                var alb = LoadRouteTex(texBase + "_Albedo.png");
                var nrm = LoadRouteTex(texBase + "_Normal.png");
                var occ = LoadRouteTex(texBase + "_Occlusion.png");
                var mr = LoadRouteTex(texBase + "_MetRough.png");
                m.SetTexture("_MainTex", alb);
                if (nrm != null)
                {
                    m.SetTexture("_BumpMap", nrm);
                    m.SetFloat("_BumpScale", bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }
                else
                {
                    m.SetTexture("_BumpMap", null);
                    m.DisableKeyword("_NORMALMAP");
                }
                if (occ != null)
                {
                    m.SetTexture("_OcclusionMap", occ);
                    m.SetFloat("_OcclusionStrength", 0.72f);
                }
                if (mr != null)
                {
                    m.SetTexture("_MetallicGlossMap", mr);
                    m.SetFloat("_GlossMapScale", 1.0f);
                    m.EnableKeyword("_METALLICGLOSSMAP");
                }
                else
                {
                    m.SetTexture("_MetallicGlossMap", null);
                    m.DisableKeyword("_METALLICGLOSSMAP");
                }
            }
            else
            {
                m.SetTexture("_MainTex", null);
                m.SetTexture("_BumpMap", null);
                m.SetTexture("_OcclusionMap", null);
                m.SetTexture("_MetallicGlossMap", null);
                m.DisableKeyword("_NORMALMAP");
                m.DisableKeyword("_METALLICGLOSSMAP");
            }

            if (emit.maxColorComponent > 0.01f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
        }

        static HazardVolume AttachHazardTrigger(GameObject go, int tier, Vector3 localCenter, Vector3 localSize)
        {
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = localCenter;
            box.size = localSize;

            var hv = go.GetComponent<HazardVolume>();
            if (hv == null) hv = go.AddComponent<HazardVolume>();
            hv.tier = tier;
            hv.radius = Mathf.Max(localSize.x, localSize.z) * 0.5f;
            hv.ConfigureDefaultsByTier();
            return hv;
        }

        static BoxCollider AddWalkCollider(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            return bc;
        }

        static Light CreatePointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        static Material GetOrCreateParticleMaterial(string matName, string shaderName, string texFile, Color tint, float paramValue = 1.0f)
        {
            string assetPath = RouteMatDir + "/" + matName + ".mat";
            var sh = Shader.Find(shaderName);
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (m == null)
            {
                m = new Material(sh) { name = matName };
                AssetDatabase.CreateAsset(m, assetPath);
            }
            m.shader = sh;
            m.SetColor("_Color", tint);
            var tex = LoadRouteTex(texFile);
            if (tex != null) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_AlphaBoost")) m.SetFloat("_AlphaBoost", paramValue);
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", paramValue);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void CreateFlameParticles(Transform parent, Vector3 localOffset, float scale, int rate)
        {
            var go = new GameObject("BrazierFlame_VFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.95f * scale, 1.95f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f * scale, 1.15f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.80f, 0.28f, 0.90f),
                new Color(1.00f, 0.36f, 0.08f, 0.82f));
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.36f * scale;

            var texAnim = ps.textureSheetAnimation;
            texAnim.enabled = true;
            texAnim.numTilesX = 2;
            texAnim.numTilesY = 2;
            texAnim.cycleCount = 1;
            texAnim.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var fg = new Gradient();
            fg.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.55f), 0f), new GradientColorKey(new Color(1f, 0.38f, 0.06f), 0.7f), new GradientColorKey(new Color(0.5f, 0.1f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colLife.color = fg;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.75f, 1f, 0.12f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = GetOrCreateParticleMaterial("P_FlameWispMat", "Zaomeng/SoftAdditiveParticle", "FlameWispSheet.png", Color.white, 1.35f);
            psr.shadowCastingMode = ShadowCastingMode.Off;

            // 附带细腻上升火星
            var spGo = new GameObject("BrazierEmbers_VFX");
            spGo.transform.SetParent(parent, false);
            spGo.transform.localPosition = localOffset + Vector3.up * (0.12f * scale);
            spGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var sps = spGo.AddComponent<ParticleSystem>();
            var sm = sps.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.1f * scale, 2.4f * scale);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.05f * scale, 0.11f * scale);
            sm.startColor = new Color(1.00f, 0.68f, 0.22f, 0.92f);
            sm.maxParticles = 24;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = sps.emission;
            sem.rateOverTime = Mathf.Max(6f, rate * 0.45f);
            var ssh = sps.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 20f;
            ssh.radius = 0.35f * scale;
            var sno = sps.noise;
            sno.enabled = true;
            sno.strength = 0.45f;
            sno.frequency = 1.6f;
            var scol = sps.colorOverLifetime;
            scol.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            scol.color = sg;
            var spsr = spGo.GetComponent<ParticleSystemRenderer>();
            spsr.sharedMaterial = GetOrCreateParticleMaterial("P_SoftOrbAddMat", "Zaomeng/SoftAdditiveParticle", "SoftGlowOrb.png", Color.white, 1.5f);
            spsr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void CreateIncenseSmokeParticles(Transform censer, Vector3 localOffset)
        {
            var smokeMat = GetOrCreateParticleMaterial("P_IncenseSmokeMat", "Zaomeng/SoftSmokeParticle", "IncenseSmokeSheet.png", Color.white, 1.65f);

            // 第一层：从香炉盖孔镂缝旋升而出的浓郁檀香青烟丝（青白渐变 + 3D 涡流，晴空下依然清晰飘逸！）
            var coreGo = new GameObject("IncenseWisp_Core");
            coreGo.transform.SetParent(censer, false);
            coreGo.transform.localPosition = localOffset;
            coreGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var psCore = coreGo.AddComponent<ParticleSystem>();
            var m1 = psCore.main;
            m1.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.4f);
            m1.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
            m1.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.44f);
            m1.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m1.startColor = Color.white;
            m1.maxParticles = 80;
            m1.simulationSpace = ParticleSystemSimulationSpace.World;

            var em1 = psCore.emission;
            em1.rateOverTime = 16f;

            var sh1 = psCore.shape;
            sh1.shapeType = ParticleSystemShapeType.Cone;
            sh1.angle = 5f;
            sh1.radius = 0.14f;

            var tex1 = psCore.textureSheetAnimation;
            tex1.enabled = true;
            tex1.numTilesX = 2;
            tex1.numTilesY = 2;
            tex1.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            tex1.frameOverTime = new ParticleSystem.MinMaxCurve(0.18f);

            var n1 = psCore.noise;
            n1.enabled = true;
            n1.strength = new ParticleSystem.MinMaxCurve(0.28f);
            n1.frequency = 0.62f;
            n1.scrollSpeed = 0.36f;
            n1.damping = true;
            n1.octaveCount = 2;

            var rot1 = psCore.rotationOverLifetime;
            rot1.enabled = true;
            rot1.z = new ParticleSystem.MinMaxCurve(-0.38f, 0.38f);

            var sol1 = psCore.sizeOverLifetime;
            sol1.enabled = true;
            var sCurve1 = new AnimationCurve(new Keyframe(0f, 0.48f), new Keyframe(0.45f, 1.05f), new Keyframe(1f, 1.75f));
            sol1.size = new ParticleSystem.MinMaxCurve(1f, sCurve1);

            var col1 = psCore.colorOverLifetime;
            col1.enabled = true;
            var g1 = new Gradient();
            g1.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.84f, 0.86f, 0.88f), 0f),
                    new GradientColorKey(new Color(0.58f, 0.68f, 0.78f), 0.45f),
                    new GradientColorKey(new Color(0.70f, 0.78f, 0.86f), 1f)
                },
                new[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.62f, 0.14f),
                    new GradientAlphaKey(0.40f, 0.60f),
                    new GradientAlphaKey(0f, 1f)
                });
            col1.color = g1;

            var r1 = coreGo.GetComponent<ParticleSystemRenderer>();
            r1.sharedMaterial = smokeMat;
            r1.shadowCastingMode = ShadowCastingMode.Off;

            // 第二层：中上段悠然散开的青岚云烟（略带微风飘摇，衔接高空）
            var mistGo = new GameObject("IncensePlume_Mist");
            mistGo.transform.SetParent(censer, false);
            mistGo.transform.localPosition = localOffset + new Vector3(0f, 0.62f, 0f);
            mistGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var psMist = mistGo.AddComponent<ParticleSystem>();
            var m2 = psMist.main;
            m2.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 5.8f);
            m2.startSpeed = new ParticleSystem.MinMaxCurve(0.42f, 0.68f);
            m2.startSize = new ParticleSystem.MinMaxCurve(0.52f, 0.86f);
            m2.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m2.startColor = Color.white;
            m2.maxParticles = 50;
            m2.simulationSpace = ParticleSystemSimulationSpace.World;

            var em2 = psMist.emission;
            em2.rateOverTime = 9f;

            var sh2 = psMist.shape;
            sh2.shapeType = ParticleSystemShapeType.Cone;
            sh2.angle = 12f;
            sh2.radius = 0.20f;

            var tex2 = psMist.textureSheetAnimation;
            tex2.enabled = true;
            tex2.numTilesX = 2;
            tex2.numTilesY = 2;
            tex2.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);

            var vel2 = psMist.velocityOverLifetime;
            vel2.enabled = true;
            vel2.space = ParticleSystemSimulationSpace.World;
            vel2.x = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            vel2.y = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            vel2.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.10f);

            var n2 = psMist.noise;
            n2.enabled = true;
            n2.strength = new ParticleSystem.MinMaxCurve(0.42f);
            n2.frequency = 0.38f;
            n2.scrollSpeed = 0.28f;

            var rot2 = psMist.rotationOverLifetime;
            rot2.enabled = true;
            rot2.z = new ParticleSystem.MinMaxCurve(-0.24f, 0.24f);

            var sol2 = psMist.sizeOverLifetime;
            sol2.enabled = true;
            sol2.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(1f, 2.15f)));

            var col2 = psMist.colorOverLifetime;
            col2.enabled = true;
            var g2 = new Gradient();
            g2.SetKeys(
                new[] { new GradientColorKey(new Color(0.64f, 0.74f, 0.84f), 0f), new GradientColorKey(new Color(0.76f, 0.84f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.36f, 0.22f), new GradientAlphaKey(0.16f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col2.color = g2;

            var r2 = mistGo.GetComponent<ParticleSystemRenderer>();
            r2.sharedMaterial = smokeMat;
            r2.shadowCastingMode = ShadowCastingMode.Off;

            // 第三层：炉口微光暖焰点光 + 细碎飘升金香灰
            CreatePointLight(censer, "IncenseBurner_Glow", localOffset + new Vector3(0f, 0.08f, 0f),
                new Color(1.00f, 0.68f, 0.32f), 1.4f, 4.5f);

            var ashGo = new GameObject("IncenseEmber_Sparks");
            ashGo.transform.SetParent(censer, false);
            ashGo.transform.localPosition = localOffset;
            ashGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var psAsh = ashGo.AddComponent<ParticleSystem>();
            var ma = psAsh.main;
            ma.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            ma.startSpeed = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
            ma.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            ma.startColor = new Color(1.00f, 0.82f, 0.44f, 0.90f);
            ma.maxParticles = 18;
            ma.simulationSpace = ParticleSystemSimulationSpace.World;
            var ema = psAsh.emission;
            ema.rateOverTime = 4.5f;
            var sha = psAsh.shape;
            sha.shapeType = ParticleSystemShapeType.Circle;
            sha.radius = 0.16f;
            var na = psAsh.noise;
            na.enabled = true;
            na.strength = 0.22f;
            na.frequency = 0.85f;
            var cola = psAsh.colorOverLifetime;
            cola.enabled = true;
            var ga = new Gradient();
            ga.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.42f), 0f), new GradientColorKey(new Color(0.95f, 0.65f, 0.32f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.18f), new GradientAlphaKey(0f, 1f) });
            cola.color = ga;
            var ra = ashGo.GetComponent<ParticleSystemRenderer>();
            ra.sharedMaterial = GetOrCreateParticleMaterial("P_SoftOrbAddMat", "Zaomeng/SoftAdditiveParticle", "SoftGlowOrb.png", Color.white, 1.5f);
            ra.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void CreateAmbientParticles(Transform parent, string name, Vector3 center, Vector3 boxSize,
                                           string texFile, Color tint, float sizeMin, float sizeMax,
                                           float riseSpeed, float rate, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = tint;
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            vel.y = new ParticleSystem.MinMaxCurve(riseSpeed * 0.7f, riseSpeed * 1.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

            var no = ps.noise;
            no.enabled = true;
            no.strength = 0.28f;
            no.frequency = 0.48f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            string shName = additive ? "Zaomeng/SoftAdditiveParticle" : "Zaomeng/SoftSmokeParticle";
            string matName = "P_Amb_" + Path.GetFileNameWithoutExtension(texFile) + (additive ? "_Add" : "_Alpha");
            psr.sharedMaterial = GetOrCreateParticleMaterial(matName, shName, texFile, Color.white, additive ? 1.25f : 1.0f);
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void SpawnRewardOrb(Transform parent, string name, Vector3 pos, int essenceAmount)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.48f;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = GetOrCreateRouteMaterial("M_GoldGlow");

            var orb = go.AddComponent<EssenceOrb>();
            orb.value = essenceAmount;
        }

        // =========================================================================
        // 九重天沿途九宫格实机采样（输出 1920x1080 3x3 拼图到 output/九重天沿途改造实机.png）
        // =========================================================================
        public static void CaptureNineTierSheet()
        {
            var cam = Camera.main;
            var player = GameObject.Find("Player");
            if (cam == null || player == null)
            {
                Debug.LogWarning("[RouteScenery v4] 缺少 MainCamera 或 Player，跳过九宫格截图");
                return;
            }

            string rootOut = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "output"));
            string subDir = Path.Combine(rootOut, "route_previews");
            Directory.CreateDirectory(subDir);

            Vector3 oldPlayerPos = player.transform.position;
            Quaternion oldPlayerRot = player.transform.rotation;
            Vector3 oldCamPos = cam.transform.position;
            Quaternion oldCamRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;

            float[] sampleZ =
            {
                -4.5f,   // 01 云海浮岛：白玉石狮守门 + 迎客松台(枝叶卡) + 松后悬岛
                41.5f,   // 02 石林天阶：左崖断索悬石 + 右侧苔碑与可走入绕行石阶
                84.5f,   // 03 云台天宫：越过月台后的右侧可走入玉台香庭、白玉香炉与月洞框景
                136.5f,  // 04 炽焰火山：右侧外崖肩无顶烽台（双梯朝内）+ 斜火缝
                180.5f,  // 05 冰晶雪峰：左背风雪墙与朝内冰簇 + 右冰宫灯与独立可走入避风亭
                225.5f,  // 06 雷暴紫电：双引雷铜碑柱夹道 + 紫晶悬浮雷核与地面铜纹预警阵
                270.5f,  // 07 巨树森林：写实古树拱冠(枝叶卡)与根桥压顶 + 缠藤扶手 + 柔和叶隙神光
                312.5f,  // 08 天宫楼阁：14盏青玉宫灯引路 + 崖基近廊/三层侧楼/远景天宫主殿
                380.5f,  // 09 金顶神光：白玉莲瓣矮栏敞开云海 + 崖基双阙与鎏金石狮守两翼 + 金顶巫鹰
            };

            int cellW = 640, cellH = 360;
            Texture2D sheet = new Texture2D(cellW * 3, cellH * 3, TextureFormat.RGB24, false);
            var realmSky = Object.FindObjectOfType<RealmSky>();

            for (int i = 0; i < 9; i++)
            {
                float pz = sampleZ[i];
                float py = LevelLayout.Y(pz);
                player.transform.position = new Vector3(0f, py + 0.04f, pz);
                player.transform.rotation = Quaternion.identity;

                if (realmSky != null) realmSky.previewTier = i;

                Vector3 camPos = player.transform.position + new Vector3(0f, 2.35f, -5.2f);
                Vector3 lookTarget = player.transform.position + new Vector3(0f, 3.85f, 8.5f);
                if (i == 2)
                    lookTarget = player.transform.position + new Vector3(3.2f, 3.3f, 8.5f);
                else if (i == 8)
                    lookTarget = player.transform.position + new Vector3(0f, 4.5f, 11.0f);

                cam.transform.position = camPos;
                cam.transform.LookAt(lookTarget);
                cam.fieldOfView = (i == 8) ? 60f : 55f;

                var rt = RenderTexture.GetTemporary(cellW, cellH, 24, RenderTextureFormat.ARGB32);
                rt.antiAliasing = 4;
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var cellTex = new Texture2D(cellW, cellH, TextureFormat.RGB24, false);
                cellTex.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                cellTex.Apply();
                File.WriteAllBytes(Path.Combine(subDir, $"tier_{(i + 1):00}.png"), cellTex.EncodeToPNG());

                int col = i % 3;
                int row = 2 - (i / 3);
                sheet.SetPixels(col * cellW, row * cellH, cellW, cellH, cellTex.GetPixels());

                RenderTexture.active = null;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(cellTex);
            }

            if (realmSky != null) realmSky.previewTier = -1;
            player.transform.position = oldPlayerPos;
            player.transform.rotation = oldPlayerRot;
            cam.transform.position = oldCamPos;
            cam.transform.rotation = oldCamRot;
            cam.fieldOfView = oldFov;

            sheet.Apply();
            string outSheet = Path.Combine(rootOut, "九重天沿途改造实机.png");
            File.WriteAllBytes(outSheet, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            Debug.Log("[RouteScenery v4] 九宫格实机采样图已输出 -> " + outSheet);
        }
    }
}
