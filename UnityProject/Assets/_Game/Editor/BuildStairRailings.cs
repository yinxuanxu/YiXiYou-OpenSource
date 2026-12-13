using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 为十八层地狱 17 段折返石阶构建分段差异化护栏与悬垂铁链（兼顾防误坠与视觉纵深）。
/// - 段一（幽冥灯阶 i=0..3）：青石望柱 + 悬垂乌铁链
/// - 段二（熔火断崖 i=4..8）：玄铁尖桩 + 双道垂挂粗铁锁链
/// - 段三（寒冰镜渊 i=9..13）：覆霜断石桩 + 零星冰封残链（保留自然残缺口，底层防坠碰撞仍连续）
/// - 段四（破暗天光道 i=14..16）：古朴青石方柱 + 顺坡青石扶手梁
/// </summary>
public static class BuildStairRailings
{
    const string RootName = "十八狱 · 深层回廊";
    const string GroupName = "石阶护栏与铁链组";
    const string SurfDir = "Assets/_Game/Models/Realms/WheelHallSurfaces";
    const string OutMeshDir = "Assets/_Game/Models/Realms/UnderworldKit/StairRailings";

    sealed class MeshBuilder
    {
        public readonly List<Vector3> verts = new List<Vector3>(8192);
        public readonly List<int> tris = new List<int>(16384);
        public readonly List<Vector2> uvs = new List<Vector2>(8192);

        public void AddBox(Vector3 center, Vector3 size, Quaternion rot)
        {
            Vector3 h = size * 0.5f;
            Vector3[] c =
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3( h.x, -h.y, -h.z),
                new Vector3( h.x,  h.y, -h.z), new Vector3(-h.x,  h.y, -h.z),
                new Vector3(-h.x, -h.y,  h.z), new Vector3( h.x, -h.y,  h.z),
                new Vector3( h.x,  h.y,  h.z), new Vector3(-h.x,  h.y,  h.z),
            };
            for (int i = 0; i < 8; i++) c[i] = center + rot * c[i];

            AddQuad(c[0], c[3], c[2], c[1]); // -Z
            AddQuad(c[5], c[6], c[7], c[4]); // +Z
            AddQuad(c[4], c[7], c[3], c[0]); // -X
            AddQuad(c[1], c[2], c[6], c[5]); // +X
            AddQuad(c[3], c[7], c[6], c[2]); // +Y
            AddQuad(c[4], c[0], c[1], c[5]); // -Y
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            float w = Vector3.Distance(a, d);
            float h = Vector3.Distance(a, b);
            uvs.Add(new Vector2(0, 0));
            uvs.Add(new Vector2(0, h));
            uvs.Add(new Vector2(w, h));
            uvs.Add(new Vector2(w, 0));
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
        }

        public void AddBeam(Vector3 p0, Vector3 p1, float width, float height)
        {
            Vector3 dir = p1 - p0;
            float len = dir.magnitude;
            if (len < 0.01f) return;
            Vector3 mid = (p0 + p1) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            AddBox(mid, new Vector3(width, height, len), rot);
        }

        /// <summary>沿两点添加真实抛物线悬垂铁链（多段方截面链节）。</summary>
        public void AddChain(Vector3 p0, Vector3 p1, float sag, float thickness, int segments = 7)
        {
            Vector3 prev = p0;
            for (int k = 1; k <= segments; k++)
            {
                float t = (float)k / segments;
                Vector3 pt = Vector3.Lerp(p0, p1, t);
                pt.y -= 4f * sag * t * (1f - t);
                AddBeam(prev, pt, thickness, thickness);
                prev = pt;
            }
        }

        public Mesh SaveMesh(string assetPath, string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                AssetDatabase.CreateAsset(mesh, assetPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    [MenuItem("Tools/Build Eighteen Hells Stair Railings")]
    public static void Run()
    {
        var rootGO = GameObject.Find(RootName);
        if (!rootGO)
        {
            Debug.LogError("找不到根节点: " + RootName);
            return;
        }
        BuildForRoot(rootGO.transform);
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[BuildStairRailings] 十八狱 17 段石阶护栏与铁链构建完成并已保存。");
    }

    public static void BuildForRoot(Transform root)
    {
        var old = root.Find(GroupName);
        if (old) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(root, false);

        Directory.CreateDirectory(OutMeshDir);

        var matPaleStone = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Pale carved stone.mat");
        var matBasalt = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Chiselled basalt.mat");
        var matBlueSlate = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Cave blue slate.mat");
        var matBronze = AssetDatabase.LoadAssetAtPath<Material>(SurfDir + "/Ridge bronze.mat");

        var paleStoneBuilder = new MeshBuilder();
        var basaltBuilder = new MeshBuilder();
        var slateBuilder = new MeshBuilder();
        var ironBuilder = new MeshBuilder();

        // 17 段折返石阶（i = 0..16），完全对齐 UnderworldPreview.BuildDeepRoute 几何
        for (int i = 0; i < 17; i++)
        {
            int dir = (i % 2 == 0) ? 1 : -1;
            float baseY = -76f + 4f * i;
            float baseZ = -174f + 5f * i;
            float xStart = -dir * 8.0f;
            float xEnd = dir * 8.0f;

            // 所属区段：0=幽冥灯阶(0..3), 1=熔火断崖(4..8), 2=寒冰镜渊(9..13), 3=破暗天光道(14..16)
            int seg = i <= 3 ? 0 : i <= 8 ? 1 : i <= 13 ? 2 : 3;

            // 两侧护栏：side=-1 为临渊俯瞰主侧（高度 ~0.90m），side=+1 为内沿防坠侧（高度 ~0.68m，更低不挡镜头）
            foreach (int side in new[] { -1, 1 })
            {
                float zEdge = baseZ + side * 1.80f;
                bool isMainSide = side == -1;
                float postH = isMainSide ? 0.90f : 0.68f;
                int spans = 5; // 6 根柱子，间距 3.2m，错落舒展

                Vector3[] tops = new Vector3[spans + 1];
                bool[] brokenPost = new bool[spans + 1];

                for (int p = 0; p <= spans; p++)
                {
                    float t = (float)p / spans;
                    float px = Mathf.Lerp(xStart, xEnd, t);
                    float py = baseY + 4.0f * t;

                    // 轻微确定性风化偏斜与残缺
                    int hash = (i * 37 + p * 17 + (side > 0 ? 7 : 0)) & 0x7FFFFFFF;
                    float tiltX = ((hash % 7) - 3) * 0.8f;
                    float tiltZ = (((hash / 7) % 7) - 3) * 0.8f;
                    float h = postH;

                    if (seg == 2 && p > 0 && p < spans && (hash % 5 == 0))
                    {
                        // 段三寒冰镜渊：部分石桩刻意做自然断桩
                        h *= 0.56f;
                        brokenPost[p] = true;
                    }

                    Quaternion rot = Quaternion.Euler(tiltX, 0f, tiltZ);
                    Vector3 foot = new Vector3(px, py - 0.12f, zEdge);
                    Vector3 center = foot + Vector3.up * (h * 0.5f);
                    tops[p] = foot + Vector3.up * (h - 0.10f);

                    if (seg == 0)
                    {
                        // 段一 · 青石望柱（底座 + 柱身 + 柱头宝珠）
                        paleStoneBuilder.AddBox(foot + Vector3.up * 0.08f, new Vector3(0.24f, 0.16f, 0.24f), Quaternion.identity);
                        paleStoneBuilder.AddBox(center, new Vector3(0.16f, h, 0.16f), rot);
                        paleStoneBuilder.AddBox(foot + Vector3.up * (h + 0.04f), new Vector3(0.20f, 0.08f, 0.20f), rot);
                        ironBuilder.AddBox(foot + Vector3.up * (h + 0.11f), new Vector3(0.11f, 0.10f, 0.11f), rot);
                    }
                    else if (seg == 1)
                    {
                        // 段二 · 熔火玄铁桩 + 铜箍
                        basaltBuilder.AddBox(foot + Vector3.up * 0.07f, new Vector3(0.24f, 0.14f, 0.24f), Quaternion.identity);
                        ironBuilder.AddBox(center, new Vector3(0.14f, h, 0.14f), rot);
                        ironBuilder.AddBox(foot + Vector3.up * (h * 0.82f), new Vector3(0.19f, 0.07f, 0.19f), rot);
                        ironBuilder.AddBox(foot + Vector3.up * (h + 0.05f), new Vector3(0.09f, 0.12f, 0.09f), rot);
                    }
                    else if (seg == 2)
                    {
                        // 段三 · 寒冰覆霜断石桩
                        slateBuilder.AddBox(foot + Vector3.up * 0.08f, new Vector3(0.23f, 0.16f, 0.23f), Quaternion.identity);
                        slateBuilder.AddBox(center, new Vector3(0.16f, h, 0.16f), rot);
                        if (!brokenPost[p])
                            slateBuilder.AddBox(foot + Vector3.up * (h + 0.03f), new Vector3(0.19f, 0.07f, 0.19f), rot);
                    }
                    else
                    {
                        // 段四 · 破暗古道青石方柱
                        paleStoneBuilder.AddBox(foot + Vector3.up * 0.08f, new Vector3(0.24f, 0.16f, 0.24f), Quaternion.identity);
                        paleStoneBuilder.AddBox(center, new Vector3(0.17f, h, 0.17f), Quaternion.identity);
                        paleStoneBuilder.AddBox(foot + Vector3.up * (h + 0.04f), new Vector3(0.22f, 0.08f, 0.22f), Quaternion.identity);
                    }
                }

                // 柱间连接：铁链或石栏梁
                for (int p = 0; p < spans; p++)
                {
                    if (seg == 0)
                    {
                        ironBuilder.AddChain(tops[p], tops[p + 1], isMainSide ? 0.18f : 0.12f, 0.036f, 7);
                    }
                    else if (seg == 1)
                    {
                        // 熔火断崖：双道垂挂粗铁链
                        ironBuilder.AddChain(tops[p], tops[p + 1], isMainSide ? 0.20f : 0.13f, 0.044f, 7);
                        if (isMainSide)
                            ironBuilder.AddChain(tops[p] - Vector3.up * 0.28f, tops[p + 1] - Vector3.up * 0.28f, 0.16f, 0.036f, 6);
                    }
                    else if (seg == 2)
                    {
                        // 寒冰镜渊：若相邻任一桩断裂，保留自然断链缺口，否则挂细冰封铁链
                        if (!brokenPost[p] && !brokenPost[p + 1])
                            ironBuilder.AddChain(tops[p], tops[p + 1], isMainSide ? 0.16f : 0.11f, 0.034f, 6);
                        else if (!brokenPost[p])
                            ironBuilder.AddChain(tops[p], tops[p] + new Vector3(dir * 0.45f, -0.35f, 0f), 0.06f, 0.032f, 3);
                    }
                    else
                    {
                        // 段四 · 古道青石顺坡扶手梁 + 下横枋
                        paleStoneBuilder.AddBeam(tops[p], tops[p + 1], 0.11f, 0.10f);
                        if (isMainSide)
                            paleStoneBuilder.AddBeam(tops[p] - Vector3.up * 0.36f, tops[p + 1] - Vector3.up * 0.36f, 0.08f, 0.07f);
                    }
                }

                // 顺坡防坠碰撞挡条（位于石阶最外沿 z ± 1.85，不缩窄有效走道宽度，彻底防失足坠落）
                Vector3 cStart = new Vector3(xStart, baseY + 0.45f, baseZ + side * 1.85f);
                Vector3 cEnd = new Vector3(xEnd, baseY + 4.45f, baseZ + side * 1.85f);
                Vector3 cDir = cEnd - cStart;
                var colGo = new GameObject($"防坠护边_{i}_{(side < 0 ? "外" : "内")}");
                colGo.transform.SetParent(group, false);
                colGo.transform.position = (cStart + cEnd) * 0.5f;
                colGo.transform.rotation = Quaternion.LookRotation(cDir.normalized, Vector3.up);
                var bc = colGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.14f, 0.95f, cDir.magnitude);
            }

            // 每段石阶中段加一盏按四段特色调色的柔和引导光，照亮阶面与铁链护栏、告别死黑
            Color[] segColors =
            {
                new Color(0.76f, 0.85f, 0.90f), // 段一 · 幽冥灯阶：幽青暖白
                new Color(1.00f, 0.48f, 0.22f), // 段二 · 熔火断崖：余烬暖橙
                new Color(0.48f, 0.78f, 1.00f), // 段三 · 寒冰镜渊：清冷寒蓝
                new Color(0.96f, 0.90f, 0.76f), // 段四 · 破暗天光道：微暖天光
            };
            float[] segInt = { 1.45f, 1.70f, 1.60f, 1.75f };
            float[] segRange = { 14.5f, 15.5f, 15.5f, 16.5f };

            var lightGo = new GameObject($"石阶特色引导光_{i}");
            lightGo.transform.SetParent(group, false);
            lightGo.transform.position = new Vector3(0f, baseY + 4.35f, baseZ - 0.55f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = segColors[seg];
            pt.intensity = segInt[seg];
            pt.range = segRange[seg];
            pt.shadows = LightShadows.None;
        }

        // 鬼门关外「还阳石廊」三段折线走廊青石护栏（顶面 y = -8.00，完美避开石阶入口与拐角）
        AddCorridorRailingRun(group, paleStoneBuilder, new Vector3(11.82f, -8.0f, -86.5f), new Vector3(11.82f, -8.0f, -76.25f), "还阳东外");
        AddCorridorRailingRun(group, paleStoneBuilder, new Vector3(8.18f, -8.0f, -86.5f), new Vector3(8.18f, -8.0f, -79.95f), "还阳东内");
        AddCorridorRailingRun(group, paleStoneBuilder, new Vector3(11.82f, -8.0f, -76.25f), new Vector3(-5.45f, -8.0f, -76.25f), "还阳横北");
        AddCorridorRailingRun(group, paleStoneBuilder, new Vector3(8.18f, -8.0f, -79.75f), new Vector3(-9.02f, -8.0f, -79.75f), "还阳横南");
        AddCorridorRailingRun(group, paleStoneBuilder, new Vector3(-9.02f, -8.0f, -79.75f), new Vector3(-9.02f, -8.0f, -58.0f), "还阳西外");
        AddCorridorRailingRun(group, paleStoneBuilder, new Vector3(-5.55f, -8.0f, -76.25f), new Vector3(-5.55f, -8.0f, -58.0f), "还阳西内");

        // 保存并挂载合并后的 4 组静态护栏网格（极低 Draw Call）
        AttachPart(group, "青石望柱与石栏", paleStoneBuilder, matPaleStone, OutMeshDir + "/Railing_PaleStone.asset");
        AttachPart(group, "熔火玄铁基座", basaltBuilder, matBasalt, OutMeshDir + "/Railing_Basalt.asset");
        AttachPart(group, "寒渊覆霜断石桩", slateBuilder, matBlueSlate, OutMeshDir + "/Railing_BlueSlate.asset");
        AttachPart(group, "悬垂铁链与玄铁桩", ironBuilder, matBronze, OutMeshDir + "/Railing_IronChains.asset");
    }

    static void AddCorridorRailingRun(Transform group, MeshBuilder stone, Vector3 p0, Vector3 p1, string label)
    {
        float len = Vector3.Distance(p0, p1);
        if (len < 0.8f) return;
        int spans = Mathf.Max(1, Mathf.RoundToInt(len / 3.2f));
        float h = 0.88f;
        Vector3[] tops = new Vector3[spans + 1];
        for (int p = 0; p <= spans; p++)
        {
            float t = (float)p / spans;
            Vector3 foot = Vector3.Lerp(p0, p1, t) - Vector3.up * 0.08f;
            stone.AddBox(foot + Vector3.up * 0.08f, new Vector3(0.24f, 0.16f, 0.24f), Quaternion.identity);
            stone.AddBox(foot + Vector3.up * (h * 0.5f), new Vector3(0.17f, h, 0.17f), Quaternion.identity);
            stone.AddBox(foot + Vector3.up * (h + 0.04f), new Vector3(0.22f, 0.08f, 0.22f), Quaternion.identity);
            tops[p] = foot + Vector3.up * (h - 0.10f);
        }
        for (int p = 0; p < spans; p++)
        {
            stone.AddBeam(tops[p], tops[p + 1], 0.11f, 0.10f);
            stone.AddBeam(tops[p] - Vector3.up * 0.36f, tops[p + 1] - Vector3.up * 0.36f, 0.08f, 0.07f);
        }

        Vector3 dir = p1 - p0;
        var colGo = new GameObject("防坠护边_" + label);
        colGo.transform.SetParent(group, false);
        colGo.transform.position = (p0 + p1) * 0.5f + Vector3.up * 0.45f;
        colGo.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        var bc = colGo.AddComponent<BoxCollider>();
        bc.size = new Vector3(0.18f, 0.95f, len);
    }

    static void AttachPart(Transform parent, string name, MeshBuilder builder, Material mat, string assetPath)
    {
        if (builder.verts.Count == 0) return;
        var mesh = builder.SaveMesh(assetPath, name);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
    }
}
