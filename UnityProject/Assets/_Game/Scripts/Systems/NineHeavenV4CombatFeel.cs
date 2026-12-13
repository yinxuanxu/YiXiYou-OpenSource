using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 级重砸实感演出池（NineHeavenV4ImpactFx）：
    /// - 实体 3D 碎石/青铜碎片飞溅（抛物线重力+地面弹跳，1.4s 回收）；
    /// - 地面龟裂焦痕贴花（程序化裂纹图，4.5s 自然淡出，最多 8 张池化零泄漏）；
    /// - 贴地扩散烟尘环 + 距离衰减镜头微震（14m 内可感沉重 Boss 压迫感）。
    /// </summary>
    public static class NineHeavenV4ImpactFx
    {
        static Mesh shardMesh;
        static Material stoneShardMat, metalShardMat, crackDecalMat, dustPuffMat;
        static Texture2D crackTex, dustPuffTex;
        static readonly Queue<GameObject> activeDecals = new Queue<GameObject>();
        const int MaxActiveDecals = 8;

        public static void TriggerHeavyGroundSlam(Vector3 worldPos, float radiusMeters, float power01, Color accentColor)
        {
            Vector3 groundNormal = Vector3.up;
            if (NineHeavenV4VisualBridge.TrySampleGroundWithNormal(worldPos, null, out float gy, out Vector3 gn))
            {
                worldPos.y = gy;
                groundNormal = Vector3.Dot(gn, Vector3.up) > 0.65f ? gn : Vector3.up;
            }

            if (NineHeavenV4VfxAAA.Available)
            {
                // 3A 分层冲击：闪光+点光源 / 冲击环+热浪扭曲 / 体积尘浪+尘柱 / 碎岩+砂砾+尘尾 / 火星 / 坑心灼光+尘霾
                NineHeavenV4VfxAAA.SpawnGroundImpact(worldPos, radiusMeters, power01, accentColor);
                SpawnGroundCrackDecal(worldPos + groundNormal * 0.018f, radiusMeters * 1.15f, accentColor, groundNormal);
            }
            else
            {
                int shardCount = Mathf.Clamp(Mathf.RoundToInt(7 + power01 * 9f), 6, 16);
                SpawnFlyingDebris(worldPos + groundNormal * 0.12f, shardCount, Mathf.Lerp(0.09f, 0.22f, power01), isMetal: false);
                SpawnGroundCrackDecal(worldPos + groundNormal * 0.018f, radiusMeters * 1.15f, accentColor, groundNormal);
                SpawnDustWave(worldPos + groundNormal * 0.18f, radiusMeters, accentColor);
                SpawnDustPlumes(worldPos + groundNormal * 0.15f, radiusMeters, power01, accentColor);
            }
            TriggerMicroCameraShake(worldPos, power01);

            // 音画+顿帧闭环：距离衰减真实重砸 WAV + 近身 9m 内触发 CombatFeelJuice 轻顿帧与 URP 瞬态冲击后处理！
            if (Application.isPlaying)
            {
                float dist = DistanceToListener(worldPos);
                if (dist < 32f)
                {
                    float atten = 1f - Mathf.Clamp01(dist / 32f);
                    string clip = power01 >= 0.82f ? "CombatAudio/FireDemonLand" : "CombatAudio/StaffSmashImpact";
                    float pitch = Mathf.Lerp(1.06f, 0.76f, power01) + UnityEngine.Random.Range(-0.04f, 0.04f);
                    NineHeavenAudioDirector.EnsureExists()?.PlayOneShot(clip, Mathf.Clamp(0.45f + power01 * 0.45f, 0.25f, 0.95f) * atten, pitch);
                }
                if (dist < 10.5f && power01 >= 0.65f)
                {
                    Vfx3AImpactPostFx.EnsureExists();
                    float near = 1f - Mathf.Clamp01(dist / 10.5f);
                    CombatFeelJuice.TriggerDataDriven(0.032f * near * power01, 0.28f * near * power01, Vector3.down);
                }
            }
        }

        public static void SpawnFootstepDust(Vector3 footPosWS, float scaleMeters)
        {
            if (!Application.isPlaying) return;
            if (NineHeavenV4VfxAAA.Available)
            {
                NineHeavenV4VfxAAA.EmitFootDust(footPosWS, scaleMeters);
                return;
            }
            EnsureAssets();
            SpawnSingleDustPuff(footPosWS + Vector3.up * 0.08f, Vector3.up * 0.55f + UnityEngine.Random.insideUnitSphere * 0.45f, scaleMeters, 0.55f, new Color(0.68f, 0.64f, 0.58f, 0.42f));
        }

        static void SpawnDustPlumes(Vector3 origin, float radiusMeters, float power01, Color accentColor)
        {
            if (!Application.isPlaying) return;
            EnsureAssets();
            int puffs = Mathf.Clamp(Mathf.RoundToInt(4 + power01 * 5f), 4, 9);
            Color baseCol = Color.Lerp(new Color(0.68f, 0.64f, 0.56f, 0.52f), new Color(accentColor.r, accentColor.g, accentColor.b, 0.45f), 0.22f);
            for (int i = 0; i < puffs; i++)
            {
                float ang = (i / (float)puffs) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.3f, 0.3f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 pos = origin + dir * (radiusMeters * UnityEngine.Random.Range(0.18f, 0.50f));
                Vector3 vel = dir * UnityEngine.Random.Range(1.4f, 3.2f) + Vector3.up * UnityEngine.Random.Range(1.1f, 2.5f);
                SpawnSingleDustPuff(pos, vel, Mathf.Lerp(0.45f, 1.25f, power01), UnityEngine.Random.Range(0.65f, 1.05f), baseCol);
            }
        }

        static void SpawnSingleDustPuff(Vector3 pos, Vector3 vel, float startScale, float life, Color tint)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "AAA_DustPlume";
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * startScale;

            var mr = go.GetComponent<MeshRenderer>();
            var mat = new Material(dustPuffMat);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var m = go.AddComponent<NineHeavenV4DustPuffMotion>();
            m.velocity = vel;
            m.mat = mat;
            m.startColor = tint;
            m.startScale = startScale;
            m.lifetime = life;
        }

        static float DistanceToListener(Vector3 pos)
        {
            var cam = Camera.main;
            return cam != null ? Vector3.Distance(cam.transform.position, pos) : 0f;
        }

        public static void SpawnFlyingDebris(Vector3 origin, int count, float baseScale, bool isMetal)
        {
            EnsureAssets();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("AAA_DebrisShard");
                go.transform.position = origin + new Vector3(
                    UnityEngine.Random.Range(-0.4f, 0.4f),
                    UnityEngine.Random.Range(0.0f, 0.25f),
                    UnityEngine.Random.Range(-0.4f, 0.4f));
                go.transform.rotation = UnityEngine.Random.rotation;
                float s = baseScale * UnityEngine.Random.Range(0.55f, 1.45f);
                go.transform.localScale = new Vector3(s * UnityEngine.Random.Range(0.7f, 1.3f), s * UnityEngine.Random.Range(0.5f, 1.1f), s);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = shardMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = isMetal ? metalShardMat : stoneShardMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var body = go.AddComponent<NineHeavenV4DebrisShardMotion>();
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.3f, 0.3f);
                float hSpd = UnityEngine.Random.Range(2.4f, 6.8f);
                body.velocity = new Vector3(Mathf.Cos(ang) * hSpd, UnityEngine.Random.Range(3.6f, 8.2f), Mathf.Sin(ang) * hSpd);
                body.angVel = UnityEngine.Random.insideUnitSphere * 420f;
                body.floorY = origin.y - 0.10f;
                body.lifetime = UnityEngine.Random.Range(0.95f, 1.55f);
            }
        }

        public static GameObject SpawnPreviewImpactCluster(Vector3 origin, float radiusMeters, Color accentColor, bool includeMetalShards = false, float previewTime = 0.2f)
        {
            EnsureAssets();
            if (NineHeavenV4VfxAAA.Available)
            {
                var holder = new GameObject("AAA_PreviewImpactCluster");
                holder.transform.position = origin;
                var fx = NineHeavenV4VfxAAA.SpawnGroundImpact(origin, radiusMeters, 0.9f, accentColor, preview: true, seed: 20261206);
                if (fx != null)
                {
                    fx.transform.SetParent(holder.transform, true);
                    NineHeavenV4VfxAAA.PreviewSimulate(fx, previewTime);
                }
                if (includeMetalShards)
                {
                    var mb = NineHeavenV4VfxAAA.SpawnMetalBurst(origin + Vector3.up * 1.1f, accentColor, preview: true);
                    if (mb != null) { mb.transform.SetParent(holder.transform, true); NineHeavenV4VfxAAA.PreviewSimulate(mb, previewTime * 0.6f); }
                }
                var pd = GameObject.CreatePrimitive(PrimitiveType.Quad);
                pd.name = "PreviewCrackDecal";
                var pcol0 = pd.GetComponent<Collider>();
                if (pcol0 != null) UnityEngine.Object.DestroyImmediate(pcol0);
                pd.transform.SetParent(holder.transform, false);
                pd.transform.localPosition = new Vector3(0f, 0.025f, 0f);
                pd.transform.localRotation = Quaternion.Euler(90f, 22f, 0f);
                pd.transform.localScale = new Vector3(radiusMeters * 1.65f, radiusMeters * 1.65f, 1f);
                Material pdm;
                if (NineHeavenV4VfxAAA.GroundCrackAvailable)
                {
                    float emberHeat = Mathf.Lerp(0.75f, 0.14f, Mathf.Clamp01(previewTime / 1.1f));
                    pdm = NineHeavenV4VfxAAA.CreateGroundCrackMaterial(accentColor, emberHeat);
                }
                else
                {
                    pdm = new Material(crackDecalMat);
                    if (pdm.HasProperty("_Color")) pdm.SetColor("_Color", Color.Lerp(new Color(0.55f, 0.52f, 0.48f, 1f), accentColor, 0.30f));
                    if (pdm.HasProperty("_AlphaBoost")) pdm.SetFloat("_AlphaBoost", 1.25f);
                }
                var pdr = pd.GetComponent<MeshRenderer>();
                pdr.sharedMaterial = pdm;
                pdr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return holder;
            }
            var root = new GameObject("AAA_PreviewImpactCluster");
            root.transform.position = origin;

            // 1. 地面焦黑+裂纹流光贴花
            var decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
            decal.name = "PreviewCrackDecal";
            var col = decal.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            decal.transform.SetParent(root.transform, false);
            decal.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            decal.transform.localRotation = Quaternion.Euler(90f, 22f, 0f);
            decal.transform.localScale = new Vector3(radiusMeters * 1.45f, radiusMeters * 1.45f, 1f);
            var dmr = decal.GetComponent<MeshRenderer>();
            var dmat = new Material(crackDecalMat);
            if (dmat.HasProperty("_Color")) dmat.SetColor("_Color", Color.Lerp(Color.white, accentColor, 0.55f));
            if (dmat.HasProperty("_AlphaBoost")) dmat.SetFloat("_AlphaBoost", 1.55f);
            dmr.sharedMaterial = dmat;
            dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dmr.receiveShadows = false;

            // 2. 滞空炸裂 3D 碎石 / 青铜断片群（静止瞬间展现实体飞溅立体感）
            var rng = new System.Random(2026);
            int count = includeMetalShards ? 18 : 14;
            for (int i = 0; i < count; i++)
            {
                var sh = new GameObject($"Shard_{i}");
                sh.transform.SetParent(root.transform, false);
                float ang = (i / (float)count) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.35f;
                float r = radiusMeters * (0.18f + (float)rng.NextDouble() * 0.55f);
                float y = 0.25f + (float)rng.NextDouble() * (radiusMeters * 0.72f);
                sh.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                sh.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f);
                float s = (0.11f + (float)rng.NextDouble() * 0.14f) * Mathf.Clamp(radiusMeters * 0.42f, 0.75f, 1.45f);
                sh.transform.localScale = new Vector3(s * 1.15f, s * 0.72f, s);
                sh.AddComponent<MeshFilter>().sharedMesh = shardMesh;
                var smr = sh.AddComponent<MeshRenderer>();
                bool metal = includeMetalShards && (i % 3 == 0);
                smr.sharedMaterial = metal ? metalShardMat : stoneShardMat;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 3. 贴地翻涌尘烟云团（立体包围冲击坑，显著增强沉重打击层次！）
            Color smokeTint = Color.Lerp(new Color(0.72f, 0.68f, 0.60f, 0.44f), new Color(accentColor.r, accentColor.g, accentColor.b, 0.36f), 0.25f);
            for (int p = 0; p < 6; p++)
            {
                float ang = (p / 6f) * Mathf.PI * 2f + 0.3f;
                var puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
                puff.name = $"PreviewDustPuff_{p}";
                var pcol = puff.GetComponent<Collider>();
                if (pcol != null) UnityEngine.Object.DestroyImmediate(pcol);
                puff.transform.SetParent(root.transform, false);
                float pr = radiusMeters * (0.28f + (p % 2) * 0.22f);
                puff.transform.localPosition = new Vector3(Mathf.Cos(ang) * pr, 0.36f + (p % 3) * 0.18f, Mathf.Sin(ang) * pr);
                puff.transform.localRotation = Quaternion.Euler(0f, -15f + p * 18f, 0f);
                float ps = radiusMeters * (0.46f + (p % 2) * 0.18f);
                puff.transform.localScale = new Vector3(ps, ps * 0.78f, 1f);
                var pmr = puff.GetComponent<MeshRenderer>();
                var pmat = new Material(dustPuffMat);
                if (pmat.HasProperty("_Color")) pmat.SetColor("_Color", smokeTint);
                pmr.sharedMaterial = pmat;
                pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pmr.receiveShadows = false;
            }
            return root;
        }

        public static void SpawnGroundCrackDecal(Vector3 pos, float diameter, Color glowTint, Vector3? surfaceNormal = null)
        {
            EnsureAssets();
            while (activeDecals.Count >= MaxActiveDecals)
            {
                var old = activeDecals.Dequeue();
                if (old != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(old);
                    else UnityEngine.Object.DestroyImmediate(old);
                }
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "AAA_GroundCrackDecal";
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
            Vector3 nrm = surfaceNormal.HasValue && surfaceNormal.Value.sqrMagnitude > 0.01f
                ? surfaceNormal.Value.normalized : Vector3.up;
            go.transform.position = pos;
            // 严格贴合石阶/斜坡地表法线，0 浮空、0 斜坡穿边！
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, nrm) * Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            go.transform.localScale = new Vector3(diameter, diameter, 1f);

            var mr = go.GetComponent<MeshRenderer>();
            Material mat;
            if (NineHeavenV4VfxAAA.GroundCrackAvailable)
            {
                mat = NineHeavenV4VfxAAA.CreateGroundCrackMaterial(glowTint, 0.65f);
            }
            else
            {
                mat = new Material(crackDecalMat);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.Lerp(new Color(0.55f, 0.52f, 0.48f, 1f), glowTint, 0.30f));
                if (mat.HasProperty("_AlphaBoost")) mat.SetFloat("_AlphaBoost", 1.25f);
            }
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var fader = go.AddComponent<NineHeavenV4DecalFadeOut>();
            fader.mat = mat;
            fader.duration = 4.2f;
            activeDecals.Enqueue(go);
        }

        static void SpawnDustWave(Vector3 origin, float radius, Color accent)
        {
            Vfx.RingBurst(origin, Mathf.Max(0.4f, radius * 0.25f), radius * 1.45f, Color.Lerp(new Color(0.76f, 0.72f, 0.64f, 0.72f), accent, 0.35f), 0.52f, true);
            Vfx.HitSpark(origin + Vector3.up * 0.25f, accent, 14, 3.8f);
        }

        public static void TriggerMicroCameraShake(Vector3 impactPos, float power01)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float dist = Vector3.Distance(cam.transform.position, impactPos);
            if (dist > 22f) return;
            float falloff = 1f - Mathf.Clamp01(dist / 22f);
            var shaker = cam.GetComponent<NineHeavenV4MicroShakeDriver>() ?? cam.gameObject.AddComponent<NineHeavenV4MicroShakeDriver>();
            shaker.AddTrauma(power01 * falloff * 0.32f);
        }

        static void EnsureAssets()
        {
            if (shardMesh == null)
            {
                // 硬边多面体花岗岩碎块（24 独立平直面顶点，光照棱角锐利绝不发黑发糊！）
                shardMesh = new Mesh { name = "AAA_RockShard" };
                Vector3[] p =
                {
                    new Vector3(0.04f, 0.56f, -0.02f),
                    new Vector3(0.50f, 0.10f, 0.28f),
                    new Vector3(-0.20f, 0.18f, 0.54f),
                    new Vector3(-0.52f, 0.06f, -0.16f),
                    new Vector3(0.16f, 0.14f, -0.50f),
                    new Vector3(-0.04f, -0.46f, 0.06f),
                };
                int[] idx = { 0,1,2, 0,2,3, 0,3,4, 0,4,1, 5,2,1, 5,3,2, 5,4,3, 5,1,4 };
                var fVerts = new Vector3[idx.Length];
                var fTris = new int[idx.Length];
                for (int i = 0; i < idx.Length; i++) { fVerts[i] = p[idx[i]]; fTris[i] = i; }
                shardMesh.vertices = fVerts;
                shardMesh.triangles = fTris;
                shardMesh.RecalculateNormals();
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (stoneShardMat == null)
            {
                stoneShardMat = new Material(lit);
                if (stoneShardMat.HasProperty("_BaseColor")) stoneShardMat.SetColor("_BaseColor", new Color(0.50f, 0.47f, 0.42f, 1f));
                if (stoneShardMat.HasProperty("_Smoothness")) stoneShardMat.SetFloat("_Smoothness", 0.22f);
            }
            if (metalShardMat == null)
            {
                metalShardMat = new Material(lit);
                if (metalShardMat.HasProperty("_BaseColor")) metalShardMat.SetColor("_BaseColor", new Color(0.78f, 0.62f, 0.30f, 1f));
                if (metalShardMat.HasProperty("_Metallic")) metalShardMat.SetFloat("_Metallic", 0.78f);
                if (metalShardMat.HasProperty("_Smoothness")) metalShardMat.SetFloat("_Smoothness", 0.62f);
                if (metalShardMat.HasProperty("_EmissionColor")) { metalShardMat.SetColor("_EmissionColor", new Color(0.62f, 0.32f, 0.08f)); metalShardMat.EnableKeyword("_EMISSION"); }
            }
            if (crackTex == null)
            {
                int S = 256;
                crackTex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[S * S];
                // 9 条不规则折线岩缝主臂（真实花岗岩碎裂折角，非均匀风车花纹！）
                float[] armAngles = { 0.12f, 0.84f, 1.51f, 2.28f, 2.94f, 3.68f, 4.41f, 5.18f, 5.82f };
                float[] armReach  = { 0.92f, 0.78f, 0.95f, 0.82f, 0.88f, 0.94f, 0.74f, 0.90f, 0.80f };
                float[] armKink   = { 0.22f, -0.19f, 0.16f, -0.24f, 0.20f, -0.17f, 0.25f, -0.15f, 0.18f };
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x / (float)(S - 1)) * 2f - 1f;
                    float v = (y / (float)(S - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    if (ang < 0f) ang += Mathf.PI * 2f;

                    float crack = 0f;
                    for (int a = 0; a < armAngles.Length; a++)
                    {
                        if (r > armReach[a]) continue;
                        // 分段折线抖动（锯齿折角）
                        float seg = Mathf.Floor(r * 6f);
                        float zig = ((seg % 2f == 0f) ? 1f : -1f) * armKink[a] * (r * 0.45f)
                                  + Mathf.Sin(r * 19f + a * 2.1f) * 0.045f;
                        float targetA = armAngles[a] + zig;
                        float dA = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, targetA * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                        float arcDist = dA * Mathf.Max(r, 0.08f);
                        float halfW = Mathf.Lerp(0.036f, 0.008f, r / armReach[a]);
                        float line = Mathf.Clamp01(1f - arcDist / halfW);
                        crack = Mathf.Max(crack, line * line);

                        // 在 r = 0.42 处分叉出次级裂纹
                        if (r > 0.36f && r < armReach[a] * 0.92f)
                        {
                            float branchA = armAngles[a] + (a % 2 == 0 ? 0.36f : -0.34f) * ((r - 0.36f) * 2.2f);
                            float dB = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, branchA * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                            float bLine = Mathf.Clamp01(1f - (dB * r) / 0.014f);
                            crack = Mathf.Max(crack, bLine * bLine * 0.72f);
                        }
                    }

                    // 中心深炭焦坑 + 双层不规则塌陷碎石环 + 极锐利炽热岩缝（黑神话/艾尔登法环风格：炭黑重对比+窄缝灼光！）
                    float ringNoise = Mathf.Sin(ang * 5f) * 0.048f + Mathf.Cos(ang * 9f) * 0.028f;
                    float ring1 = Mathf.Exp(-Mathf.Pow((r - (0.38f + ringNoise)) * 16f, 2f)) * 0.78f;
                    float ring2 = Mathf.Exp(-Mathf.Pow((r - (0.66f - ringNoise * 0.7f)) * 20f, 2f)) * 0.45f;
                    float crater = Mathf.Exp(-r * r * 4.8f) * 0.92f;
                    float fade = 1f - Mathf.SmoothStep(0.72f, 0.98f, r);

                    // 只有极细的岩缝深槽闪出高温灼金/青光，其余整个弹坑表面为厚重炭黑碎岩，彻底拒绝塑料发光圆盘！
                    float hotVein = Mathf.Clamp01(Mathf.Pow(crack, 2.2f) * Mathf.Exp(-r * r * 2.6f) * 1.45f);
                    Color darkChar = new Color(0.035f, 0.032f, 0.030f, 1f);
                    Color hotCrack = new Color(1.0f, 0.88f, 0.58f, 1f);
                    Color rgb = Color.Lerp(darkChar, hotCrack, hotVein);
                    float alpha = Mathf.Clamp01((crack * 0.98f + ring1 * 0.76f + ring2 * 0.52f + crater * 0.86f) * fade);
                    px[y * S + x] = new Color(rgb.r, rgb.g, rgb.b, alpha);
                }
                crackTex.SetPixels(px); crackTex.Apply();
            }
            if (crackDecalMat == null)
            {
                Shader sh = Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Sprites/Default");
                crackDecalMat = new Material(sh) { mainTexture = crackTex };
            }
            if (dustPuffTex == null)
            {
                int S = 64;
                dustPuffTex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x / (float)(S - 1)) * 2f - 1f;
                    float v = (y / (float)(S - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    // 彻底无方边径向高斯雾化（r > 0.85 严格归零，绝不出现方形边界！）
                    float edgeFade = 1f - Mathf.SmoothStep(0.15f, 0.85f, r);
                    float n = 0.80f + 0.20f * Mathf.Sin(u * 4.8f + v * 3.9f) * Mathf.Cos(v * 5.7f - u * 3.4f);
                    float a = edgeFade * edgeFade * n * 0.82f;
                    px[y * S + x] = new Color(1f, 0.97f, 0.92f, a);
                }
                dustPuffTex.SetPixels(px); dustPuffTex.Apply();
            }
            if (dustPuffMat == null)
            {
                Shader sh = Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Sprites/Default");
                dustPuffMat = new Material(sh) { mainTexture = dustPuffTex };
                if (dustPuffMat.HasProperty("_AlphaBoost")) dustPuffMat.SetFloat("_AlphaBoost", 1.15f);
            }
        }

    }
}
