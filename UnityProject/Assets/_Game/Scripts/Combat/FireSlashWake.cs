using UnityEngine;

namespace Zaomeng
{
    [RequireComponent(typeof(LineRenderer))]
    sealed class FireSlashWake : MonoBehaviour
    {
        const float Hold = .19f;
        const float Fade = .34f;

        LineRenderer ribbon;
        readonly LineRenderer[] echoes = new LineRenderer[2];
        MaterialPropertyBlock tint;
        Vector3 previous;
        Vector3 side;
        float fadeStart;

        internal void Begin(Material material, Vector3 start, Vector3 slashSide)
        {
            if (!ribbon)
            {
                ribbon = GetComponent<LineRenderer>();
                ribbon.sharedMaterial = material;
                ribbon.useWorldSpace = true;
                ribbon.widthMultiplier = .86f;
                ribbon.widthCurve = new AnimationCurve(new Keyframe(0f, .08f),
                    new Keyframe(.28f, .61f), new Keyframe(.77f, .86f),
                    new Keyframe(1f, .32f));
                ribbon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ribbon.receiveShadows = false;
                tint = new MaterialPropertyBlock();
                for (int i = 0; i < echoes.Length; i++)
                {
                    var echo = new GameObject("Fire slash edge");
                    echo.transform.SetParent(transform, false);
                    var line = echo.AddComponent<LineRenderer>();
                    line.sharedMaterial = material;
                    line.useWorldSpace = true;
                    line.widthCurve = ribbon.widthCurve;
                    line.widthMultiplier = i == 0 ? .38f : .24f;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    echoes[i] = line;
                }
            }

            gameObject.SetActive(true);
            ribbon.enabled = true;
            side = slashSide;
            ribbon.positionCount = 1;
            ribbon.SetPosition(0, start);
            for (int i = 0; i < echoes.Length; i++)
            {
                echoes[i].enabled = true;
                echoes[i].positionCount = 1;
                echoes[i].SetPosition(0, start + EdgeOffset(i, 0));
            }
            previous = start;
            fadeStart = float.PositiveInfinity;
            SetOpacity(1f);
        }

        internal void Trace(Vector3 point)
        {
            if ((point - previous).sqrMagnitude < .000625f) return;
            ribbon.positionCount++;
            ribbon.SetPosition(ribbon.positionCount - 1, point);
            int index = ribbon.positionCount - 1;
            for (int i = 0; i < echoes.Length; i++)
            {
                echoes[i].positionCount = ribbon.positionCount;
                echoes[i].SetPosition(index, point + EdgeOffset(i, index));
            }
            previous = point;
        }

        Vector3 EdgeOffset(int edge, int point)
        {
            float spread = Mathf.Min(1f, point * .26f);
            return edge == 0
                ? (Vector3.up * .28f + side * .20f) * spread
                : (-Vector3.up * .25f - side * .15f) * spread;
        }

        internal void Finish()
        {
            fadeStart = Time.time + Hold;
        }

        void Update()
        {
            if (Time.time <= fadeStart) return;
            float progress = (Time.time - fadeStart) / Fade;
            if (progress >= 1f) gameObject.SetActive(false);
            else SetOpacity(1f - progress);
        }

        void SetOpacity(float opacity)
        {
            // 写实 3A 乌金水墨飞白气浪（彻底告别廉价亮橙纸片棍风）：深墨主带 + 极细暗金刃锋 + 烟灰外缕
            tint.SetColor("_Color", new Color(0.11f, 0.10f, 0.09f, opacity * 0.84f));
            ribbon.SetPropertyBlock(tint);
            tint.SetColor("_Color", new Color(0.88f, 0.66f, 0.26f, opacity * 0.72f));
            echoes[0].SetPropertyBlock(tint);
            tint.SetColor("_Color", new Color(0.24f, 0.22f, 0.20f, opacity * 0.46f));
            echoes[1].SetPropertyBlock(tint);
        }
    }
}
