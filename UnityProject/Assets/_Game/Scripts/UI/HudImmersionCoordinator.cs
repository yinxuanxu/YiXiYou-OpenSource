using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Cutscene;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》全界面沉浸度与右下角战斗坞统一协调器：
    /// 1. 统一驱动左下角状态条 + 右下角经典神通([T][H][Z][X]) + 法宝([Y]) + 如意棒篆气尺的脱战自动淡隐（把 95% 屏幕还给电影级九重天）；
    /// 2. 严格坐标分区保证 1080p / 2K / 4K / 超宽带鱼屏 0 重叠；
    /// 3. 统一响应 F6 丹青留影拍照模式与电影播放态，一键全净空屏幕零残留。
    /// </summary>
    public static class HudImmersionCoordinator
    {
        static float lastCombatActivityAt = -99f;
        static float cachedAlpha = 1f;
        static int lastEvalFrame = -1;
        static bool photoModeHidden;

        public static bool IsPhotoModeActive
        {
            get => photoModeHidden;
            set => photoModeHidden = value;
        }

        public static bool ShouldHideAllHud =>
            photoModeHidden || MainMenu.IsOpen || StoryVideoPlayer.IsPlaying || NineHeavenCutscenePlayer.IsPlaying;

        public static void NotifyCombatActivity()
        {
            lastCombatActivityAt = Time.time;
        }

        /// <summary>统一获取当前战斗 HUD 透明度（脱战 5 秒且状态满盈时丝滑隐至 0.16，入战/按技能 0.18s 唤醒至 1.0）。</summary>
        public static float GetCombatHudAlpha(Damageable playerHealth = null, ManaPool playerMana = null, bool forceVisible = false)
        {
            if (ShouldHideAllHud) return 0f;

            if (Time.frameCount != lastEvalFrame)
            {
                lastEvalFrame = Time.frameCount;
                bool enemyEngaged = false;
                var list = MythEnemyBase.ActiveEnemies;
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (e != null && !e.IsDead && e.IsEngaged) { enemyEngaged = true; break; }
                }

                bool hpLow = playerHealth != null && playerHealth.HealthPercent < 0.96f;
                bool mpLow = playerMana != null && playerMana.Percent < 0.96f;
                bool recent = (Time.time - lastCombatActivityAt) < 5.0f;
                bool wantFull = forceVisible || enemyEngaged || hpLow || mpLow || recent;

                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                // 脱战保持 0.64 清晰可见度（实机亮石阶/雪峰背景绝不发虚），入战/按键瞬间拉满至 1.0
                cachedAlpha = Mathf.MoveTowards(cachedAlpha, wantFull ? 1f : 0.64f, dt * (wantFull ? 5.8f : 1.05f));
            }
            return forceVisible ? Mathf.Max(cachedAlpha, 0.95f) : cachedAlpha;
        }

        /// <summary>右下角 2x2 经典神通格统一无重叠坐标（整体置于 SkillHUD 快捷提示栏之上，与 [Y] 法宝卡精确齐平）。</summary>
        public static Rect GetAbilitySlotRect(int colFromLeft, int rowFromTop, float s)
        {
            // SkillHUD 四槽圆盘占底部 [-111..-16]，"V神通·B行囊·M山河图·K异兽录" 占 [-141..-115]
            // 本排经典神通格（2x2）稳居 [-206..-150]，与下方留出清晰 9px 呼吸间隙
            float w = 88f * s;
            float h = 26f * s;
            float x = colFromLeft == 0 ? (Screen.width - 392f * s) : (Screen.width - 296f * s);
            float y = rowFromTop == 0 ? (Screen.height - 206f * s) : (Screen.height - 176f * s);
            return new Rect(x, y, w, h);
        }

        /// <summary>右下角 [Y] 西游法宝徽章统一坐标（右侧紧邻 2x2 神通格 [-206..-150]，正上方对齐如意棒篆气尺）。</summary>
        public static Rect GetTalismanCardRect(float s)
        {
            float w = 158f * s;
            float h = 56f * s;
            return new Rect(Screen.width - 194f * s, Screen.height - 206f * s, w, h);
        }
    }
}
