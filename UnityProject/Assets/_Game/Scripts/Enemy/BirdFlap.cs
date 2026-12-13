using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 鸟形敌人的骨骼程序化动画（全重小怪 + Boss 通用）：
    /// 待机悬浮扇翅 + 前啄猛刺（Windup 后仰蓄力 → AttackStrike 前冲低头猛啄）
    /// + 展翼施法（CastWindup 张翼蓄能 → CastRelease 猛力挥翼）+ 俯冲 + 受击抖动 + 元素灵光羽屑。
    /// </summary>
    public class BirdFlap : MonoBehaviour
    {
        [Header("扇翅")]
        public float idleFlapAngle = 12f;
        public float idleFlapSpeed = 3.2f;
        public float moveFlapAngle = 34f;
        public float moveFlapSpeed = 7f;
        public float smoothSpeed = 8f;

        [Header("点头")]
        public float headNodDeg = 0f;
        public float headNodSpeed = 2.1f;

        [Header("悬浮")]
        public float hoverLift = 0.28f;
        public float hoverBob = 0.06f;
        public float hoverBobSpeed = 1.6f;

        [Header("受击")]
        public float hitShake = 0.16f;

        Transform wingL, wingR, head, spine;
        Transform armature;
        Vector3 armatureBasePos;
        Quaternion baseL, baseR, baseH, baseS;
        float t, shake, flapBlend;
        Damageable health;
        Motor3D motor;
        TravelEnemyAI ai;
        float fold, pitch, rise, lunge;

        void Awake()
        {
            ai = GetComponent<TravelEnemyAI>();
            motor = GetComponent<Motor3D>();
            health = GetComponent<Damageable>();
            if (health != null) health.Damaged += OnDamaged;

            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                // 放大局部包围盒防止振翅时被误剔除，同时关闭 updateWhenOffscreen 避免远方敌人每帧白跑 50ms+ CPU 蒙皮
                smr.updateWhenOffscreen = false;
                var lb = smr.localBounds;
                smr.localBounds = new Bounds(lb.center, Vector3.Max(lb.size * 2.5f, new Vector3(4f, 4f, 4f)));
                Transform rb = smr.rootBone != null ? smr.rootBone : (smr.bones.Length > 0 ? smr.bones[0] : null);
                if (rb != null)
                {
                    armature = rb.parent != null ? rb.parent : rb;
                    armatureBasePos = armature.localPosition;
                }
            }

            foreach (var tr in GetComponentsInChildren<Transform>())
            {
                string n = tr.name.ToLower().Replace(" ", "");
                if (wingL == null && n.Contains("wingl")) { wingL = tr; baseL = tr.localRotation; }
                else if (wingR == null && n.Contains("wingr")) { wingR = tr; baseR = tr.localRotation; }
                else if (head == null && n.Contains("head") && !n.Contains("end")) { head = tr; baseH = tr.localRotation; }
                else if (spine == null && n.Contains("spine")) { spine = tr; baseS = tr.localRotation; }
            }
        }

        static Texture2D auraOrbTex;

        static Texture2D GetAuraOrbTex()
        {
            if (auraOrbTex != null) return auraOrbTex;
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y + 0.5f) / S * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / S * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float a = Mathf.Clamp01(Mathf.Exp(-r2 * 4.8f) * Mathf.Clamp01((0.95f - Mathf.Sqrt(r2)) / 0.25f));
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }
            t.SetPixels(px);
            t.Apply();
            auraOrbTex = t;
            return auraOrbTex;
        }

        void Start()
        {
            if (ai != null && !ai.isBoss) AttachElementAura();
        }

        void AttachElementAura()
        {
            if (transform.Find("ElementAura_VFX") != null) return;
            var go = new GameObject("ElementAura_VFX");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, hoverLift + 0.18f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            Color ec = ai.elementColor;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(ec.r, ec.g, ec.b, 0.72f),
                new Color(Mathf.Min(1f, ec.r + 0.2f), Mathf.Min(1f, ec.g + 0.2f), Mathf.Min(1f, ec.b + 0.2f), 0.38f));
            main.maxParticles = 14;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 6f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.26f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(ec, 0f), new GradientColorKey(ec, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            Shader shd = Shader.Find("Zaomeng/SoftAdditiveParticle");
            if (shd == null) shd = Shader.Find("Sprites/Default");
            if (shd != null)
            {
                var mat = new Material(shd);
                mat.SetTexture("_MainTex", GetAuraOrbTex());
                mat.SetColor("_Color", Color.white);
                psr.sharedMaterial = mat;
            }
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        void OnDamaged(DamageInfo info) { shake = hitShake; }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            ApplyPoseForDelta(dt);
        }

        /// <summary>按给定增量推进并写入当前骨骼攻击/飞行姿态（同时供实机运行时与编辑器姿态验证使用）。</summary>
        public void ApplyPoseForDelta(float dt)
        {
            t += dt;
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.5f);

            float planarSpeed = motor != null ? new Vector2(motor.Planar.x, motor.Planar.z).magnitude : 0f;
            float want = Mathf.Clamp01(planarSpeed / 3f);
            flapBlend = dt > 0f ? Mathf.Lerp(flapBlend, want, 1f - Mathf.Exp(-smoothSpeed * dt)) : want;

            float speed = Mathf.Lerp(idleFlapSpeed, moveFlapSpeed, flapBlend);
            float amp = Mathf.Lerp(idleFlapAngle, moveFlapAngle, flapBlend);
            float a = Mathf.Sin(t * speed) * amp;

            float targetFold = 0f, targetPitch = 0f, targetRise = 0f, targetLunge = 0f;
            if (ai != null)
            {
                float progress = ai.StateProgress;
                bool heavy = ai.IsHeavySwing;
                switch (ai.Current)
                {
                    case TravelEnemyAI.State.Windup:
                        // 后仰蓄力收翅，准备前啄
                        targetFold = Mathf.Lerp(8f, heavy ? 38f : 30f, progress);
                        targetPitch = Mathf.Lerp(0f, heavy ? -32f : -24f, progress);
                        targetRise = 0.08f * progress;
                        targetLunge = -0.09f * progress;
                        break;

                    case TravelEnemyAI.State.AttackStrike:
                        // 猛力前探俯身下啄（WingGust 为双翅向前猛拍扫击）
                        if (ai.attackStyle == TravelEnemyAI.AttackStyle.WingGust)
                        {
                            targetFold = Mathf.Lerp(32f, -34f, Mathf.SmoothStep(0f, 1f, progress));
                            targetPitch = 22f * Mathf.Sin(progress * Mathf.PI);
                            targetLunge = 0.16f * Mathf.Sin(progress * Mathf.PI);
                        }
                        else
                        {
                            float peak = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
                            targetFold = -20f * peak;
                            targetPitch = Mathf.Lerp(14f, heavy ? 38f : 32f, peak);
                            targetLunge = (heavy ? 0.24f : 0.20f) * peak;
                            targetRise = -0.02f * peak;
                        }
                        break;

                    case TravelEnemyAI.State.CastWindup:
                        // 张翼高悬蓄能
                        targetFold = Mathf.Lerp(10f, 40f, progress);
                        targetPitch = -18f * progress;
                        targetRise = 0.14f * progress;
                        targetLunge = -0.06f * progress;
                        break;

                    case TravelEnemyAI.State.CastRelease:
                        // 猛力挥翼射出元素羽弹
                        targetFold = Mathf.Lerp(36f, -46f, Mathf.SmoothStep(0f, 1f, progress));
                        targetPitch = Mathf.Lerp(-12f, 22f, progress);
                        targetRise = 0.06f * (1f - progress);
                        targetLunge = 0.14f * Mathf.Sin(progress * Mathf.PI);
                        break;

                    case TravelEnemyAI.State.DiveCharge:
                        targetFold = 32f * Mathf.SmoothStep(0f, 1f, progress);
                        targetPitch = -18f;
                        targetRise = 0.18f;
                        targetLunge = -0.08f;
                        break;

                    case TravelEnemyAI.State.DiveStrike:
                        targetFold = -34f;
                        targetPitch = 34f;
                        targetRise = Mathf.Lerp(0.12f, -0.04f, progress);
                        targetLunge = 0.16f;
                        break;

                    case TravelEnemyAI.State.DiveBrake:
                        targetFold = 38f * (1f - progress);
                        targetPitch = -20f * (1f - progress);
                        break;

                    case TravelEnemyAI.State.Recover:
                        targetPitch = 14f * (1f - progress);
                        targetFold = -12f * (1f - progress);
                        targetLunge = 0.06f * (1f - progress);
                        break;

                    case TravelEnemyAI.State.Hurt:
                        targetPitch = -22f;
                        targetFold = -14f;
                        targetLunge = -0.08f;
                        break;

                    case TravelEnemyAI.State.Dead:
                        targetPitch = 34f;
                        targetFold = -42f;
                        targetRise = -hoverLift;
                        break;
                }
            }

            float follow = dt > 0f ? (1f - Mathf.Exp(-22f * dt)) : 1f;
            fold = Mathf.Lerp(fold, targetFold, follow);
            pitch = Mathf.Lerp(pitch, targetPitch, follow);
            rise = Mathf.Lerp(rise, targetRise, follow);
            lunge = Mathf.Lerp(lunge, targetLunge, follow);

            float idleWeight = 1f - Mathf.Clamp01(Mathf.Abs(fold) / 22f);
            Vector3 fwdWorld = ai != null ? ai.FacingForwardWorld : transform.forward;
            fwdWorld.y = 0f;
            if (fwdWorld.sqrMagnitude < 1e-4f) fwdWorld = transform.forward;
            fwdWorld.Normalize();
            Vector3 rightWorld = Vector3.Cross(Vector3.up, fwdWorld).normalized;

            if (armature != null)
            {
                float lift = hoverLift + rise + Mathf.Sin(t * hoverBobSpeed) * hoverBob * idleWeight;
                Vector3 fwdLocal = armature.parent != null
                    ? armature.parent.InverseTransformDirection(fwdWorld)
                    : Vector3.forward;
                float invScale = Mathf.Max(0.25f, transform.lossyScale.z);
                Vector3 upLocal = armature.parent != null
                    ? armature.parent.InverseTransformDirection(Vector3.up)
                    : Vector3.up;
                armature.localPosition = armatureBasePos + upLocal * lift + fwdLocal * (lunge / Mathf.Max(0.4f, invScale * 0.45f));
            }

            RotateFromRest(spine, baseS, rightWorld, pitch);
            float spread = fold - a * idleWeight;
            RotateFromRest(wingL, baseL, fwdWorld, spread);
            RotateFromRest(wingR, baseR, fwdWorld, -spread);
            if (headNodDeg > 0.01f || Mathf.Abs(shake) > 0.01f)
                RotateFromRest(head, baseH, rightWorld, Mathf.Sin(t * headNodSpeed) * headNodDeg
                    + shake * Mathf.Sin(t * 60f) * 12f);
        }

        static void RotateFromRest(Transform bone, Quaternion rest, Vector3 worldAxis, float degrees)
        {
            if (bone == null || bone.parent == null) return;
            Vector3 axis = bone.parent.InverseTransformDirection(worldAxis);
            if (axis.sqrMagnitude < 1e-6f) return;
            bone.localRotation = Quaternion.AngleAxis(degrees, axis.normalized) * rest;
        }
    }
}
