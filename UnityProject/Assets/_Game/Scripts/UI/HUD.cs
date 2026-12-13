using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 原型阶段的 HUD，用 IMGUI 绘制，零 Canvas 配置成本。
    /// 血条 / 装备 / 金币 / 技能冷却 / Boss 血条 / 伤害飘字 / 胜负面板。
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public GameManager game;
        public Damageable playerHealth;
        public PlayerCombat combat;
        public PlayerEquipment equipment;
        public EnemyAI boss;

        [Header("配色")]
        public Color gold = new Color(0.91f, 0.72f, 0.29f);
        public Color blood = new Color(0.78f, 0.19f, 0.16f);
        public Color panelDark = new Color(0.09f, 0.07f, 0.06f, 0.82f);
        public Color textLight = new Color(0.96f, 0.91f, 0.83f);

        Font font;
        GUIStyle textStyle;
        GUIStyle smallStyle;
        GUIStyle bigStyle;
        GUIStyle centerStyle;
        Texture2D white;
        Camera cam;
        float startedAt;
        float scale = 1f;

        void Awake()
        {
            white = Texture2D.whiteTexture;
            startedAt = Time.time;
        }

        void Start()
        {
            if (game == null) game = GameManager.Instance;
            if (game != null)
            {
                if (playerHealth == null) playerHealth = game.playerHealth;
                if (combat == null && game.playerController != null) combat = game.playerController.GetComponent<PlayerCombat>();
                if (equipment == null) equipment = game.playerEquipment;
                if (boss == null) boss = game.boss;
            }
            cam = Camera.main;
        }

        void EnsureStyles()
        {
            if (textStyle != null) return;

            try { font = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "微软雅黑", "SimHei", "Noto Sans CJK SC", "Arial" }, 20); }
            catch { font = null; }
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.font = font;
            textStyle.fontSize = 20;
            textStyle.normal.textColor = textLight;
            textStyle.alignment = TextAnchor.MiddleLeft;

            smallStyle = new GUIStyle(textStyle);
            smallStyle.fontSize = 15;
            smallStyle.normal.textColor = new Color(0.78f, 0.74f, 0.66f);

            bigStyle = new GUIStyle(textStyle);
            bigStyle.fontSize = 44;
            bigStyle.fontStyle = FontStyle.Bold;
            bigStyle.alignment = TextAnchor.MiddleCenter;

            centerStyle = new GUIStyle(textStyle);
            centerStyle.alignment = TextAnchor.MiddleCenter;
            centerStyle.fontSize = 22;
        }

        Rect R(float x, float y, float w, float h)
        {
            return new Rect(x * scale, y * scale, w * scale, h * scale);
        }

        void OnGUI()
        {
            if (game == null) game = GameManager.Instance;
            if (game == null) return;

            EnsureStyles();
            scale = Screen.height / 1080f;
            if (scale < 0.6f) scale = 0.6f;

            DrawPlayerPanel();
            DrawCoinPanel();
            DrawSkillPanel();
            DrawBossBar();
            DrawHints();
            DrawPopups();
            DrawEndScreen();
        }

        void DrawPlayerPanel()
        {
            if (!playerHealth) return;
            var r=R(34f, Screen.height/scale-71f,265f,11f);
            Fill(r,new Color(.025f,.022f,.020f,.84f));
            Fill(new Rect(r.x+1,r.y+2,(r.width-2)*playerHealth.HealthPercent,r.height-4),new Color(.54f,.17f,.13f));
            InkGoldUI.Hairline(new Rect(r.x,r.y,r.width,1));
            InkGoldUI.DrawText(new Rect(r.x,r.y-22*scale,r.width,20*scale),
                $"气血  {Mathf.CeilToInt(playerHealth.Health)} / {Mathf.CeilToInt(playerHealth.MaxHealth)}",
                InkGoldUI.ScrollFont,Mathf.RoundToInt(15*scale),InkGoldUI.Ivory,TextAnchor.MiddleLeft);
        }

        void DrawCoinPanel()
        {
            float w = Screen.width / scale;
            Rect box = R(w - 240f, 26f, 210f, 44f);
            Fill(box, panelDark);
            Fill(new Rect(box.x, box.y, 5f * scale, box.height), gold);

            GUI.Label(R(w - 226f, 26f, 60f, 44f), "金", Style(20, gold, TextAnchor.MiddleCenter));
            GUI.Label(R(w - 170f, 26f, 140f, 44f), game.Coins.ToString(), Style(26, textLight, TextAnchor.MiddleLeft));
        }

        void DrawSkillPanel()
        {
            if (combat == null) return;
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            Rect box = R(w - 132f, h - 132f, 100f, 100f);
            Fill(box, panelDark);

            float cd = combat.SkillCooldownPercent;
            if (cd > 0.001f)
            {
                Fill(new Rect(box.x, box.y + box.height * (1f - cd), box.width, box.height * cd), new Color(0f, 0f, 0f, 0.62f));
                GUI.Label(box, combat.SkillCooldownRemaining.ToString("0.0"), Style(30, new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleCenter));
            }
            else
            {
                GUI.Label(box, "K", Style(40, gold, TextAnchor.MiddleCenter));
            }

            GUI.Label(R(w - 150f, h - 28f, 136f, 24f), "旋风斩", Style(14, new Color(0.8f, 0.75f, 0.66f), TextAnchor.MiddleCenter));
        }

        void DrawBossBar()
        {
            if (boss == null || boss.Health == null) return;
            if (!boss.isActiveAndEnabled || !boss.Health.IsAlive) return;
            if (game != null && game.playerTransform != null)
            {
                float d = Mathf.Abs(game.playerTransform.position.x - boss.transform.position.x);
                if (d > 22f) return;
            }

            float w = Screen.width / scale;
            Rect bar = R(w * 0.5f - 300f, 96f, 600f, 20f);
            GUI.Label(R(w * 0.5f - 300f, 62f, 600f, 30f), boss.displayName, Style(22, new Color(1f, 0.85f, 0.55f), TextAnchor.MiddleCenter));
            Bar(bar, boss.Health.HealthPercent, new Color(0.85f, 0.24f, 0.18f), new Color(0.14f, 0.09f, 0.08f, 0.95f), new Color(0.5f, 0.35f, 0.2f));
        }

        void DrawHints()
        {
            if (Time.time - startedAt > 12f) return;
            float w = Screen.width / scale;
            float h = Screen.height / scale;
            float alpha = Mathf.Clamp01((12f - (Time.time - startedAt)) / 2f);

            Color c = new Color(0.9f, 0.86f, 0.76f, alpha);
            GUI.Label(R(w * 0.5f - 420f, h - 76f, 840f, 30f),
                "A / D 移动     空格 跳跃（可二段跳）     J 普攻三连     K 旋风斩",
                Style(19, c, TextAnchor.MiddleCenter));
        }

        void DrawPopups()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            var popups = game.Popups;
            for (int i = 0; i < popups.Count; i++)
            {
                GameManager.Popup p = popups[i];
                Vector3 sp = cam.WorldToScreenPoint(p.world);
                if (sp.z <= 0f) continue;

                float age = Time.unscaledTime - p.born;
                float k = Mathf.Clamp01(age / p.duration);
                float alpha = k < 0.65f ? 1f : 1f - (k - 0.65f) / 0.35f;
                float rise = k * 70f;

                float x = sp.x;
                float y = Screen.height - sp.y - rise;
                float size = p.size * scale * (1f + Mathf.Sin(Mathf.Clamp01(k * 4f) * Mathf.PI) * 0.15f);

                Color c = p.color;
                c.a = alpha;
                GUIStyle s = Style(Mathf.RoundToInt(size), c, TextAnchor.MiddleCenter);

                GUI.Label(new Rect(x - 90f, y - 20f, 180f, 40f), p.text, s);
            }
        }

        void DrawEndScreen()
        {
            if (!game.IsGameOver && !game.IsVictory) return;

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.62f));

            float w = Screen.width / scale;
            float h = Screen.height / scale;

            if (game.IsVictory)
            {
                GUI.Label(R(w * 0.5f - 300f, h * 0.5f - 110f, 600f, 80f), "胜  利", Style(64, gold, TextAnchor.MiddleCenter));
                GUI.Label(R(w * 0.5f - 300f, h * 0.5f - 20f, 600f, 40f), "击杀 " + game.Kills + "    金币 " + game.Coins, Style(22, textLight, TextAnchor.MiddleCenter));
            }
            else
            {
                GUI.Label(R(w * 0.5f - 300f, h * 0.5f - 110f, 600f, 80f), "败  阵", Style(64, new Color(0.85f, 0.25f, 0.2f), TextAnchor.MiddleCenter));
                GUI.Label(R(w * 0.5f - 300f, h * 0.5f - 20f, 600f, 40f), "击杀 " + game.Kills + "    金币 " + game.Coins, Style(22, textLight, TextAnchor.MiddleCenter));
            }

            GUI.Label(R(w * 0.5f - 300f, h * 0.5f + 60f, 600f, 40f), "按 R 重新开始", Style(24, new Color(0.9f, 0.85f, 0.7f), TextAnchor.MiddleCenter));
        }

        // ---------- 绘制工具 ----------

        void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void Bar(Rect r, float pct, Color fill, Color back, Color border)
        {
            Fill(new Rect(r.x - 2f * scale, r.y - 2f * scale, r.width + 4f * scale, r.height + 4f * scale), border);
            Fill(r, back);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(pct), r.height), fill);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(pct), r.height * 0.35f), new Color(1f, 1f, 1f, 0.12f));
        }

        GUIStyle Style(int size, Color color, TextAnchor anchor)
        {
            GUIStyle s = new GUIStyle(textStyle);
            s.fontSize = Mathf.RoundToInt(size * scale);
            s.normal.textColor = color;
            s.alignment = anchor;
            return s;
        }

        GUIStyle CenterStyle(int size, Color color)
        {
            return Style(size, color, TextAnchor.MiddleCenter);
        }
    }
}
