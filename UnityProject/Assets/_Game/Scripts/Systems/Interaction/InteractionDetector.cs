using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 通用交互全局调度器与事件总线。
    /// </summary>
    public static class InteractionManager
    {
        static readonly List<IInteractable> registered = new List<IInteractable>();

        public static IReadOnlyList<IInteractable> Registered => registered;
        public static IInteractable CurrentFocus { get; internal set; }

        /// <summary>任意可交互物成功触发后广播（参数：id, componentType, subType）。</summary>
        public static event Action<string, string, string> Interacted;

        /// <summary>NPC 交互触发事件（由 DialogueManager 订阅，保持模块 3 与模块 4 解耦）。</summary>
        public static event Action<string, GameObject> NpcDialogueRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            registered.Clear();
            CurrentFocus = null;
        }

        public static void Register(IInteractable item)
        {
            if (item != null && !registered.Contains(item))
                registered.Add(item);
        }

        public static void Unregister(IInteractable item)
        {
            if (item == null) return;
            registered.Remove(item);
            if (CurrentFocus == item) CurrentFocus = null;
        }

        public static void NotifyInteracted(string id, string componentType, string subType)
        {
            Interacted?.Invoke(id, componentType, subType);
        }

        public static void RequestNpcDialogue(string npcId, GameObject interactor)
        {
            NpcDialogueRequested?.Invoke(npcId, interactor);
        }
    }

    /// <summary>
    /// 玩家侧通用交互探测器 + V3.1 极简东方 3A UGUI 交互提示：
    /// - 结合球形距离与相机正前视角权重选取最佳交互目标；
    /// - 彻底告别旧 OnGUI 飞白黑条，改用极简哑黑键帽方印 + 顶部 2px 朱砂微线 + 思源宋体净白文案 + 1px 底银线；
    /// - 保留 UseLegacyOnGuiFallback 回退与原有全部公开属性/事件。
    /// </summary>
    public sealed class InteractionDetector : MonoBehaviour
    {
        [Header("按键配置（默认 G，与技能槽 E/Q/R/F 零冲突）")]
        public KeyCode interactKey = KeyCode.G;
        [Tooltip("若技能槽 4 未装配或未来改键，可勾选允许 F 键同时触发交互")]
        public bool allowFallbackFKey = false;

        [Header("探测权重")]
        public float viewAngleWeight = 0.55f;
        public float extraSenseRadius = 0.25f;

        Transform playerTransform;
        Damageable playerHealth;
        Camera mainCam;
        float nextResolveAt;
        IInteractable focused;
        string focusedLockedReason;
        bool focusedCanInteract;
        float promptAnim;

        // V3.1 UGUI 交互提示节点
        Canvas promptCanvas;
        CanvasGroup promptGroup;
        RectTransform promptRoot;
        Image keyCapTopAccent;
        Image[] keyCapEdges;
        Text keyCapText;
        Text actionLabelText;
        Image bottomHairline;
        string lastRenderedAction;
        string lastRenderedKey;
        bool lastRenderedCanInteract = true;

        public IInteractable FocusedTarget => focused;

        public string KeyDisplayLabel => InputPromptAdapter.IsGamepadActive
            ? (InputPromptAdapter.ActiveDevice == InputDeviceKind.PlayStationGamepad ? "△" : "Y")
            : interactKey.ToString().ToUpperInvariant();

        void Awake()
        {
            EnsureUguiBuilt();
        }

        void Start()
        {
            ResolvePlayer(force: true);
        }

        void OnDestroy()
        {
            promptCanvas = null;
            promptGroup = null;
            promptRoot = null;
        }

        void EnsureUguiBuilt()
        {
            if (promptCanvas != null) return;

            promptCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_InteractionPromptCanvas",
                Ui3ACanvasFactory.SortHudBase + 14, false, out promptGroup);
            promptGroup.alpha = 0f;

            // 居中极简悬停条（位于屏幕下方 24.5%，零大黑块 + 亮景防眩极柔径向暗晕）
            promptRoot = Ui3ACanvasFactory.CreateRect(promptCanvas.transform, "PromptRoot",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 236f), new Vector2(360f, 44f));
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(promptRoot, "PromptReadabilityHalo",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(480f, 108f), maxAlpha: 0.38f);

            // 左侧 28×28 哑黑键帽方印 + 顶部 2px 朱砂微标
            var capRt = Ui3ACanvasFactory.CreateRect(promptRoot, "KeyCap",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(12f, 0f), new Vector2(30f, 30f));
            Ui3ACanvasFactory.CreateImage(capRt, "CapBg",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Ui3ACanvasFactory.ObsidianSlot);

            keyCapEdges = new Image[4];
            keyCapEdges[0] = Ui3ACanvasFactory.CreateImage(capRt, "EdgeTop",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineBright);
            keyCapEdges[1] = Ui3ACanvasFactory.CreateImage(capRt, "EdgeBot",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);
            keyCapEdges[2] = Ui3ACanvasFactory.CreateImage(capRt, "EdgeLeft",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(1f, 0f), Ui3ACanvasFactory.HairlineSoft);
            keyCapEdges[3] = Ui3ACanvasFactory.CreateImage(capRt, "EdgeRight",
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(1f, 0f), Ui3ACanvasFactory.HairlineSoft);

            keyCapTopAccent = Ui3ACanvasFactory.CreateImage(capRt, "CinnabarBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);

            keyCapText = Ui3ACanvasFactory.CreateText(capRt, "KeyText",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0.5f), Vector2.zero, KeyDisplayLabel,
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.PureWhite,
                TextAnchor.MiddleCenter, addShadow: false);

            // 右侧净白思源宋体交互文案
            actionLabelText = Ui3ACanvasFactory.CreateText(promptRoot, "ActionLabel",
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(56f, 0f), new Vector2(-64f, 0f), "",
                Ui3ACanvasFactory.SerifBoldFont, 21, Ui3ACanvasFactory.PureWhite,
                TextAnchor.MiddleLeft, addShadow: true);

            // 底部 1px 建筑银丝收口线
            bottomHairline = Ui3ACanvasFactory.CreateHairline(promptRoot, "BottomHairline",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, -2f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);
        }

        void ResolvePlayer(bool force = false)
        {
            if (playerTransform != null && mainCam != null && mainCam.isActiveAndEnabled) return;
            float now = Time.unscaledTime;
            if (!force && now < nextResolveAt) return;
            nextResolveAt = now + 0.55f;

            if (playerTransform == null)
            {
                var tc = GetComponent<TravelController>() ?? FindObjectOfType<TravelController>();
                if (tc != null)
                {
                    playerTransform = tc.transform;
                    playerHealth = tc.GetComponent<Damageable>();
                }
                else
                {
                    var go = GameObject.Find("Player");
                    if (go != null)
                    {
                        playerTransform = go.transform;
                        playerHealth = go.GetComponent<Damageable>();
                    }
                }
            }

            if (mainCam == null || !mainCam.isActiveAndEnabled)
                mainCam = Camera.main;
        }

        void Update()
        {
            ResolvePlayer(force: false);

            if (playerTransform == null || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsInputBlocked || (playerHealth != null && !playerHealth.IsAlive))
            {
                focused = null;
                InteractionManager.CurrentFocus = null;
                promptAnim = Mathf.MoveTowards(promptAnim, 0f, Time.unscaledDeltaTime * 8f);
                SyncPromptVisual();
                return;
            }

            EvaluateBestTarget();
            promptAnim = Mathf.MoveTowards(promptAnim, focused != null ? 1f : 0f, Time.unscaledDeltaTime * (focused != null ? 7.5f : 9f));
            SyncPromptVisual();

            if (focused != null && !LoreReaderUI.ClosedThisFrame && IsInteractPressed())
            {
                focused.Interact(playerTransform.gameObject);
            }
        }

        void SyncPromptVisual()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                if (promptGroup != null) promptGroup.alpha = 0f;
                return;
            }

            EnsureUguiBuilt();

            if (focused == null || promptAnim <= 0.02f || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen)
            {
                promptGroup.alpha = 0f;
                return;
            }

            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(promptAnim), 3f);
            promptGroup.alpha = ease;

            string actionText = focusedCanInteract
                ? focused.PromptText
                : (!string.IsNullOrEmpty(focusedLockedReason) ? focusedLockedReason : focused.PromptText);
            if (actionText == null) actionText = string.Empty;

            if (actionText != lastRenderedAction || focusedCanInteract != lastRenderedCanInteract)
            {
                lastRenderedAction = actionText;
                lastRenderedCanInteract = focusedCanInteract;
                actionLabelText.text = actionText;
                actionLabelText.color = focusedCanInteract ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.StoneGrey;
                keyCapText.color = focusedCanInteract ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.StoneGrey;
                keyCapTopAccent.color = focusedCanInteract ? Ui3ACanvasFactory.CinnabarAccent : Ui3ACanvasFactory.DimGrey;
                bottomHairline.color = focusedCanInteract ? Ui3ACanvasFactory.HairlineSoft : Ui3ACanvasFactory.HairlineFaint;

                float width = Mathf.Clamp(actionText.Length * 22f + 92f, 220f, 520f);
                promptRoot.sizeDelta = new Vector2(width, 44f);
            }

            string kLabel = KeyDisplayLabel;
            if (kLabel != lastRenderedKey)
            {
                lastRenderedKey = kLabel;
                keyCapText.text = kLabel;
            }

            float slideY = (1f - ease) * -10f;
            promptRoot.anchoredPosition = new Vector2(0f, 236f + slideY);

            float pulse = focusedCanInteract ? (0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 4.2f)) : 0.25f;
            Color edgeCol = new Color(0.961f, 0.953f, 0.933f, pulse);
            for (int i = 0; i < keyCapEdges.Length; i++)
                keyCapEdges[i].color = edgeCol;
        }

        bool IsInteractPressed()
        {
            if (Input.GetKeyDown(interactKey)) return true;
            if (!InputPromptAdapter.IsLeftTriggerHeld() && Input.GetKeyDown(KeyCode.JoystickButton3)) return true;
            if (allowFallbackFKey && Input.GetKeyDown(KeyCode.F))
            {
                var loadout = SkillLoadout.Instance;
                if (loadout == null || loadout.slots[3] == SkillId.None)
                    return true;
            }
            return false;
        }

        void EvaluateBestTarget()
        {
            focused = null;
            focusedLockedReason = null;
            focusedCanInteract = false;

            var list = InteractionManager.Registered;
            if (list == null || list.Count == 0)
            {
                InteractionManager.CurrentFocus = null;
                return;
            }

            Vector3 pPos = playerTransform.position;
            Vector3 lookFwd = mainCam != null ? mainCam.transform.forward : playerTransform.forward;
            lookFwd.y = 0f;
            if (lookFwd.sqrMagnitude > 0.0001f) lookFwd.Normalize();
            else lookFwd = Vector3.forward;

            float bestScore = float.MaxValue;
            IInteractable best = null;
            string bestReason = null;
            bool bestCan = false;

            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (item == null || !item.IsInteractableActive) continue;

                Vector3 delta = item.InteractPosition - pPos;
                if (Mathf.Abs(delta.y) > item.MaxVerticalDelta) continue;

                float planarDist = new Vector2(delta.x, delta.z).magnitude;
                float radius = item.InteractRadius + extraSenseRadius;
                if (planarDist > radius) continue;

                bool can = item.CanInteract(playerTransform.gameObject, out string reason);
                if (!can && string.IsNullOrEmpty(reason)) continue;

                Vector3 planarDir = new Vector3(delta.x, 0f, delta.z);
                float anglePenalty = 0f;
                if (planarDir.sqrMagnitude > 0.01f)
                {
                    float dot = Vector3.Dot(lookFwd, planarDir.normalized);
                    anglePenalty = (1f - Mathf.Clamp(dot, -1f, 1f)) * viewAngleWeight * radius;
                }

                float score = planarDist + anglePenalty - item.Priority * 0.6f + (can ? 0f : 2.5f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = item;
                    bestCan = can;
                    bestReason = reason;
                }
            }

            focused = best;
            focusedCanInteract = bestCan;
            focusedLockedReason = bestReason;
            InteractionManager.CurrentFocus = focused;
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (focused == null || promptAnim <= 0.02f || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;

            GUI.depth = 6;
            float s = InkGoldUI.FitScale;
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(promptAnim), 3f);
            string actionText = focusedCanInteract
                ? focused.PromptText
                : (!string.IsNullOrEmpty(focusedLockedReason) ? focusedLockedReason : focused.PromptText);

            float textEstW = Mathf.Clamp(actionText.Length * 18f * s + 128f * s, 260f * s, 540f * s);
            Rect bar = new Rect((Screen.width - textEstW) * 0.5f, Screen.height * 0.755f, textEstW, 40f * s);
            InkGoldUI.DrawText(bar, $"[{KeyDisplayLabel}]  {actionText}", InkGoldUI.ScrollFont,
                Mathf.RoundToInt(18.5f * s), InkGoldUI.JadeWhite, TextAnchor.MiddleCenter, FontStyle.Normal, true, ease);
        }
    }
}
