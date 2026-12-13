using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng
{
    // The source body uses Blender's preserve-volume armature deformation.
    [DefaultExecutionOrder(180)]
    public sealed class WukongVolumeSkin : MonoBehaviour
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex {
            public Vector3 position, normal;
            public Vector4 tangent;
            public int a,b,c,d;
            public Vector4 weights;
        }
        struct Bone { public Quaternion real; public Vector4 dual, scale; }
        SkinnedMeshRenderer original;
        MeshRenderer surface;
        Mesh mesh;
        ComputeShader shader;
        ComputeBuffer vertices, palette;
        GraphicsBuffer output;
        Transform[] bones;
        Matrix4x4[] bind;
        Bone[] matrices;
        int kernel, groups;

        public static void Attach(GameObject root)
        {
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(skin.name.StartsWith("猴哥 · v1.0"))
                    skin.gameObject.AddComponent<WukongVolumeSkin>().Initialize(skin);
        }

        void Initialize(SkinnedMeshRenderer skin)
        {
            original=skin;
            var src=skin.sharedMesh;
            var program=Resources.Load<ComputeShader>("WukongVolume");
            if(!program || !SystemInfo.supportsComputeShaders || !src.isReadable) return;
            var p=src.vertices;var n=src.normals;var t=src.tangents;var w=src.boneWeights;
            if(n.Length!=p.Length || t.Length!=p.Length || w.Length!=p.Length) return;
            bones=skin.bones;bind=src.bindposes;matrices=new Bone[bones.Length];
            var data=new Vertex[p.Length];
            for(int i=0;i<p.Length;i++){
                var v=w[i];
                data[i]=new Vertex{position=p[i],normal=n[i],tangent=t[i],a=v.boneIndex0,b=v.boneIndex1,c=v.boneIndex2,d=v.boneIndex3,
                    weights=new Vector4(v.weight0,v.weight1,v.weight2,v.weight3)};
            }
            mesh=new Mesh{name=src.name+" Volume",indexFormat=src.indexFormat};
            mesh.vertexBufferTarget|=GraphicsBuffer.Target.Raw;
            mesh.vertices=p;mesh.normals=n;mesh.tangents=t;mesh.uv=src.uv;mesh.subMeshCount=src.subMeshCount;
            for(int i=0;i<src.subMeshCount;i++) mesh.SetTriangles(src.GetTriangles(i),i,false);
            mesh.bounds=new Bounds(src.bounds.center,src.bounds.size*4);
            mesh.UploadMeshData(false);
            var go=new GameObject("Preserve Volume Surface");go.layer=gameObject.layer;
            go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            surface=go.AddComponent<MeshRenderer>();surface.sharedMaterials=skin.sharedMaterials;
            surface.shadowCastingMode=skin.shadowCastingMode;surface.receiveShadows=skin.receiveShadows;
            shader=Instantiate(program);kernel=shader.FindKernel("Skin");groups=(p.Length+63)/64;
            vertices=new ComputeBuffer(p.Length,Marshal.SizeOf<Vertex>());vertices.SetData(data);
            palette=new ComputeBuffer(bones.Length,48);
            output=mesh.GetVertexBuffer(0);
            shader.SetBuffer(kernel,"vertices",vertices);shader.SetBuffer(kernel,"palette",palette);shader.SetBuffer(kernel,"positions",output);
            shader.SetInt("count",p.Length);
            Configure("pos",VertexAttribute.Position);Configure("norm",VertexAttribute.Normal);Configure("tan",VertexAttribute.Tangent);
            skin.forceRenderingOff=true;
            skin.updateWhenOffscreen=false;
            LateUpdate();
        }
        void Configure(string prefix, VertexAttribute a){
            shader.SetInt(prefix+"Stride",mesh.GetVertexBufferStride(mesh.GetVertexAttributeStream(a)));
            shader.SetInt(prefix+"Offset",mesh.GetVertexAttributeOffset(a));
        }
        void LateUpdate(){
            if(!shader || !surface || !original || bones == null || bind == null || matrices == null || palette == null)return;
            surface.enabled=original.enabled;
            if(!surface.enabled || surface.forceRenderingOff)return;
            var inv=transform.worldToLocalMatrix;
            for(int i=0;i<bones.Length;i++){
                var m=inv*bones[i].localToWorldMatrix*bind[i];
                var q=m.rotation;
                var d=new Quaternion(m.m03,m.m13,m.m23,0)*q;
                matrices[i]=new Bone{real=q,dual=new Vector4(d.x,d.y,d.z,d.w)*.5f,scale=m.lossyScale};
            }
            palette.SetData(matrices);shader.Dispatch(kernel,groups,1,1);
        }
        void OnDestroy(){
            output?.Dispose();vertices?.Release();palette?.Release();
            if(mesh)Destroy(mesh);if(shader)Destroy(shader);
            if(surface)Destroy(surface.gameObject);
            if(original)original.forceRenderingOff=false;
        }
    }
}
