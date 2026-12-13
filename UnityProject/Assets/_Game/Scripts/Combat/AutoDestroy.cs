using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>特效自动销毁 + 缩放/淡出动画。</summary>
    public class AutoDestroy : MonoBehaviour
    {
        public float life = 0.4f;
        public float scaleFrom = 1f;
        public float scaleTo = 1f;
        public float spinSpeed = 0f;

        class Piece { public Transform tr; public Vector3 vel; public float life; }
        readonly List<Piece> pieces = new List<Piece>();
        Vector3 startScale;
        float t;

        void Start()
        {
            startScale = transform.localScale * scaleFrom;
            transform.localScale = startScale;
        }

        public void Add(Transform tr, Vector3 velocity, float lifeTime)
        {
            pieces.Add(new Piece { tr = tr, vel = velocity, life = lifeTime });
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, life));

            if (pieces.Count == 0)
            {
                float s = Mathf.Lerp(scaleFrom, scaleTo, k);
                transform.localScale = new Vector3(startScale.x / Mathf.Max(0.01f, scaleFrom) * s,
                                                   startScale.y / Mathf.Max(0.01f, scaleFrom) * s,
                                                   startScale.z / Mathf.Max(0.01f, scaleFrom) * s);
                if (spinSpeed != 0f) transform.Rotate(Vector3.forward, spinSpeed * Time.deltaTime, Space.Self);
            }

            // 淡出
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var m = r.material;
                Color c = m.color;
                c.a = 1f - k;
                Vfx.ApplyColor(m, c);
            }

            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                if (p.tr == null) { pieces.RemoveAt(i); continue; }
                p.tr.position += p.vel * Time.deltaTime;
                p.vel *= 0.92f;
                p.life -= Time.deltaTime;
                if (p.life <= 0f) { Destroy(p.tr.gameObject); pieces.RemoveAt(i); }
            }

            if (t >= life) Destroy(gameObject);
        }
    }
}
