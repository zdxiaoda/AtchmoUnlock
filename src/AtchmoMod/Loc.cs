using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace AtchmoMod
{
    /// <summary>
    /// Lightweight UI localization (Chinese default, English optional) and CJK-capable TMP font lookup.
    ///
    /// The game's bundled NotoSansSC-Medium_SDF only contains a small subset of Chinese glyphs (many common
    /// menu characters render as missing boxes), so we create a full dynamic TMP font from an OS Chinese font
    /// (Noto Sans SC / Microsoft YaHei / PingFang SC / ...) and keep it alive for the mod UI. If no complete CJK
    /// font can be created, UI strings automatically fall back to English instead of showing tofu boxes.
    /// </summary>
    internal static class Loc
    {
        private static TMP_FontAsset _defaultFont;
        private static TMP_FontAsset _cjkFont;
        private static UnityEngine.Font _osFont;
        private static bool _fontScanDone;
        private static float _nextScan;
        private static bool _loggedZh;
        private static bool _loggedOsFailure;

        private const string CoverageProbe =
            "视频画质设置超分辨率档位锐度抗锯齿阴影纹理各向异性过滤细节相机垂直同步帧率上限显示底部控制台界面语言默认关闭开启高低中完整逐强制原生均衡性能双线性鼠标环视偏移微调升降复位隐藏覆盖继续暂停演出退出返回大厅选择角色位置速度跟随环绕跳转暂选藏厅标绕转位帧滤细节菜单";

        public static bool ZhRequested
        {
            get
            {
                try
                {
                    return Plugin.Cfg != null && Plugin.Cfg.Language != null &&
                           !string.Equals(Plugin.Cfg.Language.Value, "en", StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    return true;
                }
            }
        }

        public static TMP_FontAsset DefaultFont
        {
            get
            {
                if (_defaultFont != null)
                {
                    return _defaultFont;
                }

                try
                {
                    _defaultFont = TMP_Settings.defaultFontAsset;
                }
                catch
                {
                }

                if (_defaultFont == null)
                {
                    try
                    {
                        foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                        {
                            if (f != null)
                            {
                                _defaultFont = f;
                                break;
                            }
                        }
                    }
                    catch
                    {
                    }
                }

                return _defaultFont;
            }
        }

        private static bool HasGlyph(TMP_FontAsset f, char c, bool tryAdd)
        {
            if (f == null)
            {
                return false;
            }

            try
            {
                return f.HasCharacter(c, false, tryAdd);
            }
            catch
            {
                try
                {
                    return f.HasCharacter(c);
                }
                catch
                {
                    return false;
                }
            }
        }

        private static bool IsCompleteCjkFont(TMP_FontAsset f)
        {
            if (f == null)
            {
                return false;
            }

            try
            {
                // Check every distinct CJK character in the probe; dynamic fonts add glyphs on demand.
                var seen = new HashSet<char>();
                foreach (char c in CoverageProbe)
                {
                    if (seen.Add(c) && !HasGlyph(f, c, true))
                    {
                        return false;
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static UnityEngine.Font GetSourceFont(TMP_FontAsset f)
        {
            if (f == null)
            {
                return null;
            }

            try
            {
                var p = typeof(TMP_FontAsset).GetProperty("sourceFontFile");
                if (p != null)
                {
                    return p.GetValue(f) as UnityEngine.Font;
                }
            }
            catch
            {
            }

            try
            {
                var fld = typeof(TMP_FontAsset).GetField("m_SourceFontFile", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (fld != null)
                {
                    return fld.GetValue(f) as UnityEngine.Font;
                }
            }
            catch
            {
            }

            return null;
        }

        /// <summary>
        /// The game's NotoSansSC-Medium_SDF has a 1024x1024 single-page atlas pre-filled with ~90 glyphs, so new
        /// Chinese characters cannot be added to it. Its sourceFontFile ('NotoSansSC-Medium' Font asset) is a full
        /// simplified-Chinese font though: create a fresh dynamic multi-atlas TMP font asset from that source.
        /// </summary>
        private static TMP_FontAsset TryCreateFromBundledSource()
        {
            try
            {
                TMP_FontAsset preferred = null;
                foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (f == null)
                    {
                        continue;
                    }

                    string n = f.name ?? "";
                    if (n.IndexOf("NotoSansSC", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        preferred = f;
                        break;
                    }

                    if (preferred == null && (n.IndexOf("SourceHanSans", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              n.IndexOf("NotoSansCJK", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        preferred = f;
                    }
                }

                if (preferred == null)
                {
                    return null;
                }

                UnityEngine.Font src = GetSourceFont(preferred);
                if (src == null)
                {
                    Plugin.Log.LogWarning("[Loc] bundled CJK font '" + preferred.name + "' has no sourceFontFile");
                    return null;
                }

                TMP_FontAsset fresh = TMP_FontAsset.CreateFontAsset(src, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (fresh == null)
                {
                    Plugin.Log.LogWarning("[Loc] fresh TMP font from '" + src.name + "' returned null (falling back to OS font)");
                    return null;
                }

                fresh.name = "AtchmoMod_NotoSansSC_Dynamic";
                if (!IsCompleteCjkFont(fresh))
                {
                    Plugin.Log.LogWarning("[Loc] fresh TMP font from '" + src.name + "' failed Chinese glyph coverage probe");
                    return null;
                }

                Plugin.Log.LogInfo("[Loc] created Chinese UI font from bundled source Font '" + src.name + "' (dynamic multi-atlas 1024, sampling 48)");
                return fresh;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Loc] bundled CJK font creation failed: " + e.Message);
                return null;
            }
        }

        private static TMP_FontAsset TryCreateFromOsFont()
        {
            try
            {
                var preferred = new List<string>
                {
                    "Noto Sans SC", "Noto Sans CJK SC", "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑",
                    "PingFang SC", "Source Han Sans CN", "Source Han Sans SC", "SimHei", "DengXian", "等线",
                    "WenQuanYi Micro Hei", "Droid Sans Fallback", "Noto Sans CJK JP", "SimSun", "Arial Unicode MS"
                };

                string[] installed = null;
                try
                {
                    installed = UnityEngine.Font.GetOSInstalledFontNames();
                }
                catch
                {
                }

                if (installed != null)
                {
                    // Add any installed fonts whose names look like CJK fonts (covers distro-specific names).
                    foreach (string n in installed)
                    {
                        if (string.IsNullOrEmpty(n))
                        {
                            continue;
                        }

                        if (n.IndexOf("Hei", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("CJK", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Han", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Song", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Kai", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("YaHei", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("PingFang", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("MiSans", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Noto Sans SC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("思源", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("黑体", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("雅黑", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (!preferred.Contains(n))
                            {
                                preferred.Add(n);
                            }
                        }
                    }
                }

                UnityEngine.Font font = UnityEngine.Font.CreateDynamicFontFromOSFont(preferred.ToArray(), 32);
                if (font == null)
                {
                    Plugin.Log.LogWarning("[Loc] Font.CreateDynamicFontFromOSFont returned null");
                    return null;
                }

                TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (asset == null)
                {
                    if (!_loggedOsFailure)
                    {
                        _loggedOsFailure = true;
                        Plugin.Log.LogInfo("[Loc] OS dynamic font '" + font.name + "' cannot be used for TMP SDF; will use bundled source Font instead");
                    }

                    return null;
                }

                if (!IsCompleteCjkFont(asset))
                {
                    Plugin.Log.LogWarning("[Loc] OS font '" + font.name + "' does not cover all Chinese UI glyphs; trying next option");
                    return null;
                }

                _osFont = font;
                Plugin.Log.LogInfo("[Loc] created Chinese UI font from OS font '" + font.name + "'");
                return asset;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Loc] OS CJK font creation failed: " + e.Message);
                return null;
            }
        }

        private static TMP_FontAsset TryFindBundledCjkFont()
        {
            try
            {
                TMP_FontAsset best = null;
                foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (f == null || !HasGlyph(f, '中', true))
                    {
                        continue;
                    }

                    if (string.Equals(f.name, "NotoSansSC-Medium_SDF", StringComparison.OrdinalIgnoreCase) && IsCompleteCjkFont(f))
                    {
                        return f;
                    }

                    if (best == null && IsCompleteCjkFont(f))
                    {
                        best = f;
                    }
                }

                return best;
            }
            catch
            {
                return null;
            }
        }

        private static void EnsureCjkFont()
        {
            if (_cjkFont != null || _fontScanDone)
            {
                return;
            }

            if (Time.unscaledTime < _nextScan)
            {
                return;
            }

            _nextScan = Time.unscaledTime + 1f;
            TMP_FontAsset f = TryCreateFromBundledSource();
            if (f == null)
            {
                f = TryCreateFromOsFont();
            }

            if (f == null)
            {
                f = TryFindBundledCjkFont();
            }

            if (f != null)
            {
                _cjkFont = f;
                _fontScanDone = true;
                if (!_loggedZh)
                {
                    _loggedZh = true;
                    Plugin.Log.LogInfo("[Loc] Chinese UI font = '" + f.name + "'");
                }
            }
            else
            {
                // Retry for up to ~15 seconds (bundled assets may still be loading), then settle on English fallback.
                if (Time.unscaledTime > 15f)
                {
                    _fontScanDone = true;
                    Plugin.Log.LogWarning("[Loc] no complete Chinese TMP font available; UI falls back to English");
                }
            }
        }

        /// <summary>True when Chinese is requested and a complete CJK font is available.</summary>
        public static bool Zh
        {
            get
            {
                if (!ZhRequested)
                {
                    return false;
                }

                EnsureCjkFont();
                return _cjkFont != null;
            }
        }

        public static TMP_FontAsset Font
        {
            get
            {
                if (!ZhRequested)
                {
                    return DefaultFont;
                }

                EnsureCjkFont();
                return _cjkFont != null ? _cjkFont : DefaultFont;
            }
        }

        public static string T(string zh, string en)
        {
            return Zh ? zh : en;
        }
    }
}
