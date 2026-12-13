using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 天阶路面：逐块生成不规则石板，用 GPU Instancing 批量绘制。
    /// 单块有尺寸/旋转/高度/色差变化（看着像手工铺的），但 draw call 只有几十个。
    /// </summary>
    public class TileFieldRenderer : MonoBehaviour
    {
        [Header("路面参数")]
        public float slopeDeg = 13f;
        public float innerWidth = 4.3f;
        public float yStart = 0f;
        public float yEnd = 130f;

        [Header("石板参数")]
        public float tileRadius = 0.40f;
        public float gapX = 0.84f;        // 列距
        public float gapY = 0.72f;        // 行距
        public float thickness = 0.12f;
        public float jitter = 0.15f;      // 尺寸随机 ±
        public float heightJitter = 0.02f; // 高度微起伏
        public int colorBuckets = 10;      // 颜色分档（每档一个 draw call）
        [Tooltip("勾选后生成真实 GameObject（编辑器里能直接看到；生产用 instancing 时不勾）")]
        public bool instantiateObjects = false;

        // 九重天石色（深/浅），按 y 插值
        static readonly Color[] TierDeep =
        {
            new Color(0.353f,0.353f,0.345f), new Color(0.478f,0.510f,0.541f),
            new Color(0.541f,0.502f,0.439f), new Color(0.659f,0.580f,0.471f),
            new Color(0.784f,0.824f,0.863f), new Color(0.894f,0.863f,0.800f)
        };
        static readonly Color[] TierLite =
        {
            new Color(0.541f,0.541f,0.525f), new Color(0.659f,0.659f,0.643f),
            new Color(0.722f,0.710f,0.690f), new Color(0.784f,0.745f,0.659f),
            new Color(0.910f,0.929f,0.949f), new Color(0.961f,0.949f,0.918f)
        };

        Mesh hexMesh;
        Material tileMat;
        readonly List<List<Matrix4x4>> buckets = new List<List<Matrix4x4>>();
        readonly List<Matrix4x4[]> bucketArrays = new List<Matrix4x4[]>();
        readonly List<Color> bucketColors = new List<Color>();
        bool built;

        float Z(float y) { return y * Mathf.Tan(slopeDeg * Mathf.Deg2Rad); }

        /// <summary>供编辑器把网格存成资源（运行时 new Mesh 不会被场景序列化）。</summary>
        public Mesh SharedHexMesh { get { return hexMesh; } }

        void Start()
        {
            Build();
        }

        public void Build()
        {
            if (built) return;
            built = true;

            Debug.Log($"[Tiles] 参数 yStart={yStart} yEnd={yEnd} innerWidth={innerWidth} gapX={gapX} gapY={gapY} instantiate={instantiateObjects}");
            hexMesh = BuildHexMesh();
            tileMat = RuntimeMaterials.CreateInstanceLit(Color.white, smoothness: 0.18f, metallic: 0f);
            tileMat.enableInstancing = true;

            for (int i = 0; i < colorBuckets; i++)
            {
                buckets.Add(new List<Matrix4x4>());
                bucketColors.Add(Color.white);
            }

            Quaternion slopeRot = Quaternion.Euler(-slopeDeg, 0f, 0f);
            int row = 0;
            int created = 0;
            for (float y = yStart; y < yEnd - 0.3f; y += gapY, row++)
            {
                float off = (row % 2 == 0) ? 0f : gapX * 0.5f;
                for (float x = -innerWidth * 0.5f + off; x <= innerWidth * 0.5f; x += gapX)
                {
                    // 边缘故意残缺：最外侧一列随机少放
                    float edge = Mathf.Abs(x) / (innerWidth * 0.5f);
                    if (edge > 0.82f && Random.value < 0.45f) continue;

                    float s = 1f + Random.Range(-jitter, jitter);
                    float px = x + Random.Range(-0.025f, 0.025f);
                    float py = y + Random.Range(-0.025f, 0.025f);
                    float pz = Z(py) + thickness * 0.5f + Random.Range(-heightJitter, heightJitter);

                    Quaternion rot = slopeRot * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    Vector3 scale = new Vector3(tileRadius * 2f * s, thickness, tileRadius * 2f * s * Random.Range(0.82f, 1.0f));

                    Color c = TileColor(py);
                    c *= Random.Range(0.92f, 1.08f);
                    c.a = 1f;

                    if (instantiateObjects)
                    {
                        var go = new GameObject("Tile");
                        go.transform.SetParent(transform, false);
                        go.transform.position = new Vector3(px, pz, py);
                        go.transform.rotation = rot;
                        go.transform.localScale = scale;
                        go.AddComponent<MeshFilter>().sharedMesh = hexMesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = RuntimeMaterials.Create(c, smoothness: 0.18f, metallic: 0f);
                        created++;
                        continue;
                    }

                    int b = Mathf.Clamp(Mathf.RoundToInt((c.grayscale - 0.25f) * colorBuckets / 0.8f), 0, colorBuckets - 1);
                    buckets[b].Add(Matrix4x4.TRS(new Vector3(px, pz, py), rot, scale));
                    bucketColors[b] = c;   // 同档取最后一块的颜色（够用）
                }
            }

            int total = created;
            for (int i = 0; i < buckets.Count; i++)
            {
                total += buckets[i].Count;
                bucketArrays.Add(buckets[i].ToArray());   // 缓存数组，避免每帧分配
            }
            Debug.Log($"[Tiles] 生成 {total} 块，分 {colorBuckets} 档（每档 1 个 draw call）");
        }

        void Update() { DrawNow(); }

        /// <summary>手动提交绘制（预览截图时需要在 cam.Render 之前调用）。</summary>
        public void DrawNow()
        {
            if (hexMesh == null || tileMat == null) return;
            for (int i = 0; i < bucketArrays.Count; i++)
            {
                var arr = bucketArrays[i];
                if (arr.Length == 0) continue;
                tileMat.color = bucketColors[i];
                const int batch = 1023;
                for (int start = 0; start < arr.Length; start += batch)
                {
                    int count = Mathf.Min(batch, arr.Length - start);
                    var slice = new Matrix4x4[count];
                    System.Array.Copy(arr, start, slice, 0, count);
                    Graphics.DrawMeshInstanced(hexMesh, 0, tileMat, slice, count);
                }
            }
        }

        Color TileColor(float y)
        {
            float t = Mathf.Clamp01(y / Mathf.Max(1f, yEnd)) * (TierDeep.Length - 1);
            int i = Mathf.FloorToInt(t);
            int j = Mathf.Min(i + 1, TierDeep.Length - 1);
            float k = t - i;
            Color deep = Color.Lerp(TierDeep[i], TierDeep[j], k);
            Color lite = Color.Lerp(TierLite[i], TierLite[j], k);
            return Random.value < 0.55f ? deep : lite;
        }

        /// <summary>六棱柱：单块 20 tris。</summary>
        Mesh BuildHexMesh()
        {
            var m = new Mesh();
            m.name = "HexTile";
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float r = 0.5f, h = 0.5f;
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI / 3f * i;
                verts.Add(new Vector3(Mathf.Cos(a) * r, -h, Mathf.Sin(a) * r));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI / 3f * i;
                verts.Add(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r));
            }
            for (int i = 0; i < 6; i++)
            {
                int n = (i + 1) % 6;
                tris.Add(i); tris.Add(n); tris.Add(6 + n);
                tris.Add(i); tris.Add(6 + n); tris.Add(6 + i);
            }
            for (int i = 1; i < 5; i++)
            {
                tris.Add(0); tris.Add(i); tris.Add(i + 1);
                tris.Add(6); tris.Add(6 + i + 1); tris.Add(6 + i);
            }
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }
    }
}
