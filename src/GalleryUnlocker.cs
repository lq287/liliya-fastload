using System;
using System.Reflection;
using HarmonyLib;
using TailSoft.ACT2D.Demo;
using TailSoft.ACT2D.Gallery;
using UnityEngine;
using UnityEngine.UI;

namespace LiliyaFastLoad
{
    /// <summary>
    /// Unlock all gallery CG (the "回想/Gallery" content) for the monsters allowed by this edition.
    /// Purely runtime: GalleryUnlockManager.IsUnlocked / HasAnyUnlocked are forced true, and the
    /// gallery icon selectors are refreshed to the unlocked look. DemoContentPolicy is respected,
    /// so icons that do not exist in this demo edition stay as they are.
    /// </summary>
    public static class GalleryUnlocker
    {
        public static bool Enabled = true;
        static FieldInfo _isUnlockedField;
        static MethodInfo _refreshUnlock;

        public static void Install()
        {
            try
            {
                Harmony h = new Harmony("liliya.gallery");

                MethodInfo isUnlocked = AccessTools.Method(typeof(GalleryUnlockManager), "IsUnlocked", new Type[] { typeof(string) });
                if (isUnlocked != null) h.Patch(isUnlocked, postfix: new HarmonyMethod(typeof(GalleryUnlocker), nameof(IsUnlockedPost)));
                else FastLoad.Log("GALLERY PATCH MISS IsUnlocked");

                MethodInfo hasAny = AccessTools.Method(typeof(GalleryUnlockManager), "HasAnyUnlocked", new Type[0]);
                if (hasAny != null) h.Patch(hasAny, postfix: new HarmonyMethod(typeof(GalleryUnlocker), nameof(HasAnyPost)));
                else FastLoad.Log("GALLERY PATCH MISS HasAnyUnlocked");

                Type iconType = AccessTools.TypeByName("GalleryIconSelector");
                if (iconType != null)
                {
                    _refreshUnlock = iconType.GetMethod("RefreshUnlock", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    _isUnlockedField = iconType.GetField("<IsUnlocked>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_refreshUnlock != null) h.Patch(_refreshUnlock, postfix: new HarmonyMethod(typeof(GalleryUnlocker), nameof(RefreshUnlockPost)));
                    else FastLoad.Log("GALLERY PATCH MISS GalleryIconSelector.RefreshUnlock");
                }
                else FastLoad.Log("GALLERY PATCH MISS GalleryIconSelector type");

                FastLoad.Log("gallery unlocker installed (all edition-allowed gallery CG unlocked)");
            }
            catch (Exception e)
            {
                FastLoad.Log("GALLERY PATCH ERROR " + e);
            }
        }

        static void IsUnlockedPost(string monsterId, ref bool __result)
        {
            if (__result || !Enabled) return;
            try
            {
                if (string.IsNullOrEmpty(monsterId)) return;
                string t = GalleryUnlockManager.NormalizeMonsterId(monsterId);
                if (GalleryUnlockManager.IsRemovedLegacyMonster(t) || GalleryUnlockManager.IsRemovedLegacyMonster(monsterId)) return;
                if (!DemoContentPolicy.AllowsMonster(t)) return;
                __result = true;
            }
            catch { }
        }

        static void HasAnyPost(ref bool __result)
        {
            if (Enabled) __result = true;
        }

        static void RefreshUnlockPost(object __instance)
        {
            if (__instance == null || !Enabled) return;
            try
            {
                Type t = __instance.GetType();
                FieldInfo ach = t.GetField("achievementName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                string name = ach != null ? ach.GetValue(__instance) as string : null;
                if (!DemoContentPolicy.AllowsMonster(GalleryUnlockManager.NormalizeMonsterId(name))) return;

                if (_isUnlockedField != null) _isUnlockedField.SetValue(__instance, true);
                Component comp = __instance as Component;
                if (comp == null) return;
                Selectable sel = comp.GetComponent<Selectable>();
                if (sel != null) sel.interactable = true;
                FieldInfo iconField = t.GetField("Icon", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                Image icon = iconField != null ? iconField.GetValue(__instance) as Image : null;
                if (icon != null) { icon.enabled = true; icon.color = Color.white; }
            }
            catch { }
        }
    }
}
