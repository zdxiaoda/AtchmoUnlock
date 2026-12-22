using System;
using System.Collections;
using System.IO;
using BepInEx;
using UnityEngine;

namespace AtchmoMod
{
    /// <summary>Saves a PNG of the game's current back buffer into BepInEx\screenshots\.</summary>
    internal static class ScreenshotService
    {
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
