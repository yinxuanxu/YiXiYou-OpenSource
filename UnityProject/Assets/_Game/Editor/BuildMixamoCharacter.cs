using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using System.Linq;
using System.IO;
using Zaomeng;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 把 Mixamo 的模型/动画接进跑图场景：
    /// 配置 FBX 导入（Generic + Avatar + Loop）→ 取 Run/Idle 片段建 AnimatorController
    /// （Speed 参数在 Idle↔Run 间切换）→ 替换 Player 的 Visual → 保存场景。
    /// </summary>
    public static class BuildMixamoCharacter
    {
        const string FbxPath = "Assets/_Game/Models/MonkeyRun.fbx";
        const string IdleFbxPath = "Assets/_Game/Models/IdleBreathing.fbx";
        const string JumpFbxPath = "Assets/_Game/Models/Jump.fbx";
        const string ControllerPath = "Assets/_Game/Generated/MonkeyRun.controller";
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";

        /// <summary>是否把 Head 关节抬到脖子顶端（会放大头部摆动，实测效果更差，默认关闭）。</summary>
        static readonly bool ApplyHeadPivot = false;

        // 与 MixamoLocomotion 保持一致（Run 用 Unarmed Run Forward 真跑：摆臂自然、垂在身侧）
        const float FullSpeed = 5f;      // 角色最高移动速度（m/s）
        const float NaturalSpeed = 3.2f; // 动画"自然"对应的移动速度（真跑一步约0.4s）

        public static void RunFromCommandLine()
        {
            Build();
            EditorApplication.Exit(0);
        }

        /// <summary>建好 Mixamo 角色场景但不退出（供验证流程复用）。</summary>
        public static void BuildAndValidate()
        {
            Build();
            TravelValidator.SetupRunnerAndPlay();
        }

        public static void Build()
        {
            Directory.CreateDirectory("Assets/_Game/Generated");
            ConfigureImporter(FbxPath, true);
            if (File.Exists(IdleFbxPath)) ConfigureImporter(IdleFbxPath, true);
            else Debug.LogWarning("[Mixamo] 未找到 Idle FBX，将只有 Run");
            if (File.Exists(JumpFbxPath)) ConfigureImporter(JumpFbxPath, false);   // 跳跃是一次性动作，不循环

            var runClip = LoadClip(FbxPath);
            var idleClip = File.Exists(IdleFbxPath) ? LoadClip(IdleFbxPath) : null;
            var jumpClip = File.Exists(JumpFbxPath) ? LoadClip(JumpFbxPath) : null;
            Debug.Log($"[Mixamo] run={(runClip != null ? runClip.name + " " + runClip.length.ToString("F2") + "s" : "NONE")} " +
                      $"idle={(idleClip != null ? idleClip.name + " " + idleClip.length.ToString("F2") + "s" : "NONE")} " +
                      $"jump={(jumpClip != null ? jumpClip.name + " " + jumpClip.length.ToString("F2") + "s" : "NONE")}");

            if (runClip == null) { Debug.LogError("[Mixamo] 没有找到 Run 片段"); EditorApplication.Exit(2); return; }
            runClip.legacy = false;
            if (idleClip != null) idleClip.legacy = false;
            if (jumpClip != null) jumpClip.legacy = false;

            var controller = BuildController(runClip, idleClip, jumpClip);

            // 重建基础场景（会实例化 monkey_final 作为 Visual）
            BuildTravelScene.Build(false);

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Mixamo] Player 未找到"); EditorApplication.Exit(3); return; }

            // 删掉旧的程序化模型
            var oldVisual = player.transform.Find("Visual");
            if (oldVisual != null) Object.DestroyImmediate(oldVisual.gameObject);

            // 实例化 Mixamo 模型
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "Visual_Mixamo";
            inst.transform.SetParent(player.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            var animator = inst.GetComponent<Animator>();
            if (animator == null) animator = inst.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Generic 模式必须有 Avatar 才会真正驱动骨骼
            var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
            if (avatar != null && avatar.isValid) animator.avatar = avatar;
            Debug.Log($"[Mixamo] avatar found={(avatar != null)} valid={(avatar != null && avatar.isValid)} assigned={(animator.avatar != null)}");

            // 让 TravelController 的朝向逻辑驱动这个新模型，并把移动速度调到与步频匹配
            var tc = player.GetComponent<TravelController>();
            if (tc != null)
            {
                tc.visualPivot = inst.transform;
                tc.moveSpeed = FullSpeed;
            }

            // 运行时驱动 Speed 参数与动画播放速度
            var loco = player.GetComponent<MixamoLocomotion>();
            if (loco == null) loco = player.AddComponent<MixamoLocomotion>();
            loco.fullSpeed = FullSpeed;
            loco.naturalSpeed = NaturalSpeed;

            var renderers = inst.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                Debug.Log($"[Mixamo] renderers={renderers.Length} bounds center={b.center} size={b.size}");
            }

            // 贴图是外链文件（FBX 里没打包），手动建材质并赋给模型
            ApplySkinMaterial(inst);

            // Mixamo 自动绑定把下颌/脸颊判给了 Spine2（脖子骨只有 2.7cm），
            // 跑动时脸会跟着躯干被拉变形 —— 把头部区域的权重重新归到 Head 骨。
            FixHeadWeights(inst);

            // 再把 Head 关节本身抬到脖子顶端（Mixamo 把它放在了 z≈1.126 的下巴位置），
            // 这样转头/点头才是绕脖子转，而不是整颗头平移。
            // ⚠ 实测：抬枢轴会放大动画里的头部摆动、并在颈部撕开缝隙，先关闭，只保留权重修复。
            if (ApplyHeadPivot) FixHeadPivot(inst);

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Mixamo] 场景已保存");
        }

        /// <summary>
        /// 头/脸区域的蒙皮权重修复：
        /// 对躯干链（Spine2 / Neck / Head）上 y≥1.10m 的顶点，按高度平滑过渡到 Head 骨 100%，
        /// 1.21m 以上完全刚性跟随头骨；肩/臂骨的顶点不动，避免把肩甲粘到头上。
        /// </summary>
        static void FixHeadWeights(GameObject inst)
        {
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null) { Debug.LogWarning("[Mixamo] 未找到 SkinnedMeshRenderer，跳过头部权重修复"); return; }

            var bones = smr.bones;
            int headIdx = -1, neckIdx = -1, spine2Idx = -1, spine1Idx = -1;
            for (int i = 0; i < bones.Length; i++)
            {
                string n = bones[i] != null ? bones[i].name.ToLower() : "";
                if (headIdx < 0 && n.EndsWith("head")) headIdx = i;
                else if (neckIdx < 0 && n.EndsWith("neck")) neckIdx = i;
                else if (spine2Idx < 0 && n.EndsWith("spine2")) spine2Idx = i;
                else if (spine1Idx < 0 && n.EndsWith("spine1")) spine1Idx = i;
            }
            if (headIdx < 0) { Debug.LogWarning("[Mixamo] 找不到 Head 骨，跳过权重修复"); return; }

            Mesh src = smr.sharedMesh;
            Mesh mesh = Object.Instantiate(src);
            mesh.name = src.name + "_HeadFixed";

            Vector3[] verts = mesh.vertices;
            BoneWeight[] bw = mesh.boneWeights;

            // 该模型没有脖子：下巴底 z≈1.16、衣领顶 z≈1.18（重叠 2cm）。
            // 混合带必须压在衣领以下，否则下巴只有一半跟随头骨，跑起来仍会被躯干拽。
            const float blendLo = 1.02f;
            const float blendHi = 1.14f;

            int changed = 0, torsoVerts = 0;
            for (int i = 0; i < verts.Length && i < bw.Length; i++)
            {
                // 该网格的局部坐标系是 Z 轴向上（包围盒 z:0..1.90），高度取 z
                float y = verts[i].z;
                if (y < blendLo) continue;

                int dom = DominantBone(bw[i]);
                bool onTorsoChain = (dom == spine1Idx || dom == spine2Idx || dom == neckIdx || dom == headIdx);
                if (!onTorsoChain) continue;   // 肩/手臂顶点保持原样
                torsoVerts++;

                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(blendLo, blendHi, y));
                if (t <= 0.001f) continue;
                bw[i] = BlendToBone(bw[i], headIdx, t);
                changed++;
            }

            if (changed == 0)
            {
                Bounds mb = src.bounds;
                Debug.Log($"[Mixamo] 头部权重无需修改（网格局部包围盒 center={mb.center} size={mb.size}，head 骨索引={headIdx}）");
                Object.DestroyImmediate(mesh);
                return;
            }

            mesh.boneWeights = bw;

            // 统计修复后仍被躯干主导的头部顶点（应为 0）
            var check = mesh.boneWeights;
            int stillBad = 0;
            Vector3 hmin = new Vector3(999f, 999f, 999f), hmax = new Vector3(-999f, -999f, -999f);
            int headVerts = 0;
            float chinWSum = 0f; int chinN = 0;
            for (int i = 0; i < verts.Length && i < check.Length; i++)
            {
                int dom = DominantBone(check[i]);
                float hw = HeadWeight(check[i], headIdx);
                if (hw > 0.8f)
                {
                    headVerts++;
                    Vector3 p = verts[i];
                    hmin = Vector3.Min(hmin, p);
                    hmax = Vector3.Max(hmax, p);
                }
                if (verts[i].z >= 1.14f && verts[i].z <= 1.20f) { chinWSum += hw; chinN++; }
                // 只统计原本属于躯干链的顶点（肩/手臂本来就该留在原地）
                if (verts[i].z < blendHi) continue;
                if (dom == spine1Idx || dom == spine2Idx || dom == neckIdx) stillBad++;
            }

            string dir = "Assets/_Game/Generated";
            Directory.CreateDirectory(dir);
            string path = dir + "/MonkeyRun_HeadFixed.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            smr.sharedMesh = mesh;

            Debug.Log($"[Mixamo] 头部权重修复完成：躯干链顶点={torsoVerts} 修改={changed} 头顶仍有问题={stillBad} headBone={headIdx} " +
                      $"下巴带(1.14~1.20)平均Head权重={(chinN > 0 ? chinWSum / chinN : 0f):F2} n={chinN} " +
                      $"Head主导顶点={headVerts} 范围 min=({hmin.x:F2},{hmin.y:F2},{hmin.z:F2}) max=({hmax.x:F2},{hmax.y:F2},{hmax.z:F2})");
        }

        /// <summary>
        /// 把 Head 骨的枢轴抬到脖子顶端（Mixamo 自动判定时放在了太低的位置，脖子只剩 2.7cm）。
        /// 做法：上移骨骼 Transform，然后**重算该骨的 bindpose**——静止姿态下 skinning 矩阵仍是单位阵，
        /// 所以网格外观完全不变；而动画里的头部旋转会改为绕新的枢轴转，不再整颗头平移。
        /// </summary>
        static void FixHeadPivot(GameObject inst)
        {
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null) { return; }

            var bones = smr.bones;
            int headIdx = -1, neckIdx = -1;
            for (int i = 0; i < bones.Length; i++)
            {
                string n = bones[i] != null ? bones[i].name.ToLower() : "";
                if (headIdx < 0 && n.EndsWith("head")) headIdx = i;
                else if (neckIdx < 0 && n.EndsWith("neck")) neckIdx = i;
            }
            if (headIdx < 0 || neckIdx < 0) { Debug.LogWarning("[Mixamo] 找不到 Head/Neck 骨，跳过枢轴修正"); return; }

            Transform head = bones[headIdx];
            Transform neck = bones[neckIdx];

            float headY0 = head.position.y;
            float neckY = neck.position.y;

            // 目标枢轴 = 脖子顶端：Head 与 Neck 之间补到约 9cm 的颈长
            float targetY = neckY + 0.09f;
            if (targetY <= headY0 + 0.005f)
            {
                Debug.Log($"[Mixamo] Head 枢轴已经够高（{headY0:F3} ≥ {targetY:F3}），无需调整");
                return;
            }

            float delta = targetY - headY0;
            head.position = new Vector3(head.position.x, targetY, head.position.z);

            // 重算 bindpose，保证静止姿态下网格不移动
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) return;
            var bp = mesh.bindposes;
            if (headIdx < bp.Length)
            {
                bp[headIdx] = head.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                mesh.bindposes = bp;
            }

            Debug.Log($"[Mixamo] Head 枢轴修正：{headY0:F3} → {head.position.y:F3}（上移 {delta:F3}m，颈长≈{(head.position.y - neckY):F3}m），bindpose 已重算");
        }

        static float HeadWeight(BoneWeight w, int headIdx)
        {
            float s = 0f;
            if (w.boneIndex0 == headIdx) s += w.weight0;
            if (w.boneIndex1 == headIdx) s += w.weight1;
            if (w.boneIndex2 == headIdx) s += w.weight2;
            if (w.boneIndex3 == headIdx) s += w.weight3;
            return s;
        }

        static int DominantBone(BoneWeight w)        {
            int best = w.boneIndex0; float bw0 = w.weight0;
            if (w.weight1 > bw0) { best = w.boneIndex1; bw0 = w.weight1; }
            if (w.weight2 > bw0) { best = w.boneIndex2; bw0 = w.weight2; }
            if (w.weight3 > bw0) { best = w.boneIndex3; }
            return best;
        }

        /// <summary>保留前 4 个权重并把 t 的比例转移给目标骨骼，最后归一化。</summary>
        static BoneWeight BlendToBone(BoneWeight w, int targetIdx, float t)
        {
            int[] idx = { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
            float[] wt = { w.weight0, w.weight1, w.weight2, w.weight3 };

            var map = new System.Collections.Generic.Dictionary<int, float>();
            for (int k = 0; k < 4; k++)
            {
                if (wt[k] <= 0.0001f) continue;
                map[idx[k]] = map.TryGetValue(idx[k], out float e) ? e + wt[k] : wt[k];
            }

            var keys = new System.Collections.Generic.List<int>(map.Keys);
            foreach (int k in keys) map[k] *= (1f - t);
            map[targetIdx] = (map.TryGetValue(targetIdx, out float hv) ? hv : 0f) + t;

            var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, float>>(map);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));

            float sum = 0f;
            for (int k = 0; k < list.Count && k < 4; k++) sum += list[k].Value;
            if (sum <= 0.0001f) return w;

            BoneWeight o = new BoneWeight();
            for (int k = 0; k < 4 && k < list.Count; k++)
            {
                float v = list[k].Value / sum;
                switch (k)
                {
                    case 0: o.boneIndex0 = list[k].Key; o.weight0 = v; break;
                    case 1: o.boneIndex1 = list[k].Key; o.weight1 = v; break;
                    case 2: o.boneIndex2 = list[k].Key; o.weight2 = v; break;
                    case 3: o.boneIndex3 = list[k].Key; o.weight3 = v; break;
                }
            }
            return o;
        }

        static void ApplySkinMaterial(GameObject inst)
        {
            const string texPath = "Assets/_Game/Models/Textures/monkey_skin.png";
            const string matPath = "Assets/_Game/Generated/MonkeySkin.mat";

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) { Debug.LogWarning("[Mixamo] 未找到贴图 " + texPath); return; }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                var shader = Shader.Find("Standard");
                if (shader == null) { Debug.LogWarning("[Mixamo] 找不到 Standard shader"); return; }
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.mainTexture = tex;
            mat.SetTexture("_MainTex", tex);
            mat.color = Color.white;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.2f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            int n = 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                n++;
            }
            Debug.Log($"[Mixamo] 皮肤材质已应用 renderers={n} tex={tex.width}x{tex.height}");
        }

        static AnimationClip LoadClip(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .OrderByDescending(c => c.length)
                .FirstOrDefault();
        }

        static AnimatorController BuildController(AnimationClip runClip, AnimationClip idleClip, AnimationClip jumpClip)
        {
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("InAir", AnimatorControllerParameterType.Bool);

            var sm = controller.layers[0].stateMachine;

            var runState = sm.AddState("Run");
            runState.motion = runClip;

            AnimatorState idleState = null;
            if (idleClip != null)
            {
                idleState = sm.AddState("Idle");
                idleState.motion = idleClip;
                sm.defaultState = idleState;

                var toRun = idleState.AddTransition(runState);
                toRun.hasExitTime = false;
                toRun.duration = 0.12f;
                toRun.AddCondition(AnimatorConditionMode.Greater, 0.12f, "Speed");

                var toIdle = runState.AddTransition(idleState);
                toIdle.hasExitTime = false;
                toIdle.duration = 0.18f;
                toIdle.AddCondition(AnimatorConditionMode.Less, 0.10f, "Speed");

                Debug.Log("[Mixamo] controller: Idle <-> Run (Speed)");
            }
            else
            {
                sm.defaultState = runState;
            }

            if (jumpClip != null)
            {
                var jumpState = sm.AddState("Jump");
                jumpState.motion = jumpClip;

                var anyJump = sm.AddAnyStateTransition(jumpState);
                anyJump.hasExitTime = false;
                anyJump.duration = 0.08f;
                anyJump.canTransitionToSelf = false;
                anyJump.AddCondition(AnimatorConditionMode.If, 0f, "InAir");

                if (idleState != null)
                {
                    var j2i = jumpState.AddTransition(idleState);
                    j2i.hasExitTime = false; j2i.duration = 0.12f;
                    j2i.AddCondition(AnimatorConditionMode.IfNot, 0f, "InAir");
                    j2i.AddCondition(AnimatorConditionMode.Less, 0.10f, "Speed");
                }

                var j2r = jumpState.AddTransition(runState);
                j2r.hasExitTime = false; j2r.duration = 0.12f;
                j2r.AddCondition(AnimatorConditionMode.IfNot, 0f, "InAir");
                j2r.AddCondition(AnimatorConditionMode.Greater, 0.10f, "Speed");

                Debug.Log("[Mixamo] controller: Jump/Fall -> Idle/Run (InAir)");
            }

            return controller;
        }

        static void ConfigureImporter(string path, bool loop)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) { Debug.LogWarning("[Mixamo] importer 未找到 " + path); return; }
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.importBlendShapes = true;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importConstraints = true;
            // 头部权重修复要用 CPU 读顶点/权重，必须打开 Read/Write
            importer.isReadable = true;

            // 让贴图/材质一起导入（默认 MaterialDescription 模式常常不出贴图，模型显示成白模）
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            try
            {
                string texDir = "Assets/_Game/Models/" + System.IO.Path.GetFileNameWithoutExtension(path) + "_Textures";
                if (!Directory.Exists(texDir)) Directory.CreateDirectory(texDir);
                importer.ExtractTextures(texDir);
                Debug.Log($"[Mixamo] textures -> {texDir}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Mixamo] ExtractTextures 失败: " + e.Message);
            }

            var clips = importer.defaultClipAnimations;
            foreach (var c in clips) c.loopTime = loop;
            importer.clipAnimations = clips;

            importer.SaveAndReimport();
            Debug.Log($"[Mixamo] importer ok {path} type={importer.animationType} loop={loop}");
        }
    }
}
