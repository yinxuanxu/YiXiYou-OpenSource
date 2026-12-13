using UnityEngine;
using Zaomeng.Systems.Save;

namespace Zaomeng
{
    /// <summary>
    /// 检查点：玩家跑过某个位置就记录一次，死亡后从这里复活（而不是回到起点）。
    /// </summary>
    public class CheckpointManager : MonoBehaviour
    {
        public Transform player;
        // 默认每重起点一个检查点（构建脚本会再写一次，保证与 LevelLayout 一致）
        public float[] zMarks = MakeMarks();
        public string[] names = MakeNames();

        static float[] MakeMarks()
        {
            var a = new float[LevelLayout.TierCount];
            for (int i = 0; i < a.Length; i++) a[i] = LevelLayout.TierStart(i);
            return a;
        }

        static string[] MakeNames()
        {
            var a = new string[LevelLayout.TierCount];
            for (int i = 0; i < a.Length; i++) a[i] = "第 " + (i + 1) + " 重 · " + LevelLayout.TierNames[i];
            return a;
        }

        int last = -1;
        Motor3D playerMotor;
        Damageable playerHealth;
        UnderworldPreview underworld;

        internal void ResetAfterLoad(int index) => last = index;

        void Start()
        {
            underworld = FindObjectOfType<UnderworldPreview>();
            if (player)
            {
                playerMotor = player.GetComponent<Motor3D>();
                playerHealth = player.GetComponent<Damageable>();
            }
            Progress.EnsureLoaded();
            ApplyCurrent();
        }

        void Update()
        {
            if (!player || (underworld && underworld.WaitingForHeaven) || (playerMotor && !playerMotor.IsGrounded) || (playerHealth && !playerHealth.IsAlive))
                return;

            int idx = -1;
            for (int i = 0; i < zMarks.Length; i++)
                if (player.position.z >= zMarks[i]) idx = i;

            if (idx > last && idx >= 0)
            {
                last = idx;
                Progress.SetCheckpoint(idx);
                string label = idx < names.Length ? names[idx] : ("检查点 " + idx);
                Toast.Show("检查点：" + label, 1.8f);
                var respawn = player.GetComponent<PlayerRespawn>();
                Vector3 cpPos = player.position + Vector3.up * .2f;
                if (respawn) respawn.SetCheckpoint(cpPos);
                UnifiedSaveManager.SetCheckpointPosition(cpPos, idx);
                UnifiedSaveManager.SetLocation("NineHeaven", idx);
                PlayerPrefs.SetFloat("zm_cp_x", cpPos.x);
                PlayerPrefs.SetFloat("zm_cp_y", cpPos.y);
                PlayerPrefs.SetFloat("zm_cp_z", cpPos.z);
                PlayerPrefs.Save();
                SaveSystem.AutoSave(player);
            }
        }

        void ApplyCurrent()
        {
            var respawn = player != null ? player.GetComponent<PlayerRespawn>() : null;
            if (respawn == null) return;

            if (UnifiedSaveManager.TryGetCheckpointPosition(out Vector3 unifiedPos))
            {
                respawn.SetCheckpoint(unifiedPos);
            }
            else if (Progress.CheckpointIndex > 0)
            {
                Vector3 p = new Vector3(
                    PlayerPrefs.GetFloat("zm_cp_x", 0f),
                    PlayerPrefs.GetFloat("zm_cp_y", 0f) + 0.2f,
                    PlayerPrefs.GetFloat("zm_cp_z", 0f));
                if (p.sqrMagnitude > 0.01f) respawn.SetCheckpoint(p);
            }
        }
    }
}
