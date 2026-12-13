using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Interaction;

namespace Zaomeng.Systems.AI
{
    [Serializable]
    public class MonsterEcologyProfile
    {
        public string monsterId;
        public string idleBehavior;
        public float patrolRadiusM;
        public bool territorialOnly;
        public float warningDurationSec;
        public bool reactsToBellOrNoise;
        public bool reactsToCloudFlight;
        public string wakeVfxTag;
        public string[] idleBubbleLines;
        public string[] warningLines;
        public string[] combatTauntLines;
        public string[] playerDodgeReactLines;
        public string[] staggerReactLines;
        public string[] cloudFlyoverLines;
        public string[] defeatLastWords;
        public StringKV[] ext;

        public string GetExt(string key, string fallback = "") => ext.GetValue(key, fallback);

        public float GetExtFloat(string key, float fallback)
        {
            string raw = GetExt(key);
            return !string.IsNullOrEmpty(raw) && float.TryParse(raw, out float v) ? v : fallback;
        }
    }

    [Serializable]
    public class MonsterEcologyDatabaseFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public MonsterEcologyProfile[] profiles;
    }

    /// <summary>
    /// 九重天活体怪物生态数据加载器（读取 Resources/Data/NineHeaven/monster_ecology_nine_heaven.json）。
    /// </summary>
    public static class MonsterEcologyCatalog
    {
        const string ResourcePath = "Data/NineHeaven/monster_ecology_nine_heaven";

        static bool loaded;
        static readonly List<MonsterEcologyProfile> all = new List<MonsterEcologyProfile>();
        static readonly Dictionary<string, MonsterEcologyProfile> byId = new Dictionary<string, MonsterEcologyProfile>();

        public static IReadOnlyList<MonsterEcologyProfile> All { get { EnsureLoaded(); return all; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            all.Clear();
            byId.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            all.Clear();
            byId.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogWarning($"[MonsterEcology] 未找到 Resources/{ResourcePath}.json");
                return;
            }

            try
            {
                var db = JsonUtility.FromJson<MonsterEcologyDatabaseFile>(asset.text);
                if (db != null && db.profiles != null)
                {
                    for (int i = 0; i < db.profiles.Length; i++)
                    {
                        var p = db.profiles[i];
                        if (p == null || string.IsNullOrEmpty(p.monsterId)) continue;
                        all.Add(p);
                        byId[p.monsterId] = p;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MonsterEcology] 解析 {ResourcePath}.json 失败：{ex.Message}");
            }
        }

        public static MonsterEcologyProfile Get(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            EnsureLoaded();
            return byId.TryGetValue(monsterId, out var p) ? p : null;
        }
    }

    /// <summary>
    /// 活体怪物与 Boss 自主生态层（协作 MythEnemyBase）：
    /// - 非战斗活体待机：石傀休眠苏醒（StatueSleep）、巡阶天兵结伴巡逻闲聊气泡（PairPatrolChatter）、
    ///   四秘境彩蛋 Boss 严格领地休眠与拴绳守护（territorialOnly + leashRadiusM，绝不冲出秘境打扰主路）；
    /// - 动态感知互动：发现玩家先进入 warningDurationSec 威慑前摇、监听敲钟/震树声响与筋斗云低空掠过、
    ///   响应玩家精准闪避/破防/战中呛声与临退喊话（内置冷却防刷屏）；
    /// - 气泡风格克制：深青墨半透明飘浮细框，18m 外平滑淡出，绝非白底漫画气泡。
    /// </summary>
    public sealed class MonsterEcologyAgent : MonoBehaviour
    {
        public enum EcoState { Dormant, PatrolIdle, Warning, Combat, ReturningToLair, Defeated }

        [Header("可选覆写怪物 ID（留空自动取同物体 MythEnemyBase.monsterId）")]
        public string overrideMonsterId = "";

        [Header("可选替换苏醒特效 Prefab（留空使用柔边微光粒子）")]
        public GameObject customWakeVfxPrefab;

        [Header("头顶生态气泡参数")]
        public float bubbleHeightOffset = 2.65f;
        public float bubbleVisibleRange = 18f;

        public EcoState CurrentEcoState => ecoState;
        public MonsterEcologyProfile Profile => profile;

        MythEnemyBase enemy;
        TravelController playerTravel;
        MonsterEcologyProfile profile;
        EcoState ecoState = EcoState.PatrolIdle;

        Vector3 homePos;
        Vector3 patrolTarget;
        float leashRadius = 26f;
        float chatterInterval = 11f;
        float tauntCooldown = 9f;

        float warningTimer;
        float nextChatterAt;
        float nextTauntAt;
        float nextCloudReactAt;
        float nextDodgeReactAt;
        float noiseLookUntil;
        Vector3 noiseLookPoint;

        string activeBubble;
        float bubbleUntil;
        float bubbleDuration = 3.2f;

        static Texture2D softGlowTex;

        void Awake()
        {
            enemy = GetComponent<MythEnemyBase>();
            homePos = transform.position;
        }

        void Start()
        {
            string id = !string.IsNullOrEmpty(overrideMonsterId)
                ? overrideMonsterId
                : (enemy != null ? enemy.monsterId : "");
            profile = MonsterEcologyCatalog.Get(id);

            if (enemy != null)
            {
                homePos = enemy.SpawnOrigin;
                bubbleHeightOffset = Mathf.Max(bubbleHeightOffset, enemy.healthBarHeight + 0.45f);
            }

            if (profile != null)
            {
                leashRadius = profile.GetExtFloat("leashRadiusM", enemy != null ? enemy.loseRange : 26f);
                chatterInterval = Mathf.Max(5f, profile.GetExtFloat("chatterIntervalSec", 11f));
                tauntCooldown = Mathf.Max(4f, profile.GetExtFloat("dynamicTauntCooldownSec", 9f));

                bool startsDormant = profile.idleBehavior == "StatueSleep"
                    || profile.idleBehavior == "LairSlumber"
                    || profile.idleBehavior == "LairThunderNap"
                    || profile.idleBehavior == "LairPreenEmbers"
                    || profile.idleBehavior == "HighPerchGaze"
                    || profile.idleBehavior == "OverlookCloudSea";

                ecoState = startsDormant ? EcoState.Dormant : EcoState.PatrolIdle;
                if (enemy != null)
                    enemy.IsBehaviorPausedByEcology = true;
            }

            patrolTarget = homePos;
            nextChatterAt = Time.time + UnityEngine.Random.Range(3.5f, chatterInterval);
            HookEvents();
        }

        void OnDestroy()
        {
            UnhookEvents();
        }

        void HookEvents()
        {
            HittableWorldProp.NoiseEmitted += HandleWorldNoise;
            CombatEventBus.OnEnemyStaggered += HandleEnemyStaggered;
            CombatEventBus.OnEnemyDefeated += HandleEnemyDefeated;

            playerTravel = FindObjectOfType<TravelController>();
            if (playerTravel != null)
                playerTravel.PerfectDodged += HandlePlayerPerfectDodge;
        }

        void UnhookEvents()
        {
            HittableWorldProp.NoiseEmitted -= HandleWorldNoise;
            CombatEventBus.OnEnemyStaggered -= HandleEnemyStaggered;
            CombatEventBus.OnEnemyDefeated -= HandleEnemyDefeated;
            if (playerTravel != null)
                playerTravel.PerfectDodged -= HandlePlayerPerfectDodge;
        }

        void Update()
        {
            if (profile == null) return;
            if (enemy != null && enemy.IsDead)
            {
                ecoState = EcoState.Defeated;
                return;
            }
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;

            if (playerTravel == null)
            {
                playerTravel = FindObjectOfType<TravelController>();
                if (playerTravel != null) playerTravel.PerfectDodged += HandlePlayerPerfectDodge;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Transform playerTr = playerTravel != null ? playerTravel.transform
                : (enemy != null ? enemy.TargetPlayer : null);

            // 若玩家抢先攻击导致已进入战斗，立即结束休眠/威慑交由 AI 接管
            if (enemy != null && enemy.IsEngaged && ecoState != EcoState.Combat && ecoState != EcoState.ReturningToLair)
            {
                ecoState = EcoState.Combat;
                enemy.IsBehaviorPausedByEcology = false;
                nextTauntAt = Time.time + tauntCooldown * 0.7f;
            }

            // 监听筋斗云低空掠过反应
            if (profile.reactsToCloudFlight && Time.time >= nextCloudReactAt)
            {
                var cloud = CloudSomersaultController.Instance;
                if (cloud != null && cloud.IsFlying)
                {
                    Vector3 cp = cloud.transform.position;
                    float horiz = Vector2.Distance(new Vector2(cp.x, cp.z), new Vector2(transform.position.x, transform.position.z));
                    if (horiz <= 26f && cp.y > transform.position.y + 2.0f)
                    {
                        nextCloudReactAt = Time.time + 12f;
                        noiseLookPoint = cp;
                        noiseLookUntil = Time.time + 2.5f;
                        ShowRandomLine(profile.cloudFlyoverLines, 3.4f, "cloud");
                        if (ecoState == EcoState.Dormant && profile.idleBehavior == "HighPerchGaze")
                            BeginWarning(playerTr);
                    }
                }
            }

            switch (ecoState)
            {
                case EcoState.Dormant:
                    TickDormant(playerTr, dt);
                    break;
                case EcoState.PatrolIdle:
                    TickPatrolIdle(playerTr, dt);
                    break;
                case EcoState.Warning:
                    TickWarning(playerTr, dt);
                    break;
                case EcoState.Combat:
                    TickCombat(playerTr, dt);
                    break;
                case EcoState.ReturningToLair:
                    TickReturnToLair(dt);
                    break;
            }
        }

        void TickDormant(Transform playerTr, float dt)
        {
            if (enemy != null) enemy.IsBehaviorPausedByEcology = true;

            if (Time.time < noiseLookUntil)
                FacePlanar(noiseLookPoint, dt * 0.6f);

            if (playerTr == null) return;
            float dist = PlanarDist(transform.position, playerTr.position);
            float distFromHome = PlanarDist(homePos, playerTr.position);
            float triggerDist = GetTriggerDetectDistance();

            // 秘境彩蛋 Boss 严格遵守领地界限，玩家在领地外只飘轻声氛围提示，绝不冲出打扰主路
            if (profile.territorialOnly && distFromHome > leashRadius * 0.85f)
            {
                if (dist <= bubbleVisibleRange && Time.time >= nextChatterAt)
                {
                    nextChatterAt = Time.time + chatterInterval;
                    ShowRandomLine(profile.idleBubbleLines, 3.6f, "idle");
                }
                return;
            }

            if (dist <= triggerDist)
            {
                BeginWarning(playerTr);
            }
            else if (dist <= bubbleVisibleRange && Time.time >= nextChatterAt)
            {
                nextChatterAt = Time.time + chatterInterval;
                ShowRandomLine(profile.idleBubbleLines, 3.4f, "idle");
            }
        }

        void TickPatrolIdle(Transform playerTr, float dt)
        {
            if (enemy != null) enemy.IsBehaviorPausedByEcology = true;

            if (Time.time < noiseLookUntil)
            {
                FacePlanar(noiseLookPoint, dt);
            }
            else if (profile.patrolRadiusM > 0.35f)
            {
                Vector3 toPt = patrolTarget - transform.position;
                toPt.y = 0f;
                if (toPt.magnitude < 0.6f)
                {
                    Vector2 r = UnityEngine.Random.insideUnitCircle * profile.patrolRadiusM;
                    patrolTarget = homePos + new Vector3(r.x, 0f, r.y);
                }
                else
                {
                    FacePlanar(patrolTarget, dt);
                    float walkSpeed = enemy != null ? enemy.baseMoveSpeed * 0.42f : 1.8f;
                    MoveSimple(toPt.normalized * (walkSpeed * dt));
                }
            }

            if (playerTr != null)
            {
                float dist = PlanarDist(transform.position, playerTr.position);
                if (dist <= bubbleVisibleRange && Time.time >= nextChatterAt)
                {
                    nextChatterAt = Time.time + chatterInterval + UnityEngine.Random.Range(-1.5f, 2.5f);
                    ShowRandomLine(profile.idleBubbleLines, 3.6f, "idle");
                }

                float triggerDist = GetTriggerDetectDistance();
                if (dist <= triggerDist)
                {
                    BeginWarning(playerTr);
                }
            }
        }

        void BeginWarning(Transform playerTr)
        {
            if (ecoState == EcoState.Warning || ecoState == EcoState.Combat) return;
            ecoState = EcoState.Warning;
            warningTimer = Mathf.Max(0.45f, profile.warningDurationSec);
            if (enemy != null) enemy.IsBehaviorPausedByEcology = true;

            SpawnWakeVfx();
            ShowRandomLine(profile.warningLines, Mathf.Max(2.8f, warningTimer + 1.2f), "warning");
        }

        void TickWarning(Transform playerTr, float dt)
        {
            if (playerTr != null)
                FacePlanar(playerTr.position, dt);

            warningTimer -= dt;
            if (warningTimer <= 0f)
            {
                ecoState = EcoState.Combat;
                nextTauntAt = Time.time + tauntCooldown;
                if (enemy != null)
                {
                    enemy.IsBehaviorPausedByEcology = false;
                    enemy.ForceSetEngaged(true);
                }
            }
        }

        void TickCombat(Transform playerTr, float dt)
        {
            if (enemy != null) enemy.IsBehaviorPausedByEcology = false;

            // 秘境 Boss 严守领地拴绳半径，超出则脱战返回秘境
            if (profile.territorialOnly && PlanarDist(transform.position, homePos) > leashRadius)
            {
                ecoState = EcoState.ReturningToLair;
                if (enemy != null)
                {
                    enemy.ForceSetEngaged(false);
                    enemy.IsBehaviorPausedByEcology = true;
                }
                return;
            }

            if (enemy != null && !enemy.IsEngaged)
            {
                ecoState = profile.patrolRadiusM > 0.35f ? EcoState.PatrolIdle : EcoState.Dormant;
                enemy.IsBehaviorPausedByEcology = true;
                return;
            }

            if (Time.time >= nextTauntAt && profile.combatTauntLines != null && profile.combatTauntLines.Length > 0)
            {
                nextTauntAt = Time.time + tauntCooldown + UnityEngine.Random.Range(0f, 3.5f);
                ShowRandomLine(profile.combatTauntLines, 3.0f, "taunt");
            }
        }

        void TickReturnToLair(float dt)
        {
            if (enemy != null) enemy.IsBehaviorPausedByEcology = true;
            Vector3 toHome = homePos - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= 1.5f)
            {
                ecoState = EcoState.Dormant;
                return;
            }
            FacePlanar(homePos, dt);
            float spd = enemy != null ? enemy.baseMoveSpeed * 0.9f : 4.0f;
            MoveSimple(toHome.normalized * (spd * dt));
        }

        void HandleWorldNoise(Vector3 noisePos, string subType)
        {
            if (profile == null || !profile.reactsToBellOrNoise) return;
            if (ecoState == EcoState.Combat || ecoState == EcoState.Defeated) return;
            if (PlanarDist(transform.position, noisePos) > 22f) return;

            noiseLookPoint = noisePos;
            noiseLookUntil = Time.time + 3.2f;

            if (ecoState == EcoState.Dormant && profile.idleBehavior == "StatueSleep")
            {
                SpawnWakeVfx();
                ShowRandomLine(profile.warningLines, 3.0f, "warning");
                ecoState = EcoState.PatrolIdle;
            }
            else if (profile.idleBubbleLines != null && profile.idleBubbleLines.Length > 0)
            {
                ShowBubble("……方才何处作响？", 2.6f);
            }
        }

        void HandleEnemyStaggered(string mId, Vector3 pos, string reason)
        {
            if (profile == null || ecoState == EcoState.Defeated) return;
            if (enemy != null && mId == enemy.monsterId && Vector3.Distance(pos, transform.position) < 2.5f)
            {
                ShowRandomLine(profile.staggerReactLines, 2.8f, "stagger");
            }
        }

        void HandleEnemyDefeated(string mId, string dispName, Vector3 pos, bool isBoss)
        {
            if (profile == null) return;
            if (enemy != null && mId == enemy.monsterId && Vector3.Distance(pos, transform.position) < 2.5f)
            {
                ecoState = EcoState.Defeated;
                if (profile.defeatLastWords != null && profile.defeatLastWords.Length > 0)
                {
                    int idx = UnityEngine.Random.Range(0, profile.defeatLastWords.Length);
                    string line = profile.defeatLastWords[idx];
                    Toast.Show($"{dispName}：「{line}」", 3.0f);
                    VoiceDirector.EnsureExists().PlayMonsterCue(mId, "defeat", idx, transform, isBoss, cooldownSec: 0f, pitchJitter: 0f);
                }
            }
        }

        void HandlePlayerPerfectDodge(DamageInfo info)
        {
            if (profile == null || ecoState != EcoState.Combat) return;
            if (Time.time < nextDodgeReactAt) return;
            if (info.source != gameObject) return;
            nextDodgeReactAt = Time.time + tauntCooldown;
            ShowRandomLine(profile.playerDodgeReactLines, 2.8f, "dodge");
        }

        float GetTriggerDetectDistance()
        {
            float baseDetect = enemy != null ? enemy.detectRange : 15f;
            if (profile.territorialOnly)
                return Mathf.Min(baseDetect, leashRadius * 0.72f);
            return baseDetect;
        }

        void ShowRandomLine(string[] lines, float duration, string cueKey = null)
        {
            if (lines == null || lines.Length == 0) return;
            int idx = UnityEngine.Random.Range(0, lines.Length);
            ShowBubble(lines[idx], duration);

            if (!string.IsNullOrEmpty(cueKey) && profile != null)
            {
                bool isBoss = enemy != null && (enemy.IsBoss || enemy.IsMiniBoss);
                string mId = !string.IsNullOrEmpty(profile.monsterId) ? profile.monsterId : (enemy != null ? enemy.monsterId : "");
                float cd = cueKey == "idle" ? 8f : (cueKey == "warning" ? 3f : 2.5f);
                VoiceDirector.EnsureExists().PlayMonsterCue(mId, cueKey, idx, transform, isBoss, cooldownSec: cd);
            }
        }

        void ShowBubble(string text, float duration)
        {
            if (string.IsNullOrEmpty(text)) return;
            activeBubble = text;
            bubbleDuration = Mathf.Max(1.2f, duration);
            bubbleUntil = Time.time + bubbleDuration;
        }

        void SpawnWakeVfx()
        {
            if (customWakeVfxPrefab != null)
            {
                var inst = Instantiate(customWakeVfxPrefab, transform.position + Vector3.up * 1.1f, Quaternion.identity);
                Destroy(inst, 2.0f);
                return;
            }

            Color glow = InkGoldUI.KunlunCyan;
            string hex = profile != null ? profile.GetExt("wakeGlowColor") : "";
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
                glow = parsed;

            EnsureGlowTex();
            var go = new GameObject("Ecology_WakeVFX");
            go.transform.position = transform.position + Vector3.up * 1.15f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.7f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.50f);
            main.startColor = new Color(glow.r, glow.g, glow.b, 0.75f);
            var emit = ps.emission;
            emit.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.65f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = softGlowTex };
            Vfx.ApplyColor(mat, Color.white);
            pr.sharedMaterial = mat;
            ps.Emit(14);
            Destroy(go, 1.25f);
        }

        static void EnsureGlowTex()
        {
            if (softGlowTex != null) return;
            const int sz = 64;
            softGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.3f);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
            softGlowTex.SetPixels(px);
            softGlowTex.Apply(false, true);
        }

        void FacePlanar(Vector3 target, float dt)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            Quaternion rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-6f * dt));
        }

        void MoveSimple(Vector3 delta)
        {
            var cc = GetComponent<CharacterController>();
            if (cc != null && cc.enabled) cc.Move(delta + Vector3.down * (9.8f * Time.deltaTime));
            else transform.position += delta;
        }

        static float PlanarDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(activeBubble) || Time.time >= bubbleUntil) return;
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;

            var cam = Camera.main;
            if (cam == null) return;

            float camDist = Vector3.Distance(cam.transform.position, transform.position);
            float maxDist = enemy != null && (enemy.IsBoss || enemy.IsMiniBoss) ? 32f : bubbleVisibleRange;
            if (camDist > maxDist) return;

            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * bubbleHeightOffset);
            if (sp.z <= 0.1f) return;

            float distFade = 1f - Mathf.Clamp01((camDist - maxDist * 0.72f) / Mathf.Max(1f, maxDist * 0.28f));
            float timeLeft = bubbleUntil - Time.time;
            float timeFade = Mathf.Clamp01(timeLeft / 0.45f);
            float alpha = distFade * timeFade;
            if (alpha <= 0.02f) return;

            GUI.depth = 6;
            float s = InkGoldUI.FitScale;
            int fontSize = Mathf.RoundToInt(13f * s);
            float w = Mathf.Clamp(activeBubble.Length * 13.5f * s + 28f * s, 120f * s, 320f * s);
            float h = activeBubble.Length > 20 ? 44f * s : 28f * s;

            Rect r = new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h, w, h);
            // 克制深青墨半透明飘浮细框（绝非白底漫画框）
            InkGoldUI.Fill(r, new Color(0.024f, 0.042f, 0.048f, 0.76f * alpha));
            InkGoldUI.DrawFadeHairline(new Rect(r.x, r.y, r.width, 1f),
                new Color(InkGoldUI.KunlunCyan.r, InkGoldUI.KunlunCyan.g, InkGoldUI.KunlunCyan.b, 0.52f * alpha));
            InkGoldUI.DrawFadeHairline(new Rect(r.x, r.yMax - 1f, r.width, 1f),
                new Color(0.76f, 0.66f, 0.46f, 0.42f * alpha));
            InkGoldUI.DrawText(new Rect(r.x + 10f * s, r.y + 2f * s, r.width - 20f * s, r.height - 4f * s),
                activeBubble, InkGoldUI.ScrollFont, fontSize, InkGoldUI.JadeWhite, TextAnchor.MiddleCenter, FontStyle.Normal, false, alpha * 0.94f);
        }
    }
}
