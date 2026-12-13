using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 《忆西游》真·「身外身法 · 91 骨活体毫毛分身」协同作战体系（3A 动画驱动版）：
    /// - 施放 F 身外身法时，吹出一口金光毫毛，优先实例化完整 91 骨黑金悟空预制体（剥离 Cloth 与玩家专属脚本，零冲突零开销），
    ///   保留原装 35+ 黑悟空动捕状态机（冲刺奔跑 / 五连挥棍 / 疾冲突刺 / 蓄力重砸 / 待机转花棍）与真实手持金箍棒；
    /// - 披覆保留铠甲纹理细节的「熔金灵影半透 PBR 材质」+ 金箍棒双梢炽金刀光拖尾，形成真正的金猴分身群殴演出；
    /// - 若精简测试场景无 V4 预制体，自动无损回退至刚体对齐 BakeMesh 分身；消散时爆散金毛烟尘并彻底释放全部克隆材质，零内存泄漏。
    /// </summary>
    public sealed class WukongHairCloneSystem : MonoBehaviour
    {
        const string V4HeroPathA = "WukongV4_AAA/Wukong_V4_Hero_Candidate";
        const string V4HeroPathB = "Wukong_V4_Candidate/Wukong_V4_Hero_Candidate";

        public static WukongHairCloneSystem Instance { get; private set; }
        static GameObject cachedV4HeroPrefab;
        static bool v4PrefabProbed;

        readonly List<WukongHairCloneAgent> activeClones = new List<WukongHairCloneAgent>(4);

        public int ActiveCloneCount
        {
            get
            {
                PruneDeadClones();
                return activeClones.Count;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            cachedV4HeroPrefab = null;
            v4PrefabProbed = false;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            DismissAllClones(silent: true);
            if (Instance == this) Instance = null;
        }

        void OnDisable()
        {
            DismissAllClones(silent: true);
        }

        static GameObject GetV4HeroPrefab()
        {
            if (!v4PrefabProbed)
            {
                v4PrefabProbed = true;
                cachedV4HeroPrefab = Resources.Load<GameObject>(V4HeroPathA) ?? Resources.Load<GameObject>(V4HeroPathB);
            }
            return cachedV4HeroPrefab;
        }

        public static void SummonClonesFromPlayer(GameObject playerGo, Vector3 forwardHint)
        {
            if (playerGo == null) return;
            var sys = playerGo.GetComponent<WukongHairCloneSystem>();
            if (sys == null) sys = playerGo.AddComponent<WukongHairCloneSystem>();
            sys.SummonClones(forwardHint);
        }

        public void SummonClones(Vector3 forwardHint)
        {
            DismissAllClones(silent: true);

            bool apexUnlocked = SpellTalentCatalog.Has(SpellTalentId.MainCloneApex)
                || Progress.Level >= 4
                || NineHeavenDevSandbox.PlaytestFullAccessEnabled;
            int cloneCount = apexUnlocked ? 3 : 2;
            float duration = apexUnlocked ? 12.5f : 11.0f;

            Vector3 fwd = forwardHint;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            var stats = GetComponent<PlayerStats>();
            float playerBaseAtk = 26f * (stats != null ? stats.AttackMultiplier : 1f) * Progress.DamageMultiplier * GourdBrewSystem.ActiveAttackMultiplier;

            GameObject v4Prefab = GetV4HeroPrefab();
            List<SkinnedMeshRenderer> fallbackSmrs = v4Prefab == null ? CollectHeroBodySmrs() : null;
            Vector3 origin = transform.position;

            for (int i = 0; i < cloneCount; i++)
            {
                float fanDeg = cloneCount == 2
                    ? (i == 0 ? -52f : 52f)
                    : (i == 0 ? -62f : (i == 1 ? 62f : 0f));
                float flankDeg = cloneCount == 2
                    ? (i == 0 ? -78f : 78f)
                    : (i == 0 ? -118f : (i == 1 ? 118f : 8f));

                Vector3 spawnDir = Quaternion.Euler(0f, fanDeg, 0f) * fwd;
                float dist = (cloneCount == 3 && i == 2) ? 2.4f : 1.9f;
                Vector3 spawnPos = SnapToGround(origin + spawnDir * dist, origin.y);

                WukongHairCloneAgent clone = v4Prefab != null
                    ? CreateAnimatedV4CloneAgent(i, spawnPos, Quaternion.LookRotation(fwd, Vector3.up), v4Prefab, playerBaseAtk, duration, flankDeg)
                    : CreateBakedFallbackCloneAgent(i, spawnPos, Quaternion.LookRotation(fwd, Vector3.up), fallbackSmrs, playerBaseAtk, duration, flankDeg);

                if (clone != null)
                {
                    activeClones.Add(clone);
                    SpawnGoldenHairPoof(spawnPos + Vector3.up * 1.0f, 20);
                }
            }

            if (!Sfx.PlayCombat3ACue(Sfx.C3aHairCloneSummon, 0.84f))
                NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.44f, 1.32f);
            WukongVoiceController.PlayCombat3AShout("v16_hair_clone", "skill", 4, 0.94f);
            AchievementTracker.UnlockCombatMastery(AchievementTracker.AchPluckOfMany, "身外毫毛", "吹毫化出金猴分身协同围殴强敌", 50);
            Toast.Show($"身外身法 · 吹毫化出 {activeClones.Count} 尊金猴分身协同围殴！", 1.75f);
        }

        public void DismissAllClones(bool silent)
        {
            for (int i = activeClones.Count - 1; i >= 0; i--)
            {
                var c = activeClones[i];
                if (c != null)
                {
                    if (!silent) SpawnGoldenHairPoof(c.transform.position + Vector3.up * 0.9f, 14);
                    Destroy(c.gameObject);
                }
            }
            activeClones.Clear();
        }

        void PruneDeadClones()
        {
            for (int i = activeClones.Count - 1; i >= 0; i--)
            {
                if (activeClones[i] == null) activeClones.RemoveAt(i);
            }
        }

        /// <summary>
        /// 3A 活体分身核心通道：实例化真实 91 骨悟空预制体，静默剥离玩家专属脚本与 Cloth，
        /// 保留完整 35+ 黑悟空动捕状态机 + 真实手持金箍棒 + 熔金灵影半透铠甲材质 + 双梢刀光拖尾！
        /// </summary>
        WukongHairCloneAgent CreateAnimatedV4CloneAgent(
            int index, Vector3 pos, Quaternion rot,
            GameObject v4Prefab, float playerBaseAtk, float duration, float flankDeg)
        {
            var root = new GameObject("WukongHairClone_V4_" + (index + 1));
            root.transform.SetPositionAndRotation(pos, rot);

            // 在非激活容器下实例化，彻底阻断预制体上玩家专属 MonoBehaviour 的 Awake/Start 执行
            var tempInactive = new GameObject("_CloneStripHold");
            tempInactive.SetActive(false);

            GameObject heroObj = Instantiate(v4Prefab, tempInactive.transform, false);
            heroObj.name = "CloneHeroRig_91Bone";

            // 1. 剥离所有玩家专属脚本、Cloth、AudioSource、Light、Collider（保留 Animator + SkinnedMeshRenderer + 骨骼 + JinGuBang）
            var behaviours = heroObj.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null) continue;
                behaviours[i].enabled = false;
                Destroy(behaviours[i]);
            }
            var cloths = heroObj.GetComponentsInChildren<Cloth>(true);
            for (int i = 0; i < cloths.Length; i++)
            {
                if (cloths[i] == null) continue;
                cloths[i].enabled = false;
                Destroy(cloths[i]);
            }
            var audios = heroObj.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < audios.Length; i++)
                if (audios[i] != null) Destroy(audios[i]);
            var lights = heroObj.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) Destroy(lights[i]);
            var cols = heroObj.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) Destroy(cols[i]);

            // 2. 确保真实金箍棒位于右手挂点 WeaponSocket_RightHand
            Transform rightSocket = null;
            Transform handR = null;
            Transform staffTr = null;
            var allTrs = heroObj.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTrs.Length; i++)
            {
                var t = allTrs[i];
                if (t == null) continue;
                if (t.name == "WeaponSocket_RightHand") rightSocket = t;
                else if (t.name == "Hand_R") handR = t;
                else if (staffTr == null && (t.name == "JinGuBang" || t.name.IndexOf("Jingubang", System.StringComparison.OrdinalIgnoreCase) >= 0))
                    staffTr = t;
            }
            Transform grip = rightSocket != null ? rightSocket : handR;
            if (staffTr != null && grip != null)
            {
                staffTr.SetParent(grip, false);
                staffTr.localPosition = Vector3.zero;
                staffTr.localRotation = Quaternion.identity;
                staffTr.gameObject.SetActive(true);
            }

            // 3. 披覆「熔金灵影半透铠甲」PBR 材质（完整保留原铠甲法线/贴图纹路 + 古金自发光，零阴影开销）
            var ownedMats = new List<Material>(12);
            var fadeMats = new List<Material>(12);
            Shader litSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var renderers = heroObj.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.name.IndexOf("Eyelash", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    r.enabled = false;
                    continue;
                }
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;

                var origMats = r.sharedMaterials;
                var goldMats = new Material[origMats.Length];
                bool isStaffRenderer = staffTr != null && (r.transform == staffTr || r.transform.IsChildOf(staffTr));
                for (int m = 0; m < origMats.Length; m++)
                {
                    var src = origMats[m];
                    var mat = new Material(litSh);
                    ConfigureGoldenArmorSpiritMat(mat, src, isStaffRenderer);
                    goldMats[m] = mat;
                    ownedMats.Add(mat);
                    fadeMats.Add(mat);
                }
                r.sharedMaterials = goldMats;
            }

            // 4. 在真实金箍棒双梢挂接炽金刀光拖尾（按网格最长轴自动对齐棍梢，零偏离！）
            TrailRenderer tipTrailTop = null;
            TrailRenderer tipTrailBot = null;
            if (staffTr != null)
            {
                Shader trailSh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                var trailMat = new Material(trailSh);
                if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", new Color(1.0f, 0.78f, 0.24f, 0.88f));
                if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", new Color(1.0f, 0.78f, 0.24f, 0.88f));
                ownedMats.Add(trailMat);

                DetectStaffTipOffsets(staffTr, out Vector3 topOff, out Vector3 botOff);
                tipTrailTop = AttachStaffTipTrail(staffTr, "CloneStaffTrail_Top", topOff, trailMat, 0.26f);
                tipTrailBot = AttachStaffTipTrail(staffTr, "CloneStaffTrail_Bot", botOff, trailMat, 0.16f);
            }

            // 5. 移至激活分身根节点并销毁临时容器
            heroObj.transform.SetParent(root.transform, false);
            heroObj.transform.localPosition = Vector3.zero;
            heroObj.transform.localRotation = Quaternion.identity;
            heroObj.SetActive(true);
            Destroy(tempInactive);

            var animator = heroObj.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Update(0f);
            }

            var agent = root.AddComponent<WukongHairCloneAgent>();
            agent.InitializeAnimatedV4(gameObject, heroObj.transform, animator, tipTrailTop, tipTrailBot,
                ownedMats, fadeMats, playerBaseAtk, duration, flankDeg);
            return agent;
        }

        static void DetectStaffTipOffsets(Transform staffTr, out Vector3 topOff, out Vector3 botOff)
        {
            topOff = new Vector3(0f, 0f, 0.92f);
            botOff = new Vector3(0f, 0f, -0.92f);
            var mf = staffTr.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) return;
            Bounds b = mf.sharedMesh.bounds;
            Vector3 sz = b.size;
            if (sz.z >= sz.x && sz.z >= sz.y)
            {
                topOff = new Vector3(b.center.x, b.center.y, b.max.z * 0.96f);
                botOff = new Vector3(b.center.x, b.center.y, b.min.z * 0.96f);
            }
            else if (sz.y >= sz.x && sz.y >= sz.z)
            {
                topOff = new Vector3(b.center.x, b.max.y * 0.96f, b.center.z);
                botOff = new Vector3(b.center.x, b.min.y * 0.96f, b.center.z);
            }
            else
            {
                topOff = new Vector3(b.max.x * 0.96f, b.center.y, b.center.z);
                botOff = new Vector3(b.min.x * 0.96f, b.center.y, b.center.z);
            }
        }

        static TrailRenderer AttachStaffTipTrail(Transform staffTr, string name, Vector3 localPos, Material mat, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(staffTr, false);
            go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.20f;
            tr.startWidth = width;
            tr.endWidth = 0.01f;
            tr.minVertexDistance = 0.05f;
            tr.sharedMaterial = mat;
            tr.startColor = new Color(1.0f, 0.88f, 0.36f, 0.90f);
            tr.endColor = new Color(1.0f, 0.42f, 0.10f, 0f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.emitting = false;
            return tr;
        }

        static void ConfigureGoldenArmorSpiritMat(Material dst, Material src, bool isStaff)
        {
            if (dst == null) return;
            if (dst.HasProperty("_Surface")) dst.SetFloat("_Surface", 1f);
            if (dst.HasProperty("_Blend")) dst.SetFloat("_Blend", 0f);
            if (dst.HasProperty("_SrcBlend")) dst.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (dst.HasProperty("_DstBlend")) dst.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (dst.HasProperty("_ZWrite")) dst.SetFloat("_ZWrite", isStaff ? 1f : 0f);
            dst.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dst.renderQueue = 3000;

            Texture baseTex = null;
            Texture bumpTex = null;
            if (src != null)
            {
                if (src.HasProperty("_BaseMap")) baseTex = src.GetTexture("_BaseMap");
                else if (src.HasProperty("_MainTex")) baseTex = src.GetTexture("_MainTex");
                if (src.HasProperty("_BumpMap")) bumpTex = src.GetTexture("_BumpMap");
            }
            if (baseTex != null)
            {
                if (dst.HasProperty("_BaseMap")) dst.SetTexture("_BaseMap", baseTex);
                if (dst.HasProperty("_MainTex")) dst.SetTexture("_MainTex", baseTex);
            }
            if (bumpTex != null && dst.HasProperty("_BumpMap"))
            {
                dst.SetTexture("_BumpMap", bumpTex);
                dst.EnableKeyword("_NORMALMAP");
            }

            Color tint = isStaff ? new Color(1.0f, 0.92f, 0.48f, 0.95f) : new Color(1.0f, 0.84f, 0.36f, 0.80f);
            if (dst.HasProperty("_BaseColor")) dst.SetColor("_BaseColor", tint);
            if (dst.HasProperty("_Color")) dst.SetColor("_Color", tint);
            if (dst.HasProperty("_Metallic")) dst.SetFloat("_Metallic", isStaff ? 0.85f : 0.58f);
            if (dst.HasProperty("_Smoothness")) dst.SetFloat("_Smoothness", isStaff ? 0.82f : 0.66f);
            if (dst.HasProperty("_EmissionColor"))
            {
                dst.EnableKeyword("_EMISSION");
                dst.SetColor("_EmissionColor", isStaff ? new Color(1.9f, 1.30f, 0.32f) : new Color(1.25f, 0.80f, 0.18f));
            }
        }

        List<SkinnedMeshRenderer> CollectHeroBodySmrs()
        {
            var result = new List<SkinnedMeshRenderer>(6);
            var all = GetComponentsInChildren<SkinnedMeshRenderer>(false);
            for (int i = 0; i < all.Length && result.Count < 6; i++)
            {
                var smr = all[i];
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                string n = smr.name;
                if (n.IndexOf("Eyelash", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                result.Add(smr);
            }
            return result;
        }

        WukongHairCloneAgent CreateBakedFallbackCloneAgent(
            int index, Vector3 pos, Quaternion rot,
            List<SkinnedMeshRenderer> sourceSmrs,
            float playerBaseAtk, float duration, float flankDeg)
        {
            var root = new GameObject("WukongHairClone_Fallback_" + (index + 1));
            root.transform.SetPositionAndRotation(pos, rot);

            var visualPivot = new GameObject("CloneVisual").transform;
            visualPivot.SetParent(root.transform, false);

            var ownedMeshes = new List<Mesh>(6);
            var ownedMats = new List<Material>(3);

            Shader unlitSh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var bodyMat = new Material(unlitSh);
            ConfigureGoldenSpectralMat(bodyMat, new Color(1.0f, 0.78f, 0.26f, 0.74f));
            ownedMats.Add(bodyMat);

            bool bakedAny = false;
            var tc = GetComponent<TravelController>();
            Vector3 heroFacing = (tc != null && tc.visualPivot != null)
                ? Quaternion.Euler(0f, -tc.modelYawOffset, 0f) * tc.visualPivot.forward
                : transform.forward;
            heroFacing.y = 0f;
            if (heroFacing.sqrMagnitude < 0.01f) heroFacing = Vector3.forward;
            heroFacing.Normalize();
            Matrix4x4 heroFrameInv = Matrix4x4.TRS(transform.position, Quaternion.LookRotation(heroFacing, Vector3.up), Vector3.one).inverse;

            if (sourceSmrs != null)
            {
                for (int i = 0; i < sourceSmrs.Count; i++)
                {
                    var smr = sourceSmrs[i];
                    if (smr == null) continue;
                    var baked = new Mesh { name = "CloneBaked_" + i };
                    smr.BakeMesh(baked, true);
                    if (baked.vertexCount <= 0) { Destroy(baked); continue; }

                    Matrix4x4 smrWorldRigid = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    Matrix4x4 smrToCloneLocal = heroFrameInv * smrWorldRigid;
                    var verts = baked.vertices;
                    for (int v = 0; v < verts.Length; v++)
                        verts[v] = smrToCloneLocal.MultiplyPoint3x4(verts[v]);
                    baked.vertices = verts;
                    baked.RecalculateBounds();
                    ownedMeshes.Add(baked);

                    var part = new GameObject("BodyPart_" + i);
                    part.transform.SetParent(visualPivot, false);
                    part.AddComponent<MeshFilter>().sharedMesh = baked;
                    var mr = part.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = bodyMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    bakedAny = true;
                }
            }

            if (!bakedAny)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                var bc = body.GetComponent<Collider>();
                if (bc != null) Destroy(bc);
                body.transform.SetParent(visualPivot, false);
                body.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                body.transform.localScale = new Vector3(0.52f, 0.85f, 0.44f);
                var bmr = body.GetComponent<MeshRenderer>();
                if (bmr != null) { bmr.sharedMaterial = bodyMat; bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            }

            var staffPivot = new GameObject("CloneStaffPivot").transform;
            staffPivot.SetParent(visualPivot, false);
            staffPivot.localPosition = new Vector3(0.32f, 1.18f, 0.28f);

            var staffMat = new Material(unlitSh);
            ConfigureGoldenSpectralMat(staffMat, new Color(1.0f, 0.90f, 0.42f, 0.94f));
            ownedMats.Add(staffMat);

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var sc = shaft.GetComponent<Collider>();
            if (sc != null) Destroy(sc);
            shaft.transform.SetParent(staffPivot, false);
            shaft.transform.localPosition = new Vector3(0f, 0f, 0.65f);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localScale = new Vector3(0.055f, 1.05f, 0.055f);
            var smrShaft = shaft.GetComponent<MeshRenderer>();
            if (smrShaft != null) { smrShaft.sharedMaterial = staffMat; smrShaft.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            var agent = root.AddComponent<WukongHairCloneAgent>();
            agent.InitializeFallback(gameObject, visualPivot, staffPivot, ownedMeshes, ownedMats, playerBaseAtk, duration, flankDeg);
            return agent;
        }

        static void ConfigureGoldenSpectralMat(Material mat, Color c)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3000;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        internal static Vector3 SnapToGround(Vector3 pos, float fallbackY)
        {
            Vector3 probe = new Vector3(pos.x, fallbackY + 2.4f, pos.z);
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 7.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.45f && hit.collider.GetComponentInParent<Damageable>() == null)
                    return hit.point;
            }
            return new Vector3(pos.x, fallbackY, pos.z);
        }

        internal static void SpawnGoldenHairPoof(Vector3 pos, int count)
        {
            var go = new GameObject("VFX3A_HairClonePoof");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.34f);
            main.gravityModifier = -0.18f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.88f, 0.36f, 0.92f),
                new Color(1.0f, 0.56f, 0.14f, 0.72f));
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.55f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.86f, 0.36f), 0f), new GradientColorKey(new Color(1f, 0.52f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            Shader shd = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shd);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1f, 0.82f, 0.30f, 0.9f));
            if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(1f, 0.82f, 0.30f, 0.9f));
            pr.sharedMaterial = m;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var cleanup = go.AddComponent<HairPoofCleanup>();
            cleanup.matToDestroy = m;
            ps.Emit(count);
            Destroy(go, 0.85f);
        }
    }
}
