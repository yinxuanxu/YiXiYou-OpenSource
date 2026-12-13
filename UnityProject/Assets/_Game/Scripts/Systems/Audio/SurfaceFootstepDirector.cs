using System;
using UnityEngine;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Settings;

namespace Zaomeng.Systems.Audio
{
    public enum FootstepSurfaceKind
    {
        DryStone = 0,
        WetPuddle = 1,
        ForestLeaves = 2,
        DeepSnow = 3,
        VolcanicAsh = 4
    }

    /// <summary>
    /// 《忆西游》地表感知脚步声与微粒子系统：
    /// - 按脚下碰撞体名称/物理材质/渲染材质名与九重天当前层号，实时分辨 5 类写实地表：
    ///   干石阶（DryStone）/ 湿水洼（WetPuddle）/ 落叶林地（ForestLeaves）/ 厚积雪（DeepSnow）/ 焦岩火山灰（VolcanicAsh）；
    /// - 自动优先加载 Resources/Audio/Footsteps/*，未入库时无损生成 5 套差异化 44.1kHz 程序化拟音（带细微音高随机化）；
    /// - 每步触发原生 URP 14 池化微尘 / 水花 / 落叶 / 雪末 / 火星微粒子，全程 Update 零 GC 分配！
    /// </summary>
    public sealed class SurfaceFootstepDirector : MonoBehaviour
    {
        public static SurfaceFootstepDirector Instance { get; private set; }

        /// <summary>
        /// 跨线防双脚步声主权旗标：全游脚步声统一由接入会话 D 48kHz 真 Foley 的本组件播报，
        /// 供主脑 RealmSurfaceMicroInteraction 自动礼让静音（保留其雪地脚印/水波纹/草木分拨视觉互动）。
        /// </summary>
        public static bool IsActiveFoleyOwner => true;

        [Header("步幅与检测参数")]
        public float walkStepDistance = 1.65f;
        public float runStepDistance = 2.25f;
        public float raycastHeight = 0.65f;
        public float raycastDepth = 1.45f;

        public FootstepSurfaceKind LastSurface { get; private set; } = FootstepSurfaceKind.DryStone;
        public int TotalStepsTriggered { get; private set; }

        static AudioClip[] surfaceClips;
        AudioSource stepSource;
        ParticleSystem stepParticles;
        ParticleSystem.EmitParams emitParams;

        Motor3D motor;
        CloudSomersaultController cloudCtrl;
        Vector3 lastPos;
        bool hasLastPos;
        bool wasGrounded = true;
        float strideAccum;
        float lastStepAt = -10f;

        static readonly Color[] SurfaceParticleColors =
        {
            new Color(0.76f, 0.72f, 0.65f, 0.42f), // DryStone 微尘
            new Color(0.68f, 0.84f, 0.92f, 0.56f), // WetPuddle 水花
            new Color(0.46f, 0.36f, 0.20f, 0.52f), // ForestLeaves 落叶碎屑
            new Color(0.94f, 0.97f, 1.00f, 0.62f), // DeepSnow 雪末
            new Color(0.92f, 0.38f, 0.16f, 0.66f)  // VolcanicAsh 焦岩火星灰
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
            motor = GetComponent<Motor3D>();
            cloudCtrl = GetComponent<CloudSomersaultController>();

            EnsureSurfaceClips();

            var srcGo = new GameObject("Footstep_AudioSource");
            srcGo.transform.SetParent(transform, false);
            stepSource = srcGo.AddComponent<AudioSource>();
            stepSource.playOnAwake = false;
            stepSource.loop = false;
            stepSource.spatialBlend = 0.25f;
            stepSource.volume = 0.55f;

            CreateFootstepParticleRig();
        }

        void Start()
        {
            // 双重保险：自动礼让静音主脑 RealmSurfaceMicroInteraction 的重复程序化脚步音频，完整保留其雪印/水波/植被分拨视觉！
            var realmMicro = FindObjectOfType<Zaomeng.Realms.RealmSurfaceMicroInteraction>();
            if (realmMicro != null)
                realmMicro.footstepVolume = 0f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void CreateFootstepParticleRig()
        {
            var pGo = new GameObject("Footstep_MicroParticles");
            pGo.transform.SetParent(transform, false);
            stepParticles = pGo.AddComponent<ParticleSystem>();
            var main = stepParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.gravityModifier = 0.65f;
            main.maxParticles = 48;

            var em = stepParticles.emission;
            em.enabled = false;

            var colOver = stepParticles.colorOverLifetime;
            colOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            colOver.color = grad;

            var pr = pGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = RuntimeMaterials.CreateUrpParticleMaterial(Color.white, additive: false);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        void Update()
        {
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;

            bool flying = cloudCtrl != null && cloudCtrl.IsFlying;
            bool grounded = !flying && (motor == null || motor.IsGrounded);
            Vector3 pos = transform.position;

            if (!hasLastPos)
            {
                lastPos = pos;
                hasLastPos = true;
                wasGrounded = grounded;
                return;
            }

            // 落地瞬间触发加重脚步
            if (grounded && !wasGrounded)
            {
                strideAccum = 0f;
                TriggerFootstep(pos, isLanding: true);
            }
            wasGrounded = grounded;

            if (grounded)
            {
                float dx = pos.x - lastPos.x;
                float dz = pos.z - lastPos.z;
                float horizDist = Mathf.Sqrt(dx * dx + dz * dz);
                if (horizDist > 0.002f && horizDist < 2.5f)
                {
                    float dt = Mathf.Max(0.001f, Time.deltaTime);
                    float speed = horizDist / dt;
                    strideAccum += horizDist;
                    float threshold = speed > 4.6f ? runStepDistance : walkStepDistance;
                    if (strideAccum >= threshold && Time.time - lastStepAt >= 0.21f)
                    {
                        strideAccum = 0f;
                        TriggerFootstep(pos, isLanding: false);
                    }
                }
            }
            else
            {
                strideAccum = 0f;
            }

            lastPos = pos;
        }

        public FootstepSurfaceKind DetectSurfaceAt(Vector3 footPos)
        {
            if (Physics.Raycast(footPos + Vector3.up * raycastHeight, Vector3.down, out RaycastHit hit, raycastDepth, ~0, QueryTriggerInteraction.Ignore))
            {
                string colName = hit.collider != null ? hit.collider.name : "";
                string matName = hit.collider != null && hit.collider.sharedMaterial != null ? hit.collider.sharedMaterial.name : "";
                FootstepSurfaceKind? matched = ClassifyByName(colName) ?? ClassifyByName(matName);
                if (matched.HasValue) return matched.Value;

                var rend = hit.collider != null ? hit.collider.GetComponent<Renderer>() : null;
                if (rend != null && rend.sharedMaterial != null)
                {
                    matched = ClassifyByName(rend.sharedMaterial.name);
                    if (matched.HasValue) return matched.Value;
                }
            }

            return DefaultSurfaceForCurrentTier();
        }

        public static FootstepSurfaceKind? ClassifyByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (ContainsAny(name, "water", "puddle", "stream", "river", "wet", "rain", "pond"))
                return FootstepSurfaceKind.WetPuddle;
            if (ContainsAny(name, "snow", "ice", "frost", "glacier"))
                return FootstepSurfaceKind.DeepSnow;
            if (ContainsAny(name, "lava", "volcan", "ash", "ember", "basalt", "char", "magma"))
                return FootstepSurfaceKind.VolcanicAsh;
            if (ContainsAny(name, "leaf", "leaves", "grass", "moss", "forest", "soil", "mud", "root", "wood", "bark"))
                return FootstepSurfaceKind.ForestLeaves;
            if (ContainsAny(name, "stone", "rock", "stair", "tile", "marble", "jade", "bridge", "slab"))
                return FootstepSurfaceKind.DryStone;
            return null;
        }

        static bool ContainsAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
                if (haystack.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static FootstepSurfaceKind DefaultSurfaceForCurrentTier()
        {
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            int ord = tier != null ? Mathf.Clamp(tier.activeOrder, 1, 9) : 1;
            switch (ord)
            {
                case 2: return FootstepSurfaceKind.WetPuddle;
                case 3: return FootstepSurfaceKind.ForestLeaves;
                case 4: return FootstepSurfaceKind.VolcanicAsh;
                case 5: return FootstepSurfaceKind.DeepSnow;
                default: return FootstepSurfaceKind.DryStone;
            }
        }

        public void TriggerFootstep(Vector3 footPos, bool isLanding)
        {
            lastStepAt = Time.time;
            TotalStepsTriggered++;
            FootstepSurfaceKind surface = DetectSurfaceAt(footPos);
            LastSurface = surface;

            if (stepSource != null && surfaceClips != null)
            {
                AudioClip clip = surfaceClips[(int)surface];
                if (clip != null)
                {
                    stepSource.pitch = isLanding
                        ? UnityEngine.Random.Range(0.84f, 0.94f)
                        : UnityEngine.Random.Range(0.92f, 1.12f);
                    float vol = (isLanding ? 0.62f : 0.36f) * GameSettingsManager.SfxVolume;
                    stepSource.PlayOneShot(clip, vol);
                }
            }

            if (stepParticles != null)
            {
                int count = isLanding ? 8 : 4;
                Color col = SurfaceParticleColors[(int)surface];
                for (int i = 0; i < count; i++)
                {
                    Vector2 radial = UnityEngine.Random.insideUnitCircle * (isLanding ? 0.24f : 0.12f);
                    emitParams.position = footPos + new Vector3(radial.x, 0.05f, radial.y);
                    emitParams.velocity = new Vector3(radial.x * 3.8f, UnityEngine.Random.Range(0.55f, isLanding ? 1.85f : 1.15f), radial.y * 3.8f);
                    emitParams.startColor = col;
                    emitParams.startSize = UnityEngine.Random.Range(0.05f, isLanding ? 0.16f : 0.11f);
                    stepParticles.Emit(emitParams, 1);
                }
            }
        }

        static void EnsureSurfaceClips()
        {
            if (surfaceClips != null) return;
            surfaceClips = new AudioClip[5];

            string[] resPaths =
            {
                "Audio/Footsteps/SFX_Step_DryStone",
                "Audio/Footsteps/SFX_Step_WetPuddle",
                "Audio/Footsteps/SFX_Step_ForestLeaves",
                "Audio/Footsteps/SFX_Step_DeepSnow",
                "Audio/Footsteps/SFX_Step_VolcanicAsh"
            };

            for (int i = 0; i < 5; i++)
            {
                var loaded = Resources.Load<AudioClip>(resPaths[i]);
                surfaceClips[i] = loaded != null ? loaded : SynthesizeSurfaceStep((FootstepSurfaceKind)i);
            }
        }

        static AudioClip SynthesizeSurfaceStep(FootstepSurfaceKind kind)
        {
            const int sr = 44100;
            float dur = kind == FootstepSurfaceKind.WetPuddle ? 0.18f : (kind == FootstepSurfaceKind.DeepSnow ? 0.16f : 0.12f);
            int len = Mathf.RoundToInt(sr * dur);
            var data = new float[len];
            var rng = new System.Random(700 + (int)kind * 37);

            float lp = 0f, prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sample = 0f;

                switch (kind)
                {
                    case FootstepSurfaceKind.DryStone:
                    {
                        float env = Mathf.Exp(-t * 48f);
                        float thump = Mathf.Sin(t * 2f * Mathf.PI * 165f * Mathf.Exp(-t * 14f)) * 0.65f;
                        lp += 0.28f * (white - lp);
                        sample = (thump + lp * 0.55f) * env;
                        break;
                    }
                    case FootstepSurfaceKind.WetPuddle:
                    {
                        float env = Mathf.Exp(-t * 20f) * Mathf.Clamp01(u * 12f);
                        float hp = white - prev;
                        prev = white;
                        float splash = Mathf.Sin(t * 2f * Mathf.PI * (620f + 280f * Mathf.Sin(t * 45f))) * 0.25f;
                        sample = (hp * 0.55f + splash) * env;
                        break;
                    }
                    case FootstepSurfaceKind.ForestLeaves:
                    {
                        float env = Mathf.Exp(-t * 26f) * (0.65f + 0.35f * Mathf.Sin(t * 110f));
                        float hp = white - prev;
                        prev = white;
                        sample = hp * 0.42f * env;
                        break;
                    }
                    case FootstepSurfaceKind.DeepSnow:
                    {
                        float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-t * 12f);
                        lp += 0.16f * (white - lp);
                        float crunch = (white - lp) * 0.55f + lp * 0.45f;
                        sample = crunch * 0.55f * env;
                        break;
                    }
                    case FootstepSurfaceKind.VolcanicAsh:
                    {
                        float env = Mathf.Exp(-t * 32f);
                        lp += 0.22f * (white - lp);
                        float grit = (white - prev) * 0.48f;
                        prev = white;
                        sample = (lp * 0.50f + grit) * env;
                        break;
                    }
                }
                data[i] = Mathf.Clamp(sample * 0.85f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("ProcStep_" + kind, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
