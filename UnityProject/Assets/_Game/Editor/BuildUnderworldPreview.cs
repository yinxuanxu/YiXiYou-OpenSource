using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    public static class BuildUnderworldPreview
    {
        const string Source = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string Target = "Assets/_Game/Scenes/Underworld_Whitebox.unity";
        const float Width = 3.2f;
        const float Tread = .42f;
        const float Rise = .2f;

        static Transform root;
        static Material stone, rock, trim, brass, milk, water, exterior;

        public static void Build()
        {
            var scene = Prepare(false);
            if (!EditorSceneManager.SaveScene(scene, Target, true))
                throw new InvalidOperationException("无法保存地府白盒场景");
            Debug.Log("地府路线白盒已生成：" + Target);
        }

        internal static UnityEngine.SceneManagement.Scene Prepare(bool campaign)
        {
            var scene = EditorSceneManager.OpenScene(Source, OpenSceneMode.Single);
            var player = GameObject.Find("Player");
            var skin = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(
                renderer => renderer.name == "MonkeyMesh");
            if (!skin || AssetDatabase.GetAssetPath(skin.sharedMesh) != "Assets/_Game/Models/MonkeyFinal3.fbx")
                throw new InvalidOperationException("未找到主场景正式猴哥 MonkeyFinal3.fbx");

            if (!campaign)
            {
            foreach (var component in UnityEngine.Object.FindObjectsOfType<MainMenu>(true))
                UnityEngine.Object.DestroyImmediate(component);
            foreach (var component in UnityEngine.Object.FindObjectsOfType<CheckpointManager>(true))
                UnityEngine.Object.DestroyImmediate(component);
            foreach (var component in UnityEngine.Object.FindObjectsOfType<GameFlow>(true))
                UnityEngine.Object.DestroyImmediate(component);
            foreach (var component in UnityEngine.Object.FindObjectsOfType<TravelEnemyAI>(true))
                component.gameObject.SetActive(false);
            foreach (var orb in UnityEngine.Object.FindObjectsOfType<EssenceOrb>(true))
                orb.gameObject.SetActive(false);
            foreach (var hud in UnityEngine.Object.FindObjectsOfType<InventoryUI>(true))
                UnityEngine.Object.DestroyImmediate(hud);
            foreach (var hud in UnityEngine.Object.FindObjectsOfType<SkillHUD>(true))
                UnityEngine.Object.DestroyImmediate(hud);
            }

            stone = Surface("暗灰石阶", new Color(.36f, .385f, .415f));
            rock = Surface("洞壁白盒", new Color(.235f, .25f, .265f));
            trim = Surface("青灰石栏", new Color(.27f, .3f, .33f));
            brass = Surface("旧铜灯环", new Color(.46f, .36f, .235f));
            milk = Surface("冷白灯芯", new Color(.73f, .78f, .85f));
            milk.EnableKeyword("_EMISSION");
            milk.SetColor("_EmissionColor", new Color(.39f, .42f, .47f));
            water = Surface("冥河白盒", new Color(.068f, .09f, .115f));
            water.SetFloat("_Glossiness", .76f);
            exterior = Surface("露天青灰接台", new Color(.45f, .47f, .435f));

            root = new GameObject("地府路线白盒").transform;
            var preview = root.gameObject.AddComponent<UnderworldPreview>();
            preview.mainCampaign = campaign;
            preview.player = player.GetComponent<Motor3D>();
            preview.combat = player.GetComponent<TravelCombat>();
            preview.playerCamera = UnityEngine.Object.FindObjectOfType<ThirdPersonCamera>();
            preview.sky = UnityEngine.Object.FindObjectOfType<RealmSky>();
            preview.sky.showDebug = false;
            preview.sky.enabled = false;
            preview.atmosphere = UnityEngine.Object.FindObjectOfType<RealmAtmosphere>();
            preview.atmosphere.enabled = false;
            preview.sun = UnityEngine.Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (preview.sun) preview.sun.enabled = false;
            preview.startPoint = Point("地底出生", new Vector3(-9.8f, -7.94f, -59f));
            preview.middlePoint = Point("折返落脚", new Vector3(2.3f, -4.74f, -56.4f));
            preview.exitPoint = Point("地面落脚", new Vector3(-7.8f, .12f, -42.1f));

            Deck("殿外与灯座平台", -13f, -6f, -62f, -57.2f, -8f, stone);
            Stairs("第一跑", new Vector3(-6f, -8f, -59f), Vector3.right, 16);
            Deck("第一折返台", .72f, 4.5f, -60.6f, -53.4f, -4.8f, stone);
            Stairs("第二跑", new Vector3(.72f, -4.8f, -55f), Vector3.left, 16);
            Deck("第二折返台", -10f, -6f, -56.6f, -49f, -1.6f, stone);
            Stairs("出冥短阶", new Vector3(-7.8f, -1.6f, -49f), Vector3.forward, 8);
            Deck("洞口外侧走道", -9.7f, -5.9f, -45.64f, -37f, .04f, exterior);
            Deck("露天转向接台", -9.7f, 2f, -39.8f, -37f, .05f, exterior);
            Deck("第一重入口接缝", -2f, 2f, -37f, -13.6f, .035f, exterior);

            Rail("低处水岸", new Vector3(-13f, -8f, -57.2f), new Vector3(-6f, -8f, -57.2f));
            Rail("第一折返外沿", new Vector3(4.5f, -4.8f, -60.6f), new Vector3(4.5f, -4.8f, -53.4f));
            Rail("上层外沿", new Vector3(-10f, -1.6f, -56.6f), new Vector3(-10f, -1.6f, -49f));
            Rail("第二跑上方外沿", new Vector3(.72f, -4.8f, -53.4f), new Vector3(4.5f, -4.8f, -53.4f));
            Box("黑水面", new Vector3(-5f, -9.1f, -59f), new Vector3(24f, .15f, 14f), water, false);
            Box("转轮殿残台占位", new Vector3(-11.5f, -8.75f, -65f), new Vector3(6f, 2.4f, 4.2f), trim);
            for (int i = 0; i < 3; i++)
                Box("残殿立柱", new Vector3(-13.6f + i * 2.1f, -6.3f, -64f), new Vector3(.45f, 2.6f, .45f), rock);

            Box("地底背岩", new Vector3(-5f, -4.1f, -68f), new Vector3(27f, 15f, 3.4f), rock);
            Box("地底西崖", new Vector3(-16f, -4f, -57.5f), new Vector3(3f, 16f, 21f), rock);
            Box("地底东崖", new Vector3(7.4f, -4f, -58f), new Vector3(4.6f, 16f, 20f), rock);
            Box("地底岩顶", new Vector3(-4.5f, 4.5f, -57f), new Vector3(27f, 2.5f, 19f), rock);
            Box("上行窟封岩", new Vector3(1.4f, -2.2f, -48.1f), new Vector3(14.3f, 11.8f, 2.4f), rock);
            Box("出口岩唇", new Vector3(-8.1f, 4f, -45.2f), new Vector3(6.7f, 1.5f, 4.4f), rock);
            Box("裂隙左壁", new Vector3(-11f, .2f, -46.2f), new Vector3(2.75f, 7f, 8.5f), rock);
            Box("裂隙右壁", new Vector3(-4.8f, .2f, -46.8f), new Vector3(2.3f, 7f, 7f), rock);

            var first = Lamp("第一盏可敲冥灯", new Vector3(-7.85f, -8f, -60.5f), true);
            var second = Lamp("折返台可敲冥灯", new Vector3(3.75f, -4.8f, -54.2f), true);
            Lamp("始发照明", new Vector3(-11.5f, -8f, -61.4f), false);
            Lamp("第一跑照明", new Vector3(-2.8f, -6.4f, -60.75f), false);
            Lamp("第二跑照明", new Vector3(-2.8f, -3.2f, -53.25f), false);
            Lamp("高处照明", new Vector3(-9.5f, -1.6f, -49.6f), false);
            preview.lanterns = new[] { first.GetComponent<Damageable>(), second.GetComponent<Damageable>() };
            preview.lanternLights = new[] { first.GetComponentInChildren<Light>(), second.GetComponentInChildren<Light>() };

            return scene;
        }

        static Material Surface(string name, Color color) =>
            new Material(Shader.Find("Standard")) { name = name, color = color };

        static Transform Point(string name, Vector3 position)
        {
            var point = new GameObject(name).transform;
            point.SetParent(root);
            point.position = position;
            return point;
        }

        static GameObject Box(string name, Vector3 pos, Vector3 size, Material material, bool solid = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(root);
            box.transform.position = pos;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) UnityEngine.Object.DestroyImmediate(box.GetComponent<BoxCollider>());
            return box;
        }

        static void Deck(string name, float x0, float x1, float z0, float z1, float top, Material material) =>
            Box(name, new Vector3((x0 + x1) * .5f, top - .35f, (z0 + z1) * .5f),
                new Vector3(x1 - x0, .7f, z1 - z0), material);

        static void Stairs(string name, Vector3 start, Vector3 forward, int count)
        {
            Quaternion angle = Quaternion.LookRotation(forward);
            Vector3 right = angle * Vector3.right;
            for (int i = 0; i < count; i++)
            {
                Vector3 front = start + forward * (i * Tread) + Vector3.up * ((i + 1) * Rise);
                var step = Box(name + " " + (i + 1), front + forward * (Tread * .5f) - Vector3.up * .44f,
                    new Vector3(Width, .88f, Tread), stone);
                step.transform.rotation = angle;
            }
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 edge = right * side * (Width * .5f + .1f);
                Rail(name + "栏", start + edge, start + edge + forward * (count * Tread) + Vector3.up * (count * Rise));
            }
        }

        static void Rail(string name, Vector3 from, Vector3 to)
        {
            var rail = Box(name, (from + to) * .5f + Vector3.up * .46f,
                new Vector3(.24f, .92f, Vector3.Distance(from, to)), trim);
            rail.transform.rotation = Quaternion.LookRotation(to - from);
        }

        static GameObject Lamp(string name, Vector3 position, bool interactive)
        {
            Transform lamp = Point(name, position);
            Box("石灯座", position + Vector3.up * .36f, new Vector3(.52f, .72f, .52f), trim)
                .transform.SetParent(lamp);
            Box("灯芯", position + Vector3.up * .94f, new Vector3(.24f, .28f, .24f), milk, false)
                .transform.SetParent(lamp);
            Box("旧铜灯盖", position + Vector3.up * 1.12f, new Vector3(.38f, .1f, .38f), brass, false)
                .transform.SetParent(lamp);
            var light = Point("局部冷白光", position + Vector3.up * 1.24f);
            light.SetParent(lamp);
            var glow = light.gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(.91f, .94f, 1f);
            glow.intensity = interactive ? .75f : 1.55f;
            glow.range = interactive ? 3.3f : 6f;
            if (interactive)
            {
                Vector3 ringCenter = position + Vector3.up * 1.31f;
                const int ringSides = 12;
                for (int i = 0; i < ringSides; i++)
                {
                    float angle = i * 2f * Mathf.PI / ringSides;
                    var segment = Box("铜环",
                        ringCenter + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * .14f,
                        new Vector3(.078f, .028f, .035f), brass, false);
                    segment.transform.rotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
                    segment.transform.SetParent(lamp);
                }
                var collider = lamp.gameObject.AddComponent<BoxCollider>();
                collider.center = Vector3.up * .96f;
                collider.size = new Vector3(.43f, .65f, .43f);
                lamp.gameObject.AddComponent<Damageable>();
            }
            return lamp.gameObject;
        }
    }
}
