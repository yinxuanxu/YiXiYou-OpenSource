using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    /// <summary>
    /// 3A 写实特效程序化 3D 网格工厂：
    /// 包含折射冲击穹顶、贴地焦炭环盘、中心对齐书法面片、底边对齐流体火烟面片、
    /// 缠绕敌身的细金缚丝、以及【宣花聚灵葫芦】全套古器组件（双肚葫芦身 + 悬空铜塞 + 下垂麻绳）。
    /// </summary>
    public static class Vfx3AMeshFactory
    {
        static Mesh shockwaveDome;
        static Mesh shockwaveSphere;
        static Mesh flatDisc;
        static Mesh uprightQuad;
        static Mesh centeredQuad;
        static Mesh sculptedGourd;
        static Mesh gourdStopper;
        static Mesh gourdCord;
        static Mesh bindingSpirals;
        static Mesh sculptedNimbusCloud;
        static Mesh sculptedRuyiStaff;
        static Mesh ruyiHelicalFlames;
        static Mesh cloudGoldTendrils;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            shockwaveDome = null;
            shockwaveSphere = null;
            flatDisc = null;
            uprightQuad = null;
            centeredQuad = null;
            sculptedGourd = null;
            gourdStopper = null;
            gourdCord = null;
            bindingSpirals = null;
            sculptedNimbusCloud = null;
            sculptedRuyiStaff = null;
            ruyiHelicalFlames = null;
            cloudGoldTendrils = null;
        }

        /// <summary>平滑半球折射波罩（底部边缘顶点 Alpha 柔渐至 0，用于极克制的局部热浪/空气折射）。</summary>
        public static Mesh GetShockwaveDome()
        {
            if (shockwaveDome != null) return shockwaveDome;
            const int segU = 32;
            const int segV = 14;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            for (int v = 0; v <= segV; v++)
            {
                float tv = v / (float)segV;
                float phi = tv * Mathf.PI * 0.5f;
                float r = Mathf.Cos(phi);
                float y = Mathf.Sin(phi);
                float rimFade = Mathf.Clamp01(tv * 4.5f) * Mathf.Clamp01((1f - tv) * 5.0f + 0.35f);

                for (int u = 0; u <= segU; u++)
                {
                    float tu = u / (float)segU;
                    float theta = tu * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                    verts.Add(n);
                    norms.Add(n.normalized);
                    uvs.Add(new Vector2(tu * 2f, tv));
                    cols.Add(new Color(1f, 1f, 1f, rimFade));
                }
            }

            int stride = segU + 1;
            for (int v = 0; v < segV; v++)
            {
                for (int u = 0; u < segU; u++)
                {
                    int i0 = v * stride + u;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            shockwaveDome = new Mesh { name = "VFX3A_ShockwaveDome" };
            shockwaveDome.SetVertices(verts);
            shockwaveDome.SetNormals(norms);
            shockwaveDome.SetUVs(0, uvs);
            shockwaveDome.SetColors(cols);
            shockwaveDome.SetTriangles(tris, 0);
            shockwaveDome.RecalculateBounds();
            return shockwaveDome;
        }

        /// <summary>V11 完整全向 3D 球壳（phi ∈ [-PI/2, +PI/2]，保留完整上下半球用于聚形散气下半圆墨烟熔金托底与上弧绯红刀芒）。</summary>
        public static Mesh GetShockwaveSphere()
        {
            if (shockwaveSphere != null) return shockwaveSphere;
            const int segU = 36;
            const int segV = 24;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            for (int v = 0; v <= segV; v++)
            {
                float tv = v / (float)segV;
                float phi = (tv - 0.5f) * Mathf.PI;
                float r = Mathf.Cos(phi);
                float y = Mathf.Sin(phi);

                for (int u = 0; u <= segU; u++)
                {
                    float tu = u / (float)segU;
                    float theta = tu * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                    verts.Add(n);
                    norms.Add(n.normalized);
                    uvs.Add(new Vector2(tu, tv));
                    cols.Add(Color.white);
                }
            }

            int stride = segU + 1;
            for (int v = 0; v < segV; v++)
            {
                for (int u = 0; u < segU; u++)
                {
                    int i0 = v * stride + u;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            shockwaveSphere = new Mesh { name = "VFX3A_ShockwaveSphere" };
            shockwaveSphere.SetVertices(verts);
            shockwaveSphere.SetNormals(norms);
            shockwaveSphere.SetUVs(0, uvs);
            shockwaveSphere.SetColors(cols);
            shockwaveSphere.SetTriangles(tris, 0);
            shockwaveSphere.RecalculateBounds();
            return shockwaveSphere;
        }

        /// <summary>水平贴地圆盘（适配安身法焦炭余烬裂环 Decal）。</summary>
        public static Mesh GetFlatDisc()
        {
            if (flatDisc != null) return flatDisc;
            flatDisc = new Mesh { name = "VFX3A_FlatDisc" };
            flatDisc.vertices = new[]
            {
                new Vector3(-1f, 0f, -1f),
                new Vector3( 1f, 0f, -1f),
                new Vector3( 1f, 0f,  1f),
                new Vector3(-1f, 0f,  1f)
            };
            flatDisc.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            flatDisc.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            flatDisc.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            flatDisc.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            flatDisc.RecalculateBounds();
            return flatDisc;
        }

        /// <summary>底边锚定竖向面片（用于 Houdini 真流体火舌、黑烟与檀香烟丝，底部 y=0 贴合石阶或瓶口）。</summary>
        public static Mesh GetUprightQuad()
        {
            if (uprightQuad != null) return uprightQuad;
            uprightQuad = new Mesh { name = "VFX3A_UprightQuad" };
            uprightQuad.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3( 0.5f, 0f, 0f),
                new Vector3( 0.5f, 1f, 0f),
                new Vector3(-0.5f, 1f, 0f)
            };
            uprightQuad.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            uprightQuad.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            uprightQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            uprightQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            uprightQuad.RecalculateBounds();
            return uprightQuad;
        }

        /// <summary>中心锚定正对面片（用于定身法狂草熔金「定」字印）。</summary>
        public static Mesh GetCenteredQuad()
        {
            if (centeredQuad != null) return centeredQuad;
            centeredQuad = new Mesh { name = "VFX3A_CenteredQuad" };
            centeredQuad.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            centeredQuad.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            centeredQuad.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            centeredQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            centeredQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            centeredQuad.RecalculateBounds();
            return centeredQuad;
        }

        /// <summary>
        /// 高面数旋成【宣花聚灵葫芦】主体网格（48×42 古典双肚道家宝葫芦）：
        /// 顶点色 R=1 标记氧化暗铜束腰云箍与瓶口箍，R=0/G=0 标记旧朱漆葫芦身。
        /// </summary>
        public static Mesh GetSculptedDaoistGourd()
        {
            if (sculptedGourd != null) return sculptedGourd;
            const int segU = 48;
            const int segV = 42;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            for (int v = 0; v <= segV; v++)
            {
                float tv = v / (float)segV;
                float y = (tv - 0.45f) * 1.15f;

                float lowerBulb = 0.42f * Mathf.Exp(-Mathf.Pow((tv - 0.25f) / 0.21f, 2f));
                float upperBulb = 0.26f * Mathf.Exp(-Mathf.Pow((tv - 0.72f) / 0.16f, 2f));
                float waistRing = 0.048f * Mathf.Exp(-Mathf.Pow((tv - 0.53f) / 0.032f, 2f));
                float mouthFlare = 0.072f * Mathf.Exp(-Mathf.Pow((tv - 0.94f) / 0.045f, 2f));
                float r = lowerBulb + upperBulb + waistRing + mouthFlare;

                if (tv < 0.04f) r *= Mathf.Sin((tv / 0.04f) * Mathf.PI * 0.5f);
                if (tv > 0.985f) r *= Mathf.Max(0.08f, 1f - (tv - 0.985f) * 30f);

                float isBronze = (Mathf.Abs(tv - 0.53f) < 0.055f || tv > 0.89f) ? 1f : 0f;

                for (int u = 0; u <= segU; u++)
                {
                    float tu = u / (float)segU;
                    float ang = tu * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r));
                    uvs.Add(new Vector2(tu, tv));
                    cols.Add(new Color(isBronze, 0f, 0f, 1f));
                }
            }

            int stride = segU + 1;
            for (int v = 0; v < segV; v++)
            {
                for (int u = 0; u < segU; u++)
                {
                    int i0 = v * stride + u;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            sculptedGourd = new Mesh { name = "VFX3A_SculptedDaoistGourd" };
            sculptedGourd.SetVertices(verts);
            sculptedGourd.SetUVs(0, uvs);
            sculptedGourd.SetColors(cols);
            sculptedGourd.SetTriangles(tris, 0);
            sculptedGourd.RecalculateNormals();
            sculptedGourd.RecalculateBounds();
            return sculptedGourd;
        }

        /// <summary>悬空开启的古铜雕花葫芦塞（R=1 氧化古铜材质）。</summary>
        public static Mesh GetGourdStopper()
        {
            if (gourdStopper != null) return gourdStopper;
            const int segU = 24;
            const int segV = 16;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            for (int v = 0; v <= segV; v++)
            {
                float tv = v / (float)segV;
                float y = tv * 0.24f;
                // 底部锥塞 -> 宽沿帽檐 -> 顶部宝珠钮
                float r;
                if (tv < 0.35f) r = Mathf.Lerp(0.052f, 0.085f, tv / 0.35f);
                else if (tv < 0.58f) r = 0.125f * Mathf.Sin(((tv - 0.35f) / 0.23f) * Mathf.PI * 0.65f + 0.35f);
                else r = 0.055f * Mathf.Sin(((1f - tv) / 0.42f) * Mathf.PI * 0.5f);

                for (int u = 0; u <= segU; u++)
                {
                    float tu = u / (float)segU;
                    float ang = tu * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r));
                    uvs.Add(new Vector2(tu, tv));
                    cols.Add(new Color(1f, 0f, 0f, 1f));
                }
            }

            int stride = segU + 1;
            for (int v = 0; v < segV; v++)
            {
                for (int u = 0; u < segU; u++)
                {
                    int i0 = v * stride + u;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            gourdStopper = new Mesh { name = "VFX3A_GourdStopper" };
            gourdStopper.SetVertices(verts);
            gourdStopper.SetUVs(0, uvs);
            gourdStopper.SetColors(cols);
            gourdStopper.SetTriangles(tris, 0);
            gourdStopper.RecalculateNormals();
            gourdStopper.RecalculateBounds();
            return gourdStopper;
        }

        /// <summary>束腰自然垂落的旧麻绳双股编结（G=1 麻绳材质，增强写实古器坠重感）。</summary>
        public static Mesh GetGourdBraidedCord()
        {
            if (gourdCord != null) return gourdCord;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            const int segLen = 22;
            const int segRad = 8;

            for (int strand = 0; strand < 2; strand++)
            {
                int baseIdx = verts.Count;
                float side = strand == 0 ? 1f : -1f;
                float len = strand == 0 ? 1.05f : 0.88f;

                for (int i = 0; i <= segLen; i++)
                {
                    float t = i / (float)segLen;
                    Vector3 c = new Vector3(
                        0.23f * side * (1f - t * 0.52f) + Mathf.Sin(t * 5.5f + strand * 2.1f) * 0.025f,
                        0.08f - t * len,
                        0.12f * (1f - t * 0.6f) + Mathf.Cos(t * 4.2f + strand) * 0.02f);

                    float radius = Mathf.Lerp(0.024f, 0.014f, t);
                    for (int j = 0; j <= segRad; j++)
                    {
                        float tj = j / (float)segRad;
                        float ang = tj * Mathf.PI * 2f;
                        Vector3 offset = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                        verts.Add(c + offset);
                        uvs.Add(new Vector2(tj, t * 4f));
                        cols.Add(new Color(0f, 1f, 0f, 1f));
                    }
                }

                int stride = segRad + 1;
                for (int i = 0; i < segLen; i++)
                {
                    for (int j = 0; j < segRad; j++)
                    {
                        int i0 = baseIdx + i * stride + j;
                        int i1 = i0 + 1;
                        int i2 = i0 + stride;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
                }
            }

            gourdCord = new Mesh { name = "VFX3A_GourdBraidedCord" };
            gourdCord.SetVertices(verts);
            gourdCord.SetUVs(0, uvs);
            gourdCord.SetColors(cols);
            gourdCord.SetTriangles(tris, 0);
            gourdCord.RecalculateNormals();
            gourdCord.RecalculateBounds();
            return gourdCord;
        }

        /// <summary>定身法缠绕敌人四肢与躯干的 3 条极细熔金缚丝（取代旧版几何牢笼柱）。</summary>
        public static Mesh GetBindingSpiralMesh()
        {
            if (bindingSpirals != null) return bindingSpirals;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            const int strands = 3;
            const int segs = 72;

            for (int s = 0; s < strands; s++)
            {
                int baseIdx = verts.Count;
                float phase = s * (Mathf.PI * 2f / strands);
                float turns = 1.65f + s * 0.25f;
                float halfWidth = 0.015f;

                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float ang = phase + t * turns * Mathf.PI * 2f;
                    // 贴合类人敌怪轮廓：脚踝收窄 -> 胸肩略宽 -> 颈部收窄
                    float bodyProfile = 0.34f + 0.16f * Mathf.Sin(t * Mathf.PI) + 0.04f * Mathf.Sin(t * 9f + s);
                    float y = Mathf.Lerp(-0.88f, 0.72f, t);

                    Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 center = radial * bodyProfile + Vector3.up * y;
                    Vector3 bitangent = Vector3.up * halfWidth;

                    float alpha = Mathf.Sin(t * Mathf.PI);
                    verts.Add(center - bitangent);
                    verts.Add(center + bitangent);
                    norms.Add(radial);
                    norms.Add(radial);
                    uvs.Add(new Vector2(t * 3f, 0f));
                    uvs.Add(new Vector2(t * 3f, 1f));
                    cols.Add(new Color(1f, 0.85f, 0.45f, alpha));
                    cols.Add(new Color(1f, 0.85f, 0.45f, alpha));
                }

                for (int i = 0; i < segs; i++)
                {
                    int i0 = baseIdx + i * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            bindingSpirals = new Mesh { name = "VFX3A_BindingSpirals" };
            bindingSpirals.SetVertices(verts);
            bindingSpirals.SetNormals(norms);
            bindingSpirals.SetUVs(0, uvs);
            bindingSpirals.SetColors(cols);
            bindingSpirals.SetTriangles(tris, 0);
            bindingSpirals.RecalculateBounds();
            return bindingSpirals;
        }

        /// <summary>
        /// 3A 齐天祥云 19 瓣 SDF 光滑融合雕塑 3D 体积筋斗云网格（V3 电影级蓬松积云拓扑）：
        /// - 采用多项式 Smooth-Min SDF 融合 19 簇错落有致的积云主瓣/云肩/卷云/S 型流线云尾，彻底告别光滑蛋形；
        /// - 叠加各向同性 3D FBM 菜花云絮微雕（零网格条纹）+ 真实云瓣凹谷 AO 烘焙至顶点色 G；
        /// - 顶冠中央柔平承托双足（+Y 紧贴靴底、绝不切穿小腿），Unity 左手系 100% 外向法线。
        /// </summary>
        public static Mesh GetSculptedNimbusCloudMesh()
        {
            if (sculptedNimbusCloud != null) return sculptedNimbusCloud;

            // 19 簇非对称蓬松积云椭球 (center, radius)：前首圆润云头 + 托足主云枕 + 丰盈双翼卷云 + 蜿蜒渐收彗尾
            Vector3[] lobeCenters =
            {
                // 中心托足三联积云枕
                new Vector3( 0.00f, -0.09f,  0.14f),
                new Vector3(-0.28f, -0.10f, -0.14f),
                new Vector3( 0.30f, -0.10f, -0.12f),
                // 前首祥云云头与颊瓣
                new Vector3( 0.04f, -0.08f,  0.62f),
                new Vector3(-0.42f, -0.07f,  0.42f),
                new Vector3( 0.46f, -0.08f,  0.34f),
                // 两侧丰盈翻卷积云翼
                new Vector3(-0.76f, -0.12f,  0.02f),
                new Vector3( 0.74f, -0.13f, -0.06f),
                new Vector3(-0.64f, -0.14f, -0.46f),
                new Vector3( 0.62f, -0.13f, -0.50f),
                // 顶侧细碎菜花点缀云朵（增添近景立体层次）
                new Vector3(-0.22f, -0.04f,  0.48f),
                new Vector3( 0.28f, -0.05f,  0.18f),
                new Vector3(-0.50f, -0.08f, -0.22f),
                new Vector3( 0.48f, -0.09f, -0.28f),
                // 蜿蜒渐收 S 型流线云尾
                new Vector3(-0.06f, -0.11f, -0.62f),
                new Vector3( 0.16f, -0.13f, -1.04f),
                new Vector3(-0.22f, -0.15f, -1.10f),
                new Vector3( 0.04f, -0.15f, -1.48f),
                // 底部饱满厚实积云腹
                new Vector3( 0.00f, -0.24f, -0.10f),
            };
            Vector3[] lobeRadii =
            {
                new Vector3(0.44f, 0.26f, 0.44f),
                new Vector3(0.40f, 0.25f, 0.40f),
                new Vector3(0.40f, 0.25f, 0.40f),
                new Vector3(0.38f, 0.27f, 0.38f),
                new Vector3(0.34f, 0.26f, 0.34f),
                new Vector3(0.33f, 0.24f, 0.33f),
                new Vector3(0.38f, 0.26f, 0.36f),
                new Vector3(0.36f, 0.25f, 0.36f),
                new Vector3(0.35f, 0.24f, 0.36f),
                new Vector3(0.34f, 0.24f, 0.35f),
                new Vector3(0.24f, 0.20f, 0.24f),
                new Vector3(0.24f, 0.19f, 0.24f),
                new Vector3(0.26f, 0.22f, 0.26f),
                new Vector3(0.25f, 0.21f, 0.25f),
                new Vector3(0.40f, 0.25f, 0.40f),
                new Vector3(0.33f, 0.21f, 0.36f),
                new Vector3(0.28f, 0.19f, 0.32f),
                new Vector3(0.24f, 0.16f, 0.30f),
                new Vector3(0.56f, 0.26f, 0.60f),
            };

            const int segU = 60;
            const int segV = 38;
            var verts = new List<Vector3>((segU + 1) * (segV + 1));
            var uvs = new List<Vector2>((segU + 1) * (segV + 1));
            var cols = new List<Color>((segU + 1) * (segV + 1));
            var tris = new List<int>(segU * segV * 6);

            Vector3 pivot = new Vector3(0f, -0.14f, -0.18f);

            for (int v = 0; v <= segV; v++)
            {
                float tv = v / (float)segV;
                float phi = (tv - 0.5f) * Mathf.PI;
                float cosPhi = Mathf.Cos(phi);
                float sinPhi = Mathf.Sin(phi);

                for (int u = 0; u <= segU; u++)
                {
                    float tu = u / (float)segU;
                    float theta = tu * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(theta) * cosPhi, sinPhi, Mathf.Sin(theta) * cosPhi);

                    // 光线从外向内步进 + 二分精确锁定 19 瓣 SDF 外轮廓零等值面（完整保留每一簇圆润凸瓣与柔和凹谷！）
                    float hitR = 0.25f;
                    float prevT = 2.25f;
                    float prevD = EvalNimbusCloudSdf(pivot + dir * prevT, lobeCenters, lobeRadii, out _);
                    for (int step = 1; step <= 28; step++)
                    {
                        float curT = Mathf.Lerp(2.25f, 0.12f, step / 28f);
                        float curD = EvalNimbusCloudSdf(pivot + dir * curT, lobeCenters, lobeRadii, out _);
                        if (curD <= 0f)
                        {
                            float lo = curT;
                            float hi = prevT;
                            for (int it = 0; it < 8; it++)
                            {
                                float mid = (lo + hi) * 0.5f;
                                if (EvalNimbusCloudSdf(pivot + dir * mid, lobeCenters, lobeRadii, out _) <= 0f)
                                    lo = mid;
                                else
                                    hi = mid;
                            }
                            hitR = (lo + hi) * 0.5f;
                            break;
                        }
                        prevT = curT;
                        prevD = curD;
                    }
                    if (prevD <= 0f && hitR <= 0.251f) hitR = prevT;

                    Vector3 pos = pivot + dir * hitR;
                    EvalNimbusCloudSdf(pos, lobeCenters, lobeRadii, out float creviceAo);

                    // 中央双足站立区柔平缓冲（保留周边翻涌蓬松云瓣，脚底清晰踩在云头顶面）
                    float footArea = Mathf.Clamp01(1f - Mathf.Sqrt(pos.x * pos.x + (pos.z - 0.08f) * (pos.z - 0.08f)) * 1.45f);
                    if (pos.y > 0.04f && footArea > 0.01f)
                        pos.y = Mathf.Lerp(pos.y, 0.04f + (pos.y - 0.04f) * 0.32f, footArea);

                    float crestHeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.44f, 0.12f, pos.y));
                    float tailWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, -1.72f, pos.z));
                    float tipSoft = Mathf.Lerp(1.0f, 0.44f, tailWeight * tailWeight);

                    verts.Add(pos);
                    uvs.Add(new Vector2(tu, tv));
                    cols.Add(new Color(crestHeight, creviceAo, tailWeight, tipSoft));
                }
            }

            int stride = segU + 1;
            for (int v = 0; v < segV; v++)
            {
                for (int u = 0; u < segU; u++)
                {
                    int i0 = v * stride + u;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    // Unity 左手系外向顺时针绕序：Cross(i2-i0, i1-i0) = Cross(+Y, +Z) = +X（100% 外法线）
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            sculptedNimbusCloud = new Mesh { name = "VFX3A_SculptedNimbusCloud" };
            sculptedNimbusCloud.SetVertices(verts);
            sculptedNimbusCloud.SetUVs(0, uvs);
            sculptedNimbusCloud.SetColors(cols);
            sculptedNimbusCloud.SetTriangles(tris, 0);
            sculptedNimbusCloud.RecalculateNormals();
            sculptedNimbusCloud.RecalculateBounds();
            return sculptedNimbusCloud;
        }

        static float SminPoly(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static float Hash31Cpu(float x, float y, float z)
        {
            float px = x * 0.1031f - Mathf.Floor(x * 0.1031f);
            float py = y * 0.1031f - Mathf.Floor(y * 0.1031f);
            float pz = z * 0.1031f - Mathf.Floor(z * 0.1031f);
            float d = px * (py + 33.33f) + py * (pz + 33.33f) + pz * (px + 33.33f);
            px += d; py += d; pz += d;
            float res = (px + py) * pz;
            return res - Mathf.Floor(res);
        }

        static float ValueNoise3DCpu(Vector3 p)
        {
            float ix = Mathf.Floor(p.x), iy = Mathf.Floor(p.y), iz = Mathf.Floor(p.z);
            float fx = p.x - ix, fy = p.y - iy, fz = p.z - iz;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);
            float uz = fz * fz * (3f - 2f * fz);

            float n000 = Hash31Cpu(ix, iy, iz);
            float n100 = Hash31Cpu(ix + 1f, iy, iz);
            float n010 = Hash31Cpu(ix, iy + 1f, iz);
            float n110 = Hash31Cpu(ix + 1f, iy + 1f, iz);
            float n001 = Hash31Cpu(ix, iy, iz + 1f);
            float n101 = Hash31Cpu(ix + 1f, iy, iz + 1f);
            float n011 = Hash31Cpu(ix, iy + 1f, iz + 1f);
            float n111 = Hash31Cpu(ix + 1f, iy + 1f, iz + 1f);

            float nx00 = Mathf.Lerp(n000, n100, ux);
            float nx10 = Mathf.Lerp(n010, n110, ux);
            float nx01 = Mathf.Lerp(n001, n101, ux);
            float nx11 = Mathf.Lerp(n011, n111, ux);
            float nxy0 = Mathf.Lerp(nx00, nx10, uy);
            float nxy1 = Mathf.Lerp(nx01, nx11, uy);
            return Mathf.Lerp(nxy0, nxy1, uz);
        }

        static float EvalNimbusCloudSdf(Vector3 p, Vector3[] centers, Vector3[] radii, out float creviceAo)
        {
            float dMin = 10f;
            float nearCount = 0f;
            for (int i = 0; i < centers.Length; i++)
            {
                Vector3 c = centers[i];
                Vector3 r = radii[i];
                float px = (p.x - c.x) / r.x;
                float py = (p.y - c.y) / r.y;
                float pz = (p.z - c.z) / r.z;
                float k0 = Mathf.Sqrt(px * px + py * py + pz * pz);
                float qx = px / r.x, qy = py / r.y, qz = pz / r.z;
                float k1 = Mathf.Sqrt(qx * qx + qy * qy + qz * qz) + 1e-5f;
                float d = k0 * (k0 - 1f) / k1;
                if (d < 0.28f)
                    nearCount += Mathf.Exp(-Mathf.Max(d, 0f) * 7.5f) * Mathf.Clamp01(1f - Mathf.Abs(d) * 3.5f);
                dMin = SminPoly(dMin, d, 0.11f);
            }

            // 各向同性 3D FBM 菜花云絮立体起伏（零网格条纹）
            Vector3 q = p * 2.4f + new Vector3(1.7f, 3.1f, 2.3f);
            float fbm = ValueNoise3DCpu(q) * 0.62f + ValueNoise3DCpu(q * 2.07f + new Vector3(11.3f, 7.1f, 5.7f)) * 0.38f;
            dMin -= (fbm - 0.5f) * 0.082f;
            creviceAo = Mathf.Clamp(1.18f - nearCount * 0.20f, 0.42f, 1.0f);
            return dMin;
        }

        /// <summary>
        /// V6 刚体精锻如意金箍棒网格（100% 笔直锻铁棒身 + 阶梯斜切古金套箍与清晰箍环，零橡胶波浪变形！）。
        /// </summary>
        public static Mesh GetSculptedRuyiStaffMesh()
        {
            if (sculptedRuyiStaff != null) return sculptedRuyiStaff;
            const int segU = 32;
            const int segV = 64;
            var verts = new List<Vector3>((segU + 1) * (segV + 1));
            var norms = new List<Vector3>((segU + 1) * (segV + 1));
            var uvs = new List<Vector2>((segU + 1) * (segV + 1));
            var cols = new List<Color>((segU + 1) * (segV + 1));
            var tris = new List<int>(segU * segV * 6);
            var ringRadii = new float[segV + 1];
            var ringGold = new float[segV + 1];

            for (int v = 0; v <= segV; v++)
            {
                float tv = v / (float)segV;
                float endDist = Mathf.Min(tv, 1f - tv);
                // V7 修长精锻比例（真实 1:38 齐天如意金箍棒纤长杆体，彻底告别粗短玩具棍！）
                float baseR = 0.024f;
                float isGold = 0f;

                if (endDist < 0.135f)
                {
                    isGold = 1f;
                    float e = endDist / 0.135f;
                    float rMul = 1.13f;
                    if (e < 0.05f)
                        rMul = Mathf.Lerp(0.32f, 1.12f, e / 0.05f);
                    else if (e >= 0.07f && e <= 0.14f)
                        rMul = 1.19f;
                    else if (e >= 0.24f && e <= 0.30f)
                        rMul = 1.18f;
                    else if (e >= 0.73f && e <= 0.79f)
                        rMul = 1.18f;
                    else if (e >= 0.91f && e <= 0.99f)
                        rMul = 1.21f;
                    baseR *= rMul;
                }
                else
                {
                    float midDist = Mathf.Abs(tv - 0.5f);
                    if (Mathf.Abs(midDist - 0.036f) < 0.006f)
                    {
                        isGold = 1f;
                        baseR *= 1.05f;
                    }
                }
                ringRadii[v] = baseR;
                ringGold[v] = isGold;
            }

            // V12 FIX: Compute exact welded analytical surface normals so u=0 and u=segU share identical normals (ZERO vertical UV-seam crease!)
            for (int v = 0; v <= segV; v++)
            {
                float tv = v / (float)segV;
                float baseR = ringRadii[v];
                float isGold = ringGold[v];
                int vPrev = v > 0 ? v - 1 : 0;
                int vNext = v < segV ? v + 1 : segV;
                float dtv = Mathf.Max((vNext - vPrev) / (float)segV, 1e-4f);
                float drdv = Mathf.Clamp((ringRadii[vNext] - ringRadii[vPrev]) / dtv, -2.5f, 2.5f);

                for (int u = 0; u <= segU; u++)
                {
                    float tu = u / (float)segU;
                    float ang = (u == segU) ? 0f : tu * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    verts.Add(new Vector3(ca * baseR, tv, sa * baseR));
                    norms.Add(new Vector3(ca, -drdv, sa).normalized);
                    uvs.Add(new Vector2(tu, tv));
                    cols.Add(new Color(isGold, 1f - isGold * 0.5f, tv, 1f));
                }
            }

            int stride = segU + 1;
            for (int v = 0; v < segV; v++)
            {
                for (int u = 0; u < segU; u++)
                {
                    int i0 = v * stride + u;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            sculptedRuyiStaff = new Mesh { name = "VFX3A_SculptedRuyiStaff" };
            sculptedRuyiStaff.SetVertices(verts);
            sculptedRuyiStaff.SetNormals(norms);
            sculptedRuyiStaff.SetUVs(0, uvs);
            sculptedRuyiStaff.SetColors(cols);
            sculptedRuyiStaff.SetTriangles(tris, 0);
            sculptedRuyiStaff.RecalculateBounds();
            return sculptedRuyiStaff;
        }

        /// <summary>
        /// V7 紧贴棒身（1.05x–1.35x 半径）错落升腾的 10 组非对称 Houdini 流体炎舌火片集群（彻底删除悬空 DNA 双螺旋面条管！）。
        /// </summary>
        public static Mesh GetRuyiHelicalFlameMesh()
        {
            if (ruyiHelicalFlames != null) return ruyiHelicalFlames;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            // 10 组紧贴棒身错落排布的非对称交叉火片（底部着地火势最盛，向上自然收细舔舐，color.r=随机翻页相位）
            const int sheetCount = 10;
            for (int i = 0; i < sheetCount; i++)
            {
                float t = i / (float)(sheetCount - 1);
                float yBase = Mathf.Lerp(0.01f, 0.76f, t);
                float sheetH = Mathf.Lerp(0.32f, 0.19f, t) * (0.85f + 0.28f * ((i * 7) % 3) * 0.5f);
                float sheetW = Mathf.Lerp(0.095f, 0.058f, t);
                float ang = i * 2.39996f; // 黄金角非对称环绕排布
                float radialOff = 0.024f * (1.05f + 0.25f * ((i * 5) % 3) * 0.5f);

                Vector3 radDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 tanDir = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                Vector3 root = radDir * radialOff + Vector3.up * yBase;
                // 略向外倾 14° 让炎舌从金属熔缝中自然腾起
                Vector3 upDir = (Vector3.up * 0.97f + radDir * 0.24f).normalized;

                float phase = (i * 0.37f) % 1f;
                float alpha = Mathf.Lerp(0.96f, 0.72f, t);

                // 每组双交叉薄片确保 360° 任意战斗视角都饱满立体
                for (int cross = 0; cross < 2; cross++)
                {
                    int baseIdx = verts.Count;
                    Vector3 sideAxis = cross == 0 ? tanDir : (tanDir * 0.5f + radDir * 0.866f).normalized;
                    Vector3 nrm = Vector3.Cross(sideAxis, upDir).normalized;
                    Vector3 b0 = root - sideAxis * (sheetW * 0.5f);
                    Vector3 b1 = root + sideAxis * (sheetW * 0.5f);
                    Vector3 t0 = root + upDir * sheetH - sideAxis * (sheetW * 0.62f);
                    Vector3 t1 = root + upDir * sheetH + sideAxis * (sheetW * 0.62f);

                    verts.Add(b0); verts.Add(b1); verts.Add(t0); verts.Add(t1);
                    norms.Add(nrm); norms.Add(nrm); norms.Add(nrm); norms.Add(nrm);
                    uvs.Add(new Vector2(0f, 0f));
                    uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(0f, 1f));
                    uvs.Add(new Vector2(1f, 1f));
                    Color c = new Color(phase, 1f, 1f, alpha);
                    cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);

                    tris.Add(baseIdx + 0); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                    tris.Add(baseIdx + 1); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
                }
            }

            ruyiHelicalFlames = new Mesh { name = "VFX3A_RuyiSurfacePyroSheets" };
            ruyiHelicalFlames.SetVertices(verts);
            ruyiHelicalFlames.SetNormals(norms);
            ruyiHelicalFlames.SetUVs(0, uvs);
            ruyiHelicalFlames.SetColors(cols);
            ruyiHelicalFlames.SetTriangles(tris, 0);
            ruyiHelicalFlames.RecalculateBounds();
            return ruyiHelicalFlames;
        }

        /// <summary>
        /// V6 书法流气感非对称仙风金丝网格（从云肩与云翼紊流中自然舒展飘散，双端平滑收尖归零，零90度发卡折弯与对称双螺旋辫！）。
        /// </summary>
        public static Mesh GetCloudGoldTendrilMesh()
        {
            if (cloudGoldTendrils != null) return cloudGoldTendrils;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            // 4 条非对称、舒展修长的流气流丝参数：(起始X, 偏移漂移X, 弧高Y, 起始Z, 终末Z, 丝带半宽)
            float[,] specs =
            {
                {  0.22f,  0.58f,  0.22f,  0.42f, -2.25f, 0.048f },
                { -0.26f, -0.64f,  0.16f,  0.28f, -2.55f, 0.044f },
                {  0.08f, -0.34f,  0.28f,  0.12f, -1.95f, 0.036f },
                { -0.14f,  0.42f,  0.10f, -0.18f, -2.85f, 0.040f }
            };

            const int segs = 56;
            for (int s = 0; s < 4; s++)
            {
                int baseIdx = verts.Count;
                float x0 = specs[s, 0], xDrift = specs[s, 1], yArch = specs[s, 2];
                float z0 = specs[s, 3], z1 = specs[s, 4], baseWidth = specs[s, 5];

                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    // 舒展非对称三次缓流曲线（绝无生硬正弦折返发卡弯！）
                    float sweep = Mathf.Sin(t * Mathf.PI * 0.85f + s * 0.65f);
                    float x = x0 + xDrift * Mathf.Pow(t, 0.78f) + Mathf.Sin(t * 4.2f + s * 1.9f) * 0.14f * t;
                    float y = -0.12f + yArch * Mathf.Sin(t * Mathf.PI * 0.92f) - t * 0.12f;
                    float z = Mathf.Lerp(z0, z1, Mathf.Pow(t, 1.06f));

                    Vector3 center = new Vector3(x, y, z);
                    Vector3 upRibbon = new Vector3(-sweep * 0.28f, 0.94f, 0.12f).normalized;
                    float taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 1.25f);
                    float width = baseWidth * taper;
                    float alpha = taper * (1f - t * 0.35f);

                    verts.Add(center - upRibbon * width);
                    verts.Add(center + upRibbon * width);
                    norms.Add(Vector3.up);
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(t, 0f));
                    uvs.Add(new Vector2(t, 1f));
                    cols.Add(new Color(1.0f, 0.88f, 0.54f, alpha));
                    cols.Add(new Color(1.0f, 0.95f, 0.76f, alpha));
                }

                for (int i = 0; i < segs; i++)
                {
                    int i0 = baseIdx + i * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            cloudGoldTendrils = new Mesh { name = "VFX3A_CloudGoldTendrils" };
            cloudGoldTendrils.SetVertices(verts);
            cloudGoldTendrils.SetNormals(norms);
            cloudGoldTendrils.SetUVs(0, uvs);
            cloudGoldTendrils.SetColors(cols);
            cloudGoldTendrils.SetTriangles(tris, 0);
            cloudGoldTendrils.RecalculateBounds();
            return cloudGoldTendrils;
        }
    }
}
