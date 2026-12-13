using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Zaomeng
{
    internal static class FirstHeavenStonework
    {
        const string GeneratedRoot = "Assets/_Game/Generated";
        const string Folder = GeneratedRoot + "/FirstHeavenStonework";
        const string MaterialPath = GeneratedRoot + "/RouteMats/M_WeatheredStone.mat";

        internal static void Place(Transform parent, string name, Vector3 position, Vector3 size,
            Quaternion rotation, float bevel)
        {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.transform.SetPositionAndRotation(position, rotation);
            piece.AddComponent<BoxCollider>().size = size;
            piece.AddComponent<MeshFilter>().sharedMesh = GetMesh(size, bevel);
            piece.AddComponent<MeshRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>(MaterialPath)
                ?? AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        }

        static Mesh GetMesh(Vector3 size, float bevel)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(GeneratedRoot, "FirstHeavenStonework");
            string path = $"{Folder}/Stone_{Mm(size.x)}_{Mm(size.y)}_{Mm(size.z)}_{Mm(bevel)}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
                return mesh;

            var vertices = new List<Vector3>(216);
            var uv = new List<Vector2>(216);
            var indices = new List<int>(324);
            var half = size * .5f;
            var inset = half - Vector3.one * bevel;
            AddFace(Vector3.right, Vector3.up, Vector3.forward);
            AddFace(Vector3.left, Vector3.up, Vector3.back);
            AddFace(Vector3.up, Vector3.forward, Vector3.right);
            AddFace(Vector3.down, Vector3.forward, Vector3.left);
            AddFace(Vector3.forward, Vector3.right, Vector3.up);
            AddFace(Vector3.back, Vector3.right, Vector3.down);

            mesh = new Mesh { name = "Chamfered stone" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;

            void AddFace(Vector3 normal, Vector3 u, Vector3 v)
            {
                var origin = Vector3.Scale(half, normal);
                var uGrid = Grid(Vector3.Dot(half, Abs(u)), bevel);
                var vGrid = Grid(Vector3.Dot(half, Abs(v)), bevel);
                for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                {
                    int first = vertices.Count;
                    AddPoint(uGrid[x], vGrid[y]);
                    AddPoint(uGrid[x + 1], vGrid[y]);
                    AddPoint(uGrid[x + 1], vGrid[y + 1]);
                    AddPoint(uGrid[x], vGrid[y + 1]);
                    indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }

                void AddPoint(float x, float y)
                {
                    var point = origin + u * x + v * y;
                    var core = new Vector3(Mathf.Clamp(point.x, -inset.x, inset.x),
                        Mathf.Clamp(point.y, -inset.y, inset.y), Mathf.Clamp(point.z, -inset.z, inset.z));
                    var corner = point - core;
                    var lengths = Abs(corner);
                    vertices.Add(core + corner * (bevel / (lengths.x + lengths.y + lengths.z)));
                    uv.Add(new Vector2(x, y));
                }
            }
        }

        static float[] Grid(float half, float bevel) => new[] { -half, -half + bevel, half - bevel, half };
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        static int Mm(float value) => Mathf.RoundToInt(value * 1000);
    }
}
