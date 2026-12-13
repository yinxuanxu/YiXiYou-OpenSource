using UnityEngine;
using UnityEngine.Events;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 交互组件 4：机关、观云台、宝匣与炼丹炉（BridgeWinch / WatchtowerReveal / TreasureChest / BaguaPuzzle / MirrorRotatePuzzle / AlchemyStation / AbilityGatedSecret）。
    /// 支持一次性/可重复、前置机关依赖、揭示区域迷雾、唤起白玉丹炉与事件回调，状态全部写入 UnifiedSaveManager。
    /// </summary>
    public sealed class MechanismInteractable : WorldInteractableBase
    {
        [Header("机关扩展参数")]
        [Tooltip("触发后同步写入的额外世界标记（如 unlocksBridge / FLAG_*）")]
        public string setWorldFlagOnActivate = "";
        [Tooltip("若是观云台，触发后揭示的迷雾区域 ID")]
        public string revealsFogZoneId = "";
        [Tooltip("触发后可选切换显隐的关联场景物体（如放下的石桥、打开的石门、关闭的屏障）")]
        public GameObject[] activateOnTrigger;
        public GameObject[] deactivateOnTrigger;

        [Header("事件回调")]
        public UnityEvent onActivated;
        public UnityEvent onRestoredActivated;

        public bool IsActivated =>
            UnifiedSaveManager.IsMechanismTriggered(InteractableId) ||
            (!string.IsNullOrEmpty(EffectiveSaveKey) && UnifiedSaveManager.IsMechanismTriggered(EffectiveSaveKey));

        protected override void OnHydratedFromDef(InteractableDef def)
        {
            string fog = def.GetExt("revealsFogZone");
            if (string.IsNullOrEmpty(revealsFogZoneId) && !string.IsNullOrEmpty(fog))
                revealsFogZoneId = fog;

            string bridge = def.GetExt("unlocksBridge");
            if (string.IsNullOrEmpty(setWorldFlagOnActivate) && !string.IsNullOrEmpty(bridge))
                setWorldFlagOnActivate = bridge;
        }

        public override bool CanInteract(GameObject interactor, out string lockedReason)
        {
            if (subType == "AlchemyStation")
                return base.CanInteract(interactor, out lockedReason);

            if (oneTime && IsActivated)
            {
                lockedReason = null;
                return false;
            }
            return base.CanInteract(interactor, out lockedReason);
        }

        protected override void OnInteract(GameObject interactor)
        {
            // 白玉丹炉直接唤起现有 Alchemy 界面
            if (subType == "AlchemyStation")
            {
                Alchemy.OpenRemoteStation();
                return;
            }

            if (oneTime && IsActivated) return;

            bool firstTime = !IsActivated;
            UnifiedSaveManager.MarkMechanismTriggered(InteractableId);
            if (!string.IsNullOrEmpty(EffectiveSaveKey))
                UnifiedSaveManager.MarkMechanismTriggered(EffectiveSaveKey);

            if (subType == "TreasureChest")
                UnifiedSaveManager.MarkChestOpened(InteractableId);

            if (!string.IsNullOrEmpty(setWorldFlagOnActivate))
                UnifiedSaveManager.SetWorldFlag(setWorldFlagOnActivate, "1");

            if (!string.IsNullOrEmpty(revealsFogZoneId))
                UnifiedSaveManager.RevealFogZone(revealsFogZoneId);
            else if (subType == "WatchtowerReveal" && !string.IsNullOrEmpty(zoneId))
                UnifiedSaveManager.RevealFogZone(zoneId);

            if (firstTime)
            {
                GrantConfiguredRewards(false);
                Sfx.Unlock();
                Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnStaffImpact3A(transform.position + Vector3.up * 0.8f, Vector3.up, 1);
                ShowActivationToast();
            }

            ApplyLinkedObjects(true);
            TryDischargeNearbyKuiThunderShield();
            onActivated?.Invoke();
            UnifiedSaveManager.AutoSave(interactor != null ? interactor.transform : null);
        }

        /// <summary>第六重导雷桩/八卦泄压机关激活时，自动劈出银青雷弧卸除附近夔影（KuiThunderAI）的雷盾！</summary>
        void TryDischargeNearbyKuiThunderShield()
        {
            bool isThunderPillar = (!string.IsNullOrEmpty(subType) && (subType.Contains("Bagua") || subType.Contains("Thunder") || subType.Contains("Conduct")))
                                || (!string.IsNullOrEmpty(InteractableId) && (InteractableId.Contains("THUNDER") || InteractableId.Contains("BAGUA") || InteractableId.Contains("Z6")));
            if (!isThunderPillar) return;

            var enemies = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var kui = enemies[i] as KuiThunderAI;
                if (kui == null || kui.IsDead) continue;
                if (Vector3.Distance(transform.position, kui.transform.position) <= 34f)
                {
                    SpawnConductiveArcBeam(transform.position + Vector3.up * 1.4f, kui.transform.position + Vector3.up * 1.8f);
                    kui.DischargeThunderShield("导雷桩引电 · 卸盾破防");
                }
            }
        }

        static void SpawnConductiveArcBeam(Vector3 from, Vector3 to)
        {
            var go = new GameObject("ThunderPillar_ConductiveArc");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 10;
            lr.startWidth = 0.22f;
            lr.endWidth = 0.08f;
            Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            Vfx.ApplyColor(mat, new Color(0.72f, 0.90f, 1f, 0.92f));
            lr.sharedMaterial = mat;
            lr.startColor = new Color(0.76f, 0.92f, 1f, 0.95f);
            lr.endColor = new Color(0.95f, 0.86f, 0.56f, 0.85f);

            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                Vector3 p = Vector3.Lerp(from, to, t);
                if (i > 0 && i < 9)
                    p += new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.25f, 0.55f), Random.Range(-0.45f, 0.45f));
                lr.SetPosition(i, p);
            }
            Destroy(go, 0.42f);
        }

        void ShowActivationToast()
        {
            if (subType == "WatchtowerReveal")
            {
                Toast.Show($"登临 {DisplayName} · 区域云雾已驱散", 2.4f);
            }
            else if (subType == "TreasureChest")
            {
                string reward = rewardItemId > 0 ? $"获得 {ItemDb.NameOf(rewardItemId)} ×{Mathf.Max(1, rewardCount)}" : "已开启宝匣";
                if (rewardEssence > 0) reward += $" · 灵蕴 +{rewardEssence}";
                Toast.Show(reward, 2.4f);
            }
            else
            {
                string suffix = rewardEssence > 0 ? $" · 灵蕴 +{rewardEssence}" : "";
                Toast.Show($"已启动 · {DisplayName}{suffix}", 2.2f);
            }
        }

        protected override void RefreshVisualState()
        {
            if (IsActivated)
            {
                ApplyLinkedObjects(true);
                onRestoredActivated?.Invoke();
            }
        }

        void ApplyLinkedObjects(bool triggered)
        {
            if (activateOnTrigger != null)
            {
                for (int i = 0; i < activateOnTrigger.Length; i++)
                    if (activateOnTrigger[i] != null) activateOnTrigger[i].SetActive(triggered);
            }
            if (deactivateOnTrigger != null)
            {
                for (int i = 0; i < deactivateOnTrigger.Length; i++)
                    if (deactivateOnTrigger[i] != null) deactivateOnTrigger[i].SetActive(!triggered);
            }
        }
    }
}
