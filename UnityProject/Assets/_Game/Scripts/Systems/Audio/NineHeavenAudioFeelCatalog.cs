using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Audio
{
    [Serializable]
    public sealed class TierAmbienceDef
    {
        public string zoneId;
        public string ambiencePath;
        public string exploreBgmPath;
        public string footstepPrefix;
        public int footstepCount;
        public float volume;
    }

    [Serializable]
    public sealed class CombatBgmDef
    {
        public string skirmishLoop;
        public string bossPhase1;
        public string bossPhase2;
        public string bossVictory;
        public string underworldCavern;
    }

    [Serializable]
    public sealed class CombatFeelEventDef
    {
        public string eventKey;
        public string[] clips;
        public float volume;
        public float pitchJitter;
        public float hitstopSec;
        public float cameraShake;
    }

    [Serializable]
    public sealed class WorldInteractSfxDef
    {
        public string interactTag;
        public string clipPath;
        public float volume;
        public float radiusM;
        public bool alertEcology;
    }

    [Serializable]
    sealed class AudioFeelRootJson
    {
        public int schemaVersion;
        public string contentRevision;
        public TierAmbienceDef[] tierAmbience;
        public CombatBgmDef combatBgm;
        public CombatFeelEventDef[] combatFeelEvents;
        public WorldInteractSfxDef[] worldInteractSfx;
    }

    /// <summary>
    /// 九重天音频与打击感配置目录：直接读取 Resources/Data/NineHeaven/audio_feel_nine_heaven.json，
    /// 驱动 9 重环境音/探索曲/地形脚步、11 类战斗打击感事件（音效+音高抖动+顿帧+震屏）与 5 类世界交互音效。
    /// </summary>
    public static class NineHeavenAudioFeelCatalog
    {
        const string ResourcePath = "Data/NineHeaven/audio_feel_nine_heaven";

        static bool loaded;
        static readonly List<TierAmbienceDef> tierAmbienceList = new List<TierAmbienceDef>();
        static readonly Dictionary<string, TierAmbienceDef> tierByZone = new Dictionary<string, TierAmbienceDef>();
        static readonly Dictionary<string, CombatFeelEventDef> feelByKey = new Dictionary<string, CombatFeelEventDef>();
        static readonly Dictionary<string, WorldInteractSfxDef> interactByTag = new Dictionary<string, WorldInteractSfxDef>();
        static CombatBgmDef combatBgm;

        public static bool IsLoaded => loaded;
        public static IReadOnlyList<TierAmbienceDef> TierAmbiences => tierAmbienceList;
        public static CombatBgmDef CombatBgm => combatBgm;
        public static int CombatFeelCount => feelByKey.Count;
        public static int WorldInteractCount => interactByTag.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            tierAmbienceList.Clear();
            tierByZone.Clear();
            feelByKey.Clear();
            interactByTag.Clear();
            combatBgm = null;
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            tierAmbienceList.Clear();
            tierByZone.Clear();
            feelByKey.Clear();
            interactByTag.Clear();
            combatBgm = null;

            var ta = Resources.Load<TextAsset>(ResourcePath);
            if (ta == null || string.IsNullOrEmpty(ta.text))
            {
                Debug.LogWarning($"[AudioFeel] 未找到配置文件：Resources/{ResourcePath}.json");
                return;
            }

            try
            {
                var root = JsonUtility.FromJson<AudioFeelRootJson>(ta.text);
                if (root == null) return;

                combatBgm = root.combatBgm;

                if (root.tierAmbience != null)
                {
                    for (int i = 0; i < root.tierAmbience.Length; i++)
                    {
                        var t = root.tierAmbience[i];
                        if (t == null || string.IsNullOrEmpty(t.zoneId)) continue;
                        tierAmbienceList.Add(t);
                        tierByZone[t.zoneId] = t;
                    }
                }

                if (root.combatFeelEvents != null)
                {
                    for (int i = 0; i < root.combatFeelEvents.Length; i++)
                    {
                        var ev = root.combatFeelEvents[i];
                        if (ev == null || string.IsNullOrEmpty(ev.eventKey)) continue;
                        feelByKey[ev.eventKey] = ev;
                    }
                }

                if (root.worldInteractSfx != null)
                {
                    for (int i = 0; i < root.worldInteractSfx.Length; i++)
                    {
                        var sfx = root.worldInteractSfx[i];
                        if (sfx == null || string.IsNullOrEmpty(sfx.interactTag)) continue;
                        interactByTag[sfx.interactTag] = sfx;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AudioFeel] 解析 audio_feel_nine_heaven.json 失败：{ex.Message}");
            }
        }

        public static TierAmbienceDef GetTierAmbience(string zoneId)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(zoneId) && tierByZone.TryGetValue(zoneId, out var def))
                return def;
            return null;
        }

        public static TierAmbienceDef GetTierAmbienceByOrder(int order1Based)
        {
            EnsureLoaded();
            int idx = Mathf.Clamp(order1Based - 1, 0, Mathf.Max(0, tierAmbienceList.Count - 1));
            return idx < tierAmbienceList.Count ? tierAmbienceList[idx] : null;
        }

        public static CombatFeelEventDef GetCombatFeel(string eventKey)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(eventKey) && feelByKey.TryGetValue(eventKey, out var def))
                return def;
            return null;
        }

        public static WorldInteractSfxDef GetWorldInteract(string interactTag)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(interactTag) && interactByTag.TryGetValue(interactTag, out var def))
                return def;
            return null;
        }
    }
}
