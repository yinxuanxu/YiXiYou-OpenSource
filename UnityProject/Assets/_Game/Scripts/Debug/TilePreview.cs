using System.IO;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>石板预览：造一段 24m 的坡面，拍近景供验收。</summary>
    public class TilePreview : MonoBehaviour
    {
        public string outPath = "./_concept/tile_preview.png";
        Camera cam; RenderTexture rt; Texture2D tex;
        TileFieldRenderer field;
        int frame;

        void Start()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));

            // 天空与光
            RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.58f);
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sunGo.transform.rotation = Quaternion.Euler(52f, -38f, 0f);

            // 石板场
            var field = new GameObject("TileField").AddComponent<TileFieldRenderer>();
            this.field = field;
            field.yStart = 4f;
            field.yEnd = 26f;
            field.Build();

            // 底板：用两点定位，保证和石板的斜率完全一致
            float k = Mathf.Tan(13f * Mathf.Deg2Rad);
            Vector3 p0 = new Vector3(0f, 4f * k, 4f);
            Vector3 p1 = new Vector3(0f, 26f * k, 26f);
            Vector3 dir = (p1 - p0).normalized;
            Vector3 nrm = Vector3.Cross(Vector3.right, dir).normalized;   // 斜面法线
            var bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "Bed";
            bed.transform.position = (p0 + p1) * 0.5f - nrm * 0.25f;
            bed.transform.rotation = Quaternion.LookRotation(dir, nrm);
            bed.transform.localScale = new Vector3(5.4f, 0.5f, (p1 - p0).magnitude);
            Destroy(bed.GetComponent<Collider>());
            var mr = bed.GetComponent<MeshRenderer>();
            mr.sharedMaterial = RuntimeMaterials.Create(new Color(0.13f, 0.12f, 0.11f), 0.15f, 0f);

            // 相机：贴近路面的 3/4 视角
            cam = new GameObject("PreviewCam").AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.transform.position = new Vector3(2.4f, 6.6f, 9.0f);
            cam.transform.LookAt(new Vector3(0f, 4.2f, 18f));

            rt = new RenderTexture(1000, 640, 24);
            tex = new Texture2D(1000, 640, TextureFormat.RGB24, false);
        }

        void Update()
        {
            frame++;
            if (frame < 4) return;

            if (field != null) field.DrawNow();   // 必须在 Render 之前提交实例
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1000, 640), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Debug.Log("[TilePreview] 截图 " + outPath);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
