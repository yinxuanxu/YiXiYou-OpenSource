using UnityEngine;
using UnityEngine.Events;
using Zaomeng.Systems.Save;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 交互组件 2：星官云台 / 九道天门。
    /// 功能：点亮解锁传送点 + 恢复气血与法力 + 刷新检查点 + 驱散周边迷雾 + 触发统一自动存档。
    /// </summary>
    public sealed class ShrineWaypointInteractable : WorldInteractableBase
    {
        [Header("星官云台 / 天门配置")]
        public string realmId = "NineHeaven";
        [Range(0, 8)] public int tierIndex = 0;
        [Tooltip("激活时一并揭示的迷雾区域 ID（默认使用 zoneId）")]
        public string revealFogZoneId = "";
        public bool restoreHealthAndMana = true;
        public bool allowRestAfterUnlocked = true;

        [Header("可选视觉反馈节点")]
        public GameObject litVisualRoot;
        public Light shrineLight;
        public UnityEvent onUnlocked;
        public UnityEvent onRested;

        public bool IsUnlocked => UnifiedSaveManager.IsWaypointUnlocked(InteractableId);

        public override string PromptText
        {
            get
            {
                if (IsUnlocked)
                    return allowRestAfterUnlocked ? $"休整调息 · {DisplayName}" : DisplayName;
                return base.PromptText;
            }
        }

        protected override void Awake()
        {
            priority = Mathf.Max(priority, 8);
            base.Awake();
        }

        protected override void OnHydratedFromDef(InteractableDef def)
        {
            string fog = def.GetExt("revealsFogZone");
            if (string.IsNullOrEmpty(revealFogZoneId) && !string.IsNullOrEmpty(fog))
                revealFogZoneId = fog;
        }

        public override bool CanInteract(GameObject interactor, out string lockedReason)
        {
            if (!base.CanInteract(interactor, out lockedReason)) return false;
            if (IsUnlocked && !allowRestAfterUnlocked)
            {
                lockedReason = null;
                return false;
            }
            return true;
        }

        protected override void OnInteract(GameObject interactor)
        {
            bool firstUnlock = !IsUnlocked;

            if (firstUnlock)
            {
                UnifiedSaveManager.UnlockWaypoint(InteractableId);
                UnifiedSaveManager.MarkMechanismTriggered(InteractableId);
                if (!string.IsNullOrEmpty(EffectiveSaveKey))
                    UnifiedSaveManager.MarkMechanismTriggered(EffectiveSaveKey);

                string fogZone = string.IsNullOrEmpty(revealFogZoneId) ? zoneId : revealFogZoneId;
                if (!string.IsNullOrEmpty(fogZone))
                    UnifiedSaveManager.RevealFogZone(fogZone);

                GrantConfiguredRewards(false);
                Sfx.Unlock();
                Vfx3AEffectsRuntime.SpawnShrineIncense3A(transform.position, firstIgnite: true);
                CinematicMilestoneBannerHUD.EnsureExists().ShowShrineLit(DisplayName);
                Toast.Show($"已点亮 {DisplayName} · 再次交互可开启星官云台休整古卷", 2.8f);
                onUnlocked?.Invoke();
            }
            else
            {
                Vfx3AEffectsRuntime.SpawnShrineIncense3A(transform.position, firstIgnite: false);
                onRested?.Invoke();
                ShrineRestUI.EnsureExists().Open(this, interactor, DisplayName);
            }

            // 回血回蓝 + 同步检查点与当前区域
            if (interactor != null)
            {
                if (restoreHealthAndMana)
                {
                    var hp = interactor.GetComponent<Damageable>();
                    if (hp != null) hp.ResetHealth();
                    var mp = interactor.GetComponent<ManaPool>();
                    if (mp != null) mp.Restore(mp.maxMana);
                }

                Vector3 safePos = transform.position + transform.forward * 1.4f + Vector3.up * 0.25f;
                var respawn = interactor.GetComponent<PlayerRespawn>();
                if (respawn != null) respawn.SetCheckpoint(safePos);
                UnifiedSaveManager.SetCheckpointPosition(safePos, tierIndex);
                UnifiedSaveManager.SetLocation(realmId, tierIndex, InteractableId);
                UnifiedSaveManager.AutoSave(interactor.transform);
            }

            RefreshVisualState();
        }

        protected override void RefreshVisualState()
        {
            bool lit = IsUnlocked;
            if (litVisualRoot != null) litVisualRoot.SetActive(lit);
            if (shrineLight != null) shrineLight.intensity = lit ? 2.8f : 0.75f;
        }
    }
}
