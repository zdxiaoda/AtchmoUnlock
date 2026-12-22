using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AtchmoMod
{
    /// <summary>Shared runtime UI helpers (procedural 9-slice rounded sprites, TMP text factory, palette).</summary>
    internal static class UiKit
    {
        public static readonly Color ColPanel = new Color(0.050f, 0.066f, 0.102f, 0.94f);
        public static readonly Color ColShadow = new Color(0f, 0f, 0f, 0.55f);
        public static readonly Color ColOutline = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color ColDivider = new Color(0.22f, 0.74f, 0.97f, 0.60f);
        public static readonly Color ColText = new Color(0.93f, 0.95f, 0.98f, 1f);
        public static readonly Color ColDim = new Color(0.58f, 0.65f, 0.73f, 1f);
        public static readonly Color ColAccent = new Color(0.22f, 0.74f, 0.97f, 1f);
        public static readonly Color ColGood = new Color(0.20f, 0.83f, 0.60f, 1f);

        public static readonly Color RowNormal = new Color(1f, 1f, 1f, 0.055f);
        public static readonly Color RowHover = new Color(0.22f, 0.74f, 0.97f, 0.24f);
        public static readonly Color RowSelected = new Color(0.22f, 0.74f, 0.97f, 0.34f);
        public static readonly Color RowDisabled = new Color(1f, 1f, 1f, 0.025f);
        public static readonly Color RowDangerHover = new Color(0.96f, 0.35f, 0.35f, 0.34f);

        private static Sprite _panel;
        private static Sprite _outline;
        private static Sprite _shadow;
        private static Sprite _row;
        private static Sprite _pill;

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
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        public static Sprite PanelSprite
        {
            get
            {
                if (_panel == null)
                {
                    _panel = MakeSprite(64, p => 0.5f - SdRoundBox(p.x, p.y, 31f, 31f, 18f), 21);
                }

                return _panel;
            }
        }

        public static Sprite OutlineSprite
        {
            get
            {
                if (_outline == null)
                {
                    _outline = MakeSprite(64, p =>
                    {
                        float sd = SdRoundBox(p.x, p.y, 31f, 31f, 18f);
                        return Mathf.Clamp01(0.5f - sd) - Mathf.Clamp01(0.5f - (sd + 1.4f));
                    }, 21);
                }

                return _outline;
            }
        }

        public static Sprite ShadowSprite
        {
            get
            {
                if (_shadow == null)
                {
                    _shadow = MakeSprite(128, p =>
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

                return _shadow;
            }
        }

        public static Sprite RowSprite
        {
            get
            {
                if (_row == null)
                {
                    _row = MakeSprite(48, p => 0.5f - SdRoundBox(p.x, p.y, 23f, 23f, 11f), 16);
                }

                return _row;
            }
        }

        public static Sprite PillSprite
        {
            get
            {
                if (_pill == null)
                {
                    _pill = MakeSprite(48, p => 0.5f - SdRoundBox(p.x, p.y, 23f, 23f, 16f), 24);
                }

                return _pill;
            }
        }

        public static TextMeshProUGUI MakeText(Transform parent, string name, float fontSize, Color color, TextAlignmentOptions align, bool rich = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            try
            {
                t.font = Loc.Font;
            }
            catch
            {
            }

            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = rich;
            t.raycastTarget = false;
            t.margin = Vector4.zero;
            t.extraPadding = true;
            return t;
        }

        public static Image MakeSliced(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void TopRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
