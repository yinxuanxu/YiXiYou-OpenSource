using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.NpcMind;
using Zaomeng.Systems.Settings;

namespace Zaomeng.Systems.Audio
{
    public enum VoicePriority
    {
        None = 0,
        AmbientBubble = 1,
        CombatBark = 2,
        BossImportant = 3,
        Dialogue = 4
    }

    /// <summary>
    /// 《忆西游》统一角色语音导演（零耦合、数据约定驱动、支持未来实时嘴型信号口）：
    /// - 四级优先级防叠音队列：Dialogue(4) > BossImportant(3) > CombatBark(2) > AmbientBubble(1)；
    /// - 播人声时平滑压低背景音乐与环境音（DuckGain 供 NineHeavenAudioManager / NineHeavenAudioDirector 消费）；
    /// - 正式对话与主角战斗气声走 2D 贴耳清晰通道，NPC 路过冒泡与怪物/Boss 喊话走 3D 空间池；
    /// - 预留 WukongLipEnvelope (0..1) 实时声波包络输出，供新版猴哥面部定稿后零返工接入嘴型联动；
    /// - 缺失音频静默缓存跳过，绝不报错、绝不重复打磁盘。
    /// </summary>
    public sealed class VoiceDirector : MonoBehaviour
    {
        public static VoiceDirector Instance { get; private set; }

        /// <summary>背景音乐/环境音平滑压低增益（1.0 = 正常，播人声时自动下压至 0.52~0.78）。</summary>
        public static float DuckGain { get; private set; } = 1f;

        /// <summary>猴哥当前发声的实时音量包络（0..1），供未来新版猴哥模型接入 LipSync 使用。</summary>
        public static float WukongLipEnvelope { get; private set; }

        public static bool IsDialogueSpeaking =>
            Instance != null && Instance.dialogue2DSource != null && Instance.dialogue2DSource.isPlaying;

        [Header("语音总音量")]
        [SerializeField, Range(0f, 1.5f)] float dialogueVolume = 0.96f;
        [SerializeField, Range(0f, 1.5f)] float combatVoiceVolume = 0.90f;
        [SerializeField, Range(0f, 1.5f)] float worldVoiceVolume = 0.88f;

        const int WorldPoolSize = 4;

        sealed class VoiceSlot
        {
            public AudioSource Source;
            public VoicePriority Priority;
            public string SpeakerTag;
            public Transform FollowTarget;
        }

        static readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, List<AudioClip>> variantCache = new Dictionary<string, List<AudioClip>>();
        static readonly Dictionary<string, int> lastVariantIdx = new Dictionary<string, int>();
        static readonly Dictionary<string, float> cooldownUntil = new Dictionary<string, float>();

        AudioSource dialogue2DSource;
        string dialogueSpeakerTag = "";
        VoiceSlot[] worldPool;
        readonly float[] lipSampleBuf = new float[256];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            DuckGain = 1f;
            WukongLipEnvelope = 0f;
            clipCache.Clear();
            variantCache.Clear();
            lastVariantIdx.Clear();
            cooldownUntil.Clear();
        }

        public static VoiceDirector EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<VoiceDirector>();
            if (Instance != null) return Instance;

            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<VoiceDirector>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            dialogue2DSource = CreateVoiceSource("VoiceDirector_Dialogue2D", is3D: false);
            dialogue2DSource.ignoreListenerPause = true;

            worldPool = new VoiceSlot[WorldPoolSize];
            for (int i = 0; i < WorldPoolSize; i++)
            {
                worldPool[i] = new VoiceSlot
                {
                    Source = CreateVoiceSource($"VoiceDirector_World3D_{i}", is3D: true),
                    Priority = VoicePriority.None,
                    SpeakerTag = ""
                };
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                DuckGain = 1f;
                WukongLipEnvelope = 0f;
            }
        }

        AudioSource CreateVoiceSource(string goName, bool is3D)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = is3D ? 0.85f : 0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 4.5f;
            src.maxDistance = 42f;
            src.dopplerLevel = 0f;
            src.volume = 1f;
            return src;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            VoicePriority highest = VoicePriority.None;
            AudioSource wukongActiveSource = null;

            if (dialogue2DSource != null && dialogue2DSource.isPlaying)
            {
                highest = VoicePriority.Dialogue;
                if (IsWukongSpeaker(dialogueSpeakerTag))
                    wukongActiveSource = dialogue2DSource;
            }

            if (worldPool != null)
            {
                for (int i = 0; i < worldPool.Length; i++)
                {
                    var slot = worldPool[i];
                    if (slot == null || slot.Source == null) continue;
                    if (!slot.Source.isPlaying)
                    {
                        slot.Priority = VoicePriority.None;
                        slot.FollowTarget = null;
                        continue;
                    }

                    if (slot.FollowTarget != null)
                        slot.Source.transform.position = slot.FollowTarget.position + Vector3.up * 1.6f;

                    if (slot.Priority > highest)
                        highest = slot.Priority;

                    if (wukongActiveSource == null && IsWukongSpeaker(slot.SpeakerTag))
                        wukongActiveSource = slot.Source;
                }
            }

            // 1. 背景音乐平滑 Ducking
            float targetDuck = highest >= VoicePriority.BossImportant ? 0.52f
                             : (highest == VoicePriority.CombatBark ? 0.80f
                             : (highest == VoicePriority.AmbientBubble ? 0.72f : 1f));
            float duckSpeed = targetDuck < DuckGain ? 5.5f : 2.4f;
            DuckGain = Mathf.MoveTowards(DuckGain, targetDuck, dt * duckSpeed);

            // 2. 预留猴哥实时声波包络（供新版猴哥模型最终定稿后直接驱动嘴型）
            float targetLip = 0f;
            if (wukongActiveSource != null && wukongActiveSource.isPlaying)
            {
                wukongActiveSource.GetOutputData(lipSampleBuf, 0);
                float sumSq = 0f;
                for (int i = 0; i < lipSampleBuf.Length; i++)
                    sumSq += lipSampleBuf[i] * lipSampleBuf[i];
                float rms = Mathf.Sqrt(sumSq / lipSampleBuf.Length);
                targetLip = Mathf.Clamp01(rms * 4.8f);
            }
            WukongLipEnvelope = Mathf.Lerp(WukongLipEnvelope, targetLip, 1f - Mathf.Exp(-24f * dt));
        }

        static bool IsWukongSpeaker(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return false;
            return speaker == "Wukong" || speaker.Contains("悟空") || speaker.Contains("大圣");
        }

        // =========================================================================
        // 1. 正式对话界面语音（最高优先级，2D 清晰播放）
        // =========================================================================
        public bool PlayDialogueLine(string treeId, string nodeId, string explicitVoicePath, string speaker)
        {
            StopDialogue();
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(explicitVoicePath))
                clip = LoadCachedClip(explicitVoicePath);
            if (clip == null && !string.IsNullOrEmpty(treeId) && !string.IsNullOrEmpty(nodeId))
                clip = LoadCachedClip($"Voice/Dialogue/{treeId}_{nodeId}");
            if (clip == null) return false;

            // 压掉正在播的低优先级冒泡与战斗喊话
            StopWorldBelow(VoicePriority.Dialogue);

            dialogueSpeakerTag = speaker ?? "";
            dialogue2DSource.pitch = 1f;
            dialogue2DSource.volume = dialogueVolume * GameSettingsManager.VoiceVolume;
            dialogue2DSource.clip = clip;
            dialogue2DSource.Play();
            return true;
        }

        public void StopDialogue()
        {
            if (dialogue2DSource != null && dialogue2DSource.isPlaying)
                dialogue2DSource.Stop();
            dialogueSpeakerTag = "";
        }

        // =========================================================================
        // 2. NPC 头顶冒泡 / 靠近招呼语音（3D 空间，精确匹配文本）
        // =========================================================================
        public bool PlayNpcBubble(string npcId, string lineText, Transform speakerTransform, float cooldownSec = 3.5f)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(lineText)) return false;
            if (IsDialogueSpeaking) return false;

            string cdKey = "npc_" + npcId;
            if (IsOnCooldown(cdKey)) return false;

            string path = ResolveNpcMindClipPath(npcId, lineText);
            if (string.IsNullOrEmpty(path)) return false;

            AudioClip clip = LoadCachedClip(path);
            if (clip == null) return false;

            if (!PlayWorldInternal(clip, VoicePriority.AmbientBubble, npcId, speakerTransform,
                    worldVoiceVolume * GameSettingsManager.VoiceVolume, 1f, is2D: false))
                return false;

            SetCooldown(cdKey, cooldownSec);
            return true;
        }

        static string ResolveNpcMindClipPath(string npcId, string lineText)
        {
            var profile = NpcMindCatalog.Get(npcId);
            if (profile == null) return null;

            int idx = FindLineIndex(profile.idleLines, lineText);
            if (idx >= 0) return $"Voice/Npc/{npcId}/idle_{idx}";

            idx = FindLineIndex(profile.approachLowTrustLines, lineText);
            if (idx >= 0) return $"Voice/Npc/{npcId}/approach_lo_{idx}";

            idx = FindLineIndex(profile.approachHighTrustLines, lineText);
            if (idx >= 0) return $"Voice/Npc/{npcId}/approach_hi_{idx}";

            idx = FindLineIndex(profile.combatLines, lineText);
            if (idx >= 0) return $"Voice/Npc/{npcId}/combat_{idx}";

            idx = FindLineIndex(profile.postCombatLines, lineText);
            if (idx >= 0) return $"Voice/Npc/{npcId}/post_combat_{idx}";

            if (profile.memoryReactions != null)
            {
                for (int i = 0; i < profile.memoryReactions.Length; i++)
                {
                    var mr = profile.memoryReactions[i];
                    if (mr != null && mr.line == lineText && !string.IsNullOrEmpty(mr.memoryOrFlagKey))
                        return $"Voice/Npc/{npcId}/memory_{mr.memoryOrFlagKey}";
                }
            }
            return null;
        }

        static int FindLineIndex(string[] arr, string lineText)
        {
            if (arr == null) return -1;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] == lineText) return i;
            return -1;
        }

        // =========================================================================
        // 3. 怪物 / 精英 / Boss 喊话与兽吼（3D 空间，Boss 可压制普通冒泡）
        // =========================================================================
        public bool PlayMonsterCue(
            string monsterId,
            string cueKey,
            int exactIndex,
            Transform speakerTransform,
            bool isBoss,
            float cooldownSec = 2.5f,
            float pitchJitter = 0.04f)
        {
            if (string.IsNullOrEmpty(monsterId) || string.IsNullOrEmpty(cueKey)) return false;
            if (IsDialogueSpeaking) return false;

            string cdKey = $"mon_{monsterId}_{cueKey}";
            if (cooldownSec > 0f && IsOnCooldown(cdKey)) return false;

            AudioClip clip = ResolveMonsterClip(monsterId, cueKey, exactIndex);
            if (clip == null) return false;

            VoicePriority prio = isBoss ? VoicePriority.BossImportant : VoicePriority.CombatBark;
            float vol = isBoss ? Mathf.Min(1.05f, worldVoiceVolume * 1.12f) : worldVoiceVolume;
            float pitch = pitchJitter > 0f ? Random.Range(1f - pitchJitter, 1f + pitchJitter) : 1f;

            // Boss 关键台词/转阶段吼叫提高清晰度，略微拉向 2D 以防拉远听不清
            bool forceNear2D = isBoss && (cueKey == "phase2_roar" || cueKey == "defeat" || cueKey == "engage" || cueKey == "gatebreaker");
            if (!PlayWorldInternal(clip, prio, monsterId, speakerTransform, vol, pitch, is2D: forceNear2D))
                return false;

            if (cooldownSec > 0f) SetCooldown(cdKey, cooldownSec);
            return true;
        }

        AudioClip ResolveMonsterClip(string monsterId, string cueKey, int exactIndex)
        {
            // 1. 优先精确索引（用于带台词字幕的天兵/巨灵神，保证声字完全一致）
            if (exactIndex >= 0)
            {
                var exact = LoadCachedClip($"Voice/Monster/{monsterId}/{cueKey}_{exactIndex}");
                if (exact != null) return exact;
            }

            // 2. 尝试单文件或变体池（用于兽吼、石傀震鸣、Boss 转阶段怒吼）
            var direct = LoadCachedClip($"Voice/Monster/{monsterId}/{cueKey}");
            if (direct != null) return direct;

            var variant = PickVariant($"Voice/Monster/{monsterId}/{cueKey}");
            if (variant != null) return variant;

            // 3. 族系安全降级（炎/寒/雷岩傀 -> 古道石傀，苍角土蝼首 -> 土蝼，玄尾钦原王 -> 钦原，金甲仙卫 -> 巡阶天兵）
            string family = ResolveMonsterFamilyFallback(monsterId);
            if (!string.IsNullOrEmpty(family))
            {
                if (exactIndex >= 0)
                {
                    var fExact = LoadCachedClip($"Voice/Monster/{family}/{cueKey}_{exactIndex}");
                    if (fExact != null) return fExact;
                }
                var fDirect = LoadCachedClip($"Voice/Monster/{family}/{cueKey}");
                if (fDirect != null) return fDirect;
                return PickVariant($"Voice/Monster/{family}/{cueKey}");
            }
            return null;
        }

        static string ResolveMonsterFamilyFallback(string monsterId)
        {
            switch (monsterId)
            {
                case "MON_FLAME_CONSTRUCT":
                case "MON_FROST_CONSTRUCT":
                case "MON_THUNDER_CONSTRUCT":
                    return "MON_STONE_CONSTRUCT";
                case "MON_TULOU_ALPHA":
                    return "MON_TULOU";
                case "MON_QINYUAN_MATRIARCH":
                    return "MON_QINYUAN";
                case "MON_CELESTIAL_ELITE":
                    return "MON_CELESTIAL_GUARD";
                default:
                    return null;
            }
        }

        // =========================================================================
        // 4. 猴哥（黑悟空风格）战斗气声、怒吼、痛呼与闪避冷哼
        // =========================================================================
        public bool PlayWukongCombatCue(
            string cueKey,
            float chance = 1f,
            float cooldownSec = 1.6f,
            float volumeScale = 1f,
            float pitchJitter = 0.03f)
        {
            if (string.IsNullOrEmpty(cueKey)) return false;
            if (IsDialogueSpeaking) return false;

            string cdKey = "wk_" + cueKey;
            if (cooldownSec > 0f && IsOnCooldown(cdKey)) return false;
            if (chance < 0.999f && Random.value > chance) return false;

            // 同一时间避免猴哥自身气声叠播
            if (IsSpeakerBusy("Wukong")) return false;

            AudioClip clip = PickVariant($"Voice/Wukong/Combat/{cueKey}");
            if (clip == null) clip = LoadCachedClip($"Voice/Wukong/Combat/{cueKey}");
            if (clip == null) return false;

            float pitch = pitchJitter > 0f ? Random.Range(1f - pitchJitter, 1f + pitchJitter) : 1f;
            if (!PlayWorldInternal(clip, VoicePriority.CombatBark, "Wukong", null,
                    combatVoiceVolume * volumeScale, pitch, is2D: true))
                return false;

            if (cooldownSec > 0f) SetCooldown(cdKey, cooldownSec);
            return true;
        }

        // =========================================================================
        // 内部调度与资源缓存
        // =========================================================================
        bool PlayWorldInternal(
            AudioClip clip,
            VoicePriority priority,
            string speakerTag,
            Transform followTarget,
            float volume,
            float pitch,
            bool is2D)
        {
            if (clip == null || worldPool == null) return false;

            // Boss 关键台词可打断低优先级杂音
            if (priority >= VoicePriority.BossImportant)
                StopWorldBelow(priority);

            // 若已有更高优先级正在播，不打断低级冒泡
            for (int i = 0; i < worldPool.Length; i++)
            {
                if (worldPool[i].Source.isPlaying && worldPool[i].Priority > priority && priority == VoicePriority.AmbientBubble)
                    return false;
            }

            VoiceSlot chosen = null;
            for (int i = 0; i < worldPool.Length; i++)
            {
                if (!worldPool[i].Source.isPlaying)
                {
                    chosen = worldPool[i];
                    break;
                }
            }
            if (chosen == null)
            {
                // 抢占优先级最低的槽位
                VoiceSlot lowest = worldPool[0];
                for (int i = 1; i < worldPool.Length; i++)
                    if (worldPool[i].Priority < lowest.Priority) lowest = worldPool[i];
                if (lowest.Priority > priority) return false;
                chosen = lowest;
                chosen.Source.Stop();
            }

            chosen.Priority = priority;
            chosen.SpeakerTag = speakerTag ?? "";
            chosen.FollowTarget = is2D ? null : followTarget;
            chosen.Source.spatialBlend = is2D ? 0f : 0.85f;
            if (!is2D && followTarget != null)
                chosen.Source.transform.position = followTarget.position + Vector3.up * 1.6f;

            chosen.Source.pitch = Mathf.Clamp(pitch, 0.75f, 1.30f);
            chosen.Source.volume = Mathf.Clamp01(volume);
            chosen.Source.clip = clip;
            chosen.Source.Play();
            return true;
        }

        void StopWorldBelow(VoicePriority threshold)
        {
            if (worldPool == null) return;
            for (int i = 0; i < worldPool.Length; i++)
            {
                if (worldPool[i].Source.isPlaying && worldPool[i].Priority < threshold)
                {
                    worldPool[i].Source.Stop();
                    worldPool[i].Priority = VoicePriority.None;
                    worldPool[i].FollowTarget = null;
                }
            }
        }

        bool IsSpeakerBusy(string speakerTag)
        {
            if (worldPool == null) return false;
            for (int i = 0; i < worldPool.Length; i++)
                if (worldPool[i].Source.isPlaying && worldPool[i].SpeakerTag == speakerTag)
                    return true;
            return false;
        }

        static bool IsOnCooldown(string key)
        {
            return cooldownUntil.TryGetValue(key, out float until) && Time.unscaledTime < until;
        }

        static void SetCooldown(string key, float seconds)
        {
            cooldownUntil[key] = Time.unscaledTime + seconds;
        }

        static AudioClip LoadCachedClip(string resourcesPath)
        {
            if (string.IsNullOrEmpty(resourcesPath)) return null;
            if (clipCache.TryGetValue(resourcesPath, out AudioClip cached))
                return cached;

            var clip = Resources.Load<AudioClip>(resourcesPath);
            clipCache[resourcesPath] = clip; // 包括 null 负缓存，避免重复 Resources.Load
            return clip;
        }

        static AudioClip PickVariant(string prefix)
        {
            if (!variantCache.TryGetValue(prefix, out var list))
            {
                list = new List<AudioClip>(5);
                for (int i = 0; i < 6; i++)
                {
                    var c = LoadCachedClip($"{prefix}_{i}");
                    if (c != null) list.Add(c);
                }
                variantCache[prefix] = list;
            }
            if (list.Count == 0) return null;
            if (list.Count == 1) return list[0];

            lastVariantIdx.TryGetValue(prefix, out int prev);
            int idx = Random.Range(0, list.Count);
            if (idx == prev) idx = (idx + 1) % list.Count;
            lastVariantIdx[prefix] = idx;
            return list[idx];
        }
    }
}
