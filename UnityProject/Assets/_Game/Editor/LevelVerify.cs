using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Linq;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 关卡拉长后的自检：直接在已构建好的场景上读数据 + 沿路射线查空洞 + 拍一张全景，
    /// 不重建场景（不会破坏战斗布置）。
    /// </summary>
    public static class LevelVerify
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string OutPng = "./_concept/sky/level_long.png";

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Physics.SyncTransforms();

            Debug.Log("[LevelVerify] === LevelLayout ===");
            Debug.Log("[LevelVerify] LengthScale=" + LevelLayout.LengthScale +
                      "  每重=" + LevelLayout.TierLength.ToString("F2") + "m" +
                      "  起点z=" + LevelLayout.MeshStartZ.ToString("F1") +
                      "  天阶终点z=" + LevelLayout.StairEndZ.ToString("F1") +
                      "  Boss z=" + LevelLayout.ArenaZ.ToString("F1") +
                      "  坡度=" + LevelLayout.SlopeDeg.ToString("F2") + "°" +
                      "  Y缩放=" + LevelLayout.MeshScaleY.ToString("F3") +
                      "  终点高度=" + LevelLayout.Y(LevelLayout.StairEndZ).ToString("F2") +
                      "  Boss台面=" + LevelLayout.TopY.ToString("F2"));

            var mesh = GameObject.Find("NineHeavenMesh");
            Debug.Log("[LevelVerify] NineHeavenMesh scale=" + (mesh != null ? mesh.transform.localScale.ToString() : "NULL"));

            var player = GameObject.Find("Player");
            Debug.Log("[LevelVerify] Player spawn=" + (player != null ? player.transform.position.ToString() : "NULL"));

            var arena = GameObject.Find("BossArenaCollider");
            Debug.Log("[LevelVerify] BossArenaCollider=" + (arena != null ? arena.transform.position.ToString() : "NULL"));

            var cp = Object.FindObjectOfType<CheckpointManager>();
            Debug.Log("[LevelVerify] 检查点数=" + (cp != null ? cp.zMarks.Length : 0) +
                      (cp != null && cp.zMarks.Length > 0 ? "  首=" + cp.zMarks[0].ToString("F1") +
                       "  末=" + cp.zMarks[cp.zMarks.Length - 1].ToString("F1") : ""));

            var sky = Object.FindObjectOfType<RealmSky>();
            Debug.Log("[LevelVerify] RealmSky=" + (sky != null ? "OK, preview=" + sky.previewTier : "NULL"));

            var mobs = Object.FindObjectsOfType<TravelEnemyAI>()
                .Where(a => !a.isBoss).OrderBy(a => a.transform.position.z).ToArray();
            Debug.Log("[LevelVerify] 小怪数=" + mobs.Length);
            foreach (var m in mobs)
                Debug.Log("[LevelVerify]   " + m.displayName + " z=" + m.transform.position.z.ToString("F1") +
                          " y=" + m.transform.position.y.ToString("F2") +
                          " 第" + (LevelLayout.TierAt(m.transform.position.z) + 1) + "重");

            // 沿路向下打射线，确认拉长后隐形坡道连续、没有空洞
            int holes = 0, samples = 0;
            for (float z = LevelLayout.MeshStartZ + 6f; z <= LevelLayout.StairEndZ - 2f; z += 10f)
            {
                float expect = LevelLayout.Y(z);
                samples++;
                if (!Physics.Raycast(new Vector3(0f, expect + 25f, z), Vector3.down,
                                     out RaycastHit hit, 70f, ~0, QueryTriggerInteraction.Ignore))
                {
                    holes++;
                    Debug.LogWarning("[LevelVerify] 地面空洞 z=" + z.ToString("F1"));
                }
                else if (Mathf.Abs(hit.point.y - expect) > 1.6f)
                {
                    Debug.LogWarning("[LevelVerify] 地面偏差 z=" + z.ToString("F1") +
                                     " gap=" + (hit.point.y - expect).ToString("F2"));
                }
            }
            Debug.Log("[LevelVerify] 地面采样 " + samples + " 点，空洞 " + holes + " 处");

            // 侧视全景：确认拉长后的天阶连贯、Boss 圆盘在末端
            var cam = Camera.main;
            if (cam != null)
            {
                var oldPos = cam.transform.position;
                var oldRot = cam.transform.rotation;
                var oldTarget = cam.targetTexture;
                int oldMask = cam.cullingMask;
                var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                var shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                var prevActive = RenderTexture.active;

                float mid = (LevelLayout.MeshStartZ + LevelLayout.StairEndZ) * 0.5f;
                // 拉远一点才能把 400m 长 / 90m 高的整条天阶收进画面
                cam.transform.position = new Vector3(430f, 155f, mid - 60f);
                cam.transform.LookAt(new Vector3(0f, 42f, mid));
                cam.cullingMask = ~0;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                shot.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(OutPng));
                File.WriteAllBytes(OutPng, shot.EncodeToPNG());

                RenderTexture.active = prevActive;
                cam.targetTexture = oldTarget;
                cam.cullingMask = oldMask;
                cam.transform.position = oldPos;
                cam.transform.rotation = oldRot;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(shot);
                Debug.Log("[LevelVerify] 全景截图 -> " + OutPng);
            }

            Debug.Log("[LevelVerify] 完成");
        }
    }
}
