using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stone = Zaomeng.EditorTools.BuildNineHeavenTier9CodexStonework;
using Import = Zaomeng.EditorTools.BuildNineHeavenCodexStage2Import;
using Surfaces = Zaomeng.EditorTools.BuildNineHeavenCodexStage2Surfaces;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenCodexStage2Landmarks
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string Meshes = Import.Pack + "/SceneMeshes";
        static readonly Color Warm = new Color(1,.58f,.29f);
        static readonly Color Ice = new Color(.55f,.77f,1);
        static readonly Color Fire = new Color(1,.39f,.15f);

        [MenuItem("Zaomeng/Nine Heavens/Build Stage 2 Landmarks")]
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var assets = Import.Run();
            string[] requested = (Environment.GetEnvironmentVariable("NINE_HEAVENS_STAGE2_TIERS") ?? "").Split(',');
            var failed = new List<int>();
            foreach (int tier in new[] { 9,8,7,6,5,4,3,2 })
            {
                if (requested[0] != "" && !requested.Contains(tier.ToString())) continue;
                try { new Assembly(tier,assets).Build(); }
                catch (Exception ex) { failed.Add(tier); Debug.LogException(ex); }
            }
            if (failed.Count != 0) throw new InvalidOperationException("Stage 2 failed: " + string.Join(",",failed));
        }

        sealed class Assembly
        {
            readonly int tier;
            readonly string tierFolder, source, scenePath, output;
            readonly Stone.Layout layout;
            readonly Dictionary<string,GameObject> assets;
            readonly StringBuilder report = new StringBuilder();
            readonly Dictionary<string,(GameObject obj,Vector3 eye,Vector3 target)> close =
                new Dictionary<string,(GameObject,Vector3,Vector3)>();
            readonly List<(string label,Vector3[] route)> extra = new List<(string,Vector3[])>();
            readonly List<(string label,Vector3 position)> gates = new List<(string,Vector3)>();
            Camera camera;
            Transform group;
            Material trim;
            MeshCollider route;
            bool valid = true;
            int deckIndex;

            internal Assembly(int tier,Dictionary<string,GameObject> assets)
            {
                this.tier=tier;
                this.assets=assets;
                tierFolder=$"{Kit}/Tier{tier}/CodexStoneworkCandidate";
                source=$"{tierFolder}/Tier{tier}_CodexStoneworkCandidate.unity";
                scenePath=$"{tierFolder}/Tier{tier}_CodexLandmarksCandidate.unity";
                layout=JsonUtility.FromJson<Stone.Layout>(File.ReadAllText($"{Kit}/Tier{tier}/RouteLayout.json"));
                output=Path.GetFullPath(Path.Combine(Application.dataPath,
                    $"../../_experiments/colab/codex/tier_paving_railing/stage2_landmarks/Review/T{tier}"));
                Directory.CreateDirectory(output);
            }

            internal void Build()
            {
                var scene=EditorSceneManager.OpenScene(source);
                camera=UnityEngine.Object.FindObjectOfType<Camera>();
                if (!camera) camera=new GameObject("Stage 2 review camera").AddComponent<Camera>();
                camera.fieldOfView=56;
                camera.farClipPlane=1200;
                var originalCamera=camera.transform.position;
                var originalRotation=camera.transform.rotation;
                route=GameObject.Find("Trial Main").GetComponent<MeshCollider>();
                trim=AssetDatabase.LoadAssetAtPath<Material>($"{tierFolder}/T{tier}_Codex_Trim.mat");
                foreach (var view in KeyViews()) Shot("Before_"+view.id,view.position,view.target,view.fov);
                ReviewFixed("Before");
                group=new GameObject($"T{tier} Stage 2 landmarks and stonework").transform;
                ApplyColor();
                var threshold=MaterialCopy(trim,$"T{tier}_CarvedInterface");
                threshold.color=tier==3 ? new Color(.49f,.52f,.50f) : new Color(.61f,.62f,.64f);
                threshold.SetFloat("_BumpScale",1.10f);
                Surfaces.InterfaceStones(tier,Meshes,threshold);
                switch(tier)
                {
                    case 2: Bridge(); break;
                    case 4: Cliff(); break;
                    case 5: IceLights(); break;
                    case 6: Thunder(); break;
                    case 7: RootBridge(); break;
                    case 8: Tower(); break;
                    case 9: LotusLights(); break;
                }

                AddInheritedChecks();
                Physics.SyncTransforms();
                valid &= Stone.Walk("Main",layout.road,report);
                valid &= Stone.Walk("Branch",layout.branch,report);
                foreach (var check in extra) valid &= Stone.Walk(check.label,check.route,report);
                foreach (var gate in gates) GateTest(gate.label,gate.position);
                float z0=route.bounds.min.z, z1=route.bounds.max.z;
                Vector3 first=layout.road[0], last=layout.road.Last();
                valid &= Stone.Walk("Entry flush strip",new[] {first+Vector3.forward*5,first+Vector3.forward*11},report);
                valid &= Stone.Walk("Exit flush strip",new[] {last-Vector3.forward*11,last-Vector3.forward*5},report);
                report.AppendLine($"Interface strips width 0.700m at Z={z0+8:F2}/{z1-8:F2}; original walk MeshCollider retained.");
                report.AppendLine(valid?"ALL PASS":"FAILED");
                File.WriteAllText(Path.Combine(output,"通行验收.txt"),report.ToString());
                Debug.Log($"[Stage2 T{tier}]{Environment.NewLine}{report}");

                foreach(var view in KeyViews()) Shot("After_"+view.id,view.position,view.target,view.fov);
                ReviewFixed("After");
                foreach(var entry in close)
                    Shot(entry.Key, entry.Value.eye,entry.Value.target,58);
                Shot("Entrance_Threshold",first+new Vector3(-1.1f,1.68f,5.65f),first+new Vector3(0,0,8));
                Shot("Exit_Threshold",last+new Vector3(-1.1f,1.68f,-5.65f),last-new Vector3(0,0,8));
                camera.transform.SetPositionAndRotation(originalCamera,originalRotation);
                if(!valid) throw new InvalidOperationException($"T{tier} physical acceptance failed.");
                EditorSceneManager.SaveScene(scene,scenePath);
                AssetDatabase.SaveAssets();
            }

            IEnumerable<Stone.View> KeyViews() => layout.views.Where(v => v.id=="C" || v.id=="F" || v.id=="H");

            void ReviewFixed(string stage)
            {
                switch(tier)
                {
                    case 2:
                        Shot(stage+"_BridgeNear",new Vector3(-47.5f,7.8f,103.8f),new Vector3(-46,6.25f,112));
                        Shot(stage+"_BridgeFar",new Vector3(-44.4f,7.8f,144.3f),new Vector3(-46,6.25f,137));
                        Shot(stage+"_BridgeSide",new Vector3(-56,8.8f,106),new Vector3(-46,5.4f,119));
                        break;
                    case 4: Shot(stage+"_Cliff",new Vector3(14.2f,23.15f,279.0f),new Vector3(18.5f,23.8f,285.5f)); break;
                    case 5: Shot(stage+"_SnowRails",new Vector3(43.7f,10.68f,146.5f),new Vector3(43,9.65f,151.4f)); break;
                    case 6:
                        Shot(stage+"_Thunder",new Vector3(-16,16.75f,262),new Vector3(-16,18.5f,273));
                        Shot(stage+"_Bagua",new Vector3(-16.5f,18.5f,213),new Vector3(-22.5f,12,221));
                        break;
                    case 8: Shot(stage+"_Tower",new Vector3(36.5f,10.2f,222),new Vector3(48,10.8f,221)); break;
                    case 9: Shot(stage+"_Lotus",new Vector3(0,24,269.7f),new Vector3(0,24.8f,295)); break;
                }
            }

            void ApplyColor()
            {
                var walk=GameObject.Find("Trial Main").GetComponent<MeshRenderer>().sharedMaterials;
                if (tier==3)
                {
                    var grade=MaterialCopy(walk[0],"T3_JadePaving");
                    grade.color=new Color(.758f,.758f,.758f);
                    Swap(walk[0],grade);
                }

                if(tier==2 || tier==4 || tier==7)
                {
                    Grade(walk[0],"Paving");
                    Grade(trim,"Trim");
                }

                if(tier==5)
                {
                    string snow=$"{Kit}/Tier5/SnowRework_Candidate/Textures/T5_AG_PackedSnow";
                    var shader=Shader.Find("Zaomeng/NineHeaven/Snow Rail");
                    if(!shader || !shader.isSupported) throw new InvalidOperationException("Snow rail shader unavailable.");
                    var instances=UnityEngine.Object.FindObjectsOfType<MeshRenderer>()
                        .Where(r=>r.name.StartsWith("T5_StoneRail_",StringComparison.Ordinal)).ToArray();
                    if(instances.Length==0) throw new InvalidOperationException("Missing T5 balustrades.");
                    string matPath=$"{Import.Pack}/Materials/T5_SnowRail.mat";
                    var surface=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if(!surface)
                    {
                        surface=new Material(shader);
                        AssetDatabase.CreateAsset(surface,matPath);
                    }
                    surface.shader=shader;
                    var existing=instances[0].sharedMaterial;
                    foreach(string slot in new[] {"_MainTex","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
                        surface.SetTexture(slot,existing.GetTexture(slot));
                    surface.mainTextureScale=existing.mainTextureScale;
                    surface.SetTexture("_SnowTex",AssetDatabase.LoadAssetAtPath<Texture2D>(snow+"_albedo.png"));
                    surface.SetTexture("_SnowNormal",AssetDatabase.LoadAssetAtPath<Texture2D>(snow+"_normal.png"));
                    surface.SetColor("_SnowTint",new Color(.96f,1f,1f));
                    if(!surface.GetTexture("_SnowTex") || !surface.GetTexture("_SnowNormal"))
                        throw new InvalidOperationException("Missing snow rail maps.");
                    surface.enableInstancing=true;
                    EditorUtility.SetDirty(surface);
                    AssetDatabase.SaveAssetIfDirty(surface);
                    foreach(var renderer in instances) renderer.sharedMaterial=surface;
                }

                void Grade(Material old,string name)
                {
                    var grade=MaterialCopy(old,$"T{tier}_{name}_Concept");
                    string prefix=$"{Import.Pack}/Color/T{tier}_Codex_{name}";
                    grade.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+"_graded_albedo.png");
                    if(!grade.mainTexture) throw new InvalidOperationException(prefix);
                    if(tier==2 && name=="Paving")
                    {
                        string smooth=prefix+"_wet_metallic_smoothness.png";
                        var importer=(TextureImporter)AssetImporter.GetAtPath(smooth);
                        if(importer.sRGBTexture) { importer.sRGBTexture=false; importer.SaveAndReimport(); }
                        grade.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(smooth));
                        grade.SetFloat("_GlossMapScale",.65f);
                    }
                    Swap(old,grade);
                    if(name=="Trim") trim=grade;
                }
            }

            static void Swap(Material source,Material dest)
            {
                foreach(var renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
                {
                    var slots=renderer.sharedMaterials;
                    if (!slots.Contains(source)) continue;
                    renderer.sharedMaterials=slots.Select(m=>m==source?dest:m).ToArray();
                }
            }

            static Material MaterialCopy(Material src,string name,Shader shader=null)
            {
                string path=$"{Import.Pack}/Materials/{name}.mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material=new Material(src);
                    material.name=name;
                    if(shader) material.shader=shader;
                    AssetDatabase.CreateAsset(material,path);
                }
                else
                {
                    material.shader=shader?shader:src.shader;
                    material.CopyPropertiesFromMaterial(src);
                }
                EditorUtility.SetDirty(material);
                return material;
            }

            void Bridge()
            {
                var bridge=GameObject.Find("T2_StoneBridge");
                var bounds=Import.BoundsOf(bridge);
                report.AppendLine($"Existing bridge: {bounds.min:F2} to {bounds.max:F2}");
                float x=-46, y=6;
                foreach (var end in new[] {(bounds.min.z,-1f),(bounds.max.z,1f)})
                {
                    float z=end.Item1;
                    float direction=end.Item2;
                    Deck("Seated bridge abutment",new Vector3(x,y-.011f,z+direction*.50f),new Vector2(6.9f,2.45f),2.1f,trim);
                    foreach(float side in new[] {-1f,1f})
                    {
                        Deck("Masonry cheek running into bridge shoulder",new Vector3(x+side*3.05f,y+.72f,z+direction*.24f),
                            new Vector2(.38f,1.1f),.84f,trim);
                        Deck("Abutment terminal post",new Vector3(x+side*3.05f,y+.95f,z+direction*.78f),
                            new Vector2(.50f,.49f),1.08f,trim);
                    }
                    extra.Add(("Bridge abutment "+z.ToString("F1"),new[] {
                        new Vector3(x,y,z-4),new Vector3(x,y,z+4) }));
                }
            }

            void Cliff()
            {
                Gate("T4_CDX_CliffGate",new Vector3(16,21,286),1.3f);
                Remove("Beacon foundation reserve","Brazier bay reserve","T4_LavaBeacon");
                var p=new Vector3(26.2f,20.85f,277.5f);
                RecessRock(new Vector3(26.1f,20.55f,p.z),new Vector2(13.2f,9.2f));
                var plinth=Place("T4_CDX_BeaconPlinth",p,-90);
                Cut(new Rect(17.9f,274.5f,3.5f,6f),"BeaconApproach");
                Deck("Beacon foundation",p+new Vector3(1.0f,-.008f,0),new Vector2(10.6f,7.9f),2.75f,trim);
                Deck("Beacon stair approach",new Vector3(19.85f,20.999f,p.z),new Vector2(4.9f,5.6f),1.15f,trim);
                var brazier=GameObject.Find("T4_DragonBrazier");
                if(!brazier) throw new InvalidOperationException("Missing T4 brazier.");
                Vector3 target=p+new Vector3(3.6f,1.9f,0);
                SeatExisting(brazier,target,3.28f);
                Glow(plinth,target+Vector3.up*1.25f,Fire,1.35f,5.2f);
                report.AppendLine($"Brazier seat {target:F3}m on 3.28m square.");
                extra.Add(("Beacon real steps",new[]{new Vector3(18.15f,21,p.z),new Vector3(21.83f,21,p.z),
                    new Vector3(24.3f,p.y+.9f,p.z),new Vector3(27.66f,p.y+1.65f,p.z)}));
                Vector3 focus=target+Vector3.up*.69f;
                Close("T4_CDX_BeaconPlinth",plinth,focus+new Vector3(-2.05f,1.05f,-1.01f),focus);
                Shot("Beacon_Stair_Overview",new Vector3(19.5f,23.45f,p.z-3f),target+Vector3.up*.85f,60);
            }

            void IceLights()
            {
                foreach(float side in new[] {-1f,1f})
                {
                    Vector3 anchor=new Vector3(43+side*3.72f,9,151);
                    Lamp("T5_CDX_IceLantern",anchor,Ice,.57f,3.8f,2.10f,.66f);
                }
            }

            void Thunder()
            {
                Remove("T6_ThunderGate");
                Gate("T6_CDX_ThunderGate",new Vector3(-16,15,273),.8f);
                foreach(float side in new[] {-1f,1f})
                    Lamp("T6_CDX_ThunderLantern",new Vector3(-16+side*3.68f,15,267),Warm,.58f,4.1f,2.25f,.72f);

                // P06 is a changing-grade bend. Its west shoulder receives a level square,
                // leaving the climbing main route and its original collider intact.
                var north=new Vector3(-23.62f,12,221);
                var array=Place("T6_CDX_BaguaArray",north,180);
                OrientBagua(array);
                foreach(var renderer in array.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>{
                        if(!m.name.Contains("Stone",StringComparison.OrdinalIgnoreCase)) return m;
                        var grade=MaterialCopy(m,"T6_Bagua_"+m.name);
                        grade.color=new Color(.62f,.67f,.70f);
                        return grade;
                    }).ToArray();
                }
                Cut(new Rect(-22.4f,217.8f,5.2f,6.45f),"BaguaApproach");
                Deck("Bagua registered socket",north+new Vector3(0,-.012f,0),new Vector2(11.2f,11.2f),2.75f,trim);
                Deck("Flush plaza connector",new Vector3(-18.2f,11.994f,221),new Vector2(2.75f,5.3f),1.20f,trim);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var stake=Place("T6_CDX_ThunderStake",north+new Vector3(0,-.006f,sign*5.03f),0);
                    if(sign>0) Close("T6_CDX_ThunderStake",stake,stake.transform.position+new Vector3(2.3f,1.68f,-.5f),
                        stake.transform.position+Vector3.up*1.55f);
                }
                Close("T6_CDX_BaguaArray",array,north+new Vector3(3.8f,2.65f,-2.0f),north+new Vector3(1.65f,0,-.6f));
                extra.Add(("Bagua flush diagonal",new[]{ new Vector3(-16.25f,12,221),new Vector3(-19.2f,12,221),north,
                    north+new Vector3(-3.35f,0,1.75f)}));
                extra.Add(("Bagua flush north-south",new[]{north+new Vector3(1.6f,0,-4.15f),
                    north+new Vector3(1.6f,0,4.15f)}));
                report.AppendLine($"Bagua at {north:F3}, north +Z, deck nominal top offset 0.012m below array.");
            }

            void AddInheritedChecks()
            {
                if(tier==3 || tier==9)
                {
                    Vector3 p=tier==3?new Vector3(17,2,77):new Vector3(0,22,295);
                    float margin=tier==3?2.25f:1.65f;
                    float length=tier==3?10f:14f;
                    foreach(float x in new[] {-margin,0,margin})
                        extra.Add(("Preserved portal lane "+x.ToString("F2"),new[]{
                            p+new Vector3(x,0,-length),p+new Vector3(x,0,length)}));
                }
                if(tier==5)
                    extra.Add(("Preserved snow pavilion porch",new[]{
                        layout.branch[1]+Vector3.left,layout.branch[1]+Vector3.right*5.1f}));
                if(tier==8)
                    foreach(float x in new[] {-1.8f,1.8f})
                        extra.Add(("Preserved corridor side "+x.ToString("F2"),new[]{
                            layout.road[2]+new Vector3(x,0,7),layout.road[3]+new Vector3(x,0,-8)}));
            }

            void OrientBagua(GameObject array)
            {
                string[] trigrams={"010","001","100","011","101","000","110","111"};
                var pieces=array.GetComponentsInChildren<MeshCollider>();
                var original=array.transform.localScale;
                int best=0;
                foreach(var option in new[] {(180f,1f),(180f,-1f),(0f,1f),(0f,-1f)})
                {
                    array.transform.rotation=Quaternion.Euler(0,option.Item1,0);
                    array.transform.localScale=new Vector3(original.x*option.Item2,original.y,original.z);
                    Physics.SyncTransforms();
                    int passed=0;
                    for(int direction=0;direction<8;direction++)
                    {
                        float a=direction*Mathf.PI*.25f;
                        Vector3 outward=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                        Vector3 across=new Vector3(outward.z,0,-outward.x);
                        for(int band=0;band<3;band++)
                            foreach(float offset in new[] {-.39f,0f,.39f})
                            {
                                Vector3 origin=array.transform.position+outward*(2.68f+band*.37f)
                                    +across*offset+Vector3.up*.36f;
                                bool bronze=IsBaguaInlay(new Ray(origin,Vector3.down),pieces);
                                if(bronze==(offset!=0 || trigrams[direction][band]=='1')) passed++;
                            }
                    }
                    best=Mathf.Max(best,passed);
                    if(passed!=72) continue;
                    report.AppendLine($"Bagua orientation +Z confirmed by Unity inlay rays 72/72; yaw={option.Item1:F0}; X sign={option.Item2:F0}.");
                    return;
                }
                throw new InvalidOperationException("Bagua orientation rays passed at most "+best+"/72.");
            }

            static bool IsBaguaInlay(Ray ray,MeshCollider[] pieces)
            {
                MeshCollider closest=null;
                RaycastHit hit=default;
                foreach(var piece in pieces)
                {
                    if(!piece.Raycast(ray,out RaycastHit sample,.55f) || (closest && hit.distance<sample.distance)) continue;
                    closest=piece;
                    hit=sample;
                }
                if(!closest || hit.triangleIndex<0) return false;
                var slots=closest.GetComponent<MeshRenderer>().sharedMaterials;
                int i=hit.triangleIndex;
                for(int sub=0;sub<closest.sharedMesh.subMeshCount;sub++)
                {
                    int n=(int)closest.sharedMesh.GetIndexCount(sub)/3;
                    if(i<n) return slots[sub].name=="CDX_Inlay";
                    i-=n;
                }
                return false;
            }

            void RootBridge()
            {
                // Place on the outboard side of the ending bridge shoulder, away from the P04 turn.
                Vector3 anchor=new Vector3(29.7f,8f,145.8f);
                Lamp("T7_CDX_BridgeStoneLantern",anchor,Warm,.67f,4.2f,1.85f,.72f);
            }

            void Tower()
            {
                Vector3 p=new Vector3(49.2f,8.15f,221.7f);
                var tower=Place("T8_CDX_MidTower",p,-90);
                var opening=new Rect(39.75f,219.85f,4.0f,3.75f);
                var ends=new[] {TowerRailEnd(opening.yMin),TowerRailEnd(opening.yMax)};
                Cut(opening,"TowerApproach");
                Deck("Tower apron",new Vector3(41.17f,8.145f,p.z),new Vector2(3.64f,3.05f),1.25f,trim);
                Deck("Tower founded platform",new Vector3(49.1f,8.147f,p.z),new Vector2(8.0f,10.35f),3.55f,trim);
                var stone=AssetDatabase.LoadAssetAtPath<Material>($"{Kit}/Tier8/CorridorRework_Candidate/M_T8_AG_StonePlinth.mat");
                var red=AssetDatabase.LoadAssetAtPath<Material>($"{Kit}/Tier8/CorridorRework_Candidate/M_T8_AG_RedWood.mat");
                foreach(var end in ends)
                {
                    Vector3 foot=end+Vector3.down*.77f;
                    Deck("Tower junction stone foot",foot+Vector3.up*.13f,new Vector2(.49f,.49f),.26f,stone);
                    Deck("Sealed timber end grain",end+Vector3.up*.05f,new Vector2(.45f,.44f),.75f,red);
                    Deck("Vermilion terminal cap",end+Vector3.up*.13f,new Vector2(.51f,.50f),.09f,red);
                }
                extra.Add(("T8 colonnade to tower steps",new[]{
                    new Vector3(38.45f,8.2f,p.z),new Vector3(46.6f,10.15f,p.z),
                    new Vector3(49.5f,10.15f,p.z)}));
                SurveyTreads("Tower apron and treads",new Vector3(38.6f,8.1f,p.z),new Vector3(48f,10.15f,p.z));
                Close("T8_CDX_MidTower",tower,p+new Vector3(-7.75f,1.8f,-1.3f),p+new Vector3(-5.5f,1.7f,0));
            }

            static Vector3 TowerRailEnd(float z)
            {
                var section=new List<Vector3>();
                foreach(var filter in UnityEngine.Object.FindObjectsOfType<MeshFilter>()
                    .Where(m=>m.name.StartsWith("T8_RedwoodRail_",StringComparison.Ordinal)))
                {
                    var mesh=filter.sharedMesh;
                    var pos=mesh.vertices;
                    var tris=mesh.triangles;
                    for(int i=0;i<tris.Length;i+=3)
                        for(int j=0;j<3;j++)
                        {
                            Vector3 a=pos[tris[i+j]], b=pos[tris[i+(j+1)%3]];
                            if((a.z<z)==(b.z<z) || Mathf.Abs(a.z-b.z)<1e-6f) continue;
                            var sample=Vector3.Lerp(a,b,Mathf.InverseLerp(a.z,b.z,z));
                            if(sample.x>39.70f && sample.x<43f && sample.y>8 && sample.y<9.8f) section.Add(sample);
                        }
                }
                if(section.Count==0) throw new InvalidOperationException($"Missing T8 rail section at Z={z:F2}");
                return new Vector3(section.Average(p=>p.x),section.Max(p=>p.y),z);
            }

            void LotusLights()
            {
                foreach(float z in new[] {275.8f,284.8f})
                    foreach(float side in new[] {-1f,1f})
                        Lamp("T9_CDX_LotusLamp",new Vector3(side*3.70f,22,z),Warm,.55f,3.85f,1.82f,.83f,false);
                foreach(float side in new[] {-1f,1f})
                {
                    float inner=side<0?-6.3f:3.12f;
                    Cut(new Rect(inner,267.65f,3.18f,4.7f),side<0?"LotusReserveWest":"LotusReserveEast");
                    Deck("Reserved sculpture apron",new Vector3(side*4.70f,21.994f,270),new Vector2(3.65f,4.70f),2.2f,trim);
                    Deck("Reserve outer stone coping",new Vector3(side*6.37f,22.60f,270),new Vector2(.30f,4.68f),.70f,trim);
                    foreach(float end in new[] {-1f,1f})
                        Deck("Reserve flank return",new Vector3(side*5.1f,22.60f,270+end*2.23f),new Vector2(2.78f,.26f),.70f,trim);
                    extra.Add(("Future apron "+side,new[]{new Vector3(side*2.5f,22,270),new Vector3(side*4.8f,22,270)}));
                }
                foreach(float x in new[] {-2.78f,0,2.78f})
                    extra.Add(("Lotus forecourt lane "+x.ToString("F2"),new[]{
                        new Vector3(x,22,271f),new Vector3(x,22,288.5f)}));
                float left=close["T9_CDX_LotusLamp"].obj.transform.position.x;
                Physics.SyncTransforms();
                float gap=20;
                foreach(float z in new[] {275.5f,275.8f,276.1f,284.5f,284.8f,285.1f})
                    foreach(float y in new[] {.20f,.55f,1.0f,1.45f,1.75f})
                    {
                        var center=new Vector3(0,22+y,z);
                        gap=Mathf.Min(gap,Distance(center,Vector3.left)+Distance(center,Vector3.right));
                    }
                valid &= gap>=5.6f && gap<20;
                report.AppendLine($"Lotus pairs at X ±{Mathf.Abs(left):F2}; physical clearance {gap:F3}m. Huabiao pads at Z270 reserved.");
            }

            void Gate(string id,Vector3 pos,float embed)
            {
                var gate=Place(id,pos,180);
                Cut(new Rect(pos.x-3.4f,pos.z-3.1f,6.8f,6.2f),id);
                Deck("Buried gate foundation",pos+Vector3.down*.009f,new Vector2(12.7f,6.1f),embed+.65f,trim);
                foreach(float side in new[] {-1f,1f})
                    Deck("Portal outer coping",pos+new Vector3(side*6.16f,.49f,0),new Vector2(.38f,5.8f),.56f,trim);
                gates.Add((id,pos));
                Close(id,gate,pos+new Vector3(-2.35f,1.72f,-5.2f),pos+new Vector3(-3.85f,2.7f,-3.0f));
                Glow(gate,pos+new Vector3(-3.56f,2.8f,-1.25f),tier==4?Fire:Warm,.78f,4.6f);
                Glow(gate,pos+new Vector3(3.56f,2.8f,-1.25f),tier==4?Fire:Warm,.78f,4.6f);
            }

            void GateTest(string label,Vector3 p)
            {
                float width=100,height=100;
                foreach(float z in new[] {-1.6f,0,1.6f})
                {
                    foreach(float y in new[] {.16f,1.2f,3.6f,4.18f})
                    {
                        Vector3 origin=p+new Vector3(0,y,z);
                        width=Mathf.Min(width,2*Mathf.Min(Distance(origin,Vector3.left),Distance(origin,Vector3.right)));
                    }
                    foreach(float x in new[] {-2.87f,0,2.87f})
                        height=Mathf.Min(height,Distance(p+new Vector3(x,.045f,z),Vector3.up)+.045f);
                }
                report.AppendLine($"{label} physically probed width {width:F3}m and height {height:F3}m.");
                valid &= width>=5.79f && height>=4.19f && height<15f && width<20f;
                foreach(float x in new[] {-2.22f,0,2.22f})
                    valid &= Stone.Walk(label+" lane "+x.ToString("F2"),new[]{
                        p+new Vector3(x,0,-6.2f),p+new Vector3(x,0,6.2f)},report);
            }

            void SurveyTreads(string label,Vector3 a,Vector3 b)
            {
                Physics.SyncTransforms();
                int count=Mathf.CeilToInt(Vector3.ProjectOnPlane(b-a,Vector3.up).magnitude/.18f);
                var heights=new List<float>();
                for(int i=0;i<=count;i++)
                {
                    Vector3 p=Vector3.Lerp(a,b,(float)i/count);
                    if(Physics.Raycast(new Vector3(p.x,Mathf.Max(a.y,b.y)+.9f,p.z),
                        Vector3.down,out RaycastHit hit,3.35f,~0,QueryTriggerInteraction.Ignore))
                        heights.Add(hit.point.y);
                }
                float jump=0;
                for(int i=1;i<heights.Count;i++) jump=Mathf.Max(jump,Mathf.Abs(heights[i]-heights[i-1]));
                bool pass=heights.Count==count+1 && jump<=.26f;
                valid &= pass;
                report.AppendLine($"{(pass?"PASS":"FAIL")} {label} floor survey {heights.Count}/{count+1}; max sampled riser {jump:F3}m");
            }

            static float Distance(Vector3 p,Vector3 axis) =>
                Physics.Raycast(p,axis,out RaycastHit hit,14f,~0,QueryTriggerInteraction.Ignore) ? hit.distance : 14f;

            void Lamp(string id,Vector3 p,Color color,float strength,float radius,float elevation,float pad,bool needsPad=true)
            {
                var light=Place(id,p,180);
                if(needsPad) Deck(id+" socket",p+Vector3.down*.006f,new Vector2(pad*2,pad*2),1.35f,trim);
                Glow(light,p+Vector3.up*elevation,color,strength,radius);
                if(!close.ContainsKey(id))
                {
                    float side=tier==7?-1f:(p.x < layout.road.Last().x ? 1f : -1f);
                    Close(id,light,p+new Vector3(side*2.12f,1.68f,-1.36f),p+Vector3.up*(elevation-.19f));
                }
            }

            void SeatExisting(GameObject obj,Vector3 target,float limit)
            {
                Bounds b=Import.BoundsOf(obj);
                float largest=Mathf.Max(b.size.x,b.size.z);
                if(largest>limit-.12f) obj.transform.localScale*=(limit-.12f)/largest;
                b=Import.BoundsOf(obj);
                obj.transform.position+=target-new Vector3(b.center.x,b.min.y,b.center.z);
                foreach(var filter in obj.GetComponentsInChildren<MeshFilter>())
                {
                    foreach(var old in filter.GetComponents<Collider>()) old.enabled=false;
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh=filter.sharedMesh;
                }
            }

            GameObject Place(string id,Vector3 position,float yaw)
            {
                var obj=(GameObject)PrefabUtility.InstantiatePrefab(assets[id]);
                obj.name=id;
                obj.transform.SetParent(group,false);
                obj.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
                Bounds b=Import.BoundsOf(obj);
                report.AppendLine($"{id} at {position:F3}, yaw {yaw:F0}, bounds Y [{b.min.y:F3},{b.max.y:F3}]");
                return obj;
            }

            void Deck(string name,Vector3 top,Vector2 size,float depth,Material material)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name=name;
                go.transform.SetParent(group,false);
                go.transform.position=top-Vector3.up*depth*.5f;
                go.transform.localScale=new Vector3(size.x,depth,size.y);
                UnityEngine.Object.DestroyImmediate(go.GetComponent<BoxCollider>());
                var filter=go.GetComponent<MeshFilter>();
                var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
                var normals=mesh.normals;
                var coordinates=mesh.vertices;
                var uv=new Vector2[coordinates.Length];
                var meters=new Vector3(size.x,depth,size.y);
                for(int i=0;i<uv.Length;i++)
                {
                    Vector3 v=Vector3.Scale(coordinates[i]+Vector3.one*.5f,meters);
                    Vector3 n=normals[i];
                    uv[i]=Mathf.Abs(n.x)>.9f?new Vector2(v.z,v.y):
                        Mathf.Abs(n.y)>.9f?new Vector2(v.x,v.z):new Vector2(v.x,v.y);
                }
                mesh.uv=uv;
                mesh.RecalculateTangents();
                mesh.name=$"T{tier}_Stage2_Masonry_{deckIndex++:00}";
                filter.sharedMesh=Stone.SaveMesh(mesh,Meshes+"/"+mesh.name+".asset");
                go.AddComponent<MeshCollider>().sharedMesh=filter.sharedMesh;
                go.GetComponent<MeshRenderer>().sharedMaterial=material;
            }

            void RecessRock(Vector3 center,Vector2 size)
            {
                var influence=new Bounds(center+Vector3.up*3,new Vector3(size.x+6,10,size.y+6));
                int index=0;
                foreach(var obj in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
                    .Where(o=>o.name=="Context rock proxy"))
                    foreach(var filter in obj.GetComponentsInChildren<MeshFilter>())
                    {
                        if(!filter.TryGetComponent<Renderer>(out var render) || !render.bounds.Intersects(influence)
                            || render.bounds.max.y<center.y) continue;
                        Mesh copy=UnityEngine.Object.Instantiate(filter.sharedMesh);
                        Vector3[] vertices=copy.vertices;
                        bool changed=false;
                        for(int i=0;i<vertices.Length;i++)
                        {
                            Vector3 world=filter.transform.TransformPoint(vertices[i]);
                            float x=Mathf.Abs(world.x-center.x)-size.x*.5f;
                            float z=Mathf.Abs(world.z-center.z)-size.y*.5f;
                            float w=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Max(x,z)/3f));
                            if(w<.001f || world.y<=center.y)continue;
                            world.y=Mathf.Lerp(world.y,center.y,w);
                            vertices[i]=filter.transform.InverseTransformPoint(world);
                            changed=true;
                        }
                        if(!changed){UnityEngine.Object.DestroyImmediate(copy);continue;}
                        copy.vertices=vertices;
                        copy.RecalculateBounds();
                        copy.RecalculateNormals();
                        copy.RecalculateTangents();
                        copy.name=$"T{tier}_BeaconApronRock_{index++:00}";
                        filter.sharedMesh=Stone.SaveMesh(copy,Meshes+"/"+copy.name+".asset");
                    }
                report.AppendLine($"Beacon stair and brazier rock recess adjusted {index} candidate-only meshes.");
            }

            void Cut(Rect rect,string label) => Surfaces.CutRails(tier,Meshes,rect,label);
            void Close(string id,GameObject obj,Vector3 eye,Vector3 target) => close[id]=(obj,eye,target);

            void Glow(GameObject owner,Vector3 pos,Color color,float intensity,float range)
            {
                var go=new GameObject("Local point light");
                go.transform.SetParent(owner.transform);
                go.transform.position=pos;
                var light=go.AddComponent<Light>();
                light.type=LightType.Point;
                light.color=color;
                light.intensity=intensity;
                light.range=range;
                light.shadows=LightShadows.None;
            }

            static void Remove(params string[] names)
            {
                foreach(var name in names)
                    foreach(var obj in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
                        .Where(go=>go.name==name).ToArray()) UnityEngine.Object.DestroyImmediate(obj);
            }

            void Shot(string name,Vector3 pos,Vector3 target,float fov=55)
            {
                camera.fieldOfView=fov;
                BuildNineHeavenTier1Review.Capture(camera,output,name,pos,target);
            }
        }
    }
}

