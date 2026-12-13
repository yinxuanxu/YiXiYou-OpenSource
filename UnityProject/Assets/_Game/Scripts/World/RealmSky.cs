using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 九重天背景：全景天空盒，随玩家沿天阶前进（+Z / 高度）逐重切换。
    /// 采用「段内保持纯图 + 过天门快速交叉淡化」，每一重都有清晰、可辨识的变化，
    /// 而不是全程两张图淡淡地糊在一起。
    /// </summary>
    [ExecuteAlways]
    public class RealmSky : MonoBehaviour
    {
        [Header("目标")]
        public Transform player;
        // 关卡长度 / 每重分段统一由 LevelLayout 提供（唯一坐标源）

        [Header("过渡")]
        [Tooltip("每一重末尾用于交叉淡化的比例：0.25 = 前 75% 保持纯图，后 25% 换到下一重")]
        [Range(0.05f, 0.5f)] public float blendZone = 0.25f;
        [Tooltip("整体亮度")]
        public float exposure = 1f;

        [Header("预览与调试")]
        [Tooltip("-1 = 跟随玩家；0..8 = 强制显示第 1..9 重，方便在 Scene 视图里逐重查看")]
        [Range(-1, 8)] public int previewTier = -1;
        [Tooltip("Play 时左上角显示当前重数 / 贴图 / 混合值")]
        public bool showDebug = true;

        public static readonly string[] Names =
        {
            "01-云海浮岛", "02-石林天阶", "03-云台天宫", "04-炽焰火山", "05-冰晶雪峰",
            "06-雷暴紫电", "07-巨树森林", "08-天宫楼阁", "09-金顶神光"
        };

        Texture2D[] tex;
        Material mat;
        bool warned;
        int currentA, currentB;
        float currentK;
        float currentT;

        /// <summary>当前第几重（1..9）</summary>
        public int CurrentTier { get { return currentA + 1; } }
        public bool PreviewLocked { get { return previewTier >= 0; } }

        void OnEnable() { Apply(); }

        void Update()
        {
            // Play 时可用 [ / ] 手动逐重预览，\ 恢复跟随玩家（方便快速检查九重变化，不影响正常玩法）
            if (Application.isPlaying && showDebug)
            {
                if (Input.GetKeyDown(KeyCode.LeftBracket)) previewTier = Mathf.Max(-1, previewTier - 1);
                if (Input.GetKeyDown(KeyCode.RightBracket)) previewTier = Mathf.Min(Names.Length - 1, previewTier + 1);
                if (Input.GetKeyDown(KeyCode.Backslash)) previewTier = -1;
            }
            Apply();
        }

        /// <summary>贴图按需重载：任何一张没加载成功，下一帧继续重试，不永久缓存 null。</summary>
        void LoadTextures()
        {
            if (tex == null) tex = new Texture2D[Names.Length];
            int missing = 0;
            for (int i = 0; i < Names.Length; i++)
            {
                if (tex[i] == null) tex[i] = Resources.Load<Texture2D>("Sky/" + Names[i]);
                if (tex[i] == null) missing++;
            }
            if (missing > 0 && !warned)
            {
                Debug.LogWarning("[RealmSky] 有 " + missing + " 张天空贴图未加载，请检查 Assets/_Game/Resources/Sky/ 下的文件名与导入状态");
                warned = true;
            }
            if (missing == 0) warned = false;
        }

        void Apply()
        {
            LoadTextures();

            if (mat == null)
            {
                var sh = Shader.Find("Zaomeng/RealmSkyBlend");
                if (sh == null)
                {
                    if (!warned) { Debug.LogError("[RealmSky] 找不到 Shader: Zaomeng/RealmSkyBlend"); warned = true; }
                    return;
                }
                mat = new Material(sh) { name = "RealmSky (runtime)" };
            }

            if (player == null)
            {
                var go = GameObject.Find("Player");
                if (go != null) player = go.transform;
            }

            // 0..8：第 1 重 = 0，第 9 重 = 8
            currentT = PreviewLocked
                ? (float)previewTier
                : (player != null ? LevelLayout.TierProgress(player.position.z) : 0f);

            int a = Mathf.Clamp(Mathf.FloorToInt(currentT), 0, Names.Length - 1);
            int b = Mathf.Min(a + 1, Names.Length - 1);
            float frac = currentT - a;

            // 段内保持纯图，只在末段快速交叉淡化；整数点两侧都是纯图，不会跳变
            float zone = Mathf.Clamp(blendZone, 0.05f, 0.5f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((frac - (1f - zone)) / zone));

            currentA = a; currentB = b; currentK = k;

            mat.SetTexture("_TexA", tex[a] != null ? tex[a] : Texture2D.whiteTexture);
            mat.SetTexture("_TexB", tex[b] != null ? tex[b] : Texture2D.whiteTexture);
            mat.SetFloat("_Blend", k);
            mat.SetFloat("_Exposure", exposure);

            RenderSettings.skybox = mat;

            var cam = Camera.main;
            if (cam != null && cam.clearFlags != CameraClearFlags.Skybox) cam.clearFlags = CameraClearFlags.Skybox;
        }

        void OnGUI()
        {
            if (!showDebug || !Application.isPlaying) return;
            float s = Mathf.Max(0.8f, Screen.height / 1080f);
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15f * s) };
            st.normal.textColor = new Color(1f, 0.92f, 0.6f);
            string pos = player != null ? "z=" + player.position.z.ToString("F1") : "player=NULL";
            string info = "[九重天] " + pos +
                          "   第 " + CurrentTier + " 重 · " + Names[Mathf.Clamp(currentA, 0, Names.Length - 1)] +
                          "   图 " + (currentA + 1) + "→" + (currentB + 1) +
                          "   混合 " + currentK.ToString("F2") +
                          (PreviewLocked ? "   [预览锁定]" : "") +
                          "    [ / ] 逐重预览, \\ 恢复";
            GUI.Label(new Rect(12f * s, 12f * s, 1300f * s, 26f * s), info, st);
        }
    }
}
