using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 第七至第九重登顶揭示镜头控制器：
    /// - 第七重（巨树森林 z=262..292）：古树冠压顶，视角微收，聚焦头顶叶隙与前方林道
    /// - 第八重（天宫楼阁 z=307..340）：灯廊渐亮，视野平稳展开
    /// - 第九重（金顶神光 z=362..392）：撤去全部遮挡，镜头柔和微抬、FOV与视距舒展，
    ///   让玩家第一次完整看见翻涌云海、金顶圆台、双阙石狮与盘旋开明兽；进入战台(z>398)后自动平顺归位。
    /// </summary>
    public class SummitRevealCamera : MonoBehaviour
    {
        public Transform player;
        public ThirdPersonCamera tpCam;
        public Camera rawCam;

        [Header("基准参数")]
        public float baseFov = 55f;
        public float baseDistance = 6.2f;
        public float baseLookHeight = 1.5f;

        [Header("第九重登顶揭示参数")]
        public float revealFov = 62f;
        public float revealDistance = 7.35f;
        public float revealLookHeight = 2.15f;

        float currentBlend;

        /// <summary>供 ThirdPersonCamera 统一读取当前揭示目标视野，彻底杜绝双脚本逐帧抢写 Camera.fieldOfView 导致画面抖动。</summary>
        public float CurrentTargetFov => Mathf.Lerp(baseFov, revealFov, currentBlend);

        void Awake()
        {
            if (rawCam == null) rawCam = GetComponent<Camera>();
            if (tpCam == null) tpCam = GetComponent<ThirdPersonCamera>();
        }

        void LateUpdate()
        {
            if (player == null)
            {
                var pGo = GameObject.Find("Player");
                if (pGo != null) player = pGo.transform;
                if (player == null) return;
            }
            if (rawCam == null) rawCam = GetComponent<Camera>();
            if (tpCam == null) tpCam = GetComponent<ThirdPersonCamera>();

            float z = player.position.z;
            // 在第九重天门后 (z=360 -> 391) 平滑拉升揭示强度，踏入战台深处 (z=396 -> 404) 后回到标准战斗机位
            float climbIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(358f, 386f, z));
            float arenaOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(395f, 405f, z));
            float targetBlend = climbIn * arenaOut;

            currentBlend = Mathf.MoveTowards(currentBlend, targetBlend, Time.deltaTime * 1.25f);

            // 若同机挂载了 ThirdPersonCamera，则由其统一合成基础 FOV + 腾云/蓄势动态呼吸，避免双写拉扯抖屏
            if (rawCam != null && (tpCam == null || !tpCam.isActiveAndEnabled))
            {
                rawCam.fieldOfView = CurrentTargetFov;
            }
            if (tpCam != null)
            {
                tpCam.lookHeight = Mathf.Lerp(baseLookHeight, revealLookHeight, currentBlend);
            }
        }
    }
}
