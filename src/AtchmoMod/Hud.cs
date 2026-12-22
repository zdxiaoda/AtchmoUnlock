using System;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AtchmoMod
{
    /// <summary>
    /// Restyled HUD: a compact dark "glass" card with a procedurally generated rounded 9-slice panel,
    /// soft shadow, thin outline, accent divider and TextMeshPro rich-text body.
    /// Drawn on a Screen Space Overlay canvas so it sits above the game UI and appears in screenshots.
    /// </summary>
    internal static class Hud
    {
        private const float PadX = 22f;
        private const float PadTop = 16f;
        private const float HeaderH = 30f;
        private const float DividerGapTop = 8f;
        private const float DividerGapBottom = 14f;
        private const float PadBottom = 18f;
        private const float BodyFontSize = 15.5f;
        private const float BodyLineSpacing = 6.5f;

        private static readonly Color ColPanel = new Color(0.027f, 0.043f, 0.075f, 0.96f);
        private static readonly Color ColShadow = new Color(0f, 0f, 0f, 0.62f);
        private static readonly Color ColOutline = new Color(0.55f, 0.78f, 1f, 0.22f);
        private static readonly Color ColDivider = new Color(0.30f, 0.78f, 0.98f, 0.85f);

        public static bool Visible = true;

        private static GameObject _root;
        private static CanvasScaler _scaler;
        private static RectTransform _cardRect;
        private static RectTransform _shadowRect;
        private static RectTransform _panelRect;
        private static Image _shadow;
        private static Image _panel;
        private static Image _outline;
        private static RectTransform _headerLeftRect;
        private static RectTransform _headerRightRect;
        private static RectTransform _dividerRect;
        private static RectTransform _bodyRect;
        private static TextMeshProUGUI _headerLeft;
        private static TextMeshProUGUI _headerRight;
        private static TextMeshProUGUI _body;

        private static Sprite _spritePanel;
        private static Sprite _spriteOutline;
        private static Sprite _spriteShadow;

        private static string _lastHeaderRight;
        private static string _lastBody;
        private static float _lastW = -1f;
        private static float _lastH = -1f;
        private static bool _errLogged;
        private static bool _fontLogged;
        private static string _dot = "*";
        private static string _sep = "|";

        // ------------------------------------------------------------------------------------
        // Public API
        // ------------------------------------------------------------------------------------
        public static void Toggle()
        {
            Visible = !Visible;
        }

        /// <summary>True while a uGUI / TMP input field is focused, so typing hotkeys are not swallowed.</summary>
        public static bool IsTypingInInputField()
        {
            try
            {
                UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
                if (es == null)
                {
                    return false;
                }

                GameObject go = es.currentSelectedGameObject;
                if (go == null)
                {
                    return false;
                }

                foreach (Component c in go.GetComponents<Component>())
                {
                    if (c != null && c.GetType().Name.IndexOf("InputField", StringComparison.Ordinal) >= 0)
                    {
                        return true;
                    }
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Creates the canvas from the PlayerLoop tick, after the runtime helper exists.</summary>
        public static void TickInit()
        {
            if (Visible)
            {
                EnsureCreated();
            }
        }

        // ------------------------------------------------------------------------------------
        // Procedural 9-slice sprites (rounded rectangle panel, outline, soft shadow)
        // ------------------------------------------------------------------------------------
        private static float SdRoundBox(float px, float py, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px) - hx + r;
            float qy = Mathf.Abs(py) - hy + r;
            float ax = Mathf.Max(qx, 0f);
            float ay = Mathf.Max(qy, 0f);
            return Mathf.Min(Mathf.Max(qx, qy), 0f) + Mathf.Sqrt(ax * ax + ay * ay) - r;
        }

        private static Sprite MakeSprite(int size, Func<Vector2, float> alpha, int border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            var pixels = new Color32[size * size];
            float h = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - h;
                    float py = y + 0.5f - h;
                    float a = Mathf.Clamp01(alpha(new Vector2(px, py)));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var borderVec = new Vector4(border, border, border, border);
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, borderVec);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static void EnsureSprites()
        {
            if (_spritePanel != null)
            {
                return;
            }

            // Panel fill: 64px texture, 18px radius, 20px border for 9-slicing.
            _spritePanel = MakeSprite(64, p => 0.5f - SdRoundBox(p.x, p.y, 31f, 31f, 18f), 21);
            // Outline ring (1.3px thick, anti-aliased, drawn just inside the edge).
            _spriteOutline = MakeSprite(64, p =>
            {
                float sd = SdRoundBox(p.x, p.y, 31f, 31f, 18f);
                float fill = Mathf.Clamp01(0.5f - sd);
                float inner = Mathf.Clamp01(0.5f - (sd + 1.4f));
                return fill - inner;
            }, 21);
            // Soft drop shadow: 128px texture, 48px border, shape inset by 26px with a 24px falloff.
            _spriteShadow = MakeSprite(128, p =>
            {
                float sd = SdRoundBox(p.x, p.y, 64f - 26f, 64f - 26f, 20f);
                if (sd <= 0f)
                {
                    return 1f;
                }

                float t = Mathf.Clamp01(1f - sd / 24f);
                return t * t * (3f - 2f * t);
            }, 50);
        }

        private static TMP_FontAsset GetTmpFont()
        {
            TMP_FontAsset font = Loc.Font;

            if (!_fontLogged)
            {
                _fontLogged = true;
                Plugin.Log.LogInfo("[Hud] TMP font = " + (font == null ? "null" : font.name));
                try
                {
                    if (font != null)
                    {
                        _dot = font.HasCharacter('\u2022') ? "\u2022" : "*";
                        _sep = font.HasCharacter('\u00B7') ? "\u00B7" : "|";
                    }
                }
                catch
                {
                    _dot = "*";
                    _sep = "|";
                }
            }

            return font;
        }

        // ------------------------------------------------------------------------------------
        // UI construction
        // ------------------------------------------------------------------------------------
        private static TextMeshProUGUI MakeText(Transform parent, string name, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            t.raycastTarget = false;
            t.margin = Vector4.zero;
            t.extraPadding = true;
            return t;
        }

        private static Image MakeImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        private static bool EnsureCreated()
        {
            if (_root != null)
            {
                return true;
            }

            try
            {
                EnsureSprites();
                TMP_FontAsset font = GetTmpFont();
                float scale = 1f;
                try
                {
                    scale = Mathf.Clamp(Plugin.Cfg.HudScale.Value, 0.75f, 2.0f);
                }
                catch
                {
                }

                var go = new GameObject("AtchmoMod.Hud", typeof(RectTransform));
                UnityEngine.Object.DontDestroyOnLoad(go);
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30000;
                _scaler = go.AddComponent<CanvasScaler>();
                _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                _scaler.scaleFactor = scale;

                // The Canvas root is always stretched to the screen by Unity, so the card lives in a child
                // RectTransform whose size we control.
                var cardGo = new GameObject("Card", typeof(RectTransform));
                cardGo.transform.SetParent(go.transform, false);
                _cardRect = cardGo.GetComponent<RectTransform>();
                _cardRect.anchorMin = new Vector2(0f, 1f);
                _cardRect.anchorMax = new Vector2(0f, 1f);
                _cardRect.pivot = new Vector2(0f, 1f);
                _cardRect.anchoredPosition = new Vector2(14f, -14f);
                _cardRect.sizeDelta = new Vector2(400f, 150f);
                Transform parent = cardGo.transform;

                // Shadow (extends beyond the panel)
                _shadow = MakeImage(parent, "Shadow", _spriteShadow);
                _shadow.color = ColShadow;
                _shadowRect = _shadow.rectTransform;
                _shadowRect.anchorMin = Vector2.zero;
                _shadowRect.anchorMax = Vector2.one;
                _shadowRect.offsetMin = new Vector2(-12f, -16f);
                _shadowRect.offsetMax = new Vector2(12f, 12f);

                // Panel body
                _panel = MakeImage(parent, "Panel", _spritePanel);
                _panel.color = ColPanel;
                _panelRect = _panel.rectTransform;
                _panelRect.anchorMin = Vector2.zero;
                _panelRect.anchorMax = Vector2.one;
                _panelRect.offsetMin = Vector2.zero;
                _panelRect.offsetMax = Vector2.zero;

                // Outline
                _outline = MakeImage(parent, "Outline", _spriteOutline);
                _outline.color = ColOutline;
                RectTransform outRt = _outline.rectTransform;
                outRt.anchorMin = Vector2.zero;
                outRt.anchorMax = Vector2.one;
                outRt.offsetMin = Vector2.zero;
                outRt.offsetMax = Vector2.zero;

                // Header left
                _headerLeft = MakeText(parent, "HeaderLeft", font, 18.5f, new Color(0.98f, 0.99f, 1f, 1f), TextAlignmentOptions.TopLeft);
                _headerLeft.text = "<b>ATCHMO UNLOCK</b> <size=12><color=#9FB0C8>v1.0.0</color></size>";
                _headerLeft.characterSpacing = 0.4f;
                _headerLeftRect = _headerLeft.rectTransform;
                _headerLeftRect.anchorMin = new Vector2(0f, 1f);
                _headerLeftRect.anchorMax = new Vector2(0f, 1f);
                _headerLeftRect.pivot = new Vector2(0f, 1f);
                _headerLeftRect.anchoredPosition = new Vector2(PadX, -PadTop);
                _headerLeftRect.sizeDelta = new Vector2(310f, HeaderH);

                // Header right
                _headerRight = MakeText(parent, "HeaderRight", font, 13f, new Color(0.72f, 0.77f, 0.85f, 1f), TextAlignmentOptions.TopRight);
                _headerRightRect = _headerRight.rectTransform;
                _headerRightRect.anchorMin = new Vector2(1f, 1f);
                _headerRightRect.anchorMax = new Vector2(1f, 1f);
                _headerRightRect.pivot = new Vector2(1f, 1f);
                _headerRightRect.anchoredPosition = new Vector2(-PadX, -(PadTop + 2f));
                _headerRightRect.sizeDelta = new Vector2(250f, 20f);

                // Divider (accent line under the header)
                var divGo = new GameObject("Divider", typeof(RectTransform));
                divGo.transform.SetParent(parent, false);
                var divImg = divGo.AddComponent<Image>();
                divImg.color = ColDivider;
                divImg.raycastTarget = false;
                _dividerRect = divImg.rectTransform;
                _dividerRect.anchorMin = new Vector2(0f, 1f);
                _dividerRect.anchorMax = new Vector2(1f, 1f);
                _dividerRect.pivot = new Vector2(0.5f, 1f);
                _dividerRect.anchoredPosition = new Vector2(0f, -(PadTop + HeaderH + DividerGapTop - 2f));
                _dividerRect.sizeDelta = new Vector2(-2f * PadX, 2f);

                // Body
                _body = MakeText(parent, "Body", font, BodyFontSize, new Color(0.95f, 0.97f, 0.99f, 1f), TextAlignmentOptions.TopLeft);
                _body.lineSpacing = BodyLineSpacing;
                _bodyRect = _body.rectTransform;
                _bodyRect.anchorMin = new Vector2(0f, 1f);
                _bodyRect.anchorMax = new Vector2(0f, 1f);
                _bodyRect.pivot = new Vector2(0f, 1f);

                _root = go;
                _root.SetActive(Visible);
                _lastBody = null;
                _lastHeaderRight = null;
                _lastW = -1f;
                _lastH = -1f;
                return true;
            }
            catch (Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Hud] creation failed: " + e);
                }

                _root = null;
                return false;
            }
        }

        // ------------------------------------------------------------------------------------
        // Content
        // ------------------------------------------------------------------------------------
        private static string Key(string k)
        {
            return "<b><color=#7DD3FC>" + k + "</color></b>";
        }

        private static string Dim(string s)
        {
            return "<color=#B8C5D8>" + s + "</color>";
        }

        private static string Hint(string s)
        {
            return "<color=#B8C5D8>" + s + "</color>";
        }

        private static string Strong(string s)
        {
            return "<b><color=#FFFFFF>" + s + "</color></b>";
        }

        private static string Section(string s)
        {
            return "<b><color=#F1F5F9>" + s + "</color></b>";
        }

        private static string Accent(string s)
        {
            return "<b><color=#38BDF8>" + s + "</color></b>";
        }

        private static string Good(string s)
        {
            return "<b><color=#4ADE80>" + s + "</color></b>";
        }

        private static string Off(string s)
        {
            return "<b><color=#94A3B8>" + s + "</color></b>";
        }

        private static string BuildBody()
        {
            var sb = new StringBuilder();
            const string sep = "  ·  ";

            // ================= 视频 / 超分 =================
            bool fsrOn = VideoSettings.FsrActive;
            bool upscaleOn = VideoSettings.UpscaleActive;
            sb.Append(upscaleOn ? Good(_dot) : Off(_dot)).Append(' ')
              .Append(Section(Loc.T("视频", "VIDEO"))).Append("   ");

            if (upscaleOn)
            {
                sb.Append(Good(Loc.T("开启", "ON"))).Append("   ");
                sb.Append(Strong((VideoSettings.EffectiveScale * 100f).ToString("0") + "%")).Append("   ");
                string detail = fsrOn
                    ? Loc.T($"FSR 1.0 {_sep} {VideoSettings.QualityLabelDisplay} {_sep} 锐度 {VideoSettings.Sharpness.ToString("0.00")}",
                            $"FSR 1.0 {_sep} {VideoSettings.QualityLabel} {_sep} sharp {VideoSettings.Sharpness.ToString("0.00")}")
                    : Loc.T($"双线性 {_sep} {VideoSettings.QualityLabelDisplay}",
                            $"Bilinear {_sep} {VideoSettings.QualityLabel}");
                sb.Append(Dim(detail));
            }
            else
            {
                sb.Append(Off(Loc.T("关闭", "OFF"))).Append("   ")
                  .Append(Strong(Loc.T("原生 100%", "Native 100%"))).Append("   ")
                  .Append(Dim("MSAA " + VideoSettings.EffectiveMsaa + "x"));
            }

            if (DesktopMenu.ShowPaused)
            {
                sb.Append("    <color=#FBBF24><b>").Append(Loc.T("已暂停", "PAUSED")).Append("</b></color>");
            }

            sb.Append('\n');

            // 画质摘要
            sb.Append("   ").Append(Dim("MSAA ")).Append(Strong(VideoSettings.EffectiveMsaa + "x"))
              .Append(Dim(sep)).Append(Dim(Loc.T("阴影 ", "Shadows "))).Append(Strong(VideoSettings.GetRowValueDisplay(VideoRow.Shadows, out _)))
              .Append(Dim(sep)).Append(Dim(Loc.T("纹理 ", "Textures "))).Append(Strong(VideoSettings.GetRowValueDisplay(VideoRow.Textures, out _)))
              .Append(Dim(sep)).Append(Dim(Loc.T("各向异性 ", "Aniso "))).Append(Strong(VideoSettings.GetRowValueDisplay(VideoRow.Anisotropic, out _)))
              .Append(Dim(sep)).Append(Dim("LOD ")).Append(Strong(VideoSettings.GetRowValueDisplay(VideoRow.Lod, out _)))
              .Append(Dim(sep)).Append(Dim(Loc.T("抗锯齿 ", "AA "))).Append(Strong(VideoSettings.GetRowValueDisplay(VideoRow.CameraAA, out _)));
            sb.Append('\n');

            // 视频快捷键
            sb.Append("   ").Append(Key("F5")).Append(Hint(Loc.T(" 开关超分", " toggle FSR"))).Append("     ")
              .Append(Key("F6")).Append(Hint(Loc.T(" 切换档位", " cycle quality"))).Append("     ")
              .Append(Key("F8")).Append(Hint(Loc.T(" 画质设置", " video settings"))).Append("     ")
              .Append(Key("F9")).Append(Hint(Loc.T(" 帧率", " FPS"))).Append("     ")
              .Append(Key("F10")).Append(Hint(Loc.T(" 控制台", " console")));
            sb.Append('\n');

            // 空行分隔大区块
            sb.Append('\n');

            string liveName = LiveActors.GetActorName(0);
            if (liveName == null)
            {
                sb.Append(Off(_dot)).Append(' ').Append(Section(Loc.T("大厅", "LOBBY"))).Append("   ")
                  .Append(Dim(Loc.T("进入档案 Live 后解锁自由相机与半自由跟随相机", "enter an archive live to unlock FreeCam & semi-follow cam")));
                return sb.ToString().TrimEnd('\n');
            }

            // ================= 自由相机 =================
            if (FreeCam.Active)
            {
                string camMode = FreeCam.FollowMode
                    ? Loc.T("跟随", "FOLLOW")
                    : (FreeCam.OrbitMode ? Loc.T("环绕", "ORBIT") : Loc.T("开启", "ON"));
                sb.Append(Accent(_dot)).Append(' ').Append(Section(Loc.T("自由相机", "FREECAM"))).Append("   ")
                  .Append(Accent(camMode)).Append("   ")
                  .Append(Strong(FreeCam.PositionText)).Append("   ")
                  .Append(Dim(Loc.T("速度 ", "speed "))).Append(Strong(FreeCam.Speed.ToString("0.0")));

                if (FreeCam.FollowMode)
                {
                    sb.Append("   ").Append(Dim(FreeCam.FollowText));
                }
                else
                {
                    sb.Append("   ").Append(Dim(Loc.T("已选 ", "selected ")))
                      .Append(FreeCam.SelectedActor >= 0 ? Accent("[" + (FreeCam.SelectedActor + 1) + "]") + " " + Strong(LiveActors.GetActorName(FreeCam.SelectedActor)) : Dim(Loc.T("无", "none")));
                }

                sb.Append('\n');

                sb.Append("   ");
                if (FreeCam.FollowMode)
                {
                    sb.Append(Dim(Loc.T("鼠标", "Mouse"))).Append(Hint(Loc.T(" 环视偏移(受限)", " look offset (limited)")))
                      .Append(Dim(sep))
                      .Append(Key("WASD")).Append(Hint(Loc.T(" 微调位置", " lean")))
                      .Append(Dim(sep))
                      .Append(Key("E/Q")).Append(Hint(Loc.T(" 升降", " up/down")))
                      .Append(Dim(sep))
                      .Append(Key("Shift")).Append(Hint(Loc.T(" 加速", " faster")))
                      .Append(Dim(sep))
                      .Append(Key("R")).Append(Hint(Loc.T(" 复位偏移", " reset offsets")));
                }
                else
                {
                    sb.Append(Key("WASD")).Append(Hint(Loc.T(" 移动", " move")))
                      .Append(Dim(sep))
                      .Append(Key("E/Q")).Append(Hint(Loc.T(" 升降", " up/down")))
                      .Append(Dim(sep))
                      .Append(Dim(Loc.T("鼠标", "Mouse"))).Append(Hint(Loc.T(" 视角", " look")))
                      .Append(Dim(sep))
                      .Append(Key("Shift")).Append(Hint(Loc.T(" 加速", " fast")))
                      .Append(Dim(sep))
                      .Append(Dim(Loc.T("右键", "RMB"))).Append(Hint(Loc.T(" 减速", " slow")))
                      .Append(Dim(sep))
                      .Append(Dim(Loc.T("滚轮", "Wheel"))).Append(Hint(Loc.T(" 调速", " speed")));
                }

                sb.Append('\n');
                sb.Append("   ").Append(Dim(Loc.T("原版固定机位切换（WASD 等按键）已暂停，关闭自由/跟随相机后恢复", "original stage-camera keys (WASD etc.) are paused while FreeCam/Follow is active")));
                sb.Append('\n');
            }
            else
            {
                sb.Append(Off(_dot)).Append(' ').Append(Section(Loc.T("自由相机", "FREECAM"))).Append("   ")
                  .Append(Off(Loc.T("关闭", "OFF"))).Append("     ")
                  .Append(Key("F")).Append(Hint(Loc.T(" 自由飞行", " free fly"))).Append("     ")
                  .Append(Key("B")).Append(Hint(Loc.T(" 半自由跟随", " semi-follow")))
                  .Append("     ").Append(Dim(Loc.T("已选 ", "selected ")))
                  .Append(FreeCam.SelectedActor >= 0 ? Accent("[" + (FreeCam.SelectedActor + 1) + "]") + " " + Strong(LiveActors.GetActorName(FreeCam.SelectedActor)) : Dim(Loc.T("无", "none")));
                sb.Append('\n');
                sb.Append("   ").Append(Key("WASD")).Append(Hint(Loc.T(" 等按键切换原版固定机位", " etc. switch original stage cameras"))).Append(Dim(sep))
                  .Append(Dim(Loc.T("开启自由/跟随相机时自动停用", "disabled while FreeCam/Follow is active")));
                sb.Append('\n');
            }

            // ================= 角色与快捷键 =================
            sb.Append("   ").Append(Section(Loc.T("角色", "Actors"))).Append("   ");
            for (int i = 0; i < LiveActors.ActorCount; i++)
            {
                if (i > 0)
                {
                    sb.Append("      ");
                }

                sb.Append(Accent("[" + (i + 1) + "]")).Append(' ').Append(Strong(LiveActors.GetActorName(i)));
            }

            sb.Append('\n');

            sb.Append("   ");
            if (FreeCam.Active)
            {
                sb.Append(Key("B")).Append(Hint(Loc.T(" 半自由跟随", " semi-follow"))).Append("     ")
                  .Append(Key("G")).Append(Hint(Loc.T(" 跳转", " jump"))).Append("     ")
                  .Append(Key("V")).Append(Hint(Loc.T(" 环绕", " orbit"))).Append("     ")
                  .Append(Key("R")).Append(Hint(Loc.T(" 复位", " reset"))).Append("     ")
                  .Append(Key("1-9")).Append(Hint(Loc.T(" 选择", " select"))).Append("     ")
                  .Append(Key("H")).Append(Hint(Loc.T(" 隐藏 HUD", " hide HUD")));
            }
            else
            {
                sb.Append(Key("1-9")).Append(Hint(Loc.T(" 选择角色", " select actor"))).Append("     ")
                  .Append(Key("H")).Append(Hint(Loc.T(" 隐藏 HUD", " hide HUD")));
            }

            return sb.ToString().TrimEnd('\n');
        }

        private static float MeasurePlainWidth(string plain, float fontSize)
        {
            float em = 0f;
            for (int i = 0; i < plain.Length; i++)
            {
                char c = plain[i];
                if (c >= 0x2E80)
                {
                    em += 1.0f;
                }
                else if (c == ' ')
                {
                    em += 0.28f;
                }
                else if ("ilI.,:;!'|".IndexOf(c) >= 0)
                {
                    em += 0.30f;
                }
                else if ("mwMW".IndexOf(c) >= 0)
                {
                    em += 0.86f;
                }
                else if (c >= 'A' && c <= 'Z')
                {
                    em += 0.68f;
                }
                else if (c >= '0' && c <= '9')
                {
                    em += 0.60f;
                }
                else if ("[]()-_/".IndexOf(c) >= 0)
                {
                    em += 0.40f;
                }
                else
                {
                    em += 0.55f;
                }
            }

            return em * fontSize;
        }

        // ------------------------------------------------------------------------------------
        // Per-frame update
        // ------------------------------------------------------------------------------------
        public static void Update()
        {
            if (!EnsureCreated())
            {
                return;
            }

            try
            {
                bool show = Visible && !UiFixes.EntrancePopupOpen && !DesktopMenu.IsOpen && !VideoMenu.IsOpen;
                if (_cardRect != null && _cardRect.gameObject.activeSelf != show)
                {
                    _cardRect.gameObject.SetActive(show);
                }

                if (!show)
                {
                    return;
                }

                TMP_FontAsset font = Loc.Font;
                if (_body.font != font)
                {
                    _body.font = font;
                    _headerLeft.font = font;
                    _headerRight.font = font;
                    _lastBody = null;
                    _lastHeaderRight = null;
                }

                string right = Key("Esc") + Hint(Loc.T(" 菜单    ", " menu    ")) + Key("H") + Hint(Loc.T(" 隐藏", " hide"));
                if (_lastHeaderRight != right)
                {
                    _lastHeaderRight = right;
                    _headerRight.text = right;
                    _headerRight.ForceMeshUpdate();
                }

                string body = BuildBody();
                if (body != _lastBody)
                {
                    _lastBody = body;
                    _body.text = body;

                    // TMP's preferredWidth/preferredHeight are unreliable when the text rect starts at zero size,
                    // so measure the plain text ourselves (rich-text tags stripped).
                    string plain = Regex.Replace(body, "<[^>]+>", "");
                    string[] lines = plain.Split('\n');
                    float maxW = 0f;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        maxW = Mathf.Max(maxW, MeasurePlainWidth(lines[i], BodyFontSize));
                    }

                    const float minW = 420f;
                    float w = Mathf.Max(maxW * 1.03f + 12f, minW) + 2f * PadX;
                    w = Mathf.Min(w, Screen.width - 24f);
                    float lineH = BodyFontSize * 1.24f + BodyLineSpacing;
                    float bodyH = lines.Length * lineH + 4f;
                    float bodyTop = PadTop + HeaderH + DividerGapTop + 2f + DividerGapBottom;
                    float h = bodyTop + bodyH + PadBottom;

                    _lastW = w;
                    _lastH = h;
                    _cardRect.sizeDelta = new Vector2(w, h);
                    _dividerRect.anchoredPosition = new Vector2(0f, -(PadTop + HeaderH + DividerGapTop - 2f));
                    _bodyRect.anchoredPosition = new Vector2(PadX, -bodyTop);
                    _bodyRect.sizeDelta = new Vector2(w - 2f * PadX, bodyH + 6f);
                }
            }
            catch (Exception e)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    Plugin.Log.LogWarning("[Hud] update failed: " + e);
                }
            }
        }

        public static string DebugState()
        {
            if (_root == null)
            {
                return "hud root=null";
            }

            Canvas c = _root.GetComponent<Canvas>();
            string canvasInfo = c == null ? "canvas=null" : $"canvas(enabled={c.enabled},mode={c.renderMode},order={c.sortingOrder},scale={(_scaler == null ? -1f : _scaler.scaleFactor)})";
            string textInfo = _body == null
                ? "body=null"
                : $"body(len={(_body.text == null ? -1 : _body.text.Length)},font={(_body.font == null ? "null" : _body.font.name)},size={_body.fontSize},preferred={_body.preferredWidth:F0}x{_body.preferredHeight:F0})";
            return $"{canvasInfo} card(size={(_cardRect == null ? "null" : _cardRect.sizeDelta.ToString())},pos={(_cardRect == null ? "null" : _cardRect.anchoredPosition.ToString())}) {textInfo} visible={Visible} screen={Screen.width}x{Screen.height}";
        }
    }
}
