using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 级全员面部生命系统（NineHeavenV4FacialLife · 零改 VoiceDirector / 零碰猴哥）：
    /// 1. 自然随机眨眼（2.4–5.8s 间隔 + 22% 真实双眨微节奏，UnscaledTime 驱动，对话暂停时照样鲜活眨眼）；
    /// 2. 实时音频 RMS 振幅口型同步（直连 VoiceDirector_Dialogue2D 与 VoiceDirector_World3D_0..3 及角色自身 AudioSource，
    ///    无缝对接全部 54 句 NPC 对白语音，无语音兜底时自动走自然音节停顿语调）；
    /// 3. Boss/异兽战斗咆哮与怒眉压迫（巨灵神二阶段战吼、土蝼冲锋、钦原尖啸、毕方张喙招炎、夔影仰天招雷、受击痛苦皱眉）。
    /// </summary>
    [DefaultExecutionOrder(260)]
    public sealed class NineHeavenV4FacialLife : MonoBehaviour
    {
        struct ShapeSlot
        {
            public SkinnedMeshRenderer smr;
            public int blinkIdx;
            public int jawIdx;
            public int browIdx;
            public int smileIdx;
            public int ouIdx;
            public int eiIdx;
            public int surpriseIdx;
            public int sorrowIdx;
            public int squintIdx;
        }

        readonly List<ShapeSlot> slots = new List<ShapeSlot>();
        readonly List<Renderer> eyeRenderers = new List<Renderer>();
        readonly float[] rmsBuf = new float[256];
        readonly float[] specBuf = new float[128];
        MaterialPropertyBlock eyeMpb;
        static readonly int PropGazeDirWS = Shader.PropertyToID("_GazeDirWS");

        string charId;
        bool isNpc;
        MythEnemyBase enemyAi;
        NpcInteractable npcInt;
        NineHeavenV4AnimDriver driver;
        Transform headBone;
        Transform cachedPlayer;

        // VoiceDirector 音频源缓存（只读，不修改 VoiceDirector.cs）
        AudioSource cachedDialogue2D;
        readonly List<AudioSource> cachedWorld3D = new List<AudioSource>();
        AudioSource localAudio;
        float nextAudioScanAt;

        // 眨眼状态机（UnscaledTime）
        float nextBlinkAt;
        float blinkClock = -1f;
        bool pendingDoubleBlink;

        // Phase 4 · 眼球微扫视（Saccade）+ 注视悟空状态机 + A/E/I/O/U 音素分类状态
        float nextSaccadeAt;
        Vector2 saccadeTargetDeg;
        Vector2 saccadeCurDeg;
        string activePhoneme = "SIL";

        // 平滑权重（0..100）— 9 维影院级面部表情与多音素口型
        float curBlinkW;
        float curJawW;
        float curBrowW;
        float curSmileW;
        float curOuW;
        float curEiW;
        float curSurpriseW;
        float curSorrowW;
        float curSquintW;
        float hitGrimaceUntil;
        float greetSurpriseUntil;
        bool wasPlayerClose;
        float seed;

        public int ActiveShapeRendererCount => slots.Count;
        public int ActiveEyeRendererCount => eyeRenderers.Count;
        public bool HasFacialShapes => slots.Count > 0;
        public bool HasEyeSaccades => eyeRenderers.Count > 0;
        public string ActivePhoneme => activePhoneme;
        public float CurrentBlinkWeight => curBlinkW;
        public float CurrentJawWeight => curJawW;
        public float CurrentBrowWeight => curBrowW;

        public void Configure(Transform visualRoot, string cid, bool npc, MythEnemyBase ai, NpcInteractable ni, NineHeavenV4AnimDriver drv)
        {
            charId = cid;
            isNpc = npc;
            enemyAi = ai;
            npcInt = ni;
            driver = drv;
            seed = UnityEngine.Random.Range(0f, 100f);
            nextBlinkAt = Time.unscaledTime + UnityEngine.Random.Range(1.2f, 3.6f);
            nextSaccadeAt = Time.unscaledTime + UnityEngine.Random.Range(0.6f, 1.8f);
            localAudio = GetComponentInChildren<AudioSource>(true);

            slots.Clear();
            eyeRenderers.Clear();
            eyeMpb = new MaterialPropertyBlock();
            if (visualRoot == null) return;
            headBone = FindBone(visualRoot, "Head") ?? FindBone(visualRoot, "Neck");
            foreach (var r in visualRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && (r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0))
                    eyeRenderers.Add(r);
            }
            foreach (var smr in visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || smr.sharedMesh.blendShapeCount <= 0) continue;
                var m = smr.sharedMesh;
                int bIdx = FindShapeIndex(m, "Blink", "EyeBlink_Glare");
                int jIdx = FindShapeIndex(m, "JawOpen_Talk", "Roar_MouthOpen");
                if (jIdx < 0) jIdx = FindShapeIndex(m, "MouthOpen");
                int fIdx = FindShapeIndex(m, "BrowFrown_Intense", "BrowFrown");
                int smIdx = FindShapeIndex(m, "Smile");
                int ouIdx = FindShapeIndex(m, "MouthRound_OU");
                int eiIdx = FindShapeIndex(m, "MouthSpread_EI");
                int spIdx = FindShapeIndex(m, "BrowRaise_Surprise");
                int srIdx = FindShapeIndex(m, "Sorrow_Worry");
                int sqIdx = FindShapeIndex(m, "CheekSquint");
                if (bIdx >= 0 || jIdx >= 0 || fIdx >= 0 || smIdx >= 0)
                {
                    slots.Add(new ShapeSlot
                    {
                        smr = smr, blinkIdx = bIdx, jawIdx = jIdx, browIdx = fIdx,
                        smileIdx = smIdx, ouIdx = ouIdx, eiIdx = eiIdx,
                        surpriseIdx = spIdx, sorrowIdx = srIdx, squintIdx = sqIdx
                    });
                }
            }
        }

        public void TriggerHitGrimace(bool heavy)
        {
            hitGrimaceUntil = Time.unscaledTime + (heavy ? 0.42f : 0.26f);
        }

        /// <summary>供编辑器预览截图强制写入面部表情（0..1）。</summary>
        public void SetPreviewExpression(float blink01, float jaw01, float brow01)
        {
            SetPreviewExpressionEx(blink01, jaw01, brow01, 0f, 0f, 0f, 0f, 0f, 0f);
        }

        /// <summary>供盲审验收矩阵强制写入全部 9 维影院级面部表情与音素（0..1）。</summary>
        public void SetPreviewExpressionEx(
            float blink01, float jaw01, float brow01,
            float smile01, float ou01, float ei01,
            float surprise01, float sorrow01, float squint01)
        {
            curBlinkW    = Mathf.Clamp01(blink01) * 100f;
            curJawW      = Mathf.Clamp01(jaw01) * 100f;
            curBrowW     = Mathf.Clamp01(brow01) * 100f;
            curSmileW    = Mathf.Clamp01(smile01) * 100f;
            curOuW       = Mathf.Clamp01(ou01) * 100f;
            curEiW       = Mathf.Clamp01(ei01) * 100f;
            curSurpriseW = Mathf.Clamp01(surprise01) * 100f;
            curSorrowW   = Mathf.Clamp01(sorrow01) * 100f;
            curSquintW   = Mathf.Clamp01(squint01) * 100f;
            ApplyWeightsToMeshes();
        }

        void LateUpdate()
        {
            if (slots.Count == 0) return;

            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);

            // 1. 死亡后双目闭合、下颌松弛
            if (enemyAi != null && enemyAi.IsDead)
            {
                curBlinkW = Mathf.MoveTowards(curBlinkW, 100f, dt * 260f);
                curJawW = Mathf.MoveTowards(curJawW, 14f, dt * 120f);
                curBrowW = Mathf.MoveTowards(curBrowW, 0f, dt * 140f);
                ApplyWeightsToMeshes();
                return;
            }

            // 2. 自动自然眨眼（2.4–5.8s 间隔 + 22% 双眨）
            float targetBlink = EvaluateBlinkEnvelope(now, dt);

            // 3. 实时语音 48kHz 共振峰多音素口型同步 (A / OU / EI) + 情境情绪 (微笑/惊奇/忧思/皱眉/眼尾微眯)
            float targetJaw = 0f;
            float targetBrow = 0f;
            float targetSmile = 0f;
            float targetOu = 0f;
            float targetEi = 0f;
            float targetSurprise = 0f;
            float targetSorrow = 0f;
            float targetSquint = 0f;

            string clip = driver != null ? driver.CurrentClipName : "";
            bool isDialogueSpeaker = false;
            if (isNpc && DialogueManager.IsOpen && npcInt != null && DialogueManager.Instance != null && DialogueManager.Instance.CurrentNpc != null)
            {
                isDialogueSpeaker = string.Equals(DialogueManager.Instance.CurrentNpc.id, npcInt.ResolvedNpcId, StringComparison.OrdinalIgnoreCase);
            }

            // 感知悟空走近：瞬间微扬眉招呼 + 自然杜氏微笑（0-GC）
            bool playerClose = false;
            if (isNpc)
            {
                var pl = ResolvePlayer();
                if (pl != null)
                {
                    float d2 = (pl.position - transform.position).sqrMagnitude;
                    playerClose = d2 < 42f; // ~6.5m
                    if (playerClose && !wasPlayerClose)
                        greetSurpriseUntil = now + 0.65f;
                    wasPlayerClose = playerClose;
                }
            }

            float voiceRms01 = SampleLiveVoicePhoneme(now, isDialogueSpeaker, out float openVowelA, out float roundVowelOU, out float spreadVowelEI, out string phonemeTag);
            activePhoneme = phonemeTag;
            float fallbackSyllable = 0f;
            if (isDialogueSpeaker)
            {
                float t = now + seed;
                float phraseGate = Mathf.SmoothStep(0f, 1f, Mathf.Sin(t * 1.65f) * 0.65f + 0.50f);
                float syl = Mathf.Abs(Mathf.Sin(t * 9.2f) * 0.65f + Mathf.Sin(t * 14.7f) * 0.35f);
                fallbackSyllable = phraseGate * syl * 52f;
            }
            if (voiceRms01 > 0.02f)
            {
                // Phase 4/5 多频段共振峰真三音素口型映射（A 大张颌、OU 撮圆唇、EI 展嘴角，无缝对齐 48kHz 真人语音！）
                float maxHumanTalk = isNpc ? 64f : 82f;
                float vowelGain = 0.52f + openVowelA * 0.58f + roundVowelOU * 0.24f - spreadVowelEI * 0.14f;
                float rmsJaw = Mathf.Clamp01(Mathf.Pow(voiceRms01, 0.76f) * vowelGain) * maxHumanTalk;
                targetJaw = Mathf.Max(rmsJaw, fallbackSyllable * 0.25f);
                targetOu  = Mathf.Clamp01(voiceRms01 * roundVowelOU * 1.35f) * 72f;
                targetEi  = Mathf.Clamp01(voiceRms01 * spreadVowelEI * 1.25f) * 65f;
                targetBrow = Mathf.Clamp01(voiceRms01 * 0.35f + spreadVowelEI * 0.22f) * 24f;
                // 语调高扬处自然带动微扬眉，杜绝僵硬念经脸！
                targetSurprise = Mathf.Clamp01((voiceRms01 - 0.38f) * 1.2f) * 32f;
            }
            else if (isDialogueSpeaker)
            {
                float t = now + seed;
                targetJaw = fallbackSyllable;
                targetOu = fallbackSyllable * Mathf.Clamp01(Mathf.Sin(t * 5.3f) * 0.5f + 0.5f) * 0.78f;
                targetEi = fallbackSyllable * Mathf.Clamp01(Mathf.Cos(t * 6.7f) * 0.5f + 0.5f) * 0.68f;
                targetBrow = fallbackSyllable * 0.20f;
                if (fallbackSyllable > 28f) activePhoneme = "A";
                else if (fallbackSyllable > 12f) activePhoneme = "E";
            }

            if (isNpc)
            {
                // 活人情绪基调：近身/对话时微露暖意杜氏微笑 + 眼尾微眯；初见瞬间微扬眉；高沉语境带轻忧思
                float breatheMood = 0.5f + 0.5f * Mathf.Sin((now + seed) * 0.65f);
                if (now < greetSurpriseUntil)
                    targetSurprise = Mathf.Max(targetSurprise, 52f);
                if (isDialogueSpeaker)
                {
                    bool calmFriendly = charId == "09_Qingnang" || charId == "11_Yunxiu" || charId == "10_Chiye";
                    targetSmile = (calmFriendly ? 38f : 22f) * (0.75f + 0.25f * breatheMood) * (1f - Mathf.Clamp01(targetJaw / 90f) * 0.55f);
                    targetSquint = targetSmile * 0.72f;
                    if (!calmFriendly)
                        targetSorrow = 18f * (0.5f + 0.5f * Mathf.Sin((now + seed) * 0.48f));
                }
                else if (playerClose)
                {
                    targetSmile = (charId == "09_Qingnang" || charId == "11_Yunxiu" ? 42f : 26f) * (0.80f + 0.20f * breatheMood);
                    targetSquint = targetSmile * 0.75f;
                }
                else
                {
                    // 日常干活时微凝神（轻眯眼 + 微皱眉专注神态）
                    targetSquint = 14f * breatheMood;
                    targetBrow = Mathf.Max(targetBrow, 12f * breatheMood);
                }
            }

            // Boss & 小怪战斗咆哮与威慑怒眉同步（第六夜精细升级：直连巨灵神全部战斗状态 9 维情绪演戏，告别战神面瘫！）
            if (!isNpc && enemyAi != null)
            {
                if (enemyAi is JulingshenBossAI jl)
                {
                    var st = jl.CurrentState;
                    bool warRoar = st == JulingshenBossAI.BossState.Phase2Roar
                                || st == JulingshenBossAI.BossState.Phase3Awaken
                                || st == JulingshenBossAI.BossState.P2_GatebreakerCharge
                                || st == JulingshenBossAI.BossState.IntroTaunt
                                || st == JulingshenBossAI.BossState.P3_SkyFallRise
                                || st == JulingshenBossAI.BossState.P3_SkyFallHover;
                    bool furiousStrike = st == JulingshenBossAI.BossState.P1_LeapSlamDrop
                                      || st == JulingshenBossAI.BossState.P1_OverheadStrike
                                      || st == JulingshenBossAI.BossState.P2_GapCloserLunge
                                      || st == JulingshenBossAI.BossState.P2_SpinAxeDelayedChop
                                      || st == JulingshenBossAI.BossState.P2_GatebreakerRelease
                                      || st == JulingshenBossAI.BossState.P3_SkyFallPlunge
                                      || st == JulingshenBossAI.BossState.P1_IronGuardRiposte
                                      || st == JulingshenBossAI.BossState.P3_PhantomBarrageRush;
                    bool ruthlessGrab = st == JulingshenBossAI.BossState.P3_CommandGrabWindup
                                     || st == JulingshenBossAI.BossState.P3_CommandGrabLunge
                                     || st == JulingshenBossAI.BossState.P3_CommandGrabSlam;
                    bool agonized = jl.IsStaggered || st == JulingshenBossAI.BossState.ArmorBrokenStagger
                                 || clip == "AxeBreakStagger" || clip == "StaggerKneelLoop";

                    if (agonized)
                    {
                        float gasp = 0.45f + 0.55f * Mathf.Sin((now + seed) * 5.2f);
                        targetJaw = Mathf.Max(targetJaw, 34f + 36f * gasp);
                        targetBrow = Mathf.Max(targetBrow, 94f);
                        targetSorrow = Mathf.Max(targetSorrow, 76f);
                        targetSquint = Mathf.Max(targetSquint, 68f);
                        targetEi = Mathf.Max(targetEi, 44f);
                        targetBlink = Mathf.Max(targetBlink, 48f + 18f * gasp);
                    }
                    else if (warRoar)
                    {
                        float pulse = 0.82f + 0.18f * Mathf.Sin((now + seed) * 14.5f);
                        targetJaw = Mathf.Max(targetJaw, 92f * pulse);
                        targetBrow = Mathf.Max(targetBrow, 100f);
                        targetOu = Mathf.Max(targetOu, 46f * pulse);
                        targetSquint = Mathf.Max(targetSquint, 35f);
                        targetBlink = 0f; // 战神怒吼怒目圆睁
                    }
                    else if (ruthlessGrab)
                    {
                        targetJaw = Mathf.Max(targetJaw, 62f);
                        targetBrow = Mathf.Max(targetBrow, 100f);
                        targetEi = Mathf.Max(targetEi, 70f);
                        targetSquint = Mathf.Max(targetSquint, 58f);
                        targetBlink = 0f;
                    }
                    else if (furiousStrike)
                    {
                        targetJaw = Mathf.Max(targetJaw, 68f);
                        targetBrow = Mathf.Max(targetBrow, 96f);
                        targetEi = Mathf.Max(targetEi, 56f);
                        targetSquint = Mathf.Max(targetSquint, 48f);
                        targetBlink *= 0.15f;
                    }
                    else if (jl.IsEngaged)
                    {
                        float snarl = 0.5f + 0.5f * Mathf.Sin((now + seed) * 2.1f);
                        targetBrow = Mathf.Max(targetBrow, 66f + 16f * snarl);
                        targetSquint = Mathf.Max(targetSquint, 28f + 14f * snarl);
                        targetJaw = Mathf.Max(targetJaw, 10f * snarl);
                    }
                }
                else
                {
                    bool roaring = clip == "Phase2Charge" || clip == "ChargeAttack" || clip == "DiveStingAttack"
                                || clip == "FireWingWhirlwind" || clip == "BeakThrust" || clip == "FissureCast"
                                || clip == "ThunderStomp" || clip == "LightningCast" || clip == "WarningPaw"
                                || clip == "LeapSlam" || clip == "WakeUp";
                    bool heavyStrike = clip == "HeavyAxeChop" || clip == "AxeSweep" || clip == "Combo_ChopToSweep"
                                    || clip == "HeavySmash" || clip == "HalberdThrust" || clip == "TwoHitSlash"
                                    || clip == "ShieldBash";
                    bool staggered = enemyAi.IsStaggered || clip == "AxeBreakStagger" || clip == "StaggerKneelLoop";

                    if (roaring)
                    {
                        float pulse = 0.78f + 0.22f * Mathf.Sin((now + seed) * 13.5f);
                        targetJaw = Mathf.Max(targetJaw, 96f * pulse);
                        targetBrow = Mathf.Max(targetBrow, 95f);
                        targetBlink *= 0.25f;
                    }
                    else if (heavyStrike)
                    {
                        targetJaw = Mathf.Max(targetJaw, 52f);
                        targetBrow = Mathf.Max(targetBrow, 85f);
                    }
                    else if (staggered)
                    {
                        float gasp = 0.55f + 0.45f * Mathf.Sin((now + seed) * 4.2f);
                        targetJaw = Mathf.Max(targetJaw, 58f * gasp);
                        targetBrow = Mathf.Max(targetBrow, 75f);
                        targetSorrow = Mathf.Max(targetSorrow, 62f);
                    }
                    else if (enemyAi.IsEngaged)
                    {
                        targetBrow = Mathf.Max(targetBrow, 48f);
                    }
                }
            }

            if (now < hitGrimaceUntil)
            {
                targetBrow = Mathf.Max(targetBrow, 92f);
                targetJaw = Mathf.Max(targetJaw, 48f);
                targetBlink = Mathf.Max(targetBlink, 65f);
            }

            // 4. 平滑阻尼输出（压控 NPC 最大张幅防嘴角撕裂、眨眼 95% 洁净闭眸绝不穿眼球！）
            float maxBlinkClamp = isNpc ? 95f : 98f;
            float maxJawClamp = isNpc ? 68f : 92f;
            targetBlink = Mathf.Clamp(targetBlink, 0f, maxBlinkClamp);
            targetJaw = Mathf.Clamp(targetJaw, 0f, maxJawClamp);
            float jawRate = targetJaw > curJawW ? 24f : 14f;
            float exprRate = 1f - Mathf.Exp(-9f * dt);
            float visRate = 1f - Mathf.Exp(-18f * dt);
            curBlinkW    = Mathf.Lerp(curBlinkW, targetBlink, 1f - Mathf.Exp(-36f * dt));
            curJawW      = Mathf.Lerp(curJawW, targetJaw, 1f - Mathf.Exp(-jawRate * dt));
            curBrowW     = Mathf.Lerp(curBrowW, targetBrow, exprRate);
            curSmileW    = Mathf.Lerp(curSmileW, Mathf.Clamp(targetSmile, 0f, 82f), exprRate);
            curOuW       = Mathf.Lerp(curOuW, Mathf.Clamp(targetOu, 0f, 85f), visRate);
            curEiW       = Mathf.Lerp(curEiW, Mathf.Clamp(targetEi, 0f, 85f), visRate);
            curSurpriseW = Mathf.Lerp(curSurpriseW, Mathf.Clamp(targetSurprise, 0f, 85f), exprRate);
            curSorrowW   = Mathf.Lerp(curSorrowW, Mathf.Clamp(targetSorrow, 0f, 85f), exprRate);
            curSquintW   = Mathf.Lerp(curSquintW, Mathf.Clamp(targetSquint, 0f, 75f), exprRate);

            ApplyWeightsToMeshes();
            UpdateEyeSaccadesAndGaze(now, dt, isDialogueSpeaker);
        }

        /// <summary>Phase 4 · 眼球微扫视（Saccade）+ 对话/近身自动注视悟空（通过 EyeAAA_URP _GazeDirWS 零 GC 驱动）。</summary>
        void UpdateEyeSaccadesAndGaze(float now, float dt, bool isDialogueSpeaker)
        {
            if (eyeRenderers.Count == 0 || eyeMpb == null) return;

            if (now >= nextSaccadeAt)
            {
                bool lockedOnPlayer = isDialogueSpeaker || (cachedPlayer != null && (cachedPlayer.position - transform.position).sqrMagnitude < 100f);
                nextSaccadeAt = now + (lockedOnPlayer ? UnityEngine.Random.Range(0.75f, 2.2f) : UnityEngine.Random.Range(1.4f, 3.4f));
                // 对话时在悟空双眼与眉心间做极细腻 ±3.5° 活人微扫视；空闲时 ±11° 自然环视
                float maxYaw = lockedOnPlayer ? 4.0f : 12.0f;
                float maxPitch = lockedOnPlayer ? 2.5f : 6.0f;
                saccadeTargetDeg = new Vector2(
                    UnityEngine.Random.Range(-maxYaw, maxYaw),
                    UnityEngine.Random.Range(-maxPitch, maxPitch));
            }
            // 真实人眼扫视极快（~55ms 跳位），绝非慢吞吞滑动！
            saccadeCurDeg = Vector2.Lerp(saccadeCurDeg, saccadeTargetDeg, 1f - Mathf.Exp(-34f * dt));

            Transform eyeRef = headBone != null ? headBone : transform;
            Vector3 baseDir = transform.forward;
            float gazeW = 0.75f;

            var player = ResolvePlayer();
            if (player != null)
            {
                Vector3 toP = (player.position + Vector3.up * 1.56f) - eyeRef.position;
                float dist = toP.magnitude;
                if (dist > 0.25f && dist < (isNpc ? 12f : 18f))
                {
                    Vector3 dirP = toP / dist;
                    if (Vector3.Dot(transform.forward, dirP) > 0.22f)
                    {
                        baseDir = dirP;
                        gazeW = isDialogueSpeaker ? 1.0f : 0.88f;
                    }
                }
            }

            Quaternion sacRot = Quaternion.AngleAxis(saccadeCurDeg.x, Vector3.up) * Quaternion.AngleAxis(saccadeCurDeg.y, transform.right);
            Vector3 finalGaze = (sacRot * baseDir).normalized;
            Vector4 gazeVec = new Vector4(finalGaze.x, finalGaze.y, finalGaze.z, gazeW);

            for (int i = 0; i < eyeRenderers.Count; i++)
            {
                var r = eyeRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(eyeMpb);
                eyeMpb.SetVector(PropGazeDirWS, gazeVec);
                r.SetPropertyBlock(eyeMpb);
            }
        }

        Transform ResolvePlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        static Transform FindBone(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindBone(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        float EvaluateBlinkEnvelope(float now, float dt)
        {
            const float closeDur = 0.055f;
            const float holdDur = 0.028f;
            const float openDur = 0.095f;
            const float totalDur = closeDur + holdDur + openDur;

            if (blinkClock < 0f && now >= nextBlinkAt)
            {
                blinkClock = 0f;
                pendingDoubleBlink = UnityEngine.Random.value < 0.22f;
            }
            if (blinkClock < 0f) return 0f;

            blinkClock += dt;
            if (blinkClock >= totalDur)
            {
                blinkClock = -1f;
                if (pendingDoubleBlink)
                {
                    pendingDoubleBlink = false;
                    nextBlinkAt = now + UnityEngine.Random.Range(0.10f, 0.16f);
                }
                else
                {
                    nextBlinkAt = now + UnityEngine.Random.Range(2.4f, 5.8f);
                }
                return 0f;
            }

            if (blinkClock < closeDur)
                return Mathf.SmoothStep(0f, 100f, blinkClock / closeDur);
            if (blinkClock < closeDur + holdDur)
                return 100f;
            return Mathf.SmoothStep(100f, 0f, (blinkClock - closeDur - holdDur) / openDur);
        }

        float SampleLiveVoicePhoneme(float now, bool isDialogueSpeaker, out float openA, out float roundOU, out float spreadEI, out string phonemeTag)
        {
            openA = 0f; roundOU = 0f; spreadEI = 0f; phonemeTag = "SIL";
            if (now >= nextAudioScanAt)
            {
                nextAudioScanAt = now + 1.2f;
                RefreshVoiceSources();
            }

            AudioSource active = null;
            if (isDialogueSpeaker && cachedDialogue2D != null && cachedDialogue2D.isPlaying)
                active = cachedDialogue2D;

            if (active == null && localAudio != null && localAudio.isPlaying)
                active = localAudio;

            if (active == null)
            {
                Vector3 myPos = transform.position;
                for (int i = 0; i < cachedWorld3D.Count; i++)
                {
                    var src = cachedWorld3D[i];
                    if (src != null && src.isPlaying && (src.transform.position - myPos).sqrMagnitude <= 9.0f)
                    {
                        active = src;
                        break;
                    }
                }
            }

            if (active == null) return 0f;
            try
            {
                active.GetOutputData(rmsBuf, 0);
                float sumSq = 0f;
                for (int i = 0; i < rmsBuf.Length; i++)
                    sumSq += rmsBuf[i] * rmsBuf[i];
                float rms = Mathf.Clamp01(Mathf.Sqrt(sumSq / rmsBuf.Length) * 5.2f);
                if (rms <= 0.02f) return 0f;

                // 多频段 FFT 声学共振峰拆解（针对 48kHz V12 真人情感语音区分 A/E/I/O/U 开口度与唇形！）
                active.GetSpectrumData(specBuf, 0, FFTWindow.Hamming);
                float lowE = 0f, midE = 0f, highE = 0f;
                for (int i = 1; i <= 5; i++) lowE += specBuf[i];      // ~180–950 Hz (F1: A / O / U)
                for (int i = 6; i <= 16; i++) midE += specBuf[i];     // ~1100–3000 Hz (F2: E / A / I)
                for (int i = 17; i <= 38; i++) highE += specBuf[i];   // ~3200–7100 Hz (F3: I / S / Sh)
                float totalE = Mathf.Max(lowE + midE + highE, 1e-5f);
                float rLow = lowE / totalE;
                float rMid = midE / totalE;
                float rHigh = highE / totalE;

                openA = Mathf.Clamp01((rLow * 0.65f + rMid * 0.55f) * 1.4f);
                roundOU = Mathf.Clamp01((rLow - rMid * 0.5f) * 1.8f);
                spreadEI = Mathf.Clamp01((rHigh * 1.4f + rMid * 0.45f));

                if (rHigh > 0.34f) phonemeTag = "I";
                else if (rLow > 0.58f && rMid < 0.25f) phonemeTag = "U";
                else if (rLow > 0.46f && rMid >= 0.25f) phonemeTag = "O";
                else if (rMid > 0.40f) phonemeTag = "E";
                else phonemeTag = "A";

                return rms;
            }
            catch
            {
                return 0f;
            }
        }

        void RefreshVoiceSources()
        {
            var vd = VoiceDirector.Instance;
            if (vd == null) return;
            if (cachedDialogue2D == null)
            {
                var t = vd.transform.Find("VoiceDirector_Dialogue2D");
                if (t != null) cachedDialogue2D = t.GetComponent<AudioSource>();
            }
            if (cachedWorld3D.Count == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    var t = vd.transform.Find($"VoiceDirector_World3D_{i}");
                    if (t != null)
                    {
                        var src = t.GetComponent<AudioSource>();
                        if (src != null) cachedWorld3D.Add(src);
                    }
                }
            }
        }

        void ApplyWeightsToMeshes()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.smr == null) continue;
                if (s.blinkIdx >= 0)    s.smr.SetBlendShapeWeight(s.blinkIdx, curBlinkW);
                if (s.jawIdx >= 0)      s.smr.SetBlendShapeWeight(s.jawIdx, curJawW);
                if (s.browIdx >= 0)     s.smr.SetBlendShapeWeight(s.browIdx, curBrowW);
                if (s.smileIdx >= 0)    s.smr.SetBlendShapeWeight(s.smileIdx, curSmileW);
                if (s.ouIdx >= 0)       s.smr.SetBlendShapeWeight(s.ouIdx, curOuW);
                if (s.eiIdx >= 0)       s.smr.SetBlendShapeWeight(s.eiIdx, curEiW);
                if (s.surpriseIdx >= 0) s.smr.SetBlendShapeWeight(s.surpriseIdx, curSurpriseW);
                if (s.sorrowIdx >= 0)   s.smr.SetBlendShapeWeight(s.sorrowIdx, curSorrowW);
                if (s.squintIdx >= 0)   s.smr.SetBlendShapeWeight(s.squintIdx, curSquintW);
            }
        }

        static int FindShapeIndex(Mesh m, string nameA, string nameB = null)
        {
            int idx = m.GetBlendShapeIndex(nameA);
            if (idx >= 0) return idx;
            if (!string.IsNullOrEmpty(nameB))
            {
                idx = m.GetBlendShapeIndex(nameB);
                if (idx >= 0) return idx;
            }
            // Fallback partial match for FBX importer prefixes
            for (int i = 0; i < m.blendShapeCount; i++)
            {
                string bn = m.GetBlendShapeName(i);
                if (bn.EndsWith(nameA, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(nameB) && bn.EndsWith(nameB, StringComparison.OrdinalIgnoreCase)))
                    return i;
            }
            return -1;
        }
    }
}
