using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using TailSoft.ACT2D.General;
using TailSoft.ACT2D.Input;
using TMPro;
using UnityEngine;

namespace LiliyaFastLoad
{
    /// <summary>
    /// Device-aware prompt localisation: when the active input device is a gamepad,
    /// keyboard key hints rendered inside TMP / UI.Text strings (e.g. "[Z] 调查", "[Esc] 关闭")
    /// are swapped to the gamepad button labels ("[B] 调查", "[Start] 关闭").
    /// Texts are remembered so switching back to keyboard restores the original strings.
    /// </summary>
    public static class PromptTranslator
    {
        public static bool Enabled = true;

        class Entry
        {
            public UnityEngine.Object component;
            public string original;
            public string translated;
        }

        static readonly Dictionary<int, Entry> Entries = new Dictionary<int, Entry>();
        static bool _applying;
        static KeybindDeviceScope _lastDevice = KeybindDeviceScope.Keyboard;
        static bool _deviceInitialized;
        static readonly Regex BracketRe = new Regex(@"\[([^\[\]\r\n]{1,28})\]", RegexOptions.Compiled);

        // ---------------------------------------------------------------- install
        public static void Install()
        {
            try
            {
                Harmony h = new Harmony("liliya.prompts");

                System.Reflection.MethodInfo tmpSetter = AccessTools.PropertySetter(typeof(TMP_Text), "text");
                if (tmpSetter != null) h.Patch(tmpSetter, prefix: new HarmonyMethod(typeof(PromptTranslator), nameof(TmpSetterPrefix)));
                else FastLoad.Log("PROMPT PATCH MISS TMP_Text.text");

                System.Reflection.MethodInfo st1 = AccessTools.Method(typeof(TMP_Text), "SetText", new Type[] { typeof(string) });
                if (st1 != null) h.Patch(st1, prefix: new HarmonyMethod(typeof(PromptTranslator), nameof(TmpSetTextPrefix)));

                System.Reflection.MethodInfo st2 = AccessTools.Method(typeof(TMP_Text), "SetText", new Type[] { typeof(string), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float) });
                if (st2 != null) h.Patch(st2, prefix: new HarmonyMethod(typeof(PromptTranslator), nameof(TmpSetTextPrefix)));

                System.Reflection.MethodInfo uiSetter = AccessTools.PropertySetter(typeof(UnityEngine.UI.Text), "text");
                if (uiSetter != null) h.Patch(uiSetter, prefix: new HarmonyMethod(typeof(PromptTranslator), nameof(UiTextSetterPrefix)));

                FastLoad.Log("prompt translator installed (keyboard key hints -> gamepad labels while gamepad is active)");
            }
            catch (Exception e)
            {
                FastLoad.Log("PROMPT PATCH ERROR " + e);
            }
        }

        // ---------------------------------------------------------------- harmony prefixes
        static void TmpSetterPrefix(TMP_Text __instance, ref string value) { Process(ref value, __instance); }
        static void TmpSetTextPrefix(TMP_Text __instance, ref string sourceText) { Process(ref sourceText, __instance); }
        static void UiTextSetterPrefix(UnityEngine.UI.Text __instance, ref string value) { Process(ref value, __instance); }

        static void Process(ref string value, UnityEngine.Object comp)
        {
            try
            {
                if (_applying || !Enabled || value == null || comp == null) return;
                if (value.IndexOf('[') < 0) return;
                if (ACT2DKeybindRuntime.ActiveDevice != KeybindDeviceScope.Gamepad) return;
                string tr = Translate(value);
                if (tr == null || tr == value) return;

                if (Entries.Count > 6000) Entries.Clear();
                Entries[comp.GetInstanceID()] = new Entry { component = comp, original = value, translated = tr };
                value = tr;
            }
            catch { }
        }

        // ---------------------------------------------------------------- device change handling
        public static void Tick()
        {
            try
            {
                if (!Enabled) return;
                KeybindDeviceScope dev = ACT2DKeybindRuntime.ActiveDevice;
                if (!_deviceInitialized)
                {
                    _deviceInitialized = true;
                    _lastDevice = dev;
                    if (dev == KeybindDeviceScope.Gamepad) ApplyToAllVisible();
                    return;
                }
                if (dev == _lastDevice) return;
                _lastDevice = dev;
                if (dev == KeybindDeviceScope.Gamepad) ApplyToAllVisible();
                else RestoreAll();
            }
            catch { }
        }

        static void ApplyToAllVisible()
        {
            try
            {
                TMP_Text[] tmps = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < tmps.Length; i++)
                {
                    TMP_Text t = tmps[i];
                    if (t == null) continue;
                    string s = t.text;
                    if (string.IsNullOrEmpty(s) || s.IndexOf('[') < 0) continue;
                    string tr = Translate(s);
                    if (tr == null || tr == s) continue;
                    Entries[t.GetInstanceID()] = new Entry { component = t, original = s, translated = tr };
                    SetTmp(t, tr);
                }
            }
            catch { }
            try
            {
                UnityEngine.UI.Text[] uis = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < uis.Length; i++)
                {
                    UnityEngine.UI.Text t = uis[i];
                    if (t == null) continue;
                    string s = t.text;
                    if (string.IsNullOrEmpty(s) || s.IndexOf('[') < 0) continue;
                    string tr = Translate(s);
                    if (tr == null || tr == s) continue;
                    Entries[t.GetInstanceID()] = new Entry { component = t, original = s, translated = tr };
                    SetUi(t, tr);
                }
            }
            catch { }
        }

        static void RestoreAll()
        {
            try
            {
                foreach (KeyValuePair<int, Entry> kv in Entries)
                {
                    Entry e = kv.Value;
                    if (e == null || e.component == null) continue;
                    TMP_Text tmp = e.component as TMP_Text;
                    if (tmp != null)
                    {
                        if (tmp.text == e.translated) SetTmp(tmp, e.original);
                        continue;
                    }
                    UnityEngine.UI.Text ui = e.component as UnityEngine.UI.Text;
                    if (ui != null && ui.text == e.translated) SetUi(ui, e.original);
                }
            }
            catch { }
            Entries.Clear();
        }

        static void SetTmp(TMP_Text t, string s)
        {
            bool old = _applying;
            _applying = true;
            try { t.text = s; }
            catch { }
            finally { _applying = old; }
        }

        static void SetUi(UnityEngine.UI.Text t, string s)
        {
            bool old = _applying;
            _applying = true;
            try { t.text = s; }
            catch { }
            finally { _applying = old; }
        }

        // ---------------------------------------------------------------- labels (follow the game's own rebinds)
        static string Label(string slotId, string fallback)
        {
            try
            {
                string s = ACT2DKeybindRuntime.GetDisplayLabel(slotId, fallback);
                if (!string.IsNullOrEmpty(s) && s != "---") return s;
            }
            catch { }
            return fallback;
        }

        static string ConfirmLabel() { try { string s = ACT2DKeybindRuntime.GetUiSubmitActiveLabel(); if (!string.IsNullOrEmpty(s) && s != "---") return s; } catch { } return Label("gp.interact_push", "B"); }
        static string InteractLabel() { try { string s = ACT2DKeybindRuntime.GetInteractActiveLabel(); if (!string.IsNullOrEmpty(s) && s != "---") return s; } catch { } return Label("gp.interact_push", "B"); }
        static string MeleeLabel() { return Label("gp.melee", "X"); }
        static string MagicLabel() { return Label("gp.magic", "Y"); }
        static string SpecialLabel() { try { string s = ACT2DKeybindRuntime.GetSpecialSkillActiveLabel(); if (!string.IsNullOrEmpty(s)) return s; } catch { } return Label("gp.special_1", "RT"); }
        static string DefendLabel() { return Label("gp.defend", "LB"); }
        static string DashLabel() { return Label("gp.dash", "RB"); }
        static string JumpLabel() { return Label("gp.jump", "A"); }
        static string WheelLabel() { return Label("gp.quick_wheel", "LT"); }
        static string PotionLabel() { return Label("gp.use_potion", "R3"); }
        static string NextPotionLabel() { return Label("gp.next_potion", "RS →"); }
        static string PrevPotionLabel() { return Label("gp.prev_potion", "RS ←"); }
        static string MapLabel() { return Label("gp.map", "Select"); }

        static string CancelLabel()
        {
            try
            {
                ACT2DInputActions a = ACT2DKeybindRuntime.Actions;
                if (a != null)
                {
                    var act = a.UI.Cancel;
                    var bs = act.bindings;
                    for (int i = 0; i < bs.Count; i++)
                    {
                        var b = bs[i];
                        string p = b.effectivePath ?? b.path ?? "";
                        if (p.StartsWith("<Gamepad>", StringComparison.OrdinalIgnoreCase))
                        {
                            string s = ACT2DKeybindCatalog.FormatPathForDisplay(p, KeybindDeviceScope.Gamepad);
                            if (!string.IsNullOrEmpty(s) && s != "---") return s;
                        }
                    }
                }
            }
            catch { }
            return "A";
        }

        // ---------------------------------------------------------------- translation
        static readonly string[] AttackWords = new string[]
        {
            "攻击", "攻击", "强击", "强击", "重击", "重击", "连击", "连斩", "连斩", "近战", "近战", "爪击", "爪击",
            "炮击", "鞭击", "鞭", "挥砍", "劈砍", "砍", "发射", "射击", "弹", "扑倒", "扑", "穿刺", "刺出", "撕",
            "魔法", "攻城", "冲击", "反击", "连打", "撞", "咬", "扑杀", "斩击", "击打"
        };

        static readonly string[] CraftWords = new string[] { "触媒", "火候", "炼成", "炼金", "配方", "烹调", "料理", "調合" };

        static bool HasWord(string full, int index, int len, string[] words)
        {
            int from = Mathf.Max(0, index - 16);
            int to = Mathf.Min(full.Length, index + len + 16);
            string window = full.Substring(from, to - from);
            for (int i = 0; i < words.Length; i++)
            {
                if (window.IndexOf(words[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        static bool IsCraft(string full)
        {
            for (int i = 0; i < CraftWords.Length; i++)
            {
                if (full.IndexOf(CraftWords[i], StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        public static string Translate(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('[') < 0) return s;
            try
            {
                return BracketRe.Replace(s, delegate(Match m)
                {
                    try
                    {
                        string t = TranslateInner(m.Groups[1].Value, s, m.Index, m.Length);
                        if (t == null) return m.Value;
                        return "[" + t + "]";
                    }
                    catch { return m.Value; }
                });
            }
            catch { return s; }
        }

        static bool IsArrowOnly(string inner)
        {
            for (int i = 0; i < inner.Length; i++)
            {
                char c = inner[i];
                if ("↑↓←→/ ・".IndexOf(c) < 0) return false;
            }
            return true;
        }

        static string TranslateInner(string inner, string full, int index, int len)
        {
            string raw = inner.Trim();
            if (raw.Length == 0) return null;
            if (raw.IndexOf('{') >= 0 || raw.IndexOf('}') >= 0) return null;
            if (raw.IndexOf('★') >= 0 || raw.IndexOf('?') >= 0 || raw.IndexOf('？') >= 0 || raw.IndexOf('!') >= 0 || raw.IndexOf('！') >= 0) return null;
            if (IsArrowOnly(raw)) return null;

            // keyboard A/D, W/S used as left/right, up/down in menus & craft UIs
            string compact = raw.Replace(" ", "");
            if (compact == "A/D" || compact == "D/A") return "←/→";
            if (compact == "W/S" || compact == "S/W") return "↑/↓";

            // already gamepad-ish content (e.g. "LB/RB", "LT/RT", "RS", "Hold S / Hold RT")
            // handled token by token below; unknown tokens make the whole bracket stay untouched.

            string[] parts = raw.Split('/');
            List<string> mapped = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string r = MapPart(parts[i].Trim(), full, index, len);
                if (r == null) return null;
                if (!mapped.Contains(r)) mapped.Add(r);
            }
            if (mapped.Count == 0) return null;
            return string.Join(" / ", mapped.ToArray());
        }

        static string MapPart(string part, string full, int index, int len)
        {
            if (part.Length == 0) return null;

            // prefixes: 长按 Z / Hold S / ↓+S ...
            string prefix = "";
            string rest = part;
            if (rest.StartsWith("长按", StringComparison.Ordinal)) { prefix = "长按 "; rest = rest.Substring(2).Trim(); }
            else if (rest.StartsWith("Hold ", StringComparison.OrdinalIgnoreCase)) { prefix = "Hold "; rest = rest.Substring(5).Trim(); }

            if (rest.Length > 0 && (rest[0] == '↓' || rest[0] == '↑' || rest[0] == '←' || rest[0] == '→'))
            {
                prefix = prefix + rest[0];
                rest = rest.Substring(1).Trim();
                if (rest.StartsWith("+")) rest = rest.Substring(1).Trim();
            }

            string core = rest.Trim();
            if (core.Length == 0) return null;
            string low = core.ToLowerInvariant();

            switch (low)
            {
                case "z":
                    return prefix + (HasWord(full, index, len, AttackWords) ? MeleeLabel() : ConfirmLabel());
                case "x":
                    return prefix + (HasWord(full, index, len, AttackWords) ? MagicLabel() : CancelLabel());
                case "c":
                    return prefix + (IsCraft(full) ? "Y" : DefendLabel());
                case "s":
                    return prefix + SpecialLabel();
                case "space":
                    return prefix + JumpLabel();
                case "shift":
                    return prefix + DashLabel();
                case "esc":
                case "escape":
                    return prefix + "Start";
                case "tab":
                    return prefix + (IsCraft(full) ? (string)null : WheelLabel());
                case "enter":
                    return prefix + ConfirmLabel();
                case "f":
                    return prefix + PotionLabel();
                case "v":
                    return prefix + NextPotionLabel();
                case "g":
                    return prefix + PrevPotionLabel();
                case "m":
                    return prefix + MapLabel();
                case "a":
                    return prefix + InteractLabel();
                case "q":
                    return prefix + (IsCraft(full) ? "X" : (string)null);
                case "d":
                    return prefix + "L3";
                // already gamepad labels (leave as they are)
                case "a ":
                case "b":
                case "y":
                case "lb":
                case "rb":
                case "lt":
                case "rt":
                case "rs":
                case "ls":
                case "l3":
                case "r3":
                case "start":
                case "select":
                    return prefix + core.ToUpperInvariant();
                case "↑":
                case "↓":
                case "←":
                case "→":
                    return prefix + core;
                default:
                    return null;
            }
        }
    }
}
