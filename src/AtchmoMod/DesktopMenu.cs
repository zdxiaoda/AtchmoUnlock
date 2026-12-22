using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;
using UserClient;

namespace AtchmoMod
{
    /// <summary>
    /// Desktop in-live menu, operable with mouse and keyboard (the game's own in-live menu is a VR world-space
    /// HUD driven by VR controllers and never initialised in desktop mode).
    ///
    /// Open/close with Esc or Tab (or the MENU pill in the top-right corner).
    /// Inside: Up/Down or W/S move the selection, Enter/Space activates, mouse hover + click works as well.
    /// Actions drive the game's own managers (timeline pause, archive chapters via AudienceArchivePlayManager
    /// + NetLive.PlaySection, exit via MenuUIManager.LiveExitAction) and the mod's own functions.
    /// </summary>
    internal static class DesktopMenu
    {
        private sealed class Row
        {
            public string Id;
            public RectTransform Rect;
            public Image Bg;
            public Image Accent;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Value;
            public bool Enabled = true;
            public bool Danger;
        }

        private const float PanelW = 470f;
        private const float RowH = 44f;
        private const float RowGap = 8f;
        private const float PadX = 22f;
        private const float TopPad = 18f;
        private const float HeaderH = 52f;
        private const float BottomPad = 16f;
        private const float FooterH = 20f;

        public static bool IsOpen { get; private set; }
        public static bool ShowPaused => _showPaused;

        private static GameObject _canvasGo;
        private static CanvasScaler _scaler;
        private static GameObject _menuRoot;
        private static RectTransform _panelRect;
        private static RectTransform _shadowRect;
        private static RectTransform _outlineRect;
        private static TextMeshProUGUI _title;
        private static TextMeshProUGUI _subtitle;
        private static TextMeshProUGUI _footer;
        private static RectTransform _dividerRect;
        private static readonly List<Row> _rows = new List<Row>();
        private static RectTransform _pillRect;
        private static Image _pillBg;
        private static TextMeshProUGUI _pillText;

        private static int _selected;
        private static int _hovered = -1;
        private static int _lastSession = -1;
        private static bool _showPaused;
        private static bool _pillHover;
        private static bool _cursorSaved;
        private static CursorLockMode _savedLock;
        private static bool _savedVisible;
        private static bool _errLogged;
        private static bool _fontLogged;

        private static readonly string[] RowOrder = { "resume", "freecam", "follow", "pause", "prev", "next", "video", "exit" };

        // ------------------------------------------------------------------------------------
        // Creation
        // ------------------------------------------------------------------------------------
        private static TextMeshProUGUI MakeText(Transform parent, string name, float size, Color color, TextAlignmentOptions align)
        {
            TextMeshProUGUI t = UiKit.MakeText(parent, name, size, color, align);
            try
            {
                t.font = Loc.Font;
            }
            catch
            {
            }

            if (!_fontLogged)
            {
                _fontLogged = true;
                Plugin.Log.LogInfo("[Menu] TMP font = " + (t.font == null ? "null" : t.font.name));
            }

            return t;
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

                _canvasGo = new GameObject("AtchmoMod.Menu", typeof(RectTransform));
                UnityEngine.Object.DontDestroyOnLoad(_canvasGo);
                var canvas = _canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30500;
                _scaler = _canvasGo.AddComponent<CanvasScaler>();
                _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                _scaler.scaleFactor = scale;
                _canvasGo.AddComponent<GraphicRaycaster>(); // the dimmer blocks clicks reaching the game UI underneath

                // ---------------- MENU (dim + panel) ----------------
                _menuRoot = new GameObject("MenuRoot", typeof(RectTransform));
                _menuRoot.transform.SetParent(_canvasGo.transform, false);
                RectTransform rootRt = _menuRoot.GetComponent<RectTransform>();
                UiKit.Stretch(rootRt);

                Image dim = UiKit.MakeSliced(_menuRoot.transform, "Dim", UiKit.PanelSprite, new Color(0f, 0f, 0f, 0.52f), true);
                UiKit.Stretch(dim.rectTransform);
                dim.type = Image.Type.Simple;

                const float rowsTop = TopPad + HeaderH - 2f;
                float panelH = rowsTop + RowOrder.Length * RowH + (RowOrder.Length - 1) * RowGap + 14f + FooterH + BottomPad;

                _shadowRect = UiKit.MakeSliced(_menuRoot.transform, "Shadow", UiKit.ShadowSprite, UiKit.ColShadow).rectTransform;
                CenterRect(_shadowRect, PanelW + 26f, panelH + 26f, 0f, -6f);

                Image panel = UiKit.MakeSliced(_menuRoot.transform, "Panel", UiKit.PanelSprite, UiKit.ColPanel);
                _panelRect = panel.rectTransform;
                CenterRect(_panelRect, PanelW, panelH, 0f, 0f);

                _outlineRect = UiKit.MakeSliced(_menuRoot.transform, "Outline", UiKit.OutlineSprite, UiKit.ColOutline).rectTransform;
                CenterRect(_outlineRect, PanelW, panelH, 0f, 0f);

                // Title / subtitle
                _title = MakeText(_panelRect, "Title", 19f, new Color(0.97f, 0.98f, 0.99f, 1f), TextAlignmentOptions.TopLeft);
                _title.text = "<b>MENU</b>";
                _title.characterSpacing = 0.6f;
                UiKit.TopLeft(_title.rectTransform, PadX, TopPad - 2f, 240f, 26f);

                _subtitle = MakeText(_panelRect, "Subtitle", 12f, UiKit.ColDim, TextAlignmentOptions.TopRight);
                UiKit.TopRight(_subtitle.rectTransform, PadX, TopPad + 4f, 240f, 18f);

                Image div = UiKit.MakeSliced(_panelRect, "Divider", UiKit.RowSprite, UiKit.ColDivider);
                _dividerRect = div.rectTransform;
                _dividerRect.anchorMin = new Vector2(0f, 1f);
                _dividerRect.anchorMax = new Vector2(1f, 1f);
                _dividerRect.pivot = new Vector2(0.5f, 1f);
                _dividerRect.anchoredPosition = new Vector2(0f, -(TopPad + HeaderH - 12f));
                _dividerRect.sizeDelta = new Vector2(-2f * PadX, 2f);
                div.type = Image.Type.Sliced;

                // Rows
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
                    r.Accent.rectTransform.offsetMin = new Vector2(7f, 12f);
                    r.Accent.rectTransform.offsetMax = new Vector2(10f, -12f);
                    r.Accent.enabled = false;

                    r.Label = MakeText(r.Rect, "Label", 14.5f, UiKit.ColText, TextAlignmentOptions.Left);
                    UiKit.Stretch(r.Label.rectTransform, 20f, 0f, 150f, 0f);
                    r.Label.alignment = TextAlignmentOptions.Left;

                    r.Value = MakeText(r.Rect, "Value", 13f, UiKit.ColDim, TextAlignmentOptions.Right);
                    UiKit.Stretch(r.Value.rectTransform, 220f, 0f, 14f, 0f);
                    r.Value.alignment = TextAlignmentOptions.Right;

                    _rows.Add(r);
                }

                _footer = MakeText(_panelRect, "Footer", 11.5f, new Color(0.50f, 0.56f, 0.64f, 1f), TextAlignmentOptions.Bottom);
                _footer.text = "Up / Down  select     Enter  confirm     Esc  close     or use the mouse";
                _footer.rectTransform.anchorMin = new Vector2(0f, 0f);
                _footer.rectTransform.anchorMax = new Vector2(1f, 0f);
                _footer.rectTransform.pivot = new Vector2(0.5f, 0f);
                _footer.rectTransform.anchoredPosition = new Vector2(0f, BottomPad - 4f);
                _footer.rectTransform.sizeDelta = new Vector2(-2f * PadX, FooterH);

                // ---------------- Top-right MENU pill ----------------
                var pillGo = new GameObject("MenuPill", typeof(RectTransform));
                pillGo.transform.SetParent(_canvasGo.transform, false);
                _pillBg = pillGo.AddComponent<Image>();
                _pillBg.sprite = UiKit.PillSprite;
                _pillBg.type = Image.Type.Sliced;
                _pillBg.color = new Color(0.050f, 0.066f, 0.102f, 0.86f);
                _pillBg.raycastTarget = false;
                _pillRect = _pillBg.rectTransform;
                UiKit.TopRight(_pillRect, 14f, 14f, 108f, 30f);

                _pillText = MakeText(pillGo.transform, "Text", 12.5f, UiKit.ColText, TextAlignmentOptions.Center);
                UiKit.Stretch(_pillText.rectTransform);
                _pillText.text = "<b>MENU</b>  <color=#7DD3FC>Esc</color>";

                _menuRoot.SetActive(false);
                _canvasGo.SetActive(true);
                return true;
            }
            catch (Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Menu] creation failed: " + e);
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

        // ------------------------------------------------------------------------------------
        // State helpers
        // ------------------------------------------------------------------------------------
        private static bool InLive => LiveActors.ActorCount > 0;

        private static PlayableDirector Director
        {
            get
            {
                LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
                return mgr == null ? null : mgr.playableDirector;
            }
        }

        private static NetLive CurrentNetLive()
        {
            LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
            LiveSetup setup = mgr == null ? null : mgr.liveSetup;
            NetRoom room = setup == null ? null : setup.Room;
            return room == null ? null : room.Live;
        }

        private static AudienceArchivePlayManager ArchiveManager => Ut8.Singleton<AudienceArchivePlayManager>.Instance;

        private static void RefreshRows()
        {
            AudienceArchivePlayManager archive = ArchiveManager;
            bool inPauseFlow = archive != null && archive.InPause;

            foreach (Row r in _rows)
            {
                r.Enabled = true;
                r.Danger = false;
                r.Value.text = "";
                switch (r.Id)
                {
                    case "resume":
                        r.Label.text = Loc.T("继续", "Resume");
                        break;
                    case "freecam":
                        r.Label.text = Loc.T("自由相机", "Free Camera");
                        r.Value.text = FreeCam.Active
                            ? "<color=#38BDF8><b>" + Loc.T(FreeCam.FollowMode ? "跟随" : (FreeCam.OrbitMode ? "环绕" : "开启"), FreeCam.FollowMode ? "FOLLOW" : (FreeCam.OrbitMode ? "ORBIT" : "ON")) + "</b></color>"
                            : "<color=#64748B>" + Loc.T("关闭", "OFF") + "</color>";
                        break;
                    case "follow":
                        r.Label.text = Loc.T("半自由跟随相机", "Semi-Free Follow Camera");
                        r.Value.text = FreeCam.Active && FreeCam.FollowMode
                            ? "<color=#38BDF8><b>" + Loc.T("开启", "ON") + "</b></color>"
                            : "<color=#64748B>" + Loc.T("关闭", "OFF") + "</color>";
                        break;
                    case "pause":
                        r.Label.text = _showPaused ? Loc.T("继续演出", "Resume Performance") : Loc.T("暂停演出", "Pause Performance");
                        r.Value.text = _showPaused
                            ? "<color=#FBBF24><b>" + Loc.T("已暂停", "PAUSED") + "</b></color>"
                            : "<color=#64748B>" + Loc.T("运行中", "RUNNING") + "</color>";
                        break;
                    case "prev":
                        r.Label.text = Loc.T("上一章", "Previous Chapter");
                        r.Enabled = archive != null && archive.HasPrevChapter && !inPauseFlow;
                        break;
                    case "next":
                        r.Label.text = Loc.T("下一章", "Next Chapter");
                        r.Enabled = archive != null && archive.HasNextChapter && !inPauseFlow;
                        break;
                    case "video":
                        r.Label.text = Loc.T("视频 / 画质设置", "Video Settings");
                        r.Value.text = "<color=#7DD3FC>F8</color> <color=#64748B>" + Loc.T("超分 / 画质", "upscaler / quality") + "</color>";
                        break;
                    case "exit":
                        r.Label.text = Loc.T("退出 Live", "Exit Live");
                        r.Danger = true;
                        r.Value.text = "<color=#94A3B8>" + Loc.T("返回大厅", "back to lobby") + "</color>";
                        break;
                }
            }

            ApplyLanguageAndFonts();
        }

        private static void ApplyLanguageAndFonts()
        {
            TMP_FontAsset font = Loc.Font;
            if (_title != null)
            {
                _title.font = font;
            }

            if (_subtitle != null)
            {
                _subtitle.font = font;
            }

            if (_footer != null)
            {
                _footer.font = font;
                _footer.text = Loc.T("↑/↓ 选择    Enter 确认    Esc 关闭    也可使用鼠标",
                    "Up / Down  select     Enter  confirm     Esc  close     or use the mouse");
            }

            if (_pillText != null)
            {
                _pillText.font = font;
                _pillText.text = Loc.T("<b>菜单</b>  <color=#7DD3FC>Esc</color>", "<b>MENU</b>  <color=#7DD3FC>Esc</color>");
            }

            foreach (Row r in _rows)
            {
                r.Label.font = font;
                r.Value.font = font;
            }
        }

        private static void RefreshVisuals()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                bool sel = i == _selected;
                bool hov = i == _hovered;
                if (!r.Enabled)
                {
                    r.Bg.color = UiKit.RowDisabled;
                    r.Accent.enabled = false;
                    r.Label.color = new Color(0.58f, 0.65f, 0.73f, 0.38f);
                    r.Value.color = new Color(0.58f, 0.65f, 0.73f, 0.38f);
                }
                else
                {
                    r.Bg.color = hov ? (r.Danger ? UiKit.RowDangerHover : UiKit.RowHover) : (sel ? UiKit.RowSelected : UiKit.RowNormal);
                    r.Accent.enabled = sel || hov;
                    r.Accent.color = r.Danger && hov ? new Color(1f, 0.45f, 0.45f, 1f) : UiKit.ColAccent;
                    r.Label.color = (sel || hov) ? new Color(1f, 1f, 1f, 1f) : UiKit.ColText;
                }
            }
        }

        // ------------------------------------------------------------------------------------
        // Frame update (called from RuntimeBehaviour.Update)
        // ------------------------------------------------------------------------------------
        public static void Update()
        {
            if (!EnsureCreated())
            {
                return;
            }

            try
            {
                ApplyLanguageAndFonts();
                if (VideoMenu.IsOpen)
                {
                    return;
                }

                int session = LiveActors.LiveSessionId;
                if (session != _lastSession)
                {
                    _lastSession = session;
                    _showPaused = false;
                    if (IsOpen)
                    {
                        Close(true);
                    }
                }

                bool inLive = InLive;
                if (_canvasGo.activeSelf != inLive && !inLive && !IsOpen)
                {
                    _canvasGo.SetActive(false);
                }
                else if (inLive && !_canvasGo.activeSelf)
                {
                    _canvasGo.SetActive(true);
                }

                if (!inLive)
                {
                    if (IsOpen)
                    {
                        Close();
                    }

                    return;
                }

                bool typing = Hud.IsTypingInInputField();

                if (!typing && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab)))
                {
                    if (IsOpen)
                    {
                        Close();
                        return;
                    }

                    Open();
                }

                if (!IsOpen)
                {
                    _pillRect.gameObject.SetActive(true);
                    _menuRoot.SetActive(false);

                    bool canClick = Cursor.lockState != CursorLockMode.Locked && !typing;
                    _pillHover = canClick && RectTransformUtility.RectangleContainsScreenPoint(_pillRect, Input.mousePosition, null);
                    _pillBg.color = _pillHover ? new Color(0.10f, 0.26f, 0.36f, 0.92f) : new Color(0.050f, 0.066f, 0.102f, 0.86f);
                    if (_pillHover && Input.GetMouseButtonDown(0))
                    {
                        Open();
                    }

                    return;
                }

                // ---- open ----
                _menuRoot.SetActive(true);
                _pillRect.gameObject.SetActive(false);
                RefreshRows();

                // keep the keyboard selection on an enabled row
                if (_selected < 0 || _selected >= _rows.Count || !_rows[_selected].Enabled)
                {
                    _selected = FirstEnabled();
                }

                // hover
                _hovered = -1;
                Vector2 mouse = Input.mousePosition;
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (_rows[i].Enabled && RectTransformUtility.RectangleContainsScreenPoint(_rows[i].Rect, mouse, null))
                    {
                        _hovered = i;
                        break;
                    }
                }

                // mouse click
                if (_hovered >= 0 && Input.GetMouseButtonDown(0))
                {
                    _selected = _hovered;
                    Activate(_selected);
                    return;
                }

                // keyboard navigation
                if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
                {
                    MoveSelection(1);
                }
                else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
                {
                    MoveSelection(-1);
                }
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                {
                    Activate(_selected);
                    return;
                }

                RefreshVisuals();
            }
            catch (Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Menu] update failed: " + e);
                }
            }
        }

        private static int FirstEnabled()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Enabled)
                {
                    return i;
                }
            }

            return 0;
        }

        public static void MoveSelection(int dir)
        {
            if (_rows.Count == 0)
            {
                return;
            }

            for (int step = 0; step < _rows.Count; step++)
            {
                _selected = ((_selected + dir) % _rows.Count + _rows.Count) % _rows.Count;
                if (_rows[_selected].Enabled)
                {
                    break;
                }
            }
        }

        // ------------------------------------------------------------------------------------
        // Open / close
        // ------------------------------------------------------------------------------------
        public static void Open()
        {
            if (IsOpen || !InLive || _canvasGo == null)
            {
                return;
            }

            IsOpen = true;
            _cursorSaved = true;
            _savedLock = Cursor.lockState;
            _savedVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _selected = FirstEnabled();
            _hovered = -1;
            _menuRoot.SetActive(true);
            RefreshRows();
            RefreshVisuals();
            RefreshHeader();
            Plugin.Log.LogInfo("[Menu] opened");
        }

        public static void Close()
        {
            Close(false);
        }

        private static void Close(bool silent)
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

            if (FreeCam.Active)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                // no free camera: the desktop cursor must stay usable for the game UI
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            _cursorSaved = false;
            if (!silent)
            {
                Plugin.Log.LogInfo("[Menu] closed");
            }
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

        private static void RefreshHeader()
        {
            if (_subtitle == null)
            {
                return;
            }

            LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
            string live = mgr == null ? "" : mgr.LiveNum;
            AudienceArchivePlayManager archive = ArchiveManager;
            string chapter = "";
            if (archive != null && archive.HasData && archive.CurrentArchiveLive != null)
            {
                int total = archive.CurrentArchiveLive.Chapters != null ? archive.CurrentArchiveLive.Chapters.Length : 0;
                int pos = 0;
                if (archive.CurrentChapter != null && archive.CurrentArchiveLive.Chapters != null)
                {
                    for (int i = 0; i < archive.CurrentArchiveLive.Chapters.Length; i++)
                    {
                        if (ReferenceEquals(archive.CurrentArchiveLive.Chapters[i], archive.CurrentChapter))
                        {
                            pos = i + 1;
                            break;
                        }
                    }
                }

                chapter = total > 0 ? Loc.T($"   {_sep}   章节 {(pos > 0 ? pos : 1)}/{total}", $"   {_sep}   chapter {(pos > 0 ? pos : 1)}/{total}") : "";
            }

            _title.text = _showPaused
                ? Loc.T("<b>菜单</b>  <size=12><color=#FBBF24>已暂停</color></size>", "<b>MENU</b>  <size=12><color=#FBBF24>PAUSED</color></size>")
                : Loc.T("<b>菜单</b>", "<b>MENU</b>");
            _subtitle.text = ($"live_{live}{chapter}");
        }

        private const string _sep = "\u00B7";

        // ------------------------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------------------------
        public static void Activate(int index)
        {
            if (index < 0 || index >= _rows.Count)
            {
                return;
            }

            Row r = _rows[index];
            if (!r.Enabled)
            {
                return;
            }

            Plugin.Log.LogInfo("[Menu] action: " + r.Id);
            switch (r.Id)
            {
                case "resume":
                    Close();
                    return;
                case "freecam":
                    FreeCam.SetActive(!FreeCam.Active);
                    Close(true);
                    return;
                case "follow":
                    FreeCam.ToggleFollow();
                    Close(true);
                    return;
                case "pause":
                    TogglePause();
                    break;
                case "prev":
                    ChapterStep(-1);
                    break;
                case "next":
                    ChapterStep(1);
                    break;
                case "video":
                    Close(true);
                    VideoMenu.Open();
                    return;
                case "exit":
                    ExitLive();
                    return;
            }

            RefreshRows();
            RefreshVisuals();
            RefreshHeader();
        }

        public static void ActivateSelected()
        {
            Activate(_selected);
        }

        public static void ActivateById(string id)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (string.Equals(_rows[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    _selected = i;
                    Activate(i);
                    return;
                }
            }

            Plugin.Log.LogWarning("[Menu] unknown action '" + id + "'");
        }

        public static void TogglePause()
        {
            PlayableDirector d = Director;
            if (d == null)
            {
                Plugin.Log.LogWarning("[Menu] pause: no timeline director");
                return;
            }

            if (_showPaused)
            {
                d.Play();
                _showPaused = false;
                Plugin.Log.LogInfo("[Menu] performance resumed (PlayableDirector.Play)");
            }
            else
            {
                d.Pause();
                _showPaused = true;
                Plugin.Log.LogInfo("[Menu] performance paused (PlayableDirector.Pause)");
            }
        }

        private static void ChapterStep(int dir)
        {
            AudienceArchivePlayManager archive = ArchiveManager;
            if (archive == null)
            {
                return;
            }

            bool ok = dir > 0 ? archive.SelectNextChapter() : archive.SelectPrevChapter();
            if (!ok)
            {
                Plugin.Log.LogInfo($"[Menu] chapter step {dir}: not available (hasPrev={archive.HasPrevChapter}, hasNext={archive.HasNextChapter}, inPause={archive.InPause})");
                return;
            }

            NetLive live = CurrentNetLive();
            int idx = archive.CurrentChapter != null ? archive.CurrentChapter.Index : -1;
            if (live != null && idx >= 0)
            {
                live.PlaySection(idx);
                _showPaused = false;
                Plugin.Log.LogInfo($"[Menu] chapter -> {idx + 1} (NetLive.PlaySection({idx}))");
            }
            else
            {
                Plugin.Log.LogWarning($"[Menu] chapter selected ({idx}) but NetLive is unavailable");
            }
        }

        public static void ExitLive()
        {
            MenuUIManager mum = Ut8.Singleton<MenuUIManager>.Instance;
            UnityEngine.Events.UnityAction exit = mum == null ? null : mum.LiveExitAction;
            if (exit == null)
            {
                Plugin.Log.LogWarning("[Menu] Exit Live: MenuUIManager.LiveExitAction is not available yet");
                return;
            }

            Plugin.Log.LogInfo("[Menu] Exit Live -> MenuUIManager.LiveExitAction()");
            Close(true);
            try
            {
                exit();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[Menu] Exit Live failed: " + e);
            }
        }

        public static void SyncPauseFromDirector()
        {
            PlayableDirector d = Director;
            if (_showPaused && d != null && d.state == PlayState.Playing && d.time > 0.0)
            {
                // the game restarted playback (chapter change / resume); drop our local pause flag
                _showPaused = false;
            }
        }
    }
}
