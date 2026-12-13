using UnityEngine;

namespace Zaomeng
{
    public sealed class UnderworldLedgerPickup : MonoBehaviour
    {
        public int page;
        public const int PageMask = 15 << 3;
        const float InteractRadius = 2.45f;

        UnderworldPreview world;

        void Awake()
        {
            world = FindObjectOfType<UnderworldPreview>();
        }

        bool IsCollected => world != null && (world.Flags & (1 << (3 + page))) != 0;

        public bool Read()
        {
            if (world == null) world = FindObjectOfType<UnderworldPreview>();
            if (world == null || !world.NearMechanism(transform.position, InteractRadius)) return false;

            var entry = LoreLibrary.GetLedgerPage(page);
            if (entry == null) return false;

            int bit = 1 << (3 + page);
            string notice = null;
            if (!IsCollected)
            {
                bool complete = ((world.Flags | bit) & PageMask) == PageMask;
                int reward = complete ? 60 : 10;
                if (world.CompleteMechanism(bit, reward))
                {
                    Sfx.Unlock();
                    notice = complete
                        ? "初次展卷 · 灵蕴 +10 · 四页齐全，再得灵蕴 +50"
                        : "初次展卷 · 获得灵蕴 +10";
                }
            }

            LoreReaderUI.Open(entry, notice);
            return true;
        }

        void Update()
        {
            if (LoreReaderUI.IsOpen || LoreReaderUI.ClosedThisFrame) return;
            if (Input.GetKeyDown(KeyCode.G)) Read();
        }

        void OnGUI()
        {
            if (world == null || LoreReaderUI.IsOpen || InkGoldUI.IsAnyModalOpen) return;
            if (!world.NearMechanism(transform.position, InteractRadius)) return;

            var entry = LoreLibrary.GetLedgerPage(page);
            string label = entry != null
                ? (IsCollected ? "重阅 · " + entry.Title : entry.PromptLabel)
                : "展卷 · 生死簿残页";
            LoreReaderUI.DrawInteractPrompt("G", label);
        }
    }
}
