using System;
using UnityEngine;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Map
{
    [Serializable]
    public struct TeleportRequest
    {
        public string realmId;
        public string zoneId;
        public string waypointId;
        public string anchorId;
        public string displayName;
        public int activeOrder;
        public int legacyTierIndex;
        public Vector3 fallbackPosition;
        public bool hasFallbackPosition;
    }

    /// <summary>
    /// 解耦的传送处理器接口：
    /// 默认使用 DefaultPlayerTeleportHandler 平滑移动玩家 CharacterController / Motor3D；
    /// 主脑或未来天庭大世界场景可随时通过 TeleportService.RegisterHandler 注入跨场景加载与氛围联动实现。
    /// </summary>
    public interface ITeleportHandler
    {
        bool CanTeleport(TeleportRequest request, out string reason);
        bool ExecuteTeleport(TeleportRequest request);
    }

    /// <summary>
    /// 传送服务门面与默认玩家瞬移实现。
    /// </summary>
    public static class TeleportService
    {
        static ITeleportHandler customHandler;
        static readonly DefaultPlayerTeleportHandler defaultHandler = new DefaultPlayerTeleportHandler();

        public static event Action<TeleportRequest, Vector3> TeleportCompleted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            customHandler = null;
        }

        public static void RegisterHandler(ITeleportHandler handler)
        {
            customHandler = handler;
        }

        public static ITeleportHandler ActiveHandler => customHandler ?? defaultHandler;

        public static bool CanTeleport(TeleportRequest request, out string reason)
        {
            return ActiveHandler.CanTeleport(request, out reason);
        }

        public static bool TryTeleport(TeleportRequest request)
        {
            if (!CanTeleport(request, out string reason))
            {
                if (!string.IsNullOrEmpty(reason)) Toast.Show(reason, 2.0f);
                return false;
            }
            return ActiveHandler.ExecuteTeleport(request);
        }

        internal static void RaiseCompleted(TeleportRequest req, Vector3 dest)
        {
            TeleportCompleted?.Invoke(req, dest);
        }
    }

    /// <summary>
    /// 默认同场景传送处理器：
    /// 坐标寻址优先级：WorldAnchorRegistry(anchorId) → 场景内 ShrineWaypointInteractable → fallbackPosition → LevelLayout.TierStart。
    /// </summary>
    public sealed class DefaultPlayerTeleportHandler : ITeleportHandler
    {
        public bool CanTeleport(TeleportRequest request, out string reason)
        {
            reason = null;
            if (string.IsNullOrEmpty(request.waypointId))
            {
                reason = "无效的传送节点";
                return false;
            }
            if (!UnifiedSaveManager.IsWaypointUnlocked(request.waypointId)
                && !NineHeavenDevSandbox.PlaytestFullAccessEnabled)
            {
                reason = "该星官云台尚未点亮，无法传送";
                return false;
            }
            if (request.realmId == "CelestialCourt")
            {
                reason = "天庭大世界暂未开放";
                return false;
            }
            if (NeedsCrossActSceneSwitch(request, out _))
                return true;
            var player = FindPlayer();
            if (player == null)
            {
                reason = "当前场景未找到角色对象";
                return false;
            }
            return true;
        }

        static bool NeedsCrossActSceneSwitch(TeleportRequest request, out CampaignActId targetAct)
        {
            targetAct = CampaignActId.Act2_NineHeavenLower;
            if (string.Equals(request.realmId, "Underworld", StringComparison.OrdinalIgnoreCase))
            {
                targetAct = CampaignActId.Act1_UnderworldPrologue;
            }
            else if (request.activeOrder >= 3)
            {
                targetAct = CampaignActId.Act3_NineHeavenUpper;
            }
            else
            {
                targetAct = CampaignActId.Act2_NineHeavenLower;
            }
            return NineHeavenSceneRouter.DetectCurrentAct() != targetAct;
        }

        public bool ExecuteTeleport(TeleportRequest request)
        {
            if (NeedsCrossActSceneSwitch(request, out CampaignActId targetAct))
            {
                return NineHeavenSceneRouter.EnsureExists().RouteToActAndTeleport(targetAct, request);
            }

            var player = FindPlayer();
            if (player == null) return false;

            Vector3 targetPos = ResolveDestination(request);

            // 安全移动 CharacterController / Motor3D
            var motor = player.GetComponent<Motor3D>();
            if (motor != null)
            {
                motor.Teleport(targetPos);
            }
            else
            {
                var cc = player.GetComponent<CharacterController>();
                bool wasEnabled = cc != null && cc.enabled;
                if (cc != null) cc.enabled = false;
                player.transform.position = targetPos;
                if (cc != null) cc.enabled = wasEnabled;
            }

            var respawn = player.GetComponent<PlayerRespawn>();
            if (respawn != null) respawn.SetCheckpoint(targetPos);

            // 全场景传送落点强制贴地保险 + 0.80s 防掉穿护盾，并同步真实落点坐标
            var tc = player.GetComponent<TravelController>();
            if (tc != null)
            {
                tc.SnapPlayerToGroundSafe(0.80f);
                targetPos = player.transform.position;
                if (respawn != null) respawn.SetCheckpoint(targetPos);
            }

            int tierZero = Mathf.Clamp(request.activeOrder - 1, 0, LevelLayout.TierCount - 1);
            UnifiedSaveManager.SetLocation(string.IsNullOrEmpty(request.realmId) ? "NineHeaven" : request.realmId, tierZero, request.waypointId);
            UnifiedSaveManager.SetCheckpointPosition(targetPos, tierZero);

            // 同步相机，避免长距离瞬移拉扯
            var tpCam = UnityEngine.Object.FindObjectOfType<ThirdPersonCamera>();
            if (tpCam != null) tpCam.Snap();

            // 预留零侵入氛围联动消息（不直接引用或修改主脑专属脚本）
            player.SendMessage("OnPlayerTeleported", targetPos, SendMessageOptions.DontRequireReceiver);

            Sfx.Unlock();
            Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnCloudSummonBurst3A(targetPos);
            string label = string.IsNullOrEmpty(request.displayName) ? request.waypointId : request.displayName;
            Toast.Show($"云光挪移 · 已抵达 {label}", 2.2f);

            UnifiedSaveManager.AutoSave(player.transform);
            TeleportService.RaiseCompleted(request, targetPos);
            return true;
        }

        static GameObject FindPlayer()
        {
            var tc = UnityEngine.Object.FindObjectOfType<TravelController>();
            if (tc != null) return tc.gameObject;
            return GameObject.Find("Player");
        }

        static Vector3 ResolveDestination(TeleportRequest req)
        {
            if (!string.IsNullOrEmpty(req.anchorId)
                && WorldAnchorRegistry.TryGetPosition(req.anchorId, out Vector3 anchorPos))
                return anchorPos + Vector3.up * 0.35f;

            var shrines = UnityEngine.Object.FindObjectsOfType<ShrineWaypointInteractable>();
            for (int i = 0; i < shrines.Length; i++)
            {
                if (shrines[i] != null && shrines[i].InteractableId == req.waypointId)
                    return shrines[i].transform.position + shrines[i].transform.forward * 1.4f + Vector3.up * 0.3f;
            }

            if (req.hasFallbackPosition)
                return req.fallbackPosition + Vector3.up * 0.35f;

            int legacy = Mathf.Clamp(req.legacyTierIndex, 0, LevelLayout.TierCount - 1);
            float z = LevelLayout.TierStart(legacy) + 4f;
            return new Vector3(0f, LevelLayout.Y(z) + 0.4f, z);
        }
    }
}
