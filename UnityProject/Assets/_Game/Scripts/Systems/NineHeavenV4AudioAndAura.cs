using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 级动画关键帧音效（Foley）+ 顿帧后处理联动 + Boss 气场粒子驱动器（NineHeavenV4AudioAndAura）：
    /// 独立 .cs 文件确保 Windows 打包 Standalone Build 中 100% 注册 MonoScript！
    /// </summary>
    public sealed class NineHeavenV4AudioAndAura : MonoBehaviour
    {
        Animator anim;
        Transform visualRoot;
        string charId;
        float charHeight = 1.9f;
        bool isNpc;
        MythEnemyBase enemyAi;

        float lastCycleFrac = -1f;
        string lastStepClip = "";
        float nextAuraEmitAt;
        int footstepEventsFired;
        int combatCuesFired;
        Renderer[] eyeAlertRenderers;
        MaterialPropertyBlock eyeAlertMpb;
        float eyeAlertTimer;
        Color eyeAlertColor = new Color(2.8f, 0.72f, 0.14f, 1f);
        static readonly int PropAlertGlint = Shader.PropertyToID("_AlertGlint");
        static readonly int PropAlertColor = Shader.PropertyToID("_AlertColor");

        public int FootstepEventsFired => footstepEventsFired;
        public int CombatCuesFired => combatCuesFired;

        public void Configure(Animator a, Transform visRoot, string cid, float heightMeters, bool npc, MythEnemyBase ai)
        {
            anim = a;
            visualRoot = visRoot;
            charId = cid;
            charHeight = Mathf.Max(heightMeters, 0.8f);
            isNpc = npc;
            enemyAi = ai;
            if (visRoot != null)
            {
                var list = new List<Renderer>();
                foreach (var r in visRoot.GetComponentsInChildren<Renderer>(true))
                    if (r != null && r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0)
                        list.Add(r);
                eyeAlertRenderers = list.ToArray();
            }
            eyeAlertMpb = new MaterialPropertyBlock();
        }

        public void PlayWindupCue(bool isPhase2OrMagic = false)
        {
            if (!Application.isPlaying) return;
            TriggerTelegraphGlint(isPhase2OrMagic);

            float atten = ListenerAttenuation(28f);
            if (atten <= 0.02f) return;
            combatCuesFired++;
            string clip = isPhase2OrMagic ? "CombatAudio/EyeCharge" : "CombatAudio/FireDemonLift";
            float pitch = charHeight >= 3.2f ? 0.80f : (charHeight >= 2.2f ? 0.94f : 1.08f);
            NineHeavenAudioDirector.EnsureExists()?.PlayOneShot(clip, 0.56f * atten, pitch + UnityEngine.Random.Range(-0.04f, 0.04f));
        }

        public void TriggerTelegraphGlint(bool isPhase2OrMagic)
        {
            eyeAlertTimer = isPhase2OrMagic ? 0.48f : 0.36f;
            if (charId == "08_Kui" || charId == "06_Qinyuan")
                eyeAlertColor = new Color(0.55f, 2.20f, 3.80f, 1f);
            else if (charId == "07_Bifang" || isPhase2OrMagic)
                eyeAlertColor = new Color(3.60f, 0.95f, 0.16f, 1f);
            else
                eyeAlertColor = new Color(2.60f, 1.85f, 0.58f, 1f);

            Vector3 glintPos = transform.position + Vector3.up * (charHeight * 0.78f) + transform.forward * (charHeight * 0.28f);
            if (visualRoot != null)
            {
                var tip = FindGlintAnchor(visualRoot);
                if (tip != null) glintPos = tip.position;
            }
            Color sparkCol = (charId == "08_Kui" || charId == "06_Qinyuan")
                ? new Color(0.58f, 0.92f, 1.0f, 1f)
                : (isPhase2OrMagic ? new Color(1.0f, 0.52f, 0.14f, 1f) : new Color(1.0f, 0.92f, 0.62f, 1f));
            Vfx.HitSpark(glintPos, sparkCol, isPhase2OrMagic ? 7 : 5, isPhase2OrMagic ? 2.4f : 1.75f);
        }

        static Transform FindGlintAnchor(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                string n = t.name;
                if (n == "BladeTip" || n == "WeaponTip") return t;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && (t.name == "RightHand" || t.name == "Head")) return t;
            return null;
        }

        void TickTelegraphEyeGlint()
        {
            if (eyeAlertRenderers == null || eyeAlertRenderers.Length == 0 || eyeAlertMpb == null) return;
            if (eyeAlertTimer <= 0f) return;
            eyeAlertTimer = Mathf.Max(0f, eyeAlertTimer - Time.unscaledDeltaTime);
            float k = Mathf.Clamp01(eyeAlertTimer / 0.36f);
            float glintVal = k * k * 2.8f;
            for (int i = 0; i < eyeAlertRenderers.Length; i++)
            {
                var r = eyeAlertRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(eyeAlertMpb);
                eyeAlertMpb.SetFloat(PropAlertGlint, glintVal);
                eyeAlertMpb.SetColor(PropAlertColor, eyeAlertColor);
                r.SetPropertyBlock(eyeAlertMpb);
            }
        }

        public void PlaySlashWhoosh(bool heavy)
        {
            if (!Application.isPlaying) return;
            float atten = ListenerAttenuation(26f);
            if (atten <= 0.02f) return;
            combatCuesFired++;
            string clip = heavy ? "CombatAudio/FireDemonCut" : $"StaffAudio/Swing{UnityEngine.Random.Range(0, 5)}";
            float pitch = charHeight >= 3.5f ? 0.74f : (heavy ? 0.88f : 0.98f);
            NineHeavenAudioDirector.EnsureExists()?.PlayOneShot(clip, (heavy ? 0.72f : 0.52f) * atten, pitch + UnityEngine.Random.Range(-0.05f, 0.05f));
        }

        public void PlayBeastSkillCue(string skillKind)
        {
            if (!Application.isPlaying) return;
            float atten = ListenerAttenuation(32f);
            if (atten <= 0.02f) return;
            combatCuesFired++;
            string clip = skillKind == "Fire" ? "CombatAudio/FlameStorm"
                        : (skillKind == "Dash" ? "CombatAudio/FlameDash"
                        : (skillKind == "Lightning" ? "CombatAudio/EyeStrike" : "CombatAudio/FireDemonLand"));
            NineHeavenAudioDirector.EnsureExists()?.PlayOneShot(clip, 0.74f * atten, UnityEngine.Random.Range(0.92f, 1.04f));
        }

        public void PlayShieldClang(Vector3 sparkPos)
        {
            if (!Application.isPlaying) return;
            combatCuesFired++;
            float atten = ListenerAttenuation(24f);
            if (atten > 0.02f)
            {
                var ad = NineHeavenAudioDirector.EnsureExists();
                ad?.PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.58f * atten, UnityEngine.Random.Range(1.36f, 1.48f));
                ad?.PlayOneShot("StaffAudio/Stone", 0.52f * atten, UnityEngine.Random.Range(1.08f, 1.18f));
            }
            if (atten > 0.35f)
            {
                Vfx3AImpactPostFx.EnsureExists();
                CombatFeelJuice.TriggerDataDriven(0.045f, 0.16f, -transform.forward);
            }
        }

        public void PlayBrokenAxeSpectacle(Vector3 bladePos)
        {
            if (!Application.isPlaying) return;
            combatCuesFired++;
            Vfx3AImpactPostFx.EnsureExists();
            CombatFeelJuice.TriggerStaggerBreak(bladePos, isBoss: true);
            NineHeavenAudioDirector.EnsureExists()?.PlayOneShot("CombatAudio/StaffComboSmashImpact", 0.90f, 0.82f);
        }

        void Update()
        {
            if (!Application.isPlaying || anim == null) return;
            if (enemyAi != null && enemyAi.IsDead) return;

            TickAnimationKeyedFootsteps();
            TickBossAmbientAura();
            TickTelegraphEyeGlint();
        }

        void TickAnimationKeyedFootsteps()
        {
            var st = anim.GetCurrentAnimatorStateInfo(0);
            string clip = "";
            if (st.IsName("Walk")) clip = "Walk";
            else if (st.IsName("Run")) clip = "Run";
            else if (st.IsName("PatrolWalk")) clip = "PatrolWalk";
            else if (st.IsName("HopMove")) clip = "HopMove";
            else if (st.IsName("ChargeAttack")) clip = "ChargeAttack";

            if (string.IsNullOrEmpty(clip))
            {
                lastStepClip = "";
                lastCycleFrac = -1f;
                return;
            }

            float frac = Mathf.Repeat(st.normalizedTime, 1f);
            if (clip != lastStepClip)
            {
                lastStepClip = clip;
                lastCycleFrac = frac;
                return;
            }

            bool crossed = false;
            if (clip == "HopMove")
            {
                crossed = CrossedPhase(lastCycleFrac, frac, 0.54f);
            }
            else
            {
                crossed = CrossedPhase(lastCycleFrac, frac, 0.18f) || CrossedPhase(lastCycleFrac, frac, 0.68f);
            }
            lastCycleFrac = frac;
            if (!crossed) return;

            footstepEventsFired++;
            float maxDist = charHeight >= 3.0f ? 28f : 16f;
            float atten = ListenerAttenuation(maxDist);
            if (atten <= 0.02f) return;

            int idx = UnityEngine.Random.Range(0, 3);
            float pitch = charHeight >= 4.2f ? 0.58f
                        : (charHeight >= 3.0f ? 0.66f
                        : (charHeight >= 2.0f ? 0.80f : 0.98f));
            float vol = (charHeight >= 3.0f ? 0.62f : (isNpc ? 0.22f : 0.38f)) * atten;
            NineHeavenAudioDirector.EnsureExists()?.PlayOneShot($"NineHeavenAudio/SFX_Step_Stone_{idx}", vol, pitch + UnityEngine.Random.Range(-0.04f, 0.04f));

            if (charHeight >= 2.4f && (clip == "Run" || clip == "HopMove" || clip == "ChargeAttack" || charHeight >= 3.6f))
            {
                NineHeavenV4ImpactFx.SpawnFootstepDust(transform.position + UnityEngine.Random.insideUnitSphere * 0.25f, charHeight * 0.16f);
                if (charHeight >= 3.4f && atten > 0.45f)
                    NineHeavenV4ImpactFx.TriggerMicroCameraShake(transform.position, 0.22f);
            }
        }

        void TickBossAmbientAura()
        {
            if (isNpc || enemyAi == null || !enemyAi.IsEngaged) return;
            if (Time.time < nextAuraEmitAt) return;

            if (charId == "01_Julingshen")
            {
                nextAuraEmitAt = Time.time + 0.32f;
                Vector3 p = transform.position + Vector3.up * UnityEngine.Random.Range(1.2f, 4.1f) + UnityEngine.Random.insideUnitSphere * 0.9f;
                Vfx.HitSpark(p, InkGoldUI.GoldBright, 3, 1.6f);
            }
            else if (charId == "07_Bifang")
            {
                nextAuraEmitAt = Time.time + 0.28f;
                Vector3 p = transform.position + Vector3.up * UnityEngine.Random.Range(1.0f, 2.8f) + UnityEngine.Random.insideUnitSphere * 0.85f;
                Vfx.HitSpark(p, new Color(1.0f, 0.42f, 0.12f, 1f), 4, 2.1f);
            }
            else if (charId == "08_Kui")
            {
                nextAuraEmitAt = Time.time + 0.30f;
                Vector3 p = transform.position + Vector3.up * UnityEngine.Random.Range(1.1f, 3.2f) + UnityEngine.Random.insideUnitSphere * 0.95f;
                Vfx.HitSpark(p, new Color(0.42f, 0.84f, 1.0f, 1f), 4, 2.4f);
            }
        }

        static bool CrossedPhase(float prev, float cur, float target)
        {
            if (cur >= prev) return prev < target && cur >= target;
            return prev < target || cur >= target;
        }

        float ListenerAttenuation(float maxDist)
        {
            var cam = Camera.main;
            if (cam == null) return 0.6f;
            float d = Vector3.Distance(cam.transform.position, transform.position);
            return 1f - Mathf.Clamp01(d / Mathf.Max(maxDist, 1f));
        }
    }
}
