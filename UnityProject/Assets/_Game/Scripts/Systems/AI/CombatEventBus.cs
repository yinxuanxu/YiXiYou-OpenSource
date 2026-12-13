using System;
using UnityEngine;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 全局战斗事件总线：
    /// 解耦连接 MythEnemyBase / Boss AI 与 QuestManager、NpcAutonomousAgent、镜头与成就系统。
    /// </summary>
    public static class CombatEventBus
    {
        public static event Action<string, Vector3, bool> OnEnemyEngaged;
        public static event Action<string, string, Vector3, bool> OnEnemyDefeated;
        public static event Action<string, Vector3, string> OnEnemyStaggered;

        public static void RaiseEnemyEngaged(string monsterId, Vector3 position, bool isBoss)
        {
            OnEnemyEngaged?.Invoke(monsterId, position, isBoss);
        }

        public static void RaiseEnemyDefeated(string monsterId, string displayName, Vector3 position, bool isBoss)
        {
            OnEnemyDefeated?.Invoke(monsterId, displayName, position, isBoss);
        }

        public static void RaiseEnemyStaggered(string monsterId, Vector3 position, string reason)
        {
            OnEnemyStaggered?.Invoke(monsterId, position, reason);
        }
    }
}
