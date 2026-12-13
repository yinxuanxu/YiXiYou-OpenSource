using UnityEngine;

namespace Zaomeng
{
    /// <summary>打开暂停界面并停住，供外部截屏检查排版。</summary>
    public class ShowPause : MonoBehaviour
    {
        float t;
        bool done, shot;
        public string outPath = "./_concept/ui_pause_unity.png";
        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (!done && t > 0.8f)
            {
                done = true;
                var flow = FindObjectOfType<GameFlow>();
                if (flow != null) flow.Pause();
                Debug.Log("[ShowPause] 已暂停，等待截屏");
            }

            // 暂停稳定后再截屏（CaptureScreenshot 在帧末写入，能拍到 IMGUI）
            if (done && !shot && t > 1.8f)
            {
                shot = true;
                ScreenCapture.CaptureScreenshot(outPath);
                Debug.Log("[ShowPause] 截屏请求已发出：" + outPath);
            }

            if (shot && t > 3.5f)
            {
                Debug.Log("[ShowPause] 结束");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
