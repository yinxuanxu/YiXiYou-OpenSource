using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Settings;

namespace Zaomeng
{
    /// <summary>
    /// 播放战斗音频资源、V3.1 48kHz 东方 UI Foley 拟音、交响 Stinger 与程序化提示音。
    /// - 优先热加载会话 D 的 Resources/Audio/UI3A/* (10 条 48kHz 东方 UI Foley) 与会话 E 的 Resources/Audio/Stingers/* (4 条交响 Stinger)；
    /// - 缺失时 0 报错平滑回退现有 CombatAudio / 程序化提示音；退出/切场期间自动禁建宿主，杜绝场景泄漏。
    /// </summary>
    public static class Sfx
    {
        const int SR = 44100;

        public const string CueUiHoverInkSwish       = "UI_Hover_InkSwish";
        public const string CueUiClickJadeTap        = "UI_Click_JadeTap";
        public const string CueUiTabScrollTurn       = "UI_Tab_ScrollTurn";
        public const string CueUiEquipBronzeClink    = "UI_Equip_BronzeClink";
        public const string CueUiKintsugiCrackAwaken = "UI_Kintsugi_CrackAwaken";
        public const string CueUiKintsugiFullSeal    = "UI_Kintsugi_FullSeal";
        public const string CueUiShrineIncenseBell   = "UI_Shrine_IncenseBell";
        public const string CueUiBossAlertGong       = "UI_Boss_AlertGong";
        public const string CueUiLevelUpChime        = "UI_LevelUp_Chime";
        public const string CueUiErrorWoodBlock      = "UI_Error_WoodBlock";

        public const string StingerTierDiscovery  = "Stinger_TierDiscovery";
        public const string StingerBossPhase2     = "Stinger_BossPhase2";
        public const string StingerBossVictory    = "Stinger_BossVictory";
        public const string StingerWukongFallen   = "Stinger_WukongFallen";

        // 会话 D V21 真录音室 Combat3A 战斗核心音效槽位（Resources/Audio/Combat3A/）
        public const string C3aSeeThroughParry    = "SFX_SeeThrough_Parry";
        public const string C3aSeeThroughCounter  = "SFX_SeeThrough_Counter";
        public const string C3aStaffSpinLoop      = "SFX_StaffSpin_Loop";
        public const string C3aStaffSpinDeflect   = "SFX_StaffSpin_Deflect";
        public const string C3aGourdDrink         = "SFX_Gourd_Drink";
        public const string C3aHairCloneSummon    = "SFX_HairClone_Summon";

        // 会话 D V21 真录音室 Traversal 探索与筋斗云 Foley 槽位（Resources/Audio/Traversal/）
        public const string TrvCloudMountBurst    = "TRV_Cloud_MountBurst";
        public const string TrvCloudDiveWhoosh    = "TRV_Cloud_DiveWhoosh";
        public const string TrvCloudSlamImpact    = "TRV_Cloud_SlamImpact";
        public const string TrvCloudWindLoop      = "TRV_Cloud_WindLoop";
        public const string TrvLandHeavyThud      = "TRV_Land_HeavyThud";
        public const string TrvLedgeGrab          = "TRV_Ledge_VaultScrape";
        public const string TrvLedgeVaultLand     = "TRV_Land_HeavyThud";
        public const string TrvPropPotBreak       = "TRV_Prop_PotBreak";
        public const string TrvPropCrateBreak     = "TRV_Prop_CrateBreak";

        // 会话 D V21 真录音室第一幕幽冥镇关使 Boss 拟音槽位（Resources/Audio/UnderworldBoss/）
        public const string UwBossChainDrag       = "UW_Boss_ChainDrag";
        public const string UwBossGateOpen        = "UW_Boss_GateOpen";
        public const string UwBossHeavySlash      = "UW_Boss_HeavySlash";
        public const string UwBossSoulBurst       = "UW_Boss_SoulBurst";

        static AudioClip hit, heavyHit, skill, ultimate, noMana, unlock, dodgeClip, perfectDodgeClip;
        static AudioSource[] pool;
        static int next;
        static GameObject host;
        static bool isQuitting;
        static bool quitHooked;
        static readonly AudioClip[] swings = new AudioClip[5], contacts = new AudioClip[3], heavyContacts = new AudioClip[3];
        static readonly float[] swingVolume = { .47f, .48f, .51f, .46f, .56f };
        static int contactIndex, heavyIndex;
        static readonly Dictionary<string, AudioClip> combatClips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, AudioClip> ui3aClips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, AudioClip> stingerClips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, AudioClip> studioBankClips = new Dictionary<string, AudioClip>();
        static readonly string[] enemyDeathVariants = { "EnemyDeath0", "EnemyDeath1", "EnemyDeath2" };
        static int nextEnemyDeath;

        public static void CombatCue(string name, float volume, float pitchVariation = 0f)
        {
            if (!combatClips.TryGetValue(name, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>("CombatAudio/" + name);
                combatClips[name] = clip;
            }
            float pitch = pitchVariation > 0f ? Random.Range(1f - pitchVariation, 1f + pitchVariation) : 1f;
            Play(clip, volume, pitch);
        }

        public static void CombatCuePitch(string name, float volume, float exactPitch, float pitchJitter = 0.02f)
        {
            if (!combatClips.TryGetValue(name, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>("CombatAudio/" + name);
                combatClips[name] = clip;
            }
            float jitter = pitchJitter > 0f ? Random.Range(-pitchJitter, pitchJitter) : 0f;
            Play(clip, volume, Mathf.Max(0.4f, exactPitch + jitter));
        }

        /// <summary>优先热加载 Resources/Audio/UI3A/&lt;cueName&gt;（会话 D 48kHz 东方 UI Foley），未入库时返回 false 供平滑回退。</summary>
        public static bool TryPlayUi3AFoley(string cueName, float volume = 0.62f, float pitch = 1f, float pitchJitter = 0.02f)
        {
            if (string.IsNullOrEmpty(cueName) || isQuitting || !Application.isPlaying) return false;
            if (!ui3aClips.TryGetValue(cueName, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>("Audio/UI3A/" + cueName);
                ui3aClips[cueName] = clip;
            }
            if (clip == null) return false;
            float p = pitchJitter > 0f ? pitch + Random.Range(-pitchJitter, pitchJitter) : pitch;
            Play(clip, volume, Mathf.Clamp(p, 0.5f, 1.8f), ignoreTimeScale: true);
            return true;
        }

        /// <summary>优先热加载 Resources/Audio/Stingers/&lt;stingerName&gt;（会话 E 交响 Stinger）。</summary>
        public static bool PlayStinger(string stingerName, float volume = 0.74f)
        {
            if (string.IsNullOrEmpty(stingerName) || isQuitting || !Application.isPlaying) return false;
            if (!stingerClips.TryGetValue(stingerName, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>("Audio/Stingers/" + stingerName);
                stingerClips[stingerName] = clip;
            }
            if (clip == null) return false;
            Play(clip, volume, 1f, ignoreTimeScale: true, useBgmScale: true);
            return true;
        }

        static bool TryPlayStudioBank(string folder, string cueName, float volume, float pitch, float pitchJitter, bool ignoreTimeScale = false)
        {
            if (string.IsNullOrEmpty(cueName) || isQuitting || !Application.isPlaying) return false;
            string key = folder + "/" + cueName;
            if (!studioBankClips.TryGetValue(key, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>(key);
                studioBankClips[key] = clip; // 负缓存防重复打磁盘，零报错
            }
            if (clip == null) return false;
            float p = pitchJitter > 0f ? pitch + Random.Range(-pitchJitter, pitchJitter) : pitch;
            Play(clip, volume, Mathf.Clamp(p, 0.55f, 1.75f), ignoreTimeScale: ignoreTimeScale);
            return true;
        }

        /// <summary>优先热加载会话 D V21 真录音室战斗音效（Resources/Audio/Combat3A/），缺失静默返回 false。</summary>
        public static bool PlayCombat3ACue(string cueName, float volume = 0.78f, float pitch = 1f, float pitchJitter = 0.03f)
        {
            return TryPlayStudioBank("Audio/Combat3A", cueName, volume, pitch, pitchJitter);
        }

        /// <summary>优先热加载会话 D V21 真录音室探索/筋斗云/碎坛 Foley（Resources/Audio/Traversal/），缺失静默返回 false。</summary>
        public static bool PlayTraversalCue(string cueName, float volume = 0.72f, float pitch = 1f, float pitchJitter = 0.04f)
        {
            return TryPlayStudioBank("Audio/Traversal", cueName, volume, pitch, pitchJitter);
        }

        /// <summary>优先热加载会话 D V21 第一幕幽冥镇关使 Boss 拟音（Resources/Audio/UnderworldBoss/），缺失静默返回 false。</summary>
        public static bool PlayUnderworldBossCue(string cueName, float volume = 0.80f, float pitch = 1f, float pitchJitter = 0.03f)
        {
            return TryPlayStudioBank("Audio/UnderworldBoss", cueName, volume, pitch, pitchJitter);
        }

        // ---------- 10 条 48kHz 东方 UI Foley（按《黑神话》克制音量体系校准：日常 UI 温和居底层，大仪式与识破铿锵通透） ----------
        public static void UiHover()
        {
            if (!TryPlayUi3AFoley(CueUiHoverInkSwish, 0.20f, 1.0f, 0.04f))
                Play(LoadCombatOrFallback(ref skill, "SkillChime", MakeSkill), 0.10f, Random.Range(1.28f, 1.36f), ignoreTimeScale: true);
        }

        public static void UiClick()
        {
            if (!TryPlayUi3AFoley(CueUiClickJadeTap, 0.34f, 1.0f, 0.03f))
                Play(LoadCombatOrFallback(ref skill, "SkillChime", MakeSkill), 0.24f, Random.Range(1.12f, 1.18f), ignoreTimeScale: true);
        }

        public static void UiTabTurn()
        {
            if (!TryPlayUi3AFoley(CueUiTabScrollTurn, 0.36f, 1.0f, 0.02f))
                Play(LoadCombatOrFallback(ref skill, "SkillChime", MakeSkill), 0.26f, Random.Range(0.98f, 1.04f), ignoreTimeScale: true);
        }

        public static void UiEquipClink()
        {
            if (!TryPlayUi3AFoley(CueUiEquipBronzeClink, 0.46f, 1.0f, 0.02f))
                Play(LoadCombatOrFallback(ref unlock, "UnlockChime", MakeUnlock), 0.36f, Random.Range(1.04f, 1.10f), ignoreTimeScale: true);
        }

        public static void UiKintsugiCrackAwaken()
        {
            if (!TryPlayUi3AFoley(CueUiKintsugiCrackAwaken, 0.68f, 1.0f, 0.02f))
                Play(LoadCombatOrFallback(ref unlock, "UnlockChime", MakeUnlock), 0.56f, 1.14f, ignoreTimeScale: true);
        }

        public static void UiKintsugiFullSeal()
        {
            if (!TryPlayUi3AFoley(CueUiKintsugiFullSeal, 0.82f, 1.0f, 0.0f))
            {
                Play(LoadCombatOrFallback(ref unlock, "UnlockChime", MakeUnlock), 0.72f, 0.96f, ignoreTimeScale: true);
                Play(LoadCombatOrFallback(ref heavyHit, "HeavyHitGeneric", MakeHeavy), 0.42f, 0.82f, ignoreTimeScale: true);
            }
        }

        public static void UiShrineIncenseBell()
        {
            if (!TryPlayUi3AFoley(CueUiShrineIncenseBell, 0.66f, 1.0f, 0.01f))
                Play(LoadCombatOrFallback(ref unlock, "UnlockChime", MakeUnlock), 0.54f, 0.92f, ignoreTimeScale: true);
        }

        public static void UiBossAlertGong(bool perilous = true)
        {
            if (!TryPlayUi3AFoley(CueUiBossAlertGong, perilous ? 0.78f : 0.48f, perilous ? 1.0f : 1.18f, 0.02f))
            {
                if (!combatClips.TryGetValue("EnemyUltimate", out AudioClip clip))
                {
                    clip = Resources.Load<AudioClip>("CombatAudio/EnemyUltimate");
                    combatClips["EnemyUltimate"] = clip;
                }
                Play(clip != null ? clip : LoadCombatOrFallback(ref skill, "SkillChime", MakeSkill),
                    perilous ? 0.38f : 0.24f, perilous ? 1.38f : 1.56f);
            }
        }

        public static void UiLevelUp()
        {
            if (!TryPlayUi3AFoley(CueUiLevelUpChime, 0.74f, 1.0f, 0.0f))
                Play(LoadCombatOrFallback(ref unlock, "UnlockChime", MakeUnlock), 0.66f, 1.05f, ignoreTimeScale: true);
        }

        public static void UiError()
        {
            if (!TryPlayUi3AFoley(CueUiErrorWoodBlock, 0.38f, 1.0f, 0.03f))
                Play(LoadCombatOrFallback(ref noMana, "NoMana", MakeNoMana), 0.32f, 1.0f, ignoreTimeScale: true);
        }

        public static void EnemyDeath(bool boss)
        {
            if (boss)
            {
                CombatCue("BossDeath", .59f);
                return;
            }

            CombatCue(enemyDeathVariants[nextEnemyDeath], .46f, .055f);
            nextEnemyDeath = (nextEnemyDeath + 1) % enemyDeathVariants.Length;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStaticCache()
        {
            hit = heavyHit = skill = ultimate = noMana = unlock = dodgeClip = perfectDodgeClip = null;
            pool = null;
            host = null;
            isQuitting = false;
            next = contactIndex = heavyIndex = nextEnemyDeath = 0;
            for (int i = 0; i < swings.Length; i++) swings[i] = null;
            for (int i = 0; i < contacts.Length; i++) contacts[i] = null;
            for (int i = 0; i < heavyContacts.Length; i++) heavyContacts[i] = null;
            combatClips.Clear();
            ui3aClips.Clear();
            stingerClips.Clear();
            studioBankClips.Clear();
            if (!quitHooked)
            {
                quitHooked = true;
                Application.quitting += HandleApplicationQuitting;
            }
        }

        static void HandleApplicationQuitting()
        {
            isQuitting = true;
        }

        static void PlayStaffVariant(string name, AudioClip[] clips, ref int index, float volume)
        {
            int slot = index;
            index = (index + 1) % clips.Length;
            if (clips[slot] == null) clips[slot] = Resources.Load<AudioClip>("StaffAudio/" + name + slot);
            Play(clips[slot], volume, Random.Range(0.965f, 1.035f));
        }

        public static void StaffSwing(int comboIndex)
        {
            if (comboIndex < 0 || comboIndex >= swings.Length) return;
            if (swings[comboIndex] == null)
                swings[comboIndex] = Resources.Load<AudioClip>("StaffAudio/Swing" + comboIndex);
            Play(swings[comboIndex], swingVolume[comboIndex] * .85f, Random.Range(0.97f, 1.03f));
        }

        public static void StaffGround()
        {
            CombatCue("StaffSmashImpact", .82f, .018f);
        }

        public static void StaffContact(bool heavy)
        {
            if (heavy) PlayStaffVariant("Heavy", heavyContacts, ref heavyIndex, .65f);
            else PlayStaffVariant("Light", contacts, ref contactIndex, .52f);
        }

        static bool EnsureHost()
        {
            if (isQuitting || !Application.isPlaying) return false;
            if (host != null) return true;
            host = new GameObject("SfxHost");
            Object.DontDestroyOnLoad(host);
            pool = new AudioSource[16];
            for (int i = 0; i < pool.Length; i++)
            {
                var src = host.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                pool[i] = src;
            }
            return true;
        }

        static AudioSource Next()
        {
            if (!EnsureHost()) return null;
            var src = pool[next];
            next = (next + 1) % pool.Length;
            return src;
        }

        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f, bool ignoreTimeScale = false, bool useBgmScale = false)
        {
            if (clip == null || isQuitting || !Application.isPlaying) return;
            var src = Next();
            if (src == null) return;
            src.ignoreListenerPause = ignoreTimeScale;
            src.pitch = pitch;
            float volScale = useBgmScale ? GameSettingsManager.BgmVolume : GameSettingsManager.SfxVolume;
            src.volume = Mathf.Clamp01(volume * volScale);
            src.clip = clip;
            src.Play();
        }

        static AudioClip LoadCombatOrFallback(ref AudioClip slot, string combatAudioName, System.Func<AudioClip> fallback)
        {
            if (slot != null) return slot;
            slot = Resources.Load<AudioClip>("CombatAudio/" + combatAudioName);
            if (slot == null && fallback != null) slot = fallback();
            return slot;
        }

        // ---------- 各音效（优先加载 CombatAudio/*.wav 3A Foley，缺失时平滑回退程序化合成音） ----------
        public static void Hit(float volume = 0.55f) { Play(LoadCombatOrFallback(ref hit, "HitGeneric", MakeHit), volume, Random.Range(0.94f, 1.06f)); }
        public static void HeavyHit() { Play(LoadCombatOrFallback(ref heavyHit, "HeavyHitGeneric", MakeHeavy), 0.82f, Random.Range(0.95f, 1.05f)); }
        public static void Skill() { Play(LoadCombatOrFallback(ref skill, "SkillChime", MakeSkill), 0.58f, Random.Range(0.97f, 1.03f)); }
        public static void Ultimate() { Play(LoadCombatOrFallback(ref ultimate, "EnemyUltimate", MakeUltimate), 0.84f, Random.Range(0.97f, 1.03f)); }
        public static void NoMana() { Play(LoadCombatOrFallback(ref noMana, "NoMana", MakeNoMana), 0.36f); }
        public static void Unlock() { Play(LoadCombatOrFallback(ref unlock, "UnlockChime", MakeUnlock), 0.64f); }
        public static void Dodge() { Play(LoadCombatOrFallback(ref dodgeClip, "Dodge", MakeDodge), 0.58f, Random.Range(0.94f, 1.06f)); }
        public static void PerfectDodge() { Play(LoadCombatOrFallback(ref perfectDodgeClip, "PerfectDodge", MakePerfectDodge), 0.84f); }

        // ---------- 合成 ----------
        static AudioClip Build(string name, float seconds, System.Func<float, float> gen)
        {
            int n = Mathf.CeilToInt(SR * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                data[i] = Mathf.Clamp(gen(t), -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Noise() { return Random.Range(-1f, 1f); }

        static AudioClip MakeHit()
        {
            return Build("sfx_hit", 0.14f, t =>
            {
                float env = Mathf.Exp(-t * 55f);
                float body = Mathf.Sin(2f * Mathf.PI * 170f * t) * 0.7f;
                float crack = Noise() * 0.55f * Mathf.Exp(-t * 120f);
                return (body + crack) * env;
            });
        }

        static AudioClip MakeHeavy()
        {
            return Build("sfx_heavy", 0.28f, t =>
            {
                float env = Mathf.Exp(-t * 18f);
                float low = Mathf.Sin(2f * Mathf.PI * (95f - t * 40f) * t) * 0.9f;
                float grit = Noise() * 0.35f * Mathf.Exp(-t * 30f);
                return (low + grit) * env;
            });
        }

        static AudioClip MakeSkill()
        {
            return Build("sfx_skill", 0.30f, t =>
            {
                float env = Mathf.Exp(-t * 9f);
                float f = Mathf.Lerp(320f, 980f, Mathf.Clamp01(t / 0.22f));
                float tone = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f;
                float air = Noise() * 0.3f * Mathf.Exp(-t * 14f);
                return (tone + air) * env;
            });
        }

        static AudioClip MakeUltimate()
        {
            return Build("sfx_ultimate", 0.75f, t =>
            {
                float env = Mathf.Exp(-t * 4.5f);
                float sub = Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.85f;
                float f = Mathf.Lerp(180f, 520f, Mathf.Clamp01(t / 0.4f));
                float mid = Mathf.Sin(2f * Mathf.PI * f * t) * 0.35f;
                float rumble = Noise() * 0.25f * Mathf.Exp(-t * 6f);
                return (sub + mid + rumble) * env;
            });
        }

        static AudioClip MakeNoMana()
        {
            return Build("sfx_nomana", 0.12f, t =>
            {
                float env = Mathf.Exp(-t * 30f);
                float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 220f * t)) * 0.22f;
                return sq * env;
            });
        }

        static AudioClip MakeUnlock()
        {
            return Build("sfx_unlock", 0.55f, t =>
            {
                float n1 = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 8f);
                float t2 = Mathf.Max(0f, t - 0.14f);
                float n2 = Mathf.Sin(2f * Mathf.PI * 1320f * t2) * Mathf.Exp(-t2 * 7f);
                return (n1 * 0.35f + n2 * 0.4f);
            });
        }

        static AudioClip MakeDodge()
        {
            float lp = 0f;
            return Build("sfx_dodge", 0.15f, t =>
            {
                float attack = Mathf.Clamp01(t / 0.015f);
                float env = attack * Mathf.Exp(-t * 22f);
                lp = Mathf.Lerp(lp, Noise(), 0.28f);
                float whoosh = lp * 0.85f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 160f, t / 0.15f) * t) * 0.22f;
                return whoosh * env;
            });
        }

        static AudioClip MakePerfectDodge()
        {
            return Build("sfx_perfect_dodge", 0.42f, t =>
            {
                float bellEnv = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 8.5f);
                float chime = (Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.45f
                             + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.32f
                             + Mathf.Sin(2f * Mathf.PI * 1980f * t) * 0.18f) * bellEnv;
                float subFreq = Mathf.Lerp(130f, 65f, Mathf.Clamp01(t / 0.28f));
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * 0.42f * Mathf.Exp(-t * 7f);
                return chime + sub;
            });
        }
    }
}
