using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AtchmoMod
{
    /// <summary>Small bottom-right FPS counter overlay. Toggle with F9, the F8 panel or the config file.</summary>
    internal static class FpsOverlay
    {
        private static GameObject _canvasGo;
        private static GameObject _cardGo;
        private static TextMeshProUGUI _text;
        private static float _frames;
        private static float _elapsed;
        private static int _shownFps = -1;
        private static bool _errLogged;

        public static void Update()
        {
            if (!Hud.IsTypingInInputField() && !VideoMenu.IsOpen && !DesktopMenu.IsOpen && Input.GetKeyDown(KeyCode.F9))
            {
                Plugin.Cfg.ShowFps.Value = !Plugin.Cfg.ShowFps.Value;
                Plugin.Cfg.Save();
                Plugin.Log.LogInfo("[Fps] overlay " + (Plugin.Cfg.ShowFps.Value ? "ON" : "OFF"));
            }

            bool show = Plugin.Cfg != null && Plugin.Cfg.ShowFps != null && Plugin.Cfg.ShowFps.Value;
            if (!show)
            {
                if (_canvasGo != null && _canvasGo.activeSelf)
                {
                    _canvasGo.SetActive(false);
                }

                _frames = 0f;
                _elapsed = 0f;
                _shownFps = -1;
                return;
            }

            if (!EnsureCreated())
            {
                return;
            }

            try
            {
                if (!_canvasGo.activeSelf)
                {
                    _canvasGo.SetActive(true);
                }

                float dt = Time.unscaledDeltaTime;
                if (dt > 0f && dt < 1f)
                {
                    _frames += 1f;
                    _elapsed += dt;
                }

                if (_elapsed >= 0.25f)
                {
                    int fps = Mathf.Max(0, Mathf.RoundToInt(_frames / _elapsed));
                    _frames = 0f;
                    _elapsed = 0f;
                    if (fps != _shownFps)
                    {
                        _shownFps = fps;
                        _text.text = fps.ToString() + " FPS";
                    }
                }

                TMP_FontAsset font = Loc.Font;
                if (_text.font != font)
                {
                    _text.font = font;
                }
            }
            catch (System.Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Fps] overlay update failed: " + e.Message);
                }
            }
        }

        private static bool EnsureCreated()
        {
            if (_canvasGo != null)
            {
                return true;
            }

            if (RuntimeBehaviour.Instance == null)
            {
                return false;
            }

            try
            {
                float scale = 1f;
                try
                {
                    scale = Mathf.Clamp(Plugin.Cfg.HudScale.Value, 0.75f, 2.0f);
                }
                catch
                {
                }

                _canvasGo = new GameObject("AtchmoMod.FpsOverlay", typeof(RectTransform));
                Object.DontDestroyOnLoad(_canvasGo);
                var canvas = _canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30200;
                var scaler = _canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = scale;

                _cardGo = new GameObject("FpsCard", typeof(RectTransform));
                _cardGo.transform.SetParent(_canvasGo.transform, false);
                RectTransform card = _cardGo.GetComponent<RectTransform>();
                card.anchorMin = new Vector2(1f, 0f);
                card.anchorMax = new Vector2(1f, 0f);
                card.pivot = new Vector2(1f, 0f);
                card.anchoredPosition = new Vector2(-14f, 14f);
                card.sizeDelta = new Vector2(88f, 28f);

                Image bg = UiKit.MakeSliced(_cardGo.transform, "Bg", UiKit.PillSprite, new Color(0.050f, 0.066f, 0.102f, 0.82f));
                UiKit.Stretch(bg.rectTransform);

                _text = UiKit.MakeText(_cardGo.transform, "Text", 13f, new Color(0.93f, 0.96f, 1f, 1f), TextAlignmentOptions.Center);
                UiKit.Stretch(_text.rectTransform);
                _text.text = "-- FPS";
                _text.characterSpacing = 0.4f;

                return true;
            }
            catch (System.Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Fps] overlay creation failed: " + e);
                }

                _canvasGo = null;
                return false;
            }
        }
    }
}
