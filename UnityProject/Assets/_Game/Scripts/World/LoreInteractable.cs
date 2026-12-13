using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 通用石碑 / 碑铭交互组件。
    /// 靠近后自动选取距离玩家最近的一座石碑显示暗金水墨提示条，按 G 展开完整碑文，可反复阅览。
    /// </summary>
    public sealed class LoreInteractable : MonoBehaviour
    {
        public string loreId;
        public float interactRadius = 2.85f;
        public float maxVerticalDelta = 2.4f;

        static readonly List<LoreInteractable> Active = new List<LoreInteractable>();
        static Transform cachedPlayer;
        static LoreInteractable nearestThisFrame;
        static int evaluatedFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Active.Clear();
            cachedPlayer = null;
            nearestThisFrame = null;
            evaluatedFrame = -1;
        }

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        void OnDisable()
        {
            Active.Remove(this);
            if (nearestThisFrame == this) nearestThisFrame = null;
        }

        static Transform GetPlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = Object.FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var up = Object.FindObjectOfType<UnderworldPreview>();
            if (up != null && up.player != null) { cachedPlayer = up.player.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        static void EvaluateNearest()
        {
            if (evaluatedFrame == Time.frameCount) return;
            evaluatedFrame = Time.frameCount;
            nearestThisFrame = null;

            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;
            var player = GetPlayer();
            if (player == null) return;

            Vector3 p = player.position;
            float bestSqr = float.MaxValue;

            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var item = Active[i];
                if (item == null || !item.isActiveAndEnabled)
                {
                    Active.RemoveAt(i);
                    continue;
                }
                if (string.IsNullOrEmpty(item.loreId)) continue;

                Vector3 d = item.transform.position - p;
                if (Mathf.Abs(d.y) > item.maxVerticalDelta) continue;
                float sqr = d.x * d.x + d.z * d.z;
                float r = item.interactRadius;
                if (sqr <= r * r && sqr < bestSqr)
                {
                    bestSqr = sqr;
                    nearestThisFrame = item;
                }
            }
        }

        void Update()
        {
            EvaluateNearest();
            if (nearestThisFrame != this) return;
            if (LoreReaderUI.IsOpen || LoreReaderUI.ClosedThisFrame) return;

            if (Input.GetKeyDown(KeyCode.G))
            {
                OpenLore();
            }
        }

        public bool OpenLore()
        {
            var entry = LoreLibrary.Get(loreId);
            if (entry == null) return false;
            LoreReaderUI.Open(entry);
            return true;
        }

        void OnGUI()
        {
            EvaluateNearest();
            if (nearestThisFrame != this) return;
            if (LoreReaderUI.IsOpen || InkGoldUI.IsAnyModalOpen) return;

            var entry = LoreLibrary.Get(loreId);
            if (entry == null) return;
            if (entry.Kind == LoreKind.Mural) GuideSystem.TriggerFirstTime("mural");
            else GuideSystem.TriggerFirstTime("lore");
            LoreReaderUI.DrawInteractPrompt("G", entry.PromptLabel);
        }
    }
}
