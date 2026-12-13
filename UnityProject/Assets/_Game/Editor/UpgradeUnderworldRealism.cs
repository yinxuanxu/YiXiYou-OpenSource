using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using System.IO;
using System.Linq;
using System.Text;
using Zaomeng;

/// <summary>
/// 一键写实化升级：把转轮殿 + 十八层地狱的石、木、漆、瓦、青铜材质全部升级到
/// YiXiYou/Carved Hall Realistic PBR（世界空间三平面法线 + 潮湿高光 + 缝隙AO + 苔藓 + 幽暗边缘反光），
/// 同时挂载零依赖 ACES Filmic 电影级后处理（UnderworldCinematicFX）。
/// 严格保护 Black river / Underworld channel water / 灯纸 / 熔岩 / 古卷 / 天光光柱。
/// 幂等，可重复执行。
/// </summary>
public static class UpgradeUnderworldRealism
{
    const string ScenePath = "Assets/_Game/Scenes/Underworld_Travel.unity";
    const string SurfDir = "Assets/_Game/Models/Realms/WheelHallSurfaces";
    const string PbrDir = "Assets/_Game/Models/Realms/RealisticPBR";
    const string QaOutDir = "./output/写实PBR材质库/Unity实机验收";

    struct PbrSet
    {
        public Texture2D albedo, normal, ms, ao;
    }

    static readonly string[] SetNames =
    {
        "DampBasalt", "CarvedBluestone", "AgedCinnabarWood",
        "SmokedAncientElm", "PatinaBronze", "DampDarkTile"
    };

    [MenuItem("Tools/Upgrade Underworld Realism")]
    public static void Run()
    {
        ConfigureTextureImporters();
        int upgraded = UpgradeMaterialsOnly();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        // 给场景主相机挂上 ACES Filmic 后处理（若未挂载）
        var mainCam = Camera.main ?? Object.FindObjectOfType<Camera>();
        if (mainCam)
        {
            var fx = mainCam.GetComponent<UnderworldCinematicFX>();
            if (!fx) fx = mainCam.gameObject.AddComponent<UnderworldCinematicFX>();
            fx.exposure = 1.22f;
            fx.contrast = 1.04f;
            fx.bloomIntensity = 0.24f;
            fx.bloomThreshold = 0.70f;
            fx.vignette = 0.16f;
            EditorUtility.SetDirty(mainCam.gameObject);
        }

        // 把十八狱烘焙的石阶/折返石台/岩顶/侧崖/断崖封壁以及地底背岩统一绑定到写实潮湿玄武岩材质
        var caveMat = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Cave damp shale.mat")
                   ?? AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/玄武岩.mat");
        var stairMat = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Chiselled basalt.mat") ?? caveMat;
        var deepRoot = GameObject.Find("十八狱 · 深层回廊");
        int structuralUpdated = 0;
        if (deepRoot && caveMat)
        {
            foreach (var r in deepRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                string rn = r.gameObject.name;
                if (rn.StartsWith("折返石台") || rn.StartsWith("石阶"))
                {
                    r.sharedMaterial = stairMat;
                    EditorUtility.SetDirty(r);
                    structuralUpdated++;
                }
                else if (rn.StartsWith("岩顶") || rn.StartsWith("侧崖") || rn.StartsWith("断崖封壁"))
                {
                    r.sharedMaterial = caveMat;
                    EditorUtility.SetDirty(r);
                    structuralUpdated++;
                }
            }
        }
        // 也覆盖地府前半段的通用石壁/地面（若使用旧 Underworld Preview Surface 非灯罩材质）
        foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
        {
            var sm = r.sharedMaterial;
            if (!sm || !sm.shader) continue;
            if (sm.shader.name == "Zaomeng/Underworld Preview Surface" &&
                (!sm.HasProperty("_LampGlass") || sm.GetFloat("_LampGlass") < 0.5f))
            {
                if (r.gameObject.name.Contains("阶") || r.gameObject.name.Contains("台") || r.gameObject.name.Contains("桥"))
                    r.sharedMaterial = stairMat;
                else
                    r.sharedMaterial = caveMat;
                EditorUtility.SetDirty(r);
                structuralUpdated++;
            }
        }
        Debug.Log($"[Realism] Bound {structuralUpdated} baked cavern/stair renderers to DampBasalt Realistic PBR.");

        // 给转轮殿外廊、飞檐、奈河桥头补一组带软阴影的电影级写实光组（解决偏暗且彻底告别无影平光感）
        var hallObj = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "WheelHallLit");
        if (hallObj)
        {
            var oldFill = hallObj.transform.Find("转轮殿写实补光组");
            if (oldFill) Object.DestroyImmediate(oldFill.gameObject);
            var fillRoot = new GameObject("转轮殿写实补光组").transform;
            fillRoot.SetParent(hallObj.transform, false);

            // 1. 桥头高位冷青聚光主光（克制强度：只勾重檐飞角与湿石阶，绝不把红墙照成荧光红！）
            AddHallSpot(fillRoot, "桥头高位天光主光", new Vector3(24f, 17.5f, -4.5f), new Vector3(0f, 6.2f, 0f),
                new Color(0.68f, 0.80f, 0.96f), 1.05f, 52f, 64f, true);
            // 2. 重檐左右弱轮廓补光（只勾起翘黑瓦微光，保留深邃檐下阴影）
            AddHallPoint(fillRoot, "重檐左轮廓光", new Vector3(14f, 14.5f, -12f), new Color(0.60f, 0.76f, 0.96f), 0.55f, 28f, false);
            AddHallPoint(fillRoot, "重檐右轮廓光", new Vector3(14f, 14.5f, 12f), new Color(0.60f, 0.76f, 0.96f), 0.55f, 28f, false);
            // 3. 殿内轮回巨轮背光（温暖金雾衬托转轮剪影！）
            AddHallPoint(fillRoot, "转轮背光金雾", new Vector3(-4.2f, 5.0f, 0f), new Color(1.0f, 0.68f, 0.30f), 2.8f, 16f, true);
            // 4. 门廊两盏暖黄灯笼补光（带软阴影，在湿石地砖上拉出克制琥珀暖反光）
            AddHallPoint(fillRoot, "廊灯暖池左", new Vector3(9.0f, 4.9f, -3.5f), new Color(1.0f, 0.54f, 0.18f), 1.25f, 13f, true);
            AddHallPoint(fillRoot, "廊灯暖池右", new Vector3(9.0f, 4.9f, 3.5f), new Color(1.0f, 0.54f, 0.18f), 1.25f, 13f, true);
            // 5. 奈河水面暗青微光反射
            AddHallPoint(fillRoot, "奈河水雾微光", new Vector3(19f, 1.6f, 0f), new Color(0.20f, 0.62f, 0.66f), 0.75f, 22f, false);

            // 6. 转轮殿专属反射探针（克制反射强度，使湿石倒映真实暗红大殿与琥珀灯火）
            var hallProbe = AddProbe(fillRoot, "转轮殿反射探针", new Vector3(8.5f, 4.2f, 0f), new Vector3(52f, 24f, 52f));
            hallProbe.intensity = 0.85f;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Realism] Upgrade complete: {upgraded} materials upgraded to Realistic PBR + ACES Filmic.");
    }

    static void AddHallPoint(Transform parent, string name, Vector3 localPos, Color c, float intensity, float range, bool softShadow)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = localPos;
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = softShadow ? LightShadows.Soft : LightShadows.None;
        if (softShadow) { l.shadowStrength = 0.85f; l.shadowBias = 0.04f; l.shadowNormalBias = 0.25f; }
    }

    static void AddHallSpot(Transform parent, string name, Vector3 localPos, Vector3 localTarget, Color c, float intensity, float range, float angle, bool softShadow)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = localPos;
        l.transform.localRotation = Quaternion.LookRotation((localTarget - localPos).normalized, Vector3.up);
        l.type = LightType.Spot;
        l.spotAngle = angle;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = softShadow ? LightShadows.Soft : LightShadows.None;
        if (softShadow) { l.shadowStrength = 0.88f; l.shadowBias = 0.04f; l.shadowNormalBias = 0.30f; }
    }

    internal static ReflectionProbe AddProbe(Transform parent, string name, Vector3 pos, Vector3 boxSize, bool worldSpace = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        if (worldSpace) go.transform.position = pos;
        else go.transform.localPosition = pos;
        var p = go.AddComponent<ReflectionProbe>();
        p.mode = ReflectionProbeMode.Realtime;
        p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        p.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        p.size = boxSize;
        p.resolution = 256;
        p.hdr = true;
        p.boxProjection = true;
        p.intensity = 1.25f;
        p.clearFlags = ReflectionProbeClearFlags.SolidColor;
        p.backgroundColor = new Color(0.018f, 0.024f, 0.034f);
        p.nearClipPlane = 0.2f;
        p.farClipPlane = 80f;
        return p;
    }

    public static void ConfigureTextureImporters()
    {
        foreach (var set in SetNames)
        {
            string dir = PbrDir + "/" + set;
            ConfigureOne(dir + "/albedo.png", false, true);
            ConfigureOne(dir + "/normal.png", true, false);
            ConfigureOne(dir + "/metallic_smoothness.png", false, false);
            ConfigureOne(dir + "/ao.png", false, false);
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    }

    static void ConfigureOne(string assetPath, bool isNormal, bool srgb)
    {
        var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (!imp) return;
        bool dirty = false;
        var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (imp.textureType != targetType) { imp.textureType = targetType; dirty = true; }
        if (!isNormal && imp.sRGBTexture != srgb) { imp.sRGBTexture = srgb; dirty = true; }
        if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
        if (imp.anisoLevel < 8) { imp.anisoLevel = 8; dirty = true; }
        if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
        if (imp.mipmapEnabled != true) { imp.mipmapEnabled = true; dirty = true; }
        if (dirty) imp.SaveAndReimport();
    }

    static PbrSet LoadSet(string name)
    {
        string d = PbrDir + "/" + name;
        return new PbrSet
        {
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(d + "/albedo.png"),
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(d + "/normal.png"),
            ms = AssetDatabase.LoadAssetAtPath<Texture2D>(d + "/metallic_smoothness.png"),
            ao = AssetDatabase.LoadAssetAtPath<Texture2D>(d + "/ao.png"),
        };
    }

    public static int UpgradeMaterialsOnly()
    {
        var pbrShader = Shader.Find("YiXiYou/Carved Hall Realistic PBR");
        if (!pbrShader)
        {
            Debug.LogError("[Realism] Shader 'YiXiYou/Carved Hall Realistic PBR' not found!");
            return 0;
        }

        var basalt = LoadSet("DampBasalt");
        var carved = LoadSet("CarvedBluestone");
        var cinnabar = LoadSet("AgedCinnabarWood");
        var elm = LoadSet("SmokedAncientElm");
        var bronze = LoadSet("PatinaBronze");
        var tile = LoadSet("DampDarkTile");

        if (!basalt.albedo || !carved.albedo || !bronze.albedo)
        {
            Debug.LogError("[Realism] PBR textures missing in " + PbrDir);
            return 0;
        }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { SurfDir });
        int count = 0;

        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) continue;
            string n = m.name;

            // 严格跳过受保护的特效/水体/灯纸材质
            if (n.Contains("Black river") || n.Contains("channel water") || n.Contains("Lantern") ||
                n.Contains("灯纸") || n.Contains("残卷古纸") || n.Contains("熔岩火缝") ||
                n.Contains("天光光柱") || n.Contains("门后淡金雾") || n.Contains("内殿薄雾") || n.Contains("匾额鎏金") || n.Contains("匾书字金") || n.Contains("青瓷") || n.Contains("Ivory lamp"))
                continue;

            // 孽镜铜面：双面乌黑古铜幽镜（内藏缓慢游动的幽青暗雾，彻底告别白青磨砂感）
            if (n.Contains("孽镜铜面"))
            {
                var mirrorSh = Shader.Find("YiXiYou/Obsidian Karma Mirror") ?? Shader.Find("Zaomeng/DoubleSidedStandard");
                if (mirrorSh) m.shader = mirrorSh;
                m.SetColor("_BaseColor", new Color(0.015f, 0.036f, 0.044f, 1f));
                m.SetColor("_SwirlColor", new Color(0.14f, 0.46f, 0.52f, 1f));
                m.SetColor("_RimColor", new Color(0.20f, 0.48f, 0.48f, 1f));
                if (bronze.normal) { m.SetTexture("_BumpMap", bronze.normal); m.SetFloat("_BumpScale", 0.08f); }
                m.SetFloat("_SwirlStrength", 0.72f);
                EditorUtility.SetDirty(m);
                count++;
                continue;
            }

            // 玄冰晶簇：暗蓝透光冰瀑 Shader（深寒板岩蓝冰核 + 细微冰裂 + 顶面薄霜，零塑料荧光感）
            if (n.Contains("玄冰晶簇"))
            {
                var iceSh = Shader.Find("YiXiYou/Dark Glacial Ice");
                if (iceSh) m.shader = iceSh;
                m.SetColor("_DeepColor", new Color(0.025f, 0.062f, 0.105f, 1f));
                m.SetColor("_EdgeColor", new Color(0.36f, 0.60f, 0.80f, 1f));
                m.SetColor("_CrackColor", new Color(0.48f, 0.64f, 0.76f, 1f));
                m.SetColor("_FrostColor", new Color(0.58f, 0.68f, 0.76f, 1f));
                if (basalt.normal) m.SetTexture("_BumpMap", basalt.normal);
                m.SetFloat("_Tiling", 0.85f);
                m.SetFloat("_BumpScale", 0.65f);
                m.SetFloat("_FrostAmount", 0.42f);
                m.SetFloat("_RimStrength", 0.34f);
                EditorUtility.SetDirty(m);
                count++;
                continue;
            }

            // 映射所有建筑/岩洞/雕石/木构/金属材质到写实三平面 PBR（精细调校版：克制法线、冷青石色温、温润朱漆）
            if (n.StartsWith("玄武岩") || n.Contains("basalt") || n.Contains("Basalt") ||
                n.Contains("shale") || n.Contains("slate") || n.Contains("石壁同料"))
            {
                ApplyPbr(m, pbrShader, basalt, new Color(0.68f, 0.72f, 0.78f),
                    0.50f, 0.85f, 0f, 0.06f, 0.52f, 0.48f, 0.16f, 0.055f, new Color(0.32f, 0.40f, 0.48f));
                count++;
            }
            else if (n.StartsWith("旧青石雕面") || n.Contains("Pale carved stone"))
            {
                ApplyPbr(m, pbrShader, carved, new Color(0.66f, 0.70f, 0.74f),
                    0.92f, 0.68f, 0f, 0.04f, 0.44f, 0.30f, 0.18f, 0.05f, new Color(0.34f, 0.42f, 0.48f));
                count++;
            }
            else if (n.StartsWith("石苔"))
            {
                ApplyPbr(m, pbrShader, carved, new Color(0.24f, 0.34f, 0.18f),
                    0.85f, 0.70f, 0f, -0.15f, 0.48f, 0.18f, 0.85f, 0.03f, new Color(0.20f, 0.30f, 0.18f));
                count++;
            }
            else if (n.StartsWith("旧朱漆") || n.Contains("cinnabar"))
            {
                // 压深为沉稳暗宋代古朱漆（彻底告别亮红塑料感！）
                ApplyPbr(m, pbrShader, cinnabar, new Color(0.46f, 0.34f, 0.30f),
                    0.92f, 0.62f, 0.02f, -0.02f, 0.48f, 0.08f, 0.0f, 0.045f, new Color(0.38f, 0.22f, 0.16f));
                count++;
            }
            else if (n.StartsWith("烟熏榆木") || n.Contains("Smoked elm"))
            {
                ApplyPbr(m, pbrShader, elm, new Color(0.62f, 0.56f, 0.50f),
                    0.85f, 0.70f, 0.0f, 0.02f, 0.50f, 0.10f, 0.0f, 0.045f, new Color(0.32f, 0.28f, 0.24f));
                count++;
            }
            else if (n.StartsWith("青黑瓦") || n.Contains("tile"))
            {
                ApplyPbr(m, pbrShader, tile, new Color(0.64f, 0.68f, 0.74f),
                    0.68f, 0.90f, 0.05f, 0.12f, 0.50f, 0.50f, 0.15f, 0.075f, new Color(0.36f, 0.44f, 0.54f));
                count++;
            }
            else if (n.StartsWith("磨边铜") || n.Contains("Worn gilt"))
            {
                ApplyPbr(m, pbrShader, bronze, new Color(1.48f, 1.24f, 0.76f),
                    1.15f, 0.65f, 0.88f, 0.22f, 0.38f, 0.08f, 0.0f, 0.16f, new Color(0.72f, 0.56f, 0.30f));
                count++;
            }
            else if (n.StartsWith("氧化青铜") || n.Contains("Ridge bronze"))
            {
                ApplyPbr(m, pbrShader, bronze, new Color(1.08f, 1.04f, 0.94f),
                    1.10f, 0.75f, 0.84f, 0.15f, 0.46f, 0.18f, 0.0f, 0.14f, new Color(0.46f, 0.56f, 0.50f));
                count++;
            }
            else if (n.StartsWith("铜绿"))
            {
                ApplyPbr(m, pbrShader, bronze, new Color(0.68f, 1.02f, 0.88f),
                    1.05f, 0.75f, 0.45f, 0.04f, 0.45f, 0.16f, 0.0f, 0.09f, new Color(0.34f, 0.54f, 0.48f));
                count++;
            }
            else if (n.StartsWith("玄铁"))
            {
                ApplyPbr(m, pbrShader, bronze, new Color(0.56f, 0.60f, 0.66f),
                    1.10f, 0.85f, 0.84f, 0.18f, 0.48f, 0.20f, 0.0f, 0.13f, new Color(0.44f, 0.50f, 0.58f));
                count++;
            }
            else if (n.StartsWith("旧石青彩绘"))
            {
                ApplyPbr(m, pbrShader, carved, new Color(0.52f, 0.68f, 0.80f),
                    0.85f, 0.60f, 0.02f, 0.06f, 0.38f, 0.08f, 0.0f, 0.075f, new Color(0.34f, 0.48f, 0.58f));
                count++;
            }
        }

        AssetDatabase.SaveAssets();
        return count;
    }

    static void ApplyPbr(Material m, Shader sh, PbrSet s, Color tint,
                         float tiling, float bump, float metallic, float smoothBias,
                         float ao, float wetness, float moss, float rim, Color rimColor)
    {
        m.shader = sh;
        m.SetColor("_Color", tint);
        m.SetTexture("_MainTex", s.albedo);
        m.SetTexture("_BumpMap", s.normal);
        m.SetFloat("_BumpScale", bump);
        m.SetTexture("_MSMap", s.ms);
        m.SetTexture("_AOMap", s.ao);
        m.SetFloat("_Tiling", tiling);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_SmoothnessBias", smoothBias);
        m.SetFloat("_AOStrength", ao);
        m.SetFloat("_Wetness", wetness);
        m.SetFloat("_MossStrength", moss);
        m.SetColor("_MossColor", new Color(0.055f, 0.090f, 0.045f, 1f));
        m.SetFloat("_RimStrength", rim);
        m.SetColor("_RimColor", rimColor);
        EditorUtility.SetDirty(m);
    }

    // ---------------------------------------------------------------- 隔离实机全套验收截图
    static Vector3 Foot(int i)
    {
        int dir = i % 2 == 0 ? 1 : -1;
        return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
    }
    static int Dir(int i) => i % 2 == 0 ? 1 : -1;

    [MenuItem("Tools/Capture Realism QA")]
    public static void CaptureQA()
    {
        Run();
        AssembleEighteenHells.Run();
        FinishWheelHall.Run();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(QaOutDir);

        // 模拟真实进入地府时的三段环境光（与 UnderworldPreview.SetOutside(false) 一致）
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.21f, .24f, .29f);
        RenderSettings.ambientEquatorColor = new Color(.14f, .155f, .18f);
        RenderSettings.ambientGroundColor = new Color(.065f, .072f, .088f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;

        var camGO = new GameObject("RealismQACam");
        var cam = camGO.AddComponent<Camera>();
        // 开启延迟渲染 + 深度法线缓冲（无限真实 PBR 像素灯 + 真实 SSAO 接触阴影！）
        cam.renderingPath = RenderingPath.DeferredShading;
        cam.depthTextureMode = DepthTextureMode.DepthNormals;
        cam.allowHDR = true;

        var fx = camGO.AddComponent<UnderworldCinematicFX>();
        bool isLin = QualitySettings.activeColorSpace == ColorSpace.Linear;
        fx.exposure = isLin ? 0.96f : 1.12f;
        fx.contrast = 1.06f;
        fx.bloomIntensity = 0.28f;
        fx.bloomThreshold = isLin ? 0.95f : 0.78f;
        fx.vignette = 0.26f;
        fx.aoStrength = 0.74f;
        fx.aoRadius = 0.60f;

        // 为十八狱关键英雄光源开启软阴影 + 放置四段反射探针并立刻烘焙环境反射（告别纯黑金属/湿石！）
        var deepRoot = GameObject.Find("十八狱 · 深层回廊");
        if (deepRoot)
        {
            foreach (var l in deepRoot.GetComponentsInChildren<Light>(true))
            {
                string ln = l.gameObject.name;
                if (ln.Contains("引魂灯") || ln.Contains("火盆") || ln.Contains("绞盘") ||
                    ln.Contains("孽镜") || ln.Contains("鬼门") || ln.Contains("天光聚光") || ln.Contains("冰渊暖灯"))
                {
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.86f;
                    l.shadowBias = 0.04f;
                    l.shadowNormalBias = 0.25f;
                }
            }

        }

        // 立刻刷新全部实时反射探针（使湿石反光、黑冰瀑布、乌铜孽镜都能反射真实环境灯火）
        foreach (var probe in Object.FindObjectsOfType<ReflectionProbe>())
            probe.RenderProbe();

        // Linear 空间下环境光能量校准（深邃暗部 + 清晰轮廓）
        if (isLin)
        {
            RenderSettings.ambientSkyColor = new Color(.095f, .118f, .158f);
            RenderSettings.ambientEquatorColor = new Color(.052f, .060f, .078f);
            RenderSettings.ambientGroundColor = new Color(.020f, .024f, .034f);
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = 90f;
            QualitySettings.pixelLightCount = 8;
        }
        Debug.Log($"[Realism] ActiveColorSpace={QualitySettings.activeColorSpace}, RenderingPath={cam.renderingPath}");

        var rt = new RenderTexture(1440, 810, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.allowHDR = true;
        cam.targetTexture = rt;
        cam.nearClipPlane = 0.08f;
        cam.farClipPlane = 320f;
        cam.fieldOfView = 62f;
        cam.clearFlags = CameraClearFlags.SolidColor;

        var sb = new StringBuilder();
        sb.AppendLine("UNITY REALISM QA " + Application.unityVersion);

        // 1) 转轮殿验收视角（验证 PBR 湿石/漆木/青铜 + 奈河水体未破坏）
        var hall = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "WheelHallLit");
        if (hall)
        {
            SetFog(cam, new Color(.036f, .042f, .052f), 0.022f);
            cam.fieldOfView = 42f;
            Shot(cam, rt, hall.transform.TransformPoint(new Vector3(30f, 6.0f, 0.5f)),
                 hall.transform.TransformPoint(new Vector3(0f, 5.0f, 0f)), "R_V2_转轮殿桥头");
            Shot(cam, rt, hall.transform.TransformPoint(new Vector3(11.8f, 4.35f, 6.35f)),
                 hall.transform.TransformPoint(new Vector3(8.65f, 5.35f, 3.45f)), "R_L1_转轮殿廊下灯笼");
            cam.fieldOfView = 46f;
            Shot(cam, rt, hall.transform.TransformPoint(new Vector3(1.9f, 2.20f, 5.6f)),
                 hall.transform.TransformPoint(new Vector3(0f, 8.05f, 0.2f)), "R_W_转轮殿藻井");

            // 检查 Black river 完好
            foreach (var r in hall.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.name.ToLower().Contains("river")))
            {
                var col = r.GetComponent<Collider>();
                sb.AppendLine($"[RIVER] {r.name} mat={(r.sharedMaterial ? r.sharedMaterial.name : "NULL")} shader={(r.sharedMaterial && r.sharedMaterial.shader ? r.sharedMaterial.shader.name : "NULL")} colEnabled={(col ? col.enabled.ToString() : "none")}");
            }
        }

        // 2) 十八层地狱四段 + 关键特写（对齐 CaptureHells.cs 相同机位，方便前后对比）
        cam.fieldOfView = 62f;
        SetFog(cam, new Color(.036f, .042f, .052f), 0.030f);
        Shot(cam, rt, Foot(2) + new Vector3(-Dir(2) * 3.0f, 1.75f, .9f), Foot(2) + new Vector3(Dir(2) * 9f, 1.95f, -1.4f), "R_S1_段一_幽冥灯阶");
        Shot(cam, rt, Foot(2) + new Vector3(Dir(2) * 1.1f, 1.35f, -1.4f), Foot(2) + new Vector3(-Dir(2) * 1.05f, 1.15f, -3.15f), "R_D2_生死簿古卷");

        SetFog(cam, new Color(.058f, .028f, .024f), 0.026f);
        Shot(cam, rt, Foot(6) + new Vector3(-Dir(6) * 4.5f, 1.80f, 1.6f), Foot(6) + new Vector3(Dir(6) * 8f, 3.4f, -2.2f), "R_S2_段二_熔火断崖");
        // 新版饕餮火鼎绞盘特写
        Shot(cam, rt, Foot(6) + new Vector3(Dir(6) * 0.4f, 1.95f, -0.5f), Foot(6) + new Vector3(Dir(6) * 2.70f, 1.55f, -3.30f), "R_D3_饕餮火鼎绞盘");

        SetFog(cam, new Color(.028f, .048f, .066f), 0.028f);
        Shot(cam, rt, Foot(11) + new Vector3(-Dir(11) * 4.0f, 1.80f, 1.7f), Foot(11) + new Vector3(Dir(11) * 6f, 2.4f, -2.6f), "R_S3_段三_寒冰镜渊");

        SetFog(cam, new Color(.065f, .068f, .072f), 0.018f);
        Shot(cam, rt, Foot(16) + new Vector3(-Dir(16) * 4.2f, 2.35f, 3.0f), Foot(16) + new Vector3(Dir(16) * 7f, 3.0f, -1.4f), "R_S4_段四_破暗天光道");
        Shot(cam, rt, Foot(16) + new Vector3(-Dir(16) * 5.0f, 2.15f, 1.9f), Foot(16) + new Vector3(0f, 2.8f, -0.3f), "R_D1_鬼门关牌坊");

        var plaque = deepRoot.GetComponentsInChildren<MeshRenderer>().First(r =>
            r.name.Contains("背面金雕匾") && r.bounds.center.x<0);
        var center = plaque.bounds.center;
        Shot(cam,rt,center+new Vector3(-1.55f,.02f,.08f),center,"R_D4_鬼门关金匾");
        Object.DestroyImmediate(camGO);
        rt.Release();
        File.WriteAllText(Path.Combine(QaOutDir, "realism_qa_log.txt"), sb.ToString());
        Debug.Log(sb.ToString());
        Debug.Log("REALISM_QA_DONE");
    }

    static void SetFog(Camera cam, Color c, float density)
    {
        RenderSettings.fogColor = c;
        RenderSettings.fogDensity = density;
        cam.backgroundColor = c;
    }

    static void Shot(Camera cam, RenderTexture rt, Vector3 eye, Vector3 at, string name)
    {
        cam.transform.position = eye;
        cam.transform.LookAt(at);
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(QaOutDir, name + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        Debug.Log("[REALISM_SHOT] " + name);
    }
}
