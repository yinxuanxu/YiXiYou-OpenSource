using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zaomeng
{
    public static class FirstHeavenWhitebox
    {
        const string ScenePath = "Assets/_Game/Scenes/FirstHeaven_Whitebox.unity";
        const float MainWidth = 5.6f;
        const float StepRise = 0.16f;

        static readonly Vector3[] MainRoute =
        {
            new Vector3(0, 0, 0),
            new Vector3(0, 0, 24),
            new Vector3(0, 8, 49),
            new Vector3(8, 8, 56),
            new Vector3(23, 14, 70),
            new Vector3(30, 14, 76),
            new Vector3(30, 20, 98),
            new Vector3(30, 20, 114),
            new Vector3(64, 20, 145),
            new Vector3(86, 28, 193),
            new Vector3(125, 28, 232),
            new Vector3(190, 28, 266),
            new Vector3(213, 38, 327),
            new Vector3(179, 38, 363),
            new Vector3(157, 38, 402)
        };

        static readonly Vector3[] OverlookRoute =
        {
            MainRoute[5],
            new Vector3(39, 14, 76),
            new Vector3(42, 14, 70),
            MainRoute[4]
        };

        static readonly Vector3[] PineGroveRoute =
        {
            MainRoute[9],
            new Vector3(113, 28, 187),
            new Vector3(153, 28, 206),
            MainRoute[10]
        };

        [MenuItem("Tools/Nine Heavens/Create First Heaven Whitebox")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var route = new GameObject("第一重 · 路线白盒").transform;
            for (int i = 1; i < MainRoute.Length; i++)
                Deck(route, $"主路 {i:00}", MainRoute[i - 1], MainRoute[i], MainWidth);
            for (int i = 1; i < OverlookRoute.Length; i++)
                Deck(route, $"望云亭支路 {i:00}", OverlookRoute[i - 1], OverlookRoute[i], 3.6f);
            for (int i = 1; i < PineGroveRoute.Length; i++)
                Deck(route, $"云松台支路 {i:00}", PineGroveRoute[i - 1], PineGroveRoute[i], 4.2f);

            Landing(route, "石狮前庭", MainRoute[1], 12, 10);
            Landing(route, "回身平台", MainRoute[3], 8, 8);
            Landing(route, "松台岔口", MainRoute[5], 9, 9);
            Landing(route, "望云亭台基", OverlookRoute[2], 8, 8);
            Landing(route, "天门上庭", MainRoute[6] + Vector3.forward * 5, 12, 10);
            Landing(route, "云崖上台", Vector3.Lerp(MainRoute[9], MainRoute[10], .20f), 20, 12);
            Landing(route, "云松台", PineGroveRoute[1], 22, 18);
            Landing(route, "云海回望台", Vector3.Lerp(MainRoute[11], MainRoute[10], .20f), 25, 17);
            Landing(route, "石林前庭", MainRoute[13], 23, 19);

            var terrain = new GameObject("山体与远景 · 体块").transform;
            for (int i = 1; i < MainRoute.Length; i++)
                RockSupport(terrain, $"主路岩基 {i:00}", MainRoute[i - 1], MainRoute[i], 16 + i, 14 + i);
            for (int i = 1; i < OverlookRoute.Length; i++)
                RockSupport(terrain, $"望云亭岩基 {i:00}", OverlookRoute[i - 1], OverlookRoute[i], 5, 9);
            for (int i = 1; i < PineGroveRoute.Length; i++)
                RockSupport(terrain, $"云松台岩基 {i:00}", PineGroveRoute[i - 1], PineGroveRoute[i], 7, 12);
            RockSupport(terrain, "云松台台基层", PineGroveRoute[1] + Vector3.back * 9,
                PineGroveRoute[1] + Vector3.forward * 9, 22, 13);
            Box(terrain, "远景峰群 · 左", new Vector3(-105, -15, 190), new Vector3(50, 72, 68), Quaternion.Euler(0, 19, 0));
            Box(terrain, "远景峰群 · 右", new Vector3(318, 0, 290), new Vector3(71, 100, 55), Quaternion.Euler(0, 33, 0));
            Box(terrain, "第二重 · 石林轮廓", new Vector3(156, 24, 492), new Vector3(58, 64, 33), Quaternion.Euler(0, 25, 0));

            var markers = new GameObject("地标与接缝").transform;
            Marker(markers, "A · 还阳接缝（待主场景实测）", MainRoute[0]);
            Marker(markers, "B · 石狮前庭", MainRoute[1]);
            Marker(markers, "C · 望云亭", OverlookRoute[2]);
            Marker(markers, "D · 云松台", PineGroveRoute[1]);
            Marker(markers, "E · 二重接缝", MainRoute[MainRoute.Length - 1]);
            Box(markers, "左狮座", new Vector3(-4, .55f, 23), new Vector3(1.4f, 1.1f, 1.8f), Quaternion.identity);
            Box(markers, "右狮座", new Vector3(4, .55f, 23), new Vector3(1.4f, 1.1f, 1.8f), Quaternion.identity);
            foreach (float x in new[] { 26.9f, 33.1f })
            {
                Box(markers, "天门石座", new Vector3(x, 20.23f, 101), new Vector3(1.2f, .5f, 1.2f), Quaternion.identity);
                Box(markers, "天门木柱", new Vector3(x, 23.24f, 101), new Vector3(.75f, 5.52f, .75f), Quaternion.identity);
            }
            Box(markers, "门楣", new Vector3(30, 26.4f, 101), new Vector3(8, .8f, 1.2f), Quaternion.identity);
            BuildRailingSample(markers, 24.2f);
            BuildRailingSample(markers, 35.8f);

            var views = new GameObject("固定验收机位").transform;
            View(views, "01 入口仰望", new Vector3(-1, 1.7f, 4), new Vector3(0, 10, 49));
            View(views, "02 登阶看云海", new Vector3(1, 9.7f, 50), new Vector3(30, 16, 73));
            View(views, "03 松台回望", new Vector3(42, 15.7f, 70), new Vector3(0, 4, 29));
            View(views, "04 穿门回头", new Vector3(30, 21.7f, 109), new Vector3(30, 21, 86));
            View(views, "05 云松台望主路", PineGroveRoute[1] + Vector3.up * 1.7f, MainRoute[10] + Vector3.up * 2);
            View(views, "06 石林入口", MainRoute[13] + Vector3.up * 1.7f, new Vector3(156, 48, 492));
            CreateRunner();
            var sunlight = new GameObject("白盒方向光").AddComponent<Light>();
            sunlight.type = LightType.Directional;
            sunlight.transform.rotation = Quaternion.Euler(42, -35, 0);

            Physics.SyncTransforms();
            Validate(MainRoute);
            Validate(OverlookRoute);
            Validate(PineGroveRoute);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Unable to save " + ScenePath);
            Debug.Log($"[FirstHeaven] Forward and reverse floor samples passed. Main {Length(MainRoute):F1} m, overlook {Length(OverlookRoute):F1} m, pine grove {Length(PineGroveRoute):F1} m.");
        }

        static float Length(Vector3[] points)
        {
            float length = 0;
            for (int i = 1; i < points.Length; i++)
                length += Vector3.Distance(points[i - 1], points[i]);
            return length;
        }

        static void Deck(Transform parent, string name, Vector3 start, Vector3 end, float width)
        {
            var delta = end - start;
            var horizontal = Vector3.ProjectOnPlane(delta, Vector3.up);
            float length = horizontal.magnitude;
            var rotation = Quaternion.LookRotation(horizontal);
            int count = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta.y) / StepRise));
            float depth = length / count;
            for (int i = 0; i < count; i++)
            {
                var center = start + horizontal * ((i + .5f) / count);
                center.y = start.y + delta.y * ((i + 1f) / count) - .3f;
                if (name == "主路 02")
                    FirstHeavenStonework.Place(parent, $"试拼石阶 {i + 1:00}", center,
                        new Vector3(width, .6f, depth + .025f), rotation, .025f);
                else
                    Box(parent, $"{name} · {i + 1:00}", center, new Vector3(width, .6f, depth + .025f), rotation);
            }
        }

        static void Landing(Transform parent, string name, Vector3 center, float width, float depth)
        {
            Box(parent, name, center - Vector3.up * .617f, new Vector3(width, 1.2f, depth), Quaternion.identity);
        }

        static void RockSupport(Transform parent, string name, Vector3 start, Vector3 end, float width, float height)
        {
            var delta = end - start;
            var rotation = Quaternion.LookRotation(delta);
            var up = rotation * Vector3.up;
            var center = (start + end) * .5f - Vector3.up * .45f - up * (height * .5f);
            var block = Box(parent, name, center, new Vector3(width, height, delta.magnitude), rotation);
            UnityEngine.Object.DestroyImmediate(block.GetComponent<Collider>());
        }

        static void BuildRailingSample(Transform parent, float x)
        {
            const float deckTop = 19.983f;
            for (int panel = 0; panel < 5; panel++)
                FirstHeavenStonework.Place(parent, "石栏板样段", new Vector3(x, deckTop + .52f, 99 + panel * 2),
                    new Vector3(.23f, .76f, 1.74f), Quaternion.identity, .018f);
            for (int post = 0; post <= 5; post++)
                FirstHeavenStonework.Place(parent, "石栏柱样段", new Vector3(x, deckTop + .55f, 98 + post * 2),
                    new Vector3(.36f, 1.10f, .36f), Quaternion.identity, .028f);
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            go.transform.localScale = size;
            return go;
        }

        static Transform Marker(Transform parent, string name, Vector3 location)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.position = location;
            return marker;
        }

        static void View(Transform parent, string name, Vector3 position, Vector3 target)
        {
            var marker = Marker(parent, name, position);
            marker.LookAt(target);
            marker.gameObject.AddComponent<Camera>().enabled = false;
        }

        static void CreateRunner()
        {
            var runner = new GameObject("白盒试玩 · WASD / 鼠标");
            runner.layer = 2;
            runner.transform.position = new Vector3(0, .05f, 4);
            var capsule = runner.AddComponent<CharacterController>();
            capsule.center = Vector3.up * .9f;
            capsule.height = 1.8f;
            capsule.radius = .32f;
            capsule.stepOffset = .31f;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(runner.transform, false);
            visual.transform.localPosition = capsule.center;
            visual.transform.localScale = new Vector3(.64f, .9f, .64f);
            var cameraObject = new GameObject("主相机");
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<Camera>().farClipPlane = 450;
            cameraObject.AddComponent<AudioListener>();
            var orbit = cameraObject.AddComponent<ThirdPersonCamera>();
            orbit.target = runner.transform;
            orbit.collisionMask = ~(1 << 2);
            runner.AddComponent<ThirdPersonController>().cameraTransform = cameraObject.transform;
        }

        static void Validate(Vector3[] route)
        {
            ValidateDirection(route);
            var reverse = (Vector3[])route.Clone();
            Array.Reverse(reverse);
            ValidateDirection(reverse);
        }

        static void ValidateDirection(Vector3[] route)
        {
            float? lastHeight = null;
            for (int i = 1; i < route.Length; i++)
            {
                int count = Mathf.CeilToInt(Vector3.Distance(route[i - 1], route[i]) / .1f);
                for (int j = 0; j <= count; j++)
                {
                    var point = Vector3.Lerp(route[i - 1], route[i], (float)j / count);
                    if (!Physics.Raycast(point + Vector3.up * .7f, Vector3.down, out var hit, 1.4f, ~(1 << 2)))
                        throw new InvalidOperationException($"Missing floor at {point}");
                    if (lastHeight.HasValue && Mathf.Abs(hit.point.y - lastHeight.Value) > .23f)
                        throw new InvalidOperationException($"Unexpected floor height change at {point}");
                    lastHeight = hit.point.y;
                }
            }
        }
    }
}
