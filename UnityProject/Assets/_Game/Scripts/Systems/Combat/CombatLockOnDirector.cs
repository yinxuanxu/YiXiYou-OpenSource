using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Flight;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 《忆西游》3A 战斗目标锁定导演（对标《黑神话：悟空》/《只狼》锁定镜头与极简古铜菱形准星）：
    /// - 按 [鼠标中键] 或 [Tab] 锁定/解除锁定 24m 内最近可见强敌（同时支持新 MythEnemyBase 与旧 TravelEnemyAI）；
    /// - 锁定状态下按 [CapsLock] 或 [鼠标侧键] 顺次切换目标，目标阵亡/超距(30m)自动脱锁或平滑续锁；
    /// - 屏幕空间在目标胸口绘制抗锯齿古铜菱形微光准星（破防可处决时脉动朱砂色并提示「破·G」）；
    /// - 供 ThirdPersonCamera 消费平滑过肩锁敌追踪（不与任何技能键 Q/E/R/F/Z/X/T/H/Y/C 冲突）。
    /// </summary>
    public sealed class CombatLockOnDirector : MonoBehaviour
    {
        public static CombatLockOnDirector Instance { get; private set; }
        public static bool IsLocked => Instance != null && Instance.lockedTarget != null;

        public float maxLockDistance = 24f;
        public float breakDistance = 30f;

        Transform playerTf;
        Transform lockedTarget;
        Damageable lockedHealth;
        MythEnemyBase lockedMythEnemy;
        float lockedHeightOffset = 1.45f;
        float lockPulseTimer;

        static Texture2D reticleTex;
        static readonly List<Candidate> candidates = new List<Candidate>(32);

        // V3.1 极简菱形锁敌准星 UGUI 缓存（零 OnGUI、零每帧 GC）
        Canvas lockCanvas;
        CanvasGroup lockGroup;
        RectTransform lockCanvasRt;
        RectTransform reticleRt;
        RawImage reticleImg;
        GameObject execBadgeGo;
        Text execBadgeText;
        InputDeviceKind lastBadgeDevice = InputDeviceKind.KeyboardMouse;
        Camera cachedLockCam;

        struct Candidate
        {
            public Transform transform;
            public Damageable health;
            public MythEnemyBase myth;
            public float heightOffset;
            public float score;
            public float screenX;
        }

        public Transform CurrentTarget => lockedTarget;
        public MythEnemyBase CurrentMythEnemy => lockedMythEnemy;
        public bool IsCurrentTargetStaggered => lockedMythEnemy != null && !lockedMythEnemy.IsDead && lockedMythEnemy.IsStaggered;

        public Vector3 CurrentAimWorldPoint =>
            lockedTarget != null ? lockedTarget.position + Vector3.up * lockedHeightOffset : Vector3.zero;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            if (reticleTex != null)
            {
                Destroy(reticleTex);
                reticleTex = null;
            }
        }

        public static CombatLockOnDirector EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<CombatLockOnDirector>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<CombatLockOnDirector>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            if (!Application.isBatchMode) EnsureReticleUgui();
        }

        void EnsureReticleUgui()
        {
            if (lockCanvas != null) return;
            EnsureReticleTexture();
            lockCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_LockOnCanvas",
                Ui3ACanvasFactory.SortHudBase + 9, interactive: false, out lockGroup);
            lockCanvasRt = lockCanvas.GetComponent<RectTransform>();
            lockCanvas.enabled = false;

            reticleImg = Ui3ACanvasFactory.CreateRawImage(lockCanvas.transform, "Reticle",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(28f, 28f), reticleTex, Ui3ACanvasFactory.WarmGoldAccent);
            reticleRt = reticleImg.rectTransform;

            var badgeBg = Ui3ACanvasFactory.CreateImage(reticleRt, "ExecBadge",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(114f, 22f), Ui3ACanvasFactory.ObsidianSlot);
            Ui3ACanvasFactory.CreateBorderFrame(badgeBg.transform, Ui3ACanvasFactory.CinnabarAccent, 1f);
            execBadgeText = Ui3ACanvasFactory.CreateText(badgeBg.transform, "Txt",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "[G] 处决破甲",
                Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.CinnabarAccent, TextAnchor.MiddleCenter);
            execBadgeGo = badgeBg.gameObject;
            execBadgeGo.SetActive(false);
        }

        void LateUpdate()
        {
            UpdateReticleUgui();
        }

        void UpdateReticleUgui()
        {
            if (lockCanvas == null) return;
            bool show = !Ui3ACanvasFactory.UseLegacyOnGuiFallback && lockedTarget != null
                     && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen;
            if (!show)
            {
                if (lockCanvas.enabled) lockCanvas.enabled = false;
                return;
            }

            if (cachedLockCam == null || !cachedLockCam.isActiveAndEnabled)
                cachedLockCam = Camera.main;
            if (cachedLockCam == null)
            {
                if (lockCanvas.enabled) lockCanvas.enabled = false;
                return;
            }

            Vector3 sp = cachedLockCam.WorldToScreenPoint(CurrentAimWorldPoint);
            if (sp.z <= 0.2f)
            {
                if (lockCanvas.enabled) lockCanvas.enabled = false;
                return;
            }

            if (!lockCanvas.enabled) lockCanvas.enabled = true;
            Vector2 cSize = lockCanvasRt.sizeDelta;
            reticleRt.anchoredPosition = new Vector2(
                (sp.x / Mathf.Max(1f, Screen.width) - 0.5f) * cSize.x,
                (sp.y / Mathf.Max(1f, Screen.height) - 0.5f) * cSize.y);

            bool staggered = IsCurrentTargetStaggered;
            float pulse = 1f + Mathf.Sin(lockPulseTimer * (staggered ? 12f : 5f)) * (staggered ? 0.14f : 0.045f);
            float sz = (staggered ? 36f : 26f) * pulse;
            reticleRt.sizeDelta = new Vector2(sz, sz);
            reticleImg.color = staggered ? Ui3ACanvasFactory.CinnabarAccent : Ui3ACanvasFactory.WarmGoldAccent;
            if (execBadgeGo.activeSelf != staggered) execBadgeGo.SetActive(staggered);
            if (staggered && execBadgeText != null && lastBadgeDevice != InputPromptAdapter.ActiveDevice)
            {
                lastBadgeDevice = InputPromptAdapter.ActiveDevice;
                execBadgeText.text = InputPromptAdapter.GetGlyph(GamePromptAction.InteractOrExecute) + " 处决破甲";
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void ResolvePlayer()
        {
            if (playerTf != null) return;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) playerTf = tc.transform;
            else
            {
                var go = GameObject.Find("Player");
                if (go != null) playerTf = go.transform;
            }
        }

        void Update()
        {
            ResolvePlayer();
            if (playerTf == null) return;

            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f)
                return;

            lockPulseTimer += Time.unscaledDeltaTime;

            bool togglePressed = Input.GetKeyDown(KeyCode.Tab)
                              || Input.GetMouseButtonDown(2)
                              || Input.GetKeyDown(KeyCode.JoystickButton9);
            if (togglePressed)
            {
                if (lockedTarget != null) ClearLock();
                else TryAcquireBestTarget();
            }

            if (lockedTarget != null)
            {
                int rsFlick = InputPromptAdapter.GetRightStickHorizontalFlick();
                if (Input.GetKeyDown(KeyCode.CapsLock) || Input.GetMouseButtonDown(3) || Input.GetMouseButtonDown(4))
                    SwitchTarget(0);
                else if (rsFlick != 0)
                    SwitchTarget(rsFlick);
            }

            if (lockedTarget != null)
            {
                bool invalid = lockedHealth == null || !lockedHealth.IsAlive
                            || (lockedMythEnemy != null && lockedMythEnemy.IsDead)
                            || Vector3.Distance(playerTf.position, lockedTarget.position) > breakDistance;
                if (invalid)
                {
                    // 击杀后若近处还有其他接战敌怪，平滑自动续锁，否则干净脱锁
                    Transform prev = lockedTarget;
                    ClearLock(silent: true);
                    TryAcquireBestTarget(exclude: prev, maxDistOverride: 16f, silentIfNone: true);
                }
            }
        }

        public bool TryAcquireBestTarget(Transform exclude = null, float maxDistOverride = -1f, bool silentIfNone = false)
        {
            ResolvePlayer();
            if (playerTf == null) return false;

            float maxD = maxDistOverride > 0f ? maxDistOverride : maxLockDistance;
            CollectCandidates(maxD, exclude);
            if (candidates.Count == 0)
            {
                if (!silentIfNone) Sfx.NoMana();
                return false;
            }

            Candidate best = candidates[0];
            for (int i = 1; i < candidates.Count; i++)
                if (candidates[i].score < best.score) best = candidates[i];

            SetLock(best);
            return true;
        }

        void SwitchTarget(int preferredScreenDir = 0)
        {
            if (lockedTarget == null) return;
            CollectCandidates(maxLockDistance, exclude: lockedTarget);
            if (candidates.Count == 0) return;

            float curScreenX = 0.5f;
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(CurrentAimWorldPoint);
                if (sp.z > 0.1f) curScreenX = sp.x / Mathf.Max(1f, Screen.width);
            }

            Candidate best = candidates[0];
            float bestRank = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                float rank = c.score;
                if (preferredScreenDir != 0)
                {
                    float dx = (c.screenX - curScreenX) * preferredScreenDir;
                    // 优先锁定摇杆拨动方向的同侧最近敌怪
                    rank = dx > 0.01f ? (dx * 4.0f + c.score * 0.25f) : (100f + c.score);
                }
                if (rank < bestRank)
                {
                    bestRank = rank;
                    best = c;
                }
            }

            SetLock(best);
        }

        void SetLock(Candidate c)
        {
            lockedTarget = c.transform;
            lockedHealth = c.health;
            lockedMythEnemy = c.myth;
            lockedHeightOffset = c.heightOffset;
            HudImmersionCoordinator.NotifyCombatActivity();
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.20f, 1.48f);
        }

        public void ClearLock(bool silent = false)
        {
            if (lockedTarget == null) return;
            lockedTarget = null;
            lockedHealth = null;
            lockedMythEnemy = null;
            if (!silent)
                NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.14f, 0.85f);
        }

        void CollectCandidates(float maxDist, Transform exclude)
        {
            candidates.Clear();
            Camera cam = Camera.main;
            Vector3 pPos = playerTf.position;
            Vector3 camFwd = cam != null ? cam.transform.forward : playerTf.forward;
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude < 0.001f) camFwd = Vector3.forward;
            camFwd.Normalize();

            var mythList = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < mythList.Count; i++)
            {
                var m = mythList[i];
                if (m == null || m.IsDead || m.Health == null || !m.Health.IsAlive) continue;
                if (m.transform == exclude) continue;
                TryAddCandidate(m.transform, m.Health, m, Mathf.Clamp(m.healthBarHeight * 0.56f, 1.15f, 2.7f), pPos, camFwd, cam, maxDist);
            }

            var legacyList = FindObjectsOfType<TravelEnemyAI>();
            for (int i = 0; i < legacyList.Length; i++)
            {
                var e = legacyList[i];
                if (e == null || e.Health == null || !e.Health.IsAlive) continue;
                if (e.transform == exclude) continue;
                if (e.GetComponent<MythEnemyBase>() != null) continue;
                TryAddCandidate(e.transform, e.Health, null, 1.45f, pPos, camFwd, cam, maxDist);
            }
        }

        static void TryAddCandidate(Transform tf, Damageable hp, MythEnemyBase myth, float heightOff,
            Vector3 pPos, Vector3 camFwd, Camera cam, float maxDist)
        {
            Vector3 to = tf.position - pPos;
            float dist = to.magnitude;
            if (dist < 0.5f || dist > maxDist) return;

            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float angle = flat.sqrMagnitude > 0.01f ? Vector3.Angle(camFwd, flat.normalized) : 0f;
            if (angle > 85f) return;

            float sx = 0.5f;
            if (cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(tf.position + Vector3.up * heightOff);
                if (vp.z < 0.2f) return;
                sx = vp.x;
            }

            float bossBonus = (myth != null && (myth.IsBoss || myth.IsMiniBoss)) ? -4.0f : 0f;
            float score = dist + angle * 0.14f + bossBonus;
            candidates.Add(new Candidate
            {
                transform = tf,
                health = hp,
                myth = myth,
                heightOffset = heightOff,
                score = score,
                screenX = sx
            });
        }

        /// <summary>供 ThirdPersonCamera 计算平滑锁敌追踪角（让悟空与目标自然处于电影三分构图）。</summary>
        public bool TryGetLockCameraAngles(Vector3 camPos, out float wantYaw, out float wantPitch)
        {
            wantYaw = 0f;
            wantPitch = 14f;
            if (lockedTarget == null || playerTf == null) return false;
            if (CloudSomersaultController.Instance != null && CloudSomersaultController.Instance.IsFlying)
                return false;

            // 巨型 Boss（如 4.8m 巨灵神）略抬仰角与焦心，同时看清高举宣花斧前摇与悟空脚下走位
            bool isGiantBoss = lockedMythEnemy != null && !lockedMythEnemy.IsDead && lockedMythEnemy.BossHeightM >= 3.2f;
            Vector3 aim = CurrentAimWorldPoint;
            if (isGiantBoss) aim += Vector3.up * Mathf.Clamp((lockedMythEnemy.BossHeightM - 3.0f) * 0.22f, 0.15f, 0.65f);
            Vector3 focus = Vector3.Lerp(playerTf.position + Vector3.up * 1.45f, aim, isGiantBoss ? 0.66f : 0.72f);
            Vector3 dir = focus - camPos;
            if (dir.sqrMagnitude < 0.25f) return false;

            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 0.04f) return false;

            wantYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float pitchRad = -Mathf.Atan2(dir.y, flat.magnitude);
            float pitchBias = isGiantBoss ? 2.5f : 6.5f;
            wantPitch = Mathf.Clamp(pitchRad * Mathf.Rad2Deg + pitchBias, isGiantBoss ? -4f : 4f, 34f);
            return true;
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (lockedTarget == null || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen)
                return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 sp = cam.WorldToScreenPoint(CurrentAimWorldPoint);
            if (sp.z <= 0.2f) return;

            GUI.depth = 10;
            EnsureReticleTexture();

            float s = InkGoldUI.FitScale;
            bool staggered = IsCurrentTargetStaggered;
            float pulse = 1f + Mathf.Sin(lockPulseTimer * (staggered ? 12f : 5f)) * (staggered ? 0.12f : 0.04f);
            float sz = (staggered ? 34f : 26f) * s * pulse;
            float gx = sp.x - sz * 0.5f;
            float gy = (Screen.height - sp.y) - sz * 0.5f;

            Color col = staggered
                ? new Color(0.95f, 0.28f, 0.18f, 0.96f)
                : new Color(0.94f, 0.80f, 0.44f, 0.88f);

            Color prev = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(gx, gy, sz, sz), reticleTex);
            GUI.color = prev;

            if (staggered)
            {
                InkGoldUI.DrawText(new Rect(sp.x - 56f * s, gy + sz + 2f * s, 112f * s, 20f * s),
                    "[G] 处决破甲", InkGoldUI.ScrollFont, Mathf.RoundToInt(12f * s),
                    InkGoldUI.Cinnabar, TextAnchor.MiddleCenter);
            }
        }

        static void EnsureReticleTexture()
        {
            if (reticleTex != null) return;
            const int N = 64;
            reticleTex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[N * N];
            float half = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float manhattan = Mathf.Abs(dx) + Mathf.Abs(dy);
                    float euclid = Mathf.Sqrt(dx * dx + dy * dy);

                    // 外菱形细丝 + 中心实心玉点（黑猴/只狼极简克制美学）
                    float diamond = 1f - Mathf.Clamp01(Mathf.Abs(manhattan - 0.72f) / 0.09f);
                    float dot = 1f - Mathf.Clamp01((euclid - 0.14f) / 0.08f);
                    float a = Mathf.Clamp01(Mathf.Max(diamond * 0.92f, dot));
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * N + x] = new Color32(255, 255, 255, ab);
                }
            }
            reticleTex.SetPixels32(px);
            reticleTex.Apply(false, false);
        }
    }
}
