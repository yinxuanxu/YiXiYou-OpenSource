using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems.World
{
    public enum BreakablePropKind
    {
        CeramicPot = 0,
        WoodCrate = 1,
        SpiritUrn = 2
    }

    /// <summary>
    /// 《忆西游》0-GC 可击碎探索道具组件（古陶坛罐 / 灵蕴箱 / 幽冥魂瓮）：
    /// - 供主脑直接挂在九重天与地府沿途 24–36 组古陶坛罐与灵蕴箱上，支持场景批量零配置即挂即用；
    /// - 支援普攻五连 / 棍花 / 三棍势重砸 / 翻滚冲撞 / 落云震地一击即碎；
    /// - 破碎瞬间爆散 URP 轻量化碎瓦片/木屑粒子 + 播放会话 D V21 真录音室 TRV_Prop_PotBreak / TRV_Prop_CrateBreak +
    ///   自动弹飞金色微光灵蕴（+15~35 灵蕴）与微额回血气（+6~12 HP）+ 轻快 XInput 触感微震；
    /// - 单文件单顶层 MonoBehaviour（严格遵守 MonoScript 打包安全红线），Update 零轮询、零每帧 GC。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BreakableRealmProp : MonoBehaviour
    {
        public static readonly List<BreakableRealmProp> ActiveProps = new List<BreakableRealmProp>(64);

        [Header("道具类型与奖励")]
        public BreakablePropKind propKind = BreakablePropKind.CeramicPot;
        public int minEssenceReward = 15;
        public int maxEssenceReward = 35;
        [Tooltip("击碎时小概率附赠微额气血恢复（0 表示不回血）")]
        public float healBonusChance = 0.38f;
        public float healBonusAmount = 10f;
        public float breakRadius = 0.85f;
        public Color shardTint = new Color(0.56f, 0.44f, 0.34f, 1f);

        bool broken;
        static Material cachedShardMat;
        static Material cachedOrbMat;

        public bool IsBroken => broken;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            ActiveProps.Clear();
            cachedShardMat = null;
            cachedOrbMat = null;
        }

        void OnEnable()
        {
            if (!broken && !ActiveProps.Contains(this))
                ActiveProps.Add(this);
        }

        void OnDisable()
        {
            ActiveProps.Remove(this);
        }

        void OnDestroy()
        {
            ActiveProps.Remove(this);
        }

        /// <summary>
        /// 0-GC 静态球形破碎入口：由 TravelCombat / StaffFocusStanceSystem / TravelController(翻滚) / CloudSomersaultController(落云震地) 调用。
        /// </summary>
        public static int TryBreakInSphere(Vector3 center, float radius, Vector3 impulseDir, GameObject breaker = null)
        {
            int count = ActiveProps.Count;
            if (count == 0) return 0;

            int brokenNow = 0;
            for (int i = count - 1; i >= 0; i--)
            {
                if (i >= ActiveProps.Count) continue;
                var prop = ActiveProps[i];
                if (prop == null || prop.broken || !prop.isActiveAndEnabled)
                {
                    if (prop == null) ActiveProps.RemoveAt(i);
                    continue;
                }

                float maxDist = radius + Mathf.Max(0.35f, prop.breakRadius);
                Vector3 delta = prop.transform.position - center;
                if (delta.sqrMagnitude <= maxDist * maxDist)
                {
                    Vector3 dir = impulseDir.sqrMagnitude > 0.01f ? impulseDir.normalized
                        : (delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.up);
                    prop.Shatter(dir, breaker);
                    brokenNow++;
                }
            }
            return brokenNow;
        }

        /// <summary>直接触发破碎（支持外部脚本、触发器或物理撞击一键击碎）。</summary>
        public void Shatter(Vector3 hitDir, GameObject breaker = null)
        {
            if (broken) return;
            broken = true;
            ActiveProps.Remove(this);

            Vector3 origin = transform.position + Vector3.up * 0.45f;

            // 1. 隐藏原坛罐/木箱本体与碰撞体
            var cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) cols[i].enabled = false;
            var rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
                if (rends[i] != null) rends[i].enabled = false;

            // 2. 播放会话 D V21 真录音室碎坛/破箱 Foley（零报错自动回退）
            string cue = propKind == BreakablePropKind.WoodCrate ? Sfx.TrvPropCrateBreak : Sfx.TrvPropPotBreak;
            if (!Sfx.PlayTraversalCue(cue, propKind == BreakablePropKind.SpiritUrn ? 0.80f : 0.72f))
                Sfx.Hit(0.54f);

            // 3. 爆散轻量碎瓦片/木屑粒子 + 金色微光灵蕴飞珠
            SpawnShatterBurst(origin, hitDir);
            SpawnGoldenEssenceWisp(origin);

            // 4. 结算 +15~35 灵蕴（魂瓮偏高）+ 小额回血气 + 极轻手柄触感
            int minE = Mathf.Max(1, minEssenceReward);
            int maxE = Mathf.Max(minE, maxEssenceReward);
            int essenceGain = Random.Range(minE, maxE + 1);
            if (propKind == BreakablePropKind.SpiritUrn)
                essenceGain = Mathf.Min(35, essenceGain + 6);
            Progress.AddEssence(essenceGain);

            bool healed = false;
            if (healBonusAmount > 0.5f && Random.value <= healBonusChance)
            {
                GameObject playerGo = breaker;
                if (playerGo == null && GameManager.Instance != null && GameManager.Instance.PlayerTransform != null)
                    playerGo = GameManager.Instance.PlayerTransform.gameObject;
                if (playerGo != null)
                {
                    var hp = playerGo.GetComponent<Damageable>();
                    if (hp != null && hp.IsAlive && hp.Health < hp.MaxHealth)
                    {
                        hp.Heal(healBonusAmount);
                        CombatTelemetryHUD.SpawnHealNumber(origin + Vector3.up * 0.5f, healBonusAmount);
                        healed = true;
                    }
                }
            }

            GamepadHapticsDirector.PulseLightHit(0);
            if (healed)
                Toast.Show($"破器得灵 · +{essenceGain} 灵蕴 · 气血 +{Mathf.RoundToInt(healBonusAmount)}", 1.25f);
            else
                Toast.Show($"破器得灵 · +{essenceGain} 灵蕴", 1.05f);

            Destroy(gameObject, 1.35f);
        }

        void SpawnShatterBurst(Vector3 origin, Vector3 hitDir)
        {
            var go = new GameObject("VFX_BreakableShards");
            go.transform.position = origin;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.65f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.gravityModifier = 1.65f;
            main.startRotation3D = true;

            Color c1 = propKind == BreakablePropKind.WoodCrate
                ? new Color(0.52f, 0.35f, 0.20f, 1f)
                : (propKind == BreakablePropKind.SpiritUrn ? new Color(0.28f, 0.44f, 0.40f, 1f) : shardTint);
            Color c2 = c1 * 0.68f;
            c2.a = 1f;
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);

            var em = ps.emission;
            em.enabled = false;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Hemisphere;
            sh.radius = 0.34f;
            if (hitDir.sqrMagnitude > 0.01f)
                go.transform.rotation = Quaternion.LookRotation((hitDir + Vector3.up * 0.55f).normalized, Vector3.up);

            var rotOverLife = ps.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (cachedShardMat == null)
            {
                Shader shd = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Universal Render Pipeline/Lit")
                          ?? Shader.Find("Sprites/Default");
                cachedShardMat = new Material(shd);
                if (cachedShardMat.HasProperty("_BaseColor")) cachedShardMat.SetColor("_BaseColor", Color.white);
                if (cachedShardMat.HasProperty("_Color")) cachedShardMat.SetColor("_Color", Color.white);
            }
            pr.sharedMaterial = cachedShardMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Emit(propKind == BreakablePropKind.WoodCrate ? 16 : 20);
            Destroy(go, 1.15f);
        }

        void SpawnGoldenEssenceWisp(Vector3 origin)
        {
            var go = new GameObject("VFX_EssenceOrbWisp");
            go.transform.position = origin + Vector3.up * 0.15f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.70f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.gravityModifier = -0.55f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.88f, 0.36f, 0.96f),
                new Color(1.0f, 0.68f, 0.18f, 0.72f));

            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.28f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.46f), 0f), new GradientColorKey(new Color(1f, 0.62f, 0.16f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (cachedOrbMat == null)
            {
                Shader addSh = Shader.Find("Zaomeng/SoftAdditiveParticle")
                            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Sprites/Default");
                cachedOrbMat = new Material(addSh);
                if (cachedOrbMat.HasProperty("_BaseColor")) cachedOrbMat.SetColor("_BaseColor", new Color(1f, 0.88f, 0.42f, 0.92f));
                if (cachedOrbMat.HasProperty("_Color")) cachedOrbMat.SetColor("_Color", new Color(1f, 0.88f, 0.42f, 0.92f));
            }
            pr.sharedMaterial = cachedOrbMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Emit(12);
            Destroy(go, 1.05f);
        }
    }
}
