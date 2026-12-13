using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.IO;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 把 Blender 批量生成的天门 / 地标 / 机关接入场景，并在 Unity 侧统一注入材质。
    /// 所有摆放坐标只从 LevelLayout 读取；每次执行先清理旧对象，可重复运行。
    /// </summary>
    public static class RealmAssetPlacer
    {
        const string Dir = "Assets/_Game/Models/Realms";
        const string MatDir = "Assets/_Game/Generated/Realms";
        const float GateScale = 0.70f;
        const float GateOffsetZ = 5f;
        const float LandmarkOffsetZ = 42f;      // 每重起点往后 26m
        const float LandmarkX = 17.0f;          // 远离 5.5m 通行带
        const float HazardOffsetZ = 16f;
        const float HazardX = 2.3f;

        // 与 Blender 侧配色一致：主色 / 发光色
        static readonly Color[] Tint =
        {
            new Color(0.58f,0.69f,0.80f), new Color(0.47f,0.48f,0.47f),
            new Color(0.85f,0.88f,0.92f), new Color(0.38f,0.20f,0.16f),
            new Color(0.62f,0.82f,0.96f), new Color(0.28f,0.24f,0.44f),
            new Color(0.24f,0.44f,0.26f), new Color(0.78f,0.68f,0.50f),
            new Color(0.92f,0.78f,0.40f),
        };
        static readonly Color[] Glow =
        {
            new Color(0.55f,0.78f,1.00f), new Color(0.70f,0.85f,0.95f),
            new Color(1.00f,0.90f,0.62f), new Color(1.00f,0.42f,0.12f),
            new Color(0.45f,0.85f,1.00f), new Color(0.62f,0.45f,1.00f),
            new Color(0.45f,1.00f,0.55f), new Color(1.00f,0.82f,0.42f),
            new Color(1.00f,0.94f,0.68f),
        };

        // 索引 = 重数 0..8；null 表示该重不放机关
        static readonly string[] HazardByTier =
        {
            null, "Hazard_Rockfall", null, "Hazard_LavaRift", "Hazard_ColdPool",
            "Hazard_ThunderDisk", "Hazard_Vines", null, null
        };

        [MenuItem("Tools/造梦西游/⑥ 放置九重天资产", false, 6)]
        public static void PlaceAllMenu() { PlaceAll(); }

        public static int PlaceAll()
        {
            RemoveOld();
            Directory.CreateDirectory(MatDir);
            int gates = 0, landmarks = 0, hazards = 0;

            for (int i = 0; i < LevelLayout.TierCount; i++)
            {
                float z0 = LevelLayout.TierStart(i);

                // 天门：优先 AI 图生 3D（自带 PBR 材质、已归一化 18m），
                // 其次 v2 程序化牌坊，最后回退 v1
                string gateAsset = "AIGate_" + (i + 1);
                float gateScale = 1.0f;
                bool keepMat = true;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/" + gateAsset + ".fbx") == null)
                {
                    gateAsset = "TierGate2_" + (i + 1);
                    gateScale = GateScale;
                    keepMat = false;
                }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/" + gateAsset + ".fbx") == null)
                {
                    gateAsset = "TierGate_" + (i + 1);
                    gateScale = GateScale;
                    keepMat = false;
                }
                // AI 图生 3D 的 FBX 由 Blender 以 bake_space_transform=True 导出，
                // Unity 导入后根节点自带 90°、几何仍沿 -Z 躺着（实测 identity 时
                // size=(9.39,1.47,10.00)）。必须绕 X 轴 +90° 才是「正立」：
                //   -90° -> size=(9.39,10,1.47) 但 min.y=-10，门被上下倒挂，
                //           屋檐朝下、装饰碎片飘在顶部（就是「门是不是倒了」的根因）
                //   +90° -> min.y=0，屋檐上翘、抱鼓石在底，正立
                // 再叠加 Y 轴 180°，把正面转回朝向玩家（-Z），否则玩家看到的是背面。
                Quaternion gateRot = keepMat
                    ? Quaternion.Euler(90f, 180f, 0f)
                    : Quaternion.identity;
                if (PlaceOne(gateAsset,
                             "TierGate_" + (i + 1) + "_" + LevelLayout.TierNames[i],
                             z0 + GateOffsetZ, 0f, gateScale, i, gateRot, keepMat))
                    gates++;

                // 地标：中段路侧，左右交替，朝向路面
                float side = (i % 2 == 0) ? -1f : 1f;
                if (PlaceOne("TierLandmark_" + (i + 1),
                             "TierLandmark_" + (i + 1) + "_" + LevelLayout.TierNames[i],
                             z0 + LandmarkOffsetZ, side * LandmarkX, 0.80f, i,
                             Quaternion.Euler(0f, side > 0 ? 200f : 160f, 0f)))
                    landmarks++;

                // 机关：按重数配置
                string hz = HazardByTier[i];
                if (!string.IsNullOrEmpty(hz) &&
                    PlaceOne(hz, hz + "_" + (i + 1) + "重", z0 + HazardOffsetZ,
                             (i % 2 == 0) ? -HazardX : HazardX, 1f, i, Quaternion.identity))
                    hazards++;
            }

            DressRouteLandmarks();
            AssetDatabase.SaveAssets();
            Debug.Log("[Assets] 放置完成：天门 " + gates + " / 地标 " + landmarks + " / 机关 " + hazards);
            return gates + landmarks + hazards;
        }

        public static bool AlignGateToTerrace(GameObject gate, int tier)
        {
            var terrace = GameObject.Find("Terrace_T" + (tier + 1));
            if (terrace == null) return false;

            var deck = terrace.transform.Find("TerraceColliders/C_Deck");
            var collider = deck != null ? deck.GetComponent<BoxCollider>() : null;
            var renderers = gate.GetComponentsInChildren<Renderer>();
            if (collider == null || renderers.Length == 0) return false;

            float gateBottom = renderers[0].bounds.min.y;
            foreach (var renderer in renderers)
                gateBottom = Mathf.Min(gateBottom, renderer.bounds.min.y);

            gate.transform.position += Vector3.up * (collider.bounds.max.y - gateBottom);
            return true;
        }

        internal static int SyncGateColliders(GameObject gate, int tier)
        {
            const string collisionName = "Gate Pillar Colliders";
            const float passageHalfWidth = .82f;
            const float stripWidth = .48f;
            var previous = gate.transform.Find(collisionName);
            if (previous) Object.DestroyImmediate(previous.gameObject);

            var terrace = GameObject.Find("Terrace_T" + (tier + 1));
            var deck = terrace ? terrace.transform.Find("TerraceColliders/C_Deck") : null;
            var platform = deck ? deck.GetComponent<BoxCollider>() : null;
            float floor = platform ? platform.bounds.max.y : gate.transform.position.y;

            var samples = new List<MeshCollider>();
            var bounds = new Bounds(gate.transform.position, Vector3.zero);
            try
            {
                foreach (var filter in gate.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (!renderer || !renderer.enabled || !filter.sharedMesh) continue;
                    var sample = filter.gameObject.AddComponent<MeshCollider>();
                    sample.sharedMesh = filter.sharedMesh;
                    samples.Add(sample);
                    bounds.Encapsulate(renderer.bounds);
                }
                if (samples.Count == 0) return 0;
                Physics.SyncTransforms();

                // Sample the column footprint above the threshold and below the lintel.
                // Separate strips keep the colliders close to asymmetric bases and columns.
                var blockers = new GameObject(collisionName);
                blockers.transform.position = new Vector3(bounds.center.x, floor, bounds.center.z);
                blockers.transform.SetParent(gate.transform, true);
                int count = 0;
                float depth = bounds.size.z + 2f;
                float axis = gate.transform.position.x;
                foreach (int side in new[] { -1, 1 })
                {
                    float beyond = side < 0 ? axis - bounds.min.x : bounds.max.x - axis;
                    for (float start = passageHalfWidth; start < beyond; start += stripWidth)
                    {
                        float end = Mathf.Min(start + stripWidth, beyond);
                        float minZ = float.PositiveInfinity;
                        float maxZ = float.NegativeInfinity;
                        for (int tap = 0; tap < 3; tap++)
                        {
                            float x = axis + side * Mathf.Lerp(start, end, (tap + .5f) / 3f);
                            for (float height = .65f; height <= 2.65f; height += .4f)
                            {
                                foreach (var sample in samples)
                                {
                                    var front = new Ray(new Vector3(x, floor + height, bounds.min.z - 1f), Vector3.forward);
                                    var back = new Ray(new Vector3(x, floor + height, bounds.max.z + 1f), Vector3.back);
                                    if (sample.Raycast(front, out RaycastHit near, depth))
                                    {
                                        minZ = Mathf.Min(minZ, near.point.z);
                                        maxZ = Mathf.Max(maxZ, near.point.z);
                                    }
                                    if (sample.Raycast(back, out RaycastHit far, depth))
                                    {
                                        minZ = Mathf.Min(minZ, far.point.z);
                                        maxZ = Mathf.Max(maxZ, far.point.z);
                                    }
                                }
                            }
                        }
                        if (float.IsPositiveInfinity(minZ)) continue;
                        var box = blockers.AddComponent<BoxCollider>();
                        var center = new Vector3(axis + side * (start + end) * .5f, floor + 1.83f, (minZ + maxZ) * .5f);
                        box.center = blockers.transform.InverseTransformPoint(center);
                        box.size = new Vector3(end - start, 3.84f, Mathf.Max(.18f, maxZ - minZ));
                        count++;
                    }
                }
                AddGateWalkSurface(blockers.transform, samples, bounds, axis, floor, platform);
                return count;
            }
            finally
            {
                foreach (var sample in samples) Object.DestroyImmediate(sample);
            }
        }

        static void AddGateWalkSurface(Transform parent, List<MeshCollider> samples, Bounds bounds,
            float axis, float floor, BoxCollider platform)
        {
            float first = float.PositiveInfinity;
            float last = float.NegativeInfinity;
            float top = floor;
            for (float z = bounds.min.z; z <= bounds.max.z; z += .12f)
            {
                for (int i = -1; i <= 1; i++)
                foreach (var sample in samples)
                {
                    var probe = new Ray(new Vector3(axis + i * .36f, floor + 1.25f, z), Vector3.down);
                    if (!sample.Raycast(probe, out RaycastHit hit, 1.2f) || hit.normal.y < .72f) continue;
                    first = Mathf.Min(first,z);
                    last = Mathf.Max(last,z);
                    top = Mathf.Max(top,hit.point.y);
                }
            }
            if (top - floor < .08f || last - first < .10f) return;

            // Bridge the molded stone steps with a continuous walking surface.
            float approach = Mathf.Max(.34f, (top-floor) / .60f);
            if (platform)
            {
                // A threshold ramp must begin on the deck. Extending its deck-height
                // foot over the lower staircase creates an invisible raised wall.
                Bounds deck = platform.bounds;
                first = Mathf.Max(first, deck.min.z + approach);
                last = Mathf.Min(last, deck.max.z - approach);
                if (last - first < .10f) return;
            }
            AddWalkSection(parent, axis, first-approach, floor, first, top);
            AddWalkSection(parent, axis, first, top, last, top);
            AddWalkSection(parent, axis, last, top, last+approach, floor);
        }

        static void AddWalkSection(Transform parent, float x, float z0, float y0, float z1, float y1)
        {
            var rise = new Vector3(0f, y1-y0, z1-z0);
            var section = new GameObject("Gate Walk Surface");
            section.transform.SetPositionAndRotation(new Vector3(x, (y0+y1)*.5f, (z0+z1)*.5f),
                Quaternion.LookRotation(rise, Vector3.up));
            section.transform.SetParent(parent, true);
            var box = section.AddComponent<BoxCollider>();
            box.center = Vector3.down * .07f;
            box.size = new Vector3(1.66f, .14f, rise.magnitude + .035f);
        }

        public static void DressRouteLandmarks()
        {
            var palace = GameObject.Find("TierLandmark_8_" + LevelLayout.TierNames[7]);
            if (palace != null)
            {
                float z = LevelLayout.TierStart(7) + LandmarkOffsetZ;
                palace.transform.position = new Vector3(21f, LevelLayout.Y(z), z + 20f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(palace.transform);
            }
            var island = GameObject.Find("TierLandmark_1_" + LevelLayout.TierNames[0]);
            if (island == null || island.transform.Find("CloudPine") != null) return;
            var plateau = System.Array.Find(island.GetComponentsInChildren<MeshRenderer>(),
                r => r.name == "Island_Plateau");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/CloudPine.fbx");
            if (plateau == null || model == null) return;
            var pine = (GameObject)PrefabUtility.InstantiatePrefab(model, island.transform);
            var bounds = plateau.bounds;
            pine.transform.position = new Vector3(bounds.center.x + 1f, bounds.max.y, bounds.center.z);
            pine.transform.rotation = model.transform.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(pine.transform);
        }

        static bool PlaceOne(string assetName, string goName, float z, float x,
                             float scale, int tier, Quaternion rot, bool keepMaterial = false)
        {
            string path = Dir + "/" + assetName + ".fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[Assets] 缺失: " + path); return false; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = goName;
            if (assetName == "AIGate_1")
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Generated/AIGate_1_DoubleSided.asset");
                var filter = go.GetComponentInChildren<MeshFilter>();
                if (mesh != null && filter != null)
                {
                    filter.sharedMesh = mesh;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                }
            }
            float targetY = LevelLayout.Y(z);
            go.transform.position = new Vector3(x, targetY, z);
            go.transform.rotation = rot;
            go.transform.localScale = Vector3.one * scale;
            Physics.SyncTransforms();

            // Blender pivot 位置不固定（AI 门在底部、程序化门在中心），
            // 统一按旋转后的世界包围盒，把最低点精确对齐到该 z 的坡面高度。
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
            go.transform.position += Vector3.up * (targetY - b.min.y);
            if (goName.StartsWith("TierGate_")) AlignGateToTerrace(go, tier);
            if (assetName == "AIGate_6")
            {
                // Align using the original model's origin before swapping in the cut mesh.
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Generated/AIGate_6_TrimmedBase.asset");
                var filter = go.GetComponentInChildren<MeshFilter>();
                if (mesh != null && filter != null)
                {
                    filter.sharedMesh = mesh;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                }
            }

            // Replace imported colliders with gate geometry or the hazard's trigger.
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            if (goName.StartsWith("TierGate_"))
            {
                SyncGateColliders(go, tier);
            }
            else if (assetName.StartsWith("Hazard_"))
            {
                var hb = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) hb.Encapsulate(r.bounds);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = go.transform.InverseTransformPoint(hb.center);
                box.size = hb.size;
                var hv = go.AddComponent<HazardVolume>();
                hv.radius = Mathf.Max(hb.size.x, hb.size.z) * 0.5f;
                hv.tier = tier;
                hv.displayName = LevelLayout.TierNames[tier];
            }

            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            if (!keepMaterial) InjectMaterials(go, tier);
            else ApplyAIMat(go, tier);
            return true;
        }

        /// <summary>按材质名注入 Unity 侧 Standard 材质资产，保证发光与配色可控、可持久化。</summary>
        static void InjectMaterials(GameObject go, int tier)
        {
            Color main = Tint[tier];
            Color stone = main * 0.88f;
            Color accent = Color.Lerp(main, Color.white, 0.22f);
            Color gold = new Color(0.92f, 0.76f, 0.38f);
            Color emit = Glow[tier];

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string role = Classify(mats[i] != null ? mats[i].name : "");
                    string mpath = MatDir + "/Mat_" + (tier + 1) + "_" + role + ".mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(mpath);
                    if (m == null)
                    {
                        var sh = Shader.Find("Standard");
                        if (sh == null) return;
                        m = new Material(sh) { name = "Mat_" + (tier + 1) + "_" + role };
                        switch (role)
                        {
                            case "Glow":
                                m.SetColor("_Color", emit);
                                m.SetColor("_EmissionColor", emit * 2.4f);
                                m.EnableKeyword("_EMISSION");
                                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                                break;
                            case "Gold":
                                m.SetColor("_Color", gold);
                                m.SetFloat("_Metallic", 0.7f);
                                m.SetFloat("_Glossiness", 0.55f);
                                break;
                            case "Stone":
                                m.SetColor("_Color", stone);
                                m.SetFloat("_Glossiness", 0.18f);
                                break;
                            case "Accent":
                                m.SetColor("_Color", accent);
                                m.SetFloat("_Glossiness", 0.42f);
                                break;
                            default:
                                m.SetColor("_Color", main);
                                m.SetFloat("_Glossiness", 0.38f);
                                break;
                        }
                        AssetDatabase.CreateAsset(m, mpath);
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>把 AIMaterialFixer 生成的材质赋给 AI 模型（FBX 自带的材质槽映射会丢 BaseColor）。</summary>
        static void ApplyAIMat(GameObject go, int tier)
        {
            string mp = "Assets/_Game/Generated/AIMats/AIGateMat_" + (tier + 1) + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        static string Classify(string n)
        {
            n = n.Replace(" (Instance)", "");
            if (n.Contains("Glow") || n.Contains("Glyph") || n.Contains("Volt") ||
                n.Contains("Mist") || n.Contains("Light") || n.Contains("Mark"))
                return "Glow";
            if (n.Contains("Gold")) return "Gold";
            if (n.Contains("Deco")) return "Gold";
            if (n.Contains("Beam") || n.Contains("Wall") || n.Contains("Lite") ||
                n.Contains("Cloud") || n.Contains("Ice") || n.Contains("Leaf") ||
                n.Contains("Pale") || n.Contains("Water"))
                return "Accent";
            if (n.Contains("Stone") || n.Contains("Rock") || n.Contains("Base") ||
                n.Contains("Dark") || n.Contains("Bark") || n.Contains("Thorn") ||
                n.Contains("Warm") || n.Contains("Ground") || n.Contains("Rim"))
                return "Stone";
            return "Main";
        }

        static void RemoveOld()
        {
            var old = new List<GameObject>();
            foreach (var t in Object.FindObjectsOfType<Transform>())
            {
                if (t.name.StartsWith("TierGate_") || t.name.StartsWith("TierGate2_") ||
                    t.name.StartsWith("TierLandmark_") || t.name.StartsWith("Hazard_"))
                    old.Add(t.gameObject);
            }
            foreach (var go in old) Object.DestroyImmediate(go);
        }
    }
}
