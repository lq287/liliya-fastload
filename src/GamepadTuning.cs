using System;
using System.Reflection;
using HarmonyLib;
using MoreMountains.CorgiEngine;
using MoreMountains.Tools;
using TailSoft.ACT2D.CorgiExtension;
using TailSoft.ACT2D.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LiliyaFastLoad
{
    /// <summary>
    /// Gamepad ergonomics:
    ///  - left stick: light tilt = walk, deep tilt = run (analog threshold with hysteresis) for the player
    ///  - removes the old "double-tap left/right on the stick = run" digital binding that the stock
    ///    action-level MultiTapThenHold interaction put on the gamepad stick (keyboard double-tap run is untouched)
    /// </summary>
    public static class GamepadTuning
    {
        public const float RunOnMagnitude = 0.65f;   // tilt beyond this while walking -> start running
        public const float RunOffMagnitude = 0.35f;  // tilt below this while running -> back to walking

        static bool _wantRun;
        static int _lastErrorFrame = -1000;

        public static void Install()
        {
            try
            {
                Harmony h = new Harmony("liliya.gamepad");
                MethodInfo hi = AccessTools.Method(typeof(CharacterRun), "HandleInput");
                if (hi != null)
                    h.Patch(hi, postfix: new HarmonyMethod(typeof(GamepadTuning), nameof(HandleInputPost)));
                else FastLoad.Log("GAMEPAD PATCH MISS CharacterRun.HandleInput");

                MethodInfo init = AccessTools.Method(typeof(ACT2DInputSystemManager), "Initialization");
                if (init != null)
                    h.Patch(init, postfix: new HarmonyMethod(typeof(GamepadTuning), nameof(InputInitPost)));
                else FastLoad.Log("GAMEPAD PATCH MISS ACT2DInputSystemManager.Initialization");

                FastLoad.Log("gamepad tuning installed (stick walk/run thresholds on=" + RunOnMagnitude + " off=" + RunOffMagnitude + ")");
            }
            catch (Exception e)
            {
                FastLoad.Log("GAMEPAD PATCH ERROR " + e);
            }
        }

        // After the input manager has built its ACT2DInputActions (and loaded rebinds), drop the
        // gamepad stick bindings of the Run action. Those were digital (<Gamepad>/leftStick/left,right)
        // and inherited the action-level MultiTapThenHold interaction. Keyboard bindings stay.
        static void InputInitPost(ACT2DInputSystemManager __instance)
        {
            try
            {
                if (__instance == null || __instance.InputActions == null) return;
                InputAction run = __instance.InputActions.Player.Run;
                int before = run.bindings.Count;
                for (int i = before - 1; i >= 0; i--)
                {
                    InputBinding b = run.bindings[i];
                    string path = b.path ?? "";
                    if (path.IndexOf("leftStick", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        run.ChangeBinding(i).Erase();
                    }
                }
                FastLoad.Log("gamepad: removed digital stick-run bindings, Player.Run bindings " + before + " -> " + run.bindings.Count);
            }
            catch (Exception e)
            {
                FastLoad.Log("gamepad strip error " + e);
            }
        }

        static void HandleInputPost(CharacterRun __instance)
        {
            try
            {
                if (__instance == null) return;
                Character ch = __instance.GetComponent<Character>();
                if (ch == null) return;
                if (ch.CharacterType != Character.CharacterTypes.Player) return;
                InputManager im = ch.LinkedInputManager;
                if (im == null) return;

                // ActiveDevice itself polls the current input device (stick tilt > 0.5 switches to Gamepad).
                bool gamepadActive = ACT2DKeybindRuntime.ActiveDevice == KeybindDeviceScope.Gamepad;
                if (!gamepadActive)
                {
                    if (_wantRun)
                    {
                        _wantRun = false;
                        ReleaseRun(__instance, im);
                    }
                    return;
                }

                float mag = Mathf.Abs(im.PrimaryMovement.x);
                bool wantRun = _wantRun ? mag > RunOffMagnitude : mag >= RunOnMagnitude;
                _wantRun = wantRun;

                MMInput.IMButton runButton = im.RunButton;
                if (runButton == null) return;

                if (wantRun)
                {
                    if (runButton.State.CurrentState == MMInput.ButtonStates.Off)
                        runButton.State.ChangeState(MMInput.ButtonStates.ButtonPressed);
                }
                else
                {
                    MMInput.ButtonStates st = runButton.State.CurrentState;
                    if (st == MMInput.ButtonStates.ButtonPressed || st == MMInput.ButtonStates.ButtonDown)
                        ReleaseRun(__instance, im);
                }
            }
            catch (Exception e)
            {
                if (Time.frameCount - _lastErrorFrame > 300)
                {
                    _lastErrorFrame = Time.frameCount;
                    FastLoad.Log("gamepad HandleInputPost error: " + e);
                }
            }
        }

        static void ReleaseRun(CharacterRun run, InputManager im)
        {
            MMInput.IMButton btn = im.RunButton;
            if (btn != null)
            {
                MMInput.ButtonStates st = btn.State.CurrentState;
                if (st == MMInput.ButtonStates.ButtonPressed || st == MMInput.ButtonStates.ButtonDown)
                    btn.State.ChangeState(MMInput.ButtonStates.ButtonUp);
            }
            run.RunStop();
        }
    }
}
