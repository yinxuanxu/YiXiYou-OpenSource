using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng
{
    /// <summary>
    /// 3A 黑神话「聚形散气 / 完美闪避」全身金烟虚影残像：
    /// 烘焙当前蒙皮网格后，优先启用 URP 14 VFX3A_SpiritAfterimage Shader（暗墨中空烟雾 + 炽金菲涅尔轮廓 + 自下而上熔金火星消散），
    /// 缺失时自动回退至半透明粒子材质，并确保 100% 释放临时网格与材质零泄漏。
    /// </summary>
    public class Afterimage : MonoBehaviour
    {
        public static void Spawn(SkinnedMeshRenderer smr, Color color, float life = 0.38f)
        {
            if (smr == null || smr.sharedMesh == null) return;

            Mesh baked = new Mesh();
            smr.BakeMesh(baked, true);
            baked.name = "AfterimageMesh";

            var go = new GameObject("Afterimage");
            go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            go.transform.localScale = Vector3.one;
            AttachSpiritVisual(go, baked, color, life);
        }

        /// <summary>将分体角色的多块主体 SkinnedMeshRenderer 烘焙为单张全身轮廓残影（单 DrawCall、零泄漏）。</summary>
        public static void SpawnComposite(Transform root, List<SkinnedMeshRenderer> smrs, Color color, float life = 0.38f)
        {
            if (root == null || smrs == null || smrs.Count == 0) return;
            if (smrs.Count == 1)
            {
                Spawn(smrs[0], color, life);
                return;
            }

            Vector3 originPos = root.position;
            Quaternion originRot = root.rotation;
            Matrix4x4 invOrigin = Matrix4x4.TRS(originPos, originRot, Vector3.one).inverse;

            var tempMeshes = new List<Mesh>(smrs.Count);
            var combines = new List<CombineInstance>(smrs.Count);
            int totalVerts = 0;

            for (int i = 0; i < smrs.Count; i++)
            {
                var smr = smrs[i];
                if (smr == null || smr.sharedMesh == null) continue;
                var tmp = new Mesh();
                smr.BakeMesh(tmp, true);
                if (tmp.vertexCount <= 0)
                {
                    Destroy(tmp);
                    continue;
                }
                totalVerts += tmp.vertexCount;
                tempMeshes.Add(tmp);
                Matrix4x4 smrWorldNoScale = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                combines.Add(new CombineInstance
                {
                    mesh = tmp,
                    transform = invOrigin * smrWorldNoScale
                });
            }

            if (combines.Count == 0) return;

            var baked = new Mesh
            {
                name = "AfterimageCompositeMesh",
                indexFormat = totalVerts > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            baked.CombineMeshes(combines.ToArray(), mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);

            for (int i = 0; i < tempMeshes.Count; i++)
                Destroy(tempMeshes[i]);

            var go = new GameObject("Afterimage");
            go.transform.SetPositionAndRotation(originPos, originRot);
            go.transform.localScale = Vector3.one;
            AttachSpiritVisual(go, baked, color, life);
        }

        static void AttachSpiritVisual(GameObject go, Mesh baked, Color color, float life)
        {
            go.AddComponent<MeshFilter>().sharedMesh = baked;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Material spiritMat = Vfx3AEffectsRuntime.CreateSpiritAfterimageMaterial(color);
            if (spiritMat != null)
            {
                mr.sharedMaterial = spiritMat;
                var anim = go.AddComponent<Vfx3ASpiritAfterimageAnim>();
                anim.spiritMat = spiritMat;
                anim.bakedMesh = baked;
                anim.duration = Mathf.Max(0.28f, life);
                Vector3 dodgeWind = (-go.transform.forward + Vector3.up * 0.48f + go.transform.right * 0.26f).normalized;
                anim.windDirWS = dodgeWind;
                anim.driftVelocity = dodgeWind * 0.30f;
                anim.ApplyWindDirection();
                Vfx3AEffectsRuntime.SpawnSpiritDodgeAuraBurst(go.transform.position);
            }
            else
            {
                // V15 FIX: Use sharedMaterial + Vfx3ASpiritAfterimageAnim (ZERO AutoDestroy r.material clone leak — both mat & bakedMesh destroyed cleanly in OnDestroy!)
                var mat = RuntimeMaterials.CreateUrpParticleMaterial(color, additive: false);
                Vfx.ApplyColor(mat, color);
                mr.sharedMaterial = mat;
                var anim = go.AddComponent<Vfx3ASpiritAfterimageAnim>();
                anim.spiritMat = mat;
                anim.bakedMesh = baked;
                anim.duration = Mathf.Max(0.28f, life);
                anim.driftVelocity = Vector3.up * 0.12f;
                anim.fallbackBaseColor = color;
            }
        }
    }
}
