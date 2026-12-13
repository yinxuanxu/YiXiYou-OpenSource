using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;
using System.Linq;
public static class AssembleWheelCavern {
    const string PathToHall = "Assets/_Game/Models/Realms/WheelHallLit.prefab";
    static void Lamp(Transform holder, string name, Vector3 pos, Color color, float power, float range) {
        var light = new GameObject(name).AddComponent<Light>(); light.transform.SetParent(holder,false);
        light.transform.localPosition=pos; light.type=LightType.Point; light.range=range; light.color=color; light.intensity=power;
    }
    static Mesh ApproachCrag() {
        const string path="Assets/_Game/Models/Realms/WheelHallSurfaces/岸壁岩脊.asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh)return mesh;
        var vertices=new System.Collections.Generic.List<Vector3>();
        var indices=new System.Collections.Generic.List<int>();
        const int segments=36, layers=7;
        for(int j=0;j<layers;j++)for(int k=0;k<segments;k++){
            float a=k*2*Mathf.PI/segments, t=(float)j/(layers-1);
            float x=Mathf.Cos(a),z=Mathf.Sin(a),edge=1/Mathf.Max(Mathf.Abs(x),Mathf.Abs(z));
            float r=.5f*edge*(1-.48f*t*t)*(.87f+.16f*Mathf.PerlinNoise(k*.37f,j*.68f));
            vertices.Add(new Vector3(x*r,-.50f+t*(.53f+.19f*Mathf.Cos(3*a)+.16f*Mathf.PerlinNoise(k*.43f,0)),z*r));
            if(j>0){
                int b=j*segments+k,c=j*segments+(k+1)%segments;
                indices.AddRange(new[]{b-segments,b,c,c,c-segments,b-segments});
            }
        }
        vertices.Add(new Vector3(0,.23f,0));int top=vertices.Count-1;
        for(int k=0;k<segments;k++)indices.AddRange(new[]{top,(layers-1)*segments+(k+1)%segments,(layers-1)*segments+k});
        mesh=new Mesh();mesh.name="岸壁岩脊";mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,path);return mesh;
    }
    static Mesh Bedrock(Vector3 scale,string folder){
        string path=folder+"/围岩_"+Mathf.RoundToInt(scale.x*10)+"_"+Mathf.RoundToInt(scale.y*10)+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh)return mesh;
        var verts=new System.Collections.Generic.List<Vector3>();var tris=new System.Collections.Generic.List<int>();
        foreach(var normal in new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back}){
            var across=Vector3.Cross(normal,Mathf.Abs(normal.y)>.5f?Vector3.forward:Vector3.up);
            var along=Vector3.Cross(normal,across);int offset=verts.Count;
            const int n=26;
            for(int j=0;j<=n;j++)for(int i=0;i<=n;i++){
                var v=normal*.5f+across*((float)i/n-.5f)+along*((float)j/n-.5f);
                var w=Vector3.Scale(v,scale);
                float strata=Mathf.PerlinNoise(w.x*.25f+w.z*.29f+21,w.y*.67f+9);
                float grain=Mathf.PerlinNoise(w.z*.65f+w.y*.23f+10,w.x*.6f+5);
                var inner=new Vector3(Mathf.Clamp(v.x,-.32f,.32f),Mathf.Clamp(v.y,-.31f,.31f),Mathf.Clamp(v.z,-.31f,.31f));
                Vector3 local=v-inner;
                verts.Add(inner+local.normalized*(.16f+.22f*strata+.06f*grain));
                if(i<n&&j<n){int a=offset+j*(n+1)+i;tris.AddRange(new[]{a,a+1,a+n+2,a,a+n+2,a+n+1});}
            }
        }
        mesh=new Mesh();mesh.name="层理岩壳";mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
    }
    public static void Run() {
        var p=PrefabUtility.LoadPrefabContents(PathToHall);
        var shader=Shader.Find("YiXiYou/Carved Hall Surface");
        var folder="Assets/_Game/Models/Realms/WheelHallSurfaces";
        if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/_Game/Models/Realms","WheelHallSurfaces");
        foreach(var mr in p.GetComponentsInChildren<MeshRenderer>()){
            var materials=mr.sharedMaterials;
            for(int i=0;i<materials.Length;i++){
                var src=materials[i]; if(!src || src.shader==shader) continue;
                var n=src.name;
                if(n.Contains("lamp")||n.Contains("灯纸")||n.Contains("花瓣")) continue;
                var file=folder+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(file);
                if(!m){
                    m=new Material(shader);m.name=n;m.color=src.HasProperty("_Color")?src.color:Color.gray;
                    bool wood=n.Contains("lacquer")||n.Contains("elm")||n.Contains("木")||n.Contains("朱漆");
                    bool metal=n.Contains("bronze")||n.Contains("铜");
                    m.SetFloat("_Wood",wood?1:0);m.SetFloat("_Grain",wood?4:n.Contains("Cave")?.85f:2f);
                    m.SetFloat("_Metallic",metal?.55f:0);m.SetFloat("_Glossiness",metal?.54f:n.Contains("river")?.86f:.25f);
                    AssetDatabase.CreateAsset(m,file);
                }
                materials[i]=m;
            }
            mr.sharedMaterials=materials;
        }
        var old=p.transform.Find("洞殿灯光");if(old)Object.DestroyImmediate(old.gameObject);
        var rig=new GameObject("洞殿灯光").transform;rig.SetParent(p.transform,false);
        Lamp(rig,"洞顶石隙冷光",new Vector3(15,15,-8),new Color(.66f,.77f,.92f),3.5f,38);
        Lamp(rig,"西岸反光",new Vector3(19,5,9),new Color(.59f,.70f,.77f),2f,28);
        foreach(int z in new[]{-8,8}) Lamp(rig,"檐下灯",new Vector3(10,5,z),new Color(1,.78f,.52f),2.4f,13);
        foreach(int z in new[]{-7,7}) Lamp(rig,"雕壁掠光",new Vector3(-1,4,z),new Color(.97f,.82f,.63f),2.6f,11);
        PrefabUtility.SaveAsPrefabAsset(p,PathToHall);PrefabUtility.UnloadPrefabContents(p);
        var scene=EditorSceneManager.OpenScene("Assets/_Game/Scenes/Underworld_Travel.unity");
        var hall=scene.GetRootGameObjects().Single(o=>o.name=="WheelHallLit");
        foreach(var r in Object.FindObjectsOfType<MeshRenderer>()){
            var pos=r.transform.position;
            if((r.name=="地底岩顶"&&Mathf.Abs(pos.z+57)<.2f)||((r.name=="岩顶"||r.name=="侧崖")&&Mathf.Abs(pos.z+94)<.2f)){
                r.GetComponent<MeshFilter>().sharedMesh=Bedrock(r.transform.lossyScale,folder);
                r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(folder+"/Cave basalt.mat");
            }
            if(r.name=="断崖封壁"||r.name=="还阳道东岩"|| (r.name=="地底背岩"&&Mathf.Abs(r.transform.position.z+68)<.4f)){
                var stone=ApproachCrag();r.enabled=true;r.GetComponent<MeshFilter>().sharedMesh=stone;
                r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(folder+"/Cave damp shale.mat");
                foreach(var col in r.GetComponents<Collider>())if(!(col is MeshCollider))col.enabled=false;
                var mc=r.GetComponent<MeshCollider>();if(!mc)mc=r.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=stone;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Physics.SyncTransforms();
        foreach(var offset in new[]{14f,12f,10f,7f,4f,0f}) {
            var hits=Physics.RaycastAll(hall.transform.TransformPoint(new Vector3(offset,2,0)),Vector3.down,4);
            Debug.Log("HALL_FLOOR "+offset+" "+string.Join(",",hits.Select(h=>h.collider.name+"@"+h.point.y)));
        }
        Debug.Log("HALL_BOUNDS "+string.Join(" / ",hall.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.Contains("ave")).Select(r=>r.name+r.bounds)));
        var cam=new GameObject("Review camera").AddComponent<Camera>();
        var target=new RenderTexture(1280,800,24);cam.targetTexture=target;
        cam.nearClipPlane=.1f;cam.farClipPlane=140;cam.fieldOfView=58;
        for(float x=.2f;x<32;x+=.25f){
            var origin=hall.transform.TransformPoint(new Vector3(x,2f,0));
            if(!Physics.Raycast(origin,Vector3.down,out var hit,3f))throw new System.Exception("Gap at "+x);
            var foot=hit.point;
            if(Physics.CheckCapsule(foot+Vector3.up*.55f,foot+Vector3.up*1.52f,.24f,~0,QueryTriggerInteraction.Ignore))
                throw new System.Exception("Blocked at "+x+" "+hit.collider.name);
        }
        Debug.Log("HALL_APPROACH_OK");
        var dir=System.IO.Path.GetFullPath("../output/转轮殿");
        Capture(cam,target,hall.transform,new Vector3(32,5.6f,-1),new Vector3(0,5,0),dir+"/Unity_桥头看殿.png");
        foreach(var pixel in new[]{new Vector2(.09f,.61f),new Vector2(.88f,.81f),new Vector2(.1f,.47f)}){
            var ray=cam.ViewportPointToRay(pixel);if(Physics.Raycast(ray,out var h,100)) Debug.Log("HALL_EDGE "+h.collider.name+" "+h.transform.position+" "+h.transform.lossyScale);
        }
        Capture(cam,target,hall.transform,new Vector3(1.1f,3.1f,5.6f),new Vector3(-2.4f,3.23f,11.8f),dir+"/Unity_侧廊石刻.png");
        Capture(cam,target,hall.transform,new Vector3(6.9f,3.3f,-1.7f),new Vector3(-3,3.9f,0),dir+"/Unity_入殿看轮.png");
    }
    static void Capture(Camera c,RenderTexture rt,Transform origin,Vector3 eye,Vector3 at,string file) {
        c.transform.position=origin.TransformPoint(eye);c.transform.LookAt(origin.TransformPoint(at));c.Render();
        RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();File.WriteAllBytes(file,tex.EncodeToPNG());
        RenderTexture.active=null;Object.DestroyImmediate(tex);
    }
}
