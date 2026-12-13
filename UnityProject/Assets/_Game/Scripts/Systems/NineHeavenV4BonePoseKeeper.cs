using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 共享零 GC 骨骼基准姿态保护器（独立 .cs 文件确保 Windows 打包 Standalone Build 中 100% 注册 MonoScript 与 [DefaultExecutionOrder(-50)]！）：
    /// - 运行于 Update(-50)，严格早于 Animator 求值；
    /// - 任一后处理脚本（AnimDriver / NpcProps / LivingIK）在 LateUpdate 对骨骼施加叠加旋转/位移前调用 RecordBeforeModify(bone)，
    ///   仅在本帧首次触碰该骨骼时记录 Animator 刚求值完的干净 localPosition/localRotation；
    /// - 下一帧 Update() 自动把所有被修改过的骨骼无损归位回该基准值：
    ///   1) 若本帧 Animator 正常驱动该骨骼：紧接着运行的 Animator 会覆写最新动画帧（动画 100% 完整保留，且多层后处理无缝叠加）；
    ///   2) 若该骨骼无动画曲线、被剔除、或 Time.timeScale==0（对话/顿帧暂停）：骨骼保持干净基准姿势，彻底杜绝头部 180° 倒翻或 540°+/s 螺旋桨狂转！
    /// - 附带 ClampRotationDeviation 硬角限幅：任何情况下头部/颈部相对动画干净姿态绝不允许偏离超过安全解剖上限！
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class NineHeavenV4BonePoseKeeper : MonoBehaviour
    {
        struct BoneSnapshot
        {
            public Transform bone;
            public Vector3 preLocalPos;
            public Quaternion preLocalRot;
            public int lastCapturedFrame;
            public bool dirty;
        }

        readonly List<BoneSnapshot> entries = new List<BoneSnapshot>(16);
        readonly Dictionary<Transform, int> indexByBone = new Dictionary<Transform, int>(16);
        int lastRestoredFrame = -1;

        public static NineHeavenV4BonePoseKeeper GetOrAdd(Transform visualRoot)
        {
            if (visualRoot == null) return null;
            var k = visualRoot.GetComponent<NineHeavenV4BonePoseKeeper>();
            if (k == null) k = visualRoot.gameObject.AddComponent<NineHeavenV4BonePoseKeeper>();
            return k;
        }

        public bool RecordBeforeModify(Transform bone)
        {
            if (bone == null || !Application.isPlaying) return false;
            int f = Time.frameCount;
            if (indexByBone.TryGetValue(bone, out int idx))
            {
                var e = entries[idx];
                if (e.dirty)
                {
                    // 本帧已有更早组件记录过 Animator 原始值，绝不覆写（确保 NpcProps + LivingIK 共用同一份干净基准）
                    if (e.lastCapturedFrame == f) return true;
                    // 防御性兜底：若因极端时序跨帧未经过 Update()，先立即归位再重新记录，绝不累乘！
                    bone.localPosition = e.preLocalPos;
                    bone.localRotation = e.preLocalRot;
                }
                e.preLocalPos = bone.localPosition;
                e.preLocalRot = bone.localRotation;
                e.lastCapturedFrame = f;
                e.dirty = true;
                entries[idx] = e;
            }
            else
            {
                indexByBone[bone] = entries.Count;
                entries.Add(new BoneSnapshot
                {
                    bone = bone,
                    preLocalPos = bone.localPosition,
                    preLocalRot = bone.localRotation,
                    lastCapturedFrame = f,
                    dirty = true,
                });
            }
            return true;
        }

        /// <summary>安全硬限幅：保证骨骼本帧叠加旋转相对 Animator 干净基准旋转绝对不超过 maxAngleDeg（杜绝任何倒翻扭头）。</summary>
        public void ClampRotationDeviation(Transform bone, float maxAngleDeg)
        {
            if (bone == null || !Application.isPlaying || maxAngleDeg <= 0.1f) return;
            if (!indexByBone.TryGetValue(bone, out int idx)) return;
            var e = entries[idx];
            if (!e.dirty) return;
            float ang = Quaternion.Angle(e.preLocalRot, bone.localRotation);
            if (ang > maxAngleDeg)
            {
                float t = maxAngleDeg / Mathf.Max(ang, 1e-4f);
                bone.localRotation = Quaternion.Slerp(e.preLocalRot, bone.localRotation, t);
            }
        }

        public void RestoreAll()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!e.dirty || e.bone == null) continue;
                e.bone.localPosition = e.preLocalPos;
                e.bone.localRotation = e.preLocalRot;
                e.dirty = false;
                entries[i] = e;
            }
        }

        void Update()
        {
            int f = Time.frameCount;
            if (lastRestoredFrame != f)
            {
                lastRestoredFrame = f;
                RestoreAll();
            }
        }

        void OnDisable()
        {
            RestoreAll();
        }
    }
}
