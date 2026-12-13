using UnityEngine;
using Zaomeng.Systems.AI;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 级 Boss 战天象光影演出导演（NineHeavenV4BossDrama）：
    /// 独立 .cs 文件确保 Windows 打包 Standalone Build 中 100% 注册 MonoScript！
    /// </summary>
    public sealed class NineHeavenV4BossDrama : MonoBehaviour
    {
        string charId;
        MythEnemyBase enemyAi;

        Light sunLight;
        Color origSunColor;
        float origSunIntensity;
        Color origFogColor;
        bool origCaptured;
        bool moodApplied;

        float activeBlend;
        float flashTimer;
        Color flashColor = Color.white;
        float flashIntensityBoost = 1.4f;

        public bool IsDramaReady => !string.IsNullOrEmpty(charId);

        public void Configure(string cid, MythEnemyBase ai)
        {
            charId = cid;
            enemyAi = ai;
        }

        public void TriggerSkillFlash(Color col, float boost = 1.5f, float dur = 0.14f)
        {
            if (!Application.isPlaying) return;
            flashColor = col;
            flashIntensityBoost = Mathf.Clamp(boost, 0.5f, 2.4f);
            flashTimer = Mathf.Max(flashTimer, dur);
        }

        void Update()
        {
            if (!Application.isPlaying || enemyAi == null) return;
            bool engaged = enemyAi.IsEngaged && !enemyAi.IsDead;
            bool inRange = engaged && IsPlayerNear(30f);

            if (inRange && !origCaptured)
                CaptureSceneLight();
            if (!origCaptured || sunLight == null) return;

            bool phase3 = enemyAi is JulingshenBossAI jl3 && jl3.BossPhase >= 3;
            bool phase2 = enemyAi is JulingshenBossAI jl && (
                jl.BossPhase >= 2 ||
                jl.CurrentState == JulingshenBossAI.BossState.Phase2Roar ||
                jl.CurrentState == JulingshenBossAI.BossState.P2_GatebreakerCharge ||
                jl.CurrentState == JulingshenBossAI.BossState.P2_GatebreakerRelease ||
                jl.CurrentState == JulingshenBossAI.BossState.P2_PhoenixCombo ||
                jl.CurrentState == JulingshenBossAI.BossState.P2_GaleWaveCast);

            float targetBlend = inRange ? (charId == "01_Julingshen" ? (phase3 ? 1.0f : (phase2 ? 0.78f : 0.42f)) : 0.85f) : 0f;
            activeBlend = Mathf.MoveTowards(activeBlend, targetBlend, Time.unscaledDeltaTime * 1.4f);
            if (flashTimer > 0f) flashTimer = Mathf.Max(0f, flashTimer - Time.unscaledDeltaTime);

            if (activeBlend <= 0.005f && flashTimer <= 0.001f)
            {
                if (moodApplied) RestoreSceneLight();
                return;
            }

            moodApplied = true;
            Color moodSun = origSunColor;
            float moodInt = origSunIntensity;
            Color moodFog = origFogColor;

            if (charId == "01_Julingshen")
            {
                if (phase3)
                {
                    // 三阶段「巨灵法相·天威降世」：乌云压境暗雷金天象，反衬金轮神环与熔金战损甲！
                    moodSun = Color.Lerp(origSunColor, new Color(0.95f, 0.56f, 0.24f), 0.72f);
                    moodInt = origSunIntensity * 0.66f;
                    moodFog = Color.Lerp(origFogColor, new Color(0.18f, 0.12f, 0.10f), 0.62f);
                }
                else
                {
                    moodSun = Color.Lerp(origSunColor, new Color(1.0f, 0.78f, 0.52f), 0.55f);
                    moodInt = origSunIntensity * 0.88f;
                    moodFog = Color.Lerp(origFogColor, new Color(0.32f, 0.22f, 0.14f), 0.35f);
                }
            }
            else if (charId == "07_Bifang")
            {
                moodSun = Color.Lerp(origSunColor, new Color(1.0f, 0.62f, 0.42f), 0.60f);
                moodInt = origSunIntensity * 0.90f;
                moodFog = Color.Lerp(origFogColor, new Color(0.38f, 0.16f, 0.10f), 0.40f);
            }
            else if (charId == "08_Kui")
            {
                moodSun = Color.Lerp(origSunColor, new Color(0.62f, 0.76f, 0.96f), 0.65f);
                moodInt = origSunIntensity * 0.78f;
                moodFog = Color.Lerp(origFogColor, new Color(0.14f, 0.20f, 0.30f), 0.45f);
            }

            Color curSun = Color.Lerp(origSunColor, moodSun, activeBlend);
            float curInt = Mathf.Lerp(origSunIntensity, moodInt, activeBlend);
            Color curFog = Color.Lerp(origFogColor, moodFog, activeBlend);

            if (flashTimer > 0f)
            {
                float fk = Mathf.Clamp01(flashTimer / 0.14f);
                curSun = Color.Lerp(curSun, flashColor, fk * 0.75f);
                curInt += flashIntensityBoost * fk;
            }

            sunLight.color = curSun;
            sunLight.intensity = curInt;
            if (RenderSettings.fog) RenderSettings.fogColor = curFog;
        }

        void OnDisable() { RestoreSceneLight(); }
        void OnDestroy() { RestoreSceneLight(); }

        void CaptureSceneLight()
        {
            if (RenderSettings.sun != null) sunLight = RenderSettings.sun;
            else
            {
                foreach (var l in FindObjectsOfType<Light>())
                    if (l != null && l.type == LightType.Directional && l.enabled) { sunLight = l; break; }
            }
            if (sunLight == null) return;
            origSunColor = sunLight.color;
            origSunIntensity = sunLight.intensity;
            origFogColor = RenderSettings.fogColor;
            origCaptured = true;
        }

        void RestoreSceneLight()
        {
            if (!origCaptured || !moodApplied) return;
            moodApplied = false;
            if (sunLight != null)
            {
                sunLight.color = origSunColor;
                sunLight.intensity = origSunIntensity;
            }
            if (RenderSettings.fog) RenderSettings.fogColor = origFogColor;
        }

        bool IsPlayerNear(float maxDist)
        {
            var cam = Camera.main;
            return cam != null && Vector3.Distance(cam.transform.position, transform.position) <= maxDist;
        }
    }
}
