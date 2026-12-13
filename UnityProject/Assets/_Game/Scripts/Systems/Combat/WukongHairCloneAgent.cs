using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 单尊 91 骨活体金猴分身独立 AI：
    /// 实时驱动黑悟空 35+ 动捕状态机（冲刺奔跑 / 疾冲突刺 / 三连扫棍 / 蓄力重砸 / 待机花棍）+ 0-GC 寻敌 + 120° 包抄。
    /// </summary>
    public sealed class WukongHairCloneAgent : MonoBehaviour
    {
        static readonly int HashSpeed = Animator.StringToHash("Speed");
        static readonly int HashLocoSpeedMul = Animator.StringToHash("LocoSpeedMul");
        static readonly int HashActionSpeedMul = Animator.StringToHash("ActionSpeedMul");
        static readonly int HashAttackCombo = Animator.StringToHash("AttackCombo");
        static readonly int HashAttackTrigger = Animator.StringToHash("AttackTrigger");
        static readonly int HashFocusTier = Animator.StringToHash("FocusTier");
        static readonly int HashChargedSmash = Animator.StringToHash("ChargedSmash");
        static readonly int HashSprintAttack = Animator.StringToHash("SprintAttack");
        static readonly int HashIdleStaffSpin = Animator.StringToHash("IdleStaffSpin");

        GameObject ownerPlayer;
        Transform visualPivot;
        Transform fallbackStaffPivot;
        Animator cloneAnimator;
        TrailRenderer tipTrailTop;
        TrailRenderer tipTrailBot;
        List<Mesh> ownedMeshes;
        List<Material> ownedMats;
        List<Material> fadeMats;

        bool isAnimatedV4;
        bool hasSpeed, hasLocoMul, hasActionMul, hasCombo, hasAtkTrig, hasFocusTier, hasChargedSmash, hasSprintAtk, hasIdleSpin;

        float baseAttack;
        float dieAt;
        float flankAngleDeg;

        Damageable currentTarget;
        float nextRetargetAt;
        float attackCooldown;
        float idleSpinCooldown;
        float smoothedAnimSpeed;
        int beatIndex;
        bool openingDashDone;
        bool swinging;
        float swingElapsed;
        float swingDuration;
        bool swingHitDone;
        bool swingHeavy;
        float groundY;

        static readonly Collider[] enemyScanBuf = new Collider[24];

        public void InitializeAnimatedV4(
            GameObject owner, Transform rigRoot, Animator anim,
            TrailRenderer trailTop, TrailRenderer trailBot,
            List<Material> allOwnedMats, List<Material> fadeTargetMats,
            float playerBaseAtk, float lifetime, float flankDeg)
        {
            isAnimatedV4 = true;
            ownerPlayer = owner;
            visualPivot = rigRoot;
            cloneAnimator = anim;
            tipTrailTop = trailTop;
            tipTrailBot = trailBot;
            ownedMats = allOwnedMats;
            fadeMats = fadeTargetMats;
            baseAttack = Mathf.Max(14f, playerBaseAtk);
            dieAt = Time.time + lifetime;
            flankAngleDeg = flankDeg;
            groundY = transform.position.y;
            attackCooldown = Random.Range(0.06f, 0.22f);
            idleSpinCooldown = Random.Range(1.4f, 2.8f);
            CacheAnimatorParams();
        }

        public void InitializeFallback(
            GameObject owner, Transform visual, Transform staff,
            List<Mesh> meshes, List<Material> mats,
            float playerBaseAtk, float lifetime, float flankDeg)
        {
            isAnimatedV4 = false;
            ownerPlayer = owner;
            visualPivot = visual;
            fallbackStaffPivot = staff;
            ownedMeshes = meshes;
            ownedMats = mats;
            fadeMats = mats;
            baseAttack = Mathf.Max(14f, playerBaseAtk);
            dieAt = Time.time + lifetime;
            flankAngleDeg = flankDeg;
            groundY = transform.position.y;
            attackCooldown = Random.Range(0.08f, 0.24f);
        }

        void CacheAnimatorParams()
        {
            if (cloneAnimator == null || cloneAnimator.runtimeAnimatorController == null) return;
            var ps = cloneAnimator.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                int h = ps[i].nameHash;
                if (h == HashSpeed) hasSpeed = true;
                else if (h == HashLocoSpeedMul) hasLocoMul = true;
                else if (h == HashActionSpeedMul) hasActionMul = true;
                else if (h == HashAttackCombo) hasCombo = true;
                else if (h == HashAttackTrigger) hasAtkTrig = true;
                else if (h == HashFocusTier) hasFocusTier = true;
                else if (h == HashChargedSmash) hasChargedSmash = true;
                else if (h == HashSprintAttack) hasSprintAtk = true;
                else if (h == HashIdleStaffSpin) hasIdleSpin = true;
            }
            if (hasLocoMul) cloneAnimator.SetFloat(HashLocoSpeedMul, 1.18f);
            if (hasActionMul) cloneAnimator.SetFloat(HashActionSpeedMul, 1.08f);
        }

        void OnDestroy()
        {
            if (ownedMeshes != null)
            {
                for (int i = 0; i < ownedMeshes.Count; i++)
                    if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
                ownedMeshes.Clear();
            }
            if (ownedMats != null)
            {
                for (int i = 0; i < ownedMats.Count; i++)
                    if (ownedMats[i] != null) Destroy(ownedMats[i]);
                ownedMats.Clear();
            }
        }

        void SetTrailsEmitting(bool on)
        {
            if (tipTrailTop != null && tipTrailTop.emitting != on) tipTrailTop.emitting = on;
            if (tipTrailBot != null && tipTrailBot.emitting != on) tipTrailBot.emitting = on;
        }

        void Update()
        {
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;

            if (ownerPlayer == null || Time.time >= dieAt)
            {
                WukongHairCloneSystem.SpawnGoldenHairPoof(transform.position + Vector3.up * 0.95f, 18);
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            if (Time.time >= nextRetargetAt || currentTarget == null || !currentTarget.IsAlive)
            {
                nextRetargetAt = Time.time + 0.35f;
                currentTarget = FindBestTarget();
            }

            // 消散前 0.85s 柔和半透淡出
            float rem = dieAt - Time.time;
            if (rem < 0.85f && fadeMats != null)
            {
                float alpha = Mathf.Clamp01(rem / 0.85f) * 0.80f;
                for (int i = 0; i < fadeMats.Count; i++)
                {
                    var mat = fadeMats[i];
                    if (mat == null) continue;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        Color c = mat.GetColor("_BaseColor");
                        c.a = alpha;
                        mat.SetColor("_BaseColor", c);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        Color c = mat.GetColor("_Color");
                        c.a = alpha;
                        mat.SetColor("_Color", c);
                    }
                }
            }

            if (swinging)
            {
                TickSwing(dt);
                return;
            }

            SetTrailsEmitting(false);
            if (attackCooldown > 0f) attackCooldown -= dt;

            if (currentTarget != null && currentTarget.IsAlive)
            {
                Vector3 toTarget = currentTarget.transform.position - transform.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist > 0.05f)
                {
                    Quaternion look = Quaternion.LookRotation(toTarget / dist, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-14f * dt));
                }

                // 初见中距（2.8~4.6m）直接发动 91 骨疾冲突刺起手
                if (!openingDashDone && dist >= 2.75f && dist <= 4.65f && attackCooldown <= 0f)
                {
                    openingDashDone = true;
                    BeginOpeningSprintStrike();
                    return;
                }

                if (dist <= 2.65f && attackCooldown <= 0f)
                {
                    BeginNextSwing();
                    return;
                }

                // 120° 包抄走位点：奔跑包夹目标，不与主角或同伴挤作一团
                Vector3 toOwner = ownerPlayer.transform.position - currentTarget.transform.position;
                toOwner.y = 0f;
                Vector3 baseRadial = toOwner.sqrMagnitude > 0.04f ? toOwner.normalized : -transform.forward;
                Vector3 flankDir = Quaternion.Euler(0f, flankAngleDeg, 0f) * baseRadial;
                Vector3 desiredPos = currentTarget.transform.position + flankDir * 1.95f;
                bool moved = MoveTowardPoint(desiredPos, 9.5f, dt);
                UpdateLocomotionVisual(moved ? 1.0f : 0f, dt);
            }
            else
            {
                Vector3 guardOffset = Quaternion.Euler(0f, flankAngleDeg, 0f) * ownerPlayer.transform.forward * 2.15f;
                Vector3 guardPos = ownerPlayer.transform.position + guardOffset;
                float d = Vector3.Distance(transform.position, guardPos);
                if (d > 1.05f)
                {
                    bool moved = MoveTowardPoint(guardPos, 8.6f, dt);
                    UpdateLocomotionVisual(moved ? 0.85f : 0f, dt);
                }
                else
                {
                    UpdateLocomotionVisual(0f, dt);
                    if (isAnimatedV4 && hasIdleSpin && cloneAnimator != null)
                    {
                        idleSpinCooldown -= dt;
                        if (idleSpinCooldown <= 0f)
                        {
                            idleSpinCooldown = Random.Range(2.8f, 4.4f);
                            cloneAnimator.SetTrigger(HashIdleStaffSpin);
                        }
                    }
                }
            }
        }

        bool MoveTowardPoint(Vector3 targetPt, float speed, float dt)
        {
            Vector3 delta = targetPt - transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.08f) return false;

            Vector3 dir = delta / dist;
            float step = Mathf.Min(dist, speed * dt);
            Vector3 next = transform.position + dir * step;
            Vector3 snapped = WukongHairCloneSystem.SnapToGround(next, groundY);
            groundY = Mathf.Lerp(groundY, snapped.y, 1f - Mathf.Exp(-16f * dt));
            transform.position = new Vector3(next.x, groundY, next.z);

            if (currentTarget == null)
            {
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-12f * dt));
            }
            return true;
        }

        void UpdateLocomotionVisual(float targetSpeed01, float dt)
        {
            if (isAnimatedV4 && cloneAnimator != null)
            {
                smoothedAnimSpeed = Mathf.Lerp(smoothedAnimSpeed, targetSpeed01, 1f - Mathf.Exp(-12f * dt));
                if (hasSpeed) cloneAnimator.SetFloat(HashSpeed, smoothedAnimSpeed);
                return;
            }

            bool moving = targetSpeed01 > 0.1f;
            if (visualPivot != null)
            {
                float bob = moving ? Mathf.Abs(Mathf.Sin(Time.time * 13f)) * 0.14f : Mathf.Sin(Time.time * 3.2f) * 0.04f;
                visualPivot.localPosition = new Vector3(0f, bob, 0f);
                visualPivot.localRotation = Quaternion.Euler(moving ? 10f : 0f, 0f, 0f);
            }
            if (fallbackStaffPivot != null)
            {
                fallbackStaffPivot.localRotation = Quaternion.Slerp(
                    fallbackStaffPivot.localRotation,
                    Quaternion.Euler(moving ? 18f : -8f, -24f, 16f),
                    1f - Mathf.Exp(-12f * dt));
            }
        }

        void BeginOpeningSprintStrike()
        {
            swinging = true;
            swingElapsed = 0f;
            swingHitDone = false;
            swingHeavy = false;
            swingDuration = 0.48f;
            SetTrailsEmitting(true);
            Sfx.StaffSwing(3);

            if (isAnimatedV4 && cloneAnimator != null)
            {
                if (hasSpeed) cloneAnimator.SetFloat(HashSpeed, 0.25f);
                if (hasSprintAtk) cloneAnimator.SetTrigger(HashSprintAttack);
                else if (hasAtkTrig)
                {
                    if (hasCombo) cloneAnimator.SetInteger(HashAttackCombo, 4);
                    cloneAnimator.SetTrigger(HashAttackTrigger);
                }
            }
        }

        void BeginNextSwing()
        {
            swinging = true;
            swingElapsed = 0f;
            swingHitDone = false;
            int stepInCycle = beatIndex % 4;
            swingHeavy = (stepInCycle == 3);
            swingDuration = swingHeavy ? 0.72f : (stepInCycle == 2 ? 0.56f : 0.44f);
            beatIndex++;
            SetTrailsEmitting(true);
            Sfx.StaffSwing(swingHeavy ? 4 : stepInCycle);

            if (isAnimatedV4 && cloneAnimator != null)
            {
                if (hasSpeed) cloneAnimator.SetFloat(HashSpeed, 0f);
                if (swingHeavy && hasChargedSmash)
                {
                    if (hasFocusTier) cloneAnimator.SetInteger(HashFocusTier, 2);
                    cloneAnimator.SetTrigger(HashChargedSmash);
                }
                else if (hasAtkTrig)
                {
                    if (hasCombo) cloneAnimator.SetInteger(HashAttackCombo, stepInCycle + 1);
                    cloneAnimator.SetTrigger(HashAttackTrigger);
                }
            }
        }

        void TickSwing(float dt)
        {
            swingElapsed += dt;
            float p = Mathf.Clamp01(swingElapsed / Mathf.Max(0.05f, swingDuration));

            if (currentTarget != null && currentTarget.IsAlive && p < 0.45f)
            {
                Vector3 toT = currentTarget.transform.position - transform.position;
                toT.y = 0f;
                if (toT.sqrMagnitude > 0.04f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toT.normalized, Vector3.up), 1f - Mathf.Exp(-18f * dt));
            }

            // 攻击垫步贴身（真实动捕挥棍配轻量跟步）
            if (p < 0.36f && currentTarget != null)
            {
                float dToT = Vector3.Distance(transform.position, currentTarget.transform.position);
                if (dToT > 1.75f)
                {
                    Vector3 stepPos = transform.position + transform.forward * ((swingHeavy ? 5.2f : 4.2f) * dt);
                    Vector3 snapped = WukongHairCloneSystem.SnapToGround(stepPos, groundY);
                    groundY = Mathf.Lerp(groundY, snapped.y, 1f - Mathf.Exp(-16f * dt));
                    transform.position = new Vector3(stepPos.x, groundY, stepPos.z);
                }
            }

            // 仅在无 91 骨 V4 Animator 回退态时使用程序化挥臂
            if (!isAnimatedV4)
                AnimateFallbackSwing(p);

            float hitPhase = swingHeavy ? 0.56f : 0.42f;
            if (!swingHitDone && p >= hitPhase)
            {
                swingHitDone = true;
                ExecuteSwingHit();
            }

            if (p >= 1f)
            {
                swinging = false;
                SetTrailsEmitting(false);
                attackCooldown = swingHeavy ? 0.42f : 0.18f;
            }
        }

        void AnimateFallbackSwing(float p)
        {
            if (visualPivot != null)
            {
                if (swingHeavy)
                {
                    float hop = Mathf.Sin(p * Mathf.PI) * 1.05f;
                    float pitch = p < 0.45f ? Mathf.Lerp(0f, -18f, p / 0.45f) : Mathf.Lerp(-18f, 28f, (p - 0.45f) / 0.55f);
                    visualPivot.localPosition = new Vector3(0f, hop, Mathf.Sin(p * Mathf.PI) * 0.42f);
                    visualPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
                else
                {
                    float side = (beatIndex % 2 == 0) ? 1f : -1f;
                    float yaw = Mathf.Lerp(-36f * side, 44f * side, p);
                    visualPivot.localPosition = new Vector3(0f, 0.08f * Mathf.Sin(p * Mathf.PI), Mathf.Sin(p * Mathf.PI) * 0.28f);
                    visualPivot.localRotation = Quaternion.Euler(10f, yaw, 0f);
                }
            }
            if (fallbackStaffPivot != null)
            {
                if (swingHeavy)
                {
                    float staffPitch = p < 0.42f
                        ? Mathf.Lerp(-20f, -112f, p / 0.42f)
                        : Mathf.Lerp(-112f, 52f, Mathf.Clamp01((p - 0.42f) / 0.34f));
                    fallbackStaffPivot.localRotation = Quaternion.Euler(staffPitch, 0f, 0f);
                }
                else
                {
                    float side = (beatIndex % 2 == 0) ? 1f : -1f;
                    float staffYaw = Mathf.Lerp(-78f * side, 82f * side, Mathf.SmoothStep(0f, 1f, p));
                    fallbackStaffPivot.localRotation = Quaternion.Euler(12f, staffYaw, 86f * side);
                }
            }
        }

        void ExecuteSwingHit()
        {
            Vector3 hitCenter = transform.position + Vector3.up * 1.0f + transform.forward * 1.25f;
            float radius = swingHeavy ? 3.0f : 2.25f;
            float dmg = baseAttack * (swingHeavy ? 0.82f : 0.44f);

            int cnt = Physics.OverlapSphereNonAlloc(hitCenter, radius, enemyScanBuf, ~0, QueryTriggerInteraction.Ignore);
            bool hitAny = false;
            for (int i = 0; i < cnt; i++)
            {
                var col = enemyScanBuf[i];
                if (col == null) continue;
                var d = col.GetComponentInParent<Damageable>();
                if (d == null || !d.IsAlive || d.gameObject == ownerPlayer) continue;

                var myth = d.GetComponent<MythEnemyBase>();
                bool hostile = myth != null
                    || d.GetComponent<TravelEnemyAI>() != null
                    || d.GetComponent<EnemyAI>() != null
                    || d.GetComponent<UnderworldBat>() != null;
                if (!hostile) continue;

                Vector3 pt = d.transform.position + Vector3.up * 1.15f;
                d.TakeDamage(new DamageInfo(dmg, pt, transform.forward * (swingHeavy ? 9.0f : 4.4f), ownerPlayer, swingHeavy));
                if (myth != null)
                    myth.AddPostureDamage(swingHeavy ? 16f : 5.5f, "金猴分身夹击");

                Vfx.HitSpark(pt, new Color(1.0f, 0.82f, 0.28f, 1f), swingHeavy ? 10 : 5, swingHeavy ? 5.0f : 3.4f);
                hitAny = true;
                break;
            }

            if (swingHeavy)
                Vfx.HeavySmash(transform.position + transform.forward * 1.45f, Vector3.up, 1.55f);

            if (hitAny)
            {
                Sfx.StaffContact(swingHeavy);
                StaffFocusStanceSystem.Instance?.AddFocus(swingHeavy ? 10f : 5.5f, silent: true);
            }
        }

        Damageable FindBestTarget()
        {
            var lockDir = CombatLockOnDirector.Instance;
            if (lockDir != null && lockDir.CurrentTarget != null)
            {
                var ld = lockDir.CurrentTarget.GetComponentInParent<Damageable>();
                if (ld != null && ld.IsAlive && Vector3.Distance(transform.position, ld.transform.position) <= 20f)
                    return ld;
            }

            Damageable best = null;
            float bestDist = 18.5f;
            var myths = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < myths.Count; i++)
            {
                var m = myths[i];
                if (m == null || m.IsDead || m.Health == null || !m.Health.IsAlive) continue;
                float d = Vector3.Distance(transform.position, m.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = m.Health;
                }
            }
            if (best != null) return best;

            int cnt = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 1.0f, 18.5f, enemyScanBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cnt; i++)
            {
                var col = enemyScanBuf[i];
                if (col == null) continue;
                var d = col.GetComponentInParent<Damageable>();
                if (d == null || !d.IsAlive || d.gameObject == ownerPlayer) continue;
                bool hostile = d.GetComponent<TravelEnemyAI>() != null
                    || d.GetComponent<EnemyAI>() != null
                    || d.GetComponent<UnderworldBat>() != null;
                if (!hostile) continue;
                float dist = Vector3.Distance(transform.position, d.transform.position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = d;
                }
            }
            return best;
        }
    }
}
