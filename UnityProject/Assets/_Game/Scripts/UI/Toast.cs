using UnityEngine;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// V3.1 极简东方 3A 底部横幅飘字（零黑胶布、零廉价黄字）：
    /// - 置于左下与右下 HUD 之间的底部中央留白区，思源宋体净白文字 + 朱砂菱点 + 上下极细 1px 淡银丝；
    /// - 保留 Toast.Show(msg, duration) 100% 兼容接口与 UseLegacyOnGuiFallback 回退。
    /// </summary>
    public class Toast : MonoBehaviour
    {
        static Toast instance;
        static bool isQuitting;
        static bool quitHooked;
        string message = "";
        float shownAt;
        float until;
        GUIStyle calcStyle;

        Canvas toastCanvas;
        CanvasGroup toastGroup;
        RectTransform toastRoot;
        Text messageText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            instance = null;
            isQuitting = false;
            if (!quitHooked)
            {
                quitHooked = true;
                Application.quitting += HandleApplicationQuitting;
            }
        }

        static void HandleApplicationQuitting()
        {
            isQuitting = true;
        }

        public static void Show(string msg, float duration = 1.8f)
        {
            // 退出或场景卸载阶段严禁新建 DontDestroyOnLoad 对象，彻底清零切场 Console 报错！
            if (isQuitting || !Application.isPlaying) return;
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded) return;
            if (instance == null)
            {
                var go = new GameObject("Toast");
                instance = go.AddComponent<Toast>();
                DontDestroyOnLoad(go);
            }
            instance.message = msg ?? string.Empty;
            float now = Time.unscaledTime;
            instance.shownAt = now;
            instance.until = now + Mathf.Max(0.4f, duration);
            instance.RefreshMessageVisual();
        }

        void Awake()
        {
            EnsureUguiBuilt();
        }

        void OnApplicationQuit()
        {
            isQuitting = true;
        }

        void OnDestroy()
        {
            StopAllCoroutines();
            if (instance == this) instance = null;
            toastCanvas = null;
            toastGroup = null;
            toastRoot = null;
            messageText = null;
        }

        void EnsureUguiBuilt()
        {
            if (toastCanvas != null) return;

            toastCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_ToastCanvas",
                Ui3ACanvasFactory.SortMilestone + 20, false, out toastGroup);
            toastGroup.alpha = 0f;

            toastRoot = Ui3ACanvasFactory.CreateRect(toastCanvas.transform, "ToastRoot",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 132f), new Vector2(480f, 44f));
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(toastRoot, "ToastReadabilityHalo",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(620f, 96f), maxAlpha: 0.38f);

            // 上下 1px 极细淡银丝
            Ui3ACanvasFactory.CreateHairline(toastRoot, "TopHairline",
                new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);
            Ui3ACanvasFactory.CreateHairline(toastRoot, "BottomHairline",
                new Vector2(0.08f, 0f), new Vector2(0.92f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // 左右对称极微朱砂菱点
            var leftDia = Ui3ACanvasFactory.CreateImage(toastRoot, "LeftDiamond",
                new Vector2(0.06f, 0.5f), new Vector2(0.06f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), Ui3ACanvasFactory.CinnabarAccent);
            leftDia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var rightDia = Ui3ACanvasFactory.CreateImage(toastRoot, "RightDiamond",
                new Vector2(0.94f, 0.5f), new Vector2(0.94f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), Ui3ACanvasFactory.CinnabarAccent);
            rightDia.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            messageText = Ui3ACanvasFactory.CreateText(toastRoot, "Message",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-64f, 0f), "",
                Ui3ACanvasFactory.SerifBoldFont, 20, Ui3ACanvasFactory.PureWhite,
                TextAnchor.MiddleCenter, addShadow: true);
        }

        void RefreshMessageVisual()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            EnsureUguiBuilt();
            messageText.text = message;
            float estW = Mathf.Clamp(message.Length * 22f + 128f, 340f, 820f);
            toastRoot.sizeDelta = new Vector2(estW, 44f);
        }

        void LateUpdate()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                if (toastGroup != null) toastGroup.alpha = 0f;
                return;
            }

            if (toastGroup == null) return;
            float now = Time.unscaledTime;
            if (now > until || string.IsNullOrEmpty(message))
            {
                if (toastGroup.alpha > 0f) toastGroup.alpha = 0f;
                return;
            }

            float fadeIn = Mathf.Clamp01((now - shownAt) / 0.16f);
            float fadeOut = Mathf.Clamp01((until - now) / 0.42f);
            float a = Mathf.Min(fadeIn, fadeOut);
            toastGroup.alpha = a;

            float lift = (1f - fadeIn) * -10f;
            toastRoot.anchoredPosition = new Vector2(0f, 132f + lift);
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            float now = Time.unscaledTime;
            if (now > until || string.IsNullOrEmpty(message)) return;
            float s = Mathf.Clamp(Screen.height / 1080f, 0.58f, 2f);

            float fadeIn = Mathf.Clamp01((now - shownAt) / 0.16f);
            float fadeOut = Mathf.Clamp01((until - now) / 0.45f);
            float a = Mathf.Min(fadeIn, fadeOut);
            if (a <= 0.01f) return;

            if (calcStyle == null)
                calcStyle = new GUIStyle(GUI.skin.label) { font = InkGoldUI.KaiFont };
            calcStyle.font = InkGoldUI.KaiFont;
            calcStyle.fontSize = Mathf.RoundToInt(25f * s);
            float textW = calcStyle.CalcSize(new GUIContent(message)).x;

            float w = Mathf.Max(500f * s, textW + 220f * s);
            float h = Mathf.Clamp(Mathf.RoundToInt(w * (150f / 900f)), 74f * s, 108f * s);
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 134f * s + (1f - fadeIn) * 10f * s, w, h);
            InkGoldUI.DrawTex(r, InkGoldUI.Tex("ink_wash_banner"), a);
            InkGoldUI.DrawText(r, message, InkGoldUI.KaiFont, Mathf.RoundToInt(25f * s),
                InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, true, a);
        }
    }
}
