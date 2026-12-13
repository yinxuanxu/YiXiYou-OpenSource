using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Quest;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Map
{
    public enum MapMarkerKind
    {
        Waypoint,
        Watchtower,
        MainQuest,
        SideQuest,
        Npc,
        Lore,
        Collectible,
        Chest,
        Mechanism
    }

    public sealed class MapMarkerInfo
    {
        public string id;
        public string label;
        public string subLabel;
        public string zoneId;
        public string anchorId;
        public MapMarkerKind kind;
        public bool unlocked;
        public bool completed;
        public bool canTeleport;
        public bool hasWorldPosition;
        public Vector3 worldPosition;
        public Vector2 normalizedTierPos; // 单重详图内的兜底归一化位置 (0..1, 0..1)
    }

    /// <summary>
    /// 《忆西游》三界多层地图数据聚合注册表：
    /// 统一整合 map_tiers_nine_heaven.json、interactables_nine_heaven.json、QuestManager、DialogueCatalog 与 WorldAnchorRegistry，
    /// 向小地图 HUD 与 M 键全屏三界/九重沙盘提供实时数据视图。
    /// </summary>
    public static class WorldMapRegistry
    {
        static Transform cachedPlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            cachedPlayer = null;
        }

        public static Transform GetPlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = UnityEngine.Object.FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        public static string GetCurrentRealmId()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(sceneName))
            {
                if (sceneName.IndexOf("NineHeaven", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "NineHeaven";
                if (sceneName.IndexOf("Underworld", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "Underworld";
            }

            var uw = UnityEngine.Object.FindObjectOfType<UnderworldPreview>();
            if (uw != null && uw.mainCampaign && uw.WaitingForHeaven)
                return "Underworld";
            string saved = UnifiedSaveManager.Current.location.realmId;
            return string.IsNullOrEmpty(saved) ? "NineHeaven" : saved;
        }

        /// <summary>
        /// 计算玩家当前所在九重天重信息（优先通过最近 WorldAnchor 判定，回退 LevelLayout.TierAt）。
        /// </summary>
        public static NineHeavenTierDef GetCurrentNineHeavenTier()
        {
            MapDataCatalog.EnsureLoaded();
            var player = GetPlayer();
            if (player != null)
            {
                // 若场景已挂 WorldAnchor，优先按最近锚点的 zoneId 精确判定，完全兼容 1000m 新地形与 T3/T7 互换
                var anchors = WorldAnchorRegistry.All;
                float bestSqr = float.MaxValue;
                string bestZone = null;
                for (int i = 0; i < anchors.Count; i++)
                {
                    var a = anchors[i];
                    if (a == null || string.IsNullOrEmpty(a.zoneId)) continue;
                    float sqr = (a.transform.position - player.position).sqrMagnitude;
                    if (sqr < bestSqr && sqr <= 180f * 180f)
                    {
                        bestSqr = sqr;
                        bestZone = a.zoneId;
                    }
                }
                if (!string.IsNullOrEmpty(bestZone))
                {
                    var byAnchor = MapDataCatalog.GetTier(bestZone);
                    if (byAnchor != null) return byAnchor;
                }

                int legacyIdx = LevelLayout.TierAt(player.position.z);
                var byLegacy = MapDataCatalog.FindTierByLegacyIndex(legacyIdx);
                if (byLegacy != null) return byLegacy;
            }

            int savedOrder = Mathf.Clamp(UnifiedSaveManager.Current.location.tierIndex + 1, 1, 9);
            return MapDataCatalog.GetTierByActiveOrder(savedOrder);
        }

        /// <summary>玩家当前实时海拔（米）。</summary>
        public static float GetCurrentElevationMeters()
        {
            var player = GetPlayer();
            return player != null ? player.position.y : 0f;
        }

        /// <summary>判定某重迷雾是否已揭示。</summary>
        public static bool IsZoneFogRevealed(string zoneId)
        {
            var tier = MapDataCatalog.GetTier(zoneId);
            if (tier != null && tier.fogDefaultRevealed) return true;
            if (UnifiedSaveManager.IsFogZoneRevealed(zoneId)) return true;
            if (tier != null && !string.IsNullOrEmpty(tier.primaryWaypointId)
                && UnifiedSaveManager.IsWaypointUnlocked(tier.primaryWaypointId))
                return true;
            return false;
        }

        /// <summary>计算单重探索完成度（0..1）。</summary>
        public static float GetZoneExplorationProgress(string zoneId)
        {
            InteractableDataCatalog.EnsureLoaded();
            var all = InteractableDataCatalog.All;
            int total = 0;
            int done = 0;

            for (int i = 0; i < all.Count; i++)
            {
                var item = all[i];
                if (item.zoneId != zoneId) continue;
                if (item.componentType == "NpcInteractable") continue;
                total++;

                bool finished = false;
                if (item.componentType == "ShrineWaypointInteractable")
                    finished = UnifiedSaveManager.IsWaypointUnlocked(item.id);
                else if (item.componentType == "InspectableInteractable")
                    finished = UnifiedSaveManager.IsLoreRead(item.id);
                else if (item.componentType == "CollectibleInteractable")
                    finished = UnifiedSaveManager.IsCollected(item.id) || UnifiedSaveManager.IsCollected(item.saveKey);
                else
                    finished = UnifiedSaveManager.IsMechanismTriggered(item.id)
                               || UnifiedSaveManager.IsMechanismTriggered(item.saveKey)
                               || UnifiedSaveManager.IsChestOpened(item.id);

                if (finished) done++;
            }

            if (total <= 0) return IsZoneFogRevealed(zoneId) ? 1f : 0f;
            return Mathf.Clamp01(done / (float)total);
        }

        /// <summary>聚合指定区域内的全部地图标记（传送点、观云台、NPC、追踪任务、碑文、宝匣、天书残页）。</summary>
        public static void CollectZoneMarkers(string zoneId, List<MapMarkerInfo> results)
        {
            results.Clear();
            if (string.IsNullOrEmpty(zoneId)) return;

            InteractableDataCatalog.EnsureLoaded();
            DialogueCatalog.EnsureLoaded();

            var items = InteractableDataCatalog.All;
            int idx = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.zoneId != zoneId) continue;

                var kind = ClassifyInteractable(item);
                bool unlocked = kind == MapMarkerKind.Waypoint && UnifiedSaveManager.IsWaypointUnlocked(item.id);
                bool completed = IsInteractableDone(item);

                var m = new MapMarkerInfo
                {
                    id = item.id,
                    label = item.displayName,
                    subLabel = item.subType,
                    zoneId = zoneId,
                    anchorId = item.anchorId,
                    kind = kind,
                    unlocked = unlocked,
                    completed = completed,
                    canTeleport = kind == MapMarkerKind.Waypoint && item.GetExtBool("teleportEnabled", true),
                    normalizedTierPos = ComputeFallbackNormalizedPos(idx++, item.anchorId)
                };

                if (WorldAnchorRegistry.TryGetPosition(item.anchorId, out Vector3 pos))
                {
                    m.hasWorldPosition = true;
                    m.worldPosition = pos;
                }
                else
                {
                    TryResolveSceneInteractablePos(item.id, out m.hasWorldPosition, out m.worldPosition);
                }

                results.Add(m);
            }

            // NPC 标记
            var npcs = DialogueCatalog.AllNpcs;
            for (int i = 0; i < npcs.Count; i++)
            {
                var npc = npcs[i];
                if (npc.zoneId != zoneId) continue;
                var m = new MapMarkerInfo
                {
                    id = npc.id,
                    label = npc.name,
                    subLabel = npc.title,
                    zoneId = zoneId,
                    anchorId = npc.anchorId,
                    kind = MapMarkerKind.Npc,
                    unlocked = true,
                    normalizedTierPos = ComputeFallbackNormalizedPos(idx++, npc.anchorId)
                };
                if (WorldAnchorRegistry.TryGetPosition(npc.anchorId, out Vector3 pos))
                {
                    m.hasWorldPosition = true;
                    m.worldPosition = pos;
                }
                results.Add(m);
            }

            // 当前追踪任务目标标记
            string trackedId = QuestManager.TrackedQuestId;
            if (!string.IsNullOrEmpty(trackedId))
            {
                var qDef = QuestCatalog.Get(trackedId);
                if (qDef != null && qDef.zoneId == zoneId)
                {
                    var obj = QuestManager.GetCurrentActiveObjective(trackedId, out _, out _);
                    if (obj != null)
                    {
                        var m = new MapMarkerInfo
                        {
                            id = "Q_" + qDef.id,
                            label = qDef.title,
                            subLabel = obj.description,
                            zoneId = zoneId,
                            anchorId = obj.anchorId,
                            kind = qDef.IsMain ? MapMarkerKind.MainQuest : MapMarkerKind.SideQuest,
                            unlocked = true,
                            normalizedTierPos = ComputeFallbackNormalizedPos(idx++, obj.anchorId)
                        };
                        if (WorldAnchorRegistry.TryGetPosition(obj.anchorId, out Vector3 pos))
                        {
                            m.hasWorldPosition = true;
                            m.worldPosition = pos;
                        }
                        results.Add(m);
                    }
                }
            }
        }

        /// <summary>收集玩家周围一定世界半径内的所有可显示小地图标记。</summary>
        public static void CollectNearbyWorldMarkers(Vector3 center, float radius, List<MapMarkerInfo> results)
        {
            results.Clear();
            float rSqr = radius * radius;

            // 1. 场景实时注册的 IInteractable
            var reg = InteractionManager.Registered;
            for (int i = 0; i < reg.Count; i++)
            {
                var it = reg[i];
                if (it == null || !it.IsInteractableActive) continue;
                Vector3 pos = it.InteractPosition;
                Vector2 d = new Vector2(pos.x - center.x, pos.z - center.z);
                if (d.sqrMagnitude > rSqr) continue;

                MapMarkerKind kind = MapMarkerKind.Mechanism;
                bool unlocked = false;
                if (it is ShrineWaypointInteractable sw) { kind = MapMarkerKind.Waypoint; unlocked = sw.IsUnlocked; }
                else if (it is NpcInteractable) { kind = MapMarkerKind.Npc; unlocked = true; }
                else if (it is CollectibleInteractable) { kind = MapMarkerKind.Collectible; }
                else if (it is InspectableInteractable) { kind = MapMarkerKind.Lore; }

                results.Add(new MapMarkerInfo
                {
                    id = it.InteractableId,
                    label = it.DisplayName,
                    kind = kind,
                    unlocked = unlocked,
                    hasWorldPosition = true,
                    worldPosition = pos
                });
            }

            // 2. 当前追踪任务的 WorldAnchor 目标
            string trackedId = QuestManager.TrackedQuestId;
            if (!string.IsNullOrEmpty(trackedId))
            {
                var qDef = QuestCatalog.Get(trackedId);
                var obj = QuestManager.GetCurrentActiveObjective(trackedId, out _, out _);
                if (qDef != null && obj != null && !string.IsNullOrEmpty(obj.anchorId)
                    && WorldAnchorRegistry.TryGetPosition(obj.anchorId, out Vector3 qPos))
                {
                    results.Add(new MapMarkerInfo
                    {
                        id = "Q_" + qDef.id,
                        label = qDef.title,
                        kind = qDef.IsMain ? MapMarkerKind.MainQuest : MapMarkerKind.SideQuest,
                        unlocked = true,
                        hasWorldPosition = true,
                        worldPosition = qPos
                    });
                }
            }
        }

        static MapMarkerKind ClassifyInteractable(InteractableDef item)
        {
            if (item.componentType == "ShrineWaypointInteractable") return MapMarkerKind.Waypoint;
            if (item.subType == "WatchtowerReveal") return MapMarkerKind.Watchtower;
            if (item.subType == "TreasureChest") return MapMarkerKind.Chest;
            if (item.componentType == "InspectableInteractable") return MapMarkerKind.Lore;
            if (item.componentType == "CollectibleInteractable") return MapMarkerKind.Collectible;
            return MapMarkerKind.Mechanism;
        }

        static bool IsInteractableDone(InteractableDef item)
        {
            if (item.componentType == "ShrineWaypointInteractable")
                return UnifiedSaveManager.IsWaypointUnlocked(item.id);
            if (item.componentType == "InspectableInteractable")
                return UnifiedSaveManager.IsLoreRead(item.id);
            if (item.componentType == "CollectibleInteractable")
                return UnifiedSaveManager.IsCollected(item.id) || UnifiedSaveManager.IsCollected(item.saveKey);
            return UnifiedSaveManager.IsMechanismTriggered(item.id)
                   || UnifiedSaveManager.IsMechanismTriggered(item.saveKey)
                   || UnifiedSaveManager.IsChestOpened(item.id);
        }

        static void TryResolveSceneInteractablePos(string id, out bool found, out Vector3 pos)
        {
            found = false;
            pos = Vector3.zero;
            var reg = InteractionManager.Registered;
            for (int i = 0; i < reg.Count; i++)
            {
                if (reg[i] != null && reg[i].InteractableId == id)
                {
                    found = true;
                    pos = reg[i].InteractPosition;
                    return;
                }
            }
        }

        static Vector2 ComputeFallbackNormalizedPos(int index, string seed)
        {
            int h = string.IsNullOrEmpty(seed) ? (index * 73 + 17) : seed.GetHashCode();
            float fx = 0.22f + Mathf.Abs((h & 255) / 255f) * 0.56f;
            float fy = 0.16f + ((index % 6) / 5f) * 0.68f;
            return new Vector2(fx, fy);
        }
    }
}
