using UnityEngine;
using UnityEngine.Rendering;

namespace Zaomeng
{
    [DefaultExecutionOrder(100)]
    public sealed class UnderworldPreview : MonoBehaviour
    {
        public Motor3D player;
        public ThirdPersonCamera playerCamera;
        public TravelCombat combat;
        public Transform startPoint;
        public Transform middlePoint;
        public Transform exitPoint;
        public RealmSky sky;
        public RealmAtmosphere atmosphere;
        public Light sun;
        public Damageable[] lanterns;
        public Light[] lanternLights;
        public bool mainCampaign;
        public Transform upperPoint;
        public Transform branchReward;
        public Light branchLight;

        Vector3 checkpoint;
        Vector3 heavenSpawn;
        int[] strikes;
        bool outside;
        bool started;
        bool rewardClaimed;
        int stage;
        public int Flags { get; private set; }
        public event System.Action MechanismsRestored;
        public bool NearMechanism(Vector3 point, float radius)
        {
            return started && !outside && player && !InkGoldUI.IsAnyModalOpen && Time.timeScale > 0
                && (player.transform.position - point).sqrMagnitude <= radius * radius;
        }
        public bool CompleteMechanism(int bit, int essence = 0)
        {
            if (!started || outside || (Flags & bit) != 0) return false;
            Flags |= bit;
            if (mainCampaign && essence > 0) Progress.AddEssence(essence);
            SaveProgress();
            return true;
        }

        public bool WaitingForHeaven => mainCampaign && (!started || !outside);
        public bool HandlesFall => started && player.transform.position.z < LevelLayout.MeshStartZ;

        void Start()
        {
            heavenSpawn = player.transform.position;
            strikes = new int[lanterns.Length];
            for (int i = 0; i < lanterns.Length; i++)
            {
                int index = i;
                lanterns[i].IncomingHitInterceptor = hit => StrikeLantern(index, hit);
            }

            if (mainCampaign) SetOutside(true);
            else BeginCampaign(true, null);
        }

        // 十八狱四段雾效：颜色 / 密度 / 段名（i = stage - FirstDeepStage）
        static readonly Color[] SegFog =
        {
            new Color(.036f,.042f,.052f), new Color(.058f,.028f,.024f),
            new Color(.028f,.048f,.066f), new Color(.065f,.068f,.072f)
        };
        static readonly float[] SegDensity = { .030f, .026f, .027f, .017f };
        static readonly int[] SegEnd = { 3, 8, 13, 17 };
        public static readonly string[] SegTitle = { "幽冥灯阶", "熔火断崖", "寒冰镜渊", "破暗天光道" };
        int fogSeg = -1;
        float savedFarClip = -1f;
        bool deepStaticBatched;
        GameObject deepRootCache;
        GameObject wheelHallCache;
        GameObject heavenSceneryCache;

        void CacheZoneRoots()
        {
            if (!deepRootCache) deepRootCache = GameObject.Find("十八狱 · 深层回廊");
            if (!wheelHallCache) wheelHallCache = GameObject.Find("WheelHallLit");
            if (!heavenSceneryCache) heavenSceneryCache = GameObject.Find("九重天沿途分重布景");
        }

        /// <summary>
        /// 双向区域剔除：在九重天地面时隐藏地底 8100+ 渲染器与 125 盏点光源；
        /// 在十八狱/转轮殿深处时隐藏地面九重天布景与粒子，避免两套大场景叠加卡顿。
        /// </summary>
        void UpdateZoneCulling()
        {
            CacheZoneRoots();
            bool needDeepUnderworld = !outside;
            if (deepRootCache && deepRootCache.activeSelf != needDeepUnderworld)
                deepRootCache.SetActive(needDeepUnderworld);
            if (wheelHallCache && wheelHallCache.activeSelf != needDeepUnderworld)
                wheelHallCache.SetActive(needDeepUnderworld);

            bool needHeavenScenery = outside || stage <= 3;
            if (heavenSceneryCache && heavenSceneryCache.activeSelf != needHeavenScenery)
                heavenSceneryCache.SetActive(needHeavenScenery);
        }

        const int DeepRuns = 17;
        const int FirstDeepStage = 4;
        const int HallStage = FirstDeepStage + DeepRuns + 1;
        public Transform hallSpawn;
        readonly Transform[] landings = new Transform[DeepRuns + 1];

        void BuildDeepRoute()
        {
            // 根节点可能只放装饰（Phase 1 装配），不能据此判定路线已烘焙；
            // 是否烘焙以每级"折返石台N"是否存在为准。
            var rootGO = GameObject.Find("十八狱 · 深层回廊");
            var root = rootGO ? rootGO.transform : new GameObject("十八狱 · 深层回廊").transform;
            if (!rootGO) root.SetParent(transform, false);
            var caveWall = GameObject.Find("地底背岩");
            var stone = caveWall ? caveWall.GetComponent<Renderer>() : null;
            GameObject Block(string label, Vector3 center, Vector3 size)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = label;
                block.transform.SetParent(root, false);
                block.transform.position = center;
                block.transform.localScale = size;
                if (stone) block.GetComponent<Renderer>().sharedMaterial = stone.sharedMaterial;
                return block;
            }
            for (int i = 0; i <= DeepRuns; i++)
            {
                int dir = i % 2 == 0 ? 1 : -1;
                Vector3 foot = new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
                var deckChild = root.Find("折返石台" + i);
                bool bakedDeck = deckChild != null;
                var deck = bakedDeck ? deckChild.gameObject
                    : Block("折返石台", foot + new Vector3(0,-.5f,-2.5f), new Vector3(4,1,9));
                var marker = new GameObject("冥灯存档点").transform;
                marker.SetParent(deck.transform, true);
                marker.position = foot + Vector3.up * .1f;
                landings[i] = marker;
                var lantern = Instantiate(lanterns[0].gameObject, foot + new Vector3(-dir*1.6f,0,0),
                    lanterns[0].transform.rotation, root);
                var light = new GameObject("幽白灯光").AddComponent<Light>();
                light.transform.SetParent(lantern.transform, true);
                light.transform.position = lantern.transform.position + Vector3.up * 1.4f;
                light.color = new Color(.69f,.82f,.85f);
                light.range = 12f;
                light.intensity = 2f;
                if (i == DeepRuns) break;
                if (bakedDeck) continue;
                for (int j = 0; j < 24; j++)
                {
                    float h = (j + 1) / 6f;
                    Block("石阶", foot + new Vector3(dir*(2f+(j+.5f)*16f/24f), h*.5f-.25f,0),
                        new Vector3(16f/24f+.01f,h+.5f,3.8f));
                }
                // i=5..7 不盖岩顶：段二的纵向挑空裂谷
                if (i < 5 || i > 7)
                    Block("岩顶",foot + new Vector3(dir*10,11,0),new Vector3(29,2,5.1f));
                foreach (int side in new[]{-1,1})
                    Block("侧崖",new Vector3(side*14,foot.y+4,foot.z),new Vector3(2,16,5.1f));
                if (i == 0 || i == DeepRuns-1)
                    Block("断崖封壁",new Vector3(0,foot.y+4,foot.z+(i==0?-7:8)),new Vector3(30,20,2));
            }
        }

        public void BeginCampaign(bool fresh, SaveData data)
        {
            CacheZoneRoots();
            if (deepRootCache && !deepRootCache.activeSelf) deepRootCache.SetActive(true);
            if (wheelHallCache && !wheelHallCache.activeSelf) wheelHallCache.SetActive(true);
            if (heavenSceneryCache && !heavenSceneryCache.activeSelf) heavenSceneryCache.SetActive(true);
            stage = fresh ? (mainCampaign ? (hallSpawn ? HallStage : FirstDeepStage) : 1) : Mathf.Clamp(data?.underworldStage ?? 0, 0, hallSpawn ? HallStage : FirstDeepStage + DeepRuns);
            if (mainCampaign && stage > 0 && !landings[0]) BuildDeepRoute();
            Flags = fresh ? 0 : data?.underworldFlags ?? 0;
            MechanismsRestored?.Invoke();
            rewardClaimed = !fresh && (data?.underworldReward ?? false);
            int savedLanterns = fresh ? 0 : data?.underworldLanterns ?? 0;
            for (int i = 0; i < strikes.Length; i++)
                SetLantern(i, Mathf.Min(2, (savedLanterns >> (i * 2)) & 3));
            if (branchReward) branchReward.gameObject.SetActive(true);
            started = true;

            if (stage > 0)
            {
                SetCheckpoint(stage == HallStage ? hallSpawn : stage >= FirstDeepStage ? landings[stage - FirstDeepStage] : stage == 3 && upperPoint ? upperPoint : stage >= 2 ? middlePoint : startPoint);
                player.Teleport(checkpoint);
            }
            else
            {
                // Old saves begin above ground. Keeps the former spawn for data without coordinates.
                Vector3 resume = data != null && data.z != 0f && data.z >= exitPoint.position.z - 2f
                    ? new Vector3(data.x, data.y + .1f, data.z)
                    : heavenSpawn;
                player.Teleport(resume);
                checkpoint = player.transform.position;
                ApplyRespawn();
            }

            if (playerCamera)
            {
                playerCamera.yaw = stage == HallStage ? 180f : stage == 1 ? 83f : stage == 2 ? 315f : 0f;
                playerCamera.Snap();
            }
            SetOutside(stage == 0);
            if (mainCampaign)
            {
                var heavens = FindObjectOfType<CheckpointManager>();
                if (heavens) heavens.ResetAfterLoad(stage > 0 ? -1 : Progress.CheckpointIndex);
            }
            if (fresh) SaveProgress();
        }

        public void WriteProgress(SaveData data)
        {
            data.underworldFlags = Flags;
            data.underworldStage = stage;
            data.underworldReward = rewardClaimed;
            if (strikes == null) return;
            for (int i = 0; i < strikes.Length; i++)
                data.underworldLanterns |= strikes[i] << (i * 2);
        }

        void SetLantern(int index, int hits)
        {
            strikes[index] = hits;
            lanternLights[index].intensity = hits == 2 ? 3.08f : hits == 1 ? 1.48f : .92f;
            lanternLights[index].range = hits == 2 ? 8.5f : hits == 1 ? 5f : 3.3f;
            if (index == 1 && branchLight) branchLight.enabled = hits == 2;
        }

        bool StrikeLantern(int index, DamageInfo hit)
        {
            if (hit.source == player.gameObject && TravelCombat.IsNormalAttack(combat.CurrentAction)
                && strikes[index] < 2 && hit.amount > 0f)
            {
                SetLantern(index, strikes[index] + 1);
                bool lit = strikes[index] == 2;
                Sfx.StaffContact(false);
                Toast.Show(lit ? index == 1 && branchReward ? "冥灯点亮 · 旧栈道显露" : "冥灯已点亮"
                    : "灯芯微亮 · 再敲一下", 1.65f);
                SaveProgress();
            }
            return true;
        }

        /// <summary>按当前狱数把雾色/密度平滑过渡到对应区段。</summary>
        void UpdateHellFog()
        {
            int i = Mathf.Clamp(stage - FirstDeepStage, 0, DeepRuns);
            int seg = i <= SegEnd[0] ? 0 : i <= SegEnd[1] ? 1 : i <= SegEnd[2] ? 2 : 3;
            Color c = SegFog[seg];
            float dens = SegDensity[seg];

            // 段末 25% 与下一段预混合，行走时是连续渐变而不是硬切
            float start = seg == 0 ? 0 : SegEnd[seg - 1] + 1;
            float len = Mathf.Max(1f, SegEnd[seg] - start + 1);
            float local = Mathf.Clamp01((i - start) / len);
            if (seg < 3 && local > .75f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (local - .75f) / .25f);
                c = Color.Lerp(c, SegFog[seg + 1], k);
                dens = Mathf.Lerp(dens, SegDensity[seg + 1], k);
            }

            float a = 1f - Mathf.Exp(-Time.deltaTime * 1.4f);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, c, a);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, dens, a);
            if (playerCamera && playerCamera.TryGetComponent(out Camera cam))
            {
                cam.backgroundColor = RenderSettings.fogColor;
                float targetFar = seg == 3 ? 130f : 95f;
                if (Mathf.Abs(cam.farClipPlane - targetFar) > 1f) cam.farClipPlane = targetFar;
            }
            fogSeg = seg;
        }

        void Update()
        {
            if (!started || MainMenu.IsOpen || Time.timeScale <= 0f) return;
            if (!outside) UpdateHellFog();
            Vector3 pos = player.transform.position;
            if (HandlesFall && pos.y < (stage >= FirstDeepStage ? checkpoint.y - 5f : outside ? -5f : -9.38f))
            {
                player.Teleport(checkpoint);
                if (playerCamera) playerCamera.Snap();
                return;
            }

            // The same checkpoints support climbing back down after reaching the surface.
            if (mainCampaign && stage == 0 && upperPoint && pos.z < exitPoint.position.z - 2f)
            {
                if (!landings[0]) BuildDeepRoute();
                Reach(3, upperPoint);
            }
            if (stage == HallStage)
            {
                if (Vector3.Distance(pos, landings[0].position) < 2.3f) Reach(FirstDeepStage, landings[0]);
                return;
            }
            if (stage >= FirstDeepStage)
            {
                int current = stage - FirstDeepStage;
                Transform previous = current == 0 ? hallSpawn : landings[current - 1];
                if (previous && Vector3.Distance(pos, previous.position) < 2.3f)
                {
                    Reach(current == 0 ? HallStage : stage - 1, previous);
                    return;
                }
                int next = stage - FirstDeepStage + 1;
                if (next > DeepRuns)
                {
                    if (Vector3.Distance(pos, startPoint.position) < 3.2f)
                        Reach(1, startPoint);
                    return;
                }
                if (Vector3.Distance(pos, landings[next].position) < 2.3f)
                {
                    Reach(stage + 1, landings[next]);
                    if (next == DeepRuns)
                        Toast.Show("十八狱已尽 · 循还阳道返回人间", 3f);
                }
                return;
            }

            if (mainCampaign)
            {
                if (stage == 3 && Vector3.Distance(pos, middlePoint.position) < 2.1f)
                    Reach(2, middlePoint);
                // The return corridor joins the far side of this landing, away from the spawn marker.
                else if (stage == 2 && Mathf.Abs(pos.y - startPoint.position.y) < .55f
                    && Vector3.Distance(pos, startPoint.position) < 4.8f)
                    Reach(1, startPoint);
                else if (stage == 1 && landings[DeepRuns] && Vector3.Distance(pos, landings[DeepRuns].position) < 2.3f)
                    Reach(FirstDeepStage + DeepRuns, landings[DeepRuns]);
            }
            if (stage == 1 && Vector3.Distance(pos, middlePoint.position) < 2.1f)
                Reach(2, middlePoint);
            if (upperPoint && stage > 0 && stage < 3 && Vector3.Distance(pos, upperPoint.position) < 1.9f)
                Reach(3, upperPoint);
            if (stage > 0 && Vector3.Distance(pos, exitPoint.position) < 1.35f)
            {
                Reach(0, exitPoint);
                Toast.Show("重返人间 · 前往第一重", 2.4f);
            }

            if (!InkGoldUI.IsAnyModalOpen && !LoreReaderUI.ClosedThisFrame && branchReward && strikes.Length > 1 && strikes[1] == 2
                && Input.GetKeyDown(KeyCode.G) && InRewardReach())
                ClaimBranchReward();

            bool inDaylight = pos.z >= exitPoint.position.z - 1.3f;
            if (inDaylight != outside) SetOutside(inDaylight);
        }

        void Reach(int index, Transform marker)
        {
            stage = index;
            SetCheckpoint(marker);
            UpdateZoneCulling();
            SaveProgress();
        }

        void SetCheckpoint(Transform marker)
        {
            checkpoint = marker.position;
            ApplyRespawn();
        }

        void ApplyRespawn()
        {
            if (player.TryGetComponent(out PlayerRespawn respawn)) respawn.SetCheckpoint(checkpoint);
        }

        void SaveProgress()
        {
            if (mainCampaign) SaveSystem.AutoSave(player.transform);
        }

        bool InRewardReach() => Vector3.Distance(player.transform.position + Vector3.up, branchReward.position) < 1.85f;

        void ClaimBranchReward()
        {
            if (!branchReward || strikes[1] != 2 || !InRewardReach()) return;
            string notice = null;
            if (!rewardClaimed)
            {
                rewardClaimed = true;
                if (mainCampaign) Progress.AddEssence(15);
                Sfx.Unlock();
                notice = "初次展卷 · 获得灵蕴 +15";
                SaveProgress();
            }
            LoreReaderUI.OpenById("wheel_hall_record", notice);
        }

        void SetOutside(bool value)
        {
            outside = value;
            UpdateZoneCulling();
            if (sun) sun.enabled = value;
            if (sky) sky.enabled = value;
            if (atmosphere) atmosphere.enabled = value;
            if (atmosphere && atmosphere.TryGetComponent(out NineHeavenAudioManager heavenlyAudio))
                heavenlyAudio.InUnderworld = !value;
            if (playerCamera && playerCamera.TryGetComponent(out Camera camFx))
            {
                if (savedFarClip < 0f) savedFarClip = camFx.farClipPlane;
                camFx.farClipPlane = value ? savedFarClip : 95f;
                camFx.allowHDR = !value;
                camFx.renderingPath = value ? RenderingPath.UsePlayerSettings : RenderingPath.DeferredShading;
                var fx = camFx.GetComponent<UnderworldCinematicFX>();
                if (!fx && !value) fx = camFx.gameObject.AddComponent<UnderworldCinematicFX>();
                if (fx)
                {
                    fx.enabled = !value;
                    if (!value)
                    {
                        bool isLin = QualitySettings.activeColorSpace == ColorSpace.Linear;
                        fx.exposure = isLin ? 0.98f : 1.12f;
                        fx.contrast = 1.06f;
                        fx.bloomIntensity = 0.28f;
                        fx.bloomThreshold = isLin ? 0.95f : 0.78f;
                        fx.vignette = 0.24f;
                        fx.aoStrength = 0.72f;
                        fx.aoRadius = 0.58f;
                    }
                }
            }
            if (value)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                RenderSettings.reflectionIntensity = 1f;
                return;
            }

            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.55f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (linear)
            {
                RenderSettings.ambientSkyColor = new Color(.128f, .152f, .195f);
                RenderSettings.ambientEquatorColor = new Color(.078f, .088f, .110f);
                RenderSettings.ambientGroundColor = new Color(.038f, .044f, .056f);
            }
            else
            {
                RenderSettings.ambientSkyColor = new Color(.26f, .29f, .34f);
                RenderSettings.ambientEquatorColor = new Color(.18f, .195f, .225f);
                RenderSettings.ambientGroundColor = new Color(.095f, .105f, .125f);
            }
            foreach (var probe in FindObjectsOfType<ReflectionProbe>())
                probe.RenderProbe();
            TryBatchDeepStaticMeshes();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.036f, .042f, .052f);
            RenderSettings.fogDensity = .037f;
            if (playerCamera && playerCamera.TryGetComponent(out Camera cam))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = RenderSettings.fogColor;
            }
        }

        void TryBatchDeepStaticMeshes()
        {
            if (deepStaticBatched) return;
            var deep = GameObject.Find("十八狱 · 深层回廊");
            if (!deep) return;
            deepStaticBatched = true;

            var dynamicRoots = new System.Collections.Generic.HashSet<Transform>();
            foreach (var mb in deep.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb is UnderworldWinchBridge wb)
                {
                    dynamicRoots.Add(wb.transform);
                    if (wb.bridge) dynamicRoots.Add(wb.bridge);
                }
                else if (mb is UnderworldIceBarrier || mb is UnderworldBreakableIce || mb is UnderworldIllusionWall || mb is UnderworldKarmaMirror || mb is UnderworldLedgerPickup || mb is Damageable)
                {
                    dynamicRoots.Add(mb.transform);
                }
            }

            bool IsDynamic(Transform t)
            {
                while (t && t != deep.transform)
                {
                    if (dynamicRoots.Contains(t)) return true;
                    t = t.parent;
                }
                return false;
            }

            var staticGos = new System.Collections.Generic.List<GameObject>(4096);
            foreach (var mr in deep.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr.enabled || IsDynamic(mr.transform)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                staticGos.Add(mr.gameObject);
            }
            if (staticGos.Count > 64)
                StaticBatchingUtility.Combine(staticGos.ToArray(), deep);
        }

        void OnGUI()
        {
            if (!started || outside || strikes == null || MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;
            if (mainCampaign)
            {
                int hi = Mathf.Clamp(stage - FirstDeepStage, 0, SegEnd[3]);
                string segName = stage >= FirstDeepStage ? SegTitle[hi <= SegEnd[0] ? 0 : hi <= SegEnd[1] ? 1 : hi <= SegEnd[2] ? 2 : 3] : "";
                string title = stage == HallStage ? "转轮殿 · 出殿过奈何桥"
                    : stage >= FirstDeepStage ? $"地府 · 第{18 - hi}狱 · {segName}"
                    : "地府 · 沿岩壁石阶前往人间";
                InkGoldUI.DrawText(new Rect(42*InkGoldUI.FitScale,22*InkGoldUI.FitScale,Screen.width*.62f,42*InkGoldUI.FitScale), title, InkGoldUI.BrushFont, Mathf.RoundToInt(27*InkGoldUI.FitScale), InkGoldUI.Ivory, TextAnchor.MiddleLeft);
                InkGoldUI.DrawFadeHairline(new Rect(42*InkGoldUI.FitScale,66*InkGoldUI.FitScale,260*InkGoldUI.FitScale,1), new Color(0.72f, 0.62f, 0.42f, 0.55f));
            }
            if (branchReward && strikes.Length > 1 && strikes[1] == 2 && InRewardReach())
            {
                LoreReaderUI.DrawInteractPrompt("G", rewardClaimed ? "重阅 · 转轮殿残录" : "展卷 · 转轮殿残录");
                return;
            }
            for (int i = 0; i < lanterns.Length; i++)
            {
                if (strikes[i] >= 2 || Vector3.Distance(player.transform.position, lanterns[i].transform.position) > 3f)
                    continue;
                GuideSystem.TriggerFirstTime("lantern");
                InkGoldUI.DrawText(new Rect(0, Screen.height * .78f, Screen.width, 32),
                    "普攻敲击冥灯 · " + strikes[i] + "/2",
                    InkGoldUI.SansFont, 21, InkGoldUI.Ivory, TextAnchor.MiddleCenter);
                break;
            }
        }
    }
}

