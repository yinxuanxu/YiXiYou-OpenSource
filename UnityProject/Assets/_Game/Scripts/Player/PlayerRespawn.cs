using System.Collections;
using UnityEngine;
using Zaomeng.Systems.Flight;

namespace Zaomeng
{
    /// <summary>
    /// 玩家死亡、摔落与落水处理（《黑神话：悟空》式合理梯度规则）：
    /// - 0 ~ 12m 落地无伤；12 ~ 24m 按落差扣 15% ~ 55% 生命（不秒杀）；>= 24m 落地重伤（75% 生命）；
    /// - 持续悬空下坠超过 30m 才判定跌入无底深渊（普通模式坠亡回重生点；无敌测试模式自动拉回安全崖边）；
    /// - 筋斗云飞行期（含收云/落云震地短暂宽限）与主动空中下劈重击豁免摔伤；
    /// - 浅滩/玉泉可自由涉水；幽冥奈河深水无碰撞体时安全拉回岸边检查点，不判暴毙。
    /// </summary>
    public class PlayerRespawn : MonoBehaviour
    {
        public float delay = 1.8f;
        public float invulnAfterRespawn = 1.2f;

        // 合理摔落梯度（米，可在 Inspector 微调）
        public float safeFallHeight = 12f;
        public float heavyFallHeight = 24f;
        public float abyssKillDepth = 30f;
        public float postFlightGraceSeconds = 0.65f;

        Damageable health;
        Motor3D motor;
        TravelCombat combat;
        GameFlow flow;
        UnderworldPreview underworld;
        ThirdPersonCamera playerCamera;
        Renderer riverRenderer;
        bool riverSearchDone;
        float nextRiverProbeAt;
        int riverProbeCount;
        float drownCooldownUntil;

        Vector3 checkpoint;
        Vector3 lastSafePos;
        bool hasSafePos;
        float nextSafeRecordAt;

        float fallOriginY;
        float prevFrameY;
        bool wasGrounded = true;
        bool wasFlying;
        bool wasAerialSmash;
        float fallExemptUntil;
        bool respawning;
        bool fell;

        void Awake()
        {
            health = GetComponent<Damageable>();
            motor = GetComponent<Motor3D>();
            combat = GetComponent<TravelCombat>();
            checkpoint = transform.position;
            lastSafePos = checkpoint;
            hasSafePos = true;
            fallOriginY = checkpoint.y;
            prevFrameY = checkpoint.y;

            if (health != null) health.Died += OnDied;
        }

        void Start()
        {
            flow = FindObjectOfType<GameFlow>();
            underworld = FindObjectOfType<UnderworldPreview>();
            playerCamera = FindObjectOfType<ThirdPersonCamera>();
            TryCacheRiverRenderer();
        }

        bool cloudDrop;
        int dropFrame;
        public void BeginCloudDrop()
        {
            cloudDrop = true;
            dropFrame = Time.frameCount;
            wasFlying = wasGrounded = false;
            fallOriginY = prevFrameY = transform.position.y;
            fallExemptUntil = 0f;
        }

        void Update()
        {
            if (Time.deltaTime <= 0f || motor == null) return;
            if (flow != null && flow.State != GameFlow.Phase.Playing) return;

            CheckDrown();                                   // 落水判定不依赖 health/flow
            if (!flow || !health || !health.IsAlive) return;

            float posY = transform.position.y;

            // 单帧传送保护（跨重天/舆图/F7 瞬移绝不误判高空坠落）
            if (Mathf.Abs(posY - prevFrameY) > 10f)
            {
                cloudDrop = false;
                fallOriginY = posY;
                prevFrameY = posY;
                wasGrounded = motor.IsGrounded;
                return;
            }
            prevFrameY = posY;

            // 1. 筋斗云飞行期间（含起云/巡航/俯冲/落云震地）完全豁免坠落高度与摔伤
            var cloud = CloudSomersaultController.Instance;
            bool isFlying = cloud != null && cloud.IsFlying && cloud.gameObject == gameObject;
            if (isFlying)
            {
                fallOriginY = posY;
                cloudDrop = false;
                wasFlying = true;
                wasGrounded = false;
                fallExemptUntil = Time.time + postFlightGraceSeconds;
                return;
            }
            if (wasFlying)
            {
                wasFlying = false;
                fallOriginY = posY;
                fallExemptUntil = Time.time + postFlightGraceSeconds;
            }

            // 2. 主动空中下劈重击过程及落地瞬间豁免摔伤
            bool isAerialSmash = combat != null && combat.IsAerialSmash;
            if (isAerialSmash)
            {
                wasAerialSmash = true;
                fallOriginY = Mathf.Min(fallOriginY, posY);
                fallExemptUntil = Mathf.Max(fallExemptUntil, Time.time + 0.35f);
            }
            else if (wasAerialSmash && motor.IsGrounded)
            {
                wasAerialSmash = false;
                fallOriginY = posY;
            }

            // 3. 地府自管深渊段交由 UnderworldPreview 接管
            if (underworld != null && underworld.HandlesFall)
            {
                fallOriginY = posY;
                wasGrounded = motor.IsGrounded;
                return;
            }

            // 4. 落地结算（按真实落差计算摔伤，告别 7m 凌空秒杀）
            // Motor3D can retain its pre-flight ground flag until the next movement tick.
            if (motor.IsGrounded && (!cloudDrop || Time.frameCount > dropFrame + 1))
            {
                cloudDrop = false;
                if (!wasGrounded)
                    EvaluateLandingImpact(posY);

                wasGrounded = true;
                fallOriginY = posY;

                if (Time.time >= nextSafeRecordAt && !IsInsideDeepRiver(transform.position))
                {
                    lastSafePos = transform.position;
                    hasSafePos = true;
                    nextSafeRecordAt = Time.time + 0.35f;
                }
                return;
            }

            // 5. 空中下坠监测
            wasGrounded = false;
            // 若被气流/台阶抬高显著超过起跳高度，才抬升起算基准（普通跳跃不虚增落差）
            if (posY > fallOriginY + 5f)
                fallOriginY = posY;

            if (motor.VerticalSpeed < -0.5f && posY < fallOriginY - abyssKillDepth
                && !(cloudDrop && Physics.Raycast(transform.position, Vector3.down, 250f, ~0, QueryTriggerInteraction.Ignore)))
            {
                if (NineHeavenDevSandbox.GodModeEnabled)
                {
                    Vector3 rescue = hasSafePos ? lastSafePos : checkpoint;
                    motor.Teleport(rescue);
                    var tcRescue = GetComponent<TravelController>();
                    if (tcRescue != null) { tcRescue.SnapPlayerToGroundSafe(0.80f); rescue = transform.position; }
                    fallOriginY = rescue.y;
                    prevFrameY = rescue.y;
                    wasGrounded = true;
                    if (playerCamera != null) playerCamera.Snap();
                    Toast.Show("无敌测试护体 · 已拉回安全高台", 1.4f);
                    return;
                }
                fell = true;
                health.KillFromFall();
            }
        }

        void EvaluateLandingImpact(float landY)
        {
            if (Time.time < fallExemptUntil) return;
            if (NineHeavenDevSandbox.GodModeEnabled || health.invulnerable) return;

            float drop = fallOriginY - landY;
            if (drop < safeFallHeight) return;

            float ratio;
            if (drop < heavyFallHeight)
            {
                float t = Mathf.InverseLerp(safeFallHeight, heavyFallHeight, drop);
                ratio = Mathf.Lerp(0.15f, 0.55f, t);
            }
            else
            {
                ratio = 0.75f;
            }

            float dmg = Mathf.Max(1f, Mathf.Round(health.MaxHealth * ratio));
            bool willDie = health.Health <= dmg;
            if (willDie) fell = true;

            health.TakeDamage(new DamageInfo(dmg, transform.position, Vector3.zero, null, heavy: drop >= 18f, isDot: true));
            if (!Sfx.PlayTraversalCue(Sfx.TrvLandHeavyThud, 0.84f))
                Sfx.HeavyHit();
            Vfx.RingBurst(transform.position + Vector3.up * 0.08f, 0.25f, drop >= 18f ? 2.4f : 1.6f,
                new Color(0.76f, 0.72f, 0.64f, 0.55f), 0.36f, true);

            if (health.IsAlive)
                Toast.Show($"高处重摔（-{Mathf.RoundToInt(dmg)} 生命）", 1.5f);
        }

        void OnDestroy()
        {
            if (health != null) health.Died -= OnDied;
        }

        void TryCacheRiverRenderer()
        {
            if (riverRenderer != null || riverSearchDone) return;
            var all = FindObjectsOfType<Renderer>();
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null) continue;
                if (r.name.IndexOf("river", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    riverRenderer = r;
                    riverSearchDone = true;
                    return;
                }
            }
            riverProbeCount++;
            if (riverProbeCount >= 3) riverSearchDone = true;
            else nextRiverProbeAt = Time.time + 1.2f;
        }

        bool IsInsideDeepRiver(Vector3 p)
        {
            if (riverRenderer == null) return false;
            Bounds b = riverRenderer.bounds;
            if (p.y > b.max.y - 0.25f) return false;
            if (p.x < b.min.x + 0.25f || p.x > b.max.x - 0.25f) return false;
            if (p.z < b.min.z + 0.25f || p.z > b.max.z - 0.25f) return false;
            return true;
        }

        /// <summary>
        /// 奈河深水落水：水面无碰撞体（MeshCollider 已禁用），人会沉入河床。
        /// 浅水/玉泉可自由涉水；深水按水面包围盒判定，安全拉回最近岸边检查点，不走进死亡结算。
        /// </summary>
        void CheckDrown()
        {
            if (riverRenderer == null)
            {
                if (!riverSearchDone && Time.time >= nextRiverProbeAt)
                    TryCacheRiverRenderer();
                return;
            }
            if (Time.time < drownCooldownUntil) return;
            if (!IsInsideDeepRiver(transform.position)) return;

            drownCooldownUntil = Time.time + 1.5f;
            if (motor != null) motor.Teleport(checkpoint); else transform.position = checkpoint;
            var tcDrown = GetComponent<TravelController>();
            if (tcDrown != null) tcDrown.SnapPlayerToGroundSafe(0.80f);
            fallOriginY = transform.position.y;
            prevFrameY = transform.position.y;
            wasGrounded = true;
            fell = false;
            if (playerCamera != null) playerCamera.Snap();
            Toast.Show("落水 · 回到最近的检查点", 1.6f);
        }

        public void SetCheckpoint(Vector3 pos)
        {
            checkpoint = pos;
            lastSafePos = pos;
            hasSafePos = true;
            fallOriginY = pos.y;
            prevFrameY = pos.y;
        }

        void OnDied(DamageInfo info)
        {
            if (respawning) return;
            if (flow && flow.ShowDefeat(this, fell)) return;
            StartCoroutine(RespawnRoutine(delay));
        }

        internal void RespawnFromDefeat()
        {
            if (!respawning) StartCoroutine(RespawnRoutine(0f));
        }

        IEnumerator RespawnRoutine(float wait)
        {
            respawning = true;
            if (wait > 0f) yield return new WaitForSeconds(wait);

            if (motor != null) motor.Teleport(checkpoint);
            else transform.position = checkpoint;
            var tcRespawn = GetComponent<TravelController>();
            if (tcRespawn != null) tcRespawn.SnapPlayerToGroundSafe(0.80f);
            Vector3 landedPos = transform.position;
            fallOriginY = landedPos.y;
            prevFrameY = landedPos.y;
            lastSafePos = landedPos;
            hasSafePos = true;
            wasGrounded = true;
            wasFlying = false;
            wasAerialSmash = false;
            fell = false;

            if (health != null)
            {
                health.ResetHealth();
                health.invulnerable = true;
            }
            var rs = GetComponent<RealmStatus>();
            if (rs != null) rs.Clear();
            Zaomeng.Systems.Combat.GourdBrewSystem.Instance?.RefillCharges(silent: true);

            yield return new WaitForSeconds(invulnAfterRespawn);
            if (health != null) health.invulnerable = false;

            respawning = false;
        }
    }
}
