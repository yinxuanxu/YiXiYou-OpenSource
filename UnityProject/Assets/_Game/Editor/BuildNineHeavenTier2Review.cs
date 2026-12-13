using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier2Review
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string Root = Kit + "/Tier2";

        [MenuItem("Zaomeng/NineHeaven/Build Tier 2 Realism Candidate")]
        public static void Run()
        {
            string Pick(string name) => $"{Root}/{name}/{name}.fbx";
            var bridgePrefab = BuildNineHeavenTier1Review.ImportPart(Pick("T2_StoneBridge"));
            var gatePrefab = BuildNineHeavenTier1Review.ImportPart(Pick("T2_CliffGate"));
            var karst = BuildNineHeavenTier1Review.ImportPart(Pick("T2_KarstPier"));
            var stele = BuildNineHeavenTier1Review.ImportPart(Pick("T2_MossStele"));
            var slabs = AssetDatabase.LoadAssetAtPath<GameObject>(
                Kit + "/Tier1/T1_12_LandingSlab/T1_12_LandingSlab.prefab");
            var treads = AssetDatabase.LoadAssetAtPath<GameObject>(
                Kit + "/Tier1/T1_11_StoneTread/T1_11_StoneTread.prefab");

            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bridge=Place(bridgePrefab, new Vector3(0,-5.8f,20), new Vector3(12,6.2f,5.9f),90);
            var bm=Solid(bridge);
            Physics.SyncTransforms();
            var bound=Bounds(bridge);
            var samples=new float[25];
            for(int i=0;i<samples.Length;i++)
            {
                float z=Mathf.Lerp(bound.min.z+.13f,bound.max.z-.13f,i/(samples.Length-1f));
                var ray=new Ray(new Vector3(0,bound.max.y+1,z),Vector3.down);
                samples[i]=bm.Select(c=>c.Raycast(ray,out var hit,15)?hit.point.y:float.NegativeInfinity).Max();
            }
            if(samples.Any(float.IsNegativeInfinity)) throw new Exception("Bridge deck has a centerline opening");
            float deck=samples.Max()+.045f;
            float span=bound.size.z;
            int pavingRows=Mathf.CeilToInt(span/.52f);
            float pavingLength=span/pavingRows;
            for(int row=0;row<pavingRows;row++)
            {
                float z=bound.min.z+(row+.5f)*pavingLength;
                for(int side=-1;side<=1;side+=2)
                    Place(slabs,new Vector3(side*.95f,deck-.24f,z),
                        new Vector3(1.9f,.24f,pavingLength+.003f),(row%2)*180);
            }
            for(int leg=0;leg<2;leg++)
            {
                float edge=leg==0?bound.min.z:bound.max.z;
                float sign=leg==0?-1:1;
                for(int row=0;row<23;row++)
                {
                    float z=edge+sign*(.26f+.52f*row);
                    float height=deck-Mathf.Max(0,row-10)*.14f;
                    var prefab=row<=10?slabs:treads;
                    float thickness=row<=10?.22f:.45f;
                    for(int side=-1;side<=1;side+=2)
                        Place(prefab,new Vector3(side*1.40f,height-thickness,z),new Vector3(2.8f,thickness,.522f),sign<0?0:180);
                    Floor(new Vector3(0,height,z),new Vector3(5.6f,.45f,.524f));
                }
            }
            // Walking surface bridges individual paver seams, while the visible span carries the route.
            Floor(new Vector3(0,deck,bound.center.z),new Vector3(3.8f,.24f,span+.012f));
            const float trailX=8.4f;
            const float trailStart=9.5f;
            const int trailRows=49;
            for(int row=0;row<trailRows;row++)
            {
                float z=trailStart+row*.52f;
                float height=deck+(Mathf.Clamp(row-6,0,14)+Mathf.Clamp(row-25,0,14))*.14f;
                for(int lane=-1;lane<=1;lane+=2)
                    Place(row<7||row>39?slabs:treads,new Vector3(trailX+lane*1.18f,height-.34f,z),
                        new Vector3(2.36f,.34f,.523f),(row+lane)%2*180);
                Floor(new Vector3(trailX,height,z),new Vector3(4.72f,.45f,.524f));
                if(row%4==0)
                {
                    Place(karst,new Vector3(8.9f,height-7.2f,z),new Vector3(7.6f,7.05f,4.2f),row*29);
                    Place(karst,new Vector3(14.9f,height-8.5f,z),new Vector3(8.2f,18f+row%7,7f),row*47);
                }
            }
            for(int row=0;row<11;row++)
            {
                float x=2.85f+row*.57f;
                Place(slabs,new Vector3(x,deck-.22f,11.62f),new Vector3(.575f,.22f,3.62f),90);
                Floor(new Vector3(x,deck,11.62f),new Vector3(.575f,.4f,3.62f));
            }
            Solid(Place(gatePrefab,new Vector3(trailX,deck+3.92f,33),new Vector3(8f,6.5f,0),180));
            Place(stele,new Vector3(trailX-1.83f,deck+1.96f,20.8f),Vector3.zero,24);
            Place(stele,new Vector3(3,deck,31.5f),Vector3.zero,-30);
            for(int row=0;row<9;row++)
            {
                float z=27.6f+.52f*row;
                for(int col=0;col<4;col++)
                    Place(slabs,new Vector3(3.1f+col*.53f,deck-.22f,z),new Vector3(.54f,.22f,.525f),90);
                Floor(new Vector3(3.89f,deck,z),new Vector3(2.14f,.4f,.524f));
            }
            for(int i=0;i<12;i++)
            {
                float z=8+i*3.2f;
                if(z>15&&z<25)continue;
                Place(karst,new Vector3(-4.8f,deck-7,z),new Vector3(5.6f,9+i%3*2,5.4f),i*41);
                Place(karst,new Vector3(4.65f,deck-8,z),new Vector3(5.3f,6.7f,5.4f),i*39);
            }
            for(int i=0;i<17;i++)
            {
                float side=i%3==0?-1:1;
                Place(karst,new Vector3(side*(10+i*2.1f),deck-15+(i%4)*3,12+(i%5)*12),
                    new Vector3(5+i%3*2,16+i%6*3,7+i%3*2),i*33);
            }
            var sky=AssetDatabase.LoadAssetAtPath<Material>(Kit+"/Tier1/CloudSea.mat");
            for(int i=0;sky && i<5;i++)
            {
                var plane=GameObject.CreatePrimitive(PrimitiveType.Plane);plane.name="Cloud layer";
                UnityEngine.Object.DestroyImmediate(plane.GetComponent<Collider>());
                plane.GetComponent<Renderer>().sharedMaterial=sky;
                plane.transform.position=new Vector3(4,deck-3-i*1.5f,28);
                plane.transform.localScale=new Vector3(24,1,24);
            }
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.68f,.74f,.83f);
            RenderSettings.ambientEquatorColor=new Color(.52f,.55f,.56f);
            RenderSettings.ambientGroundColor=new Color(.29f,.27f,.24f);
            RenderSettings.fog=true;RenderSettings.fogDensity=.016f;
            RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.77f,.81f,.84f);
            var sunlight=new GameObject("Cliff sunlight").AddComponent<Light>();sunlight.type=LightType.Directional;
            sunlight.color=new Color(1f,.95f,.86f);sunlight.intensity=1.3f;
            sunlight.shadows=LightShadows.Soft;sunlight.transform.rotation=Quaternion.Euler(36,-46,0);
            const string skyPath=Root+"/Tier2Sky.mat";
            var skyMaterial=AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            var overcast=Shader.Find("Zaomeng/NineHeaven/Tier2 Overcast");
            if(!overcast)throw new Exception("Tier 2 sky shader is missing");
            if(!skyMaterial)
            {
                skyMaterial=new Material(overcast);
                AssetDatabase.CreateAsset(skyMaterial,skyPath);
            }
            skyMaterial.shader=overcast;
            EditorUtility.SetDirty(skyMaterial);
            RenderSettings.skybox=skyMaterial;
            RenderSettings.sun=sunlight;
            var camera=new GameObject("Route review camera").AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.Skybox;camera.backgroundColor=RenderSettings.fogColor;
            camera.fieldOfView=57;camera.farClipPlane=180;
            camera.transform.position=new Vector3(-1,deck+1.7f,12);camera.transform.LookAt(new Vector3(.5f,deck+2.1f,29));
            EditorSceneManager.SaveScene(scene,Root+"/Tier2_RealismCandidate.unity");AssetDatabase.SaveAssets();
            string output=Path.GetFullPath("../output/九重天写实概念/第二重实机收口");Directory.CreateDirectory(output);
            BuildNineHeavenTier1Review.Capture(camera,output,"01_上桥",new Vector3(-1,deck+1.7f,12),new Vector3(.5f,deck+2.1f,29));
            BuildNineHeavenTier1Review.Capture(camera,output,"02_崖外望桥",new Vector3(13,deck+1,7),new Vector3(0,deck-1.4f,20));
            BuildNineHeavenTier1Review.Capture(camera,output,"03_门前回望",new Vector3(2,deck+1.8f,33),new Vector3(0,deck+1,17));
            BuildNineHeavenTier1Review.Capture(camera,output,"00_贴崖望门",
                new Vector3(8.0f,deck+1.68f,10.0f),new Vector3(4.9f,deck+3.5f,29));
            Physics.SyncTransforms();
            var walker=new GameObject("Traversal probe");walker.transform.position=new Vector3(0,deck+.93f,11.6f);
            var cc=walker.AddComponent<CharacterController>();cc.height=1.75f;cc.radius=.26f;cc.stepOffset=.25f;
            Physics.SyncTransforms();
            for(int i=0;i<530;i++)cc.Move(new Vector3(0,-.026f,.04f));
            var end=walker.transform.position;
            for(int i=0;i<530;i++)cc.Move(new Vector3(0,-.026f,-.04f));
            var ret=walker.transform.position;
            bool ok=end.z>32.5f&&ret.y>deck+.45f&&Mathf.Abs(ret.z-11.6f)<.15f;
            File.WriteAllText(Path.Combine(output,"往返验收.txt"),$"Deck {deck:F3}\nForward {end}\nReturn {ret}\nNo jump pass = {ok}\n");
            walker.transform.position=new Vector3(trailX,deck+.93f,11.6f);
            Physics.SyncTransforms();
            for(int i=0;i<545;i++)cc.Move(new Vector3(0,-.026f,.04f));
            var trailEnd=walker.transform.position;
            for(int i=0;i<545;i++)cc.Move(new Vector3(0,-.026f,-.04f));
            var trailBack=walker.transform.position;
            bool trailOk=trailEnd.z>33.1f&&trailEnd.y>deck+4.6f&&Mathf.Abs(trailBack.z-11.6f)<.15f;
            File.AppendAllText(Path.Combine(output,"往返验收.txt"),
                $"Cliff trail forward {trailEnd}\nCliff trail return {trailBack}\nCliff trail no jump pass = {trailOk}\n");
            if(!ok||!trailOk)throw new Exception("Tier 2 traversal failed");
        }

        static void Floor(Vector3 top,Vector3 size)
        {
            var o=new GameObject("Continuous walking surface");
            o.transform.position=top-Vector3.up*(size.y*.5f);
            o.AddComponent<BoxCollider>().size=size;
        }
        static MeshCollider[] Solid(GameObject o) => o.GetComponentsInChildren<MeshFilter>().Select(m =>
        {
            var c=m.gameObject.AddComponent<MeshCollider>();c.sharedMesh=m.sharedMesh;return c;
        }).ToArray();
        static Bounds Bounds(GameObject o)
        {
            var all=o.GetComponentsInChildren<Renderer>();var b=all[0].bounds;
            foreach(var r in all)b.Encapsulate(r.bounds);
            return b;
        }
        static GameObject Place(GameObject asset,Vector3 at,Vector3 dimensions,float yaw=0)
        {
            var o=(GameObject)PrefabUtility.InstantiatePrefab(asset);var b=Bounds(o);
            var scale=Vector3.one;
            for(int i=0;i<3;i++) if(dimensions[i]>0)scale[i]=dimensions[i]/b.size[i];
            o.transform.localScale=scale;o.transform.rotation=Quaternion.Euler(0,yaw,0);
            o.transform.position=at-o.transform.rotation*Vector3.Scale(scale,new Vector3(b.center.x,b.min.y,b.center.z));
            return o;
        }
    }
}
