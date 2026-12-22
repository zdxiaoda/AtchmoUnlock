using System;
using System.Reflection;
using UnityEngine;

namespace AtchmoMod
{
    /// <summary>
    /// Controls the runtime hook injected by the preloader patcher into UserClient.LiveCameraSetting.ChangeCamera.
    /// That hook makes the game ignore its stage-camera preset hotkeys (12345678 / qwertyui / asdfghjk / zxcvbnm,
    /// which include W/A/S/D) while a mod camera, orbit/follow mode or mod menu owns the keyboard.
    /// </summary>
    internal static class GameHooks
    {
        private static FieldInfo _blockField;
        private static bool _resolved;
        private static bool _set;
        private static bool _lastBlocked;
        private static string _lastOwner;

        public static void Sync()
        {
            if (!_resolved)
            {
                _resolved = true;
                try
                {
                    Type t = Type.GetType("AtchmoUnlock.Hook, Assembly-CSharp");
                    if (t == null)
                    {
                        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                        {
                            t = asm.GetType("AtchmoUnlock.Hook", false);
                            if (t != null)
                            {
                                break;
                            }
                        }
                    }

                    _blockField = t?.GetField("BlockCameraSwitch", BindingFlags.Public | BindingFlags.Static);
                    if (_blockField == null)
                    {
                        Plugin.Log.LogWarning("[Patch] AtchmoUnlock.Hook.BlockCameraSwitch not found; game camera hotkey suppression unavailable");
                    }
                    else
                    {
                        Plugin.Log.LogInfo("[Patch] camera hotkey hook resolved (stage camera switch is suppressed while FreeCam/Follow or a mod menu is active)");
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("[Patch] camera hotkey hook resolve failed: " + e.Message);
                }
            }

            if (_blockField == null)
            {
                return;
            }

            string owner = null;
            if (FreeCam.Active)
            {
                owner = FreeCam.FollowMode ? "semi-follow camera" : (FreeCam.OrbitMode ? "orbit camera" : "free camera");
            }
            else if (VideoMenu.IsOpen)
            {
                owner = "video settings";
            }
            else if (DesktopMenu.IsOpen)
            {
                owner = "desktop menu";
            }
            else if (Hud.IsTypingInInputField())
            {
                owner = "text input";
            }

            bool blocked = owner != null;
            if (_set && blocked == _lastBlocked && owner == _lastOwner)
            {
                return;
            }

            try
            {
                bool wasBlocked = _set && _lastBlocked;
                _blockField.SetValue(null, blocked);
                _set = true;
                _lastBlocked = blocked;
                _lastOwner = owner;
                if (blocked)
                {
                    Plugin.Log.LogInfo("[Patch] game stage-camera hotkeys suppressed (" + owner + " active)");
                }
                else if (wasBlocked)
                {
                    Plugin.Log.LogInfo("[Patch] game stage-camera hotkeys restored");
                }
            }
            catch (Exception e)
            {
                if (!_set)
                {
                    _set = true;
                    Plugin.Log.LogWarning("[Patch] could not update camera hotkey hook: " + e.Message);
                }
            }
        }
    }
}
