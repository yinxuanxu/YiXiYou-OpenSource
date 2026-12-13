using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier1FullScale
    {
        const string Folder = "Assets/_Game/Models/Realms/NineHeavenKit/Tier1";

        [MenuItem("Zaomeng/NineHeaven/Build Tier 1 Full Scale Whitebox")]
        public static void Run() => Build(false);

        [MenuItem("Zaomeng/NineHeaven/Build Tier 1 Opening Art Trial")]
        public static void RunDressed() => Build(true);

        static void Build(bool dressed)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var road = new[] {
                V(0,0,0), V(0,0,12), V(0,.4f,24), V(-15,8,51),
                V(-22,12,68), V(-22,12,80), V(0,20,108), V(0,20,118),
                V(29,22,145), V(50,26,173), V(24,29,204), V(30,29,217),
                V(56,30,245), V(56,30,268), V(34,32,296), V(49,33,322),
                V(72,35,345), V(59,36,375), V(73,38,404), V(73,38,420)
            };
            Vector3[] pavilion = {
                road[4], V(-29,12,72), V(-37,12,74), V(-33,12,80), road[5]
            };
            Vector3[] pine = {
                road[12], V(66,30,247), V(76,30,254), V(70,30,266), road[13]
            };
            var main = MaterialAsset("Whitebox Main", new Color(.71f,.57f,.36f));
            var branch = MaterialAsset("Whitebox Branch", new Color(.33f,.60f,.52f));
            var cliff = MaterialAsset("Whitebox Cliff", new Color(.36f,.43f,.51f));
            var marker = MaterialAsset("Whitebox Landmark", new Color(.59f,.27f,.19f));
            Strip("01 Opening to fork", Slice(road,0,5),5.6f,main,!dressed);
            if(!dressed)Strip("01 Fork to first gate", Slice(road,5,7),5.6f,main);
            Box("Opening junction",road[5]-Vector3.up*.25f,new Vector3(5.6f,.5f,5.6f),main,true,!dressed);
            if(dressed)
            {
                var cloudCliff=Slice(road,7,11);
                Vector3 apron=Vector3.Lerp(cloudCliff[0],cloudCliff[1],.032f);
                Strip("02 Gate apron collision",new[]{cloudCliff[0],apron},4.2f,main,false);
                cloudCliff[0]=apron;
                Strip("02 Cloud cliff path",cloudCliff,4.2f,main,false);
            }
            else Strip("02 Cloud cliff path", Slice(road,7,11),4.2f,main);
            Strip("03 Pine terrace and overlook", Slice(road,11,15),4.2f,main,!dressed);
            Strip("04 Stone forest approach", Slice(road,15,19),4.2f,main,!dressed);
            Strip("Pavilion branch", pavilion,2.8f,branch,!dressed);
            Strip("Cloud pine loop", pine,3.0f,branch,!dressed);
            foreach (int i in new[] { 7,11,15 })
                Box("Section junction", road[i]-Vector3.up*.25f,new Vector3(6,.5f,6),main,true,!dressed);
            Box("Pavilion platform",pavilion[2]-Vector3.up*.25f,new Vector3(7,.5f,7),branch,true,!dressed);
            Box("Pine terrace",pine[2]-Vector3.up*.25f,new Vector3(9,.5f,8),branch,true,!dressed);
            if(!dressed)Portal("Return cave mouth",road[1],5.6f,4f,cliff);
            if(!dressed)Portal("First Heaven gate",road[7],5.6f,5f,marker);
            if(!dressed)Portal("Tier 2 interface",road[19],4.2f,4.2f,marker);
            if(!dressed)
                for (int i=1;i<road.Length-1;i++)
                {
                    var right=Vector3.Cross(Vector3.up,road[i+1]-road[i]).normalized;
                    Box("Cliff mass "+i,road[i]+right*(8+i%3)-Vector3.up*3,
                        new Vector3(6+i%3,15+i%4*3,10+i%5),cliff,false);
                }
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.68f,.73f,.79f);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=.0042f;
            RenderSettings.fogColor=new Color(.72f,.79f,.84f);
            var sun=new GameObject("Whitebox Sun").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.intensity=1.15f;
            sun.transform.rotation=Quaternion.Euler(42,-33,0);
            string caveClearance=null;
            if(dressed)
            {
                caveClearance=DressOpening(road,pavilion,pine);
                RenderSettings.skybox=AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/_Game/Models/Realms/NineHeavenKit/Tier2/Tier2Sky.mat");
                RenderSettings.sun=sun;
            }
            var camera=new GameObject("Route review camera").AddComponent<Camera>();
            camera.clearFlags=dressed&&RenderSettings.skybox?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
            camera.backgroundColor=RenderSettings.fogColor;
            camera.farClipPlane=780;
            var output=Path.GetFullPath("../output/九重天写实概念/搭景参考包/第一重/"+(dressed?"成品试摆":"全尺白盒"));
            Directory.CreateDirectory(output);
            var views=new[] {
                (road[0]+V(0,1.65f,3),road[2]), (road[2]+Vector3.up*1.65f,road[4]),
                (road[4]+Vector3.up*1.65f,pavilion[2]), (road[7]+Vector3.up*1.65f,road[4]),
                (road[7]+Vector3.up*1.65f,road[9]), (road[12]+Vector3.up*1.65f,pine[2]),
                (road[15]+Vector3.up*1.65f,road[12]), (road[18]+Vector3.up*1.65f,road[19]+Vector3.up*2),
                (V(148,270,238),V(8,0,200))
            };
            if(dressed)
            {
                var dir78=Vector3.ProjectOnPlane(road[8]-road[7],Vector3.up).normalized;
                views[0]=(V(.2f,1.65f,3),V(0,1.5f,16));
                views[1]=(V(-1.7f,2.07f,22),road[3]+Vector3.up*2);
                views[2]=(road[4]+V(.1f,1.65f,-1),pavilion[2]+Vector3.up*1.8f);
                views[3]=(road[7]+V(1.15f,2.0f,.7f),road[5]+V(-4.8f,1.0f,-3f));
                views[4]=(road[7]+dir78*5.2f+V(-.5f,2.05f,0),road[8]+V(3f,2.6f,6f));
                views[5]=(road[12]+V(-1.2f,2.25f,-3.2f),V(66.2f,32.5f,256.8f));
                views[6]=(road[15]+V(-1.6f,2.05f,2.4f),V(18f,24f,165f));
                views[7]=(road[18]+V(0,2.1f,-3.5f),V(73f,40.2f,455f));
            }
            for(int i=0;i<views.Length-1;i++)
                BuildNineHeavenTier1Review.Capture(camera,output,((char)('A'+i)).ToString(),views[i].Item1,views[i].Item2);
            RenderSettings.fog=false;
            BuildNineHeavenTier1Review.Capture(camera,output,"09_全景",views[8].Item1,views[8].Item2);
            RenderSettings.fog=true;
            if(dressed)
            {
                BuildNineHeavenTier1Review.Capture(camera,output,"D_上阶望门",road[6]+V(.5f,1.7f,-3.6f),road[7]+V(0,2.4f,0));
                string guards=Path.Combine(output,"围栏巡检");
                Directory.CreateDirectory(guards);
                var checks=new[]{
                    ("01_台地俯视",V(0,39,113),V(0,19,114)),
                    ("02_谷侧接头",V(-10,25,103),V(-2,19,110)),
                    ("03_门后回看",V(1.2f,22.0f,122),V(0,19,110)),
                    ("04_折返岔口俯视",V(-26,34,74),V(-26,11,75)),
                    ("05_望云亭外侧",V(-44,18.5f,74),V(-25,12,74)),
                    ("06_洞口前庭俯视",V(0,17,17),V(0,0,18)),
                    ("07_云崖栈道俯视",V(28,88,162),V(28,24,166)),
                    ("08_云松台俯视",V(65,68,255),V(65,30,256)),
                    ("09_回望台俯视",V(47,62,320),V(47,33,322)),
                    ("10_石林前庭俯视",V(72,76,412),V(72,38,418))
                };
                foreach(var check in checks)
                    BuildNineHeavenTier1Review.Capture(camera,guards,check.Item1,check.Item2,check.Item3);
            }
            camera.transform.position=views[0].Item1;
            camera.transform.LookAt(views[0].Item2);
            Physics.SyncTransforms();
            var report=new StringBuilder();
            if(caveClearance!=null)report.AppendLine(caveClearance);
            report.AppendLine($"Main route {Length(road):F1} m, elevation {road[19].y-road[0].y:F1} m");
            foreach(int i in new[]{7,11,15,19})
                report.AppendLine($"Section endpoint {i}: {Length(Slice(road,0,i)):F1} m, elevation {road[i].y:F1} m");
            bool mainPass=CheckBothWays("Main",road,report);
            bool pavilionPass=CheckBothWays("Pavilion",pavilion,report);
            bool pinePass=CheckBothWays("Pine loop",pine,report);
            File.WriteAllText(Path.Combine(output,"通行验收.txt"),report.ToString());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene,Folder+(dressed?"/Tier1_OpeningArtTrial.unity":"/Tier1_FullScaleWhitebox.unity"));
            if(!mainPass||!pavilionPass||!pinePass)
                throw new InvalidOperationException(report.ToString());
        }

        static string DressOpening(Vector3[] road,Vector3[] pavilion,Vector3[] pineLoop)
        {
            var slab=Prefab("T1_12_LandingSlab");
            var tread=Prefab("T1_11_StoneTread");
            var rail=Prefab("T1_10_LotusRail");
            var rock=Prefab("T1_06_RockShoulder");
            var pine=Prefab("T1_07_AncientPine");
            var lamp=Prefab("T1_08_StoneLantern");
            var cave=Place(Prefab("T1_05_CaveShell"),V(0,-1.15f,6),V(13.6f,10.9f,10),0);
            string caveClearance=MeasureCave(cave);
            var surface=CaveSurface();
            Material seamSurface=null;
            foreach(var renderer in cave.GetComponentsInChildren<MeshRenderer>())
            {
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    materials[i]=LayerCaveMaterial(materials[i],surface);
                    if(!seamSurface)seamSurface=materials[i];
                }
                renderer.sharedMaterials=materials;
            }
            foreach(int side in new[]{-1,1})
            {
                for(int k=0;k<15;k++)
                {
                    if((k+side)%6==3)continue;
                    float z=3.35f+k*.69f+Mathf.Sin(k*2.13f+side)*.23f+(side>0?.24f:0);
                    float x=side*((side<0?2.39f:2.76f)+Mathf.Sin(k*1.9f+side)*.12f);
                    var rubble=Place(rock,V(x,-.10f,z),
                        V(.30f+k%4*.11f,.15f+(k*3)%5*.055f,.36f+(k*7)%5*.16f),k*83+side*22);
                    ApplyRockSurface(rubble,seamSurface?seamSurface:surface);
                }
                for(int k=0;k<4;k++)
                {
                    var shoulder=Place(rock,V(side*(3.12f+k*.38f),-1.52f,8.8f+k*1.51f),
                        V(1.55f,1.83f-k*.16f,1.9f),side*25+k*63);
                    ApplyRockSurface(shoulder,seamSurface?seamSurface:surface);
                }
            }
            Place(Prefab("T1_04_Pavilion"),pavilion[2],V(5.5f,0,0),-55);
            Place(lamp,pavilion[2]+V(3.0f,0,-1.5f),V(0,1.65f,0),20);
            var lion=AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Game/Models/Realms/NineHeavenKit/StoneLion/StoneLion_NineHeaven.prefab");
            if(lion)
            {
                const float lionZ=16.6f;
                float level=Mathf.Lerp(road[1].y,road[2].y,(lionZ-road[1].z)/(road[2].z-road[1].z));
                foreach(int side in new[]{-1,1})
                {
                    float x=side*3.35f;
                    Place(rock,V(x,level-3.5f,lionZ),V(2.35f,3.45f,3.2f),side*20);
                    Place(slab,V(x,level-.36f,lionZ),V(2.1f,.42f,2.8f),0);
                    Place(lion,V(x,level+.045f,lionZ),Vector3.zero,side*8);
                }
            }
            PaintRoute(Slice(road,0,5),5.6f,slab,tread,rail,rock,pine,true,BuildJointMaterial(cave,slab,surface));
            DressFirstGate(road,slab,tread,rail,rock,pine,lamp);
            Place(rock,pavilion[2]+V(0,-7.5f,0),V(7.5f,7.3f,7.5f),216);
            var pavilionArt=(Vector3[])pavilion.Clone();
            const float mainEdgeX=-24.8f;
            var branchHeading=Vector3.ProjectOnPlane(pavilion[1]-pavilion[0],Vector3.up).normalized;
            var branchRight=Vector3.Cross(Vector3.up,branchHeading);
            pavilionArt[0]=AtX(pavilion[0],pavilion[1],mainEdgeX-Mathf.Abs(branchRight.x)*1.4f-.37f);
            float branchPavingY=pavilionArt[0].y+RouteTopOffset(pavilionArt[0],pavilionArt[1]);
            var branchCapCenter=V(pavilionArt[0].x,branchPavingY,pavilionArt[0].z);
            var branchCapL=branchCapCenter-branchRight*1.4f;
            var branchCapR=branchCapCenter+branchRight*1.4f;
            var mainCapL=branchCapL+branchHeading*((mainEdgeX-branchCapL.x)/branchHeading.x);
            var mainCapR=branchCapR+branchHeading*((mainEdgeX-branchCapR.x)/branchHeading.x);
            var capMat=BuildSeamMaterial("SlabSouthJunction",slab,new Vector2(1.4f,.49f));
            LayPolygonPaving("South pavilion fitted threshold",new[]{mainCapL,branchCapL,branchCapR,mainCapR},
                branchCapCenter,branchRight,branchHeading,.30f,capMat,false);
            pavilionArt[4]=AtX(pavilion[4],pavilion[3],-24.78f);
            PaintRoute(pavilionArt,2.8f,slab,tread,rail,rock,pine,false);
            foreach(int junction in new[]{2,3,4})
                LayCorner("Main corner "+junction,road[junction-1],road[junction],road[junction+1],5.6f,slab,tread);
            foreach(int junction in new[]{1,2,3})
                LayCorner("Pavilion corner "+junction,pavilionArt[junction-1],pavilionArt[junction],pavilionArt[junction+1],2.8f,slab,tread);
            // Protect the inner drop between the two pavilion junctions.
            // Each end stays back from the branch mouth.
            var innerEdge=(road[4]+road[5])*.5f+V(-2.91f,0,0);
            Place(rail,innerEdge,V(3.55f,1.22f,.42f),90);
            AddInvisibleBox("Pavilion inner drop guard",innerEdge+Vector3.up*.52f,V(.32f,1.25f,3.58f),0);
            for(int j=-2;j<=2;j++)
            for(int k=-2;k<=2;k++)
                Place(slab,pavilion[2]+V(j*1.32f,-.175f,k*1.25f),V(1.325f,.21f,1.255f),0);
            var cloud=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/CloudSea.mat");
            for(int i=0;cloud&&i<4;i++)
            {
                var layer=GameObject.CreatePrimitive(PrimitiveType.Plane);
                layer.name="Opening cloud layer";
                UnityEngine.Object.DestroyImmediate(layer.GetComponent<Collider>());
                layer.GetComponent<Renderer>().sharedMaterial=cloud;
                layer.transform.position=V(-14,-6-i*3,36);
                layer.transform.localScale=V(39,1,39);
            }
            for(int i=0;i<15;i++)
                Place(rock,V(-49-(i%5)*13,-24+(i%3)*5,29+i*8.3f),
                    V(9+i%3*3,20+i%6*4,11+i%4*4),i*71);
            DressOuterSections(road,pineLoop,slab,tread,rail,rock,pine,lamp,cloud);
            return caveClearance;
        }

        static void DressOuterSections(Vector3[] road,Vector3[] pineLoop,GameObject slab,GameObject tread,
            GameObject rail,GameObject rock,GameObject pine,GameObject lamp,Material cloud)
        {
            var karstPier=AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Game/Models/Realms/NineHeavenKit/Tier2/T2_KarstPier/T2_KarstPier.prefab");
            var mossStele=AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Game/Models/Realms/NineHeavenKit/Tier2/T2_MossStele/T2_MossStele.prefab");

            // 1. Gate exit apron connecting First Gate stone court (Z = 120.30) smoothly into road[7]->road[8].
            float courtNorthZ=road[6].z+1.85f+19*.55f; // 120.30
            var flat78=Vector3.ProjectOnPlane(road[8]-road[7],Vector3.up);
            var dir78=flat78.normalized;
            var right78=Vector3.Cross(Vector3.up,dir78);
            const float gateExitDist=5.75f;
            var exitJoin=Vector3.Lerp(road[7],road[8],gateExitDist/flat78.magnitude);
            float exitTopY=exitJoin.y+RouteTopOffset(road[7],road[8]);
            var exitLeft=exitJoin-right78*2.1f; exitLeft.y=exitTopY;
            var exitRight=exitJoin+right78*2.1f; exitRight.y=exitTopY;
            var courtSeamMat=BuildSeamMaterial("SlabCourt",slab,new Vector2(1.72f,.55f));
            LayPolygonPaving("First gate exit apron",
                new[]{V(-4.3f,road[7].y+.001f,courtNorthZ),exitLeft,exitRight,V(4.3f,road[7].y+.001f,courtNorthZ)},
                V(.86f,road[7].y+.001f,road[6].z+1.85f),Vector3.right,Vector3.forward,.32f,courtSeamMat,false);
            PlaceRailRun("Gate exit valley guard",V(-4.17f,road[7].y,courtNorthZ),
                exitJoin-right78*2.28f,rail,true);

            // 2. Main outer route road[7..19]:
            //    E: 7->11 (Cloud Cliff Path, 4.2 m)
            //    F: 11->14 (Cloud Pine Plaza west main arc, 4.2 m)
            //    G: 14->16 (Cloud Sea Overlook, 4.2 m)
            //    H: 16->19 (Saddle & Stone Forest Approach, 4.2 m -> 5.6 m at forecourt 18->19)
            for(int seg=8;seg<road.Length;seg++)
            {
                var start=road[seg-1];
                var end=road[seg];
                float width=seg==19?5.6f:4.2f;
                float trimStart=seg==8?gateExitDist:CornerTrim(road[seg-2],start,end,width);
                float trimEnd=seg<road.Length-1?CornerTrim(start,end,road[seg+1],width):0f;
                bool steep=Mathf.Abs(end.y-start.y)>=1.8f;

                // Valley rails & cliffs per zone:
                // - E (8..11): left valley rail, right cliff + pines
                // - F (12): left valley rail, right cliff; (13: road[12..13] west arc of pine plaza): left valley rail, NO right cliff!
                // - G (14..16): left valley rail (keep overlook opening at road[15] clear!), right cliff
                // - H (17): left rail + right cliff; (18..19): natural rocky saddle flanked on BOTH sides by cliffs/karst
                bool leftRail=seg<=17;
                bool rightCliff=seg!=13&&seg!=15;
                bool leftCliff=seg>=18;
                bool skipOverlookLeft=seg==15||seg==16;
                PaintOuterSegment(seg,start,end,width,trimStart,trimEnd,steep?tread:slab,rail,rock,pine,
                    leftRail,false,rightCliff,leftCliff,skipOverlookLeft?road[15]:(Vector3?)null);
            }

            // Mitered corners for outer main route (road[8..18])
            for(int j=8;j<=18;j++)
            {
                float w=j==18?4.9f:4.2f;
                LayCorner("Outer main corner "+j,road[j-1],road[j],road[j+1],w,slab,tread);
            }

            // Landmarks & cliff buttresses along E (Cloud Cliff Path)
            Place(rock,road[9]+V(4.5f,-6.8f,2.0f),V(10.5f,7.2f,11f),42);
            Place(lamp,road[9]+V(-1.6f,0.03f,1.4f),V(0,1.6f,0),35);
            Place(pine,road[9]+V(7.8f,1.8f,2.5f),V(0,5.8f,0),110);
            Place(lamp,road[11]+V(-1.7f,0.03f,-1.0f),V(0,1.6f,0),-20);
            Place(rock,road[11]+V(5.8f,-5.2f,0),V(8.5f,10.5f,10f),75);

            // 3. Section F: Cloud Pine Terrace & Hero Pine Ring (road[12..13] + pineLoop[0..4])
            var pineArt=(Vector3[])pineLoop.Clone();
            pineArt[0]=AtX(pineLoop[0],pineLoop[1],road[12].x+2.1f);
            pineArt[4]=AtX(pineLoop[4],pineLoop[3],road[13].x+2.1f);
            for(int seg=1;seg<pineArt.Length;seg++)
            {
                var s=pineArt[seg-1];
                var e=pineArt[seg];
                float tStart=seg>1?CornerTrim(pineArt[seg-2],s,e,3.0f):0f;
                float tEnd=seg<pineArt.Length-1?CornerTrim(s,e,pineArt[seg+1],3.0f):0f;
                // On pine loop (+X east of main road), +right is the outer cliff-drop side.
                PaintOuterSegment(100+seg,s,e,3.0f,tStart,tEnd,slab,rail,rock,pine,
                    false,true,false,false,null);
            }
            foreach(int j in new[]{1,2,3})
                LayCorner("Pine loop corner "+j,pineArt[j-1],pineArt[j],pineArt[j+1],3.0f,slab,tread);

            // Solid paved plaza floor filling the center ring around the hero pine root island
            float plazaY=road[12].y+.032f;
            var plazaMat=BuildSeamMaterial("SlabOuter",slab,new Vector2(2.1f,.49f));
            LayPolygonPaving("Cloud pine inner plaza",new[]{
                V(road[12].x+2.05f,plazaY,road[12].z+.5f),
                V(pineLoop[1].x,plazaY,pineLoop[1].z+.2f),
                V(pineLoop[2].x,plazaY,pineLoop[2].z),
                V(pineLoop[3].x,plazaY,pineLoop[3].z-.2f),
                V(road[13].x+2.05f,plazaY,road[13].z-.5f)
            },V(road[12].x,plazaY,road[12].z),Vector3.right,Vector3.forward,.42f,plazaMat,false);

            // Cliff rock pedestal beneath the whole Cloud Pine Plaza + support rocks for outer pines
            Place(rock,V(65.5f,21.5f,256.5f),V(26f,8.2f,24f),28);
            Place(rock,pineLoop[2]+V(1.2f,-7.6f,0),V(11.5f,7.3f,12.5f),142);

            // Hero Ancient Pine perched on a circular weathered rock root mound (center of ring)
            var pineCenter=V(65.2f,road[12].y,256.6f);
            for(int k=0;k<9;k++)
            {
                float ang=k*(Mathf.PI*2f/9f);
                float rad=2.9f+(k%3)*.45f;
                Place(rock,pineCenter+V(Mathf.Cos(ang)*rad,-1.25f,Mathf.Sin(ang)*rad),
                    V(3.2f+k%2*.6f,2.35f+(k%3)*.28f,3.1f),k*47);
            }
            Place(rock,pineCenter+V(0,-1.4f,0),V(5.6f,2.75f,5.4f),19);
            Place(pine,pineCenter+V(0,1.05f,0),V(0,10.2f,0),38);
            // Companion framing pines rooted on solid cliff rock shoulders outside the east edge
            Place(rock,V(81.5f,road[12].y-6.6f,250f),V(6.5f,5.8f,6.5f),34);
            Place(pine,V(81.5f,road[12].y-1.0f,250f),V(0,6.8f,0),125);
            Place(rock,V(76.5f,road[12].y-6.5f,267f),V(6.2f,5.8f,6.2f),112);
            Place(pine,V(76.5f,road[12].y-0.9f,267f),V(0,6.2f,0),-42);
            Place(lamp,road[12]+V(3.4f,0.03f,1.6f),V(0,1.65f,0),15);
            Place(lamp,pineLoop[2]+V(-3.4f,0.03f,-2.4f),V(0,1.65f,0),-30);

            // 4. Section G: Cloud Sea Overlook Balcony at road[15] = (49, 33, 322)
            var overlookCenter=road[15]+V(-3.2f,0,0);
            for(int j=-3;j<=3;j++)
            for(int k=-3;k<=3;k++)
                Place(slab,overlookCenter+V(j*1.38f,-.175f,k*1.32f),V(1.385f,.21f,1.325f),(j+k)%2*180);
            Place(rock,overlookCenter+V(0,-8.5f,0),V(12.5f,8.2f,12.5f),61);
            // Balcony perimeter lotus railings on the 3 valley-facing edges (West, North, South-West)
            float ovMinX=overlookCenter.x-4.78f;
            float ovMaxZ=overlookCenter.z+4.55f;
            float ovMinZ=overlookCenter.z-4.55f;
            PlaceRailRun("Overlook west guard",V(ovMinX,road[15].y,ovMinZ),V(ovMinX,road[15].y,ovMaxZ),rail,true);
            PlaceRailRun("Overlook north guard",V(ovMinX,road[15].y,ovMaxZ),V(road[15].x-1.2f,road[15].y,ovMaxZ),rail,true);
            PlaceRailRun("Overlook south guard",V(ovMinX,road[15].y,ovMinZ),V(road[15].x-4.6f,road[15].y,ovMinZ),rail,true);
            Place(lamp,V(ovMinX+.75f,road[15].y+.03f,ovMaxZ-.75f),V(0,1.65f,0),45);
            Place(lamp,V(ovMinX+.75f,road[15].y+.03f,ovMinZ+.75f),V(0,1.65f,0),-45);
            // Framing pine on cliff shoulder to the left of G lookback camera (east/south-east of overlook)
            Place(rock,road[15]+V(6.8f,-4.8f,-2.5f),V(7.8f,10.2f,8.5f),22);
            Place(pine,road[15]+V(5.6f,2.2f,-2.2f),V(0,7.2f,0),-115);

            // 5. Section H: Stone Forest Forecourt & Tier 2 Karst Transition (road[18..19])
            // Natural rocky shoulders hugging the saddle forecourt (bidirectional clearance > 5.6 m)
            for(int side=-1;side<=1;side+=2)
            {
                for(int k=0;k<4;k++)
                {
                    float z=road[18].z+k*4.8f;
                    Place(rock,V(road[18].x+side*(6.6f+k%2*1.4f),road[18].y-4.2f,z),
                        V(6.2f+k%2*1.5f,12.5f+k%3*2.8f,7.8f),side*28+k*53);
                    if(k%2==1)
                        Place(pine,V(road[18].x+side*7.2f,road[18].y+4.6f+k%2*1.5f,z),
                            V(0,5.2f+k%2,0),side*60+k*37);
                }
                // Low edge boulders softening the paving boundary
                for(int k=0;k<5;k++)
                {
                    float z=road[18].z+1.2f+k*3.6f;
                    Place(rock,V(road[18].x+side*(3.25f+(k%2)*.35f),road[18].y-.55f,z),
                        V(1.5f+(k%3)*.35f,1.15f+(k%2)*.35f,2.1f),k*77+side*19);
                }
            }
            Place(lamp,road[18]+V(-3.4f,0.03f,4.5f),V(0,1.65f,0),12);
            Place(lamp,road[18]+V(3.4f,0.03f,4.5f),V(0,1.65f,0),-12);
            if(mossStele)
                Place(mossStele,road[19]+V(-3.8f,-.05f,-2.2f),V(0,2.7f,0),22);

            // Tier 2 Karst Pier gateway & receding stone forest vista beyond road[19] (Z > 420)
            var pierPrefab=karstPier?karstPier:rock;
            var karstSpecs=new[]{
                // Natural gateway flanking exit (wide open > 11 m center passage)
                (V(64.5f,21f,428f),V(6.8f,28f,6.8f),15f),
                (V(82.5f,20f,430f),V(7.4f,30f,7.4f),135f),
                // Midground karst forest pillars emerging from cloud sea
                (V(56f,16f,448f),V(7.5f,34f,7.5f),45f),
                (V(88f,15f,452f),V(8.2f,36f,8.2f),210f),
                (V(68f,12f,468f),V(6.2f,32f,6.2f),80f),
                (V(79f,13f,475f),V(6.8f,35f,6.8f),165f),
                (V(44f,10f,466f),V(9.5f,39f,9.5f),30f),
                (V(102f,11f,472f),V(9.0f,38f,9.0f),195f),
                // Far stone forest silhouettes
                (V(60f,8f,498f),V(8.5f,42f,8.5f),110f),
                (V(84f,9f,506f),V(9.2f,44f,9.2f),250f),
                (V(72f,7f,525f),V(8.0f,40f,8.0f),55f),
                (V(42f,6f,512f),V(11f,46f,11f),140f),
                (V(106f,7f,518f),V(10.5f,45f,10.5f),300f)
            };
            foreach(var kp in karstSpecs)
                Place(pierPrefab,kp.Item1,kp.Item2,kp.Item3);
            // Crown a few karst pillars with distant pines
            Place(pine,V(82.5f,48.5f,430f),V(0,5.2f,0),40);
            Place(pine,V(56f,48.5f,448f),V(0,5.8f,0),160);

            // 6. Extended cloud sea layers & distant valley peaks covering E-H (Z = 150..540)
            for(int i=0;cloud&&i<4;i++)
            {
                var midCloud=GameObject.CreatePrimitive(PrimitiveType.Plane);
                midCloud.name="Outer cloud layer mid "+i;
                UnityEngine.Object.DestroyImmediate(midCloud.GetComponent<Collider>());
                midCloud.GetComponent<Renderer>().sharedMaterial=cloud;
                midCloud.transform.position=V(24,8-i*3.2f,245);
                midCloud.transform.localScale=V(48,1,48);

                var farCloud=GameObject.CreatePrimitive(PrimitiveType.Plane);
                farCloud.name="Outer cloud layer far "+i;
                UnityEngine.Object.DestroyImmediate(farCloud.GetComponent<Collider>());
                farCloud.GetComponent<Renderer>().sharedMaterial=cloud;
                farCloud.transform.position=V(58,18-i*3.2f,420);
                farCloud.transform.localScale=V(50,1,50);
            }
            for(int i=0;i<18;i++)
            {
                float z=148+i*18.5f;
                float x=-32-(i%4)*16+(i%3)*12;
                float baseY=-6+(i/4)*5;
                Place(i%3==0?pierPrefab:rock,V(x,baseY,z),
                    V(10+i%4*3,26+i%5*5,11+i%3*4),i*67);
            }
        }

        static void PaintOuterSegment(int segId,Vector3 start,Vector3 end,float width,float trimStart,float trimEnd,
            GameObject tilePrefab,GameObject rail,GameObject rock,GameObject pine,
            bool hasLeftRail,bool hasRightRail,bool hasRightCliff,bool hasLeftCliff,Vector3? overlookHole)
        {
            var delta=end-start;
            var flat=new Vector3(delta.x,0,delta.z);
            float len=flat.magnitude;
            if(len<.2f)return;
            var direction=flat.normalized;
            var right=Vector3.Cross(Vector3.up,direction);
            float yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            int rows=Mathf.Max(1,Mathf.CeilToInt(len/.49f));
            float rowLength=len/rows;
            float topOffset=RouteTopOffset(start,end);
            for(int row=0;row<rows;row++)
            {
                float from=Mathf.Max(row*rowLength,trimStart);
                float to=Mathf.Min((row+1)*rowLength,len-trimEnd);
                if(to-from<.035f)continue;
                var center=Vector3.Lerp(start,end,(from+to)*.5f/len);
                foreach(int lane in new[]{-1,1})
                    Place(tilePrefab,center+right*(lane*width*.25f)+Vector3.up*(topOffset-.36f),
                        V(width*.5f+.005f,.36f,to-from+.006f),yaw+((row+lane)&1)*180);
            }
            float usable=Mathf.Max(0,len-trimStart-trimEnd);
            int posts=Mathf.Max(1,Mathf.CeilToInt(usable/2.15f));
            float postSpan=usable/posts;
            for(int i=0;i<posts;i++)
            {
                float dist=trimStart+(i+.5f)*postSpan;
                var center=Vector3.Lerp(start,end,dist/len);
                bool clearOfOverlook=!overlookHole.HasValue||Vector3.Distance(center,overlookHole.Value)>7.4f;
                if(hasLeftRail&&clearOfOverlook)
                {
                    var pos=center-right*(width*.5f+.18f);
                    Place(rail,pos+Vector3.down*.12f,V(postSpan+.04f,1.22f,.42f),yaw+90);
                    AddInvisibleBox("Outer left guard "+segId,pos+Vector3.up*.50f,V(.32f,1.25f,postSpan+.10f),yaw);
                }
                if(hasRightRail)
                {
                    var pos=center+right*(width*.5f+.18f);
                    Place(rail,pos+Vector3.down*.12f,V(postSpan+.04f,1.22f,.42f),yaw+90);
                    AddInvisibleBox("Outer right guard "+segId,pos+Vector3.up*.50f,V(.32f,1.25f,postSpan+.10f),yaw);
                }
                if(hasRightCliff&&i%2==0)
                {
                    float h=7.5f+((i+segId)%4)*2.2f;
                    Place(rock,center+right*(width*.5f+2.85f+(i%2)*.55f)-Vector3.up*3.8f,
                        V(4.8f+(i%3)*.7f,h,5.4f),yaw+i*41+segId*19);
                    if(i%6==2)
                        Place(pine,center+right*(width*.5f+3.7f)+Vector3.up*(h-4.6f),
                            V(0,4.6f+(i%2)*.9f,0),i*53+yaw);
                }
                if(hasLeftCliff&&i%2==0)
                {
                    float h=7.2f+((i+segId)%3)*2.0f;
                    Place(rock,center-right*(width*.5f+3.0f+(i%2)*.5f)-Vector3.up*3.9f,
                        V(4.8f+(i%2)*.8f,h,5.2f),yaw+180+i*37);
                }
                // Under-road rock piers cradling the cliffside walkway (safely below walking surface)
                if(i%4==1)
                    Place(rock,center-right*(width*.5f+.35f)-Vector3.up*6.8f,
                        V(4.2f,5.4f,5.6f),yaw+i*59);
            }
        }

        static void PlaceRailRun(string name,Vector3 from,Vector3 to,GameObject rail,bool collision)
        {
            var delta=to-from;
            float flatLen=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude;
            if(flatLen<.2f)return;
            float yaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            int count=Mathf.Max(1,Mathf.CeilToInt(flatLen/2.1f));
            float span=flatLen/count;
            for(int i=0;i<count;i++)
            {
                var p=Vector3.Lerp(from,to,(i+.5f)/count);
                Place(rail,p+Vector3.down*.10f,V(span+.05f,1.22f,.42f),yaw+90);
                if(collision)
                    AddInvisibleBox(name,p+Vector3.up*.50f,V(.32f,1.25f,span+.10f),yaw);
            }
        }

        static void DressFirstGate(Vector3[] road,GameObject slab,GameObject tread,GameObject rail,
            GameObject rock,GameObject pine,GameObject lamp)
        {
            var start=road[5];
            var end=road[6];
            var flat=Vector3.ProjectOnPlane(end-start,Vector3.up);
            var direction=flat.normalized;
            var right=Vector3.Cross(Vector3.up,direction);
            var rotation=Quaternion.LookRotation(direction);
            float yaw=rotation.eulerAngles.y;

            // Advance the first upper stair just past the road[5] miter so its right corner aligns
            // with Z = road[5].z and a clean flat landing fills the fork between road[4..5],
            // the north pavilion branch (Z <= 81.4), and the upper stair.
            float startAdvance=Mathf.Max(0,-2.8f*right.z/direction.z);
            var stairStart=start+direction*startAdvance;
            float landingTopY=start.y+RouteTopOffset(road[4],road[5]);
            var forkSW=V(start.x-2.8f,landingTopY,start.z);
            var forkNW=V(start.x-2.8f,landingTopY,start.z+1.4f);
            var stairLeft=stairStart-right*2.8f; stairLeft.y=landingTopY;
            var stairRight=stairStart+right*2.8f; stairRight.y=landingTopY;
            var forkMat=BuildSeamMaterial("SlabMain",slab,new Vector2(2.8f,.49f));
            LayPolygonPaving("Fork to stair landing",new[]{forkSW,forkNW,stairLeft,stairRight},
                V(start.x,landingTopY,start.z),Vector3.right,Vector3.forward,.36f,forkMat,true);

            // Connect the north pavilion outer rail smoothly to the upper stair valley rail.
            var forkGuardA=V(start.x-2.8f,start.y,start.z+1.58f);
            var forkGuardB=stairStart-right*3.06f;
            var forkGuardDelta=forkGuardB-forkGuardA;
            float forkGuardYaw=Mathf.Atan2(forkGuardDelta.x,forkGuardDelta.z)*Mathf.Rad2Deg;
            float forkGuardLen=Vector3.ProjectOnPlane(forkGuardDelta,Vector3.up).magnitude;
            var forkGuardCenter=(forkGuardA+forkGuardB)*.5f;
            Place(rail,forkGuardCenter-Vector3.up*.10f,V(forkGuardLen+.08f,1.22f,.42f),forkGuardYaw+90);
            AddInvisibleBox("Fork to stair valley guard",forkGuardCenter+Vector3.up*.50f,V(.34f,1.28f,forkGuardLen+.14f),forkGuardYaw);

            float stairSpan=flat.magnitude-startAdvance;
            const int riseCount=48;
            const float landingLength=3.6f;
            float depth=(stairSpan-landingLength)/riseCount;
            float elevation=end.y-start.y;
            for(int i=0;i<riseCount;i++)
            {
                float distance=(i+.5f)*depth+(i>=riseCount/2?landingLength:0);
                var center=stairStart+direction*distance+Vector3.up*(elevation*(i+1)/riseCount);
                SetStairRow(tread,center,right,yaw,depth);
            }
            var landing=stairStart+direction*(stairSpan*.5f)+Vector3.up*(elevation*.5f);
            for(int i=0;i<6;i++)
                SetStairRow(slab,landing+direction*((i-2.5f)*.6f),right,yaw,.6f);
            for(int i=0;i<18;i++)
            {
                float fraction=(i+.5f)/18f;
                var at=Vector3.Lerp(stairStart,end,fraction);
                float span=stairSpan/18f;
                if(i<17)
                {
                    Place(rail,at-right*3.06f+Vector3.down*.10f,V(span+.05f,1.22f,.43f),yaw+90);
                    AddInvisibleBox("Gate stair valley guard",at-right*3.06f+Vector3.up*.44f,V(.33f,1.25f,span+.12f),yaw);
                }
                if(i%2==0)
                    Place(rock,at+right*6.5f-Vector3.up*4.7f,V(4.9f,8.0f+i%3,5.8f),yaw+i*37);
                if(i%5==1)
                    Place(rock,at-right*3.15f-Vector3.up*6.55f,V(3.6f,5.3f,5.6f),yaw+i*43);
            }
            var guardStart=Vector3.Lerp(stairStart,end,17f/18)-right*3.06f;
            var guardEnd=V(-4.17f,end.y,end.z+1.9f);
            var guardDelta=guardEnd-guardStart;
            float guardYaw=Mathf.Atan2(guardDelta.x,guardDelta.z)*Mathf.Rad2Deg;
            float guardLength=Vector3.ProjectOnPlane(guardDelta,Vector3.up).magnitude;
            var guardCenter=(guardStart+guardEnd)*.5f;
            Place(rail,guardCenter-Vector3.up*.08f,V(guardLength+.06f,1.22f,.42f),guardYaw+90);
            AddInvisibleBox("Stair to court guard",guardCenter+Vector3.up*.50f,V(.34f,1.3f,guardLength+.13f),guardYaw);
            var apronZ=end.z+1.85f;
            var nearLeft=end-right*2.8f; nearLeft.y=end.y+.001f;
            var nearRight=end+right*2.8f; nearRight.y=end.y+.001f;
            var farLeft=V(-4.3f,end.y+.001f,apronZ);
            var farRight=V(4.3f,end.y+.001f,apronZ);
            var courtSeamMat=BuildSeamMaterial("SlabCourt",slab,new Vector2(1.72f,.55f));
            var treadSeamMat=BuildSeamMaterial("TreadCourt",tread,new Vector2(2.8f,1.06f));
            treadSeamMat.SetFloat("_JointWidth",.011f);
            var thresholdLeft=Vector3.Lerp(nearLeft,farLeft,.27f);
            var thresholdRight=Vector3.Lerp(nearRight,farRight,.27f);
            LayPolygonPaving("First gate stair cap",new[]{nearLeft,thresholdLeft,thresholdRight,nearRight},
                end,right,direction,.28f,treadSeamMat,true);
            LayPolygonPaving("First gate court threshold",new[]{thresholdLeft,farLeft,farRight,thresholdRight},
                V(.86f,end.y+.001f,apronZ),Vector3.right,Vector3.forward,.28f,courtSeamMat,true);
            var shoulder=Vector3.Lerp(nearRight,farRight,.54f);
            Place(rock,shoulder+V(1.85f,-4.3f,.12f),V(4.15f,4.12f,3.3f),yaw+22f);
            for(int row=0;row<19;row++)
            for(int column=-2;column<=2;column++)
                Place(slab,V(column*1.72f,end.y-.28f,apronZ+(row+.5f)*.55f),
                    V(1.724f,.28f,.555f),(row+column)%2*180);
            AddInvisibleBox("First gate stone court",V(0,end.y-.19f,apronZ+5.225f),V(8.6f,.38f,10.46f),0);
            var gate=Place(Prefab("T1_03_Gate"),road[7],V(9.1f,7.0f,0),180);
            foreach(var mesh in gate.GetComponentsInChildren<MeshFilter>())
                mesh.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh.sharedMesh;
            foreach(int side in new[]{-1,1})
            {
                Place(lamp,V(side*3.6f,end.y,end.z+6.8f),V(0,1.6f,0),side*28);
                Place(rock,V(side*6.6f,end.y-5.5f,end.z+5.5f),V(6,5.33f,13),side*35);
                Place(pine,V(side*6.2f,end.y-.20f,end.z+4),V(0,4.5f,0),side*47);
                for(int i=0;i<4;i++)
                {
                    float z=end.z+2.94f+i*2.06f;
                    Place(rail,V(side*4.17f,end.y,z),V(2.08f,1.22f,.4f),90);
                    AddInvisibleBox("Gate court guard",V(side*4.17f,end.y+.52f,z),V(.32f,1.25f,2.12f),0);
                }
            }
        }

        static Vector3 AtX(Vector3 from,Vector3 to,float x)
        {
            return Vector3.Lerp(from,to,(x-from.x)/(to.x-from.x));
        }

        static float RouteTopOffset(Vector3 segStart,Vector3 segEnd)
        {
            var delta=segEnd-segStart;
            var flat=new Vector3(delta.x,0,delta.z);
            int rows=Mathf.Max(1,Mathf.CeilToInt(flat.magnitude/.49f));
            return Mathf.Max(.035f,Mathf.Abs(delta.y)/(2*rows)+.018f);
        }

        static float CornerTrim(Vector3 previous,Vector3 corner,Vector3 next,float width)
        {
            var first=Vector3.ProjectOnPlane(corner-previous,Vector3.up);
            var second=Vector3.ProjectOnPlane(next-corner,Vector3.up);
            float angleDeg=Vector3.Angle(first,second);
            if(angleDeg<1f)return 0f;
            float turn=angleDeg*Mathf.Deg2Rad;
            return Mathf.Clamp(width*.5f*Mathf.Tan(turn*.5f)+.17f,.26f,2.8f);
        }

        static void LayCorner(string name,Vector3 previous,Vector3 corner,Vector3 next,float width,GameObject slab,GameObject tread)
        {
            var first=Vector3.ProjectOnPlane(corner-previous,Vector3.up);
            var second=Vector3.ProjectOnPlane(next-corner,Vector3.up);
            float trim=CornerTrim(previous,corner,next,width);
            if(trim<=0.001f)return;
            var a=Vector3.Lerp(corner,previous,trim/first.magnitude);
            var b=Vector3.Lerp(corner,next,trim/second.magnitude);
            float inTop=RouteTopOffset(previous,corner);
            float outTop=RouteTopOffset(corner,next);
            float midTop=(inTop+outTop)*.5f;
            a.y+=inTop;
            b.y+=outTop;
            var cTop=corner+Vector3.up*midTop;

            var dirA=first.normalized;
            var dirB=second.normalized;
            var rightA=Vector3.Cross(Vector3.up,dirA).normalized;
            var rightB=Vector3.Cross(Vector3.up,dirB).normalized;
            var miter=(rightA+rightB).normalized;
            var offset=miter*(width*.5f/Mathf.Max(.55f,Vector3.Dot(miter,rightA)));

            bool inAsc=Mathf.Abs(previous.y-corner.y)>.5f;
            bool outAsc=Mathf.Abs(next.y-corner.y)>.5f;
            float laneW=width*.5f;
            string tag=width>4f?"Main":"Pavilion";
            var inMat=BuildSeamMaterial((inAsc?"Tread":"Slab")+tag,inAsc?tread:slab,new Vector2(laneW,.49f));
            var outMat=BuildSeamMaterial((outAsc?"Tread":"Slab")+tag,outAsc?tread:slab,new Vector2(laneW,.49f));

            LayPolygonPaving(name+" incoming",
                new[]{a-rightA*(width*.5f),cTop-offset,cTop+offset,a+rightA*(width*.5f)},
                a,rightA,dirA,.36f,inMat,false);
            LayPolygonPaving(name+" outgoing",
                new[]{cTop-offset,b-rightB*(width*.5f),b+rightB*(width*.5f),cTop+offset},
                b,rightB,dirB,.36f,outMat,false);
        }

        static Material BuildSeamMaterial(string key,GameObject source,Vector2 tileMeters)
        {
            string matPath=$"{Folder}/Trial Seam {key}.mat";
            var shader=Shader.Find("Zaomeng/NineHeaven/Tier1 Paving Seam");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("Paving seam shader unavailable");
            var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!material)
            {
                material=new Material(shader);
                AssetDatabase.CreateAsset(material,matPath);
            }
            material.shader=shader;
            var srcMat=source.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            TransferStoneMaps(srcMat,material);
            var (topRect,sideRect)=MeasureStoneAtlasRects(source);
            material.SetVector("_TopRect",topRect);
            material.SetVector("_SideRect",sideRect);
            material.SetVector("_TileMeters",new Vector4(tileMeters.x,tileMeters.y,0,0));
            material.SetFloat("_JointWidth",.016f);
            material.SetFloat("_JointDarken",.24f);
            material.SetFloat("_Stagger",0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static (Vector4 topRect,Vector4 sideRect) MeasureStoneAtlasRects(GameObject prefab)
        {
            var sample=Place(prefab,V(0,-90,0),V(2,.36f,1),0);
            try
            {
                Vector2 topMin=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
                Vector2 topMax=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
                const int bins=6;
                var binArea=new float[bins];
                var binMin=new Vector2[bins];
                var binMax=new Vector2[bins];
                for(int i=0;i<bins;i++)
                {
                    binMin[i]=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
                    binMax[i]=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
                }
                foreach(var filter in sample.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;
                    var verts=mesh.vertices;
                    var uvs=mesh.uv;
                    var tris=mesh.triangles;
                    var tf=filter.transform;
                    for(int t=0;t<tris.Length;t+=3)
                    {
                        var p0=tf.TransformPoint(verts[tris[t]]);
                        var p1=tf.TransformPoint(verts[tris[t+1]]);
                        var p2=tf.TransformPoint(verts[tris[t+2]]);
                        var cross=Vector3.Cross(p1-p0,p2-p0);
                        float area=cross.magnitude*.5f;
                        if(area<1e-6f)continue;
                        var n=cross.normalized;
                        var u0=uvs[tris[t]];
                        var u1=uvs[tris[t+1]];
                        var u2=uvs[tris[t+2]];
                        if(n.y>.85f)
                        {
                            topMin=Vector2.Min(topMin,Vector2.Min(u0,Vector2.Min(u1,u2)));
                            topMax=Vector2.Max(topMax,Vector2.Max(u0,Vector2.Max(u1,u2)));
                        }
                        else if(Mathf.Abs(n.y)<.25f)
                        {
                            float vCenter=(u0.y+u1.y+u2.y)/3f;
                            int bin=Mathf.Clamp(Mathf.FloorToInt(vCenter*bins),0,bins-1);
                            binArea[bin]+=area;
                            binMin[bin]=Vector2.Min(binMin[bin],Vector2.Min(u0,Vector2.Min(u1,u2)));
                            binMax[bin]=Vector2.Max(binMax[bin],Vector2.Max(u0,Vector2.Max(u1,u2)));
                        }
                    }
                }
                if(float.IsInfinity(topMin.x))
                    throw new InvalidOperationException("Paving source lacks top UVs: "+prefab.name);
                int bestBin=0;
                for(int i=1;i<bins;i++)if(binArea[i]>binArea[bestBin])bestBin=i;
                Vector4 Inset(Vector2 min,Vector2 max,float padU,float padV)
                {
                    var size=max-min;
                    var o=min+new Vector2(size.x*padU,size.y*padV);
                    var s=new Vector2(Mathf.Max(.02f,size.x*(1-2*padU)),Mathf.Max(.02f,size.y*(1-2*padV)));
                    return new Vector4(o.x,o.y,s.x,s.y);
                }
                var topRect=Inset(topMin,topMax,.06f,.15f);
                var sideRect=binArea[bestBin]>0?Inset(binMin[bestBin],binMax[bestBin],.08f,.16f):topRect;
                return (topRect,sideRect);
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
        }

        static void LayPolygonPaving(string name,Vector3[] topLoop,Vector3 axisOrigin,Vector3 axisRight,
            Vector3 axisForward,float thickness,Material material,bool collision)
        {
            int n=topLoop.Length;
            var loop=(Vector3[])topLoop.Clone();
            // Ensure clockwise winding in XZ (upward-facing in Unity's left-handed coords).
            float signedArea=0;
            for(int i=0;i<n;i++)
            {
                var p=loop[i];
                var q=loop[(i+1)%n];
                signedArea+=p.x*q.z-q.x*p.z;
            }
            if(signedArea>0)Array.Reverse(loop);

            var origin=Vector3.zero;
            for(int i=0;i<n;i++)origin+=loop[i];
            origin/=n;

            var verts=new System.Collections.Generic.List<Vector3>(n+n*4);
            var uvs=new System.Collections.Generic.List<Vector2>(n+n*4);
            var cols=new System.Collections.Generic.List<Color>(n+n*4);
            var tris=new System.Collections.Generic.List<int>((n-2)*3+n*6);

            // Dedicated top face vertices (split from sides to prevent normal bleeding).
            for(int i=0;i<n;i++)
            {
                verts.Add(loop[i]-origin);
                var rel=loop[i]-axisOrigin;
                uvs.Add(new Vector2(Vector3.Dot(rel,axisRight),Vector3.Dot(rel,axisForward)));
                cols.Add(Color.white);
            }
            // Ear-clipping triangulation in XZ handles both convex and slightly concave quads.
            var remaining=new System.Collections.Generic.List<int>(n);
            for(int i=0;i<n;i++)remaining.Add(i);
            int guard=0;
            while(remaining.Count>3&&guard++<64)
            {
                bool clipped=false;
                for(int idx=0;idx<remaining.Count;idx++)
                {
                    int iPrev=remaining[(idx+remaining.Count-1)%remaining.Count];
                    int iCurr=remaining[idx];
                    int iNext=remaining[(idx+1)%remaining.Count];
                    var a=loop[iPrev]; var b=loop[iCurr]; var c=loop[iNext];
                    float cross=(b.x-a.x)*(c.z-a.z)-(b.z-a.z)*(c.x-a.x);
                    if(cross>=0)continue; // reflex vertex in CW loop
                    bool contains=false;
                    for(int k=0;k<remaining.Count;k++)
                    {
                        int vi=remaining[k];
                        if(vi==iPrev||vi==iCurr||vi==iNext)continue;
                        var p=loop[vi];
                        float c1=(b.x-a.x)*(p.z-a.z)-(b.z-a.z)*(p.x-a.x);
                        float c2=(c.x-b.x)*(p.z-b.z)-(c.z-b.z)*(p.x-b.x);
                        float c3=(a.x-c.x)*(p.z-c.z)-(a.z-c.z)*(p.x-c.x);
                        if(c1<=0&&c2<=0&&c3<=0){contains=true;break;}
                    }
                    if(contains)continue;
                    tris.Add(iPrev); tris.Add(iCurr); tris.Add(iNext);
                    remaining.RemoveAt(idx);
                    clipped=true;
                    break;
                }
                if(!clipped)break;
            }
            if(remaining.Count==3)
            {
                tris.Add(remaining[0]); tris.Add(remaining[1]); tris.Add(remaining[2]);
            }

            // Dedicated side skirt faces.
            for(int i=0;i<n;i++)
            {
                var pA=loop[i];
                var pB=loop[(i+1)%n];
                float edgeLen=Vector3.Distance(pA,pB);
                int bIdx=verts.Count;
                verts.Add(pA-origin);
                verts.Add(pB-origin);
                verts.Add(pA-origin-Vector3.up*thickness);
                verts.Add(pB-origin-Vector3.up*thickness);
                uvs.Add(new Vector2(0,thickness));
                uvs.Add(new Vector2(edgeLen,thickness));
                uvs.Add(new Vector2(0,0));
                uvs.Add(new Vector2(edgeLen,0));
                for(int k=0;k<4;k++)cols.Add(Color.black);
                tris.Add(bIdx); tris.Add(bIdx+2); tris.Add(bIdx+1);
                tris.Add(bIdx+1); tris.Add(bIdx+2); tris.Add(bIdx+3);
            }

            string storedPath=$"{Folder}/Trial {name}.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(storedPath);
            if(!mesh)
            {
                mesh=new Mesh { name=name };
                AssetDatabase.CreateAsset(mesh,storedPath);
            }
            mesh.Clear();
            mesh.name=name;
            mesh.vertices=verts.ToArray();
            mesh.uv=uvs.ToArray();
            mesh.colors=cols.ToArray();
            mesh.triangles=tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var pavement=new GameObject(name);
            pavement.transform.position=origin;
            pavement.AddComponent<MeshFilter>().sharedMesh=mesh;
            pavement.AddComponent<MeshRenderer>().sharedMaterial=material;
            if(collision)pavement.AddComponent<MeshCollider>().sharedMesh=mesh;
        }

        static void SetStairRow(GameObject prefab,Vector3 center,Vector3 right,float yaw,float depth)
        {
            foreach(int lane in new[]{-1,1})
                Place(prefab,center+right*(lane*1.4f)-Vector3.up*.35f,V(2.804f,.35f,depth+.006f),yaw);
            AddInvisibleBox("Gate stair tread",center-Vector3.up*.18f,V(5.6f,.36f,depth+.008f),yaw);
        }

        static void AddInvisibleBox(string name,Vector3 center,Vector3 size,float yaw)
        {
            var support=new GameObject(name);
            support.transform.SetPositionAndRotation(center,Quaternion.Euler(0,yaw,0));
            support.AddComponent<BoxCollider>().size=size;
        }

        static Material BuildJointMaterial(GameObject cave,GameObject slab,Material detail)
        {
            const string texturePath=Folder+"/Trial Cave Contact Mask.asset";
            const int resolution=256;
            var meshColliders=new System.Collections.Generic.List<MeshCollider>();
            foreach(var filter in cave.GetComponentsInChildren<MeshFilter>())
            {
                var collider=filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh=filter.sharedMesh;
                meshColliders.Add(collider);
            }
            Physics.SyncTransforms();
            var pixels=new Color[resolution];
            for(int i=0;i<resolution;i++)
            {
                float z=12f*(i+.5f)/resolution;
                float left=Contact(-1,z),right=Contact(1,z);
                pixels[i]=new Color(Mathf.Clamp01(left/6),Mathf.Clamp01(right/6),left<6?1:0,right<6?1:0);
            }
            float Contact(int side,float z)
            {
                float nearest=6;
                foreach(var collider in meshColliders)
                    if(collider.Raycast(new Ray(V(0,.07f,z),V(side,0,0)),out var hit,6))
                        nearest=Mathf.Min(nearest,hit.distance);
                return nearest;
            }
            foreach(var collider in meshColliders)UnityEngine.Object.DestroyImmediate(collider);
            var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if(!mask)
            {
                mask=new Texture2D(resolution,1,TextureFormat.RGBA32,false,true);
                mask.wrapMode=TextureWrapMode.Clamp;
                mask.filterMode=FilterMode.Bilinear;
                AssetDatabase.CreateAsset(mask,texturePath);
            }
            mask.SetPixels(pixels);
            mask.Apply();
            EditorUtility.SetDirty(mask);
            const string matPath=Folder+"/Trial Cave Paving Joint.mat";
            var shader=Shader.Find("Zaomeng/NineHeaven/Tier1 Paving Joint");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("Paving joint shader unavailable");
            var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!material)
            {
                material=new Material(shader);
                AssetDatabase.CreateAsset(material,matPath);
            }
            TransferStoneMaps(slab.GetComponentInChildren<MeshRenderer>().sharedMaterial,material);
            material.SetTexture("_JointMask",mask);
            material.SetTexture("_ScanHeight",detail.GetTexture("_ScanHeight"));
            EditorUtility.SetDirty(material);
            return material;
        }

        static void ApplyRockSurface(GameObject asset,Material surface)
        {
            foreach(var renderer in asset.GetComponentsInChildren<MeshRenderer>())
            {
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)slots[i]=surface;
                renderer.sharedMaterials=slots;
            }
        }

        static void TransferStoneMaps(Material source, Material target)
        {
            foreach(string key in new[]{"_MainTex","_BumpMap","_OcclusionMap","_MetallicGlossMap"})
            {
                target.SetTexture(key,source.GetTexture(key));
                target.SetTextureScale(key,source.GetTextureScale(key));
                target.SetTextureOffset(key,source.GetTextureOffset(key));
            }
            foreach(string key in new[]{"_BumpScale","_OcclusionStrength","_GlossMapScale"})
                target.SetFloat(key,source.GetFloat(key));
            target.SetColor("_Color",source.GetColor("_Color"));
        }

        static Material LayerCaveMaterial(Material original,Material detail)
        {
            if(!original)return detail;
            string path=$"{Folder}/Trial Cave Layer {original.name}.mat";
            var layer=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!layer)
            {
                layer=new Material(detail.shader);
                AssetDatabase.CreateAsset(layer,path);
            }
            layer.shader=detail.shader;
            TransferStoneMaps(original,layer);
            layer.SetFloat("_UseOriginal",1);
            layer.SetFloat("_Scale",.72f);
            layer.SetFloat("_Relief",.021f);
            layer.SetTexture("_ScanColor",detail.GetTexture("_ScanColor"));
            layer.SetTexture("_ScanHeight",detail.GetTexture("_ScanHeight"));
            if(!layer.HasProperty("_UseOriginal")||layer.GetFloat("_UseOriginal")<.5f||!layer.GetTexture("_ScanColor"))
                throw new InvalidOperationException("Layered cave material did not bind");
            EditorUtility.SetDirty(layer);
            return layer;
        }

        static Material CaveSurface()
        {
            const string path=Folder+"/Trial Cave Rock.mat";
            const string heightPath=Folder+"/rock_surface_disp_2k.png";
            var heightImporter=(TextureImporter)AssetImporter.GetAtPath(heightPath);
            if(heightImporter.sRGBTexture)
            {
                heightImporter.sRGBTexture=false;
                heightImporter.SaveAndReimport();
            }
            var shader=Shader.Find("Zaomeng/NineHeaven/Tier1 Cave Stone");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("Cave stone shader unavailable");
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material)
            {
                material=new Material(shader);
                AssetDatabase.CreateAsset(material,path);
            }
            material.SetFloat("_Relief",.03f);
            material.SetTexture("_ScanColor",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/rock_surface_diff_2k.png"));
            material.SetTexture("_ScanHeight",AssetDatabase.LoadAssetAtPath<Texture2D>(heightPath));
            EditorUtility.SetDirty(material);
            return material;
        }

        static string MeasureCave(GameObject cave)
        {
            var colliders=new System.Collections.Generic.List<MeshCollider>();
            foreach(var filter in cave.GetComponentsInChildren<MeshFilter>())
            {
                var collider=filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh=filter.sharedMesh;
                colliders.Add(collider);
            }
            Physics.SyncTransforms();
            var result=new StringBuilder("Cave soffit above walking datum");
            foreach(float z in new[]{2f,4f,6f,8f,10f})
            {
                float nearest=float.PositiveInfinity;
                foreach(float x in new[]{-1.35f,0f,1.35f})
                foreach(var collider in colliders)
                    if(collider.Raycast(new Ray(V(x,.15f,z),Vector3.up),out var hit,18f))
                        nearest=Mathf.Min(nearest,hit.point.y);
                result.Append(float.IsPositiveInfinity(nearest)?$" | Z {z:F0}: open":$" | Z {z:F0}: {nearest:F2} m");
            }
            foreach(var collider in colliders)UnityEngine.Object.DestroyImmediate(collider);
            return result.ToString();
        }

        static void PaintRoute(Vector3[] route,float width,GameObject slab,GameObject tread,
            GameObject rail,GameObject rock,GameObject pine,bool cliffside,Material joint=null)
        {
            for(int segment=1;segment<route.Length;segment++)
            {
                var start=route[segment-1];
                var end=route[segment];
                var delta=end-start;
                var flat=new Vector3(delta.x,0,delta.z);
                var direction=flat.normalized;
                var right=Vector3.Cross(Vector3.up,direction);
                var yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                int rows=Mathf.CeilToInt(flat.magnitude/.49f);
                float rowLength=flat.magnitude/rows;
                float trimStart=segment>1?CornerTrim(route[segment-2],start,end,width):0;
                float trimEnd=segment<route.Length-1?CornerTrim(start,end,route[segment+1],width):0;
                bool ascending=Mathf.Abs(delta.y)>.5f;
                for(int row=0;row<rows;row++)
                {
                    float from=Mathf.Max(row*rowLength,trimStart);
                    float to=Mathf.Min((row+1)*rowLength,flat.magnitude-trimEnd);
                    if(to-from<.035f)continue;
                    var center=Vector3.Lerp(start,end,(from+to)*.5f/flat.magnitude);
                    float top=Mathf.Max(center.y+.035f,center.y+Mathf.Abs(delta.y)/(2*rows)+.018f);
                    foreach(int lane in new[]{-1,1})
                    {
                        var tile=Place(ascending?tread:slab,center+right*(lane*width*.25f)+Vector3.up*(top-center.y-.36f),
                            V(width*.5f+.004f,.36f,to-from+.006f),yaw+((row+lane)&1)*180);
                        if(joint&&segment==1)ApplyRockSurface(tile,joint);
                    }
                }
                int posts=Mathf.CeilToInt(flat.magnitude/2.1f);
                for(int i=0;i<posts;i++)
                {
                    var center=Vector3.Lerp(start,end,(i+.5f)/posts);
                    float postSpan=flat.magnitude/posts;
                    if(cliffside)
                    {
                        bool leavesForkClear=Vector3.Distance(center,route[route.Length-1])>3.1f
                            && (route.Length<5||Vector3.Distance(center,route[4])>3.1f);
                        if(leavesForkClear&&!(segment==1||(segment==2&&center.z<18.7f)))
                            Place(rail,center-right*(width*.5f+.18f)+Vector3.down*.12f,
                                V(postSpan+.03f,1.24f,.42f),yaw+90);
                    }
                    else
                    {
                        // Pavilion branch: keep outer cliff-drop rail continuous all the way to both junctions,
                        // only clearing the pavilion platform itself (route[2]).
                        bool clearOfPavilion=Vector3.Distance(center,route[2])>3.35f;
                        if(clearOfPavilion)
                            Place(rail,center-right*(width*.5f+.18f)+Vector3.down*.12f,
                                V(postSpan+.04f,1.24f,.42f),yaw+90);
                        // Also guard the inner drop hole along the branch walkways, stopping back from the mouths
                        // and inner corners so adjacent rails meet cleanly without crossing.
                        float distAlong=(i+.5f)*postSpan;
                        bool insideInnerTrim=distAlong>trimStart*.55f&&distAlong<flat.magnitude-trimEnd*.55f;
                        bool clearOfMouths=Vector3.Distance(center,route[0])>1.35f
                            && Vector3.Distance(center,route[route.Length-1])>1.35f;
                        if(clearOfPavilion&&clearOfMouths&&insideInnerTrim)
                        {
                            var innerPos=center+right*(width*.5f+.18f);
                            Place(rail,innerPos+Vector3.down*.12f,V(postSpan+.04f,1.24f,.42f),yaw+90);
                            AddInvisibleBox("Pavilion branch inner guard",innerPos+Vector3.up*.50f,
                                V(.32f,1.25f,postSpan+.10f),yaw);
                        }
                    }
                    if(cliffside&&segment>1&&i%2==0&&(segment!=2||center.z>=20.2f))
                    {
                        Place(rock,center+right*(width*.5f+2.4f)-Vector3.up*3.7f,
                            V(4.5f,7+i%3,4.8f),yaw+i*37);
                        if(i%6==0)
                            Place(pine,center+right*(width*.5f+3.4f)+Vector3.up*1.45f,
                                V(0,4.5f,0),i*64+yaw);
                    }
                }
            }
        }

        static GameObject Prefab(string id)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{id}/{id}.prefab");
            if(!asset)throw new InvalidOperationException("Missing trial prefab "+id);
            return asset;
        }

        static GameObject Place(GameObject prefab,Vector3 origin,Vector3 dimensions,float yaw)
        {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var renderers=instance.GetComponentsInChildren<Renderer>();
            var bounds=renderers[0].bounds;
            foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            var scale=instance.transform.localScale;
            for(int i=0;i<3;i++)
                if(dimensions[i]>0)scale[i]*=dimensions[i]/bounds.size[i];
            var ratio=Vector3.Scale(scale,new Vector3(1/instance.transform.localScale.x,
                1/instance.transform.localScale.y,1/instance.transform.localScale.z));
            instance.transform.localScale=scale;
            instance.transform.rotation=Quaternion.Euler(0,yaw,0);
            instance.transform.position=origin-instance.transform.rotation*
                Vector3.Scale(ratio,new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
            foreach(var collider in instance.GetComponentsInChildren<Collider>())collider.enabled=false;
            return instance;
        }

        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        static Vector3[] Slice(Vector3[] source,int from,int to)
        {
            var result=new Vector3[to-from+1];
            Array.Copy(source,from,result,0,result.Length);
            return result;
        }

        static float Length(Vector3[] path)
        {
            float length=0;
            for(int i=1;i<path.Length;i++)length+=Vector3.Distance(path[i-1],path[i]);
            return length;
        }

        static Material MaterialAsset(string name,Color color)
        {
            string path=$"{Folder}/{name}.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material)return material;
            material=new Material(Shader.Find("Standard")){color=color};
            material.SetFloat("_Glossiness",.11f);
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        static void Strip(string name,Vector3[] path,float width,Material material,bool visible=true)
        {
            var vertices=new Vector3[path.Length*2];
            var triangles=new int[(path.Length-1)*6];
            for(int i=0;i<path.Length;i++)
            {
                var before=path[i==0?1:i]-path[i==0?0:i-1];
                var after=path[i==path.Length-1?i:i+1]-path[i==path.Length-1?i-1:i];
                var a=Vector3.Cross(Vector3.up,before).normalized;
                var b=Vector3.Cross(Vector3.up,after).normalized;
                var miter=(a+b).normalized;
                var offset=miter*(width*.5f/Mathf.Max(.5f,Vector3.Dot(miter,a)));
                vertices[i*2]=path[i]-offset;
                vertices[i*2+1]=path[i]+offset;
                if(i==path.Length-1)continue;
                int j=i*6,k=i*2;
                triangles[j]=k; triangles[j+1]=k+2; triangles[j+2]=k+1;
                triangles[j+3]=k+1; triangles[j+4]=k+2; triangles[j+5]=k+3;
            }
            string pathName=$"{Folder}/Whitebox {name}.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(pathName);
            bool exists=mesh;
            if(!exists)mesh=new Mesh { name=name };
            var uv=new Vector2[vertices.Length];
            var colors=new Color[vertices.Length];
            float distance=0;
            for(int i=0;i<path.Length;i++)
            {
                if(i>0)distance+=Vector3.Distance(path[i-1],path[i]);
                uv[i*2]=new Vector2(0,distance);
                uv[i*2+1]=new Vector2(width,distance);
                colors[i*2]=colors[i*2+1]=Color.white;
            }
            mesh.Clear();
            mesh.vertices=vertices;
            mesh.uv=uv;
            mesh.colors=colors;
            mesh.triangles=triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if(exists)EditorUtility.SetDirty(mesh);
            else AssetDatabase.CreateAsset(mesh,pathName);
            var o=new GameObject(name);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=o.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.enabled=visible;
            o.AddComponent<MeshCollider>().sharedMesh=mesh;
        }

        static void Box(string name,Vector3 center,Vector3 size,Material material,bool collision,bool visible=true)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.name=name;
            o.transform.position=center;
            o.transform.localScale=size;
            o.GetComponent<Renderer>().sharedMaterial=material;
            o.GetComponent<Renderer>().enabled=visible;
            if(!collision)UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        }

        static void Portal(string name,Vector3 center,float width,float height,Material material)
        {
            float offset=width*.5f+.48f;
            Box(name+" left",center+V(-offset,height/2,0),V(.9f,height,1.2f),material,true);
            Box(name+" right",center+V(offset,height/2,0),V(.9f,height,1.2f),material,true);
            Box(name+" lintel",center+V(0,height+.38f,0),V(width+1.9f,.76f,1.4f),material,true);
        }

        static bool CheckBothWays(string name,Vector3[] path,StringBuilder report)
        {
            bool forward=Check(name+" forward",path,report);
            var reverse=(Vector3[])path.Clone();
            Array.Reverse(reverse);
            return Check(name+" reverse",reverse,report)&&forward;
        }

        static bool Check(string name,Vector3[] path,StringBuilder report)
        {
            var probe=new GameObject("Capsule probe");
            probe.transform.position=path[0]+Vector3.up*.91f;
            var controller=probe.AddComponent<CharacterController>();
            controller.height=1.75f;
            controller.radius=.26f;
            controller.stepOffset=.26f;
            Physics.SyncTransforms();
            bool pass=true;
            for(int i=1;i<path.Length;i++)
            {
                var delta=path[i]-path[i-1];
                delta.y=0;
                int count=Mathf.CeilToInt(delta.magnitude/.12f);
                Vector3 step=delta/count+Vector3.down*.09f;
                for(int tick=0;tick<count;tick++)controller.Move(step);
                var error=probe.transform.position-path[i]-Vector3.up*.89f;
                if(error.magnitude>.6f)
                {
                    report.AppendLine($"{name}: FAIL at {i}, position {probe.transform.position}, goal {path[i]}");
                    pass=false;
                    break;
                }
            }
            if(pass)report.AppendLine($"{name}: PASS, {Length(path):F1} m");
            UnityEngine.Object.DestroyImmediate(probe);
            return pass;
        }
    }
}









