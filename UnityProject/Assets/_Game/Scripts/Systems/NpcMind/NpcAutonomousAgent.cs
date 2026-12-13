using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Quest;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.NpcMind
{
    /// <summary>
    /// 让世界中的 NPC 真正“活起来”的轻量自主心智与微行为组件（纯 C#、0 显存开销、无需 NavMesh）：
    /// - 平时：自然环顾、安全小范围踱步（带地面防掉崖射线检测）、偶发自言自语青墨气泡；
    /// - 感知玩家：靠近时平滑转向注视，依据记忆事件与信任度主动打招呼；
    /// - 感知战斗：15m 内发生交火时按性格做出躲避(Cower) / 观战(Observe) / 警戒(Guard)反应并实时冒泡点评，战后提升敬畏度；
    /// - 记住玩家事迹：自动监听任务完成与附近交互/彩蛋事件，持久化到 UnifiedSaveData.npcMinds。
    /// </summary>
    public sealed class NpcAutonomousAgent : MonoBehaviour
    {
        public enum BehaviorState { Idle, Stroll, LookAtPlayer, CombatReact }

        [Header("NPC 身份（留空自动读取同物体 NpcInteractable）")]
        public string npcId = "";

        [Header("感知与冒泡参数")]
        public float playerNoticeRadius = 7.5f;
        public float combatSenseRadius = 15.0f;
        public float bubbleVisibleMaxDist = 18.0f;
        public float bubbleHeightOffset = 2.25f;
        public float idleSpeakIntervalMin = 12f;
        public float idleSpeakIntervalMax = 24f;
        public float approachCooldown = 20f;

        [Header("轻量微移动（零 NavMesh，自带地面射线防掉崖）")]
        public bool enableLocalStroll = true;
        public float strollSpeed = 0.85f;
        public float turnSpeed = 4.2f;

        BehaviorState state = BehaviorState.Idle;
        NpcMindProfileDef profile;
        Vector3 homePos;
        Quaternion homeRot;
        Vector3 strollTarget;
        bool hasStrollTarget;
        float nextStrollDecideAt;
        float nextIdleSpeakAt;
        float nextApproachSpeakAt;
        float nextCombatSpeakAt;
        float nextLookAroundAt;
        Quaternion desiredLookRot;

        bool wasCombatNearby;
        bool playerWasNear;
        Transform cachedPlayer;
        Camera mainCam;

        // 头顶微气泡状态
        string bubbleText = "";
        float bubbleShownAt;
        float bubbleUntil;
        string currentMood = "Calm";

        public BehaviorState CurrentState => state;
        public string ResolvedNpcId => npcId;

        void Awake()
        {
            homePos = transform.position;
            homeRot = transform.rotation;
            desiredLookRot = homeRot;

            if (string.IsNullOrEmpty(npcId))
            {
                var interactable = GetComponent<NpcInteractable>();
                if (interactable != null) npcId = interactable.ResolvedNpcId;
            }

            NpcMindCatalog.EnsureLoaded();
            profile = NpcMindCatalog.Get(npcId);
            if (profile != null)
                enableLocalStroll = enableLocalStroll && profile.allowLocalStroll;

            nextIdleSpeakAt = Time.time + Random.Range(4f, 10f);
            nextStrollDecideAt = Time.time + Random.Range(3f, 8f);
            nextLookAroundAt = Time.time + Random.Range(2f, 6f);
        }

        void OnEnable()
        {
            InteractionManager.Interacted += HandleWorldInteracted;
            QuestManager.QuestMilestone += HandleQuestMilestone;
            CombatEventBus.OnEnemyDefeated += HandleCombatEnemyDefeated;
        }

        void OnDisable()
        {
            InteractionManager.Interacted -= HandleWorldInteracted;
            QuestManager.QuestMilestone -= HandleQuestMilestone;
            CombatEventBus.OnEnemyDefeated -= HandleCombatEnemyDefeated;
        }

        void HandleCombatEnemyDefeated(string monsterId, string displayName, Vector3 pos, bool isBoss)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(monsterId)) return;
            if (isBoss)
            {
                UnifiedSaveManager.AdjustNpcAwe(npcId, 18, monsterId + "_DEFEATED");
                if (Vector3.Distance(pos, transform.position) <= 60f)
                    TrySpeak(NpcThoughtTrigger.CombatEnded, 4.2f);
            }
            else if (Vector3.Distance(pos, transform.position) <= combatSenseRadius + 6f)
            {
                UnifiedSaveManager.AdjustNpcAwe(npcId, 4, "WITNESSED_COMBAT");
            }
        }

        void HandleWorldInteracted(string interactableId, string componentType, string subType)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(interactableId)) return;
            if (componentType == nameof(NpcInteractable)) return;

            // 记录玩家在附近或本重触发的重要交互（如敲钟、点亮云台）
            var player = GetPlayer();
            if (player != null && Vector3.Distance(player.position, transform.position) <= 45f)
            {
                UnifiedSaveManager.AddNpcMemory(npcId, interactableId);
                if (subType == "SkyGateWaypoint" || subType == "BronzeBellEasterEgg")
                    TrySpeak(NpcThoughtTrigger.WorldEvent, 4.2f);
            }
        }

        void HandleQuestMilestone(string questId, bool completed)
        {
            if (!completed || string.IsNullOrEmpty(npcId)) return;
            var def = QuestCatalog.Get(questId);
            if (def == null) return;

            if (def.giverNpcId == npcId || def.turnInNpcId == npcId)
            {
                UnifiedSaveManager.AdjustNpcTrust(npcId, 18, questId + "_DONE");
            }
            else if (questId == "MQ_NH_09")
            {
                // 击败巨灵神震动全昆仑，所有 NPC 提升敬畏并记住此事
                UnifiedSaveManager.AdjustNpcAwe(npcId, 25, "MQ_NH_09_DONE");
            }
        }

        Transform GetPlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        void Update()
        {
            if (MainMenu.IsOpen || Time.timeScale <= 0.001f) return;

            // 对话进行中保持静止，清空头顶气泡避免重叠
            if (DialogueManager.IsOpen)
            {
                bubbleUntil = 0f;
                return;
            }

            float dt = Time.deltaTime;
            var player = GetPlayer();
            Vector3 combatFocusPos = Vector3.zero;
            bool combatNearby = DetectNearbyCombat(out combatFocusPos);

            // 1. 感知战斗爆发与结束
            if (combatNearby)
            {
                state = BehaviorState.CombatReact;
                hasStrollTarget = false;
                HandleCombatBehavior(combatFocusPos, dt);
                if (!wasCombatNearby || Time.time >= nextCombatSpeakAt)
                {
                    nextCombatSpeakAt = Time.time + Random.Range(9f, 15f);
                    TrySpeak(NpcThoughtTrigger.CombatNearby, 3.6f);
                }
                wasCombatNearby = true;
                return;
            }

            if (wasCombatNearby)
            {
                wasCombatNearby = false;
                if (!string.IsNullOrEmpty(npcId))
                    UnifiedSaveManager.AdjustNpcAwe(npcId, 6, "WITNESSED_COMBAT");
                TrySpeak(NpcThoughtTrigger.CombatEnded, 4.0f);
            }

            // 2. 感知玩家走近
            float playerDist = player != null ? Vector3.Distance(player.position, transform.position) : 999f;
            if (player != null && playerDist <= playerNoticeRadius)
            {
                state = BehaviorState.LookAtPlayer;
                hasStrollTarget = false;
                FacePosition(player.position, dt);

                if (!playerWasNear && Time.time >= nextApproachSpeakAt)
                {
                    nextApproachSpeakAt = Time.time + approachCooldown;
                    TrySpeak(NpcThoughtTrigger.PlayerApproach, 4.2f);
                }
                playerWasNear = true;
                return;
            }
            playerWasNear = false;

            // 3. 平时自主过日子：安全小范围踱步 / 环顾 / 偶发自言自语
            if (enableLocalStroll && profile != null && profile.strollRadius > 0.3f)
            {
                TickLocalStroll(dt, profile.strollRadius);
            }
            else
            {
                state = BehaviorState.Idle;
                TickIdleLookAround(dt);
            }

            if (Time.time >= nextIdleSpeakAt)
            {
                nextIdleSpeakAt = Time.time + Random.Range(idleSpeakIntervalMin, idleSpeakIntervalMax);
                if (playerDist <= bubbleVisibleMaxDist)
                    TrySpeak(NpcThoughtTrigger.Idle, 3.8f);
            }
        }

        void HandleCombatBehavior(Vector3 threatPos, float dt)
        {
            string react = profile != null ? profile.combatReaction : "Observe";
            if (react == "Cower")
            {
                // 胆小性格（如青囊）朝威胁反方向轻撤半步并保持侧身警戒
                Vector3 away = transform.position - threatPos;
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f)
                {
                    Vector3 stepPos = transform.position + away.normalized * (strollSpeed * 0.7f * dt);
                    if (Vector3.Distance(stepPos, homePos) <= 2.2f && HasSafeGround(stepPos, out float gy))
                    {
                        stepPos.y = gy;
                        transform.position = stepPos;
                    }
                }
                FacePosition(threatPos, dt);
            }
            else
            {
                // 观战/警戒性格面向战局关注交锋
                FacePosition(threatPos, dt);
            }
        }

        void TickLocalStroll(float dt, float maxRadius)
        {
            if (!hasStrollTarget)
            {
                state = BehaviorState.Idle;
                TickIdleLookAround(dt);
                if (Time.time >= nextStrollDecideAt)
                {
                    nextStrollDecideAt = Time.time + Random.Range(5f, 11f);
                    Vector2 rnd = Random.insideUnitCircle * maxRadius;
                    Vector3 candidate = homePos + new Vector3(rnd.x, 0f, rnd.y);
                    if (HasSafeGround(candidate, out float gy))
                    {
                        candidate.y = gy;
                        strollTarget = candidate;
                        hasStrollTarget = true;
                        state = BehaviorState.Stroll;
                    }
                }
                return;
            }

            Vector3 to = strollTarget - transform.position;
            to.y = 0f;
            if (to.magnitude <= 0.18f)
            {
                hasStrollTarget = false;
                state = BehaviorState.Idle;
                nextStrollDecideAt = Time.time + Random.Range(4f, 9f);
                return;
            }

            Vector3 nextPos = Vector3.MoveTowards(transform.position, strollTarget, strollSpeed * dt);
            if (HasSafeGround(nextPos, out float groundY))
            {
                nextPos.y = groundY;
                transform.position = nextPos;
                FacePosition(strollTarget, dt);
            }
            else
            {
                hasStrollTarget = false;
                state = BehaviorState.Idle;
            }
        }

        void TickIdleLookAround(float dt)
        {
            if (Time.time >= nextLookAroundAt)
            {
                nextLookAroundAt = Time.time + Random.Range(3.5f, 8.0f);
                float yawOff = Random.Range(-32f, 32f);
                desiredLookRot = homeRot * Quaternion.Euler(0f, yawOff, 0f);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredLookRot, 1f - Mathf.Exp(-turnSpeed * 0.5f * dt));
        }

        void FacePosition(Vector3 worldPos, float dt)
        {
            Vector3 d = worldPos - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            Quaternion targetRot = Quaternion.LookRotation(d.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-turnSpeed * dt));
        }

        bool HasSafeGround(Vector3 probePos, out float groundY)
        {
            groundY = probePos.y;
            if (Physics.Raycast(probePos + Vector3.up * 1.6f, Vector3.down, out RaycastHit hit, 3.2f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y >= 0.72f && Mathf.Abs(hit.point.y - homePos.y) <= 1.2f)
                {
                    groundY = hit.point.y;
                    return true;
                }
            }
            return false;
        }

        bool DetectNearbyCombat(out Vector3 threatPos)
        {
            threatPos = Vector3.zero;
            float bestSqr = combatSenseRadius * combatSenseRadius;
            bool found = false;

            var legacyEnemies = TravelEnemyAI.ActiveEnemies;
            if (legacyEnemies != null)
            {
                for (int i = 0; i < legacyEnemies.Count; i++)
                {
                    var e = legacyEnemies[i];
                    if (e == null || !e.IsCombatEngaged) continue;
                    float sqr = (e.transform.position - transform.position).sqrMagnitude;
                    if (sqr <= bestSqr)
                    {
                        bestSqr = sqr;
                        threatPos = e.transform.position;
                        found = true;
                    }
                }
            }

            var mythEnemies = MythEnemyBase.ActiveEnemies;
            if (mythEnemies != null)
            {
                for (int i = 0; i < mythEnemies.Count; i++)
                {
                    var m = mythEnemies[i];
                    if (m == null || m.IsDead || !m.IsEngaged) continue;
                    float sqr = (m.transform.position - transform.position).sqrMagnitude;
                    if (sqr <= bestSqr)
                    {
                        bestSqr = sqr;
                        threatPos = m.transform.position;
                        found = true;
                    }
                }
            }

            return found;
        }

        public void TrySpeak(NpcThoughtTrigger trigger, float duration = 3.8f)
        {
            if (string.IsNullOrEmpty(npcId)) return;
            var ctx = NpcContextSnapshot.Capture(npcId, trigger == NpcThoughtTrigger.CombatNearby);
            string line = NpcBrainRegistry.ActiveBrain.EvaluateAmbientThought(ctx, trigger, out string mood);
            if (string.IsNullOrEmpty(line)) return;

            currentMood = mood;
            UnifiedSaveManager.SetNpcMood(npcId, mood);
            ShowBubble(line, duration);
            VoiceDirector.EnsureExists().PlayNpcBubble(npcId, line, transform);
        }

        public void ShowBubble(string text, float duration = 3.8f)
        {
            if (string.IsNullOrEmpty(text)) return;
            bubbleText = text;
            bubbleShownAt = Time.time;
            bubbleUntil = Time.time + Mathf.Max(1.5f, duration);
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(bubbleText) || Time.time > bubbleUntil) return;
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;

            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;

            float dist = Vector3.Distance(mainCam.transform.position, transform.position);
            if (dist > bubbleVisibleMaxDist) return;

            Vector3 sp = mainCam.WorldToScreenPoint(transform.position + Vector3.up * bubbleHeightOffset);
            if (sp.z <= 0.1f) return;

            float fadeIn = Mathf.Clamp01((Time.time - bubbleShownAt) / 0.22f);
            float fadeOut = Mathf.Clamp01((bubbleUntil - Time.time) / 0.45f);
            float distFade = 1f - Mathf.InverseLerp(bubbleVisibleMaxDist * 0.72f, bubbleVisibleMaxDist, dist);
            float alpha = Mathf.Min(fadeIn, fadeOut) * distFade;
            if (alpha <= 0.02f) return;

            GUI.depth = 9;
            float s = InkGoldUI.FitScale;
            float w = Mathf.Clamp(bubbleText.Length * 14.5f * s + 34f * s, 140f * s, 360f * s);
            float h = bubbleText.Length > 20 ? 50f * s : 34f * s;
            float sx = sp.x - w * 0.5f;
            float sy = Screen.height - sp.y - h;
            Rect box = new Rect(sx, sy, w, h);

            InkGoldUI.DrawKunlunFrame(box, alpha * 0.90f, goldAccent: currentMood == "Impressed" || currentMood == "Friendly");
            InkGoldUI.DrawWrappedText(new Rect(box.x + 12f * s, box.y + 4f * s, box.width - 24f * s, box.height - 8f * s),
                bubbleText, InkGoldUI.ScrollFont, Mathf.RoundToInt(13.5f * s), InkGoldUI.JadeWhite, TextAnchor.MiddleCenter, alpha);
        }
    }
}
