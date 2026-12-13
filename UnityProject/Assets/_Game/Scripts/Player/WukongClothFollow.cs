using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 全身 11 根二级动态物理骨骼控制器：
    ///   - 红围巾（Scarf.01 / Scarf.02）：起跳下扯疾颤、腾空/下落大幅扬起飘飞（最高 +58°/+34°）、落地垂落回弹、疾跑拖尾与微风
    ///   - 前腰蓝带（Sash.01 / Sash.02）：双段延迟跟随 + 腾空扬摆 + 微风
    ///   - 双流苏（Tassel.R / Tassel.L）：左右独立相位轻盈钟摆回弹 + 跳落扬动
    ///   - 豹纹裙摆（Skirt.正X / Skirt.负X）：随奔跑/起落克制柔和外张（零穿模、零掀翻）
    ///   - 齐天大圣长尾（Tail.01 / Tail.02 / Tail.03）：尾根稳固 + 中尾/尾尖行波 S 型律动 + 冲刺急停过冲 + 跳落浮曳
    /// </summary>
    sealed class WukongClothFollow
    {
        readonly Transform root, pelvis;
        readonly Transform scarf, scarfTip, sash, sashTip;
        readonly Transform tasselR, tasselL;
        readonly Transform skirtL, skirtR;
        readonly Transform tail1, tail2, tail3;
        readonly Transform leftUpperArm, leftForearm, leftHand;

        readonly Quaternion scarfRest, scarfTipRest, sashRest, sashTipRest, sashParentRest;
        readonly Quaternion tasselRRest, tasselLRest;
        readonly Quaternion skirtLRest, skirtRRest;
        readonly Quaternion tail1Rest, tail2Rest, tail3Rest;
        readonly Vector3 scarfEndLocal, sashEndLocal;

        Vector3 previousPosition, filteredVelocity;
        float previousYaw, filteredYawVel;
        Vector2 sway, delayedSway, springVel;
        Vector2 tailSway, tailVel, tailDelay1, tailDelay2;
        float airLift, airLiftVel, delayedAirLift;
        float armDodgeSmooth;
        float lastSampleTime;
        bool hasSample;

        internal WukongClothFollow(
            Transform root, Transform pelvis,
            Transform scarf, Transform scarfTip,
            Transform sash, Transform sashTip,
            Transform tasselR = null, Transform tasselL = null,
            Transform skirtL = null, Transform skirtR = null,
            Transform tail1 = null, Transform tail2 = null, Transform tail3 = null)
        {
            this.root = root;
            this.pelvis = pelvis;
            this.scarf = scarf;
            this.scarfTip = scarfTip;
            this.sash = sash;
            this.sashTip = sashTip;
            this.tasselR = tasselR;
            this.tasselL = tasselL;
            this.skirtL = skirtL;
            this.skirtR = skirtR;
            this.tail1 = tail1;
            this.tail2 = tail2;
            this.tail3 = tail3;

            scarfRest = scarf.localRotation;
            scarfTipRest = scarfTip.localRotation;
            sashRest = sash.localRotation;
            sashTipRest = sashTip.localRotation;
            sashParentRest = Quaternion.Inverse(pelvis.rotation) * sash.parent.rotation;
            scarfEndLocal = TipOffset(scarf, scarfTip);
            sashEndLocal = TipOffset(sash, sashTip);

            if (tasselR) tasselRRest = tasselR.localRotation;
            if (tasselL) tasselLRest = tasselL.localRotation;
            if (skirtL) skirtLRest = skirtL.localRotation;
            if (skirtR) skirtRRest = skirtR.localRotation;
            if (tail1) tail1Rest = tail1.localRotation;
            if (tail2) tail2Rest = tail2.localRotation;
            if (tail3) tail3Rest = tail3.localRotation;

            // 自动缓存左臂骨骼，用于奔跑摆臂时红围巾实时防穿模避让
            if (root)
            {
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name == "UpperArm.正X") leftUpperArm = tr;
                    else if (tr.name == "Forearm.正X") leftForearm = tr;
                    else if (tr.name == "正X·掌") leftHand = tr;
                }
            }
        }

        static Vector3 TipOffset(Transform joint, Transform tip)
        {
            return tip.InverseTransformVector((tip.position - joint.position) * .80f);
        }

        internal void Step(float dt, Vector3 right, Vector3 forward, Transform staff,
            Vector3 staffCenterLocal, Vector3 staffAxisLocal, float staffLength)
        {
            if (dt <= 0f) return;
            float t = Time.time;
            Vector3 position = root.position;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            bool continuous = hasSample && t - lastSampleTime <= .18f;
            Vector3 delta = continuous ? position - previousPosition : Vector3.zero;
            float yawDelta = continuous ? Mathf.DeltaAngle(previousYaw, yaw) : 0f;
            previousPosition = position;
            previousYaw = yaw;
            lastSampleTime = t;
            hasSample = true;

            if (!continuous || delta.sqrMagnitude > 4f)
            {
                filteredVelocity = Vector3.zero;
                filteredYawVel = 0f;
                sway = delayedSway = springVel = Vector2.zero;
                tailSway = tailVel = tailDelay1 = tailDelay2 = Vector2.zero;
                airLift = airLiftVel = delayedAirLift = 0f;
                delta = Vector3.zero;
                yawDelta = 0f;
            }

            Vector3 fullVel = delta / dt;
            Vector3 planarVel = Vector3.ProjectOnPlane(fullVel, Vector3.up);
            filteredVelocity = Vector3.Lerp(filteredVelocity, planarVel, 1f - Mathf.Exp(-16f * dt));
            filteredYawVel = Mathf.Lerp(filteredYawVel, yawDelta / dt, 1f - Mathf.Exp(-12f * dt));

            // 垂直跳/落二阶弹性空气阻力：
            //   起跳上升（fullVel.y > 0）：气流自上而下，红围巾轻向下拽并伴随高速猎猎抖动；
            //   腾空最高点 & 下落（fullVel.y < 0）：气流自下而上，红围巾大幅向后上方扬起飘飞（最高 +56°！）
            float vy = fullVel.y;
            float airTarget = vy < 0f
                ? Mathf.Clamp(-vy * 6.2f, 0f, 56f)     // 下落迎风高扬！
                : Mathf.Clamp(-vy * 2.0f, -14f, 0f);   // 上升顺风下拽！
            const float airK = 65f;
            const float airDamp = 9.5f;
            float airAcc = (airTarget - airLift) * airK - airLiftVel * airDamp;
            airLiftVel += airAcc * dt;
            airLift = Mathf.Clamp(airLift + airLiftVel * dt, -18f, 62f);
            delayedAirLift = Mathf.Lerp(delayedAirLift, airLift, 1f - Mathf.Exp(-8.5f * dt));
            bool airborne = Mathf.Abs(vy) > 0.65f || Mathf.Abs(airLift) > 6f;

            // 九重天高空微风 + 腾空疾风抖动
            float speed = filteredVelocity.magnitude;
            float airSpeed = Mathf.Abs(vy);
            float breezeAmp = Mathf.Lerp(3.2f, 6.2f, Mathf.Clamp01((speed + airSpeed) / 7f));
            float breezeFwd = (Mathf.Sin(t * 2.9f) * 0.65f + Mathf.Sin(t * 6.4f + 0.9f) * 0.35f) * breezeAmp;
            float breezeSide = (Mathf.Sin(t * 2.3f + 1.4f) * 0.68f + Mathf.Cos(t * 5.2f) * 0.32f) * (breezeAmp * 0.9f);

            // 目标水平摆角（前进后掠 + 转向离心甩动 + 微风）
            Vector2 target = new Vector2(
                Mathf.Clamp(Vector3.Dot(filteredVelocity, forward) * 4.8f + breezeFwd, -18f, 36f),
                Mathf.Clamp(Vector3.Dot(filteredVelocity, right) * -3.8f - filteredYawVel * 0.09f + breezeSide, -24f, 24f));

            // 二阶弹簧阻尼（急停有生动过冲回摆）
            const float stiffness = 78f;
            const float damping = 11.0f;
            Vector2 accel = (target - sway) * stiffness - springVel * damping;
            springVel += accel * dt;
            sway += springVel * dt;
            sway.x = Mathf.Clamp(sway.x, -26f, 44f);
            sway.y = Mathf.Clamp(sway.y, -28f, 28f);
            delayedSway = Vector2.Lerp(delayedSway, sway, 1f - Mathf.Exp(-9.5f * dt));

            // ----------------------------------------------------------
            // 1. 红围巾 (Scarf.01 / Scarf.02) —— 跳起大幅迎风扬飞 + 奔跑自动后掠内收避让左臂防穿模！
            // ----------------------------------------------------------
            scarf.localRotation = scarfRest;
            scarfTip.localRotation = scarfTipRest;
            float scarfRun01 = Mathf.Clamp01(speed / 4.2f);
            // 动态判定“向脊背中心内收”的正确 roll 符号（免疫正负轴差异）
            Vector3 downDir = -Vector3.up;
            float inwardSign = Vector3.Dot(Quaternion.AngleAxis(15f, forward) * downDir, right) >= 0f ? 1f : -1f;

            // 奔跑时红围巾基础后掠抬升（绝不前甩撞左臂）+ 柔和内收向脊背中心
            float runBackBias = Mathf.Lerp(4f, 26f, scarfRun01);
            float runInwardBias = Mathf.Lerp(2f, 12f, scarfRun01) * inwardSign;

            // 实时左臂防穿模检测：计算左大臂/前臂与红围巾垂尾的距离，靠近时自动向后+向脊背中心柔顺避让
            float wantArmDodge = 0f;
            if (leftUpperArm && leftForearm)
            {
                Vector3 armA = leftUpperArm.position;
                Vector3 armB = leftHand ? leftHand.position : leftForearm.position;
                Vector3 scA = scarf.position;
                Vector3 scB = scarfTip.TransformPoint(scarfEndLocal);
                float armDist = SegmentSegmentDistance(scA, scB, armA, armB);
                float safeClear = 0.18f * root.lossyScale.y;
                if (armDist < safeClear)
                    wantArmDodge = Mathf.Clamp01((safeClear - armDist) / Mathf.Max(0.05f, safeClear));
            }
            armDodgeSmooth = Mathf.Lerp(armDodgeSmooth, wantArmDodge, 1f - Mathf.Exp(-18f * dt));

            float minScarfPitch = Mathf.Lerp(-8f, 18f, scarfRun01) + armDodgeSmooth * 22f;
            float scarfPitch = Mathf.Clamp(Mathf.Max(sway.x + runBackBias + airLift, minScarfPitch), -14f, 70f);
            float scarfRoll = Mathf.Clamp(sway.y + runInwardBias + armDodgeSmooth * 18f * inwardSign, -34f, 34f);
            float scarfTipExtra = Mathf.Clamp((delayedSway.x - sway.x) * 0.72f + (delayedAirLift - airLift) * 0.65f + Mathf.Max(0f, delayedAirLift) * 0.55f + armDodgeSmooth * 12f, -14f, 40f);
            float scarfFlutter = (Mathf.Sin(t * (7.5f + airSpeed * 0.7f)) * 0.65f + Mathf.Cos(t * 13.0f) * 0.35f)
                * (2.4f + speed * 0.65f + airSpeed * 1.15f);

            Quaternion scarfBase = scarf.parent.rotation * scarfRest;
            if (airborne || !staff)
            {
                ApplyScarfDirect(scarfBase, right, forward, scarfPitch, scarfRoll, scarfTipExtra, scarfFlutter);
            }
            else
            {
                Vector3 center = staff.TransformPoint(staffCenterLocal);
                Vector3 axis = staff.TransformDirection(staffAxisLocal).normalized;
                float halfLength = staffLength * .5f;
                float clearance = .12f * root.lossyScale.y;
                float scarfBaseline = StaffDistance(scarf, scarfTip, scarfEndLocal, center, axis, halfLength);
                for (int attempt = 0; attempt <= 3; attempt++)
                {
                    float str = Mathf.Lerp(1.0f, 0.55f, attempt / 3f);
                    float sideDodge = attempt * 4.5f * inwardSign;
                    ApplyScarfDirect(scarfBase, right, forward, Mathf.Max(minScarfPitch, scarfPitch * str), scarfRoll * str + sideDodge, scarfTipExtra * str, scarfFlutter * str);
                    if (StaffDistance(scarf, scarfTip, scarfEndLocal, center, axis, halfLength)
                        >= Mathf.Min(scarfBaseline, clearance) - .005f) break;
                }
            }

            // ----------------------------------------------------------
            // 2. 前腰蓝带 (Sash.01 / Sash.02) —— 同样响应跳跃扬起与下落飘动
            // ----------------------------------------------------------
            sash.localRotation = sashRest;
            sashTip.localRotation = sashTipRest;
            Quaternion stableSash = pelvis.rotation * sashParentRest * sashRest;
            sash.rotation = Quaternion.Slerp(sash.rotation, stableSash, .28f);
            Quaternion sashBase = sash.rotation;
            float sashPitch = Mathf.Clamp(sway.x * 0.85f + airLift * 0.72f, -18f, 52f);
            float sashTipExtra = Mathf.Clamp((delayedSway.x - sway.x) * 0.60f + Mathf.Max(0f, delayedAirLift) * 0.42f, -14f, 30f);
            sash.rotation = Quaternion.AngleAxis(sashPitch, right)
                * Quaternion.AngleAxis(sway.y * 0.75f, forward)
                * sashBase;
            sashTip.localRotation = sashTipRest;
            sashTip.rotation = Quaternion.AngleAxis(sashTipExtra + scarfFlutter * 0.55f, right)
                * Quaternion.AngleAxis((delayedSway.y - sway.y) * 0.55f, forward)
                * sashTip.rotation;

            // ----------------------------------------------------------
            // 3. 腰间双流苏 (Tassel.R / Tassel.L)：轻快钟摆 + 跳落高扬
            // ----------------------------------------------------------
            if (tasselR)
            {
                float flutR = Mathf.Sin(t * 5.2f + 0.4f) * (2.6f + speed * 0.9f + airSpeed * 0.9f);
                tasselR.localRotation = tasselRRest;
                tasselR.rotation = Quaternion.AngleAxis(Mathf.Clamp(delayedSway.x * 0.85f + delayedAirLift * 0.75f + flutR, -22f, 52f), right)
                    * Quaternion.AngleAxis(Mathf.Clamp(delayedSway.y * 0.95f + flutR * 0.7f, -28f, 28f), forward)
                    * tasselR.rotation;
            }
            if (tasselL)
            {
                float flutL = Mathf.Sin(t * 5.6f + 1.9f) * (2.6f + speed * 0.9f + airSpeed * 0.9f);
                tasselL.localRotation = tasselLRest;
                tasselL.rotation = Quaternion.AngleAxis(Mathf.Clamp(delayedSway.x * 0.85f + delayedAirLift * 0.75f + flutL, -22f, 52f), right)
                    * Quaternion.AngleAxis(Mathf.Clamp(delayedSway.y * 0.95f - flutL * 0.7f, -28f, 28f), forward)
                    * tasselL.rotation;
            }

            // ----------------------------------------------------------
            // 4. 左右双层豹纹裙摆 (Skirt.正X / Skirt.负X)：柔和克制外张回弹
            // ----------------------------------------------------------
            float flare = Mathf.Clamp(speed * 0.9f + Mathf.Max(0f, airLift) * 0.16f, 0f, 10f);
            float skirtBounce = Mathf.Sin(t * 6.5f) * Mathf.Clamp01(speed / 5f) * 1.8f;
            if (skirtL)
            {
                skirtL.localRotation = skirtLRest;
                skirtL.rotation = Quaternion.AngleAxis(Mathf.Clamp(sway.x * 0.16f + skirtBounce, -6f, 10f), right)
                    * Quaternion.AngleAxis(Mathf.Clamp(sway.y * 0.15f - flare, -11f, 6f), forward)
                    * skirtL.rotation;
            }
            if (skirtR)
            {
                skirtR.localRotation = skirtRRest;
                skirtR.rotation = Quaternion.AngleAxis(Mathf.Clamp(sway.x * 0.16f - skirtBounce, -6f, 10f), right)
                    * Quaternion.AngleAxis(Mathf.Clamp(sway.y * 0.15f + flare, -6f, 11f), forward)
                    * skirtR.rotation;
            }

            // ----------------------------------------------------------
            // 5. 齐天大圣三段长尾 (Tail.01 / Tail.02 / Tail.03)：
            //    从原模型“低垂耷拉”升级为大圣标志性的【灵动翘尾 S 弧】：
            //    - 待机：尾根轻翘 + 中尾舒展 + 尾尖俏皮上勾，带双频呼吸律动
            //    - 奔跑：流线型向后水平伸展如猎豹平衡尾 + 转向大弧甩尾
            //    - 急停：欠阻尼弹性过冲回摆；跳落：迎风高高卷起
            // ----------------------------------------------------------
            if (tail1)
            {
                Vector2 tailTarget = new Vector2(
                    Mathf.Clamp(Vector3.Dot(filteredVelocity, forward) * 4.8f + airLift * 0.65f, -20f, 36f),
                    Mathf.Clamp(Vector3.Dot(filteredVelocity, right) * -5.4f - filteredYawVel * 0.14f, -34f, 34f));

                const float tailK = 58f;
                const float tailD = 7.4f;
                Vector2 tailAcc = (tailTarget - tailSway) * tailK - tailVel * tailD;
                tailVel += tailAcc * dt;
                tailSway += tailVel * dt;
                tailSway.x = Mathf.Clamp(tailSway.x, -26f, 44f);
                tailSway.y = Mathf.Clamp(tailSway.y, -40f, 40f);

                tailDelay1 = Vector2.Lerp(tailDelay1, tailSway, 1f - Mathf.Exp(-10.5f * dt));
                tailDelay2 = Vector2.Lerp(tailDelay2, tailDelay1, 1f - Mathf.Exp(-8.0f * dt));

                float run01 = Mathf.Clamp01(speed / 5.2f);
                float idleW = 1f - run01;
                float mod = 0.80f + 0.20f * Mathf.Sin(t * 1.15f);

                // 待机：充分受重力自然垂落贴近豹纹裙与裤腿后方，仅带慵懒轻柔的慢幅摆动；
                // 奔跑：随奔跑动能平滑向后扬起舒展并左右平衡甩尾，有真实重量感（彻底告别半空飘浮！）
                float idleWave1 = Mathf.Sin(t * 1.9f) * 10.0f * mod * idleW;
                float idleWave2 = Mathf.Sin(t * 1.9f - 0.80f) * 12.0f * mod * idleW;
                float idleWave3 = Mathf.Sin(t * 1.9f - 1.60f) * 16.0f * mod * idleW;

                float runWag1 = Mathf.Sin(t * 6.8f) * 18.0f * run01;
                float runWag2 = Mathf.Sin(t * 6.8f - 0.85f) * 16.0f * run01;
                float runWag3 = Mathf.Sin(t * 6.8f - 1.70f) * 20.0f * run01;

                float w1 = idleWave1 + runWag1;
                float w2 = idleWave2 + runWag2;
                float w3 = idleWave3 + runWag3;

                float strideBounce = Mathf.Sin(t * 13.6f) * run01 * 5.0f;
                float bob1 = Mathf.Sin(t * 1.65f + 0.35f) * 2.5f * idleW + strideBounce * 0.65f;
                float bob2 = Mathf.Sin(t * 1.65f - 0.45f) * 3.0f * idleW + strideBounce * 0.65f;
                float bob3 = Mathf.Sin(t * 1.65f - 1.25f) * 4.5f * idleW + strideBounce * 0.80f;

                // 一体化居中美猴王长尾（原模型即完美居中垂顺 S 弧，零静态拧转！）：
                // - 待机 (run01=0)：严格保持自然重力垂顺原生曲线 (baseLift=0°)，仅柔和左右慢幅行波摆尾
                // - 奔跑 (run01=1)：随冲刺动能自然向后轻盈舒展 (+18°/+10°/+8°) + 随步伐左右平衡甩尾
                // - 转向/急停/跳落：顺滑离心甩尾与迎风扬起
                float baseLift1 = Mathf.Lerp(0f, 18f, run01) + Mathf.Clamp(tailSway.x * 0.34f, -6f, 22f) + bob1;
                float baseLift2 = Mathf.Lerp(0f, 10f, run01) + Mathf.Clamp(tailDelay1.x * 0.18f, -6f, 14f) + bob2;
                float baseLift3 = Mathf.Lerp(0f, 8f, run01) + Mathf.Clamp(tailDelay2.x * 0.22f, -8f, 18f) + bob3;

                Vector3 up = Vector3.up;
                Vector3 backDir = -forward;

                // 以角色正后方 (-forward) 的垂直对称面作为统一抬升轴（零扭转、零拧麻花！）
                Vector3 liftAx = Vector3.Cross(backDir, up).normalized;
                if (Vector3.Dot(Quaternion.AngleAxis(15f, liftAx) * backDir, up) < 0f) liftAx = -liftAx;

                // 1) Tail.01（原生居中，直接纯平滑行波摆动 + 奔跑后扬）
                tail1.localRotation = tail1Rest;
                float yaw1 = Mathf.Clamp(tailSway.y * 0.72f + w1, -28f, 28f);
                tail1.rotation = Quaternion.AngleAxis(yaw1, up)
                    * Quaternion.AngleAxis(Mathf.Clamp(baseLift1, -10f, 34f), liftAx)
                    * tail1.rotation;

                // 2) Tail.02（中尾柔顺延续行波弧度）
                if (tail2)
                {
                    tail2.localRotation = tail2Rest;
                    float yaw2 = Mathf.Clamp(tailDelay1.y * 0.55f + w2, -24f, 24f);
                    tail2.rotation = Quaternion.AngleAxis(yaw2, up)
                        * Quaternion.AngleAxis(Mathf.Clamp(baseLift2, -10f, 22f), liftAx)
                        * tail2.rotation;
                }

                // 3) Tail.03（尾尖灵动轻甩 + 鞭梢回弹）
                if (tail3)
                {
                    Vector2 tipWhip = (tailDelay2 - tailSway) * 0.50f;
                    tail3.localRotation = tail3Rest;
                    float yaw3 = Mathf.Clamp(tailDelay2.y * 0.55f + tipWhip.y + w3, -28f, 28f);
                    tail3.rotation = Quaternion.AngleAxis(yaw3, up)
                        * Quaternion.AngleAxis(Mathf.Clamp(baseLift3 + tipWhip.x * 0.25f, -12f, 26f), liftAx)
                        * tail3.rotation;
                }
            }
        }

        void ApplyScarfDirect(Quaternion scarfBase, Vector3 right, Vector3 forward,
            float pitchDeg, float rollDeg, float tipExtraPitch, float flutter)
        {
            scarf.rotation = Quaternion.AngleAxis(pitchDeg, right)
                * Quaternion.AngleAxis(rollDeg, forward)
                * scarfBase;
            scarfTip.localRotation = scarfTipRest;
            scarfTip.rotation = Quaternion.AngleAxis(Mathf.Clamp(tipExtraPitch + flutter, -24f, 44f), right)
                * Quaternion.AngleAxis(Mathf.Clamp((delayedSway.y - sway.y) * 0.65f + flutter * 0.45f, -20f, 20f), forward)
                * scarfTip.rotation;
        }

        static float StaffDistance(Transform joint, Transform tip, Vector3 endLocal, Vector3 center,
            Vector3 axis, float halfLength)
        {
            Vector3 end = tip.TransformPoint(endLocal);
            return Mathf.Min(DistanceToStaff(tip.position, center, axis, halfLength),
                Mathf.Min(DistanceToStaff(Vector3.Lerp(joint.position, tip.position, .65f), center, axis, halfLength),
                    DistanceToStaff(end, center, axis, halfLength)));
        }

        static float SegmentSegmentDistance(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            float best = float.MaxValue;
            Vector3 bAxis = b1 - b0;
            float bLen = bAxis.magnitude;
            Vector3 bDir = bLen > 1e-5f ? bAxis / bLen : Vector3.up;
            Vector3 bMid = (b0 + b1) * 0.5f;
            float bHalf = bLen * 0.5f;
            for (int i = 0; i <= 4; i++)
            {
                Vector3 p = Vector3.Lerp(a0, a1, i * 0.25f);
                float d = DistanceToStaff(p, bMid, bDir, bHalf);
                if (d < best) best = d;
            }
            return best;
        }

        static float DistanceToStaff(Vector3 point, Vector3 center, Vector3 axis, float halfLength)
        {
            Vector3 relative = point - center;
            return (relative - axis * Mathf.Clamp(Vector3.Dot(relative, axis), -halfLength, halfLength)).magnitude;
        }
    }
}
