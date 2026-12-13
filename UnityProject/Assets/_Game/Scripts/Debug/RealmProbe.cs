using UnityEngine;

namespace Zaomeng
{
    /// <summary>氛围验证：把玩家放到三个高度，记录雾/光/天名。</summary>
    public class RealmProbe : MonoBehaviour
    {
        int step; float t;
        RealmAtmosphere realm; Transform player;

        void Start()
        {
            realm = FindObjectOfType<RealmAtmosphere>();
            var p = GameObject.Find("Player");
            player = p != null ? p.transform : null;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (step == 0 && t > 0.4f) { step = 1; Move(8f, "山脚"); }
            if (step == 1 && t > 0.9f) { step = 2; Move(65f, "中段"); }
            if (step == 2 && t > 1.4f) { step = 3; Move(120f, "接近九重"); }
            if (step == 3 && t > 1.9f)
            {
                step = 4;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }

        void Move(float z, string tag)
        {
            var motor = player.GetComponent<Motor3D>();
            Vector3 pos = new Vector3(0f, z * Mathf.Tan(13f * Mathf.Deg2Rad) + 0.6f, z);
            if (motor != null) motor.Teleport(pos); else player.position = pos;
            var sun = FindObjectOfType<Light>();
            Debug.Log($"[Realm] {tag} z={z:F0} 天名={realm.tierNames[realm.CurrentTier]} 雾密度={RenderSettings.fogDensity:F4} " +
                      $"雾色={RenderSettings.fogColor} 光强={(sun != null ? sun.intensity : -1):F2}");
        }
    }
}
