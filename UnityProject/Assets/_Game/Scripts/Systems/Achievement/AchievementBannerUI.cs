using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Achievement
{
    /// <summary>
    /// 顶部优雅成就横幅 UI（昆仑青墨 + 玉白 + 哑金双细线）：
    /// 排队展示成就解锁与奖励（灵蕴/灵光），平滑淡入停留淡出，不抢占输入与暂停。
    /// </summary>
    public sealed class AchievementBannerUI : MonoBehaviour
    {
        public static AchievementBannerUI Instance { get; private set; }

        readonly Queue<AchievementUnlockNotice> queue = new Queue<AchievementUnlockNotice>();
        AchievementUnlockNotice current;
        float elapsed;

        const float FadeInSec = 0.40f;
        const float HoldSec = 3.20f;
        const float FadeOutSec = 0.65f;
        const float TotalSec = FadeInSec + HoldSec + FadeOutSec;

        // V3.1 顶部极简成就横幅 UGUI 缓存（零 OnGUI、零每帧 GC）
        Canvas bannerCanvas;
        CanvasGroup bannerGroup;
        RectTransform bannerCardRt;
        Image bannerTopBar;
        Text bannerKickerTxt;
        Text bannerTitleTxt;
        Text bannerRewardTxt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static AchievementBannerUI EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<AchievementBannerUI>();
            if (Instance != null) return Instance;

            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<AchievementBannerUI>();
            return Instance;
        }

        void Awake()
        {
            Instance = this;
            AchievementTracker.EnsureInitialized();
            if (!Application.isBatchMode) EnsureBannerUgui();
        }

        void EnsureBannerUgui()
        {
            if (bannerCanvas != null) return;
            bannerCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_AchievementBannerCanvas",
                Ui3ACanvasFactory.SortMilestone + 4, interactive: false, out bannerGroup);
            bannerGroup.alpha = 0f;
            bannerCanvas.enabled = false;

            var card = Ui3ACanvasFactory.CreateImage(bannerCanvas.transform, "Card",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -84f), new Vector2(520f, 92f), Ui3ACanvasFactory.ObsidianSlot);
            bannerCardRt = card.rectTransform;
            Ui3ACanvasFactory.CreateBorderFrame(card.transform, Ui3ACanvasFactory.HairlineSoft, 1f);

            bannerTopBar = Ui3ACanvasFactory.CreateImage(card.transform, "TopBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.WarmGoldAccent);

            bannerKickerTxt = Ui3ACanvasFactory.CreateText(card.transform, "Kicker",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -8f), new Vector2(-24f, 18f), "",
                Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter, addShadow: false);

            bannerTitleTxt = Ui3ACanvasFactory.CreateText(card.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -28f), new Vector2(-24f, 34f), "",
                Ui3ACanvasFactory.SerifBoldFont, 24, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);

            bannerRewardTxt = Ui3ACanvasFactory.CreateText(card.transform, "Reward",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(-24f, 20f), "",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
        }

        void OnEnable()
        {
            Instance = this;
            AchievementTracker.EnsureInitialized();
            AchievementTracker.AchievementUnlocked += EnqueueNotice;
        }

        void OnDisable()
        {
            AchievementTracker.AchievementUnlocked -= EnqueueNotice;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void EnqueueNotice(AchievementUnlockNotice notice)
        {
            if (notice == null) return;
            queue.Enqueue(notice);
        }

        void Update()
        {
            if (current == null)
            {
                if (queue.Count > 0)
                {
                    current = queue.Dequeue();
                    elapsed = 0f;
                    BindCurrentToUgui();
                }
                else
                {
                    if (bannerCanvas != null && bannerCanvas.enabled) bannerCanvas.enabled = false;
                    return;
                }
            }

            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= TotalSec)
            {
                current = null;
                if (bannerCanvas != null && bannerCanvas.enabled) bannerCanvas.enabled = false;
                return;
            }

            UpdateBannerUgui();
        }

        void BindCurrentToUgui()
        {
            if (bannerCanvas == null || current == null) return;
            Color accent = current.isGrand ? Ui3ACanvasFactory.CinnabarAccent : Ui3ACanvasFactory.WarmGoldAccent;
            bannerTopBar.color = accent;
            bannerKickerTxt.color = accent;
            bannerKickerTxt.text = current.isGrand ? "九 重 秘 境  ·  至 臻 成 就" : "秘 境 游 历  ·  成 就 解 锁";
            bannerTitleTxt.text = $"《{current.title}》";
            bannerRewardTxt.text = BuildRewardLine(current);
        }

        void UpdateBannerUgui()
        {
            if (bannerCanvas == null) return;
            bool show = !Ui3ACanvasFactory.UseLegacyOnGuiFallback && current != null && !MainMenu.IsOpen;
            if (bannerCanvas.enabled != show) bannerCanvas.enabled = show;
            if (!show) return;

            float alpha;
            float slideOffset;
            if (elapsed < FadeInSec)
            {
                float t = Mathf.Clamp01(elapsed / FadeInSec);
                float ease = 1f - (1f - t) * (1f - t);
                alpha = ease;
                slideOffset = (1f - ease) * 18f;
            }
            else if (elapsed < FadeInSec + HoldSec)
            {
                alpha = 1f;
                slideOffset = 0f;
            }
            else
            {
                float t = Mathf.Clamp01((elapsed - FadeInSec - HoldSec) / FadeOutSec);
                alpha = 1f - t;
                slideOffset = t * 10f;
            }

            bannerGroup.alpha = alpha;
            bannerCardRt.anchoredPosition = new Vector2(0f, -84f + slideOffset);
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (current == null || MainMenu.IsOpen) return;

            float alpha;
            float slideOffset;
            if (elapsed < FadeInSec)
            {
                float t = Mathf.Clamp01(elapsed / FadeInSec);
                float ease = 1f - (1f - t) * (1f - t);
                alpha = ease;
                slideOffset = (1f - ease) * -18f;
            }
            else if (elapsed < FadeInSec + HoldSec)
            {
                alpha = 1f;
                slideOffset = 0f;
            }
            else
            {
                float t = Mathf.Clamp01((elapsed - FadeInSec - HoldSec) / FadeOutSec);
                alpha = 1f - t;
                slideOffset = t * -10f;
            }

            if (alpha <= 0.01f) return;

            GUI.depth = -15;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);

            float w = Mathf.Min(Screen.width * 0.56f, 480f * s);
            float h = 84f * s;
            float x = (Screen.width - w) * 0.5f;
            float y = 78f * s + slideOffset * s;
            Rect card = new Rect(x, y, w, h);

            InkGoldUI.DrawKunlunFrame(card, alpha * 0.96f, goldAccent: true);

            // 顶部极细哑金与玉青光带
            Color accent = current.isGrand ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyan;
            InkGoldUI.DrawFadeHairline(new Rect(card.x + 16f * s, card.y + 4f * s, card.width - 32f * s, 1.5f),
                new Color(accent.r, accent.g, accent.b, 0.72f * alpha));

            string kicker = current.isGrand ? "◆  九 重 秘 境 · 至 臻 成 就  ◆" : "◆  秘 境 异 兽 · 成 就 解 锁  ◆";
            InkGoldUI.DrawText(new Rect(card.x, card.y + 8f * s, card.width, 18f * s),
                kicker, InkGoldUI.SansFont, F(11.5f), accent, TextAnchor.MiddleCenter, FontStyle.Bold, false, alpha * 0.92f);

            InkGoldUI.DrawText(new Rect(card.x + 12f * s, card.y + 24f * s, card.width - 24f * s, 32f * s),
                $"《{current.title}》", InkGoldUI.BrushFont, F(26),
                InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);

            string rewardLine = BuildRewardLine(current);
            InkGoldUI.DrawText(new Rect(card.x + 16f * s, card.y + 58f * s, card.width - 32f * s, 20f * s),
                rewardLine, InkGoldUI.ScrollFont, F(13.5f),
                InkGoldUI.JadeWhite, TextAnchor.MiddleCenter, FontStyle.Normal, false, alpha * 0.88f);
        }

        static string BuildRewardLine(AchievementUnlockNotice n)
        {
            string reward = "";
            if (n.bonusEssence > 0) reward += $"灵蕴 +{n.bonusEssence}";
            if (n.bonusSpiritLight > 0)
                reward += (reward.Length > 0 ? "   ·   " : "") + $"灵光 +{n.bonusSpiritLight}";

            if (!string.IsNullOrEmpty(reward) && !string.IsNullOrEmpty(n.subtitle))
                return $"{n.subtitle}   |   {reward}";
            return !string.IsNullOrEmpty(reward) ? reward : n.subtitle;
        }
    }
}
