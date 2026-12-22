using System;
using System.Collections;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.UI;

namespace AtchmoMod
{
    /// <summary>Saves a PNG of the game's current back buffer into BepInEx\screenshots\.</summary>
    internal static class ScreenshotService
    {
        private static GameObject _backdrop;

        /// <summary>Debug helper: paints a solid black overlay behind the mod UI so screenshots contain only mod UI.</summary>
        public static void SetUiBackdrop(bool on)
        {
            try
            {
                if (on && _backdrop == null)
                {
                    _backdrop = new GameObject("AtchmoMod.UiBackdrop", typeof(RectTransform));
                    UnityEngine.Object.DontDestroyOnLoad(_backdrop);
                    var canvas = _backdrop.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 25000;
                    var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
                    img.transform.SetParent(_backdrop.transform, false);
                    img.color = Color.black;
                    img.raycastTarget = false;
                    RectTransform rt = img.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }

                if (_backdrop != null)
                {
                    _backdrop.SetActive(on);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Shot] backdrop toggle failed: " + e.Message);
            }
        }

        public static void Capture(string fileName)
        {
            RuntimeBehaviour rb = RuntimeBehaviour.Instance;
            if (rb == null)
            {
                Plugin.Log.LogWarning("[Shot] runtime helper not ready");
                return;
            }

            if (string.IsNullOrEmpty(fileName))
            {
                fileName = "shot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            }

            if (!fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                fileName += ".png";
            }

            foreach (char c in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(c, '_');
            }

            string dir = Path.Combine(Paths.BepInExRootPath, "screenshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, fileName);
            rb.StartCoroutine(CaptureRoutine(path));
        }

        private static IEnumerator CaptureRoutine(string path)
        {
            yield return new WaitForEndOfFrame();
            try
            {
                Texture2D tex = null;
                string firstError = null;
                try
                {
                    tex = ScreenCapture.CaptureScreenshotAsTexture();
                }
                catch (Exception e)
                {
                    firstError = e.Message;
                }

                if (tex == null)
                {
                    tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                    tex.Apply();
                }

                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.Destroy(tex);
                File.WriteAllBytes(path, png);
                Plugin.Log.LogInfo($"[Shot] saved {path} ({Screen.width}x{Screen.height}, {png.Length} bytes)" + (firstError != null ? " (fallback: " + firstError + ")" : ""));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[Shot] failed: " + e);
            }
        }
    }
}
