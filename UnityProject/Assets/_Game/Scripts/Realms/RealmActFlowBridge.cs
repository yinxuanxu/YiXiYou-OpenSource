using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V79 Cross-Act Campaign Flow Bridge (strictly isolated in Zaomeng.Realms, zero edits to Session B MainMenu/GameFlow):
    /// 1. Prevents Act 2 / Act 3 from re-opening the Title Screen & freezing Time.timeScale=0 when ascending via
    ///    NineHeavenRealmPortal, WorldMap teleport, or NineHeavenSceneRouter (TitleMenuHost stays inactive).
    /// 2. Preserves "返回主界面" (GameFlow.Restart reloading the SAME scene) by activating TitleMenuHost when explicitly requested.
    /// 3. Guards PlayerRespawn against stale cross-scene checkpoint coordinates from legacy CheckpointManager.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class RealmActFlowBridge : MonoBehaviour
    {
        [Tooltip("Optional inactive child holding MainMenu in Act 2 / Act 3 (only activated when player clicks Return to Title).")]
        public GameObject titleMenuHost;

        [Tooltip("True for Act 2 / Act 3 where MainMenu should NOT hijack cross-act arrival.")]
        public bool suppressTitleOnCrossActArrival = true;

        static string sLastLoadedScene = "";
        static string sPendingCrossActTarget = "";
        static bool sSuppressNextSceneTitle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            sLastLoadedScene = "";
            sPendingCrossActTarget = "";
            sSuppressNextSceneTitle = false;
        }

        /// <summary>Call right before loading Act 2 or Act 3 from a portal so the destination opens directly into gameplay.</summary>
        public static void MarkCrossActTransition(string targetSceneName)
        {
            sPendingCrossActTarget = targetSceneName ?? "";
            sSuppressNextSceneTitle = true;
        }

        void Awake()
        {
            if (!Application.isPlaying) return;

            string currentScene = SceneManager.GetActiveScene().name;
            bool arrivedFromAnotherScene = !string.IsNullOrEmpty(sLastLoadedScene) && sLastLoadedScene != currentScene;
            bool routerActive = NineHeavenSceneRouter.IsTransitioning;
            bool portalMarked = sSuppressNextSceneTitle &&
                (string.IsNullOrEmpty(sPendingCrossActTarget) ||
                 string.Equals(sPendingCrossActTarget, currentScene, System.StringComparison.OrdinalIgnoreCase));

            // Player clicked "返回主界面" (GameFlow.Restart reloads the SAME scene without a portal/router transition)
            bool explicitReturnToTitle = !portalMarked && !routerActive && !string.IsNullOrEmpty(sLastLoadedScene) && sLastLoadedScene == currentScene;

            sLastLoadedScene = currentScene;
            sPendingCrossActTarget = "";
            sSuppressNextSceneTitle = false;

            if (suppressTitleOnCrossActArrival && titleMenuHost != null)
            {
                if (explicitReturnToTitle && !Application.isBatchMode)
                {
                    // Player explicitly asked to return to the 3A Living Main Menu!
                    titleMenuHost.SetActive(true);
                }
                else
                {
                    // Seamless cross-act arrival (or direct Editor play in Act 2/3): stay in live gameplay!
                    if (titleMenuHost.activeSelf) titleMenuHost.SetActive(false);
                    Time.timeScale = 1f;
                }
            }

            if (arrivedFromAnotherScene || portalMarked || routerActive)
            {
                Time.timeScale = 1f;
            }
        }

        void Start()
        {
            if (!Application.isPlaying) return;

            // Ensure PlayerRespawn checkpoint starts cleanly anchored to THIS scene's grounded spawn point
            // (never poisoned by an old Act 1 Y=-75m or Act 2 Y=0m coordinate from a previous act!).
            var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pGo != null)
            {
                var respawn = pGo.GetComponent<PlayerRespawn>();
                if (respawn != null)
                {
                    respawn.SetCheckpoint(pGo.transform.position);
                }
                if (!MainMenu.IsOpen && !InkGoldUI.IsAnyModalOpen)
                {
                    Time.timeScale = 1f;
                    InkGoldUI.NotifyModalClosed(0.15f);
                }
            }
        }
    }
}
