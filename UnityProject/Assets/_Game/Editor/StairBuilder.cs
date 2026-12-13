using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 天阶石阶 v2：按「资产细节图」升级——每级拆三块拼板（留缝）、加前缘压边、
    /// 两侧加望柱 + 栏板 + 地栿，每重独立 mesh 与材质。
    /// 碰撞仍由隐形平滑坡道负责，这里不加 collider。
    /// </summary>
    public static class StairBuilder
    {
        const float StepDepth = 0.62f;
        const float Width = LevelLayout.StairDeckWidth;
        const float DropBelow = 0.55f;

        // 月台让位区：每重登记 [zA, zB]，区内的台阶/铺装/栏杆全部不生成，
        // 由 Kit_Terrace（汉白玉台基）接管。zB 要把月台自带的前后踏跺也盖住。
        // T2~T9 坡上月台：台面顶 = Y(zGate)+1.4923，背面与坡面齐平（zG+3.3 处接回主楼梯），
        // 正面 45° 大台阶伸到 zG-8.8（下段埋进坡体）。
        static readonly System.Collections.Generic.Dictionary<int, float[]> TerraceZones =
            new System.Collections.Generic.Dictionary<int, float[]>
        {
            { 0, new float[] { -19.6f,  -9.4f } },   // T1 云海浮岛：平地月台 z 中心 -14.5
            { 1, new float[] {  21.8f,  34.3f } },   // T2 石林天阶  zG=31.0
            { 2, new float[] {  67.3f,  79.8f } },   // T3 云台天宫  zG=76.5
            { 3, new float[] { 112.8f, 125.3f } },   // T4 炽焰火山  zG=122.0
            { 4, new float[] { 158.3f, 170.8f } },   // T5 冰晶雪峰  zG=167.5
            { 5, new float[] { 203.8f, 216.3f } },   // T6 雷暴紫电  zG=213.0
            { 6, new float[] { 249.3f, 261.8f } },   // T7 巨树森林  zG=258.5
            { 7, new float[] { 294.8f, 307.3f } },   // T8 天宫楼阁  zG=304.0
            { 8, new float[] { 340.3f, 352.8f } },   // T9 金顶神光  zG=349.5
        };

        static float[] ZoneOf(int tier)
        {
            float[] z;
            return TerraceZones.TryGetValue(tier, out z) ? z : null;
        }

        // 沿途分重改造：栏杆开口 / 断崖矮墩 / 背风雪墙让位 / 第七重古藤扶手替换 / 第九重登顶矮栏
        // 0 = 正常栏杆, 1 = 完全开口(可走入支路/侧庭/避风亭/雪墙或专属扶手替换), 2 = 临崖矮墩(保留低路缘，敞开视野)
        static int GetRailMode(int tier, int side, float z)
        {
            // 第2重 石林天阶：左崖口断索桥(矮墩敞开视野)，右侧内侧绕行小石阶(完全开口可走入)
            if (tier == 1 && side == -1 && z >= 40.5f && z <= 51.5f) return 2;
            if (tier == 1 && side == 1 && z >= 39.8f && z <= 52.2f) return 1;
            // 第3重 云台天宫：穿门越过月台后的右侧玉台香庭入口(z=85..96，完全避开Terrace_T3，可走入)
            if (tier == 2 && side == 1 && z >= 85.0f && z <= 96.0f) return 1;
            // 第4重 炽焰火山：右侧外崖肩无顶烽台段(矮墩，让崖下火光从下方映亮台基与石栏)
            if (tier == 3 && side == 1 && z >= 134.0f && z <= 146.5f) return 2;
            // 第5重 冰晶雪峰：左侧背风雪墙替换段(开口让位给雪墙)，右侧避风亭栈桥入口(完全开口可走入)
            if (tier == 4 && side == -1 && z >= 179.0f && z <= 193.0f) return 1;
            if (tier == 4 && side == 1 && z >= 185.0f && z <= 192.0f) return 1;
            // 第7重 巨树森林：改用原稿精雕缠藤古木扶手 T7_VinePost，隐藏默认程序化粗栏杆避免双桩重叠
            if (tier == 6 && z >= 262.0f && z <= 294.5f) return 1;
            // 第9重 金顶神光：末段登顶揭示，两侧降为白玉莲瓣矮栏，彻底敞开云海与金顶视野
            if (tier == 8 && z >= 364.0f) return 2;
            return 0;
        }

        /// <summary>[a,b] 与月台让位区有交集则返回 true</summary>
        // 每重石阶配色
        static readonly Color[] StepCol =
        {
            new Color(0.86f,0.86f,0.83f), new Color(0.50f,0.51f,0.49f),
            new Color(0.84f,0.85f,0.81f), new Color(0.34f,0.13f,0.10f),
            new Color(0.70f,0.85f,0.95f), new Color(0.24f,0.23f,0.28f),
            new Color(0.35f,0.32f,0.24f), new Color(0.50f,0.64f,0.56f),
            new Color(0.78f,0.83f,0.88f),
        };

        [MenuItem("Tools/造梦西游/⑨ 重建天阶石阶", false, 9)]
        public static void BuildMenu() { Build(); }

        public static int RebuildCloudSeaRoute()
        {
            const int tier = 0;
            var previous = GameObject.Find("Stairs_Tier1");
            if (previous != null) Object.DestroyImmediate(previous);
            return BuildTier(tier, LevelLayout.TierStart(tier), LevelLayout.TierEnd(tier));
        }

        public static int RebuildStoneForestRoute()
        {
            const int tier = 1;
            var previous = GameObject.Find("Stairs_Tier2");
            if (previous != null) Object.DestroyImmediate(previous);
            return BuildTier(tier, LevelLayout.TierStart(tier), LevelLayout.TierEnd(tier));
        }

        public static int Build()
        {
            for (int t = 0; t < LevelLayout.TierCount; t++)
            {
                var oldGo = GameObject.Find("Stairs_Tier" + (t + 1));
                if (oldGo != null) Object.DestroyImmediate(oldGo);
            }
            var legacy = GameObject.Find("NineHeavenStairs");
            if (legacy != null) Object.DestroyImmediate(legacy);

            int total = 0;
            for (int t = 0; t < LevelLayout.TierCount; t++)
            {
                // 第 1 重起点在地府平台段（z<0，Y(z)=0），旧写法 Mathf.Max(0.2f, ...)
                // 会把这一段整个跳过，导致第 1 重天门（z=-14.5）与石阶之间空出
                // 19.5m 深色裸台面 —— 就是「门没和楼梯连在一起」的根因。
                // 这里改为从每一重的真实起点开始铺，平台段自动生成水平铺装。
                float zStart = LevelLayout.TierStart(t);
                float zEnd = Mathf.Min(LevelLayout.TierEnd(t), LevelLayout.StairEndZ);
                if (zEnd - zStart < StepDepth) continue;
                total += BuildTier(t, zStart, zEnd);
            }

            int hidden = 0;
            var root = GameObject.Find("NineHeavenMesh");
            if (root != null)
            {
                // The old ramp surface overlaps the generated stair treads.
                var ramp = root.transform.Find("Ramp");
                if (ramp != null && ramp.TryGetComponent<MeshRenderer>(out var rampRenderer))
                {
                    rampRenderer.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rampRenderer);
                }

                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.activeInHierarchy) continue;
                    if (mf.name.StartsWith("Step") || mf.name.StartsWith("Curb"))
                    {
                        mf.gameObject.SetActive(false);
                        hidden++;
                    }
                }
            }
            FixPlateauTint();
            ConnectTerraceApproaches();

            Debug.Log("[Stair2] 共 " + total + " 级，隐藏旧台阶/路缘 " + hidden + " 个");
            return total;
        }

        internal static int ConnectTerraceApproaches()
        {
            int repaired = 0;
            for (int tier = 1; tier < LevelLayout.TierCount; tier++)
            {
                var stairs = GameObject.Find("Stairs_Tier" + tier);
                var terrace = GameObject.Find("Terrace_T" + (tier + 1));
                if (!stairs || !terrace) continue;
                var stairCollider = stairs.GetComponent<MeshCollider>();
                if (!stairCollider) continue;

                BoxCollider firstTread = null;
                foreach (var box in terrace.GetComponentsInChildren<BoxCollider>())
                    if (box.enabled && box.name.StartsWith("C_Step_")
                        && (!firstTread || box.bounds.min.z < firstTread.bounds.min.z))
                        firstTread = box;
                if (!firstTread) continue;

                float cut = ZoneOf(tier)[0];
                var far = firstTread.bounds;
                var ray = new Ray(new Vector3(0f, LevelLayout.Y(cut) + 1.6f, cut - .08f), Vector3.down);
                if (!stairCollider.Raycast(ray, out RaycastHit near, 2.6f)
                    || far.min.z <= cut + .04f) continue;

                const string junctionName = "Terrace Approach";
                var existing = stairs.transform.Find(junctionName);
                if (existing) Object.DestroyImmediate(existing.gameObject);
                var junction = new GameObject(junctionName);
                junction.transform.SetParent(stairs.transform, false);
                float start = cut - .06f;
                float end = far.min.z + .06f;
                int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(far.max.y - near.point.y) / .17f));
                var material = stairs.GetComponent<MeshRenderer>().sharedMaterial;
                for (int i = 0; i < steps; i++)
                {
                    float a = Mathf.Lerp(start, end, (float)i / steps);
                    float b = Mathf.Lerp(start, end, (float)(i + 1) / steps);
                    float y = Mathf.Lerp(near.point.y, far.max.y, (i + .5f) / steps);
                    var tread = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tread.name = "Stairs_Tier" + tier + "_Approach_" + (i + 1);
                    tread.transform.SetParent(junction.transform, false);
                    tread.transform.position = new Vector3(far.center.x, y - .42f, (a + b) * .5f);
                    tread.transform.localScale = new Vector3(far.size.x, .84f, b - a + .018f);
                    tread.GetComponent<MeshRenderer>().sharedMaterial = material;
                }
                repaired++;
            }
            return repaired;
        }

        /// <summary>地府平台旧 FBX 地基 SpawnPlateau 用的是近黑色 DarkRock
        /// (RGB 0.02/0.03/0.03)，从低角度看是一大片深灰，天门像插在黑洞上。
        /// 这里只替换该实例为云雾浅灰蓝，不动全局材质资产，也不删几何。</summary>
        static void FixPlateauTint()
        {
            var go = GameObject.Find("SpawnPlateau");
            if (go == null) return;
            var r = go.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;

            string p = "Assets/_Game/Generated/Stairs/PlatCloudMat.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = new Material(r.sharedMaterial) { name = "PlatCloudMat" };
                m.SetColor("_Color", new Color(0.62f, 0.71f, 0.80f));
                AssetDatabase.CreateAsset(m, p);
            }
            r.sharedMaterial = m;
        }

        static int BuildTier(int tier, float zStart, float zEnd)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var trim = new List<int>();
            bool carvedRail = tier == 0 || tier == 2 || tier == 4 || tier >= 7;
            zStart = ZoneOf(tier)[1];
            var nextZone = ZoneOf(tier + 1);
            if (nextZone != null) zEnd = nextZone[0];

            int n = Mathf.CeilToInt((zEnd - zStart) / StepDepth);
            float halfW = Width * 0.5f;

            if (zStart < 0f)
            {
                float flatEnd = Mathf.Min(0f, zEnd);
                AddBox(verts, uvs, tris, new Vector3(0f, -0.18f, (zStart + flatEnd) / 2f),
                       new Vector3(11.6f, 0.32f, flatEnd - zStart));
            }

            for (int i = 0; i < n; i++)
            {
                float a = zStart + i * StepDepth;
                float b = Mathf.Min(a + StepDepth, zEnd);
                float yTop = Mathf.Max(LevelLayout.Y(a), LevelLayout.Y(b));
                float yBot = Mathf.Min(LevelLayout.Y(a), LevelLayout.Y(b)) - DropBelow;

                if (carvedRail)
                {
                    float offset = (i % 2 == 0 ? 0.43f : -0.43f) + 0.10f * Mathf.Sin(i * 1.7f);
                    float first = offset - 0.94f, second = offset + 0.94f;
                    const float seam = 0.011f;
                    AddRock(verts, uvs, tris, -halfW, first - seam, yBot, yTop, a, b, 0, maxBevel: 0.035f);
                    AddRock(verts, uvs, tris, first + seam, second - seam, yBot, yTop, a, b, 0, maxBevel: 0.035f);
                    AddRock(verts, uvs, tris, second + seam, halfW, yBot, yTop, a, b, 0, maxBevel: 0.035f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * (halfW + 0.23f);
                        AddRock(verts, uvs, tris, x - 0.24f, x + 0.24f,
                                yBot - 0.24f, LevelLayout.Y(a) + 0.20f, a, b, 0, true);
                    }
                    if (tier >= 7 && i % 3 == 0)
                        for (int side = -1; side <= 1; side += 2)
                            AddBox(verts, uvs, trim, new Vector3(side * 2.33f, yTop + 0.003f, a + (b-a)*0.25f),
                                   new Vector3(0.39f, 0.008f, 0.055f));
                    continue;
                }

                if (tier == 1 || tier == 3 || tier == 5)
                {
                    float joint = Mathf.Sin(i * 2.13f) * 0.41f;
                    AddRock(verts, uvs, tris, -halfW, joint - 0.016f, yBot, yTop, a, b, i);
                    AddRock(verts, uvs, tris, joint + 0.016f, halfW,
                            yBot, yTop, a, b, i + 19);
                    if (tier != 1 && i % 3 != 2)
                    {
                        float glowX = Mathf.Sin(i * 0.47f) * 1.85f;
                        float glowZ = a + (b - a) * 0.25f;
                        AddBox(verts, uvs, trim, new Vector3(glowX, yTop + 0.003f, glowZ),
                               new Vector3(0.16f, 0.009f, (b - a) * 0.34f));
                    }
                    if (i % 2 == 0)
                    {
                        float end = Mathf.Min(a + StepDepth * 2, zEnd);
                        float top = LevelLayout.Y(a) + 0.40f;
                        AddRock(verts, uvs, tris,
                                -halfW - 0.74f, -halfW + 0.09f, yBot - 0.85f, top, a, end, i, true);
                        AddRock(verts, uvs, tris,
                                halfW - 0.09f, halfW + 0.74f, yBot - 0.85f, top, a, end, i + 7, true);
                    }
                    continue;
                }

                // The forest route uses broad, rounded timber treads with mossy ends.
                AddRock(verts, uvs, tris, -halfW, halfW, yBot, yTop, a, b, 0);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (halfW + 0.19f);
                    AddRock(verts, uvs, i % 3 == 0 ? trim : tris, x - 0.27f, x + 0.27f,
                            yBot - 0.28f, LevelLayout.Y(a) + 0.22f, a, b, i, true);
                }
            }

            if (carvedRail)
                BuildCloudRail(verts, uvs, tris, trim, halfW + 0.23f, zStart, zEnd, tier);
            else
                BuildRuggedRail(verts, uvs, tris, trim, halfW + 0.26f, zStart, zEnd, tier);

            var source = verts;
            verts = new List<Vector3>();
            uvs.Clear();
            ProjectRockFaces(source, verts, uvs, tris);
            ProjectRockFaces(source, verts, uvs, trim);

            System.IO.Directory.CreateDirectory("Assets/_Game/Generated/Stairs");
            string mp = "Assets/_Game/Generated/Stairs/Stairs_" + (tier + 1) + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
            bool isNewMesh = mesh == null;
            if (isNewMesh)
                mesh = new Mesh { name = "Stairs_Tier" + (tier + 1) };
            else
                mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris, 0);
            mesh.SetTriangles(trim, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (isNewMesh)
                AssetDatabase.CreateAsset(mesh, mp);
            else
                EditorUtility.SetDirty(mesh);

            var go = new GameObject("Stairs_Tier" + (tier + 1));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { GetOrCreateMat(tier), GetOrCreateTrim(tier) };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            // 网格自身碰撞：隐形斜面(GroundCollider)只在踏步边缘与台阶顶面重合，
            // 一级中间会高出最多一个踢面(~0.29m)，角色看上去会"陷进台阶"。
            // 台阶网格是单位缩放的静态凸凹网格，MeshCollider 与 CharacterController 接触稳定。
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;

            Debug.Log("[Stair2] 第 " + (tier + 1) + " 重 " + LevelLayout.TierNames[tier] +
                      "：" + n + " 级，顶点 " + verts.Count + "，三角 " + ((tris.Count + trim.Count) / 3));
            return n;
        }

        static void BuildCloudRail(List<Vector3> verts, List<Vector2> uv, List<int> stone, List<int> gold,
                                   float offset, float start, float end, int tier)
        {
            int bays = Mathf.CeilToInt((end - start) / 2.15f);
            float spacing = (end - start - 0.52f) / bays;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * offset;
                for (int i = 0; i <= bays; i++)
                {
                    float z = start + 0.26f + spacing * i;
                    float y = LevelLayout.Y(z);
                    int rMode = GetRailMode(tier, side, z);
                    if (rMode == 1) continue;
                    if (rMode == 2)
                    {
                        // 白玉莲瓣矮栏墩（第9重登顶揭示段）
                        AddRock(verts, uv, stone, x - 0.17f, x + 0.17f, y + 0.08f, y + 0.48f, z - 0.17f, z + 0.17f, 0);
                        AddLotusFinial(verts, uv, gold, x, y + 0.49f, z);
                        if (i < bays && GetRailMode(tier, side, z + spacing * 0.5f) != 1)
                        {
                            float aLow = z + 0.12f, bLow = z + spacing - 0.12f;
                            float footLow = LevelLayout.Y(aLow);
                            AddRock(verts, uv, stone, x - 0.10f, x + 0.10f, footLow + 0.14f, footLow + 0.36f, aLow, bLow, 0, true);
                        }
                        continue;
                    }
                    AddRock(verts, uv, stone, x - 0.17f, x + 0.17f, y + 0.10f, y + 1.13f, z - 0.17f, z + 0.17f, 0);
                    AddRock(verts, uv, gold, x - 0.16f, x + 0.16f, y + 1.09f, y + 1.15f, z - 0.16f, z + 0.16f, 0);
                    if (tier == 2)
                        AddRock(verts, uv, stone, x - 0.14f, x + 0.14f, y + 1.13f, y + 1.34f,
                                z - 0.14f, z + 0.14f, 0);
                    else
                        AddLotusFinial(verts, uv, tier >= 7 ? gold : stone, x, y + 1.14f, z);
                    if (tier == 4 && i % 2 == 0)
                        AddRock(verts, uv, gold, x - 0.08f, x + 0.08f, y + 0.68f, y + 0.92f,
                                z - 0.045f, z + 0.045f, 0);
                    if (i == bays) continue;
                    if (GetRailMode(tier, side, z + spacing * 0.5f) != 0) continue;

                    float a = z + 0.12f, b = z + spacing - 0.12f;
                    float foot = LevelLayout.Y(a);
                    AddRock(verts, uv, stone, x - 0.09f, x + 0.09f, foot + 0.17f, foot + 0.60f, a, b, 0, true);
                    AddRock(verts, uv, stone, x - 0.12f, x + 0.12f, foot + 0.89f, foot + 1.03f, a, b, 0, true);
                    float middle = (a + b) / 2f;
                    float middleY = LevelLayout.Y(middle);
                    AddRock(verts, uv, stone, x - 0.095f, x + 0.095f, middleY + 0.55f, middleY + 0.94f,
                            middle - 0.105f, middle + 0.105f, 0);
                    foreach (int face in new[] { -1, 1 })
                    {
                        float surface = x + face * 0.095f;
                        foreach (float height in new[] { 0.24f, 0.54f })
                            AddCloudStroke(verts, uv, gold, surface,
                                           a + 0.08f, LevelLayout.Y(a + 0.08f) + height,
                                           b - 0.08f, LevelLayout.Y(b - 0.08f) + height);
                        for (int curl = -1; curl <= 1; curl += 2)
                        {
                            float lastZ = middle + curl * 0.61f;
                            float lastY = LevelLayout.Y(lastZ) + 0.39f;
                            for (int k = 1; k <= 16; k++)
                            {
                                float t = k / 16f, angle = t * Mathf.PI * 2.25f;
                                float radius = 0.25f * (1f - 0.85f * t);
                                float nextZ = middle + curl * (0.36f + radius * Mathf.Cos(angle));
                                float nextY = LevelLayout.Y(nextZ) + 0.39f + radius * 0.52f * Mathf.Sin(angle);
                                AddCloudStroke(verts, uv, gold, surface, lastZ, lastY, nextZ, nextY);
                                lastZ = nextZ;
                                lastY = nextY;
                            }
                        }
                    }
                }
            }
        }

        static void BuildRuggedRail(List<Vector3> verts, List<Vector2> uv, List<int> body, List<int> accent,
                                    float offset, float start, float end, int tier)
        {
            bool timber = tier == 6;
            bool rope = tier == 1;
            int bays = Mathf.CeilToInt((end - start) / 2.4f);
            float spacing = (end - start - 0.50f) / bays;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * offset;
                for (int i = 0; i <= bays; i++)
                {
                    float z = start + 0.25f + i * spacing;
                    float y = LevelLayout.Y(z);
                    int rMode = GetRailMode(tier, side, z);
                    if (rMode == 1) continue;
                    if (rMode == 2)
                    {
                        // 临崖残桩矮墩（第2重左崖口、第4重右烽台崖肩）
                        AddRock(verts, uv, body, x - 0.18f, x + 0.18f, y + 0.10f, y + 0.45f,
                                z - 0.18f, z + 0.18f, i + side);
                        continue;
                    }
                    AddRock(verts, uv, body, x - 0.18f, x + 0.18f, y + 0.15f, y + 1.22f,
                            z - 0.18f, z + 0.18f, i + side);
                    if (!timber)
                        AddLotusFinial(verts, uv, body, x, y + 1.20f, z);
                    if (i == bays) continue;
                    if (GetRailMode(tier, side, z + spacing * 0.5f) != 0) continue;

                    float a = z + 0.12f, b = z + spacing - 0.12f;
                    float foot = LevelLayout.Y(a);
                    if (!timber)
                        AddRock(verts, uv, body, x - 0.12f, x + 0.12f, foot + 0.26f, foot + 0.71f, a, b, i, true);
                    AddRock(verts, uv, body, x - 0.14f, x + 0.14f, foot + 0.88f, foot + 1.05f, a, b, i, true);
                    foreach (int face in new[] { -1, 1 })
                    {
                        float surface = x + face * (rope || timber ? 0.148f : 0.123f);
                        float lastZ = a;
                        float lastY = foot + (rope || timber ? 0.97f : 0.39f);
                        for (int j = 1; j <= 13; j++)
                        {
                            float t = j / 13f;
                            float nextZ = Mathf.Lerp(a, b, t);
                            float pattern = timber ? 0.095f * Mathf.Sin(t * Mathf.PI * 4f)
                                : rope ? 0.033f * Mathf.Sin(t * Mathf.PI * 2f)
                                : 0.11f * Mathf.Sin(j * 1.87f + i);
                            float nextY = LevelLayout.Y(nextZ) + (rope || timber ? 0.97f : 0.48f) + pattern;
                            AddCloudStroke(verts, uv, accent, surface, lastZ, lastY, nextZ, nextY);
                            lastZ = nextZ;
                            lastY = nextY;
                        }
                    }
                }
            }
        }

        static void AddCloudStroke(List<Vector3> verts, List<Vector2> uv, List<int> tris,
                                   float x, float a, float ya, float b, float yb)
        {
            Vector3 center = new Vector3(x, (ya + yb) / 2f, (a + b) / 2f);
            Vector2 delta = new Vector2(b - a, yb - ya);
            int first = verts.Count;
            AddBox(verts, uv, tris, center, new Vector3(0.025f, 0.024f, delta.magnitude + 0.010f));
            Quaternion rotation = Quaternion.Euler(-Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, 0, 0);
            for (int i = first; i < verts.Count; i++)
                verts[i] = center + rotation * (verts[i] - center);
        }

        static void AddLotusFinial(List<Vector3> verts, List<Vector2> uv, List<int> tris, float x, float y, float z)
        {
            const int sides = 12;
            float[] radii = { 0.11f, 0.17f, 0.14f, 0.08f, 0.008f };
            int first = verts.Count;
            for (int ring = 0; ring < radii.Length; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    float radius = radii[ring] * (i % 2 == 0 ? 1f : 0.80f);
                    verts.Add(new Vector3(x + Mathf.Cos(angle) * radius, y + ring * 0.073f,
                                          z + Mathf.Sin(angle) * radius));
                    uv.Add(Vector2.zero);
                }
            for (int ring = 0; ring < radii.Length - 1; ring++)
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    AddQuad(tris, first + ring * sides, i, next, next + sides, i + sides);
                }
        }

        static void AddRock(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
                            float left, float right, float bottom, float top, float start, float end, int seed,
                            bool followsSlope = false, float maxBevel = 0.11f)
        {
            int first = vertices.Count;
            float bevel = Mathf.Min(maxBevel, (end - start) * 0.19f);
            float chip = bevel * (0.78f + 0.22f * Mathf.Sin(seed * 2.31f));
            var outline = new[]
            {
                new Vector2(left + chip, start), new Vector2(right - bevel, start),
                new Vector2(right, start + chip), new Vector2(right, end - bevel),
                new Vector2(right - chip, end), new Vector2(left + bevel, end),
                new Vector2(left, end - chip), new Vector2(left, start + bevel)
            };
            Vector2 center = new Vector2((left + right) / 2f, (start + end) / 2f);
            for (int ring = 0; ring < 4; ring++)
            {
                float y = ring == 0 ? bottom : ring == 1 ? bottom + bevel : ring == 2 ? top - bevel : top;
                bool inset = ring == 0 || ring == 3;
                foreach (Vector2 point in outline)
                {
                    Vector2 p = inset ? Vector2.MoveTowards(point, center, bevel * 0.45f) : point;
                    float rise = followsSlope ? LevelLayout.Y(p.y) - LevelLayout.Y(start) : 0f;
                    vertices.Add(new Vector3(p.x, y + rise, p.y));
                    uv.Add(new Vector2(p.x * 0.43f + y * 0.29f, p.y * 0.47f));
                }
            }
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 8; i++)
                {
                    int next = (i + 1) % 8;
                    AddQuad(triangles, first + ring * 8, i, next, next + 8, i + 8);
                }
            for (int i = 1; i < 7; i++)
            {
                triangles.Add(first); triangles.Add(first + i); triangles.Add(first + i + 1);
                triangles.Add(first + 24); triangles.Add(first + 25 + i); triangles.Add(first + 24 + i);
            }
        }

        static void ProjectRockFaces(List<Vector3> source, List<Vector3> vertices, List<Vector2> uv,
                                     List<int> triangles)
        {
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = source[triangles[i]], b = source[triangles[i + 1]], c = source[triangles[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
                for (int j = 0; j < 3; j++)
                {
                    Vector3 p = source[triangles[i + j]];
                    triangles[i + j] = vertices.Count;
                    vertices.Add(p);
                    Vector2 projected = y >= x && y >= z ? new Vector2(p.x, p.z)
                        : x >= z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    uv.Add(projected * 0.58f);
                }
            }
        }

        static Material GetOrCreateMat(int tier)
        {
            string p = "Assets/_Game/Generated/Stairs/StairMat_" + (tier + 1) + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard")) { name = "StairMat_" + (tier + 1) };
                AssetDatabase.CreateAsset(m, p);
            }
            m.SetColor("_Color", StepCol[tier]);
            if (tier != 1)
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Generated/HeavenLimestone.png");
            if (tier == 1)
            {
                m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Generated/T2_WeatheredStone.png");
                m.color = new Color(0.94f, 0.99f, 1f);
            }
            m.SetFloat("_Glossiness", tier == 4 ? 0.62f : tier == 1 ? 0.07f : 0.22f);
            m.SetFloat("_Metallic", 0.05f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static readonly Color[] TrimColors =
        {
            new Color32(212, 172, 95, 255), new Color32(150, 117, 72, 255),
            new Color32(209, 219, 226, 255), new Color32(255, 92, 24, 255),
            new Color32(170, 228, 252, 255), new Color32(178, 79, 240, 255),
            new Color32(107, 134, 53, 255), new Color32(184, 148, 73, 255),
            new Color32(190, 151, 73, 255)
        };

        static Material GetOrCreateTrim(int tier)
        {
            string name = "StairTrim_" + (tier + 1);
            string path = "Assets/_Game/Generated/Stairs/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = TrimColors[tier];
            if (tier == 0) material.SetFloat("_Metallic", 0.32f);
            if (tier == 1) material.mainTexture = null;
            material.SetFloat("_Glossiness", tier == 4 ? 0.65f : tier == 1 ? 0.07f : 0.28f);
            if (tier == 3 || tier == 5)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", TrimColors[tier] * 0.85f);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static void AddBox(List<Vector3> v, List<Vector2> uv, List<int> t,
                           Vector3 c, Vector3 s)
        {
            int b = v.Count;
            float x0 = c.x - s.x * 0.5f, x1 = c.x + s.x * 0.5f;
            float y0 = c.y - s.y * 0.5f, y1 = c.y + s.y * 0.5f;
            float z0 = c.z - s.z * 0.5f, z1 = c.z + s.z * 0.5f;

            v.Add(new Vector3(x0, y0, z0)); v.Add(new Vector3(x1, y0, z0));
            v.Add(new Vector3(x1, y1, z0)); v.Add(new Vector3(x0, y1, z0));
            v.Add(new Vector3(x0, y0, z1)); v.Add(new Vector3(x1, y0, z1));
            v.Add(new Vector3(x1, y1, z1)); v.Add(new Vector3(x0, y1, z1));

            for (int k = 0; k < 8; k++)
            {
                var p = v[b + k];
                uv.Add(new Vector2(p.x * 0.42f, p.z * 0.42f));
            }

            AddQuad(t, b, 3, 2, 6, 7);
            AddQuad(t, b, 0, 1, 2, 3);
            AddQuad(t, b, 4, 5, 1, 0);
            AddQuad(t, b, 7, 6, 5, 4);
            AddQuad(t, b, 3, 7, 4, 0);
            AddQuad(t, b, 2, 1, 5, 6);
        }

        static void AddQuad(List<int> t, int b, int a0, int a1, int a2, int a3)
        {
            // The box corners are listed from the inside. Wind outward for rendering and raycasts.
            t.Add(b + a0); t.Add(b + a2); t.Add(b + a1);
            t.Add(b + a0); t.Add(b + a3); t.Add(b + a2);
        }
    }
}
