using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AtchmoMod
{
    /// <summary>
    /// In-game video / graphics settings panel. Works in the lobby and inside a live.
    /// Open/close with F8 (or the gfx / video command). Up/Down or W/S select a row;
    /// Left/Right or A/D, Enter/Space or mouse click / right-click change its value.
    /// </summary>
    internal static class VideoMenu
    {
        private sealed class Row
        {
            public VideoRow Id;
            public RectTransform Rect;
            public Image Bg;
            public Image Accent;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Value;
        }

        private const float PanelW = 550f;
        private const float RowH = 36f;
        private const float RowGap = 5f;
        private const float PadX = 22f;
        private const float TopPad = 18f;
        private const float HeaderH = 52f;
        private const float FooterH = 22f;
        private const float BottomPad = 14f;

        private static readonly VideoRow[] RowOrder =
        {
            VideoRow.Upscaler, VideoRow.Quality, VideoRow.Sharpness, VideoRow.Msaa, VideoRow.Shadows,
            VideoRow.Textures, VideoRow.Anisotropic, VideoRow.Lod, VideoRow.CameraAA, VideoRow.VSync, VideoRow.FrameLimit,
            VideoRow.ShowFps, VideoRow.DebugConsole, VideoRow.Language
        };

        public static bool IsOpen { get; private set; }

        private static GameObject _canvasGo;
        private static GameObject _menuRoot;
        private static RectTransform _panelRect;
        private static TextMeshProUGUI _title;
        private static TextMeshProUGUI _subtitle;
        private static TextMeshProUGUI _footer;
        private static readonly List<Row> _rows = new List<Row>();
        private static int _selected;
        private static int _hovered = -1;
        private static CursorLockMode _savedLock;
        private static bool _savedVisible;
        private static bool _hasSavedCursor;
        private static bool _errLogged;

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

                _canvasGo = new GameObject("AtchmoMod.VideoMenu", typeof(RectTransform));
                UnityEngine.Object.DontDestroyOnLoad(_canvasGo);
                var canvas = _canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30600;
                var scaler = _canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = scale;
                _canvasGo.AddComponent<GraphicRaycaster>();

                _menuRoot = new GameObject("VideoMenuRoot", typeof(RectTransform));
                _menuRoot.transform.SetParent(_canvasGo.transform, false);
                RectTransform rootRt = _menuRoot.GetComponent<RectTransform>();
                UiKit.Stretch(rootRt);

                Image dim = UiKit.MakeSliced(_menuRoot.transform, "Dim", UiKit.PanelSprite, new Color(0f, 0f, 0f, 0.55f), true);
                UiKit.Stretch(dim.rectTransform);
                dim.type = Image.Type.Simple;

                const float rowsTop = TopPad + HeaderH - 2f;
                float panelH = rowsTop + RowOrder.Length * RowH + (RowOrder.Length - 1) * RowGap + 12f + FooterH + BottomPad;

                RectTransform shadow = UiKit.MakeSliced(_menuRoot.transform, "Shadow", UiKit.ShadowSprite, UiKit.ColShadow).rectTransform;
                CenterRect(shadow, PanelW + 26f, panelH + 26f, 0f, -6f);

                Image panel = UiKit.MakeSliced(_menuRoot.transform, "Panel", UiKit.PanelSprite, UiKit.ColPanel);
                _panelRect = panel.rectTransform;
                CenterRect(_panelRect, PanelW, panelH, 0f, 0f);

                RectTransform outline = UiKit.MakeSliced(_menuRoot.transform, "Outline", UiKit.OutlineSprite, UiKit.ColOutline).rectTransform;
                CenterRect(outline, PanelW, panelH, 0f, 0f);

                _title = UiKit.MakeText(_panelRect, "Title", 19f, new Color(0.97f, 0.98f, 0.99f, 1f), TextAlignmentOptions.TopLeft);
                _title.text = "<b>VIDEO SETTINGS</b>";
                _title.characterSpacing = 0.6f;
                UiKit.TopLeft(_title.rectTransform, PadX, TopPad - 2f, 320f, 26f);

                _subtitle = UiKit.MakeText(_panelRect, "Subtitle", 11.5f, UiKit.ColDim, TextAlignmentOptions.TopRight);
                _subtitle.text = "FSR 1.0 (URP)";
                UiKit.TopRight(_subtitle.rectTransform, PadX, TopPad + 5f, 240f, 18f);

                Image div = UiKit.MakeSliced(_panelRect, "Divider", UiKit.RowSprite, UiKit.ColDivider);
                RectTransform divRt = div.rectTransform;
                divRt.anchorMin = new Vector2(0f, 1f);
                divRt.anchorMax = new Vector2(1f, 1f);
                divRt.pivot = new Vector2(0.5f, 1f);
                divRt.anchoredPosition = new Vector2(0f, -(TopPad + HeaderH - 12f));
                divRt.sizeDelta = new Vector2(-2f * PadX, 2f);
                div.type = Image.Type.Sliced;

                for (int i = 0; i < RowOrder.Length; i++)
                {
                    var r = new Row { Id = RowOrder[i] };
                    Image bg = UiKit.MakeSliced(_panelRect, "Row_" + r.Id, UiKit.RowSprite, UiKit.RowNormal);
                    r.Bg = bg;
                    r.Rect = bg.rectTransform;
                    r.Rect.anchorMin = new Vector2(0f, 1f);
                    r.Rect.anchorMax = new Vector2(0f, 1f);
                    r.Rect.pivot = new Vector2(0f, 1f);
                    r.Rect.anchoredPosition = new Vector2(PadX, -(rowsTop + i * (RowH + RowGap)));
                    r.Rect.sizeDelta = new Vector2(PanelW - 2f * PadX, RowH);

                    r.Accent = UiKit.MakeSliced(r.Rect, "Accent", UiKit.RowSprite, UiKit.ColAccent);
                    r.Accent.rectTransform.anchorMin = new Vector2(0f, 0f);
                    r.Accent.rectTransform.anchorMax = new Vector2(0f, 1f);
                    r.Accent.rectTransform.pivot = new Vector2(0f, 0.5f);
                    r.Accent.rectTransform.offsetMin = new Vector2(7f, 9f);
                    r.Accent.rectTransform.offsetMax = new Vector2(10f, -9f);
                    r.Accent.enabled = false;

                    r.Label = UiKit.MakeText(r.Rect, "Label", 14f, UiKit.ColText, TextAlignmentOptions.Left);
                    UiKit.Stretch(r.Label.rectTransform, 20f, 0f, 190f, 0f);
                    r.Label.alignment = TextAlignmentOptions.Left;

                    r.Value = UiKit.MakeText(r.Rect, "Value", 13.5f, UiKit.ColDim, TextAlignmentOptions.Right);
                    UiKit.Stretch(r.Value.rectTransform, 240f, 0f, 14f, 0f);
                    r.Value.alignment = TextAlignmentOptions.Right;

                    _rows.Add(r);
                }

                _footer = UiKit.MakeText(_panelRect, "Footer", 11.5f, new Color(0.50f, 0.56f, 0.64f, 1f), TextAlignmentOptions.Bottom);
                _footer.text = "Up/Down select    Left/Right change    Enter cycle    F8 / Esc close    (changes apply immediately and are saved)";
                _footer.rectTransform.anchorMin = new Vector2(0f, 0f);
                _footer.rectTransform.anchorMax = new Vector2(1f, 0f);
                _footer.rectTransform.pivot = new Vector2(0.5f, 0f);
                _footer.rectTransform.anchoredPosition = new Vector2(0f, BottomPad - 4f);
                _footer.rectTransform.sizeDelta = new Vector2(-2f * PadX, FooterH);

                _menuRoot.SetActive(false);
                return true;
            }
            catch (Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[VideoMenu] creation failed: " + e);
                }

                _canvasGo = null;
                return false;
            }
        }

        private static void CenterRect(RectTransform rt, float w, float h, float x, float y)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void Update()
        {
            if (!EnsureCreated())
            {
                return;
            }

            try
            {
                bool typing = Hud.IsTypingInInputField();
                if (!typing && Input.GetKeyDown(KeyCode.F8))
                {
                    if (IsOpen)
                    {
                        Close();
                    }
                    else
                    {
                        Open();
                    }
                }

                if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
                {
                    Close();
                    return;
                }

                if (!IsOpen)
                {
                    if (_canvasGo.activeSelf)
                    {
                        _canvasGo.SetActive(false);
                    }

                    return;
                }

                if (!_canvasGo.activeSelf)
                {
                    _canvasGo.SetActive(true);
                }

                RefreshRows();

                _hovered = -1;
                Vector2 mouse = Input.mousePosition;
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(_rows[i].Rect, mouse, null))
                    {
                        _hovered = i;
                        break;
                    }
                }

                if (_hovered >= 0 && Input.GetMouseButtonDown(0))
                {
                    _selected = _hovered;
                    VideoSettings.Step(_rows[_selected].Id, 1);
                    return;
                }

                if (_hovered >= 0 && Input.GetMouseButtonDown(1))
                {
                    _selected = _hovered;
                    VideoSettings.Step(_rows[_selected].Id, -1);
                    return;
                }

                if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
                {
                    _selected = (_selected + 1) % _rows.Count;
                }
                else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
                {
                    _selected = (_selected - 1 + _rows.Count) % _rows.Count;
                }
                else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.Return) ||
                         Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                {
                    VideoSettings.Step(_rows[_selected].Id, 1);
                }
                else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
                {
                    VideoSettings.Step(_rows[_selected].Id, -1);
                }

                RefreshVisuals();
            }
            catch (Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[VideoMenu] update failed: " + e);
                }
            }
        }

        private static void RefreshRows()
        {
            TMP_FontAsset font = Loc.Font;
            _title.font = font;
            _subtitle.font = font;
            _footer.font = font;
            _title.text = Loc.T("<b>视频 / 画质设置</b>", "<b>VIDEO SETTINGS</b>");
            _footer.text = Loc.T("↑/↓ 选择    ←/→ 调整    Enter 切换    F8 / Esc 关闭    （即时生效并自动保存）",
                "Up/Down select    Left/Right change    Enter cycle    F8 / Esc close    (changes apply immediately and are saved)");

            if (VideoSettings.Ready)
            {
                _subtitle.text = VideoSettings.StatusTextDisplay();
            }

            foreach (Row r in _rows)
            {
                r.Label.font = font;
                r.Value.font = font;
                r.Label.text = VideoSettings.GetRowLabelDisplay(r.Id);
                string value = VideoSettings.GetRowValueDisplay(r.Id, out bool active);
                r.Value.text = value;
                r.Value.color = active ? UiKit.ColAccent : UiKit.ColDim;
            }
        }

        private static void RefreshVisuals()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                bool sel = i == _selected;
                bool hov = i == _hovered;
                r.Bg.color = hov ? UiKit.RowHover : (sel ? UiKit.RowSelected : UiKit.RowNormal);
                r.Accent.enabled = sel || hov;
                r.Label.color = (sel || hov) ? new Color(1f, 1f, 1f, 1f) : UiKit.ColText;
            }
        }

        public static void Open()
        {
            if (IsOpen || !EnsureCreated())
            {
                return;
            }

            if (DesktopMenu.IsOpen)
            {
                DesktopMenu.Close();
            }

            IsOpen = true;
            _savedLock = Cursor.lockState;
            _savedVisible = Cursor.visible;
            _hasSavedCursor = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _selected = 0;
            _hovered = -1;
            _canvasGo.SetActive(true);
            _menuRoot.SetActive(true);
            RefreshRows();
            RefreshVisuals();
            Plugin.Log.LogInfo("[VideoMenu] opened");
        }

        public static void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            _hovered = -1;
            if (_menuRoot != null)
            {
                _menuRoot.SetActive(false);
            }

            if (_hasSavedCursor)
            {
                _hasSavedCursor = false;
                Cursor.lockState = _savedLock;
                Cursor.visible = _savedVisible;
            }

            Plugin.Log.LogInfo("[VideoMenu] closed");
        }

        public static void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public static void SelectRow(VideoRow row)
        {
            int idx = Array.IndexOf(RowOrder, row);
            if (idx >= 0)
            {
                _selected = idx;
            }
        }
    }
}
