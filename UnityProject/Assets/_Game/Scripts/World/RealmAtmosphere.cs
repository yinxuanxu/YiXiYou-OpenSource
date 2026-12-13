using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 九重天氛围：按玩家高度插值雾、日光、环境光；跨天门时平滑过渡；
    /// 右上角显示当前"第X重 · 天名"。
    /// </summary>
    public class RealmAtmosphere : MonoBehaviour
    {
        public Transform player;
        public Light sun;
        // 关卡长度统一由 LevelLayout 提供

        [Header("九重天名称（与 RealmSky 的九张背景图一一对应）")]
        public string[] tierNames =
        {
            "云海浮岛", "石林天阶", "云台天宫", "炽焰火山", "冰晶雪峰",
            "雷暴紫电", "巨树森林", "天宫楼阁", "金顶神光"
        };

        // 每段的雾色 / 雾密度 / 太阳强度 / 环境光
        static readonly Color[] FogColor =
        {
            new Color(0.11f,0.13f,0.16f), new Color(0.23f,0.27f,0.31f), new Color(0.29f,0.33f,0.37f),
            new Color(0.42f,0.39f,0.34f), new Color(0.48f,0.44f,0.36f), new Color(0.54f,0.49f,0.38f),
            new Color(0.58f,0.53f,0.42f), new Color(0.60f,0.65f,0.70f), new Color(0.68f,0.73f,0.78f),
            new Color(0.85f,0.82f,0.76f)
        };
        static readonly float[] FogDensity = { 0.045f, 0.038f, 0.030f, 0.024f, 0.018f, 0.013f, 0.009f, 0.006f, 0.003f, 0.001f };
        static readonly float[] SunIntensity = { 0.55f, 0.85f, 0.92f, 1.00f, 1.06f, 1.12f, 1.18f, 1.20f, 1.14f, 1.10f };
        static readonly Color[] Ambient =
        {
            new Color(0.13f,0.15f,0.18f), new Color(0.27f,0.32f,0.36f), new Color(0.33f,0.37f,0.41f),
            new Color(0.43f,0.40f,0.35f), new Color(0.49f,0.45f,0.37f), new Color(0.54f,0.49f,0.38f),
            new Color(0.58f,0.54f,0.42f), new Color(0.65f,0.70f,0.74f), new Color(0.72f,0.77f,0.82f),
            new Color(0.66f,0.72f,0.80f)
        };

        public int CurrentTier { get; private set; }
        public event System.Action TierChanged;
        float flashUntil;
        bool initializedTier;

        Transform pinePeak;
        Camera routeCamera;

        void OnEnable()
        {
            if (pinePeak) pinePeak.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (pinePeak) pinePeak.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!pinePeak || !routeCamera) return;
            Vector3 direction = pinePeak.position - routeCamera.transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > 0.01f)
                pinePeak.rotation = Quaternion.LookRotation(direction);
        }

        void Start()
        {
            if (sun == null)
            {
                var lights = FindObjectsOfType<Light>();
                foreach (var l in lights) if (l.type == LightType.Directional) { sun = l; break; }
            }
            if (player == null)
            {
                var go = GameObject.Find("Player");
                if (go != null) player = go.transform;
            }
            var sprite = Resources.Load<Sprite>("CloudSeaPinePeak");
            if (sprite)
            {
                pinePeak = new GameObject("Cloud Sea - Mist Pine Peak").transform;
                pinePeak.SetParent(transform, false);
                pinePeak.position = new Vector3(-13f, 7f, LevelLayout.TierStart(1) + 8f);
                pinePeak.localScale = Vector3.one * 2.1f;
                pinePeak.gameObject.AddComponent<SpriteRenderer>().sprite = sprite;
                routeCamera = Camera.main;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if ((gameObject.scene.name == "NineHeaven_Travel" || gameObject.scene.name == "Underworld_Travel")
                && !TryGetComponent<NineHeavenAudioManager>(out _))
                gameObject.AddComponent<NineHeavenAudioManager>();
        }

        void Update()
        {
            if (player == null)
            {
                var go = GameObject.Find("Player");
                if (go != null) player = go.transform;
                else return;
            }

            // 连续重数 0..9：与 RealmSky 换图、TierAt 环境判定严格同一把尺子
            float t = LevelLayout.TierProgress(player.position.z);
            // 雾 / 光沿用原来的 10 段色彩，铺满全程
            float env = LevelLayout.Progress(player.position.z) * (FogColor.Length - 1);
            int i = Mathf.FloorToInt(env);
            int j = Mathf.Min(i + 1, FogColor.Length - 1);
            float k = Mathf.SmoothStep(0f, 1f, env - i);     // 平滑过渡，跨门不跳色

            RenderSettings.fogColor = Color.Lerp(FogColor[i], FogColor[j], k);
            RenderSettings.fogDensity = Mathf.Lerp(FogDensity[i], FogDensity[j], k);
            RenderSettings.ambientLight = Color.Lerp(Ambient[i], Ambient[j], k);

            if (sun != null)
            {
                float intensity = Mathf.Lerp(SunIntensity[i], SunIntensity[j], k);
                sun.intensity = intensity;
                // 从暖黄（地府/低重）到冷白（高空）
                Color warm = new Color(1f, 0.86f, 0.66f);
                Color cool = new Color(0.94f, 0.97f, 1f);
                Color daylight = Color.Lerp(warm, cool, LevelLayout.Progress(player.position.z));
                sun.color = Color.Lerp(daylight, new Color(1f, 0.90f, 0.77f),
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 9f, t)));
            }

            // 换重天时闪一下（floor 与背景取整方式相同，保证文字和画面同步）
            int tier = Mathf.Clamp(Mathf.FloorToInt(t), 0, tierNames.Length - 1);
            if (!initializedTier)
            {
                CurrentTier = tier;
                initializedTier = true;
            }
            else if (tier != CurrentTier)
            {
                CurrentTier = tier;
                flashUntil = Time.time + 0.9f;
                Toast.Show($"第{InkGoldUI.ToChineseNumeral(CurrentTier + 1, false)}重 · {tierNames[CurrentTier]}", 2.2f);
                TierChanged?.Invoke();
            }
        }

        void OnGUI()
        {
            if (MainMenu.IsOpen) return;
            float s = Mathf.Clamp(Screen.height / 1080f, 0.58f, 2f);
            bool flash = Time.time < flashUntil;

            // 右上角暗金星宿进度链 + 境界名 + 当前目标
            float washW = 356f * s, washH = 114f * s;
            InkGoldUI.DrawTex(new Rect(Screen.width - washW + 6f * s, 2f * s, washW, washH), InkGoldUI.Tex("ink_wash_tr"));

            float chainRight = Screen.width - 28f * s;
            float chainLeft = chainRight - 224f * s;
            float chainY = 26f * s;

            // 星轨连接丝线
            Color old = GUI.color;
            GUI.color = new Color(0.84f, 0.68f, 0.38f, 0.62f);
            GUI.DrawTexture(new Rect(chainLeft, chainY - 0.8f * s, chainRight - chainLeft, Mathf.Max(1.2f, 1.5f * s)), Texture2D.whiteTexture);
            GUI.color = old;

            int total = Mathf.Max(1, tierNames.Length);
            for (int n = 0; n < total; n++)
            {
                float nx = total > 1 ? Mathf.Lerp(chainLeft, chainRight, n / (float)(total - 1)) : chainRight;
                bool active = n == CurrentTier;
                bool passed = n < CurrentTier;
                float nSz = (active ? 22f : 13f) * s;
                Texture2D starTex = InkGoldUI.Tex(active ? "star_active" : (passed ? "star_lit" : "star_dim"));
                InkGoldUI.DrawTex(new Rect(nx - nSz * 0.5f, chainY - nSz * 0.5f, nSz, nSz), starTex);
            }

            string tierCn = InkGoldUI.ToChineseNumeral(CurrentTier + 1, false);
            string label = $"第{tierCn}重 · {tierNames[Mathf.Clamp(CurrentTier, 0, tierNames.Length - 1)]}";
            Color titleCol = flash ? Color.white : InkGoldUI.GoldBright;
            InkGoldUI.DrawText(new Rect(Screen.width - 360f * s, 40f * s, 332f * s, 28f * s), label,
                               InkGoldUI.KaiFont, Mathf.RoundToInt((flash ? 22f : 20f) * s),
                               titleCol, TextAnchor.MiddleRight, FontStyle.Bold, true);

            string obj = string.IsNullOrEmpty(GameFlow.CurrentObjectiveText) ? "登上九重金顶 · 击败守关妖王" : GameFlow.CurrentObjectiveText;
            InkGoldUI.DrawText(new Rect(Screen.width - 360f * s, 68f * s, 332f * s, 22f * s), obj,
                               InkGoldUI.SansFont, Mathf.RoundToInt(13f * s), InkGoldUI.InkMuted,
                               TextAnchor.MiddleRight, FontStyle.Normal, true);
        }
    }
}
