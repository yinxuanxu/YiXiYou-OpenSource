using UnityEngine;

namespace Zaomeng.Realms
{
    public sealed class NineHeavenQuickTour : MonoBehaviour
    {
        public Transform player;
        public NineHeavenAtmosphereController atmosphere;
        public bool showHud = true;

        static readonly (string name, Vector3 pos, int tier)[] Waypoints =
        {
            ("第一重 · 云海浮岛", new Vector3(0f, 0.25f, 4f), 1),
            ("第二重 · 石林断桥", new Vector3(73f, 38.25f, 426f), 2),
            ("第三重 · 云台玉庭（月洞门前）", new Vector3(126f, 56.25f, 782f), 3),
            ("第四重 · 熔岩烽台（崖门与火盆）", new Vector3(137f, 88.25f, 1280f), 4),
            ("第五重 · 雪峰山亭（冰帘雪松）", new Vector3(180f, 97.25f, 1455f), 5),
            ("第六重 · 双柱引雷台（八卦阵与雷门）", new Vector3(110f, 122.25f, 1848f), 6),
            ("第七重 · 古木根桥", new Vector3(134f, 133.25f, 2060f), 7),
            ("第八重 · 朱廊宫阙", new Vector3(88f, 141.25f, 2224f), 8),
            ("第九重 · 云顶双阙入口", new Vector3(103f, 153.25f, 2514f), 9),
            ("第九重 · 云顶双阙前庭（华表与金狮）", new Vector3(103f, 175.25f, 2766f), 9),
        };

        float fpsSmooth = 60f;
        GUIStyle hudStyle;

        void Update()
        {
            if (Time.unscaledDeltaTime > 1e-4f)
                fpsSmooth = Mathf.Lerp(fpsSmooth, 1f / Time.unscaledDeltaTime, 0.08f);

            if (!player) return;

            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    Teleport(i);
                    return;
                }
            }
            if (Input.GetKeyDown(KeyCode.Alpha0))
                Teleport(9);
        }

        public void Teleport(int index)
        {
            if (!player || index < 0 || index >= Waypoints.Length) return;
            var wp = Waypoints[index];
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.SetPositionAndRotation(wp.pos, Quaternion.identity);
            if (cc) cc.enabled = true;
            if (atmosphere) atmosphere.ApplyTierImmediate(wp.tier, wp.pos + Vector3.forward * 8f);
        }

        void OnGUI()
        {
            if (!showHud || !player) return;
            if (hudStyle == null)
            {
                hudStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 15,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(12, 12, 8, 8)
                };
                hudStyle.normal.textColor = new Color(0.96f, 0.94f, 0.88f);
            }

            float z = player.position.z;
            string realm = "第一重 · 云海浮岛";
            if (z >= 2506f) realm = "第九重 · 云顶双阙";
            else if (z >= 2215f) realm = "第八重 · 朱廊宫阙";
            else if (z >= 1920f) realm = "第七重 · 古木根桥";
            else if (z >= 1627f) realm = "第六重 · 双柱引雷台";
            else if (z >= 1319f) realm = "第五重 · 雪峰山亭";
            else if (z >= 1005f) realm = "第四重 · 熔岩烽台";
            else if (z >= 720f) realm = "第三重 · 云台玉庭";
            else if (z >= 420f) realm = "第二重 · 石林断桥";

            GUI.Box(new Rect(16, 16, 430, 56),
                $"当前区域：{realm}   |   FPS: {fpsSmooth:F0}\n按键 [1-9] 切换第一至第九重   [0] 直达云顶双阙前庭",
                hudStyle);
        }
    }
}
