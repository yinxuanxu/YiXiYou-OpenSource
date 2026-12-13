using UnityEngine;

namespace Zaomeng.Systems.Visuals
{
    /// <summary>
    /// 《忆西游》3A 主角随身电影补光器（Hero Rim + Soft Face Fill + Ground GI Bounce）：
    /// - 零场景修改、零磁盘改动、零阴影开销（LightShadows.None，短半径 2.1~3.0m 仅覆盖主角周边）；
    /// - 跟随主相机视角动态补齐侧逆金属/披风轮廓光（Rim）、克制面部眼神柔光（Face Fill）与地面漫反射回弹（Bounce），
    ///   有效缓解大场景硬平行光下角色背光面发黑发平、金属甲片与发卡缺乏层次的问题；
    /// - 当「披挂」3D 暗棚（NineHeavenUnifiedHubUI）或主菜单开启时自动休眠让位，互不干扰。
    /// </summary>
    public sealed class WukongHeroLightRig : MonoBehaviour
    {
        public static WukongHeroLightRig Instance { get; private set; }

        [Header("3A 主角随身补光强度（克制自然，绝不过曝）")]
        public bool enableHeroRig = true;
        [Range(0f, 3.5f)] public float rimIntensity = 1.65f;
        [Range(0f, 2.0f)] public float fillIntensity = 0.68f;
        [Range(0f, 1.2f)] public float bounceIntensity = 0.34f;

        Transform cachedPlayer;
        Camera cachedCam;
        float nextResolveAt;

        Light rimLight;
        Light fillLight;
        Light bounceLight;
        bool lightsActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static WukongHeroLightRig EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<WukongHeroLightRig>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<WukongHeroLightRig>();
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
            BuildLights();
            ResolveTargets(force: true);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (rimLight != null) Destroy(rimLight.gameObject);
            if (fillLight != null) Destroy(fillLight.gameObject);
            if (bounceLight != null) Destroy(bounceLight.gameObject);
        }

        void BuildLights()
        {
            // 1. 侧逆轮廓光：勾勒肩甲乌铜、红披风丝绒与毛发边缘
            rimLight = CreateHeroPointLight("HeroRig_RimLight",
                new Color(1.00f, 0.91f, 0.78f), rimIntensity, 3.05f);

            // 2. 斜前柔和面部与胸甲补光：补出眼眸眼神光与面部毛发微层次
            fillLight = CreateHeroPointLight("HeroRig_FaceFill",
                new Color(0.95f, 0.94f, 0.91f), fillIntensity, 2.45f);

            // 3. 脚下环境漫反射回弹：模拟 Cycles 地面二次反弹 GI，提亮袍摆暗部褶皱
            bounceLight = CreateHeroPointLight("HeroRig_GroundBounce",
                new Color(0.78f, 0.85f, 0.90f), bounceIntensity, 2.15f);

            SetLightsEnabled(false);
        }

        Light CreateHeroPointLight(string goName, Color col, float intensity, float range)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
            return l;
        }

        void ResolveTargets(bool force = false)
        {
            float now = Time.unscaledTime;
            if (!force && now < nextResolveAt) return;
            nextResolveAt = now + 0.65f;

            if (cachedPlayer == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) cachedPlayer = tc.transform;
                else
                {
                    var go = GameObject.Find("Player");
                    if (go != null) cachedPlayer = go.transform;
                }
            }

            if (cachedCam == null || !cachedCam.isActiveAndEnabled)
            {
                cachedCam = Camera.main;
            }
        }

        void SetLightsEnabled(bool on)
        {
            if (lightsActive == on) return;
            lightsActive = on;
            if (rimLight != null) rimLight.enabled = on;
            if (fillLight != null) fillLight.enabled = on;
            if (bounceLight != null) bounceLight.enabled = on;
        }

        void LateUpdate()
        {
            if (!enableHeroRig || MainMenu.IsOpen || NineHeavenUnifiedHubUI.IsOpen)
            {
                SetLightsEnabled(false);
                return;
            }

            if (cachedPlayer == null || cachedCam == null || !cachedCam.isActiveAndEnabled)
            {
                ResolveTargets(force: false);
                if (cachedPlayer == null)
                {
                    SetLightsEnabled(false);
                    return;
                }
            }

            SetLightsEnabled(true);

            Vector3 p = cachedPlayer.position;
            Vector3 chest = p + Vector3.up * 1.24f;

            Vector3 viewFwd = cachedCam != null ? cachedCam.transform.forward : cachedPlayer.forward;
            viewFwd.y = 0f;
            if (viewFwd.sqrMagnitude < 0.0001f) viewFwd = cachedPlayer.forward;
            viewFwd.Normalize();
            Vector3 viewRight = Vector3.Cross(Vector3.up, viewFwd).normalized;

            // 暗环境（地府 / 夜间）微收补光防发灰，强光大场景保持立体边缘
            float envLuma = RenderSettings.ambientLight.grayscale;
            float darkScale = envLuma < 0.14f ? 0.78f : 1.0f;

            if (rimLight != null)
            {
                rimLight.transform.position = chest + viewFwd * 1.12f + viewRight * 0.92f + Vector3.up * 0.95f;
                rimLight.intensity = rimIntensity * darkScale;
            }

            if (fillLight != null)
            {
                fillLight.transform.position = chest - viewFwd * 1.05f - viewRight * 0.68f + Vector3.up * 0.42f;
                fillLight.intensity = fillIntensity * darkScale;
            }

            if (bounceLight != null)
            {
                bounceLight.transform.position = p + Vector3.up * 0.56f - viewFwd * 0.76f + viewRight * 0.25f;
                bounceLight.intensity = bounceIntensity * darkScale;
            }
        }
    }
}
