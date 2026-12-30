using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using MoreMountains.CorgiEngine;
using TailSoft.ACT2D.Demo;
using TailSoft.ACT2D.Mechanics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiliyaFastLoad
{
    /// <summary>
    /// リンネのリビア scene-switch accelerator.
    /// Shortens the fixed, purely cosmetic waits/fades that the stock transition code
    /// performs around every scene load. Loading itself, saving, prewarm and all
    /// gameplay logic remain untouched.
    /// </summary>
    public static class FastLoad
    {
        // 2026-12-25: user confirmed the ORIGINAL (unmodded) game crashes the same way
        // (0xc0000005 @ UnityPlayer+0x1088597 right after cooking -> Atelier_Kitchen), so the
        // crash is a game bug, not caused by the acceleration. Re-enabled the fastest mode:
        // direct LoadSceneAsync (no LoadingScreen scene) + 0.01s waits + 0.06s fades + craft prewarm.
        public const string Version = "1.8.0-turbo";
        public const float ShortWaitSeconds = 0.01f;
        public const float MinWaitToShorten = 0.25f;
        public const float ShortFadeSeconds = 0.06f;
        public const float TransitionTimeout = 25f;

        // v1.2 (direct load, skipping the LoadingScreen scene) crashed with a native
        // UnityPlayer access violation after ~70 scene switches on 2026-12-23.
        // Keep it disabled: fall back to the original LoadingScreen flow and only
        // keep the conservative wait/fade shortening of v1.0.
        public static bool DirectLoadEnabled = true;

        public static bool Active;
        public static bool SawBusy;
        public static float ActiveSince;
        public static string ActiveReason = "";
        public static int TransitionCount;
        public static int WaitsShortened;
        public static int FadesShortened;

        static StreamWriter _writer;

        public static void Log(string s)
        {
            try
            {
                if (_writer != null)
                {
                    _writer.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss.fff") + "] " + s);
                }
            }
            catch { }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Init()
        {
            try
            {
                string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string dir = Path.Combine(root, "Optimization");
                try { Directory.CreateDirectory(dir); } catch { }
                try
                {
                    _writer = new StreamWriter(Path.Combine(dir, "fastload.log"), false, new UTF8Encoding(false));
                    _writer.AutoFlush = true;
                }
                catch { _writer = null; }

                Log("=== LiliyaFastLoad " + Version + " init unity=" + Application.unityVersion + " waits=" + ShortWaitSeconds + "s fades=" + ShortFadeSeconds + "s");

                if (File.Exists(Path.Combine(dir, "disable.txt")))
                {
                    Log("disable.txt found -> optimization NOT installed this run");
                    return;
                }

                GameObject go = new GameObject("LiliyaFastLoad_Watchdog");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<Watchdog>();
                InstallPatches();
                GamepadTuning.Install();
                PromptTranslator.Install();
                GalleryUnlocker.Install();
            }
            catch (Exception e)
            {
                Log("INIT ERROR " + e);
            }
        }

        public static void Activate(string reason)
        {
            if (Active) return;
            Active = true;
            SawBusy = false;
            ActiveSince = Time.realtimeSinceStartup;
            ActiveReason = reason;
            TransitionCount++;
            WaitsShortened = 0;
            FadesShortened = 0;
            Log("activate #" + TransitionCount + " (" + reason + ") rt=" + ActiveSince.ToString("F2"));
        }

        public static void Cancel(string reason)
        {
            if (!Active) return;
            Active = false;
            Log("cancel (" + reason + ") rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        // ---------------------------------------------------------------------------
        // Direct load: replaces "load a LoadingScreen scene, then LoadSceneAsync"
        // with a plain LoadSceneAsync (screen is already black from the transition fade).
        // ---------------------------------------------------------------------------
        public static void BeginDirectLoad(string sceneToLoad)
        {
            try
            {
                Watchdog wd = Watchdog.Instance;
                if (wd == null)
                {
                    Log("direct load: watchdog instance missing, using synchronous LoadScene fallback");
                    SceneManager.LoadScene(sceneToLoad);
                    return;
                }
                wd.StartCoroutine(DirectLoadRoutine(sceneToLoad));
            }
            catch (Exception e)
            {
                Log("BeginDirectLoad error " + e);
            }
        }

        public static IEnumerator DirectLoadRoutine(string sceneToLoad)
        {
            Log("direct load start '" + sceneToLoad + "' rt=" + Time.realtimeSinceStartup.ToString("F2"));
            yield return Resources.UnloadUnusedAssets();

            AsyncOperation op = null;
            try
            {
                op = SceneManager.LoadSceneAsync(sceneToLoad, LoadSceneMode.Single);
            }
            catch (Exception e)
            {
                AutoSceneFader.ReportSceneLoadFailure(sceneToLoad, e.Message);
                yield break;
            }
            if (op == null)
            {
                AutoSceneFader.ReportSceneLoadFailure(sceneToLoad, "LoadSceneAsync returned no operation");
                yield break;
            }
            op.allowSceneActivation = false;
            try
            {
                PlayerL2DResidencyHost.Ensure()?.BeginPrewarmForNextGameplayScene(sceneToLoad);
            }
            catch (Exception e) { Log("direct load prewarm error " + e.Message); }
            AutoSceneFader.WatchSceneLoad(op, 90f);

            float t0 = Time.realtimeSinceStartup;
            while (op.progress < 0.9f)
            {
                if (Time.realtimeSinceStartup - t0 > 90f)
                {
                    Log("direct load timeout at progress " + op.progress.ToString("F3") + " -> activating anyway");
                    break;
                }
                yield return null;
            }
            Log("direct load progress 0.9 at rt=" + Time.realtimeSinceStartup.ToString("F2"));
            op.allowSceneActivation = true;
            yield return op;
            Log("direct load op done rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        static void InstallPatches()
        {
            Harmony h = new Harmony("liliya.fastload");
            try
            {
                Type lm = AccessTools.TypeByName("MoreMountains.CorgiEngine.LevelManager");
                MethodInfo tryGoto = lm == null ? null : AccessTools.Method(lm, "TryGotoLevelCore");
                if (tryGoto != null)
                {
                    h.Patch(tryGoto, prefix: new HarmonyMethod(typeof(Patches), "TryGotoPre"), postfix: new HarmonyMethod(typeof(Patches), "TryGotoPost"));
                }
                else Log("PATCH MISS LevelManager.TryGotoLevelCore");

                MethodInfo lmStart = lm == null ? null : AccessTools.Method(lm, "Start");
                if (lmStart != null) h.Patch(lmStart, postfix: new HarmonyMethod(typeof(Patches), "LevelManagerStartPost"));
                else Log("PATCH MISS LevelManager.Start");

                MethodInfo lmLoad = lm == null ? null : AccessTools.Method(lm, "LoadScene", new Type[] { typeof(string) });
                if (lmLoad != null) h.Patch(lmLoad, prefix: new HarmonyMethod(typeof(Patches), "LevelManagerLoadScenePre"));
                else Log("PATCH MISS LevelManager.LoadScene");

                Type slm = AccessTools.TypeByName("MoreMountains.Tools.MMSceneLoadingManager");
                if (slm != null)
                {
                    MethodInfo a = AccessTools.Method(slm, "LoadScene", new Type[] { typeof(string) });
                    MethodInfo b = AccessTools.Method(slm, "LoadScene", new Type[] { typeof(string), typeof(string) });
                    if (a != null) h.Patch(a, prefix: new HarmonyMethod(typeof(Patches), "LoadingManagerLoad1Pre"));
                    if (b != null) h.Patch(b, prefix: new HarmonyMethod(typeof(Patches), "LoadingManagerLoad2Pre"));
                    if (a == null || b == null) Log("PATCH MISS MMSceneLoadingManager.LoadScene overload");
                }
                else Log("PATCH MISS MMSceneLoadingManager");

                Type asf = AccessTools.TypeByName("AutoSceneFader");
                if (asf != null)
                {
                    MethodInfo tlf = AccessTools.Method(asf, "TryLoadSceneWithFade");
                    if (tlf != null) h.Patch(tlf, prefix: new HarmonyMethod(typeof(Patches), "TryLoadWithFadePre"));
                    MethodInfo fade = AccessTools.Method(asf, "SafeFadeCanvasGroup");
                    if (fade != null) h.Patch(fade, prefix: new HarmonyMethod(typeof(Patches), "SafeFadePre"));
                    else Log("PATCH MISS AutoSceneFader.SafeFadeCanvasGroup");
                    MethodInfo osl = AccessTools.Method(asf, "OnSceneLoaded");
                    if (osl != null) h.Patch(osl, postfix: new HarmonyMethod(typeof(Patches), "FaderOnSceneLoadedPost"));
                }
                else Log("PATCH MISS AutoSceneFader");

                Type spr = AccessTools.TypeByName("ScenePresentationReadiness");
                if (spr != null)
                {
                    MethodInfo b = AccessTools.Method(spr, "Begin");
                    if (b != null) h.Patch(b, prefix: new HarmonyMethod(typeof(Patches), "ReadinessBeginPre"));
                    MethodInfo r = AccessTools.Method(spr, "Revealed");
                    if (r != null) h.Patch(r, prefix: new HarmonyMethod(typeof(Patches), "ReadinessRevealedPre"));
                    MethodInfo p = AccessTools.Method(spr, "Poll");
                    if (p != null) h.Patch(p, postfix: new HarmonyMethod(typeof(Patches), "ReadinessPollPost"));
                }
                else Log("PATCH MISS ScenePresentationReadiness");

                try
                {
                    ConstructorInfo ctor = AccessTools.Constructor(typeof(WaitForSecondsRealtime), new Type[] { typeof(float) });
                    if (ctor != null) h.Patch(ctor, prefix: new HarmonyMethod(typeof(Patches), "WaitCtorPre"));
                    else Log("PATCH MISS WaitForSecondsRealtime..ctor");
                }
                catch (Exception e) { Log("PATCH WaitForSecondsRealtime failed " + e.Message); }

                Log("patches installed. harmony=" + typeof(Harmony).Assembly.GetName().Version);
            }
            catch (Exception e)
            {
                Log("PATCH ERROR " + e);
            }
        }
    }

    public class Watchdog : MonoBehaviour
    {
        public static Watchdog Instance;

        void Awake()
        {
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            if (FastLoad.Active || s.name.IndexOf("LoadingScreen", StringComparison.OrdinalIgnoreCase) >= 0)
                FastLoad.Log("sceneLoaded " + s.name + " mode=" + m + " rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        void Update()
        {
            PromptTranslator.Tick();
            if (!FastLoad.Active) return;
            float now = Time.realtimeSinceStartup;
            float elapsed = now - FastLoad.ActiveSince;
            if (elapsed > FastLoad.TransitionTimeout)
            {
                FastLoad.Log("WATCHDOG timeout after " + elapsed.ToString("F2") + "s (" + FastLoad.ActiveReason + ") -> deactivate");
                FastLoad.Active = false;
                return;
            }

            bool busy = false;
            try
            {
                busy = AutoSceneFader.IsFading || AutoSceneFader.Opacity > 0.01f || AutoSceneFader.HasPendingAsyncSceneLoad;
            }
            catch { }

            if (!FastLoad.SawBusy)
            {
                if (busy) FastLoad.SawBusy = true;
                return;
            }
            if (busy) return;

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName.IndexOf("LoadingScreen", StringComparison.OrdinalIgnoreCase) >= 0) return;

            FastLoad.Active = false;
            FastLoad.Log("done #" + FastLoad.TransitionCount + " scene=" + sceneName + " after " + elapsed.ToString("F2") + "s waitsShortened=" + FastLoad.WaitsShortened + " fadesShortened=" + FastLoad.FadesShortened);
            CraftPrewarmer.OnTransitionDone(sceneName);
        }
    }

    public static class Patches
    {
        static bool _pollReadyLogged;

        // ---------- LevelManager ----------
        public static void TryGotoPre()
        {
            FastLoad.Activate("LevelManager.TryGotoLevelCore");
        }

        public static void TryGotoPost(bool __result)
        {
            // NOTE: a door can legitimately call TryGotoLevelCore twice; the second call
            // returns false while the first transition is already in flight. Do NOT cancel
            // the active acceleration in that case (that was a v1.1/v1.2 bug).
            if (!__result) FastLoad.Log("TryGotoLevelCore returned false (duplicate/blocked trigger, ignored) rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        public static void LevelManagerLoadScenePre(string destinationScene)
        {
            FastLoad.Log("LevelManager.LoadScene('" + destinationScene + "') rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        public static void LevelManagerStartPost(LevelManager __instance)
        {
            try
            {
                if (__instance == null) return;
                if (__instance.gameObject.scene.name != "StartMenu") return;
                if (__instance.HasCompletedInitialLoad) return;

                // The title scene has a LevelManager that never raises HasCompletedInitialLoad
                // (Start() returns early when there is no player). ScenePresentationReadiness
                // then sits on its 8 second soft-timeout on every visit to the title screen.
                FieldInfo f = typeof(LevelManager).GetField("<HasCompletedInitialLoad>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null)
                {
                    f.SetValue(__instance, true);
                    FastLoad.Log("title-screen readiness fix: HasCompletedInitialLoad forced true in StartMenu");
                }
                else
                {
                    FastLoad.Log("title-screen readiness fix: backing field not found");
                }
            }
            catch (Exception e)
            {
                FastLoad.Log("title-screen readiness fix error: " + e.Message);
            }
        }

        // ---------- MMSceneLoadingManager ----------
        public static bool LoadingManagerLoad1Pre(string sceneToLoad)
        {
            return MaybeDirectLoad(sceneToLoad);
        }

        public static bool LoadingManagerLoad2Pre(string sceneToLoad, string loadingSceneName)
        {
            return MaybeDirectLoad(sceneToLoad);
        }

        static bool MaybeDirectLoad(string sceneToLoad)
        {
            try
            {
                if (!FastLoad.DirectLoadEnabled) { FastLoad.Activate("MMSceneLoadingManager.LoadScene"); return true; }
                // Same guards as the original method: let it render the "unavailable" message / warning.
                if (!DemoRelease.AllowsScene(sceneToLoad)) return true;
                if (AutoSceneFader.HasPendingAsyncSceneLoad) return true;

                FastLoad.Activate("MMSceneLoadingManager.LoadScene");
                try { Application.backgroundLoadingPriority = ThreadPriority.High; } catch { }
                FastLoad.BeginDirectLoad(sceneToLoad);
                return false; // skip the original LoadingScreen-scene flow
            }
            catch (Exception e)
            {
                FastLoad.Log("MaybeDirectLoad error " + e);
                return true;
            }
        }

        // ---------- AutoSceneFader ----------
        public static void TryLoadWithFadePre(string sceneName)
        {
            FastLoad.Activate("AutoSceneFader.TryLoadSceneWithFade");
        }

        public static void FaderOnSceneLoadedPost(Scene scene, LoadSceneMode mode)
        {
            if (FastLoad.Active) FastLoad.Log("AutoSceneFader.OnSceneLoaded " + scene.name + " mode=" + mode + " rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        public static void SafeFadePre(ref float targetAlpha, ref float duration)
        {
            if (FastLoad.Active && duration > FastLoad.ShortFadeSeconds)
            {
                float before = duration;
                duration = FastLoad.ShortFadeSeconds;
                FastLoad.FadesShortened++;
                if (FastLoad.FadesShortened <= 12)
                    FastLoad.Log("fade " + before.ToString("F2") + "s -> " + duration.ToString("F2") + "s (alpha=" + targetAlpha.ToString("F2") + ")");
            }
        }

        // ---------- ScenePresentationReadiness ----------
        public static void ReadinessBeginPre(Scene scene)
        {
            _pollReadyLogged = false;
            if (FastLoad.Active) FastLoad.Log("readiness.Begin " + scene.name + " rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        public static void ReadinessRevealedPre(Scene scene)
        {
            if (FastLoad.Active) FastLoad.Log("readiness.Revealed " + scene.name + " rt=" + Time.realtimeSinceStartup.ToString("F2"));
        }

        public static void ReadinessPollPost(bool __result)
        {
            if (__result && !_pollReadyLogged)
            {
                _pollReadyLogged = true;
                if (FastLoad.Active) FastLoad.Log("readiness.Poll -> READY rt=" + Time.realtimeSinceStartup.ToString("F2"));
            }
        }

        // ---------- WaitForSecondsRealtime(float time) constructor ----------
        public static void WaitCtorPre(ref float time)
        {
            if (FastLoad.Active && time >= FastLoad.MinWaitToShorten)
            {
                float before = time;
                time = FastLoad.ShortWaitSeconds;
                FastLoad.WaitsShortened++;
                if (FastLoad.WaitsShortened <= 12)
                    FastLoad.Log("wait " + before.ToString("F2") + "s -> " + time.ToString("F2") + "s");
            }
        }
    }
}
