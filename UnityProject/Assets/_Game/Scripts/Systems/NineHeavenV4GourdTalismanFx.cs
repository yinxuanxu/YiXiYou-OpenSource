using System;
using UnityEngine;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 3A 博物馆级 3D 法宝【宣花聚灵葫芦】实时开塞聚灵特效组件（独立文件以支持 Unity Prefab 完整序列化）：
    /// 挂在 Resources/NineHeavenV4/Props/Talisman_XuanhuaGourd.prefab 上，
    /// 被 TalismanController [Y] 一键祭出时自动浮空缓转、青玉净瓶塞腾空开启、九霄雷丝绦流苏飘摆并涌出碧金灵气！
    /// </summary>
    public sealed class NineHeavenV4GourdTalismanFx : MonoBehaviour
    {
        Transform stopper;
        Transform tassel;
        Vector3 stopperRestLocalPos;
        Quaternion stopperRestLocalRot;
        Quaternion tasselRestLocalRot;
        Vector3 spawnPos;
        Light spiritLight;
        ParticleSystem spiritMist;
        float bornAt;
        bool initialized;

        void OnEnable()
        {
            EnsureInit();
            bornAt = Time.time;
            spawnPos = transform.position;
        }

        void EnsureInit()
        {
            if (initialized) return;
            initialized = true;
            stopper = FindDeep(transform, "Stopper_Jade");
            tassel = FindDeep(transform, "Tassel_Silk");
            if (stopper != null)
            {
                stopperRestLocalPos = stopper.localPosition;
                stopperRestLocalRot = stopper.localRotation;
            }
            if (tassel != null)
                tasselRestLocalRot = tassel.localRotation;

            if (Application.isPlaying)
            {
                var lightGo = new GameObject("GourdSpiritLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.42f, 0f);
                spiritLight = lightGo.AddComponent<Light>();
                spiritLight.type = LightType.Point;
                spiritLight.color = new Color(0.54f, 0.92f, 0.72f);
                spiritLight.range = 4.6f;
                spiritLight.intensity = 2.4f;

                var psGo = new GameObject("GourdSpiritMist");
                psGo.transform.SetParent(transform, false);
                psGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                spiritMist = psGo.AddComponent<ParticleSystem>();
                spiritMist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = spiritMist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.96f, 0.74f, 0.85f), new Color(1.0f, 0.84f, 0.38f, 0.75f));
                main.maxParticles = 72;
                var em = spiritMist.emission;
                em.rateOverTime = 28f;
                var sh = spiritMist.shape;
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 24f;
                sh.radius = 0.045f;
                var col = spiritMist.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.55f, 1.0f, 0.80f), 0f), new GradientColorKey(new Color(1.0f, 0.85f, 0.38f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;
                var psr = psGo.GetComponent<ParticleSystemRenderer>();
                var pMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
                pMat.color = new Color(0.65f, 1.0f, 0.82f, 0.9f);
                psr.sharedMaterial = pMat;
            }
        }

        /// <summary>供 Unity 编辑器四视图拍照设置开塞微浮状态（0=合盖，1=开塞聚灵）。</summary>
        public void SetPreviewOpenState(float open01)
        {
            EnsureInit();
            float k = Mathf.Clamp01(open01);
            if (stopper != null)
            {
                // 按 stopper 局部距原点方向（沿葫口轴线向外弹出 22% 长度，自动适配任意 FBX 缩放！）
                float axisLen = stopperRestLocalPos.magnitude;
                Vector3 popDir = axisLen > 1e-5f ? (stopperRestLocalPos / axisLen) : Vector3.forward;
                float popDist = axisLen > 1e-5f ? (axisLen * 0.24f) : 0.085f;
                stopper.localPosition = stopperRestLocalPos + popDir * (popDist * k);
                stopper.localRotation = stopperRestLocalRot * Quaternion.Euler(12f * k, -10f * k, 22f * k);
            }
            if (tassel != null)
                tassel.localRotation = tasselRestLocalRot * Quaternion.Euler(0f, 14f * k, 0f);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            EnsureInit();
            float age = Time.time - bornAt;

            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.55f));
            float closeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - 5.2f) / 0.85f));
            float openK = rise * closeOut;

            float bob = Mathf.Sin(age * 3.2f) * 0.06f * openK;
            transform.position = spawnPos + new Vector3(0f, 0.45f * rise + bob, 0f);
            transform.rotation = Quaternion.Euler(0f, age * 68f, -20f * openK);

            if (stopper != null)
            {
                float axisLen = stopperRestLocalPos.magnitude;
                Vector3 popDir = axisLen > 1e-5f ? (stopperRestLocalPos / axisLen) : Vector3.forward;
                float popDist = axisLen > 1e-5f ? (axisLen * 0.24f) : 0.085f;
                stopper.localPosition = stopperRestLocalPos + popDir * (popDist * openK * (1f + 0.14f * Mathf.Sin(age * 5.2f)));
                stopper.localRotation = stopperRestLocalRot * Quaternion.Euler(12f * openK, -10f * openK, age * 110f * openK);
            }
            if (tassel != null)
            {
                tassel.localRotation = tasselRestLocalRot * Quaternion.Euler(
                    Mathf.Sin(age * 6.5f) * 14f * openK,
                    16f * openK + Mathf.Cos(age * 5.1f) * 10f * openK,
                    0f);
            }
            if (spiritLight != null)
                spiritLight.intensity = (2.2f + Mathf.Sin(age * 8f) * 0.5f) * openK;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
