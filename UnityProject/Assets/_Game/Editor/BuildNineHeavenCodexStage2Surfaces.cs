using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Stone = Zaomeng.EditorTools.BuildNineHeavenTier9CodexStonework;

namespace Zaomeng.EditorTools
{
    internal static class BuildNineHeavenCodexStage2Surfaces
    {
        readonly struct Vertex
        {
            internal readonly Vector3 p;
            internal readonly Vector2 uv;
            internal Vertex(Vector3 p,Vector2 uv) { this.p=p; this.uv=uv; }
            internal static Vertex Lerp(Vertex a,Vertex b,float t) =>
                new Vertex(Vector3.LerpUnclamped(a.p,b.p,t),Vector2.LerpUnclamped(a.uv,b.uv,t));
        }

        internal static void InterfaceStones(int tier,string meshes,Material carved)
        {
            var walk = GameObject.Find("Trial Main");
            var filter = walk.GetComponent<MeshFilter>();
            var render = walk.GetComponent<MeshRenderer>();
            var mesh = filter.sharedMesh;
            var positions = mesh.vertices;
            var uv = mesh.uv;
            var src = new List<int[]>();
            for (int i=0;i<mesh.subMeshCount;i++) src.Add(mesh.GetTriangles(i));
            var result = NewLists(src.Count+1);
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            float enter=mesh.bounds.min.z+8, leave=mesh.bounds.max.z-8;
            float half=.35f;
            for (int sub=0;sub<src.Count;sub++)
            {
                var tris=src[sub];
                for (int i=0;i<tris.Length;i+=3)
                {
                    var polygon=Triangle(tris,i,positions,uv);
                    Emit(Clip(polygon,2,enter-half,false),sub,points,uvs,result);
                    Emit(Clip(Clip(polygon,2,enter-half,true),2,enter+half,false),src.Count,points,uvs,result);
                    var middle=Clip(polygon,2,enter+half,true);
                    Emit(Clip(middle,2,leave-half,false),sub,points,uvs,result);
                    Emit(Clip(Clip(middle,2,leave-half,true),2,leave+half,false),src.Count,points,uvs,result);
                    Emit(Clip(middle,2,leave+half,true),sub,points,uvs,result);
                }
            }

            // The strip is cut into the render mesh. The untouched continuous collision mesh is flush.
            filter.sharedMesh=Store($"T{tier}_SeamedSurface",meshes,points,uvs,result);
            render.sharedMaterials=render.sharedMaterials.Concat(new[] {carved}).ToArray();
        }

        internal static void CutRails(int tier,string meshes,Rect area,string label)
        {
            int index=0;
            foreach (var collider in Object.FindObjectsOfType<MeshCollider>())
            {
                var go=collider.gameObject;
                if (!go.name.Contains("Rails") && !go.name.Contains("StoneRail") &&
                    !go.name.Contains("RedwoodRail") && !go.name.Contains("StonePostFoot") && !go.name.Contains("Balustrade_")) continue;
                var bounds=collider.bounds;
                if (area.xMax<=bounds.min.x || area.xMin>=bounds.max.x ||
                    area.yMax<=bounds.min.z || area.yMin>=bounds.max.z) continue;
                var mesh=collider.sharedMesh;
                var p=mesh.vertices;
                var uv=mesh.uv;
                var points=new List<Vector3>();
                var uvs=new List<Vector2>();
                var result=NewLists(mesh.subMeshCount);
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    var tris=mesh.GetTriangles(sub);
                    for(int i=0;i<tris.Length;i+=3)
                    {
                        var polygon=Triangle(tris,i,p,uv);
                        Emit(Clip(polygon,0,area.xMin,false),sub,points,uvs,result);
                        polygon=Clip(polygon,0,area.xMin,true);
                        Emit(Clip(polygon,0,area.xMax,true),sub,points,uvs,result);
                        polygon=Clip(polygon,0,area.xMax,false);
                        Emit(Clip(polygon,2,area.yMin,false),sub,points,uvs,result);
                        Emit(Clip(polygon,2,area.yMax,true),sub,points,uvs,result);
                    }
                }
                Mesh cut=Store($"T{tier}_{label}_Rail_{index++:00}",meshes,points,uvs,result);
                go.GetComponent<MeshFilter>().sharedMesh=cut;
                collider.sharedMesh=cut.vertexCount==0?null:cut;
            }
        }

        static List<int>[] NewLists(int count) =>
            Enumerable.Range(0,count).Select(i=>new List<int>()).ToArray();

        static List<Vertex> Triangle(int[] tris,int start,Vector3[] p,Vector2[] uv) =>
            new List<Vertex> {
                new Vertex(p[tris[start]],uv[tris[start]]),
                new Vertex(p[tris[start+1]],uv[tris[start+1]]),
                new Vertex(p[tris[start+2]],uv[tris[start+2]]) };

        static List<Vertex> Clip(List<Vertex> polygon,int axis,float limit,bool above)
        {
            var output=new List<Vertex>(polygon.Count+1);
            if (polygon.Count==0) return output;
            Vertex previous=polygon[polygon.Count-1];
            foreach (Vertex next in polygon)
            {
                float a=previous.p[axis]-limit, b=next.p[axis]-limit;
                bool inA=above?a>=0:a<=0, inB=above?b>=0:b<=0;
                if (inA!=inB) output.Add(Vertex.Lerp(previous,next,a/(a-b)));
                if (inB) output.Add(next);
                previous=next;
            }
            return output;
        }

        static void Emit(List<Vertex> polygon,int slot,List<Vector3> points,List<Vector2> uv,List<int>[] result)
        {
            if(polygon.Count<3) return;
            int n=points.Count;
            foreach(var vertex in polygon) { points.Add(vertex.p); uv.Add(vertex.uv); }
            for(int i=1;i<polygon.Count-1;i++)
            {
                if(Vector3.Cross(polygon[i].p-polygon[0].p,polygon[i+1].p-polygon[0].p).sqrMagnitude<1e-12f) continue;
                result[slot].Add(n);
                result[slot].Add(n+i);
                result[slot].Add(n+i+1);
            }
        }

        static Mesh Store(string name,string folder,List<Vector3> points,List<Vector2> uv,List<int>[] sub)
        {
            var mesh=new Mesh {name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.subMeshCount=sub.Length;
            for(int i=0;i<sub.Length;i++) mesh.SetTriangles(sub[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return Stone.SaveMesh(mesh,folder+"/"+name+".asset");
        }
    }
}
