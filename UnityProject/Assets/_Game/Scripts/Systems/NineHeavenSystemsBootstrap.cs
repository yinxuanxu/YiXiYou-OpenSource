using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Player;
using Zaomeng.Systems.Abilities;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Balance;
using Zaomeng.Systems.CameraRig;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Narrative;
using Zaomeng.Systems.Quest;
using Zaomeng.Systems.Settings;
using Zaomeng.Systems.Talisman;
using Zaomeng.Systems.VFX3A;
using Zaomeng.Systems.Visuals;
using Zaomeng.UI3A;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 零配置运行时系统引导器：
    /// 场景加载后自动检查并挂载交互探测、对话、任务与三界舆图组件（若场景已手动配置则直接复用，不重复创建），
    /// 便于主脑与测试流程免手工拼装直接验收模块 3–5 全部功能。
    /// </summary>
    public static class NineHeavenSystemsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureSystemsForScene(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureSystemsForScene(scene);
        }

        public static void EnsureSystemsForScene(Scene scene)
        {
            // 仅在存在玩家或属于地府/九重天游玩场景时初始化，避免污染空测试场景
            bool isPlayScene = scene.name.Contains("NineHeaven") || scene.name.Contains("Underworld")
                || Object.FindObjectOfType<TravelController>() != null;
            if (!isPlayScene) return;

            GameObject host = GameObject.Find("NineHeaven_GameSystems");
            if (host == null)
                host = new GameObject("NineHeaven_GameSystems");

            if (Object.FindObjectOfType<UrpRuntimeMaterialUpgrader>() == null)
                host.AddComponent<UrpRuntimeMaterialUpgrader>();

            if (Object.FindObjectOfType<InputPromptAdapter>() == null)
                host.AddComponent<InputPromptAdapter>();

            NineHeavenSceneRouter.EnsureExists();
            NineHeavenSceneBinder.EnsurePlayableScaffoldForUrpScene(scene);

            if (Object.FindObjectOfType<InteractionDetector>() == null)
                host.AddComponent<InteractionDetector>();

            NineHeavenBalanceCatalog.EnsureLoaded();
            NineHeavenAudioFeelCatalog.EnsureLoaded();
            NineHeavenNarrativeSTierCatalog.EnsureLoaded();
            NineHeavenCutsceneCatalog.EnsureLoaded();
            GameSettingsManager.EnsureLoaded();
            AchievementTracker.EnsureInitialized();
            QuestManager.EnsureInitialized();
            DialogueManager.EnsureInitialized();

            if (Object.FindObjectOfType<AchievementBannerUI>() == null)
                host.AddComponent<AchievementBannerUI>();

            if (Object.FindObjectOfType<BestiaryAchievementUI>() == null)
                host.AddComponent<BestiaryAchievementUI>();

            if (Object.FindObjectOfType<NineHeavenSceneBinder>() == null)
                host.AddComponent<NineHeavenSceneBinder>();

            if (Object.FindObjectOfType<DialogueUI>() == null)
                host.AddComponent<DialogueUI>();

            if (Object.FindObjectOfType<DialogueCinematicCamera>() == null)
                host.AddComponent<DialogueCinematicCamera>();

            if (Object.FindObjectOfType<QuestTrackerHUD>() == null)
                host.AddComponent<QuestTrackerHUD>();

            if (Object.FindObjectOfType<QuestLogUI>() == null)
                host.AddComponent<QuestLogUI>();

            if (Object.FindObjectOfType<MinimapHUD>() == null)
                host.AddComponent<MinimapHUD>();

            if (Object.FindObjectOfType<WorldMapUI>() == null)
                host.AddComponent<WorldMapUI>();

            if (Object.FindObjectOfType<CombatFeelJuice>() == null)
                host.AddComponent<CombatFeelJuice>();

            if (Object.FindObjectOfType<GamepadHapticsDirector>() == null)
                host.AddComponent<GamepadHapticsDirector>();

            if (Object.FindObjectOfType<Zaomeng.Systems.AI.CombatAttackTokenDirector>() == null)
                host.AddComponent<Zaomeng.Systems.AI.CombatAttackTokenDirector>();

            if (Object.FindObjectOfType<CombatTelemetryHUD>() == null)
                host.AddComponent<CombatTelemetryHUD>();

            if (Object.FindObjectOfType<RelicSetEffectController>() == null)
                host.AddComponent<RelicSetEffectController>();

            if (Object.FindObjectOfType<NineHeavenAudioDirector>() == null)
                host.AddComponent<NineHeavenAudioDirector>();

            if (Object.FindObjectOfType<VoiceDirector>() == null)
                host.AddComponent<VoiceDirector>();

            if (Object.FindObjectOfType<NineHeavenCutscenePlayer>() == null)
                host.AddComponent<NineHeavenCutscenePlayer>();

            if (Object.FindObjectOfType<StoryVideoPlayer>() == null)
                host.AddComponent<StoryVideoPlayer>();

            if (Object.FindObjectOfType<CinematicGalleryUI>() == null)
                host.AddComponent<CinematicGalleryUI>();

            if (Object.FindObjectOfType<AutoSaveSealHUD>() == null)
                host.AddComponent<AutoSaveSealHUD>();

            if (Object.FindObjectOfType<NineHeavenZoneBannerHUD>() == null)
                host.AddComponent<NineHeavenZoneBannerHUD>();

            if (Object.FindObjectOfType<CinematicMilestoneBannerHUD>() == null)
                host.AddComponent<CinematicMilestoneBannerHUD>();

            if (Object.FindObjectOfType<ShrineRestUI>() == null)
                host.AddComponent<ShrineRestUI>();

            if (Object.FindObjectOfType<CombatLockOnDirector>() == null)
                host.AddComponent<CombatLockOnDirector>();

            if (Object.FindObjectOfType<BossCinematicDirector>() == null)
                host.AddComponent<BossCinematicDirector>();

            if (Object.FindObjectOfType<PhotoModeController>() == null)
                host.AddComponent<PhotoModeController>();

            if (Object.FindObjectOfType<TalismanController>() == null)
                host.AddComponent<TalismanController>();

            if (Object.FindObjectOfType<TalismanUI>() == null)
                host.AddComponent<TalismanUI>();

            if (Object.FindObjectOfType<SettingsUI>() == null)
                host.AddComponent<SettingsUI>();

            if (Object.FindObjectOfType<NineHeavenUnifiedHubUI>() == null)
                host.AddComponent<NineHeavenUnifiedHubUI>();

            if (Object.FindObjectOfType<Vfx3AImpactPostFx>() == null)
                host.AddComponent<Vfx3AImpactPostFx>();

            if (Object.FindObjectOfType<WukongHeroLightRig>() == null)
                host.AddComponent<WukongHeroLightRig>();

            if (Object.FindObjectOfType<NineHeavenAtmosphereDirector>() == null)
                host.AddComponent<NineHeavenAtmosphereDirector>();

            if (Object.FindObjectOfType<CloudFlightHUD>() == null)
                host.AddComponent<CloudFlightHUD>();

            var tc = Object.FindObjectOfType<TravelController>();
            if (tc != null)
            {
                if (tc.GetComponent<CloudSomersaultController>() == null)
                    tc.gameObject.AddComponent<CloudSomersaultController>();
                if (tc.GetComponent<ImmobilizeAbility>() == null)
                    tc.gameObject.AddComponent<ImmobilizeAbility>();
                if (tc.GetComponent<FieryEyesAbility>() == null)
                    tc.gameObject.AddComponent<FieryEyesAbility>();
                if (tc.GetComponent<IronBodyAbility>() == null)
                    tc.gameObject.AddComponent<IronBodyAbility>();
                if (tc.GetComponent<SafeCircleAbility>() == null)
                    tc.gameObject.AddComponent<SafeCircleAbility>();
                if (tc.GetComponent<StaffFocusStanceSystem>() == null)
                    tc.gameObject.AddComponent<StaffFocusStanceSystem>();
                if (tc.GetComponent<WukongHairCloneSystem>() == null)
                    tc.gameObject.AddComponent<WukongHairCloneSystem>();
                if (tc.GetComponent<GourdBrewSystem>() == null)
                    tc.gameObject.AddComponent<GourdBrewSystem>();
                if (tc.GetComponent<WukongActionPerformanceDirector>() == null)
                    tc.gameObject.AddComponent<WukongActionPerformanceDirector>();
                if (tc.GetComponent<WukongEquipmentVisualBridge>() == null)
                    tc.gameObject.AddComponent<WukongEquipmentVisualBridge>();
                if (tc.GetComponent<WukongVoiceController>() == null)
                    tc.gameObject.AddComponent<WukongVoiceController>();
                if (tc.GetComponent<WukongV4RuntimeAdapter>() == null)
                    tc.gameObject.AddComponent<WukongV4RuntimeAdapter>();
                if (tc.GetComponent<SurfaceFootstepDirector>() == null)
                    tc.gameObject.AddComponent<SurfaceFootstepDirector>();
            }

            // F7 验收直通车（默认 100% 隐身零干扰；按 F7 可在正式 .exe 内随时唤出三幕直跳与满配试玩）
            if (Object.FindObjectOfType<NineHeavenDevSandbox>() == null)
                host.AddComponent<NineHeavenDevSandbox>();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Object.FindObjectOfType<SystemsSmokeVerifier>() == null)
                host.AddComponent<SystemsSmokeVerifier>();
#endif
        }
    }
}
