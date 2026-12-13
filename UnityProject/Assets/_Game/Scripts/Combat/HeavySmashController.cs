using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>重击复合特效控制器：驱动地面裂纹、笔触金环、核心闪光与石块抛射物。</summary>
    public class HeavySmashController : MonoBehaviour
    {
        public float totalLife = 0.75f;
        public Vector3 groundNormal = Vector3.up;

        public Transform crackTr;
        public Material crackMat;
        public float crackTargetScale = 2.8f;
        public Color crackBaseColor = Color.white;

        public Transform ringTr;
        public Material ringMat;
        public float ringEndScale = 4.2f;
        public Color ringBaseColor = Color.white;

        public Transform flashTr;
        public Material flashMat;
        public Color flashBaseColor = Color.white;

        class DebrisPiece
        {
            public Transform tr;
            public Vector3 vel;
            public Vector3 spin;
            public Vector3 baseScale;
            public float life;
        }

        readonly List<DebrisPiece> debris = new List<DebrisPiece>();
        readonly List<Material> ownedMaterials = new List<Material>();
        float elapsed;

        public void TrackMaterial(Material m)
        {
            if (m != null) ownedMaterials.Add(m);
        }

        public void AddDebris(Transform tr, Vector3 vel, Vector3 spin, Vector3 baseScale, float life)
        {
            debris.Add(new DebrisPiece
            {
                tr = tr,
                vel = vel,
                spin = spin,
                baseScale = baseScale,
                life = life
            });
        }

        void Update()
        {
            Step(Time.deltaTime);
            if (elapsed >= totalLife) Destroy(gameObject);
        }

        public void Step(float dt)
        {
            elapsed += dt;

            // 1. 地面裂纹：0.045s 迅速张开，维持至 0.24s，0.62s 淡出
            if (crackTr != null && crackMat != null)
            {
                float snapK = Mathf.Clamp01(elapsed / 0.045f);
                float snapEase = 1f - (1f - snapK) * (1f - snapK);
                float crackScale = crackTargetScale * Mathf.Lerp(0.55f, 1f, snapEase);
                crackTr.localScale = new Vector3(crackScale, crackScale, 1f);

                float fade = elapsed <= 0.24f ? 1f : 1f - Mathf.Clamp01((elapsed - 0.24f) / 0.38f);
                Color c = crackBaseColor;
                c.a = crackBaseColor.a * fade * fade;
                Vfx.ApplyColor(crackMat, c);
            }

            // 2. 笔触金环：0.26s 缓出扩散并平滑淡出
            if (ringTr != null && ringMat != null)
            {
                float rk = Mathf.Clamp01(elapsed / 0.26f);
                float easeOut = 1f - (1f - rk) * (1f - rk) * (1f - rk);
                float rs = Mathf.Lerp(0.35f, ringEndScale, easeOut);
                ringTr.localScale = new Vector3(rs, rs, 1f);

                Color rc = ringBaseColor;
                rc.a = ringBaseColor.a * (1f - rk) * (1f - rk);
                Vfx.ApplyColor(ringMat, rc);
                ringTr.gameObject.SetActive(rk < 1f);
            }

            // 3. 瞬时核心闪光：0.12s 收缩淡出并面向相机
            if (flashTr != null && flashMat != null)
            {
                float fk = Mathf.Clamp01(elapsed / 0.12f);
                float fs = Mathf.Lerp(0.95f, 0.25f, fk);
                flashTr.localScale = new Vector3(fs, fs, 1f);
                Camera cam = Camera.main;
                if (cam != null) flashTr.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);

                Color fc = flashBaseColor;
                fc.a = flashBaseColor.a * (1f - fk);
                Vfx.ApplyColor(flashMat, fc);
                flashTr.gameObject.SetActive(fk < 1f);
            }

            // 4. 石块碎屑物理抛射与缩放消隐
            if (dt > 0f)
            {
                for (int i = debris.Count - 1; i >= 0; i--)
                {
                    var d = debris[i];
                    if (d.tr == null) { debris.RemoveAt(i); continue; }
                    d.tr.position += d.vel * dt;
                    d.vel += Vector3.down * (18f * dt);
                    d.tr.Rotate(d.spin * dt, Space.Self);

                    float rem = d.life - elapsed;
                    if (rem <= 0f)
                    {
                        d.tr.gameObject.SetActive(false);
                    }
                    else if (rem < 0.15f)
                    {
                        d.tr.localScale = d.baseScale * Mathf.Clamp01(rem / 0.15f);
                    }
                }
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
        }
    }
}
