using System;
using System.Collections;
using System.Reflection;
using DG.Tweening;
using TailSoft.ACT2D.AtelierExpansion;
using UnityEngine;

namespace LiliyaFastLoad
{
    /// <summary>
    /// One-time hidden warm-up of the alchemy / cooking UI after the first gameplay scene
    /// transition of the session. The craft UI builds procedural UI on its first real open and
    /// pays ~0.4-0.9 s of first-frame hitches (texture / video / font warm-up). Opening it once
    /// invisibly (root CanvasGroup alpha forced to 0) and closing it removes that hitch from
    /// the user's first real open. StationOpened/StationClosed events are suppressed so no
    /// story/sfx listener reacts to the warm-up.
    /// </summary>
    public static class CraftPrewarmer
    {
        public static bool Done;
        static bool _running;
        static readonly FieldInfo RootField = typeof(AtelierPrismCraftUI).GetField("_rootGroup", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo OpenedEvent = typeof(AtelierPrismCraftUI).GetField("StationOpened", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        static readonly FieldInfo ClosedEvent = typeof(AtelierPrismCraftUI).GetField("StationClosed", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        public static void OnTransitionDone(string scene)
        {
            if (Done || _running) return;
            if (string.IsNullOrEmpty(scene)) return;
            if (scene == "StartMenu" || scene == "StartingAnimation" || scene == "SplashScreen" || scene == "Gallery") return;
            if (scene.IndexOf("LoadingScreen", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (scene.StartsWith("Start", StringComparison.OrdinalIgnoreCase)) return;
            Watchdog wd = Watchdog.Instance;
            if (wd == null) return;
            _running = true;
            try { wd.StartCoroutine(Run(wd)); }
            catch (Exception e) { _running = false; FastLoad.Log("craft prewarm start error " + e.Message); }
        }

        static void OpenHidden(AtelierPrismCraftUI ui, CraftStationType station)
        {
            ui.Open(station);
            CanvasGroup root = RootField != null ? RootField.GetValue(ui) as CanvasGroup : null;
            if (root != null)
            {
                root.DOKill();
                root.alpha = 0f;
            }
        }

        static IEnumerator HoldHidden(AtelierPrismCraftUI ui, float seconds)
        {
            CanvasGroup root = RootField != null ? RootField.GetValue(ui) as CanvasGroup : null;
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                if (root != null) root.alpha = 0f;
                yield return null;
            }
        }

        static IEnumerator Run(Watchdog wd)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            AtelierPrismCraftUI ui = AtelierPrismCraftUI.Instance;
            if (ui == null) ui = AtelierPrismCraftUI.EnsureInstance();
            if (ui == null) { Done = true; _running = false; yield break; }
            if (ui.IsOpen) { Done = true; _running = false; yield break; }

            object savedOpened = null, savedClosed = null;
            try
            {
                if (OpenedEvent != null) { savedOpened = OpenedEvent.GetValue(null); OpenedEvent.SetValue(null, null); }
                if (ClosedEvent != null) { savedClosed = ClosedEvent.GetValue(null); ClosedEvent.SetValue(null, null); }
            }
            catch (Exception e) { FastLoad.Log("craft prewarm event suppress error " + e.Message); }

            FastLoad.Log("craft prewarm start rt=" + Time.realtimeSinceStartup.ToString("F2"));
            try
            {
                OpenHidden(ui, CraftStationType.AlchemyPot);
                yield return HoldHidden(ui, 1.0f);
                ui.Close();
                yield return new WaitForSecondsRealtime(0.25f);

                if (!ui.IsOpen)
                {
                    OpenHidden(ui, CraftStationType.KitchenStove);
                    yield return HoldHidden(ui, 1.0f);
                    ui.Close();
                }
                FastLoad.Log("craft prewarm done rt=" + Time.realtimeSinceStartup.ToString("F2"));
            }
            finally
            {
                try
                {
                    if (OpenedEvent != null) OpenedEvent.SetValue(null, savedOpened);
                    if (ClosedEvent != null) ClosedEvent.SetValue(null, savedClosed);
                }
                catch { }
                Done = true;
                _running = false;
            }
        }
    }
}
