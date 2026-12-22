using UnityEngine;
using UnityEngine.UI;

namespace AtchmoMod
{
    /// <summary>
    /// Finds the game's built-in bottom debug input field ("Enter text...") and hides it by default.
    /// The patcher still enables VRDebug so the game keeps registering its debug command handler
    /// (used by the mod's play/enter commands); only the visible field GameObject is toggled.
    /// </summary>
    internal static class BottomConsole
    {
        private static GameObject _fieldObject;
        private static float _nextScan;
        private static bool _logged;
        private static bool _errLogged;

        public static void Update()
        {
            if (!Hud.IsTypingInInputField() && !VideoMenu.IsOpen && !DesktopMenu.IsOpen && Input.GetKeyDown(KeyCode.F10))
            {
                bool next = !(Plugin.Cfg.ShowDebugConsole != null && Plugin.Cfg.ShowDebugConsole.Value);
                SetVisible(next);
                Plugin.Log.LogInfo("[Console] bottom debug field " + (next ? "ON" : "OFF"));
            }

            bool show = Plugin.Cfg != null && Plugin.Cfg.ShowDebugConsole != null && Plugin.Cfg.ShowDebugConsole.Value;
            if (_fieldObject == null)
            {
                if (Time.unscaledTime < _nextScan)
                {
                    return;
                }

                _nextScan = Time.unscaledTime + 0.25f;
                _fieldObject = FindFieldObject();
                if (_fieldObject == null)
                {
                    return;
                }

                if (!_logged)
                {
                    _logged = true;
                    Plugin.Log.LogInfo("[Console] found game debug field '" + _fieldObject.name + "' (default " + (show ? "shown" : "hidden") + ")");
                }
            }

            try
            {
                if (_fieldObject != null && _fieldObject.activeSelf != show)
                {
                    _fieldObject.SetActive(show);
                }
            }
            catch (System.Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Console] failed to toggle debug field: " + e.Message);
                }
            }
        }

        public static void SetVisible(bool show)
        {
            if (Plugin.Cfg == null || Plugin.Cfg.ShowDebugConsole == null)
            {
                return;
            }

            Plugin.Cfg.ShowDebugConsole.Value = show;
            Plugin.Cfg.Save();
            if (_fieldObject != null)
            {
                try
                {
                    _fieldObject.SetActive(show);
                }
                catch
                {
                }
            }
        }

        private static GameObject FindFieldObject()
        {
            try
            {
                // The prefab root is called "DebugField" (usually "DebugField(Clone)" at runtime) and has a child InputField.
                foreach (InputField field in Resources.FindObjectsOfTypeAll<InputField>())
                {
                    if (field == null || field.gameObject == null)
                    {
                        continue;
                    }

                    Transform t = field.transform;
                    while (t != null)
                    {
                        if (t.name != null && t.name.IndexOf("DebugField", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return t.gameObject;
                        }

                        t = t.parent;
                    }
                }

                foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (go == null || !go.scene.IsValid())
                    {
                        continue;
                    }

                    if (go.name != null && go.name.IndexOf("DebugField", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return go;
                    }
                }
            }
            catch (System.Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Console] debug field scan failed: " + e.Message);
                }
            }

            return null;
        }
    }
}
