using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 技能解锁进度：靠击杀数逐步解锁技能，让技能池有成长感。
    /// 击杀数存在 PlayerPrefs，跨启动保留。
    /// </summary>
    public static class SkillProgress
    {
        const string PrefKills = "zm_kills";
        static int kills = -1;

        public static int Kills
        {
            get
            {
                if (kills < 0) kills = PlayerPrefs.GetInt(PrefKills, 0);
                return kills;
            }
        }

        public static System.Action Changed;
        public static System.Action<SkillInfo> Unlocked;

        public static bool IsUnlocked(SkillId id)
        {
            var info = SkillBook.Get(id);
            if (info == null) return false;
            return Kills >= info.unlockKills;
        }

        public static int KillsToUnlock(SkillId id)
        {
            var info = SkillBook.Get(id);
            if (info == null) return 0;
            return Mathf.Max(0, info.unlockKills - Kills);
        }

        /// <summary>敌人死亡时调用。</summary>
        public static void NotifyKill()
        {
            int before = Kills;
            kills = before + 1;
            PlayerPrefs.SetInt(PrefKills, kills);
            PlayerPrefs.Save();

            // 检查是否有新解锁
            for (int i = 0; i < SkillBook.All.Length; i++)
            {
                var info = SkillBook.All[i];
                if (info.unlockKills > before && info.unlockKills <= kills)
                {
                    if (Unlocked != null) Unlocked(info);
                    Debug.Log("[Unlock] 解锁技能：" + info.name);
                    Sfx.Unlock();
                    Toast.Show("解锁新技能：" + info.name, 2.2f);
                }
            }
            if (Changed != null) Changed();
        }

        /// <summary>从存档恢复击杀数。</summary>
        public static void RestoreKills(int value)
        {
            kills = Mathf.Max(0, value);
            PlayerPrefs.SetInt(PrefKills, kills);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        /// <summary>调试用：重置进度。</summary>
        public static void ResetAll()
        {
            kills = 0;
            PlayerPrefs.SetInt(PrefKills, 0);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }
    }
}
