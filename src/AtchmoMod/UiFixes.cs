using System;
using UnityEngine;
using UnityEngine.UI;

namespace AtchmoMod
{
    /// <summary>
    /// Desktop-mode UI corrections.
    ///
    /// The entrance "PopupCanvas" is the parent of the archive-live detail dialog (LiveWindow), the information
    /// window and the settings window. In the original VR flow it is a WorldSpace canvas that the VR rig positions
    /// and scales (live scale ~0.0 when no headset/rig drives it), so in desktop "Single" mode the detail dialog is
    /// invisible / zero-sized and its Play button can never be clicked. We convert it into a regular full-screen
    /// ScreenSpaceOverlay canvas above the entrance UI, with a CanvasScaler that fits its 1100x800 design size.
    /// </summary>
    internal static class UiFixes
    {
        private static int _fixedPopupId;
        private static Canvas _popupCanvas;
        private static float _nextScan;
        private static bool _popupOpen;

        /// <summary>True while one of the entrance popup windows (live detail / info / settings) is open.</summary>
        public static bool EntrancePopupOpen => _popupOpen;
        private const int _popupOrder = 20;
        private static bool _warned;

        public static void Tick()
        {
            if (Time.unscaledTime < _nextScan)
            {
                return;
            }

            _nextScan = Time.unscaledTime + 0.5f;
            try
            {
                foreach (Canvas c in Resources.FindObjectsOfTypeAll<Canvas>())
                {
                    if (c == null || c.name != "PopupCanvas" || !c.gameObject.scene.IsValid() || !c.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    if (c.renderMode == RenderMode.ScreenSpaceOverlay && c.GetInstanceID() == _fixedPopupId)
                    {
                        continue;
                    }

                    string path = Diag.PathOf(c.transform);
                    if (path.IndexOf("Audience_AtchmoEntranceScene", StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }

                    FixPopupCanvas(c, path);
                }

                // Track whether a popup window is currently visible (so the HUD card can hide while reading it).
                bool open = false;
                if (_popupCanvas != null)
                {
                    foreach (Transform ch in _popupCanvas.transform)
                    {
                        if (ch != null && ch.gameObject.activeSelf)
                        {
                            open = true;
                            break;
                        }
                    }
                }

                _popupOpen = open;
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    Plugin.Log.LogWarning("[Ui] PopupCanvas tick failed: " + e.Message);
                }
            }
        }

        private static void FixPopupCanvas(Canvas c, string path)
        {
            try
            {
                float oldScale = c.transform.lossyScale.x;
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.worldCamera = null;
                c.planeDistance = 100f;
                c.sortingOrder = _popupOrder;
                c.enabled = true;

                CanvasScaler scaler = c.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    // The dialog prefabs are laid out for a 1100x800 canvas; scale that to the window.
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1100f, 976f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 1f;
                }

                foreach (MonoBehaviour mb in c.GetComponents<MonoBehaviour>())
                {
                    if (mb != null && mb.GetType().Name.IndexOf("TrackedDeviceGraphicRaycaster", StringComparison.Ordinal) >= 0)
                    {
                        mb.enabled = false;
                    }
                }

                GraphicRaycaster gr = c.GetComponent<GraphicRaycaster>();
                if (gr == null)
                {
                    gr = c.gameObject.AddComponent<GraphicRaycaster>();
                }

                gr.enabled = true;
                _fixedPopupId = c.GetInstanceID();
                _popupCanvas = c;
                Plugin.Log.LogInfo($"[Ui] '{path}' (scale was {oldScale:F2}) -> ScreenSpaceOverlay, order {c.sortingOrder}, scaler ref 1100x976 (match height): live detail dialog is now visible and clickable.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Ui] PopupCanvas fix failed: " + e);
            }
        }
    }
}
