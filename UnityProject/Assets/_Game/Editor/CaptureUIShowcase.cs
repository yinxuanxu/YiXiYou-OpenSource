using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    [InitializeOnLoad]
    public static class CaptureUIShowcase
    {
        const string FlagPath = "Temp/capture_ui_showcase.flag";
        const string OutDir = "./output/UI重制实机";
        const string SessionKey = "CaptureUIShowcase_Active";

        static int step;
        static int waitFrames;
        static bool subscribed;

        static CaptureUIShowcase()
        {
            EditorApplication.delayCall += CheckStart;
        }

        [MenuItem("Zaomeng/UI/Capture UI Showcase")]
        public static void StartCapture()
        {
            Directory.CreateDirectory(OutDir);
            SessionState.SetBool(SessionKey, true);
            step = 0;
            waitFrames = 0;
            EnsureSubscribed();
            if (!EditorApplication.isPlaying)
                EditorApplication.isPlaying = true;
        }

        static void CheckStart()
        {
            if (File.Exists(FlagPath))
            {
                try { File.Delete(FlagPath); } catch { }
                StartCapture();
                return;
            }
            if (SessionState.GetBool(SessionKey, false))
            {
                step = 0;
                waitFrames = 0;
                EnsureSubscribed();
            }
        }

        static void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            EditorApplication.update += OnUpdate;
        }

        static void Finish()
        {
            SessionState.SetBool(SessionKey, false);
            if (subscribed)
            {
                EditorApplication.update -= OnUpdate;
                subscribed = false;
            }
            try
            {
                Directory.CreateDirectory(OutDir);
                File.WriteAllText(Path.Combine(OutDir, "_done.txt"), "ok");
            }
            catch { }
            if (EditorApplication.isPlaying)
                EditorApplication.isPlaying = false;
        }

        static void OnUpdate()
        {
            if (!SessionState.GetBool(SessionKey, false))
            {
                Finish();
                return;
            }
            if (!Application.isPlaying) return;

            waitFrames++;
            switch (step)
            {
                case 0:
                    if (waitFrames < 15) return;
                    var menu = Object.FindObjectOfType<MainMenu>();
                    if (menu != null && MainMenu.IsOpen)
                        menu.StartGame(SaveSystem.GetActiveSlot(), false);
                    step = 1;
                    waitFrames = 0;
                    break;

                case 1:
                    // 等过场结束、进入实机游玩状态
                    if (MainMenu.IsOpen || waitFrames < 40) return;
                    CloseAllModals();
                    step = 2;
                    waitFrames = 0;
                    break;

                case 2:
                    if (waitFrames < 8) return;
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "01_hud.png"));
                    step = 3;
                    waitFrames = 0;
                    break;

                case 3:
                    if (waitFrames < 10) return;
                    SetGuidePopup(GuideSystem.All[2]);
                    step = 4;
                    waitFrames = 0;
                    break;

                case 4:
                    if (waitFrames < 6) return;
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "02_guide_popup.png"));
                    step = 5;
                    waitFrames = 0;
                    break;

                case 5:
                    if (waitFrames < 10) return;
                    SetGuidePopup(null);
                    GuideSystem.OpenBook();
                    step = 6;
                    waitFrames = 0;
                    break;

                case 6:
                    if (waitFrames < 6) return;
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "03_guide_book.png"));
                    step = 7;
                    waitFrames = 0;
                    break;

                case 7:
                    if (waitFrames < 10) return;
                    GuideSystem.Close();
                    var inv = Object.FindObjectOfType<InventoryUI>();
                    if (inv != null) inv.Open();
                    step = 8;
                    waitFrames = 0;
                    break;

                case 8:
                    if (waitFrames < 6) return;
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "04_inventory.png"));
                    step = 9;
                    waitFrames = 0;
                    break;

                case 9:
                    if (waitFrames < 10) return;
                    var skill = Object.FindObjectOfType<SkillHUD>();
                    if (skill != null) skill.Open();
                    step = 10;
                    waitFrames = 0;
                    break;

                case 10:
                    if (waitFrames < 6) return;
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "05_skills.png"));
                    step = 11;
                    waitFrames = 0;
                    break;

                case 11:
                    if (waitFrames < 15) return;
                    Finish();
                    break;
            }
        }

        static void CloseAllModals()
        {
            GuideSystem.Close();
            var inv = Object.FindObjectOfType<InventoryUI>();
            if (inv != null) inv.Close();
            var skill = Object.FindObjectOfType<SkillHUD>();
            if (skill != null) skill.Close();
        }

        static void SetGuidePopup(GuideEntry entry)
        {
            var t = typeof(GuideSystem);
            var f = t.GetField("popupEntry", BindingFlags.Static | BindingFlags.NonPublic);
            if (f != null) f.SetValue(null, entry);
            var fb = t.GetField("isBookOpen", BindingFlags.Static | BindingFlags.NonPublic);
            if (fb != null) fb.SetValue(null, false);
            InkGoldUI.SyncCursorState();
        }
    }
}
