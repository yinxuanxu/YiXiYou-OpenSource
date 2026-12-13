using UnityEditor;
using Zaomeng;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.IO;

/// <summary>
/// 十八层地狱中段 Phase 1：精雕资产装配。
/// 只写 `十八狱 · 深层回廊` 根下的装饰组，不碰转轮殿/奈河，不动路线与检查点。
/// 可重复执行：每次先清掉自己建的四个段组再重建。
/// </summary>
public static class AssembleEighteenHells
{
    const string Scene = "Assets/_Game/Scenes/Underworld_Travel.unity";
    const string KitDir = "Assets/_Game/Models/Realms/UnderworldKit";
    const string SurfDir = "Assets/_Game/Models/Realms/WheelHallSurfaces";
    const string RootName = "十八狱 · 深层回廊";

    static readonly string[] SegNames = { "段一 · 幽冥灯阶", "段二 · 熔火断崖", "段三 · 寒冰镜渊", "段四 · 破暗天光道" };
    static readonly string[] RootExtras = { "天光组", "灯光组" };

    static Dictionary<string, Material> mat = new Dictionary<string, Material>();
    static readonly List<string> log = new List<string>();

    // ---- 关卡几何（与 UnderworldPreview.BuildDeepRoute 完全一致）----
    static Vector3 Foot(int i)
    {
        int dir = i % 2 == 0 ? 1 : -1;                  // 偶数级在 x=-10
        return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
    }
    static int Dir(int i) => i % 2 == 0 ? 1 : -1;

    [MenuItem("Tools/Rebuild Eighteen Hells")]
    public static void Run()
    {
        log.Clear();
        EnsureMaterials();

        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var rootGO = GameObject.Find(RootName);
        if (!rootGO) rootGO = new GameObject(RootName);
        var root = rootGO.transform;

        // 幂等：清掉上一次生成的段组与灯光
        foreach (var n in SegNames.Concat(RootExtras))
        {
            var old = root.Find(n);
            if (old) Object.DestroyImmediate(old.gameObject);
        }
        var lightRoot = new GameObject("灯光组");
        lightRoot.transform.SetParent(root, false);

        var seg = new Transform[4];
        for (int s = 0; s < 4; s++)
        {
            var g = new GameObject(SegNames[s]);
            g.transform.SetParent(root, false);
            seg[s] = g.transform;
        }

        BuildSegment1(seg[0], lightRoot.transform);
        BuildSegment2(seg[1], lightRoot.transform);
        BuildSegment3(seg[2], lightRoot.transform);
        BuildSegment4(seg[3], lightRoot.transform);
        DressOrganicCavern(root);
        DressLandings(root, lightRoot.transform);
        AnchorSideFixtures(root);
        ConnectIceLandings(root);
        SeatOtherFixtures(root);
        BuildStairRailings.BuildForRoot(root);
        LightReturnCorridor(root);
        ResolveReturnFloorOverlap(root);
        var hall=scene.GetRootGameObjects().FirstOrDefault(o=>o.name=="WheelHallLit");
        if(hall){
            var holder=hall.transform.Find("转轮殿写实补光组");
            if(holder){
                var old=holder.Find("内殿轮后薄雾");
                if(!old){
                var mist=GameObject.CreatePrimitive(PrimitiveType.Quad);
                mist.name="内殿轮后薄雾";
                Object.DestroyImmediate(mist.GetComponent<Collider>());
                mist.transform.SetParent(holder,false);
                mist.transform.localPosition=new Vector3(-4.5f,4.1f,0);
                mist.transform.localRotation=Quaternion.Euler(0,90,0);
                mist.transform.localScale=new Vector3(4,3,1);
                var renderer=mist.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=mat["内殿薄雾"];
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                }
            }
        }
            var oldProbes = root.Find("反射探针组");
            if (oldProbes) Object.DestroyImmediate(oldProbes.gameObject);
            var pRoot = new GameObject("反射探针组").transform;
            pRoot.SetParent(root, false);
            UpgradeUnderworldRealism.AddProbe(pRoot, "Probe_S1", Foot(2) + new Vector3(0, 2.6f, -2.5f), new Vector3(26, 14, 24), true);
            UpgradeUnderworldRealism.AddProbe(pRoot, "Probe_S2", Foot(6) + new Vector3(0, 2.6f, -2.5f), new Vector3(26, 16, 24), true);
            UpgradeUnderworldRealism.AddProbe(pRoot, "Probe_S3", Foot(11) + new Vector3(0, 2.6f, -2.5f), new Vector3(26, 14, 24), true);
            UpgradeUnderworldRealism.AddProbe(pRoot, "Probe_S4", Foot(16) + new Vector3(0, 2.8f, -1.5f), new Vector3(26, 16, 24), true);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("十八狱 Phase 1 装配 " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        foreach (var l in log) sb.AppendLine(l);
        sb.AppendLine("总计 " + log.Count + " 件");
        Directory.CreateDirectory("./output/十八狱/Phase1");
        File.WriteAllText("./output/十八狱/Phase1/assemble_log.txt", sb.ToString());
        Debug.Log(sb.ToString());
    }

    // ---------------------------------------------------------------- 段一
    static void BuildSegment1(Transform p, Transform lights)
    {
        for (int i = 0; i <= 3; i++)
        {
            var f = Foot(i);
            int d = Dir(i);
            if (i == 0)
            {
                // UH03 and UH06 face local +Z in the imported FBX.
                Put("UH03", p, f, new Vector3(-.25f, 0f, 2.02f), 180f, .70f);
                var stele0 = Put("UH06", p, f, new Vector3(-2.98f, 0f, -4.55f), 142f, .62f);
                AttachSteleLore(stele0, 18 - i);
                PlaceLantern(new Vector3(2.58f, 0f, -4.55f), .70f);
                ColdLight(lights, "首台阶口柔光", f + new Vector3(3f, 2.7f, -.8f),
                    new Color(.58f, .67f, .80f), .72f, 8f);
                PlaceEntranceShoulder(p, f + new Vector3(-2.57f, -.29f, -4.55f));
                PlaceEntranceShoulder(p, f + new Vector3(2.42f, -.29f, -4.55f));
            }
            else
            {
                Put("UH03", p, f, new Vector3(-d * .52f, 0f, -6.05f), 0f, .78f);
                var stele = Put("UH06", p, f, new Vector3(-d * 1.25f, 0f, -2.84f), d * 23f, .48f);
                AttachSteleLore(stele, 18 - i);
                PlaceLantern(new Vector3(-d * 1.45f, 0f, .7f), .74f);
            }
            ColdLight(lights, "灯阶洞顶冷光" + i, f + new Vector3(-d * 2.5f, 8.2f, -1.8f), new Color(.52f, .70f, .92f), 1.35f, 18.0f);

            void PlaceLantern(Vector3 offset, float scale)
            {
                Put("UH12", p, f, offset, 0f, scale);
                WarmLight(lights, "引魂灯" + i, f + offset + Vector3.up * (2.05f * scale),
                    new Color(1f, .70f, .36f), 2.8f, 11.5f);
            }

            // 青铜悬炉灯：吊在檐下
            Put("UH17", p, f, new Vector3(d * 2.35f, 6.35f, -1.30f), 0f, 1f);
            // 岩笋铁链：顶部锚在岩顶
            Put("UH05", p, f, new Vector3(-d * 2.45f, 10.55f, -2.10f), 0f, 1f, false);
            // UH02's long rail is on local +X. Keep only that cliff-side run.
            var rail = Put("UH02", p, f, new Vector3(-d * .33f, -.55f, -2.5f), d > 0 ? 180f : 0f, 1f, false);
            foreach (var piece in rail.GetComponentsInChildren<MeshRenderer>())
            {
                var bounds = piece.bounds;
                bool cliffRail = piece.name.StartsWith("背", System.StringComparison.Ordinal)
                    || (piece.name.StartsWith("侧包边", System.StringComparison.Ordinal)
                        && (bounds.center.x - f.x) * d < 0);
                if (!cliffRail || (i == 0 && bounds.min.z < f.z - 3.55f)) piece.enabled = false;
            }
        }
        // 段一生死簿供台
        PutBookShrine(p, 2);
    }

    static void PlaceEntranceShoulder(Transform parent, Vector3 center)
    {
        var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stone.name = "桥头摆件石座";
        Object.DestroyImmediate(stone.GetComponent<Collider>());
        stone.transform.SetParent(parent, false);
        stone.transform.position = center;
        stone.transform.localScale = new Vector3(1.65f, .58f, 1.8f);
        stone.GetComponent<MeshRenderer>().sharedMaterial = mat["玄武岩"];
    }

    // ---------------------------------------------------------------- 段二
    static void BuildSegment2(Transform p, Transform lights)
    {
        for (int i = 4; i <= 8; i++)
        {
            var f = Foot(i); int d = Dir(i);
            // 刀山玄铁巨刃：紧贴外侧岩壁斜插而出（|x|≈14.5，彻底避开台面与上下石阶通道）
            Put("UH07", p, f, new Vector3(-d * 4.55f, 0f, -0.80f), d > 0 ? 22f : -22f, .96f);
            Put("UH07", p, f, new Vector3(-d * 4.65f, 0f, -5.80f), d > 0 ? -18f : 18f, .86f);
            // 悬链铁火盆 + 暖红点光
            Put("UH08", p, f, new Vector3(d * 2.60f, 5.50f, -2.30f), 0f, 1f);
            WarmLight(lights, "火盆" + i, f + new Vector3(d * 2.60f, 5.05f, -2.30f), new Color(1f, .40f, .16f), 2.5f, 9.5f);
            if (i >= 5 && i <= 7)
            {
                // 段二纵向挑空裂谷高位补光：勾勒岩壁纵向尺度感
                ColdLight(lights, "裂谷高位冷光" + i, f + new Vector3(-d * 3.8f, 11.2f, -3.2f), new Color(.48f, .64f, .86f), 2.1f, 15.0f);
                WarmLight(lights, "裂谷熔岩反光" + i, f + new Vector3(d * 1.4f, 2.2f, -4.4f), new Color(1f, .32f, .10f), 1.9f, 10.5f);
            }
        }
        // 第 12 狱（i=6）：铁索悬桥 + 绞盘 + 地火裂隙（悬桥顺折返台 Z 向铺设，完全不凸入阶梯[5]）
        {
            var f = Foot(6); int d = Dir(6);
            var bridge = Put("UH14", p, f, new Vector3(0f, 0f, -2.50f), 90f, .65f);
            // 绞盘置于平台外沿，紧邻悬桥但不压桥板，彻底让开通道与阶梯[5]出口
            var crank=Put("UH13", p, f, new Vector3(-d * 2.05f, 0f, -0.50f), 0f, .78f);
            AddHitTarget(crank);
            var winch=crank.AddComponent<UnderworldWinchBridge>();
            winch.bridge=bridge.transform;
            winch.drum=crank.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name.Contains("滚筒") || t.name.Contains("卷筒"));
            FitWinchDeck(winch);
            WarmLight(lights, "绞盘火鼎光", f + new Vector3(-d * 2.05f, 2.20f, -0.50f), new Color(1f, .52f, .22f), 2.3f, 7.2f);
            // 地火裂隙贴合桥下平台，不凸入上一段石阶口
            Put("UH15", p, f, new Vector3(-d * .55f, -.52f, -2.50f), 90f, .82f, false);
            WarmLight(lights, "地火", f + new Vector3(-d * .55f, .80f, -2.50f), new Color(1f, .34f, .12f), 2.2f, 7.0f);
        }
        PutBookShrine(p, 6);
    }

    // ---------------------------------------------------------------- 段三（重设计：暗蓝冰瀑 + 垂挂冰凌帘 + 乌铜幽镜）
    static void BuildSegment3(Transform p, Transform lights)
    {
        for (int i = 9; i <= 13; i++)
        {
            var f = Foot(i); int d = Dir(i);
            // 第 7 狱以孽镜台为主景，冰瀑布景设在其余折返台。
            if (i != 11)
            {
                Put("UH09", p, f, new Vector3(-d * 4.50f, 0f, -0.85f), d > 0 ? -18f : 18f, 1.12f);
                Put("UH09", p, f, new Vector3(-d * 4.70f, 0f, -5.65f), d > 0 ? 22f : -22f, 1.02f);
            }
            // 洞顶垂挂冰凌帘（顶部锚点，不贴地）
            Put("UH16", p, f, new Vector3(0f, 8.85f, -2.20f), 0f, 1.15f, false);
            Put("UH16", p, f, new Vector3(d * 4.50f, 9.10f, -0.40f), 12f, 1.10f, false);
            // 克制冰裂冷光（凸显深蓝冰瀑与高光，告别塑料荧光感）
            ColdLight(lights, "冰瀑冷光" + i, f + new Vector3(-d * 3.60f, 4.40f, -3.20f), new Color(.52f, .78f, 1f), 2.1f, 10.5f);
        }
        // 第 7 狱（i=11）：古铜乌镜孽镜台旋转 90° 贴外侧冰壁正对走道（留出 3.6m 宽完整通路！）
        var fm = Foot(11); int dm = Dir(11);
        var mirror=Put("UH10", p, fm, new Vector3(-dm * 2.55f, 0f, -2.50f), dm > 0 ? 90f : -90f, 1f);
        var reflection=mirror.AddComponent<UnderworldKarmaMirror>();
        foreach(var renderer in mirror.GetComponentsInChildren<MeshRenderer>())
        {
            int slot=System.Array.FindIndex(renderer.sharedMaterials,m=>m && m.shader.name.Contains("Obsidian"));
            if(slot>=0){reflection.face=renderer;reflection.materialSlot=slot;break;}
        }
        var ice=Put("UH16",p,Foot(10),new Vector3(-Dir(10)*1.3f,0,-5.6f),0,.46f);
        AddHitTarget(ice);
        ice.AddComponent<UnderworldIceBarrier>();
        PlaceIllusion(p,12,1<<7);
        Put("UH16", p, fm, new Vector3(-dm * 2.20f, 5.10f, -2.50f), 90f, 0.92f, false);
        ColdLight(lights, "孽镜冷光", fm + new Vector3(-dm * 1.10f, 3.6f, -2.50f), new Color(.56f, .84f, 1f), 2.2f, 8.5f);
        // 前景暖灯：贴外侧前角，呼应定调图冷暖反差且完全不挡路
        Put("UH12", p, fm, new Vector3(-dm * 1.55f, 0f, +0.95f), 0f, 0.92f);
        WarmLight(lights, "冰渊暖灯", fm + new Vector3(-dm * 1.55f, 1.95f, +0.95f), new Color(1f, .64f, .28f), 2.0f, 6.5f);
        PutBookShrine(p, 11);
    }

    // ---------------------------------------------------------------- 无缝封闭自然雕岩洞窟壳（彻底取代平直方块洞壁与黑缝！）
    static void DressOrganicCavern(Transform root)
    {
        var old = root.Find("雕岩洞壁组");
        if (old) Object.DestroyImmediate(old.gameObject);
        var cav = new GameObject("雕岩洞壁组").transform;
        cav.SetParent(root, false);

        // 1. 实例化整段封闭自然拱岩洞壳 UH23（严格沿 y=-76+0.8*(z+174) 斜坡、|x|>=15.8m 安全净空、零碰撞）
        var shell = Put("UH23", cav, Vector3.zero, Vector3.zero, 0f, 1.0f, false, false);
        if (shell)
        {
            var b = Bounds(shell);
            log.Add($"  [UH23洞壳包围盒] min={Fmt(b.min)} max={Fmt(b.max)}");
            // 隐藏旧程序方块岩顶/侧崖/断崖封壁的视觉渲染（保留 BoxCollider 防止出界，零黑缝零方块！）
            int hiddenCubes = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                string rn = r.gameObject.name;
                if (rn.StartsWith("岩顶") || rn.StartsWith("侧崖") || rn.StartsWith("断崖封壁"))
                {
                    r.enabled = false;
                    EditorUtility.SetDirty(r);
                    hiddenCubes++;
                }
            }
            log.Add($"  [洞窟替换] 已隐藏 {hiddenCubes} 个旧方块岩壁/顶板渲染器（碰撞体全保留）");
        }
    }

    static void DressLandings(Transform root, Transform lights)
    {
        var parent = root.Find("雕岩洞壁组");
        var ridge = AssetDatabase.LoadAssetAtPath<GameObject>(KitDir + "/UH15.fbx");
        var rock = ridge.GetComponentsInChildren<MeshFilter>()
            .Where(m => m.sharedMesh && m.sharedMesh.bounds.size.y > .1f)
            .OrderByDescending(m => m.sharedMesh.vertexCount).First().sharedMesh;
        var rockMaterial = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Cave damp shale.mat");
        DressStairUndersides(root,parent,rockMaterial);
        Color[] bounce = { new Color(.57f,.68f,.82f), new Color(.83f,.57f,.42f),
                           new Color(.45f,.63f,.85f), new Color(.76f,.69f,.55f) };
        for (int i = 0; i < 18; i++)
        {
            var deck = root.Find("折返石台" + i);
            if (!deck) throw new System.InvalidOperationException("缺少折返石台" + i);
            var bounds = deck.GetComponent<Renderer>().bounds;
            for (int j = 0; j < 3; j++)
            {
                var support = new GameObject("悬台岩托" + i + "_" + j);
                support.transform.SetParent(parent, false);
                support.AddComponent<MeshFilter>().sharedMesh = rock;
                var renderer = support.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = Enumerable.Repeat(rockMaterial, rock.subMeshCount).ToArray();
                support.transform.rotation = Quaternion.Euler(0, (i*31+j*71)%180, 0);
                var size = renderer.bounds.size;
                // Scale in world axes via a parent so rotated stone silhouettes still fit each landing.
                var anchor = new GameObject("岩托基座").transform;
                anchor.SetParent(parent, false);
                support.transform.SetParent(anchor,true);
                anchor.localScale = new Vector3((bounds.size.x+.35f)/size.x, (1.65f+.15f*j)/size.y,
                                                 bounds.size.z*.43f/size.z);
                var fitted = renderer.bounds;
                anchor.position += new Vector3(bounds.center.x-fitted.center.x,
                    bounds.min.y+.55f-fitted.max.y, bounds.center.z+(j-1)*bounds.size.z*.30f-fitted.center.z);
            }
            if (i%2==0)
                ColdLight(lights,"穹顶反弹光"+i,Foot(i)+new Vector3(-Dir(i)*4.5f,7f,1f),
                    bounce[i<4?0:i<9?1:i<14?2:3],1.55f,23f);
        }
    }

    static void DressStairUndersides(Transform root, Transform parent, Material stone)
    {
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int start = vertices.Count;
            vertices.AddRange(new[]{a,b,c,d});
            indices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
        }
        foreach (var step in root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="石阶"))
        {
            var b = step.bounds;
            if(b.size.x<.1f || b.size.z<.1f) continue;
            step.enabled=false;
            var top = new[]{ new Vector3(b.min.x,b.max.y,b.min.z),new Vector3(b.min.x,b.max.y,b.max.z),
                             new Vector3(b.max.x,b.max.y,b.max.z),new Vector3(b.max.x,b.max.y,b.min.z) };
            var lip = new Vector3[4];
            var baseRing = new Vector3[4];
            for(int k=0;k<4;k++)
            {
                var v=top[k];
                float n=Mathf.PerlinNoise(17f+v.x*.39f,53f+v.z*.41f);
                lip[k]=v+Vector3.down*(.23f+.19f*n);
                baseRing[k]=new Vector3(v.x,v.y-.55f-.92f*n,
                    Mathf.Lerp(v.z,b.center.z,.30f+.34f*n));
            }
            Face(top[0],top[1],top[2],top[3]);
            Face(baseRing[3],baseRing[2],baseRing[1],baseRing[0]);
            for(int k=0;k<4;k++)
            {
                int j=(k+1)%4;
                Face(top[j],top[k],lip[k],lip[j]);
                Face(lip[j],lip[k],baseRing[k],baseRing[j]);
            }
        }
        var path=KitDir+"/折返阶岩层.asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
        mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var stairs=new GameObject("阶下天然断岩");
        stairs.transform.SetParent(parent,false);
        stairs.AddComponent<MeshFilter>().sharedMesh=mesh;
        stairs.AddComponent<MeshRenderer>().sharedMaterial=stone;
    }

    // ---------------------------------------------------------------- 段四
    static void BuildSegment4(Transform p, Transform lights)
    {
        // 鬼门关牌坊：正对玩家沿 +Z 穿行折返台16与还阳石廊东台（yaw=0，双柱跨立 4m 平台两侧，中门正对通路绝不横堵！）
        {
            var f = Foot(16);
            var gate = Put("UH11", p, f, new Vector3(0f, 0f, -2.50f), 0f, .56f);
            var gate2 = Put("UH11", p, Foot(17), new Vector3(0f, 0f, +1.50f), 0f, .56f);
            SpawnShaftAtGate(lights, gate);
            AddGateVeil(p, gate, true);
            AddGateVeil(p, gate2, true);
            // 专门打亮「鬼门关」金漆匾额与青铜镇关鼎的侧暖光
            WarmLight(lights, "鬼门匾额暖光", f + new Vector3(0f, 4.15f, -4.40f), new Color(1f, .84f, .58f), 2.6f, 8.5f);
            WarmLight(lights, "鬼门二关匾额光", Foot(17) + new Vector3(0f, 3.85f, -0.40f), new Color(1f, .86f, .62f), 2.4f, 8.5f);
        }
        for (int i = 14; i <= 17; i++)
        {
            var f = Foot(i); int d = Dir(i);
            if (i != 16)
            {
                var stele = Put("UH06", p, f, new Vector3(-d * 2.45f, 0f, -5.20f), d > 0 ? 12f : -12f, .82f);
                AttachSteleLore(stele, 18 - i);
            }
            Put("UH19", p, f, new Vector3(-d * 3.05f, 0f, -4.75f), d > 0 ? 24f : -24f, .68f);
            WarmLight(lights, "天光补" + i, f + new Vector3(0f, 7.6f, -1.9f), new Color(1f, .92f, .76f), 2.35f, 13.0f);
        }
        // 丁达尔光柱：洞顶裂隙 → 鬼门二关正后方还阳石廊
        PlaceShaft(p, lights, Foot(17), new Vector3(0f, 0.05f, +3.2f), .62f);
        PutBookShrine(p, 15);
        PlaceIllusion(p,15,1<<8);
    }

    // ---------------------------------------------------------------- 通用
    static void AttachSteleLore(GameObject stele, int hellNumber)
    {
        if (!stele) return;
        var lore = stele.GetComponent<LoreInteractable>() ?? stele.AddComponent<LoreInteractable>();
        lore.loreId = $"stele_hell_{hellNumber:D2}";
        lore.interactRadius = 2.85f;
    }
    static void PutBookShrine(Transform p, int i)
    {
        var f = Foot(i); int d = Dir(i);
        var book=Put("UH18", p, f, new Vector3(-d * 1.40f, 0f, -5.65f), d > 0 ? 20f : -20f, .92f);
        book.AddComponent<UnderworldLedgerPickup>().page=i<4?0:i<9?1:i<14?2:3;
    }

    internal static void ResolveReturnFloorOverlap(Transform root)
    {
        const string groupName = "还阳石廊 · 独立走面";
        var previous = root.Find(groupName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        var visuals = new GameObject(groupName).transform;
        visuals.SetParent(root, false);

        var cross = root.Find("还阳石廊").GetComponent<BoxCollider>().bounds;
        var finalLanding = root.Find("折返石台17").GetComponent<BoxCollider>().bounds;
        var underworld = Object.FindObjectOfType<UnderworldPreview>();
        var lampLanding = underworld.transform.Find("殿外与灯座平台").GetComponent<BoxCollider>().bounds;

        void AddLeg(string name, float joinZ, bool west)
        {
            var leg = root.Find(name);
            var source = leg.GetComponent<MeshRenderer>();
            var bounds = leg.GetComponent<BoxCollider>().bounds;
            var min = bounds.min;
            var max = bounds.max;
            source.enabled = false;
            void Surface(float x0, float x1, float z0, float z1)
            {
                if (x1 - x0 < .001f || z1 - z0 < .001f) return;
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = name + " · 石面";
                Object.DestroyImmediate(slab.GetComponent<Collider>());
                slab.transform.SetParent(visuals, false);
                slab.transform.position = new Vector3((x0 + x1) * .5f, bounds.center.y, (z0 + z1) * .5f);
                slab.transform.localScale = new Vector3(x1 - x0, bounds.size.y, z1 - z0);
                slab.GetComponent<MeshRenderer>().sharedMaterial = source.sharedMaterial;
            }

            var from = west ? min.z : joinZ;
            var to = west ? joinZ : max.z;
            Surface(min.x, max.x, from, Mathf.Min(to, cross.min.z));
            Surface(min.x, max.x, Mathf.Max(from, cross.max.z), to);
            float overlapStart = Mathf.Max(from, cross.min.z);
            float overlapEnd = Mathf.Min(to, cross.max.z);
            Surface(min.x, Mathf.Min(max.x, cross.min.x), overlapStart, overlapEnd);
            Surface(Mathf.Max(min.x, cross.max.x), max.x, overlapStart, overlapEnd);
            // The tiled landing owns the overlapping footprint. Keep just the strip outside it.
            if (west) Surface(Mathf.Max(min.x, lampLanding.max.x), max.x, joinZ, max.z);
        }

        AddLeg("还阳石廊东台", finalLanding.max.z, false);
        AddLeg("还阳石廊西台", lampLanding.min.z, true);
    }


    internal static void LightReturnCorridor(Transform root)
    {
        const string groupName = "还阳道引路灯";
        var previous = root.Find(groupName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        var lights = new GameObject(groupName).transform;
        lights.SetParent(root, false);

        var gold = new Color(1f, .70f, .40f);
        var dawn = new Color(.66f, .80f, 1f);
        WarmLight(lights, "鬼门出口", new Vector3(10f, -4.7f, -84f), gold, 2.35f, 10f);
        WarmLight(lights, "石廊向左转", new Vector3(9.45f, -4.8f, -78f), gold, 3.4f, 11f);
        WarmLight(lights, "横廊东段", new Vector3(4.7f, -5.25f, -78f), gold, 2.45f, 9f);
        WarmLight(lights, "横廊西段", new Vector3(-1.7f, -5.4f, -78f), gold, 2.45f, 9f);
        WarmLight(lights, "石廊向前转", new Vector3(-7.25f, -4.8f, -78f), gold, 3.25f, 11f);
        WarmLight(lights, "回魂石道", new Vector3(-7.25f, -5.45f, -70.8f), gold, 2.65f, 10f);
        WarmLight(lights, "还阳阶口", new Vector3(-7.25f, -5.15f, -62.7f), gold, 2.65f, 10f);
        ColdLight(lights, "上层折返阶东", new Vector3(1.6f, -1.9f, -58.0f), dawn, 2.05f, 11f);
        ColdLight(lights, "上层折返阶西", new Vector3(-5.8f, .55f, -54.5f), dawn, 2.2f, 11f);
        ColdLight(lights, "人间洞口天光", new Vector3(-7.8f, 2.6f, -46.6f), dawn, 2.6f, 13f);
    }

    internal static void FitWinchDeck(UnderworldWinchBridge winch)
    {
        var bridge = winch.bridge;
        var walk = bridge.Find("桥面");
        if (!walk)
        {
            walk = new GameObject("桥面").transform;
            walk.SetParent(bridge, true);
        }
        var parts = bridge.GetComponentsInChildren<MeshRenderer>();
        var boards = parts.Where(r => r.name.StartsWith("桥面板_")).ToArray();
        var bounds = boards[0].bounds;
        foreach (var board in boards) bounds.Encapsulate(board.bounds);

        // The board bounds are in world axes. Keep the collision box in those axes after the FBX yaw and scale.
        const float thickness = .06f;
        walk.rotation = Quaternion.identity;
        walk.position = new Vector3(bounds.center.x, bounds.max.y - thickness * .5f, bounds.center.z);
        var box = walk.GetComponent<BoxCollider>() ?? walk.gameObject.AddComponent<BoxCollider>();
        var scale = walk.lossyScale;
        box.size = new Vector3(bounds.size.x / Mathf.Abs(scale.x),
            thickness / Mathf.Abs(scale.y), bounds.size.z / Mathf.Abs(scale.z));
        winch.deck = box;
        winch.deckPieces = parts.Where(r => r.name.StartsWith("桥面板_")
            || r.name.StartsWith("桥底纵梁_") || r.name.StartsWith("桥沿铁护条_")).Select(r => r.transform).ToArray();
        winch.suspensionLinks = parts.Where(r => r.name.StartsWith("主悬索_")
            || r.name.StartsWith("斜拉链")).Select(r => r.transform).ToArray();
    }

    internal static void SeatOtherFixtures(Transform root)
    {
        const string groupName = "碑座与吊挂支撑";
        var previous = root.Find(groupName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        var support = new GameObject(groupName).transform;
        support.SetParent(root, false);
        var stone = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Cave damp shale.mat");
        var decks = Enumerable.Range(0, 18).Select(i => root.Find("折返石台" + i).GetComponent<BoxCollider>().bounds).ToArray();

        var shell = root.Find("雕岩洞壁组").GetChild(0);
        var surfaces = shell.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh).Select(f =>
        {
            var c = f.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = f.sharedMesh;
            return c;
        }).ToArray();
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        Physics.SyncTransforms();
        try
        {
            foreach (var group in SegNames.Select(root.Find))
            foreach (Transform fixture in group)
            {
                var renderers = fixture.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                if (renderers.Length == 0) continue;
                string name = fixture.name;
                if (name.StartsWith("UH19_"))
                {
                    // Sink the visible rock into the platform edge. The vines hang down the rock face.
                    var edge = renderers.First(r => r.name == "苔藓岩缘").bounds;
                    int i = Enumerable.Range(14, 4).OrderBy(j => Mathf.Abs(Foot(j).z - 3.75f - fixture.position.z)).First();
                    var position = fixture.position;
                    position.y += decks[i].max.y - edge.min.y;
                    position.z += Foot(i).z - 2.75f - edge.center.z;
                    fixture.position = position;
                    var footing = renderers.First(r => r.name == "苔藓岩缘").bounds;
                    AddFoundation(support, name + " · 接地岩座", stone, footing, decks);
                }
                else if (name.StartsWith("UH06_") || name.StartsWith("UH12_") || name.StartsWith("UH18_")
                    || fixture.GetComponent<UnderworldIllusionWall>())
                {
                    var model = Bounds(fixture.gameObject);
                    var bases = renderers.Where(r => r.bounds.min.y < model.min.y + .12f).ToArray();
                    var footing = bases[0].bounds;
                    foreach (var item in bases) footing.Encapsulate(item.bounds);
                    // The i=12 alcove already stands on its walkable ice side platform.
                    if (fixture.GetComponent<UnderworldIllusionWall>() && footing.center.y < -24f) continue;
                    AddFoundation(support, name + " · 补齐底座", stone, footing, decks);
                }
                else if (name.StartsWith("UH17_") || name.StartsWith("UH05_") || name.StartsWith("UH08_")
                    || (name.StartsWith("UH16_") && !fixture.GetComponent<UnderworldIceBarrier>()))
                {
                    var anchor = renderers.OrderByDescending(r => r.bounds.max.y).First();
                    var top = anchor.bounds.center;
                    top.y = anchor.bounds.max.y;
                    var ray = new Ray(top + Vector3.down * 1.2f, Vector3.up);
                    float roof = float.PositiveInfinity;
                    foreach (var surface in surfaces)
                        if (surface.Raycast(ray, out var hit, 28f)) roof = Mathf.Min(roof, hit.point.y);

                    if (float.IsInfinity(roof) || roof <= top.y + .13f) continue;
                    if (name.StartsWith("UH16_") || name.StartsWith("UH05_"))
                    {
                        fixture.position += Vector3.up * (roof - top.y + .12f);
                    }
                    else
                    {
                        var material = anchor.sharedMaterial;
                        var hanger = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        hanger.name = name + " · 吊杆";
                        Object.DestroyImmediate(hanger.GetComponent<Collider>());
                        hanger.transform.SetParent(support, false);
                        hanger.transform.position = new Vector3(top.x, (top.y + roof) * .5f, top.z);
                        hanger.transform.localScale = new Vector3(.07f, (roof - top.y) * .5f + .15f, .07f);
                        hanger.GetComponent<Renderer>().sharedMaterial = material;
                    }
                    Debug.Log($"[FixtureSeat] {name} attached to cave ceiling, previous gap {roof - top.y:F2} m");
                }
            }
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
            foreach (var surface in surfaces) Object.DestroyImmediate(surface);
        }
    }


    internal static void ConnectIceLandings(Transform root)
    {
        const string groupName = "寒冰镜渊 · 连通石台";
        var previous = root.Find(groupName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        var platforms = new GameObject(groupName).transform;
        platforms.SetParent(root, false);
        var segment = root.Find(SegNames[2]);
        var shale = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Cave damp shale.mat");
        var windows = new List<Bounds>();
        var stone = AssetDatabase.LoadAssetAtPath<GameObject>(KitDir + "/UH15.fbx")
            .GetComponentsInChildren<MeshFilter>()
            .Where(f => f.sharedMesh && f.sharedMesh.bounds.size.y > .1f)
            .OrderByDescending(f => f.sharedMesh.vertexCount).First().sharedMesh;

        for (int i = 9; i <= 13; i++)
        {
            Vector3 foot = Foot(i);
            int side = -Dir(i);
            var deck = root.Find("折返石台" + i);
            var deckBounds = deck.GetComponent<BoxCollider>().bounds;
            var deckTop = deckBounds.max.y;
            float mainEdge = side > 0 ? deckBounds.max.x : -deckBounds.min.x;
            var surface = deck.GetComponent<Renderer>().sharedMaterial;
            var platform = new GameObject("冰瀑侧台" + i).transform;
            platform.SetParent(platforms, false);
            float turnZ = foot.z - 2.5f;
            float nearZ = foot.z - 6.85f;
            float farZ = foot.z + 1.35f;
            const float outerEdge = 19.1f;

            // Make room only where the new walking surface crosses the old invisible cave boundary.
            void AddDeck(string name, float inner, float outer, float minZ, float maxZ)
            {
                var center = new Vector3(side * (inner + outer) * .5f, deckTop - .29f, (minZ + maxZ) * .5f);
                var size = new Vector3(outer - inner, .58f, maxZ - minZ);
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = name;
                slab.transform.SetParent(platform, false);
                slab.transform.position = center;
                slab.transform.localScale = size;
                slab.GetComponent<Renderer>().sharedMaterial = surface;
                windows.Add(new Bounds(center + Vector3.up * 1.94f, new Vector3(size.x + .1f, 3.5f, size.z + .1f)));
            }

            if (i == 10)
            {
                AddDeck("侧台入口", mainEdge, 14.48f, foot.z - 2.17f, foot.z - .43f);
                AddDeck("冰瀑石面", 14.48f, outerEdge, nearZ, farZ);
            }
            else
            {
                AddDeck("冰瀑石面", mainEdge, outerEdge, nearZ, farZ);
            }

            // Low stone parapets mark the exposed ends, with the connection to the main road open.
            void AddParapet(string name, float inner, float outer, float edgeZ)
            {
                var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                curb.name = name;
                curb.transform.SetParent(platform, false);
                curb.transform.position = new Vector3(side * (inner + outer) * .5f, deckTop + .28f, edgeZ);
                curb.transform.localScale = new Vector3(outer - inner, .58f, .30f);
                curb.GetComponent<Renderer>().sharedMaterial = shale;
            }

            float parapetStart = i == 10 ? 14.48f : mainEdge;
            AddParapet("前沿石栏", parapetStart, outerEdge, nearZ + .15f);
            AddParapet("后沿石栏", parapetStart, outerEdge, farZ - .15f);

            var rockCenter = new Vector3(side * 15.6f, deckTop - 1.02f, turnZ);
            AddRockSupport(platform, "台底层岩", stone, shale, rockCenter, new Vector3(7.25f, 1.9f, 7.8f));

            // The wall-mounted formations now have their full visible footing over the joined stone surface.
            foreach (Transform fixture in segment)
            {
                if (!fixture.name.StartsWith("UH09_") || Mathf.Abs(fixture.position.y - foot.y) > .2f) continue;
                var foundation = fixture.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "玄冰岩基").bounds;
                float baseX = side * foundation.center.x;
                float fitted = Mathf.Clamp(baseX, 16.65f, outerEdge - foundation.extents.x + .12f);
                fixture.position += Vector3.right * (side * (fitted - baseX));
            }
        }

        BuildMainIceGate(root);

        var alcove = segment.GetComponentInChildren<UnderworldIllusionWall>();
        alcove.transform.position = new Vector3(-15.75f, alcove.transform.position.y, alcove.transform.position.z);

        var oldSupports = root.Find("侧壁岩座与机关托台");
        foreach (var rock in oldSupports.Cast<Transform>().Where(t => t.name.StartsWith("UH09_") || t.name.StartsWith("UH10_")).ToArray())
            Object.DestroyImmediate(rock.gameObject);

        CutIcePlatformAccess(root, platforms, windows);
    }

    internal static void BuildMainIceGate(Transform root)
    {
        var segment = root.Find(SegNames[2]);
        var ice = segment.GetComponentInChildren<UnderworldIceBarrier>();
        if (ice.visuals) return;

        var gate = ice.transform;
        var gateFoot = Foot(10);
        var chunks = segment.Cast<Transform>().Where(t => t.name.StartsWith("UH09_")
            && Mathf.Abs(t.position.y - gateFoot.y) < .2f).OrderBy(t => t.position.z).ToArray();
        if (chunks.Length != 2)
            throw new System.InvalidOperationException("The main ice gate needs the two standing ice formations from landing 10.");

        foreach (var label in new[] { "薄冰连续冰面", "薄冰冷光" })
        {
            var old = gate.Find(label);
            if (old) Object.DestroyImmediate(old.gameObject);
        }
        foreach (var renderer in gate.GetComponentsInChildren<Renderer>()) renderer.enabled = false;

        const float gateHeight = 4.65f;
        var deck = root.Find("折返石台10").GetComponent<BoxCollider>().bounds;
        gate.SetPositionAndRotation(new Vector3(deck.center.x, deck.max.y + gateHeight * .5f, gateFoot.z - 2.7f),
            Quaternion.identity);
        gate.localScale = Vector3.one;
        var box = gate.GetComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(deck.size.x + .18f, gateHeight, .72f);

        var visuals = new GameObject("两座立冰").transform;
        visuals.SetParent(gate, false);
        ice.visuals = visuals;
        for (int i = 0; i < chunks.Length; i++)
        {
            var pedestal = new GameObject(i == 0 ? "左冰块" : "右冰块").transform;
            pedestal.SetParent(visuals, false);
            var chunk = chunks[i];
            chunk.SetParent(pedestal, true);
            var original = Bounds(chunk.gameObject);
            float height = i == 0 ? 4.8f : 4.65f;
            pedestal.localScale = new Vector3(2.25f / original.size.x, height / original.size.y, 1.0f / original.size.z);
            var fitted = Bounds(chunk.gameObject);
            var center = new Vector3(deck.center.x + (i == 0 ? -1.02f : 1.02f), deck.max.y + height * .5f,
                gate.position.z + (i == 0 ? -.09f : .09f));
            pedestal.position += center - fitted.center;
        }
        ColdLight(gate, "薄冰冷光", gate.position + new Vector3(-.3f, -.2f, -2f),
            new Color(.34f, .67f, 1f), 2.2f, 5f);
    }


    static void CutIcePlatformAccess(Transform root, Transform platforms, List<Bounds> windows)
    {
        // Keep the wall collision above, below and alongside each opening, across all other floors.
        var wallParts = new GameObject("侧崖碰撞 · 保留区").transform;
        wallParts.SetParent(platforms, false);
        foreach (Transform wall in root)
        {
            if (wall.name != "侧崖" || !wall.TryGetComponent<BoxCollider>(out var original)) continue;
            var size = Vector3.Scale(original.size, wall.lossyScale);
            var volume = new Bounds(wall.TransformPoint(original.center), size);
            if (!windows.Any(w => w.Intersects(volume))) continue;
            original.enabled = false;
            var remaining = new List<Bounds> { volume };
            foreach (var window in windows)
            {
                if (!window.Intersects(volume)) continue;
                var next = new List<Bounds>();
                foreach (var part in remaining)
                {
                    if (!part.Intersects(window))
                    {
                        next.Add(part);
                        continue;
                    }
                    var min = part.min;
                    var max = part.max;
                    float y0 = Mathf.Max(min.y, window.min.y);
                    float y1 = Mathf.Min(max.y, window.max.y);
                    AddWallBox(next, min, new Vector3(max.x, y0, max.z));
                    AddWallBox(next, new Vector3(min.x, y1, min.z), max);
                    AddWallBox(next, new Vector3(min.x, y0, min.z), new Vector3(max.x, y1, Mathf.Max(min.z, window.min.z)));
                    AddWallBox(next, new Vector3(min.x, y0, Mathf.Min(max.z, window.max.z)), new Vector3(max.x, y1, max.z));
                }
                remaining = next;
            }

            foreach (var part in remaining)
            {
                var wallPart = new GameObject("侧崖");
                wallPart.transform.SetParent(wallParts, false);
                wallPart.transform.position = part.center;
                wallPart.AddComponent<BoxCollider>().size = part.size;
            }
        }
    }

    static void AddWallBox(List<Bounds> parts, Vector3 min, Vector3 max)
    {
        var size = max - min;
        if (size.x > .01f && size.y > .01f && size.z > .01f)
            parts.Add(new Bounds((min + max) * .5f, size));
    }


    internal static void AnchorSideFixtures(Transform root)
    {
        const string groupName = "侧壁岩座与机关托台";
        var previous = root.Find(groupName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        var supports = new GameObject(groupName).transform;
        supports.SetParent(root, false);

        var shale = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Cave damp shale.mat");
        var ridge = AssetDatabase.LoadAssetAtPath<GameObject>(KitDir + "/UH15.fbx");
        var rock = ridge.GetComponentsInChildren<MeshFilter>()
            .Where(m => m.sharedMesh && m.sharedMesh.bounds.size.y > .1f)
            .OrderByDescending(m => m.sharedMesh.vertexCount).First().sharedMesh;

        var decks = root.GetComponentsInChildren<BoxCollider>()
            .Where(c => c.name.StartsWith("折返石台") || c.name == "还阳石廊东台")
            .Select(c => c.bounds).ToArray();
        var shell = root.Find("雕岩洞壁组").GetChild(0);
        var wallSurfaces = shell.GetComponentsInChildren<MeshFilter>()
            .Where(f => f.sharedMesh).Select(f =>
            {
                var collider = f.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = f.sharedMesh;
                return collider;
            }).ToArray();
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        Physics.SyncTransforms();
        try
        {
            foreach (var group in SegNames.Select(root.Find))
                foreach (Transform fixture in group)
                    AnchorFixture(fixture, supports, rock, shale, decks, wallSurfaces);
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
            foreach (var collider in wallSurfaces) Object.DestroyImmediate(collider);
        }
    }

    static void AnchorFixture(Transform fixture, Transform supports, Mesh rock, Material shale,
        Bounds[] decks, MeshCollider[] wallSurfaces)
    {
        var pieces = fixture.GetComponentsInChildren<MeshRenderer>();
        var ice = fixture.name.StartsWith("UH09_");
        var blade = fixture.name.StartsWith("UH07_");
        if (ice || blade)
        {
            var baseRenderer = pieces.First(r => r.name == (ice ? "玄冰岩基" : "火山玄岩主座"));
            var foundation = baseRenderer.bounds;
            // Carry the visible foundation into the thick outer rock, keeping the landing edge clear.
            var side = Mathf.Sign(foundation.center.x);
            var origin = new Vector3(side * 6f, foundation.min.y + .46f, foundation.center.z);
            var ray = new Ray(origin, Vector3.right * side);
            float wallX = side * 21f;
            foreach (var collider in wallSurfaces)
                if (collider.Raycast(ray, out var hit, 17f) && Mathf.Abs(hit.point.x) < Mathf.Abs(wallX))
                    wallX = hit.point.x;

            // Set the stone base into the cliff and back it with rock below the visible contact.
            float shift = wallX - side * .64f - foundation.center.x;
            fixture.position += Vector3.right * shift;
            foundation.center += Vector3.right * shift;
            var outer = wallX + side * 1.2f;
            var inner = foundation.center.x - side * foundation.extents.x * .58f;
            var center = new Vector3((inner + outer) * .5f, foundation.min.y - .28f, foundation.center.z);
            var size = new Vector3(Mathf.Abs(outer - inner), 1.28f, foundation.size.z * .94f);
            var supportMesh = ice ? baseRenderer.GetComponent<MeshFilter>().sharedMesh : rock;
            AddRockSupport(supports, fixture.name + " · 崖壁岩托", supportMesh, shale, center, size);
            return;
        }

        if (fixture.GetComponent<UnderworldWinchBridge>() || fixture.GetComponent<UnderworldKarmaMirror>())
        {
            var low = Bounds(fixture.gameObject).min.y;
            var basePieces = pieces.Where(r => r.bounds.min.y < low + .10f).ToArray();
            var foundation = basePieces[0].bounds;
            foreach (var piece in basePieces) foundation.Encapsulate(piece.bounds);
            AddFoundation(supports, fixture.name + " · 石台", shale, foundation, decks);
        }
        else if (fixture.name.StartsWith("UH11_"))
        {
            foreach (var foot in pieces.Where(r => r.name.StartsWith("坊柱基下_")))
                AddFoundation(supports, fixture.name + " · " + foot.name, shale, foot.bounds, decks);
        }
    }

    static void AddRockSupport(Transform parent, string name, Mesh mesh, Material material, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = Enumerable.Repeat(material, mesh.subMeshCount).ToArray();
        var bounds = renderer.bounds;
        go.transform.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
        go.transform.position = center - go.transform.TransformVector(mesh.bounds.center);
    }

    static void AddFoundation(Transform parent, string name, Material material, Bounds baseBounds, Bounds[] decks)
    {
        // A low slab seats the feet at platform level and laps over the existing ledge.
        var foot = new Vector3(baseBounds.center.x, baseBounds.min.y, baseBounds.center.z);
        var deck = decks.OrderBy(b => (b.ClosestPoint(foot) - foot).sqrMagnitude).First();
        if (Mathf.Abs(baseBounds.min.y - deck.max.y) > .12f) return;
        if (baseBounds.min.x >= deck.min.x - .04f && baseBounds.max.x <= deck.max.x + .04f
            && baseBounds.min.z >= deck.min.z - .04f && baseBounds.max.z <= deck.max.z + .04f) return;

        var overlap = new Vector3(Mathf.Clamp(foot.x, deck.min.x + .35f, deck.max.x - .35f), foot.y,
            Mathf.Clamp(foot.z, deck.min.z + .35f, deck.max.z - .35f));
        float minX = Mathf.Min(baseBounds.min.x - .08f, overlap.x);
        float maxX = Mathf.Max(baseBounds.max.x + .08f, overlap.x);
        float minZ = Mathf.Min(baseBounds.min.z - .08f, overlap.z);
        float maxZ = Mathf.Max(baseBounds.max.z + .08f, overlap.z);
        var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = name;
        Object.DestroyImmediate(slab.GetComponent<Collider>());
        slab.transform.SetParent(parent, false);
        slab.transform.position = new Vector3((minX + maxX) * .5f, baseBounds.min.y - .24f, (minZ + maxZ) * .5f);
        slab.transform.localScale = new Vector3(maxX - minX, .52f, maxZ - minZ);
        slab.GetComponent<MeshRenderer>().sharedMaterial = material;
    }


    static void AddHitTarget(GameObject target)
    {
        // Fit in local space because imported FBX roots may carry an axis correction.
        var local = new Bounds();
        bool first=true;
        foreach(var filter in target.GetComponentsInChildren<MeshFilter>())
        {
            var b=filter.sharedMesh.bounds;
            for(int i=0;i<8;i++){
                var corner=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                var v=target.transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                if(first){local=new Bounds(v,Vector3.zero);first=false;}else local.Encapsulate(v);
            }
        }
        var hit=target.AddComponent<BoxCollider>();
        hit.center=local.center;hit.size=local.size;
        target.AddComponent<Damageable>();
    }

    static void PlaceIllusion(Transform segment,int i,int flag)
    {
        var foot=Foot(i);
        var off=new Vector3(-Dir(i)*1.15f,0,-5.4f);
        var anchor=new GameObject("虚妄石龛").transform;
        anchor.SetParent(segment,false);
        anchor.position=foot+off;
        var wall=anchor.gameObject.AddComponent<UnderworldIllusionWall>();
        wall.rewardFlag=flag;
        wall.stone=Put("UH15",segment,foot,off,15,.43f);
        wall.stone.transform.SetParent(anchor,true);
        foreach(var surface in wall.stone.GetComponentsInChildren<MeshRenderer>())
            surface.sharedMaterials=Enumerable.Repeat(mat["玄武岩"],surface.sharedMaterials.Length).ToArray();
        var spark=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        spark.name="隐匿灵蕴";
        Object.DestroyImmediate(spark.GetComponent<Collider>());
        spark.transform.SetParent(anchor,false);
        spark.transform.localPosition=Vector3.up*.7f;
        spark.transform.localScale=Vector3.one*.26f;
        spark.GetComponent<Renderer>().sharedMaterial=mat["暖黄灯纸"];
        spark.SetActive(false);
        wall.essence=spark;
    }

    static void SpawnShaftAtGate(Transform lights, GameObject gate)
    {
        if (!gate) return;
        var b = Bounds(gate);
        var l = new GameObject("天光聚光").AddComponent<Light>();
        l.transform.SetParent(lights, false);
        l.transform.position = new Vector3(b.center.x, b.max.y + 1.2f, b.center.z);
        l.type = LightType.Spot;
        l.spotAngle = 42f; l.range = 22f; l.intensity = 2.6f;
        l.color = new Color(1f, .93f, .76f);
        l.shadows = LightShadows.None;
        l.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
    }

    static void AddGateVeil(Transform parent, GameObject gate, bool facingZ)
    {
        var bounds = Bounds(gate);
        foreach(var glyph in gate.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.Contains("金雕匾")))
        {
            glyph.sharedMaterial=mat["匾额鎏金"];
            var face = glyph.bounds;
            var inscription=GameObject.CreatePrimitive(PrimitiveType.Quad);
            inscription.name="鬼门关匾书";
            Object.DestroyImmediate(inscription.GetComponent<Collider>());
            inscription.transform.SetParent(parent,false);
            if (facingZ)
            {
                int side = face.center.z < bounds.center.z ? -1 : 1;
                inscription.transform.position = face.center + Vector3.forward * side * (face.extents.z + .0025f);
                inscription.transform.rotation = Quaternion.Euler(0, side < 0 ? 0 : 180, 0);
                inscription.transform.localScale = new Vector3(face.size.x * .87f, face.size.y * .82f, 1);
            }
            else
            {
                int side=face.center.x<bounds.center.x?-1:1;
                inscription.transform.position=face.center+Vector3.right*side*(face.extents.x+.0025f);
                inscription.transform.rotation=Quaternion.Euler(0,-side*90,0);
                inscription.transform.localScale=new Vector3(face.size.z*.87f,face.size.y*.82f,1);
            }
            inscription.GetComponent<MeshRenderer>().sharedMaterial=mat["匾书"];
        }
        var veil = GameObject.CreatePrimitive(PrimitiveType.Quad);
        veil.name = "门后淡金雾";
        Object.DestroyImmediate(veil.GetComponent<Collider>());
        veil.transform.SetParent(parent,false);
        if (facingZ)
        {
            veil.transform.position = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * .34f, bounds.center.z + .65f);
            veil.transform.rotation = Quaternion.identity;
            veil.transform.localScale = new Vector3(bounds.size.x * .47f, bounds.size.y * .64f, 1);
        }
        else
        {
            veil.transform.position = new Vector3(bounds.center.x + .8f, bounds.min.y + bounds.size.y * .34f, bounds.center.z);
            veil.transform.rotation = Quaternion.Euler(0, 90, 0);
            veil.transform.localScale = new Vector3(bounds.size.z * .47f, bounds.size.y * .64f, 1);
        }
        var renderer = veil.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = mat["门后淡金雾"];
    }

    static void PlaceShaft(Transform p, Transform lights, Vector3 foot, Vector3 off, float scale)
    {
        var go = Put("UH20", p, foot, off, 0f, scale, true, false);
        if (!go) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    static GameObject Put(string code, Transform parent, Vector3 foot, Vector3 off,
                          float yaw, float scale, bool alignBottom = true, bool keepCollider = false)
    {
        var path = KitDir + "/" + code + ".fbx";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) { log.Add("  [缺失] " + path); return null; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = code + "_" + parent.name.Substring(0, 2) + "_" + log.Count;
        go.transform.localPosition = foot + off;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
        go.transform.localScale = Vector3.one * scale;

        // 按世界包围盒对齐到底面
        if (alignBottom)
        {
            var b = Bounds(go);
            var delta = new Vector3(0f, (foot + off).y - b.min.y, 0f);
            go.transform.position += delta;
        }

        RemapMaterials(go);
        if (!keepCollider)
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c, true);

        log.Add($"  {code} @ {parent.name}  pos={Fmt(go.transform.position)} yaw={yaw} s={scale}");
        return go;
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void RemapMaterials(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i]) continue;
                var key = mats[i].name.Replace(" (Instance)", "").Trim();
                if (mat.TryGetValue(key, out var target) && target) mats[i] = target;
                else log.Add("    [未映射材质] " + key);
            }
            r.sharedMaterials = mats;
        }
    }

    static void WarmLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.position = pos;
        l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
        l.shadows = LightShadows.None;
    }

    static void ColdLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
    {
        WarmLight(parent, name, pos, c, intensity, range);
    }

    static string Fmt(Vector3 v) => $"({v.x:F2},{v.y:F2},{v.z:F2})";

    // ---------------------------------------------------------------- 材质
    static void EnsureMaterials()
    {
        mat.Clear();
        var carved = Shader.Find("YiXiYou/Carved Hall Surface");
        var std = Shader.Find("Standard");

        // 已有：直接复用 WheelHallSurfaces 下的同名材质
        foreach (var n in new[] { "旧青石雕面", "氧化青铜", "玄武岩", "烟熏榆木", "磨边铜", "旧朱漆" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/" + n + ".mat");
            if (m) mat[n] = m;
            else log.Add("[材质缺失]" + n);
        }

        // 新建：常规石/瓦/铁/苔
        mat["铜绿"] = MakeCarved(carved, "铜绿", new Color(.145f, .315f, .265f), 0f, .30f, .34f, 2.5f);
        mat["青黑瓦"] = MakeCarved(carved, "青黑瓦", new Color(.068f, .076f, .084f), 0f, .06f, .40f, 3.2f);
        mat["玄铁"] = MakeCarved(carved, "玄铁", new Color(.088f, .094f, .101f), 0f, .78f, .46f, 5.0f);
        mat["石苔"] = MakeCarved(carved, "石苔", new Color(.148f, .180f, .112f), 0f, 0f, .16f, 6.0f);

        foreach (var entry in new[] { ("暖黄灯纸", "Lantern Paper"), ("残卷古纸", "残卷古纸") })
        {
            var path = SurfDir + "/" + entry.Item2 + ".mat";
            mat[entry.Item1] = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat[entry.Item1]) throw new FileNotFoundException(path);
        }

        // 熔岩火缝：克制暗红自发光
        var lava = MakeStd(std, "熔岩火缝", new Color(.16f, .045f, .028f), 0f, .32f);
        lava.EnableKeyword("_EMISSION");
        lava.SetColor("_EmissionColor", new Color(.85f, .22f, .045f) * 0.85f);
        mat["熔岩火缝"] = lava;

        // 玄冰晶簇：冷蓝高光 + 极弱自发光
        var ice = MakeStd(std, "玄冰晶簇", new Color(.60f, .79f, .93f), .12f, .90f);
        ice.EnableKeyword("_EMISSION");
        ice.SetColor("_EmissionColor", new Color(.24f, .46f, .60f) * 0.22f);
        mat["玄冰晶簇"] = ice;

        // 孽镜铜面：暗青高金属低粗糙
        mat["孽镜铜面"] = MakeStd(std, "孽镜铜面", new Color(.145f, .275f, .295f), 1f, .93f);

        // 天光光柱
        var shaftShader = Shader.Find("YiXiYou/Heaven Shaft");
        var shaftPath = SurfDir + "/天光光柱.mat";
        var shaft = AssetDatabase.LoadAssetAtPath<Material>(shaftPath);
        if (!shaft && shaftShader) { shaft = new Material(shaftShader); AssetDatabase.CreateAsset(shaft, shaftPath); }
        var gilding=MakeStd(std,"匾额鎏金",new Color(.90f,.66f,.27f),.52f,.54f);
        gilding.DisableKeyword("_EMISSION");
        gilding.SetColor("_EmissionColor",Color.black);
        mat["匾额鎏金"]=gilding;
        var lettering=MakeStd(std,"匾书字金",new Color(.76f,.73f,.69f),.30f,.30f);
        lettering.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(KitDir+"/鬼门关匾书.png");
        lettering.SetFloat("_Mode",1);lettering.SetFloat("_Cutoff",.32f);
        lettering.EnableKeyword("_ALPHATEST_ON");
        lettering.SetOverrideTag("RenderType","TransparentCutout");
        lettering.renderQueue=(int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        lettering.DisableKeyword("_EMISSION");
        lettering.SetColor("_EmissionColor",Color.black);
        mat["匾书"]=lettering;
        var veilPath = SurfDir + "/门后淡金雾.mat";
        var veil = AssetDatabase.LoadAssetAtPath<Material>(veilPath);
        if (!veil) { veil = new Material(shaftShader); AssetDatabase.CreateAsset(veil,veilPath); }
        veil.SetFloat("_Veil",1f);
        veil.SetColor("_Color",new Color(.98f,.84f,.62f,.18f));
        EditorUtility.SetDirty(veil);
        mat["门后淡金雾"] = veil;
        var hallMistPath=SurfDir+"/内殿薄雾.mat";
        var hallMist=AssetDatabase.LoadAssetAtPath<Material>(hallMistPath);
        if(!hallMist){hallMist=new Material(shaftShader);AssetDatabase.CreateAsset(hallMist,hallMistPath);}
        hallMist.SetFloat("_Veil",1f);
        hallMist.SetColor("_Color",new Color(.78f,.65f,.44f,.035f));
        EditorUtility.SetDirty(hallMist);
        mat["内殿薄雾"]=hallMist;
        if (shaft) mat["天光光柱"] = shaft;
        else log.Add("[Shader缺失]YiXiYou/Heaven Shaft");

        // 自动保持写实 PBR 材质同步，防止重跑 Rebuild 时退回旧 Shader
        UpgradeUnderworldRealism.UpgradeMaterialsOnly();
    }

    static Material MakeCarved(Shader sh, string name, Color c, float wood, float metal, float gloss, float grain)
    {
        var path = SurfDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else m.shader = sh;
        m.SetColor("_Color", c);
        m.SetFloat("_Wood", wood);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Grain", grain);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MakeStd(Shader sh, string name, Color c, float metal, float gloss)
    {
        var path = SurfDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else m.shader = sh;
        m.color = c;
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Glossiness", gloss);
        EditorUtility.SetDirty(m);
        return m;
    }
}
