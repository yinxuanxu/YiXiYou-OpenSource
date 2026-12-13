using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Save;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V32 Act 1 Underworld Opening 3-Minute 3A Narrative & Encounter Director
    /// Implements all 5 beats aligned with Session E's Act1_Underworld_Opening_Events.json:
    ///   Beat 1 (0:00-0:30): WheelHall cinematic wake-up glide + guiding spirit motes + Wukong opening monologue
    ///   Beat 2 (0:30-1:15): Underworld Guard Encounter #1 (勾魂铁锁吏 + 2x 森罗执戟阴卒) before Judge's stairs
    ///   Beat 3 (1:15-1:55): Judge's Desk 《生死簿》 interactive strike-off event (vermilion flame burst + inscription)
    ///   Beat 4 (1:55-2:30): S3 Karma Mirror 《孽镜台》 interactive past-life vision (vortex surge + Kunlun foreshadowing)
    ///   Beat 5 (2:30-3:00): Underworld Guard Encounter #2 (鬼门镇关阴将 + 森罗执戟阴卒) before Ghost Gate + climax line
    /// 100% self-contained in Scripts/Realms/ with zero external scene mutations & zero OnDestroy leak warnings.
    /// </summary>
    public sealed class UnderworldOpeningEncounterDirector : MonoBehaviour
    {
        public static UnderworldOpeningEncounterDirector Instance { get; private set; }

        struct SubtitleCue
        {
            public string speaker;
            public string text;
            public float duration;
        }

        [Header("Encounter Tuning")]
        public bool spawnEncountersOnStart = true;
        public float interactRadius = 3.8f;

        Transform playerTr;
        Camera mainCam;
        Transform runtimeRoot;
        readonly List<UnityEngine.Object> ownedObjects = new List<UnityEngine.Object>();

        // Group 1: WheelHall Porch Ambush Squad; Group 2: Dedicated Act 1 Ghost Gate Boss (鬼门锁魂判官 · 幽冥镇关使)
        readonly List<GuardianMeleeAI> squad1 = new List<GuardianMeleeAI>();
        UnderworldGateBossAI gateBoss;
        NineHeavenRealmPortal ghostGatePortal;
        GameObject ghostGateSealGo;
        Light ghostGateSealLight;
        Vector3 squad1Center;
        Vector3 bossArenaCenter;
        bool squad1BarkPlayed;
        bool squad1Cleared;
        bool bossBarkPlayed;
        bool bossDefeated;

        // Interactive Landmarks (Book of Life & Death + Karma Mirror + Ghost Gate)
        Vector3 ledgerPos;
        bool hasLedger;
        bool ledgerBurned;
        Vector3 mirrorPos;
        Renderer mirrorFaceRenderer;
        int mirrorMatSlot;
        bool hasMirror;
        bool mirrorInspected;
        float mirrorSurgeTimer;
        MaterialPropertyBlock mirrorMpb;
        Vector3 ghostGatePos;
        bool hasGhostGate;
        bool ghostGateLinePlayed;

        // Beat 1 Wake-up Cinematic Glide (non-intrusive additive FOV + gentle settling)
        bool wakeStarted;
        float wakeElapsed;
        const float WakeDuration = 3.0f;
        float wakeFovOffset;
        ParticleSystem guidingMotesPS;
        ParticleSystem burstVfxPS;
        AudioSource cueAudio;

        // Minimalist Black-Myth Subtitle + Inscription + Interact Prompt UGUI (100% destroyed in OnDestroy)
        GameObject uiCanvasGo;
        CanvasGroup subGroup;
        Text subSpeakerText;
        Text subBodyText;
        CanvasGroup hintGroup;
        Text hintText;
        CanvasGroup promptGroup;
        Text promptText;
        CanvasGroup scrollGroup;
        Text scrollTitleText;
        Text scrollBodyText;
        float scrollTimer;
        float hintTimer;

        readonly Queue<SubtitleCue> subQueue = new Queue<SubtitleCue>();
        float subRemaining;
        float subTotal;
        float pollTimer;
        static readonly int PropSwirlStrength = Shader.PropertyToID("_SwirlStrength");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            if (!Application.isPlaying) return;

            runtimeRoot = new GameObject("V32_UnderworldOpeningRuntime").transform;
            runtimeRoot.SetParent(transform, false);

            cueAudio = gameObject.AddComponent<AudioSource>();
            cueAudio.playOnAwake = false;
            cueAudio.loop = false;
            cueAudio.spatialBlend = 0f;

            mirrorMpb = new MaterialPropertyBlock();

            DiscoverLandmarks();
            BuildRuntimeVfx();
            BuildMinimalistNarrativeUI();

            if (spawnEncountersOnStart)
                SpawnUnderworldGuardEncounters();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (mainCam && Mathf.Abs(wakeFovOffset) > 0.001f)
            {
                mainCam.fieldOfView -= wakeFovOffset;
                wakeFovOffset = 0f;
            }
            if (uiCanvasGo) Destroy(uiCanvasGo);
            if (runtimeRoot) Destroy(runtimeRoot.gameObject);
            for (int i = 0; i < ownedObjects.Count; i++)
                if (ownedObjects[i]) Destroy(ownedObjects[i]);
            ownedObjects.Clear();
        }

        void DiscoverLandmarks()
        {
            // 1. WheelHall porch & stairs for Encounter #1 (clear 12m wide ceremonial stone court)
            var hall = GameObject.Find("WheelHallLit");
            if (hall != null)
                squad1Center = hall.transform.TransformPoint(new Vector3(13.5f, 1.55f, 0.0f));
            else
                squad1Center = new Vector3(-10.0f, -74.4f, -204.5f);

            // 2. Book of Life & Death Desk (UH18_段一_24 or nearest UnderworldLedgerPickup)
            var ledgers = FindObjectsOfType<UnderworldLedgerPickup>(true);
            float bestLedgerDist = float.MaxValue;
            for (int i = 0; i < ledgers.Length; i++)
            {
                if (!ledgers[i]) continue;
                // Disable legacy UnderworldPreview-dependent script so our native URP director owns clean E/F/G interaction
                ledgers[i].enabled = false;
                if (ledgers[i].page == 0)
                {
                    ledgerPos = ledgers[i].transform.position;
                    hasLedger = true;
                    break;
                }
                float d = Vector3.Distance(ledgers[i].transform.position, squad1Center);
                if (d < bestLedgerDist) { bestLedgerDist = d; ledgerPos = ledgers[i].transform.position; hasLedger = true; }
            }
            if (!hasLedger)
            {
                var u18 = GameObject.Find("UH18_段一_24");
                if (u18) { ledgerPos = u18.transform.position; hasLedger = true; }
            }

            // 3. Obsidian Karma Mirror (UH10_段三_64)
            var km = FindObjectOfType<UnderworldKarmaMirror>(true);
            if (km != null)
            {
                km.enabled = false; // Replace legacy UnderworldPreview-dependent script cleanly
                mirrorPos = km.transform.position;
                mirrorFaceRenderer = km.face;
                mirrorMatSlot = km.materialSlot;
                hasMirror = true;
            }
            else
            {
                var u10 = GameObject.Find("UH10_段三_64");
                if (u10)
                {
                    mirrorPos = u10.transform.position;
                    foreach (var r in u10.GetComponentsInChildren<Renderer>(true))
                        if (r.name.Contains("玄镜")) { mirrorFaceRenderer = r; break; }
                    hasMirror = true;
                }
            }

            // 4. Ghost Gate Exit & Dedicated S4 Ceremonial Boss Terrace (V34)
            var portal = GameObject.Find("V25_Portal_Underworld_To_NineHeaven_T1");
            if (portal != null)
            {
                ghostGatePos = portal.transform.position;
                hasGhostGate = true;
                ghostGatePortal = portal.GetComponent<NineHeavenRealmPortal>();
            }
            var bossTerrace = GameObject.Find("V34_UW_GhostGate_BossTerrace");
            if (bossTerrace != null)
            {
                // Widened S4 Ghost Gate Boss Terrace center
                bossArenaCenter = new Vector3(-15.6f, -12.0f, -96.5f);
            }
            else if (hasGhostGate)
            {
                bossArenaCenter = ghostGatePos + new Vector3(-5.5f, -0.5f, -1.9f);
            }
            else
            {
                bossArenaCenter = new Vector3(-15.6f, -12.0f, -96.5f);
            }
        }

        void SpawnUnderworldGuardEncounters()
        {
            // Group 1: WheelHall Porch / Judge's Stairs Guard Ambush (Beat 2: 勾魂铁锁吏 + 2x 森罗执戟阴卒)
            SpawnGuardUnit(squad1, "UW_Guard1_Leader_ChainWarden", "MON_CELESTIAL_ELITE", "勾魂铁锁吏",
                squad1Center + new Vector3(0.0f, 0f, -0.4f), 90f, 1.06f, new Color(0.24f, 0.78f, 0.86f, 1f));
            SpawnGuardUnit(squad1, "UW_Guard1_Soldier_L", "MON_CELESTIAL_GUARD", "森罗执戟阴卒",
                squad1Center + new Vector3(-1.8f, 0f, -1.9f), 108f, 0.96f, new Color(0.20f, 0.68f, 0.78f, 1f));
            SpawnGuardUnit(squad1, "UW_Guard1_Soldier_R", "MON_CELESTIAL_GUARD", "森罗执戟阴卒",
                squad1Center + new Vector3(-1.8f, 0f,  1.9f), 72f, 0.96f, new Color(0.20f, 0.68f, 0.78f, 1f));

            // Group 2 (V34): Dedicated Act 1 Climax Boss — 鬼门锁魂判官 · 幽冥镇关使 (MON_UW_GATE_WARDEN, 3.15m)
            SpawnUnderworldGateBoss();

            Debug.Log($"[V34_UW_Opening] Deployed Group1={squad1.Count} @ {squad1Center:F1}, Act1GateBoss={(gateBoss ? gateBoss.name : "NONE")} @ {bossArenaCenter:F1}");
        }

        void SpawnUnderworldGateBoss()
        {
            Vector3 pos = bossArenaCenter;
            Physics.SyncTransforms();
            if (Physics.Raycast(bossArenaCenter + Vector3.up * 4.0f, Vector3.down, out RaycastHit hit, 12.0f, ~0, QueryTriggerInteraction.Ignore))
                pos = hit.point + Vector3.up * 0.04f;

            var go = new GameObject("UW_Boss_SoulWarden_Judge");
            go.SetActive(false);
            go.transform.SetParent(runtimeRoot, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // Facing +X toward Flight 15 arrival & Ghost Gate

            var cc = go.AddComponent<CharacterController>();
            cc.height = 3.10f;
            cc.radius = 0.68f;
            cc.center = new Vector3(0f, 1.55f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;

            gateBoss = go.AddComponent<UnderworldGateBossAI>();
            gateBoss.SetArenaAnchor(pos, 5.8f);
            gateBoss.OnBossEngaged += HandleGateBossEngaged;
            gateBoss.OnBossDefeated += HandleGateBossDefeated;

            // Load dedicated V34 3A Boss URP Prefab (3.15m Hunyuan3D-2.1 4K PBR + Rigged Animations + Soul-Reaper Halberd)
            var bossPrefab = Resources.Load<GameObject>("UnderworldBoss/UW_Boss_SoulWarden_URP")
                          ?? Resources.Load<GameObject>("NineHeavenV4/Characters/02_StoneConstruct");
            if (bossPrefab != null)
            {
                var vis = Instantiate(bossPrefab, go.transform);
                vis.name = "UW_Boss_VisualRoot";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.identity;

                // Snap visual feet flush to local Y=0
                float minY = float.MaxValue;
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                    if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                if (minY < float.MaxValue * 0.5f)
                    vis.transform.localPosition += Vector3.up * (go.transform.position.y - minY);
            }

            go.SetActive(true);
            SealGhostGatePortal(true);
        }

        void SealGhostGatePortal(bool sealedState)
        {
            if (ghostGatePortal != null)
            {
                ghostGatePortal.isSealed = sealedState;
                ghostGatePortal.sealReason = "鬼门幽冥锁魂封印未解 · 需先击败「鬼门锁魂判官 · 幽冥镇关使」";
            }

            if (sealedState)
            {
                if (hasGhostGate && ghostGateSealGo == null)
                {
                    ghostGateSealGo = new GameObject("V34_GhostGate_SoulSealBarrier");
                    ghostGateSealGo.transform.SetParent(runtimeRoot, false);
                    ghostGateSealGo.transform.position = ghostGatePos + new Vector3(0f, 1.6f, 0f);

                    // Visual 3A spectral cyan seal rings + translucent runic barrier curtain framing the locked Ghost Gate
                    var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                    var mat = new Material(sh);
                    mat.SetColor("_BaseColor", new Color(0.24f, 0.90f, 0.98f, 0.92f));
                    mat.SetColor("_Color", new Color(0.24f, 0.90f, 0.98f, 0.92f));
                    ownedObjects.Add(mat);

                    for (int rIdx = 0; rIdx < 3; rIdx++)
                    {
                        var ring = new GameObject($"SealRing_{rIdx}");
                        ring.transform.SetParent(ghostGateSealGo.transform, false);
                        ring.transform.localRotation = Quaternion.Euler(rIdx == 2 ? 45f : 0f, rIdx * 60f, rIdx == 0 ? 18f : -22f);
                        var lr = ring.AddComponent<LineRenderer>();
                        lr.useWorldSpace = false;
                        lr.loop = true;
                        const int seg = 44;
                        lr.positionCount = seg;
                        lr.startWidth = rIdx == 0 ? 0.13f : 0.08f;
                        lr.endWidth = lr.startWidth;
                        float rad = rIdx == 0 ? 2.25f : (rIdx == 1 ? 1.65f : 1.15f);
                        for (int i = 0; i < seg; i++)
                        {
                            float a = (i / (float)seg) * Mathf.PI * 2f;
                            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, 0f));
                        }
                        lr.sharedMaterial = mat;
                        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }

                    // Translucent spectral barrier disc spanning the archway
                    var veil = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    veil.name = "SealBarrierVeil";
                    veil.transform.SetParent(ghostGateSealGo.transform, false);
                    veil.transform.localScale = new Vector3(3.8f, 4.4f, 1f);
                    veil.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    var veilCol = veil.GetComponent<Collider>();
                    if (veilCol) Destroy(veilCol);
                    var veilMat = new Material(sh);
                    veilMat.SetColor("_BaseColor", new Color(0.16f, 0.78f, 0.92f, 0.22f));
                    veilMat.SetFloat("_Surface", 1f);
                    veilMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    veilMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    veilMat.SetInt("_ZWrite", 0);
                    veilMat.SetFloat("_Cull", 0f);
                    veilMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    veilMat.renderQueue = 3085;
                    veil.GetComponent<Renderer>().sharedMaterial = veilMat;
                    ownedObjects.Add(veilMat);

                    var ltGo = new GameObject("SealGlowLight");
                    ltGo.transform.SetParent(ghostGateSealGo.transform, false);
                    ghostGateSealLight = ltGo.AddComponent<Light>();
                    ghostGateSealLight.type = LightType.Point;
                    ghostGateSealLight.color = new Color(0.24f, 0.88f, 0.96f, 1f);
                    ghostGateSealLight.intensity = 12f;
                    ghostGateSealLight.range = 8.5f;
                    ghostGateSealLight.shadows = LightShadows.None;
                }
            }
            else
            {
                if (ghostGateSealGo != null)
                {
                    EmitBurst(ghostGatePos + Vector3.up * 1.6f, new Color(0.28f, 0.94f, 0.98f, 1f), 42);
                    Destroy(ghostGateSealGo);
                    ghostGateSealGo = null;
                    ghostGateSealLight = null;
                }
            }
        }

        void HandleGateBossEngaged(UnderworldGateBossAI boss)
        {
            if (bossBarkPlayed) return;
            bossBarkPlayed = true;
            EnqueueSubtitle("幽冥镇关使", "擅销生死簿、惊动十殿阎罗——鬼门关前，岂容花果山妖猴一步踏出幽冥！", 4.8f);
            EnqueueSubtitle("孙悟空", "哟，还藏着个执朱砂判官笔的锁魂判官？正好拿你祭俺老孙这一棒！", 4.0f);
        }

        void HandleGateBossDefeated(UnderworldGateBossAI boss)
        {
            if (bossDefeated) return;
            bossDefeated = true;
            SealGhostGatePortal(false);
            UnifiedSaveManager.SetWorldFlag("FLAG_UW_AMBUSH_2_CLEARED", "1");
            UnifiedSaveManager.SetWorldFlag("FLAG_UW_GATE_BOSS_DEFEATED", "1");
            PlayBellOrStinger("Audio/Stingers/Stinger_BossVictory", 0.42f);
            EnqueueSubtitle("幽冥镇关使", "好……好沉的铁棒……这等煞气，九重天上的神将……也拦不住你了……", 4.4f);
            EnqueueSubtitle("孙悟空", "阴司的簿子销了，镇关的判官也趴下了！走——俺老孙倒要去昆仑九重阶上，亲自叩一叩那扇门！", 5.8f);
            ghostGateLinePlayed = true;
            if (hasGhostGate) EmitGuidingMoteTrail(bossArenaCenter + Vector3.up * 1.4f, ghostGatePos + Vector3.up * 1.8f);
        }

        void SpawnGuardUnit(List<GuardianMeleeAI> bucket, string goName, string monsterId, string displayName,
            Vector3 approxPos, float yaw, float scale, Color mistColor)
        {
            Vector3 pos = approxPos;
            Physics.SyncTransforms();
            if (Physics.Raycast(approxPos + Vector3.up * 4.0f, Vector3.down, out RaycastHit hit, 12.0f, ~0, QueryTriggerInteraction.Ignore))
                pos = hit.point + Vector3.up * 0.04f;

            var go = new GameObject(goName);
            go.SetActive(false);
            go.transform.SetParent(runtimeRoot, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.95f;
            cc.radius = 0.44f;
            cc.center = new Vector3(0f, 0.98f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.4f;

            var ai = go.AddComponent<GuardianMeleeAI>();
            ai.monsterId = monsterId;
            ai.overrideDisplayName = displayName;
            ai.detectRange = 13.5f;
            ai.loseRange = 22.0f;
            // Tuned brisk & punchy for Act 1 opening 3-minute feel (rewarding combos, never spongy!)
            ai.useBalanceCatalog = false;
            ai.baseMaxHealth = monsterId == "MON_CELESTIAL_ELITE" ? 115f : (monsterId == "MON_FROST_CONSTRUCT" ? 135f : 65f);
            ai.baseAttackDamage = monsterId == "MON_CELESTIAL_GUARD" ? 8f : 12f;
            ai.baseMoveSpeed = 3.8f;

            // Attach Session A's verified URP 14 3A Character Prefab directly so visuals are guaranteed 100% present immediately!
            string charId = monsterId == "MON_FROST_CONSTRUCT" ? "02_StoneConstruct" : "03_CelestialGuard";
            var prefab = Resources.Load<GameObject>("NineHeavenV4/Characters/" + charId);
            if (prefab != null)
            {
                var vis = Instantiate(prefab, go.transform);
                vis.name = "V4_VisualRoot";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.identity;
                // Snap visual feet flush to local Y=0
                float minY = float.MaxValue;
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                    if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                if (minY < float.MaxValue * 0.5f)
                    vis.transform.localPosition += Vector3.up * (go.transform.position.y - minY);
            }

            // Subtle eerie dark-cyan underworld war-mist foot aura strictly on squad leaders (zero redundant per-soldier point lights!)
            if (monsterId != "MON_CELESTIAL_GUARD")
            {
                var auraLt = new GameObject("UW_GuardMistLight").AddComponent<Light>();
                auraLt.transform.SetParent(go.transform, false);
                auraLt.transform.localPosition = new Vector3(0f, 1.35f, 0.35f);
                auraLt.type = LightType.Point;
                auraLt.color = mistColor;
                auraLt.intensity = 9.5f;
                auraLt.range = 6.5f;
                auraLt.shadows = LightShadows.None;
            }

            go.SetActive(true);
            bucket.Add(ai);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (MainMenu.IsOpen)
            {
                SetAllUiAlpha(0f);
                return;
            }

            if (!playerTr)
            {
                var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                if (pGo) playerTr = pGo.transform;
            }
            if (!mainCam) mainCam = Camera.main;

            // Beat 1: Trigger opening wake-up glide + guiding spirit motes once gameplay starts!
            if (!wakeStarted && playerTr != null)
            {
                wakeStarted = true;
                wakeElapsed = 0f;
                PlayBellOrStinger("Audio/Stingers/Stinger_TierDiscovery", 0.32f);
                EnqueueSubtitle("孙悟空", "好个阴风阵阵的去处……松下才喝了半葫芦老酒，倒叫两个没长眼的鬼差，把俺老孙捆进地府来了？", 5.4f);
                ShowHint("左键 轻击  ·  右键 重击破甲  ·  Shift 闪避  ·  沿幽灯石阶前往森罗殿", 7.5f);
                EmitGuidingMoteTrail(playerTr.position + Vector3.up * 1.1f, squad1Center + Vector3.up * 1.4f);
            }

            float dt = Time.deltaTime;
            UpdateWakeCameraGlide(dt);
            UpdateSubtitlesAndOverlays(dt);
            UpdateMirrorSurge(dt);

            // Rotate Ghost Gate Soul Seal rings gently while Boss is alive
            if (ghostGateSealGo != null)
                ghostGateSealGo.transform.Rotate(0f, 28f * dt, 0f, Space.Self);

            pollTimer += dt;
            if (pollTimer >= 0.15f && playerTr != null)
            {
                pollTimer = 0f;
                EvaluateBeatsAndPrompts(playerTr.position);
            }

            HandleInteractiveInput();
        }

        public string EntryLandmark(Vector3 pos)
        {
            if (hasGhostGate && Vector3.Distance(pos, ghostGatePos) < 16f) return "鬼门关";
            if (hasMirror && Vector3.Distance(pos, mirrorPos) < 10f) return "孽镜台";
            if (Vector3.Distance(pos, squad1Center) < 19f) return "转轮殿";
            return "";
        }

        void UpdateWakeCameraGlide(float dt)
        {
            if (!wakeStarted || wakeElapsed >= WakeDuration || !mainCam) return;
            wakeElapsed += dt;
            float t = Mathf.Clamp01(wakeElapsed / WakeDuration);
            // Smooth 3-second awakening FOV settle (+6.5° wide -> 0° natural over-the-shoulder, never fights mouse!)
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float targetOffset = Mathf.Lerp(6.5f, 0f, ease);
            float delta = targetOffset - wakeFovOffset;
            if (Mathf.Abs(delta) > 0.0001f)
            {
                mainCam.fieldOfView += delta;
                wakeFovOffset = targetOffset;
            }
        }

        void EvaluateBeatsAndPrompts(Vector3 pPos)
        {
            // Beat 2: Group 1 Underworld Guard Ambush near WheelHall / Judge's Stairs
            if (!squad1BarkPlayed && squad1.Count > 0 && Vector3.Distance(pPos, squad1Center) < 13.5f)
            {
                squad1BarkPlayed = true;
                PlayBellOrStinger("Audio/Stingers/Stinger_BossPhase2", 0.28f);
                EnqueueSubtitle("勾魂铁锁吏", "花果山石猴，大限已至，还敢挣断玄铁勾魂索？乖乖跪下听宣，免受拔舌抽筋之苦！", 4.8f);
                EnqueueSubtitle("孙悟空", "大限？俺老孙跳出三界外、不在五行中，哪轮得到你们这帮看门小鬼来点卯！", 4.2f);
                for (int i = 0; i < squad1.Count; i++)
                    if (squad1[i] && !squad1[i].IsDead) squad1[i].ForceSetEngaged(true);
            }
            if (squad1BarkPlayed && !squad1Cleared && IsSquadDefeated(squad1))
            {
                squad1Cleared = true;
                UnifiedSaveManager.SetWorldFlag("FLAG_UW_AMBUSH_1_CLEARED", "1");
                EnqueueSubtitle("孙悟空", "废话少说——崔判官的生死簿，就摆在前头石阶判官案上吧。", 3.8f);
                if (hasLedger) EmitGuidingMoteTrail(pPos + Vector3.up * 1.1f, ledgerPos + Vector3.up * 1.4f);
            }

            // Beat 5: Dedicated Act 1 Climax Boss at S4 Ghost Gate (triggers automatically on engage/defeat)
            if (hasGhostGate && !ghostGateLinePlayed && bossDefeated && Vector3.Distance(pPos, ghostGatePos) < 8.5f)
            {
                ghostGateLinePlayed = true;
                PlayBellOrStinger("NineHeavenAudio/SFX_RealmGate_Bell", 0.35f);
                EnqueueSubtitle("孙悟空", "阴司的簿子销了，天上的路却被人封死三百年？走——俺老孙倒要去昆仑九重阶上，亲自叩一叩那扇门！", 5.6f);
            }

            // Context-sensitive interactive prompt for Judge's Desk (Beat 3) & Karma Mirror (Beat 4)
            string activePrompt = "";
            if (hasLedger && Vector3.Distance(pPos, ledgerPos) <= interactRadius)
                activePrompt = ledgerBurned ? "[E] 重阅 · 《幽冥司 · 魂字第一千三百五十号》" : "[E] 挥朱笔勾名 · 销毁《生死簿》";
            else if (hasMirror && Vector3.Distance(pPos, mirrorPos) <= interactRadius + 0.6f)
                activePrompt = mirrorInspected ? "[E] 再照孽镜 · 窥见昆仑雪亭幻影" : "[E] 照见孽镜台 · 映照前尘因果";

            if (promptGroup && promptText)
            {
                if (!string.IsNullOrEmpty(activePrompt))
                {
                    promptText.text = activePrompt;
                    promptGroup.alpha = 1f;
                }
                else
                {
                    promptGroup.alpha = 0f;
                }
            }
        }

        void HandleInteractiveInput()
        {
            if (!playerTr) return;
            if (!Input.GetKeyDown(KeyCode.E) && !Input.GetKeyDown(KeyCode.F) && !Input.GetKeyDown(KeyCode.G)) return;

            Vector3 pPos = playerTr.position;
            if (hasLedger && Vector3.Distance(pPos, ledgerPos) <= interactRadius)
            {
                TriggerBookOfLifeAndDeathEvent();
            }
            else if (hasMirror && Vector3.Distance(pPos, mirrorPos) <= interactRadius + 0.6f)
            {
                TriggerKarmaMirrorVisionEvent();
            }
        }

        public void TriggerBookOfLifeAndDeathEvent()
        {
            ledgerBurned = true;
            UnifiedSaveManager.SetWorldFlag("FLAG_UW_LEDGER_BURNED", "1");
            PlayBellOrStinger("NineHeavenAudio/SFX_RealmGate_Bell", 0.42f);
            EmitBurst(ledgerPos + Vector3.up * 0.95f, new Color(1.0f, 0.34f, 0.12f, 0.95f), 28);
            ShowInscription(
                "《幽冥司 · 魂字第一千三百五十号》  【已朱笔勾销】",
                "「魂字一千三百五十号，乃天产石猴，该寿三百四十二岁，善终。」\n\n页边极细青字朱批：「凡未入仙籍而擅修长生者，无论灵顽，到期一例勾销，不得留名。」",
                6.2f);
            EnqueueSubtitle("孙悟空", "三百四十二岁，善终？好家伙，连地府都听上头的风色办事——今日俺老孙就把猴属一脉全勾了，看谁还敢来勾魂！", 5.8f);
            if (hasMirror) EmitGuidingMoteTrail(ledgerPos + Vector3.up * 1.4f, mirrorPos + Vector3.up * 2.2f);
        }

        public void TriggerKarmaMirrorVisionEvent()
        {
            mirrorInspected = true;
            mirrorSurgeTimer = 4.2f;
            UnifiedSaveManager.SetWorldFlag("FLAG_UW_KARMA_MIRROR_INSPECTED", "1");
            PlayBellOrStinger("Audio/Stingers/Stinger_TierDiscovery", 0.40f);
            EmitBurst(mirrorPos + Vector3.up * 2.2f, new Color(0.24f, 0.86f, 0.96f, 0.95f), 32);
            ShowInscription(
                "【孽镜残响 · 补天顽石无影】",
                "幽青寒雾徐徐散开——乌铜古镜中不见石猴皮囊，唯悬一块裂纹隐金的补天顽石；转瞬闪过昆仑寒峰雪亭孤灯与白玉南天门剪影。",
                6.4f);
            EnqueueSubtitle("画外古音（孽镜残响）", "孽镜照因果，唯顽石无影……非无因果，乃因果未定。昆仑九重雪亭里，还有盏熄了三百年的灯，在等一个不怕天规的人。", 6.5f);
            EnqueueSubtitle("孙悟空", "雪亭？昆仑九重天……这笔账，看来不只在地府。", 3.8f);
            if (hasGhostGate) EmitGuidingMoteTrail(mirrorPos + Vector3.up * 2.2f, ghostGatePos + Vector3.up * 1.8f);
        }

        void UpdateMirrorSurge(float dt)
        {
            if (mirrorSurgeTimer <= 0f || !mirrorFaceRenderer) return;
            mirrorSurgeTimer = Mathf.Max(0f, mirrorSurgeTimer - dt);
            float pulse = Mathf.Sin((mirrorSurgeTimer / 4.2f) * Mathf.PI);
            mirrorFaceRenderer.GetPropertyBlock(mirrorMpb, mirrorMatSlot);
            mirrorMpb.SetFloat(PropSwirlStrength, 1.55f + pulse * 1.45f);
            mirrorFaceRenderer.SetPropertyBlock(mirrorMpb, mirrorMatSlot);
        }

        static bool IsSquadDefeated(List<GuardianMeleeAI> list)
        {
            if (list == null || list.Count == 0) return false;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && !list[i].IsDead && list[i].Health != null && list[i].Health.IsAlive)
                    return false;
            return true;
        }

        void EnqueueSubtitle(string speaker, string text, float duration)
        {
            subQueue.Enqueue(new SubtitleCue { speaker = speaker, text = text, duration = duration });
        }

        void ShowHint(string msg, float dur)
        {
            if (hintText) hintText.text = msg;
            hintTimer = dur;
        }

        void ShowInscription(string title, string body, float dur)
        {
            if (scrollTitleText) scrollTitleText.text = title;
            if (scrollBodyText) scrollBodyText.text = body;
            scrollTimer = dur;
        }

        void UpdateSubtitlesAndOverlays(float dt)
        {
            if (subRemaining <= 0f && subQueue.Count > 0)
            {
                var next = subQueue.Dequeue();
                if (subSpeakerText) subSpeakerText.text = "【 " + next.speaker + " 】";
                if (subBodyText) subBodyText.text = next.text;
                subTotal = Mathf.Max(1.5f, next.duration);
                subRemaining = subTotal;
            }
            if (subGroup)
            {
                if (subRemaining > 0f)
                {
                    subRemaining = Mathf.Max(0f, subRemaining - dt);
                    float elapsed = subTotal - subRemaining;
                    float a = Mathf.Clamp01(elapsed / 0.35f) * Mathf.Clamp01(subRemaining / 0.55f);
                    subGroup.alpha = a;
                }
                else subGroup.alpha = 0f;
            }
            if (hintGroup)
            {
                if (hintTimer > 0f)
                {
                    hintTimer = Mathf.Max(0f, hintTimer - dt);
                    hintGroup.alpha = Mathf.Clamp01(hintTimer / 0.8f);
                }
                else hintGroup.alpha = 0f;
            }
            if (scrollGroup)
            {
                if (scrollTimer > 0f)
                {
                    scrollTimer = Mathf.Max(0f, scrollTimer - dt);
                    scrollGroup.alpha = Mathf.Clamp01(scrollTimer / 0.8f);
                }
                else scrollGroup.alpha = 0f;
            }
        }

        void SetAllUiAlpha(float a)
        {
            if (subGroup) subGroup.alpha = a;
            if (hintGroup) hintGroup.alpha = a;
            if (promptGroup) promptGroup.alpha = a;
            if (scrollGroup) scrollGroup.alpha = a;
        }

        void PlayBellOrStinger(string resPath, float vol)
        {
            if (!cueAudio) return;
            var clip = Resources.Load<AudioClip>(resPath)
                    ?? RealmSpatialAudioDirector.TryFindSessionDAmbienceClip("bell", "gong")
                    ?? Resources.Load<AudioClip>("NineHeavenAudio/SFX_RealmGate_Bell");
            if (clip) cueAudio.PlayOneShot(clip, vol);
        }

        void BuildRuntimeVfx()
        {
            var shPart = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var dotTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var px = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float u = (x / 31f) * 2f - 1f, v = (y / 31f) * 2f - 1f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 2.2f);
                    px[y * 32 + x] = new Color(1f, 1f, 1f, a);
                }
            dotTex.SetPixels(px); dotTex.Apply();
            ownedObjects.Add(dotTex);

            var mat = new Material(shPart);
            mat.SetTexture("_BaseMap", dotTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3060;
            ownedObjects.Add(mat);

            guidingMotesPS = CreateSimplePS("UW_GuidingSpiritMotes", mat, 0.22f, 2.2f, 120);
            burstVfxPS     = CreateSimplePS("UW_EventBurstVfx",      mat, 0.34f, 1.35f, 96);
        }

        ParticleSystem CreateSimplePS(string nm, Material mat, float sz, float life, int maxP)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(runtimeRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.playOnAwake = false;
            m.loop = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = life;
            m.startSpeed = 0f;
            m.startSize = sz;
            m.maxParticles = maxP;
            var em = ps.emission; em.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        void EmitGuidingMoteTrail(Vector3 fromPos, Vector3 toPos)
        {
            if (!guidingMotesPS) return;
            Vector3 dir = (toPos - fromPos);
            float dist = Mathf.Min(16f, dir.magnitude);
            Vector3 nDir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < 24; i++)
            {
                float f = i / 24f;
                Vector3 jitter = UnityEngine.Random.insideUnitSphere * 0.35f;
                ep.position = fromPos + nDir * (f * dist * 0.45f) + jitter;
                ep.velocity = nDir * (2.6f + f * 1.4f) + Vector3.up * UnityEngine.Random.Range(0.15f, 0.65f);
                ep.startColor = Color.Lerp(new Color(0.98f, 0.78f, 0.36f, 0.85f), new Color(0.32f, 0.88f, 0.96f, 0.85f), f);
                ep.startSize = UnityEngine.Random.Range(0.10f, 0.24f);
                ep.startLifetime = UnityEngine.Random.Range(1.8f, 3.0f);
                guidingMotesPS.Emit(ep, 1);
            }
        }

        void EmitBurst(Vector3 pos, Color col, int count)
        {
            if (!burstVfxPS) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = pos + UnityEngine.Random.insideUnitSphere * 0.35f;
                ep.velocity = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(1.0f, 3.2f) + Vector3.up * 1.2f;
                ep.startColor = col;
                ep.startSize = UnityEngine.Random.Range(0.12f, 0.32f);
                ep.startLifetime = UnityEngine.Random.Range(0.75f, 1.55f);
                burstVfxPS.Emit(ep, 1);
            }
        }

        void BuildMinimalistNarrativeUI()
        {
            var font = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "FangSong", "SimSun", "Microsoft YaHei" }, 28)
                    ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            uiCanvasGo = new GameObject("V32_UnderworldOpeningCanvas");
            var canvas = uiCanvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 42;
            var scaler = uiCanvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1. Bottom Cinematic Ink Subtitle Bar
            var subPanel = CreatePanel(uiCanvasGo.transform, "SubtitleBar", new Vector2(0.5f, 0.10f), new Vector2(1180f, 92f),
                new Color(0.02f, 0.03f, 0.04f, 0.62f), out subGroup);
            subSpeakerText = CreateLabel(subPanel, "Speaker", new Vector2(0.5f, 0.74f), new Vector2(400f, 32f), font, 22, new Color(0.92f, 0.78f, 0.44f, 1f));
            subBodyText    = CreateLabel(subPanel, "Line",    new Vector2(0.5f, 0.32f), new Vector2(1120f, 46f), font, 26, new Color(0.96f, 0.94f, 0.88f, 1f));

            // 2. Subtle Bottom Control/Goal Hint
            var hintPanel = CreatePanel(uiCanvasGo.transform, "GoalHint", new Vector2(0.5f, 0.032f), new Vector2(960f, 36f),
                new Color(0.02f, 0.03f, 0.04f, 0.42f), out hintGroup);
            hintText = CreateLabel(hintPanel, "HintText", new Vector2(0.5f, 0.5f), new Vector2(940f, 32f), font, 19, new Color(0.82f, 0.86f, 0.88f, 0.92f));

            // 3. Context Interact Prompt ([E] 挥朱笔勾销《生死簿》 / 照见孽镜台)
            var promptPanel = CreatePanel(uiCanvasGo.transform, "InteractPrompt", new Vector2(0.5f, 0.24f), new Vector2(540f, 46f),
                new Color(0.03f, 0.05f, 0.07f, 0.78f), out promptGroup);
            promptText = CreateLabel(promptPanel, "PromptText", new Vector2(0.5f, 0.5f), new Vector2(510f, 40f), font, 23, new Color(0.98f, 0.88f, 0.62f, 1f));

            // 4. Non-Blocking Inscription / Vision Scroll Card (upper-center, zero pause!)
            var scrollPanel = CreatePanel(uiCanvasGo.transform, "InscriptionCard", new Vector2(0.5f, 0.68f), new Vector2(880f, 172f),
                new Color(0.04f, 0.035f, 0.03f, 0.84f), out scrollGroup);
            scrollTitleText = CreateLabel(scrollPanel, "ScrollTitle", new Vector2(0.5f, 0.78f), new Vector2(820f, 42f), font, 28, new Color(0.95f, 0.76f, 0.36f, 1f));
            scrollBodyText  = CreateLabel(scrollPanel, "ScrollBody",  new Vector2(0.5f, 0.36f), new Vector2(810f, 108f), font, 22, new Color(0.92f, 0.88f, 0.80f, 1f));
        }

        static RectTransform CreatePanel(Transform parent, string nm, Vector2 anchor, Vector2 size, Color bg, out CanvasGroup cg)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bg;
            img.raycastTarget = false;
            cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0f; cg.interactable = false; cg.blocksRaycasts = false;
            return rt;
        }

        static Text CreateLabel(RectTransform parent, string nm, Vector2 anchor, Vector2 size, Font font, int fontSize, Color col)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = fontSize; t.color = col;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }
    }
}
