using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Narrative;

namespace Zaomeng.Systems.Cutscene
{
    [Serializable]
    public sealed class CutsceneShotDef
    {
        public int shotIndex;
        public float durationSec;
        public string anchorId;
        public string cameraMove;
        public float fov;
        public string wukongAnim;
        public string npcId;
        public string npcAnim;
        public string speaker;
        public string subtitle;
        public string voicePath;
        public string sfxPath;
    }

    [Serializable]
    public sealed class CutsceneDef
    {
        public string id;
        public string title;
        public string zoneId;
        public string triggerFlag;
        public bool skippable;
        public bool letterbox = true;
        public float totalDurationSec;
        public string bgmPath;
        public CutsceneShotDef[] shots;
    }

    [Serializable]
    public sealed class L3StoryVideoDef
    {
        public string id;
        public string title;
        public string realmId;
        public string triggerEvent;
        public string videoResourcePath;
        public string loopHandoffVideoPath;
        public float durationSec;
        public string aspectMask;
        public float skippableAfterSec;
        public string handoffScene;
        public string handoffAnchorId;
        public StoryVideoSubtitleLine[] voiceScript;
    }

    [Serializable]
    sealed class CutsceneRootJson
    {
        public int schemaVersion = 0;
        public string contentRevision = null;
        public L3StoryVideoDef[] l3StoryVideos = null;
        public CutsceneDef[] cutscenes = null;
    }

    /// <summary>
    /// 九重天电影过场与 L3 电影钩子目录：
    /// - 优先合并 S 级叙事包 cutscenes_upper_act_s_tier.json（含 9 场 L2 实机多机位过场 + 2 场 L3 全屏电影钩子）；
    /// - 零破坏保留原 Resources/Data/NineHeaven/cutscenes_nine_heaven.json 中未被覆写的条目。
    /// </summary>
    public static class NineHeavenCutsceneCatalog
    {
        const string BaseResourcePath = "Data/NineHeaven/cutscenes_nine_heaven";

        static bool loaded;
        static readonly List<CutsceneDef> all = new List<CutsceneDef>();
        static readonly Dictionary<string, CutsceneDef> byId = new Dictionary<string, CutsceneDef>();
        static readonly Dictionary<string, CutsceneDef> byTriggerFlag = new Dictionary<string, CutsceneDef>();

        static readonly List<L3StoryVideoDef> allL3Videos = new List<L3StoryVideoDef>();
        static readonly Dictionary<string, L3StoryVideoDef> l3ById = new Dictionary<string, L3StoryVideoDef>();
        static readonly Dictionary<string, L3StoryVideoDef> l3ByTrigger = new Dictionary<string, L3StoryVideoDef>();

        public static bool IsLoaded => loaded;
        public static IReadOnlyList<CutsceneDef> All { get { EnsureLoaded(); return all; } }
        public static IReadOnlyList<L3StoryVideoDef> AllL3Videos { get { EnsureLoaded(); return allL3Videos; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            all.Clear();
            byId.Clear();
            byTriggerFlag.Clear();
            allL3Videos.Clear();
            l3ById.Clear();
            l3ByTrigger.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            all.Clear();
            byId.Clear();
            byTriggerFlag.Clear();
            allL3Videos.Clear();
            l3ById.Clear();
            l3ByTrigger.Clear();

            // 1. 读取基线 5 场过场（零破坏原 JSON）
            var baseTa = Resources.Load<TextAsset>(BaseResourcePath);
            if (baseTa != null && !string.IsNullOrEmpty(baseTa.text))
                MergeJson(baseTa.text, isOverride: false);

            // 2. 优先叠加 S 级上篇过场包（9 场 L2 实机过场 + 2 场 L3 全屏电影钩子）
            string sTierJson = NineHeavenNarrativeSTierCatalog.TryLoadCutscenesSTierJson();
            if (!string.IsNullOrEmpty(sTierJson))
                MergeJson(sTierJson, isOverride: true);
        }

        static void MergeJson(string json, bool isOverride)
        {
            try
            {
                var root = JsonUtility.FromJson<CutsceneRootJson>(json);
                if (root == null) return;

                if (root.l3StoryVideos != null)
                {
                    for (int i = 0; i < root.l3StoryVideos.Length; i++)
                    {
                        var v = root.l3StoryVideos[i];
                        if (v == null || string.IsNullOrEmpty(v.id)) continue;
                        if (l3ById.ContainsKey(v.id))
                        {
                            for (int k = 0; k < allL3Videos.Count; k++)
                                if (allL3Videos[k].id == v.id) { allL3Videos[k] = v; break; }
                        }
                        else
                        {
                            allL3Videos.Add(v);
                        }
                        l3ById[v.id] = v;
                        if (!string.IsNullOrEmpty(v.triggerEvent))
                            l3ByTrigger[v.triggerEvent] = v;
                    }
                }

                if (root.cutscenes != null)
                {
                    for (int i = 0; i < root.cutscenes.Length; i++)
                    {
                        var cs = root.cutscenes[i];
                        if (cs == null || string.IsNullOrEmpty(cs.id)) continue;
                        if (byId.ContainsKey(cs.id))
                        {
                            if (!isOverride) continue;
                            for (int k = 0; k < all.Count; k++)
                                if (all[k].id == cs.id) { all[k] = cs; break; }
                        }
                        else
                        {
                            all.Add(cs);
                        }
                        byId[cs.id] = cs;
                        if (!string.IsNullOrEmpty(cs.triggerFlag))
                            byTriggerFlag[cs.triggerFlag] = cs;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Cutscene] 解析过场 JSON 失败 (override={isOverride})：{ex.Message}");
            }
        }

        public static CutsceneDef GetById(string cutsceneId)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(cutsceneId) && byId.TryGetValue(cutsceneId, out var cs))
                return cs;
            return null;
        }

        public static CutsceneDef GetByTriggerFlag(string flag)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(flag) && byTriggerFlag.TryGetValue(flag, out var cs))
                return cs;
            return null;
        }

        public static L3StoryVideoDef GetL3VideoByTrigger(string triggerEvent)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(triggerEvent) && l3ByTrigger.TryGetValue(triggerEvent, out var v))
                return v;
            return null;
        }

        public static L3StoryVideoDef GetL3VideoById(string videoId)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(videoId) && l3ById.TryGetValue(videoId, out var v))
                return v;
            return null;
        }
    }
}
