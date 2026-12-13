using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 7 套核心交互器物轻量活态演出（浑天仪缓转、玉简悬浮旋光、云台/导雷桩/炼丹炉灵息脉动）。
    /// 独立 .cs 文件确保 Windows 打包 Standalone Build 中 100% 注册 MonoScript！
    /// </summary>
    public sealed class NineHeavenV4PropFx : MonoBehaviour
    {
        string propId;
        Vector3 baseLocalPos;
        List<Material> pulseMats;
        Color basePulseColor;
        float phase;

        public void Init(string pid)
        {
            propId = pid;
            baseLocalPos = transform.localPosition;
            phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            Color glow = Color.black;
            if (pid == "P01_XingguanYuntai") glow = new Color(0.10f, 0.24f, 0.28f);
            else if (pid == "P03_ArmillaryInstrument") glow = new Color(0.18f, 0.14f, 0.05f);
            else if (pid == "P04_LightningPillar") glow = new Color(0.10f, 0.18f, 0.34f);
            else if (pid == "P05_AlchemyFurnace") glow = new Color(0.28f, 0.11f, 0.03f);
            else if (pid == "P06_SkyBookSlip") glow = new Color(0.08f, 0.28f, 0.22f);

            if (glow.maxColorComponent > 0.01f)
            {
                basePulseColor = glow;
                pulseMats = new List<Material>();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var ms = r.materials;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        if (ms[i] != null && ms[i].HasProperty("_EmissionColor"))
                        {
                            ms[i].EnableKeyword("_EMISSION");
                            pulseMats.Add(ms[i]);
                        }
                    }
                }
            }
        }

        void Update()
        {
            float t = Time.time + phase;
            if (propId == "P03_ArmillaryInstrument")
            {
                transform.Rotate(Vector3.up, 7.5f * Time.deltaTime, Space.Self);
            }
            else if (propId == "P06_SkyBookSlip")
            {
                transform.localPosition = baseLocalPos + Vector3.up * (0.14f + Mathf.Sin(t * 2.4f) * 0.06f);
                transform.Rotate(Vector3.up, 34f * Time.deltaTime, Space.Self);
            }

            if (pulseMats != null)
            {
                float k = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 2.1f));
                Color c = basePulseColor * k;
                for (int i = 0; i < pulseMats.Count; i++)
                    if (pulseMats[i] != null) pulseMats[i].SetColor("_EmissionColor", c);
            }
        }
    }
}
