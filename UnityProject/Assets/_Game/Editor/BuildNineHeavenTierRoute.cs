using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.EditorTools
{
    internal static class BuildNineHeavenTierRoute
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        static readonly string[] PhysicalLandmarks =
        {
            "StoneBridge", "CliffGate", "MossStele", "MoonScreen", "RitualCenser", "LavaBeacon",
            "DragonBrazier", "SnowShelter", "ThunderPillar", "RootBridge", "NearCorridor", "GoldenQue"
        };

        [Serializable] class View
        {
            public string id;
            public Vector3 position;
            public Vector3 target;
            public float fov;
        }

        [Serializable] class Layout
        {
            public string title;
            public string name;
            public Vector3 origin;
            public float width;
            public Vector3[] road;
            public Vector3[] branch;
            public View[] views;
        }

        public static void RunSummitWhitebox() => Build(9, false);
        public static void RunAllWhiteboxes()
        {
            for (int tier = 2; tier <= 9; tier++) Build(tier, false);
        }

        public static void CheckLandmarkCorridors()
        {
            var report = new StringBuilder();
            var masks = new[] { "", "", "CliffGate|StoneBridge|MossStele", "MoonScreen|RitualCenser",
                "LavaBeacon|DragonBrazier", "SnowShelter", "ThunderPillar", "RootBridge",
                "NearCorridor", "GoldenQue" };
            for (int tier = 2; tier <= 9; tier++)
            {
                var layout = ReadLayout(tier);
                var scene = EditorSceneManager.OpenScene($"{Kit}/Tier{tier}/Tier{tier}_ArtTrial.unity");
                var tags = masks[tier].Split('|');
                report.AppendLine($"Tier {tier}");
                foreach (var node in scene.GetRootGameObjects())
                {
                    if (!Array.Exists(tags, tag => node.name.Contains(tag))) continue;
                    var meshes = node.GetComponentsInChildren<MeshFilter>();
                    var contact = new Collider[meshes.Length];
                    for(int j=0;j<meshes.Length;j++)
                    {
                        var c = meshes[j].gameObject.AddComponent<MeshCollider>();
                        c.sharedMesh = meshes[j].sharedMesh;
                        contact[j] = c;
                    }
                    Physics.SyncTransforms();
                    foreach (var route in new[] { layout.road,layout.branch })
                    {
                        int hitCount=0;
                        for(int seg=1;seg<route.Length;seg++)
                        {
                            Vector3 start=route[seg-1], end=route[seg];
                            Vector3 right=Vector3.Cross(Vector3.up,end-start).normalized;
                            int steps=Mathf.CeilToInt(Vector3.Distance(start,end)/.20f);
                            for(int sample=0;sample<=steps;sample++)
                            {
                                Vector3 p=Vector3.Lerp(start,end,(float)sample/steps);
                                foreach(float height in new[]{.20f,.94f,1.75f})
                                {
                                    Vector3 rayStart=p+Vector3.up*height-right*.33f;
                                    var ray=new Ray(rayStart,right);
                                    if(Array.Exists(contact,c=>c.Raycast(ray,out _,.66f)))hitCount++;
                                }
                            }
                        }
                        string path=ReferenceEquals(route,layout.road)?"main":"branch";
                        report.AppendLine($"  {node.name}, {path}: {hitCount} intersections");
                    }
                    foreach(var c in contact) UnityEngine.Object.DestroyImmediate(c);
                }
            }
            File.WriteAllText(Path.GetFullPath("../output/九重天写实概念/搭景参考包/地标物理净空巡检.txt"),report.ToString());
            Debug.Log(report);
        }
        public static void VerifyThresholdStone()
        {
            const string id = "NH_P0_TaperedThreshold";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var prefab = ReadyAsset(Kit + "/Tier2", id);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Bounds bounds = instance.GetComponentInChildren<Renderer>().bounds;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            var size = bounds.size;
            if (Mathf.Abs(size.x-1.732f)>.02f || Mathf.Abs(size.y-.22f)>.02f ||
                Mathf.Abs(size.z-.84f)>.02f || Mathf.Abs(bounds.min.y)>.01f)
                throw new InvalidOperationException($"Bad import dimensions or pivot: {bounds:F3}");
            var camera = new GameObject("Threshold review camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.5f,.54f,.56f);
            camera.fieldOfView = 42;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f,.55f,.55f);
            var light = new GameObject("Raking light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.transform.rotation = Quaternion.Euler(27,-38,0);
            string output = Path.GetFullPath("../output/九重天写实概念/搭景参考包/第二重/过门石样件");
            Directory.CreateDirectory(output);
            BuildNineHeavenTier1Review.Capture(camera,output,"正侧实机", new Vector3(1.55f,.92f,-1.9f), bounds.center);
            BuildNineHeavenTier1Review.Capture(camera,output,"顶面实机", new Vector3(.15f,2.35f,-.005f), bounds.center);
            File.WriteAllText(Path.Combine(output,"尺寸实测.txt"),$"Y-up dimensions {size:F3} m; bottom {bounds.min.y:F3} m.");
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, $"{Kit}/Tier2/{id}/Tier2_ThresholdAssetReview.unity");
        }
        public static void VerifyProductionTrial()
        {
            RunSummitWhitebox();
            RunArtTrials();
            CheckTrialInterfaces();
            CheckLandmarkCorridors();
            CaptureTrialInterfaces();
        }
        public static void RunArtTrials()
        {
            for (int tier = 2; tier <= 9; tier++) Build(tier, true);
        }

        static bool StagedModel(string folder,string id) =>
            File.Exists($"{folder}/{id}/{id}.fbx");
        static GameObject ReadyAsset(string folder, string id)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{id}/{id}.prefab");
            return prefab ? prefab : BuildNineHeavenTier1Review.ImportPart($"{folder}/{id}/{id}.fbx");
        }
        public static void CaptureTrialInterfaces()
        {
            string root = Path.GetFullPath("../output/九重天写实概念/搭景参考包/跨重实机接头");
            for (int tier=2;tier<=9;tier++)
            {
                string previousName=tier==2?"Tier1_OpeningArtTrial":$"Tier{tier-1}_ArtTrial";
                var previous=EditorSceneManager.OpenScene($"{Kit}/Tier{tier-1}/{previousName}.unity");
                var next=EditorSceneManager.OpenScene($"{Kit}/Tier{tier}/Tier{tier}_ArtTrial.unity",OpenSceneMode.Additive);
                Vector3 seam=ReadLayout(tier).origin;
                if(tier>2)
                    foreach(var node in previous.GetRootGameObjects())node.transform.position+=ReadLayout(tier-1).origin;
                foreach(var node in next.GetRootGameObjects())
                {
                    node.transform.position+=seam;
                    var camera = node.GetComponent<Camera>();
                    if(camera)camera.enabled=false;
                    var light = node.GetComponent<Light>();
                    if(light && light.type==LightType.Directional)light.enabled=false;
                }
                var review=new GameObject("Temporary seam review").AddComponent<Camera>();
                review.clearFlags=RenderSettings.skybox?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
                review.backgroundColor=new Color(.65f,.73f,.80f);
                review.farClipPlane=150;
                review.fieldOfView=54;
                string output=Path.Combine(root,$"T{tier-1}_T{tier}");
                Directory.CreateDirectory(output);
                BuildNineHeavenTier1Review.Capture(review,output,"前望",
                    seam+new Vector3(.6f,1.72f,-10),seam+new Vector3(0,2.0f,24));
                BuildNineHeavenTier1Review.Capture(review,output,"回望",
                    seam+new Vector3(-.6f,1.72f,10),seam+new Vector3(0,2.0f,-24));
                BuildNineHeavenTier1Review.Capture(review,output,"俯视",
                    seam+new Vector3(0,16,-.1f),seam);
            }
        }
        public static void CheckInterfaces() => CheckInterfaces(false);

        public static void CheckTrialInterfaces() => CheckInterfaces(true);

        public static void VerifyNightTrial()
        {
            BuildNineHeavenTier1FullScale.RunDressed();
            CheckTrialInterfaces();
        }

        static void CheckInterfaces(bool dressed)
        {
            var report = new StringBuilder();
            for (int tier = 2; tier <= 9; tier++)
            {
                var nextLayout = ReadLayout(tier);
                Vector3 origin = nextLayout.origin;
                string stage = dressed ? "ArtTrial" : "FullScaleWhitebox";
                string previousName = tier == 2 ? "Tier1_OpeningArtTrial" : $"Tier{tier-1}_{stage}";
                var previous = EditorSceneManager.OpenScene($"{Kit}/Tier{tier-1}/{previousName}.unity");
                var next = EditorSceneManager.OpenScene($"{Kit}/Tier{tier}/Tier{tier}_{stage}.unity", OpenSceneMode.Additive);
                if (tier > 2)
                    foreach (var node in previous.GetRootGameObjects())
                        node.transform.position += ReadLayout(tier-1).origin;
                foreach (var node in next.GetRootGameObjects()) node.transform.position += origin;
                report.AppendLine($"T{tier-1} to T{tier}: {origin:F2}");
                foreach (float lateral in new[] { 0f, -2.25f, 2.25f })
                {
                    Vector3 seam = origin + Vector3.right*lateral;
                    BothWays(new[] { seam - Vector3.forward*6, seam, seam + Vector3.forward*6 },
                        $"  lateral {lateral:F2} m", report);
                }
            }
            string output = Path.GetFullPath("../output/九重天写实概念/搭景参考包/" +
                (dressed ? "试摆跨重接缝胶囊验收.txt" : "跨重接缝胶囊验收.txt"));
            File.WriteAllText(output, report.ToString());
            Debug.Log(report);
        }

        static Layout ReadLayout(int tier) => JsonUtility.FromJson<Layout>(
            File.ReadAllText($"{Kit}/Tier{tier}/RouteLayout.json"));
        public static void Build(int tier, bool dressed)
        {
            string folder = $"{Kit}/Tier{tier}";
            var layout = ReadLayout(tier);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            string output = Path.GetFullPath($"../output/九重天写实概念/搭景参考包/{layout.title}/" +
                (dressed ? "成品试摆" : "全尺白盒"));
            Directory.CreateDirectory(output);
            string mode = dressed ? "Trial" : "Whitebox";
            Material stone = MaterialAt(folder, mode + " Route", new Color(.58f,.46f,.32f));
            Material side = MaterialAt(folder, mode + " Branch", new Color(.3f,.57f,.48f));
            Material rock = MaterialAt(folder, mode + " Terrain", new Color(.33f,.40f,.48f));
            Material marker = MaterialAt(folder, mode + " Landmarks", new Color(.57f,.33f,.27f));
            if (dressed)
            {
                Material source = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/Tier1/Trial Seam SlabMain.mat");
                stone = TrialStone(folder, tier, source);
                side = stone;
            }
            if (dressed)
            {
                var interfaceStone = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/Tier1/Trial Seam SlabMain.mat");
                Vector3 last = layout.road[layout.road.Length-1];
                var pieces = new Vector3[layout.road.Length+2];
                pieces[0] = layout.road[0];
                pieces[1] = pieces[0] + Vector3.forward*8;
                Array.Copy(layout.road,1,pieces,2,layout.road.Length-2);
                pieces[pieces.Length-2] = last - Vector3.forward*8;
                pieces[pieces.Length-1] = last;
                Strip(folder, mode + " Main", pieces, layout.width, stone, true, interfaceStone, layout.origin.z, tier == 9);
            }
            else Strip(folder, mode + " Main", layout.road, layout.width, stone, summit: tier == 9);
            Strip(folder, mode + " Branch Walk", layout.branch, 3.2f, side, dressed);

            if (!dressed) foreach (int i in new[] { 2, 3, 5, 7 })
            {
                Vector3 p = layout.road[i];
                Vector3 forward = Flat(layout.road[i+1] - p).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                for (int j = 0; j < 2; j++)
                {
                    float sign = (i == 3 ? -1 : 1);
                    Vector3 center = p + sign * right * (16 + j*10) + forward * (j * 7 - 3);
                    float clearance = Mathf.Max((new Vector2(10+j*3,22+j*4)).magnitude*.5f + 3.2f, 15);
                    if (RouteDistance(center, layout.road) < clearance ||
                        RouteDistance(center, layout.branch) < clearance) continue;
                    Box("Terrain envelope", center - Vector3.up * (8+j*3),
                        new Vector3(10+j*3, 29+j*8, 22+j*4), rock);
                }
            }

            var outputLabel = new StringBuilder();
            if (dressed)
            {
                outputLabel.AppendLine("Structural trial with terrain proxies; landmark mesh collision active.");
                if (tier > 2)
                    foreach (int section in new[] { 1, 2, 4, 6, 7 })
                    {
                        if (tier == 9 && section >= 6) continue;
                        Vector3 start=layout.road[section-1], end=layout.road[section];
                        Vector3 sideward=Vector3.Cross(Vector3.up,Flat(end-start)).normalized;
                        float flank=section%3==0?-1f:1f;
                        for(int k=0;k<3;k++)
                        {
                            Vector3 road=Vector3.Lerp(start,end,(k+.65f)/3);
                            Vector3 anchor=road+sideward*flank*(10f+k*2.5f);
                            if(RouteDistance(anchor,layout.branch)<8.5f)continue;
                            var formation=PlaceContextRock(folder,tier,anchor-Vector3.up*(13+k*3),
                                16+k*4,section*53+k*39);
                            KeepOutside(formation,road,sideward*flank,3.6f);
                        }
                    }
                if (tier > 2)
                {
                    AddRouteSupport(layout.road, layout.branch, layout.width, rock, summit: tier == 9);
                    AddRouteSupport(layout.branch, layout.road, 3.2f, rock);
                    Vector3 p = layout.road[4];
                    Vector3 branch = layout.branch[1];
                    switch (tier)
                    {
                        case 3:
                            Vector3 moonGate = p + Vector3.forward*20;
                                                        var screen = PlaceAsset(folder,"T3_MoonScreen",moonGate,6.8f,0);
                            FitPortal(screen,layout.road,moonGate);
                            FitMoonSill(screen,moonGate);
                            PlaceAsset(folder,"T3_RitualCenser",branch + Vector3.right*2,1.65f,0);
                            break;
                        case 4:
                            Vector3 beacon = p + new Vector3(42,0,-22);
                            PlaceContextRock(folder,tier,beacon-Vector3.up*28,28,55);
                            Box("Beacon foundation reserve",beacon - Vector3.up*1.1f,new Vector3(11,2.2f,10),rock);
                            PlaceAsset(folder,"T4_LavaBeacon",beacon,8.5f,15);
                            Vector3 bowl = branch + new Vector3(1.7f,0,-2.4f);
                            Box("Brazier bay reserve",bowl - Vector3.up*.65f,new Vector3(2.8f,1.3f,2.8f),rock);
                            PlaceAsset(folder,"T4_DragonBrazier",bowl,1.45f,-52);
                            if(StagedModel(folder,"T4_CooledLavaBank"))
                            {
                                var bank=PlaceAsset(folder,"T4_CooledLavaBank",
                                    layout.road[2]+new Vector3(-11,-3.6f,5),9,27);
                                KeepOutside(bank,layout.road[2],Vector3.left,4.5f);
                            }
                            if(StagedModel(folder,"T4_LavaSpire"))
                                PlaceAsset(folder,"T4_LavaSpire",p+new Vector3(-30,-19,27),38,-34);
                            break;
                        case 5:
                            Vector3 shelter = branch + Vector3.right*5.6f;
                            PlaceContextRock(folder,tier,shelter-Vector3.up*19f,19f,128);
                            Box("Snow shelter foundation reserve",shelter - Vector3.up*2.4f,
                                new Vector3(9,4.8f,8),rock);
                            PlaceAsset(folder,"T5_SnowShelter",shelter,5.4f,-30);
                            if(StagedModel(folder,"T5_IceCurtain"))
                            {
                                Vector3 cliff = layout.road[2];
                                var ice = PlaceAsset(folder,"T5_IceCurtain",cliff+new Vector3(12,-5,3),12,-45);
                                KeepOutside(ice,cliff,Vector3.right,4.6f);
                            }
                            break;
                        case 6:
                            PlaceContextRock(folder,tier,p-Vector3.right*6.8f-Vector3.up*11f,11f,65);
                            PlaceContextRock(folder,tier,p+new Vector3(8.4f,-12,-8),12f,134);
                            PlaceAsset(folder,"T6_ThunderPillar",p - Vector3.right*6.8f,8.8f,0);
                            PlaceAsset(folder,"T6_ThunderPillar",p + new Vector3(8.4f,0,-8),8.8f,19);
                            if(StagedModel(folder,"T6_ThunderGate"))
                            {
                                Vector3 exit=layout.road[7];
                                FitPortal(PlaceAsset(folder,"T6_ThunderGate",exit-Vector3.up*.12f,7.2f,180),
                                    layout.road,exit);
                            }
                            break;
                        case 7:
                            Vector3 a = layout.road[3], b = layout.road[4];
                            PlaceAsset(folder,"T7_RootBridge",(a+b)*.5f - Vector3.up*4.5f,5,47);
                            if(StagedModel(folder,"T7_AncientTreeCanopy"))
                            {
                                Vector3 grove=a+new Vector3(13,0,6);
                                PlaceContextRock(folder,tier,grove-Vector3.up*15,15,85);
                                var tree=PlaceAsset(folder,"T7_AncientTreeCanopy",grove,14,27);
                                KeepOutside(tree,a,Vector3.right,5.2f);
                            }
                            break;
                        case 8:
                                                        Vector3 corridor = (layout.road[2]+layout.road[3])*.5f;
                            FitPortal(PlaceAsset(folder,"T8_NearCorridor",corridor,7,49),layout.road,corridor);
                            if(StagedModel(folder,"T8_CorridorCorner"))
                                PlaceAsset(folder,"T8_CorridorCorner",layout.road[4]+new Vector3(7,0,-2),7.1f,34);
                            break;
                        case 9:
                            Vector3 que = layout.road[7];
                            var twin = PlaceAsset(folder,"T9_GoldenQue",que-Vector3.up*.88f,13,180);
                            FitPortal(twin,layout.road,que);
                            SetQueMaterial(folder,twin);
                            if(StagedModel(folder,"T9_GoldenHuabiao"))
                                foreach(float sideSign in new[]{-1f,1f})
                                    PlaceAsset(folder,"T9_GoldenHuabiao",que+new Vector3(sideSign*4.75f,-.08f,-10),5.6f,180);
                            for(int k=0;k<4;k++)
                            {
                                float z=270+k*17;
                                float polarity=k%2==0?-1f:1f;
                                PlaceContextRock(folder,tier,new Vector3(24f*polarity,1f,z),
                                    16f+k%2*2,70*k+14);
                            }
                            break;
                    }
                }
                if (tier == 2)
                {
                    PlaceAsset(folder, "T2_KarstPier", layout.road[2] + new Vector3(12,-13,-6), 16, 20);
                    PlaceAsset(folder, "T2_KarstPier", layout.road[4] + new Vector3(-13,-15,6), 20, -35);
                    Vector3 stele = layout.branch[1] + new Vector3(-1.1f,0,0);
                    PlaceAsset(folder, "T2_MossStele", stele, 2.8f, 35);
                    PlaceAsset(folder, "T2_KarstPier", stele - Vector3.up*18.1f, 18, 32);
                    AddRouteSupport(layout.road, layout.branch, layout.width, rock, true, true);
                    AddRouteSupport(layout.branch, layout.road, 3.2f, rock, false, true);
                    PlaceAsset(folder, "T2_CliffGate", layout.road[7], 8, 0);
                    Vector3 bridge = (layout.road[3] + layout.road[4]) * .5f;

                    PlaceAsset(folder, "T2_StoneBridge", bridge - Vector3.up*7.5f, 8.5f, 90,
                        new Vector2(6.6f, 30));
                    PlaceAsset(folder, "T2_KarstPier", bridge + new Vector3(-4,-20,-15), 20, 31);
                    PlaceAsset(folder, "T2_KarstPier", bridge + new Vector3(4,-20,15), 20, -53);
                    for (int segment = 1; segment < layout.road.Length; segment++)
                    {
                        Vector3 a = layout.road[segment-1], b = layout.road[segment];
                        Vector3 sideward = Vector3.Cross(Vector3.up, b-a).normalized;
                        if (segment == 4) continue;
                        int rocks = segment == 1 ? 7 : 5;
                        for (int k = 1; k < rocks; k++)
                        {
                            Vector3 p = Vector3.Lerp(a,b,(float)k/rocks) + sideward*(5+k%2*1.75f);
                            if (RouteDistance(p,layout.branch) < 5.5f) continue;
                            var pillar = PlaceAsset(folder, "T2_KarstPier", p - Vector3.up*(12+k),
                                14+k, 66*k+21*segment);
                            KeepOutside(pillar,Vector3.Lerp(a,b,(float)k/rocks),sideward,3.2f);
                        }
                    }
                    var first = layout.road[1];
                    var second = layout.road[2];
                    Vector3 slopeRight = Vector3.Cross(Vector3.up,Flat(second-first)).normalized;
                    var tier1 = Kit + "/Tier1";
                    for (int i=0;i<7;i++)
                    {
                        Vector3 at=Vector3.Lerp(first,second,(i+.35f)/7);
                        float sideGap=5.7f+i%3*.38f;
                        float rockHeight=6.2f+i%3*2.1f;
                        Vector3 root=at+slopeRight*sideGap;
                        var cliff = PlaceAsset(tier1,"T1_06_RockShoulder",root-Vector3.up*3.1f,rockHeight,
                            34+i*71);
                        root += KeepOutside(cliff,at,slopeRight,3.4f);
                        if (i%2==0)
                            PlaceAsset(tier1,"T1_07_AncientPine",
                                root+slopeRight*.8f+Vector3.up*(rockHeight-3.8f),4.8f+i*.2f,i*103);
                    }
                    Vector3 bridgeDeck=layout.road[3];
                    foreach(float sign in new[] { -1f, 1f })
                    {
                        Vector3 bank=bridgeDeck+new Vector3(sign*4.7f,-6.4f,sign*10.5f+27);
                        PlaceAsset(tier1,"T1_06_RockShoulder",bank,6.2f,55+sign*70);
                    }
                    for (int i = 0; i < 19; i++)
                    {
                        Vector3 p = new Vector3(-85 + i*7, -25 - i%4*5, 36 + (i*53)%280);
                        if (RouteDistance(p,layout.road) < 12 || RouteDistance(p,layout.branch) < 10) continue;
                        PlaceAsset(folder, "T2_KarstPier", p, 25 + i%7*5, 29*i);
                    }
                    var cloud = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/Tier1/CloudSea.mat");
                    for (int layer = 0; cloud && layer < 3; layer++)
                    {
                        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                        UnityEngine.Object.DestroyImmediate(plane.GetComponent<Collider>());
                        plane.name = "Cloud sea";
                        plane.transform.position = new Vector3(0,-12-layer*2,140);
                        plane.transform.localScale = new Vector3(68,1,68);
                        plane.GetComponent<Renderer>().sharedMaterial = cloud;
                    }
                }
            }

            Vector3 landmark = layout.road[tier == 9 ? 7 : 4];
            if (tier < 9)
            {
                Vector3 exit = layout.road[layout.road.Length-1];
                Vector3 hint = exit + Vector3.forward * 24;
                Box("Next tier vista envelope L", hint + new Vector3(-7,2.2f,0),
                    new Vector3(4,12,8), rock);
                Box("Next tier vista envelope R", hint + new Vector3(8,5,9),
                    new Vector3(5,17,8), rock);
            }
            if (!dressed)
            {
                Box(layout.name + " envelope L", landmark + new Vector3(-5,2.7f,0),
                    new Vector3(1.4f,5.4f,2), marker);
                Box(layout.name + " envelope R", landmark + new Vector3(5,2.7f,0),
                    new Vector3(1.4f,5.4f,2), marker);
            }

            if (dressed)
                foreach (var node in scene.GetRootGameObjects())
                    if (Array.Exists(PhysicalLandmarks, tag=>node.name.Contains(tag)))
                        foreach (var mesh in node.GetComponentsInChildren<MeshFilter>())
                            mesh.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh.sharedMesh;
            var sun = new GameObject("Route sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(48, -34, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.61f,.67f,.73f);
            var camera = new GameObject("Route review camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.65f,.73f,.8f);
            if (dressed)
            {
                SetAtmosphere(folder,tier,sun);
                camera.clearFlags = CameraClearFlags.Skybox;
            }
            camera.farClipPlane = 850;
            foreach (var view in layout.views)
            {
                camera.fieldOfView = view.fov;
                BuildNineHeavenTier1Review.Capture(camera, output, view.id, view.position, view.target);
            }

            BuildNineHeavenTier1Review.Capture(camera, output, "A_回望上重",
                layout.road[0] + new Vector3(0,1.7f,12), new Vector3(0,2,-24));
            if (dressed)
            {
                if (tier == 4)
                {
                    Vector3 bowl = layout.branch[1] + new Vector3(1.7f,0,-2.4f);
                    BuildNineHeavenTier1Review.Capture(camera, output, "螭首火盆落位",
                        bowl + new Vector3(3,1.7f,-2.8f),bowl + Vector3.up*.8f);
                }
                if (tier == 3)
                {
                    Vector3 moonGate = layout.road[4] + Vector3.forward*20;
                    BuildNineHeavenTier1Review.Capture(camera,output,"月洞净空",
                        moonGate+new Vector3(0,1.65f,-7),moonGate+Vector3.up*1.8f);

                }
                var inspect = Path.Combine(output, "围栏巡检");
                Directory.CreateDirectory(inspect);
                foreach (Vector3 p in new[] { layout.branch[0], layout.branch[layout.branch.Length-1] })
                {
                    BuildNineHeavenTier1Review.Capture(camera, inspect,
                        $"岔口_{p.z:000}m", p + new Vector3(0,19,-.2f), p);
                }
                if(tier == 2)
                    BuildNineHeavenTier1Review.Capture(camera, output, "桥侧巡检",
                        new Vector3(-70,12,122), new Vector3(-46,3,124));
                RenderSettings.fog = false;
            }
            Vector3 middle = (layout.road[0] + layout.road[layout.road.Length-1]) * .5f;
            BuildNineHeavenTier1Review.Capture(camera, output, "09_全景",
                middle + new Vector3(138,210,-88), middle);
            BuildNineHeavenTier1Review.Capture(camera, output, "10_俯视巡检",
                middle + new Vector3(0,315,-.1f), middle);
            if (dressed) RenderSettings.fog = true;
            camera.transform.SetPositionAndRotation(layout.views[0].position,
                Quaternion.LookRotation(layout.views[0].target - layout.views[0].position));

            outputLabel.AppendLine($"Global entrance: {layout.origin:F2}");
            outputLabel.AppendLine($"Global exit: {(layout.origin+layout.road[layout.road.Length-1]):F2}");
            bool mainPass = BothWays(layout.road, "Main", outputLabel);
            bool branchPass = BothWays(layout.branch, "Branch", outputLabel);
            File.WriteAllText(Path.Combine(output, "通行验收.txt"), outputLabel.ToString());
            EditorSceneManager.SaveScene(scene, $"{folder}/Tier{tier}_" +
                (dressed ? "ArtTrial.unity" : "FullScaleWhitebox.unity"));
            AssetDatabase.SaveAssets();
            if (!mainPass || !branchPass) throw new InvalidOperationException($"{layout.title}: {outputLabel}");
            Debug.Log($"{layout.title}: {outputLabel}");
        }

        static void AddRouteSupport(Vector3[] points, Vector3[] junctionRoute, float width, Material material, bool skipBridge = false, bool lotusRail = false, bool summit = false)
        {
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i-1], b = points[i];
                Vector3 forward = (b-a).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                Quaternion rotation = Quaternion.LookRotation(forward);
                int count = Mathf.CeilToInt(Vector3.Distance(a,b)/3);
                for (int j = 0; j < count; j++)
                {
                    Vector3 start = Vector3.Lerp(a,b,(float)j/count);
                    Vector3 end = Vector3.Lerp(a,b,(float)(j+1)/count);
                    Vector3 center = (start+end)*.5f;
                    float length = Vector3.Distance(start,end);
                    bool onBridge = skipBridge && i == 4 && Mathf.Abs(center.z-124) < 15f;
                    float spanWidth = RouteWidth(width,center,summit);
                    if (!onBridge)
                        SupportBox("Stone supporting course", center - Vector3.up*1.25f,
                            new Vector3(spanWidth-.17f,2.2f,length), rotation, material);
                    foreach (float sign in new[] { -1f, 1f })
                    {
                        Vector3 edgeStart = a + JoinOffset(points,i-1,RouteWidth(width,a,summit)*.5f-.05f)*sign;
                        Vector3 edgeEnd = b + JoinOffset(points,i,RouteWidth(width,b,summit)*.5f-.05f)*sign;
                        Vector3 e0 = Vector3.Lerp(edgeStart,edgeEnd,(float)j/count);
                        Vector3 e1 = Vector3.Lerp(edgeStart,edgeEnd,(float)(j+1)/count);
                        Vector3 edge = (e0+e1)*.5f;
                        if (RouteDistance(edge,junctionRoute) < 3.35f) continue;
                        bool detailed = (lotusRail || summit && edge.z >= 265f) && !onBridge;
                        if (detailed) PlaceRail(edge,e1-e0);
                        SupportBox("Provisional parapet", edge + Vector3.up*.39f,
                            new Vector3(.24f,.78f,Vector3.Distance(e0,e1)),
                            Quaternion.LookRotation(e1-e0), material, !detailed && !onBridge);
                    }
                }
            }
        }

        static void PlaceRail(Vector3 edge, Vector3 segment)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                Kit + "/Tier1/T1_10_LotusRail/T1_10_LotusRail.prefab");
            var rail = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var renderers = rail.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var scale = new Vector3(segment.magnitude/bounds.size.x,1.18f/bounds.size.y,.34f/bounds.size.z);
            rail.transform.localScale = Vector3.Scale(rail.transform.localScale,scale);
            rail.transform.rotation = Quaternion.LookRotation(segment)*Quaternion.Euler(0,90,0);
            rail.transform.position = edge - Vector3.up*.055f - rail.transform.rotation*
                Vector3.Scale(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z),scale);
            foreach (var collider in rail.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }
        static void SupportBox(string name, Vector3 center, Vector3 size, Quaternion rotation, Material material, bool visible = true)
        {
            var node = GameObject.CreatePrimitive(PrimitiveType.Cube);
            node.name = name;
            node.transform.SetPositionAndRotation(center,rotation);
            node.transform.localScale = size;
            node.GetComponent<Renderer>().sharedMaterial = material;
            node.GetComponent<Renderer>().enabled = visible;
            if (name != "Provisional parapet") UnityEngine.Object.DestroyImmediate(node.GetComponent<Collider>());
        }

        static float RouteDistance(Vector3 position, Vector3[] points)
        {
            float best = float.PositiveInfinity;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 direction = Flat(points[i] - points[i-1]);
                Vector3 relative = Flat(position - points[i-1]);
                float along = Mathf.Clamp01(Vector3.Dot(relative, direction)/direction.sqrMagnitude);
                best = Mathf.Min(best, (relative - direction*along).magnitude);
            }
            return best;
        }

        static Vector3 Flat(Vector3 vector) => new Vector3(vector.x,0,vector.z);

        static void SetQueMaterial(string folder, GameObject twin)
        {
            string path=$"{folder}/Trial Twin Que Stonework.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            var renderers=twin.GetComponentsInChildren<Renderer>();
            if(!material)
            {
                var reference=renderers[0].sharedMaterial;
                material=new Material(Shader.Find("Zaomeng/NineHeaven/Tier9 Que Stonework"));
                foreach(string property in new[]{"_MainTex","_BumpMap","_OcclusionMap"})
                    material.SetTexture(property,reference.GetTexture(property));
                const string pbr="Assets/_Game/Models/Realms/RealisticPBR/";
                material.SetTexture("_Wood",AssetDatabase.LoadAssetAtPath<Texture2D>(pbr+"AgedCinnabarWood/albedo.png"));
                material.SetTexture("_Stone",AssetDatabase.LoadAssetAtPath<Texture2D>(pbr+"CarvedBluestone/albedo.png"));
                material.SetTexture("_Roof",AssetDatabase.LoadAssetAtPath<Texture2D>(pbr+"DampDarkTile/albedo.png"));
                material.SetTexture("_DetailNormal",AssetDatabase.LoadAssetAtPath<Texture2D>(pbr+"CarvedBluestone/normal.png"));
                AssetDatabase.CreateAsset(material,path);
            }
            var bounds=renderers[0].bounds;
            foreach(var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.sharedMaterial=material;
            }
            material.SetTexture("_Front",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/TrialTwinQueFront.png"));
            Vector3 localPivot=renderers[0].transform.position;
            material.SetVector("_Datum",new Vector4(bounds.min.y-localPivot.y,bounds.size.y,
                bounds.min.x-localPivot.x,bounds.size.x));
            EditorUtility.SetDirty(material);
        }
        static void SetAtmosphere(string folder, int tier, Light key)
        {
            var settings = new[]
            {
                (new Color(.73f,.80f,.84f),new Color(1f,.94f,.85f),1f,.008f,0f,38f),
                (new Color(.77f,.82f,.84f),new Color(1f,.95f,.83f),1.04f,.007f,-.08f,44f),
                (new Color(.61f,.54f,.49f),new Color(1f,.77f,.54f),.76f,.011f,.18f,25f),
                (new Color(.76f,.82f,.88f),new Color(.87f,.92f,1f),1.05f,.011f,.12f,36f),
                (new Color(.51f,.57f,.66f),new Color(.76f,.84f,1f),.65f,.015f,.26f,29f),
                (new Color(.67f,.77f,.73f),new Color(.99f,.93f,.73f),.88f,.010f,.02f,36f),
                (new Color(.77f,.78f,.81f),new Color(1f,.89f,.72f),1f,.007f,-.06f,33f),
                (new Color(.82f,.75f,.67f),new Color(1f,.91f,.79f),.91f,.008f,.07f,23f)
            };
            var (fog,sun,exposure,density,cloud,angle)=settings[tier-2];
            string path=$"{folder}/Trial Sky.mat";
            var sky=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!sky)
            {
                sky=new Material(Shader.Find("Zaomeng/NineHeaven/Route Sky"));
                AssetDatabase.CreateAsset(sky,path);
            }
            sky.SetColor("_HorizonColor",Color.Lerp(Color.white,fog,.50f));
            sky.SetColor("_SkyColor",Color.Lerp(Color.white,fog,.36f));
            sky.SetFloat("_CloudAmount",cloud);
            sky.SetFloat("_Exposure",exposure);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox=sky;
            RenderSettings.sun=key;
            RenderSettings.fog=true;
            RenderSettings.fogColor=fog;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=density;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Color.Lerp(new Color(.64f,.70f,.77f),fog,.30f);
            RenderSettings.ambientEquatorColor=new Color(.43f,.44f,.45f);
            RenderSettings.ambientGroundColor=new Color(.27f,.25f,.24f);
            key.color=sun;
            key.intensity=1.25f*exposure;
            key.shadows=LightShadows.Soft;
            key.shadowBias=.09f;
            key.shadowNormalBias=.55f;
            key.shadowNearPlane=.35f;
            key.transform.rotation=Quaternion.Euler(angle,-34,0);
            if(tier==2)return;
            var cloudMat=AssetDatabase.LoadAssetAtPath<Material>(Kit+"/Tier1/CloudSea.mat");
            for(int i=0;cloudMat&&i<3;i++)
            {
                var plane=GameObject.CreatePrimitive(PrimitiveType.Plane);
                UnityEngine.Object.DestroyImmediate(plane.GetComponent<Collider>());
                plane.name="Cloud sea";
                plane.transform.position=new Vector3(0,-11-i*2.4f,140);
                plane.transform.localScale=new Vector3(68,1,68);
                plane.GetComponent<Renderer>().sharedMaterial=cloudMat;
            }
        }
        static Material TrialStone(string folder, int tier, Material source)
        {
            string path = $"{folder}/Trial Walk Stone.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material,path);
            }
            Color[] tones =
            {
                Color.white, new Color(.88f,.91f,.89f), new Color(.53f,.51f,.48f),
                new Color(.94f,.97f,1f), new Color(.67f,.73f,.77f),
                new Color(.80f,.76f,.66f), new Color(.81f,.83f,.84f), new Color(.92f,.91f,.86f)
            };
            material.SetColor("_Color", tones[tier-2]);
            EditorUtility.SetDirty(material);
            return material;
        }
        static Material MaterialAt(string folder, string name, Color color)
        {
            string path = $"{folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Standard")) { color = color };
            material.SetFloat("_Glossiness", .1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static float RouteWidth(float width,Vector3 point,bool summit)
        {
            if(!summit)return width;
            return Mathf.Lerp(width,12f,Mathf.InverseLerp(255,295,point.z));
        }
        static Vector3 JoinOffset(Vector3[] points, int index, float halfWidth)
        {
            Vector3 incoming = points[Math.Max(index,1)] - points[Math.Max(index,1)-1];
            int outgoing = Math.Min(index,points.Length-2);
            Vector3 a = Vector3.Cross(Vector3.up,incoming).normalized;
            Vector3 b = Vector3.Cross(Vector3.up,points[outgoing+1]-points[outgoing]).normalized;
            Vector3 miter = (a+b).normalized;
            return miter * (halfWidth / Mathf.Max(.55f,Vector3.Dot(miter,a)));
        }
        static void Strip(string folder, string name, Vector3[] points, float width, Material material,
            bool stairs = false, Material interfaceStone = null, float globalZ = 0, bool summit = false)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var interior = new List<int>();
            var connection = new List<int>();
            float along = globalZ;
            for (int seg = 1; seg < points.Length; seg++)
            {
                Vector3 a = points[seg-1], b = points[seg];
                Vector3 offsetA = JoinOffset(points,seg-1,RouteWidth(width,a,summit)*.5f);
                Vector3 offsetB = JoinOffset(points,seg,RouteWidth(width,b,summit)*.5f);
                float length = Flat(b-a).magnitude;
                float rise = b.y - a.y;
                bool seam = interfaceStone && (seg == 1 || seg == points.Length-1);
                List<int> faces = seam ? connection : interior;
                float seamStart = a.z + globalZ;
                bool steps = stairs && Mathf.Abs(rise) > .25f;
                int stepCount = steps ? Mathf.CeilToInt(Mathf.Abs(rise)/.15f) : 1;
                float previousY = a.y;
                for (int i = 0; i < stepCount; i++)
                {
                    float t0 = (float)i/stepCount, t1 = (float)(i+1)/stepCount;
                    Vector3 left0 = Vector3.Lerp(a-offsetA,b-offsetB,t0);
                    Vector3 right0 = Vector3.Lerp(a+offsetA,b+offsetB,t0);
                    Vector3 left1 = Vector3.Lerp(a-offsetA,b-offsetB,t1);
                    Vector3 right1 = Vector3.Lerp(a+offsetA,b+offsetB,t1);
                    float u0 = (seam ? seamStart : along) + t0*length;
                    float u1 = (seam ? seamStart : along) + t1*length;
                    if (steps)
                    {
                        float y = Mathf.Lerp(a.y,b.y,t1);
                        left0.y = right0.y = left1.y = right1.y = y;
                        Vector3 priorLeft = left0, priorRight = right0;
                        priorLeft.y = priorRight.y = previousY;
                        Quad(priorLeft,left0,priorRight,right0,0,Mathf.Abs(y-previousY),Color.black,faces);
                        previousY = y;
                    }
                    Quad(left0,left1,right0,right1,u0,u1,Color.white,faces);
                }
                along += length;
            }

            string path = $"{folder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool exists = mesh;
            if (!exists) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetColors(colors);
            mesh.subMeshCount = interfaceStone ? 2 : 1;
            mesh.SetTriangles(interior,0);
            if (interfaceStone) mesh.SetTriangles(connection,1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (exists) EditorUtility.SetDirty(mesh);
            else AssetDatabase.CreateAsset(mesh, path);

            var walk = new GameObject(name);
            if (name.EndsWith("Branch Walk",StringComparison.Ordinal))
                walk.transform.position += Vector3.up*.006f;
            walk.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = walk.AddComponent<MeshRenderer>();
            if (interfaceStone) renderer.sharedMaterials = new[] { material,interfaceStone };
            else renderer.sharedMaterial = material;
            walk.AddComponent<MeshCollider>().sharedMesh = mesh;

            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float row0,float row1,Color flag,List<int> faces)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                uv.Add(new Vector2(0,row0)); uv.Add(new Vector2(0,row1));
                uv.Add(new Vector2(Flat(c-a).magnitude,row0)); uv.Add(new Vector2(Flat(d-b).magnitude,row1));
                for (int j=0;j<4;j++) colors.Add(flag);
                faces.Add(start); faces.Add(start+1); faces.Add(start+2);
                faces.Add(start+2); faces.Add(start+1); faces.Add(start+3);
            }
        }
        static void Box(string name, Vector3 at, Vector3 size, Material material)
        {
            var node = GameObject.CreatePrimitive(PrimitiveType.Cube);
            node.name = name;
            node.transform.position = at;
            node.transform.localScale = size;
            node.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(node.GetComponent<Collider>());
        }

        static GameObject PlaceContextRock(string folder, int tier, Vector3 point, float height, float yaw)
        {
            var rock = PlaceAsset(Kit + "/Tier1","T1_06_RockShoulder",point,height,yaw);
            string path=$"{folder}/Trial Context Rock.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material)
            {
                var original=rock.GetComponentInChildren<Renderer>().sharedMaterial;
                material=new Material(original);
                Color[] tones =
                {
                    new Color(.87f,.88f,.84f),new Color(.51f,.48f,.45f),
                    new Color(.89f,.94f,1f),new Color(.59f,.65f,.73f),
                    new Color(.71f,.81f,.65f),new Color(.83f,.79f,.74f),new Color(.83f,.80f,.75f)
                };
                material.SetColor("_Color",tones[tier-3]);
                AssetDatabase.CreateAsset(material,path);
            }
            foreach(var renderer in rock.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial=material;
            rock.name="Context rock proxy";
            return rock;
        }
        static Vector3 KeepOutside(GameObject asset, Vector3 lane, Vector3 outward, float clearance)
        {
            float nearest = float.PositiveInfinity;
            foreach (var renderer in asset.GetComponentsInChildren<Renderer>())
            {
                Bounds b = renderer.bounds;
                float radius = Mathf.Abs(outward.x)*b.extents.x + Mathf.Abs(outward.z)*b.extents.z;
                nearest = Mathf.Min(nearest,Vector3.Dot(b.center-lane,outward)-radius);
            }
            Vector3 move = outward*Mathf.Max(0,clearance-nearest);
            asset.transform.position += move;
            return move;
        }
        static void FitMoonSill(GameObject screen, Vector3 floor)
        {
            var meshes = screen.GetComponentsInChildren<MeshFilter>();
            var colliders = new List<MeshCollider>();
            foreach (var mesh in meshes)
            {
                var collider = mesh.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh.sharedMesh;
                colliders.Add(collider);
            }
            Physics.SyncTransforms();
            float sill = floor.y;
            for (int i=-16;i<=16;i++)
            {
                var ray = new Ray(floor + new Vector3(0,2.7f,i*.09f),Vector3.down);
                foreach (var collider in colliders)
                    if (collider.Raycast(ray,out var hit,2.75f))sill=Mathf.Max(sill,hit.point.y);
            }
            foreach (var collider in colliders)UnityEngine.Object.DestroyImmediate(collider);
            screen.transform.position -= Vector3.up * Mathf.Max(0,sill-floor.y-.045f);
            Debug.Log($"Moon screen sill: {sill-floor.y:F3} m before fit.");
        }
        static void FitPortal(GameObject portal, Vector3[] route, Vector3 center)
        {
            var meshes = portal.GetComponentsInChildren<MeshFilter>();
            var colliders = new Collider[meshes.Length];
            for(int i=0;i<meshes.Length;i++)
            {
                var c = meshes[i].gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = meshes[i].sharedMesh;
                colliders[i] = c;
            }
            int best = int.MaxValue;
            Vector3 original = portal.transform.position;
            Vector3 candidate = original;
            Quaternion originalRotation = portal.transform.rotation, candidateRotation = originalRotation;
            foreach (float yaw in new[] { 0f, -12f, 12f, -28f, 28f })
            foreach (float drop in new[] { 0f, .24f, .48f, .72f, .95f })
            foreach (float lateral in new[] { 0f, -.5f, .5f, -1f, 1f })
            {
                Quaternion turn = Quaternion.Euler(0,yaw,0);
                portal.transform.SetPositionAndRotation(center + turn*(original-center) +
                    new Vector3(lateral,-drop,0), turn*originalRotation);
                Physics.SyncTransforms();
                int hits = 0;
                for (int seg = 1; seg < route.Length; seg++)
                {
                    Vector3 start=route[seg-1], end=route[seg];
                    Vector3 right=Vector3.Cross(Vector3.up,end-start).normalized;
                    int steps=Mathf.CeilToInt(Vector3.Distance(start,end)/.16f);
                    for(int j=0;j<=steps;j++)
                    {
                        Vector3 p=Vector3.Lerp(start,end,(float)j/steps);
                        if((p-center).sqrMagnitude>441f)continue;
                        foreach(float height in new[]{.2f,.94f,1.75f})
                        {
                            var ray=new Ray(p+Vector3.up*height-right*.40f,right);
                            if(Array.Exists(colliders,c=>c.Raycast(ray,out _,.80f)))hits++;
                        }
                    }
                }
                if(hits >= best) continue;
                best = hits;
                candidate = portal.transform.position;
                candidateRotation = portal.transform.rotation;
            }
            portal.transform.SetPositionAndRotation(candidate,candidateRotation);
            foreach(var collider in colliders) UnityEngine.Object.DestroyImmediate(collider);
            Debug.Log($"Fitted {portal.name}: adjustment {(candidate-original):F2}; rotation {candidateRotation.eulerAngles:F1}; sample overlaps {best}");
        }
        static GameObject PlaceAsset(string folder, string id, Vector3 position, float height, float yaw, Vector2 footprint = default)
        {
            var prefab = ReadyAsset(folder,id);
            var node = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            node.transform.rotation = Quaternion.Euler(0,yaw,0);
            Bounds bounds = new Bounds();
            bool first = true;
            foreach (var renderer in node.GetComponentsInChildren<Renderer>())
            {
                if (first) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                first = false;
            }
            float uniform = height / bounds.size.y;
            Vector3 worldScale = footprint == Vector2.zero
                ? Vector3.one*uniform
                : new Vector3(footprint.x/bounds.size.x, uniform, footprint.y/bounds.size.z);
            Vector3 localScale = footprint == Vector2.zero
                ? worldScale
                : new Vector3(worldScale.z,worldScale.y,worldScale.x);
            node.transform.localScale = Vector3.Scale(node.transform.localScale, localScale);
            node.transform.position = position - Vector3.Scale(
                new Vector3(bounds.center.x, bounds.min.y, bounds.center.z), worldScale);
            foreach (var collider in node.GetComponentsInChildren<Collider>()) collider.enabled = false;
            return node;
        }

        static bool BothWays(Vector3[] path, string label, StringBuilder report)
        {
            bool forward = Walk(path, label + " forward", report);
            var reverse = (Vector3[])path.Clone();
            Array.Reverse(reverse);
            return Walk(reverse, label + " reverse", report) && forward;
        }

        static bool Walk(Vector3[] path, string label, StringBuilder report)
        {
            var probe = new GameObject("Temporary capsule");
            probe.transform.position = path[0] + Vector3.up*.93f;
            var controller = probe.AddComponent<CharacterController>();
            controller.height = 1.75f;
            controller.radius = .26f;
            controller.stepOffset = .26f;
            Physics.SyncTransforms();
            float distance = 0;
            float maxHorizontalError = 0;
            float maxVerticalError = 0;
            for (int i = 1; i < path.Length; i++)
            {
                Vector3 delta = Flat(path[i] - path[i-1]);
                int steps = Mathf.CeilToInt(delta.magnitude/.12f);
                Vector3 step = delta/steps + Vector3.down*.10f;
                for (int tick = 0; tick < steps; tick++)
                {
                    controller.Move(step);
                    Vector3 expected = Vector3.Lerp(path[i-1],path[i],(tick+1f)/steps) + Vector3.up*.89f;
                    Vector3 drift = probe.transform.position-expected;
                    maxHorizontalError = Mathf.Max(maxHorizontalError,Flat(drift).magnitude);
                    maxVerticalError = Mathf.Max(maxVerticalError,Mathf.Abs(drift.y));
                    if (maxHorizontalError <= .60f && maxVerticalError <= .63f) continue;
                    report.AppendLine($"{label}: FAIL within segment {i}, step {tick}, delta {drift:F2}");
                    UnityEngine.Object.DestroyImmediate(probe);
                    return false;
                }
                distance += Vector3.Distance(path[i], path[i-1]);
                if ((probe.transform.position-path[i]-Vector3.up*.89f).magnitude > .6f)
                {
                    report.AppendLine($"{label}: FAIL at P{i:00}, {probe.transform.position:F2}, goal {path[i]:F2}");
                    UnityEngine.Object.DestroyImmediate(probe);
                    return false;
                }
            }
            report.AppendLine($"{label}: PASS, {distance:F1} m; max drift horizontal {maxHorizontalError:F2}, vertical {maxVerticalError:F2} m");
            UnityEngine.Object.DestroyImmediate(probe);
            return true;
        }
    }
}









































