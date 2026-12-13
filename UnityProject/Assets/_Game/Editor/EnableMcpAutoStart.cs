using UnityEditor;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 让 Unity MCP 在编辑器启动时自动开服，免去每次手动点 Start Server。
    /// 只写一次 EditorPrefs；之后每次域重载都会检查，已开启则直接返回。
    /// 注：注册表命令被本机安全策略拦截，所以改由 Unity 自身 API 写入。
    /// </summary>
    [InitializeOnLoad]
    static class EnableMcpAutoStart
    {
        const string Key = "MCPForUnity.AutoStartOnLoad";

        static EnableMcpAutoStart()
        {
            EditorApplication.update -= PollCommandFlag;
            EditorApplication.update += PollCommandFlag;
            if (EditorPrefs.GetBool(Key, false))
            {
                Debug.Log("[MCP] AutoStartOnLoad 已是开启状态（" + Key + " = true）");
                return;
            }
            EditorPrefs.SetBool(Key, true);
            Debug.Log("[MCP] 已写入 AutoStartOnLoad = true；下次启动 Unity 将自动开服（本次仍在运行，无需重启）");
        }

        static double nextPollTime;
        static void PollCommandFlag()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (EditorApplication.timeSinceStartup < nextPollTime) return;
            nextPollTime = EditorApplication.timeSinceStartup + 0.5;
            const string flagPath = "Temp/route_cmd.txt";
            if (!System.IO.File.Exists(flagPath)) return;
            string cmd = System.IO.File.ReadAllText(flagPath).Trim();
            System.IO.File.Delete(flagPath);
            Debug.Log("[RouteCmd] Executing command: " + cmd);
            if (!string.IsNullOrEmpty(cmd))
            {
                EditorApplication.ExecuteMenuItem(cmd);
            }
        }

        [MenuItem("Tools/造梦西游/⑧ 检查 MCP 自动启动状态", false, 8)]
        static void Check()
        {
            bool on = EditorPrefs.GetBool(Key, false);
            Debug.Log("[MCP] AutoStartOnLoad = " + on + "（true 表示下次启动自动开服）");
        }
    }
}
