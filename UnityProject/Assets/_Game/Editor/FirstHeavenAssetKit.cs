using System;
using UnityEditor;
using UnityEngine;

namespace Zaomeng
{
    internal static class FirstHeavenAssetKit
    {
        const string Root = "Assets/_Game/Generated";
        const string Folder = Root + "/FirstHeavenAssetKit";

        [MenuItem("Tools/Nine Heavens/Build First Heaven Stone Asset Kit")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(Root, "FirstHeavenAssetKit");

            Save("T1-01_Tread_050", root => Tread(root, .50f));
            Save("T1-01_Tread_055", root => Tread(root, .55f));
            Save("T1-01_Tread_100", root => Tread(root, 1f));
            Save("T1-01_Paving_120x080", root =>
                Stone(root, "Paving slab", new Vector3(0, -.11f, 0), new Vector3(1.2f, .22f, .8f), .022f));
            Save("T1-01_Railing_Post", Post);
            Save("T1-01_Railing_Standard", root => Rail(root, 2f));
            Save("T1-01_Railing_Short", root => Rail(root, 1f));
            Save("T1-09_Stone_Threshold", Threshold);
            AssetDatabase.SaveAssets();
            Debug.Log("[FirstHeavenKit] Saved and verified eight prefabs.");
        }

        static void Tread(Transform root, float depth)
        {
            // Origin is the center of the front tread edge, on the walking surface.
            Stone(root, "Tread", new Vector3(0, -.3f, depth * .5f), new Vector3(5.6f, .6f, depth), .025f);
        }

        static void Post(Transform root)
        {
            Stone(root, "Foot", new Vector3(0, .09f, 0), new Vector3(.36f, .18f, .36f));
            Stone(root, "Shaft", new Vector3(0, .585f, 0), new Vector3(.28f, .81f, .28f));
            Stone(root, "Capital", new Vector3(0, 1.045f, 0), new Vector3(.34f, .11f, .34f));
        }

        static void Rail(Transform root, float span)
        {
            // Post center to post center along X. Posts are placed independently.
            Stone(root, "Recessed panel", new Vector3(span * .5f, .52f, 0),
                new Vector3(span - .26f, .62f, .16f), .018f);
            Stone(root, "Top rail", new Vector3(span * .5f, .84f, 0),
                new Vector3(span - .26f, .12f, .23f), .018f);
            Stone(root, "Bottom rail", new Vector3(span * .5f, .20f, 0),
                new Vector3(span - .26f, .12f, .23f), .018f);
        }

        static void Threshold(Transform root)
        {
            // Provisional 5 m clear opening, measured between the inner faces of the sockets.
            foreach (float x in new[] { -3.10f, 3.10f })
            {
                Stone(root, "Column socket", new Vector3(x, .22f, 0), new Vector3(1.20f, .44f, 1.32f), .045f);
                Stone(root, "Column", new Vector3(x, 2.15f, 0), new Vector3(.74f, 3.42f, .76f), .04f);
                Stone(root, "Column capital", new Vector3(x, 3.86f, 0), new Vector3(.97f, .26f, .94f), .035f);
            }
            Stone(root, "Lintel", new Vector3(0, 4.16f, 0), new Vector3(7.36f, .48f, .85f), .04f);
            Stone(root, "Lintel cap", new Vector3(0, 4.47f, 0), new Vector3(7.56f, .17f, 1.04f), .035f);
        }

        static void Stone(Transform root, string name, Vector3 center, Vector3 size, float bevel = .024f)
        {
            FirstHeavenStonework.Place(root, name, center, size, Quaternion.identity, bevel);
        }

        static void Save(string name, Action<Transform> assemble)
        {
            var root = new GameObject(name);
            try
            {
                assemble(root.transform);
                string path = $"{Folder}/{name}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved || prefab == null)
                    throw new InvalidOperationException("Failed to save " + path);
                foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.sharedMesh == null || !AssetDatabase.Contains(filter.sharedMesh) ||
                        filter.GetComponent<BoxCollider>() == null)
                        throw new InvalidOperationException("Missing mesh asset or collider in " + path);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
