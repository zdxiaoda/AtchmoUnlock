using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AtchmoMod
{
    internal enum VideoRow
    {
        Upscaler,
        Quality,
        Sharpness,
        Msaa,
        Shadows,
        Textures,
        Anisotropic,
        Lod,
        CameraAA,
        VSync,
        FrameLimit,
        ShowFps,
        DebugConsole,
        Language
    }

    /// <summary>
    /// Runtime video / graphics settings.
    ///  - Upscaling: URP's built-in FSR 1.0 or bilinear filter with tiered render scales (plus RCAS sharpness).
    ///  - Regular quality: shadows, texture mip limit, anisotropic filtering, LOD bias, camera AA, VSync, FPS cap.
    /// Everything is applied at runtime to the game's UniversalRenderPipelineAsset(s) and QualitySettings and is
    /// saved to BepInEx\config\com.tacitly.atchnomod.cfg ([3. Graphics]).
    /// </summary>
    internal static class VideoSettings
    {
        public static readonly string[] UpscalerLabels = { "Off", "FSR 1.0", "Bilinear" };
        public static readonly string[] QualityLabels = { "Native 100%", "Ultra Quality 77%", "Quality 67%", "Balanced 59%", "Performance 50%", "Ultra Performance 33%" };
        private static readonly float[] QualityScales = { 1f, 0.77f, 0.67f, 0.59f, 0.50f, 0.333f };
        public static readonly int[] MsaaValues = { 1, 2, 4, 8 };
        public static readonly string[] ShadowsLabels = { "Default", "Off", "Low", "Medium", "High", "Ultra" };
        public static readonly string[] TexturesLabels = { "Default", "Full", "High", "Medium", "Low" };
        public static readonly string[] AnisoLabels = { "Default", "Off", "Per Texture", "Force On" };
        public static readonly string[] LodLabels = { "Default", "Low", "Medium", "High", "Ultra" };
        public static readonly string[] CameraAALabels = { "Default", "Off", "FXAA", "SMAA" };
        public static readonly string[] VSyncLabels = { "Default", "Off", "On" };
        public static readonly string[] FrameLimitLabels = { "Default", "30", "60", "90", "120", "144", "240", "Unlimited" };

        private static readonly string[] UpscalerLabelsZh = { "关闭", "FSR 1.0", "双线性" };
        private static readonly string[] QualityLabelsZh = { "原生 100%", "超高质量 77%", "质量 67%", "均衡 59%", "性能 50%", "超高性能 33%" };
        private static readonly string[] ShadowsLabelsZh = { "默认", "关闭", "低", "中", "高", "超高" };
        private static readonly string[] TexturesLabelsZh = { "默认", "完整", "高", "中", "低" };
        private static readonly string[] AnisoLabelsZh = { "默认", "关闭", "逐纹理", "强制开启" };
        private static readonly string[] LodLabelsZh = { "默认", "低", "中", "高", "超高" };
        private static readonly string[] CameraAALabelsZh = { "默认", "关闭", "FXAA", "SMAA" };
        private static readonly string[] VSyncLabelsZh = { "默认", "关闭", "开启" };
        private static readonly string[] FrameLimitLabelsZh = { "默认", "30", "60", "90", "120", "144", "240", "不限" };

        private sealed class ShadowPreset
        {
            public float Distance;
            public int Cascades;
            public int Resolution;
            public ShadowPreset(float distance, int cascades, int resolution)
            {
                Distance = distance;
                Cascades = cascades;
                Resolution = resolution;
            }
        }

        private static readonly ShadowPreset[] ShadowPresets =
        {
            null, // Default = restore captured values
            new ShadowPreset(0f, 1, 256),
            new ShadowPreset(12f, 1, 512),
            new ShadowPreset(25f, 2, 1024),
            new ShadowPreset(45f, 4, 2048),
            new ShadowPreset(80f, 4, 4096)
        };

        private sealed class UrpState
        {
            public UniversalRenderPipelineAsset Asset;
            public bool Captured;
            public float RenderScale;
            public UpscalingFilterSelection Filter;
            public bool FsrOverride;
            public float FsrSharpness;
            public int Msaa;
            public float ShadowDistance;
            public int ShadowCascades;
            public int MainShadowRes;
            public int AdditionalShadowRes;
            public int AdditionalTierLow;
            public int AdditionalTierMedium;
            public int AdditionalTierHigh;
        }

        private static readonly List<UrpState> _states = new List<UrpState>();
        private static bool _initDone;
        private static bool _capturedGlobals;
        private static AnisotropicFiltering _origAniso;
        private static int _origTextureLimit;
        private static float _origLodBias;
        private static int _origVSync;
        private static int _origTargetFps;
        private static float _nextCameraAATick;
        private static readonly Dictionary<int, AntialiasingMode> _origCameraAA = new Dictionary<int, AntialiasingMode>();

        private static readonly FieldInfo MainShadowResField = typeof(UniversalRenderPipelineAsset).GetField("m_MainLightShadowmapResolution", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo AdditionalShadowResField = typeof(UniversalRenderPipelineAsset).GetField("m_AdditionalLightsShadowmapResolution", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo AdditionalTierLowField = typeof(UniversalRenderPipelineAsset).GetField("m_AdditionalLightsShadowResolutionTierLow", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo AdditionalTierMediumField = typeof(UniversalRenderPipelineAsset).GetField("m_AdditionalLightsShadowResolutionTierMedium", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo AdditionalTierHighField = typeof(UniversalRenderPipelineAsset).GetField("m_AdditionalLightsShadowResolutionTierHigh", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static bool Ready => _initDone;
        public static bool FsrActive => UpscalerIndex() == 1 && EffectiveScale < 0.999f;
        public static bool UpscaleActive => UpscalerIndex() != 0 && EffectiveScale < 0.999f;
        public static bool BilinearActive => UpscalerIndex() == 2 && EffectiveScale < 0.999f;
        public static float Sharpness => Mathf.Clamp01(Plugin.Cfg.Sharpness.Value);
        public static float RenderScale => QualityScales[QualityIndex()];
        public static float EffectiveScale => UpscalerIndex() == 0 ? 1f : RenderScale;
        public static int ConfiguredMsaa => NearestMsaa(Plugin.Cfg.Msaa.Value);
        public static int EffectiveMsaa => FsrActive ? 1 : ConfiguredMsaa;
        public static string QualityLabel => QualityLabels[QualityIndex()];
        public static string QualityLabelDisplay => Loc.Zh ? QualityLabelsZh[QualityIndex()] : QualityLabels[QualityIndex()];
        public static string LanguageValue => string.Equals(Plugin.Cfg.Language.Value, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "zh";
        public static string LanguageLabel => Loc.ZhRequested ? "中文" : "English";
        public static string FsrStatus => FsrActive ? "FSR 1.0 " + (EffectiveScale * 100f).ToString("0") + "%" : (BilinearActive ? "Bilinear " + (EffectiveScale * 100f).ToString("0") + "%" : "OFF");

        // ------------------------------------------------------------------------------------
        // Config parsing helpers
        // ------------------------------------------------------------------------------------
        private static int IndexOf(string[] labels, string value, int fallback = 0)
        {
            if (value != null)
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    if (string.Equals(labels[i], value.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            return fallback;
        }

        private static string Normalize(ConfigEntry<string> entry, string[] labels, int fallbackIndex = 0)
        {
            int idx = IndexOf(labels, entry.Value, -1);
            if (idx < 0)
            {
                idx = fallbackIndex;
                entry.Value = labels[idx];
            }

            return labels[idx];
        }

        private static string NormalizeConfig()
        {
            bool changed = false;
            changed |= EnsureOption(Plugin.Cfg.Upscaler, UpscalerLabels, 1);
            changed |= EnsureOption(Plugin.Cfg.QualityPreset, QualityLabels, 2);
            changed |= EnsureOption(Plugin.Cfg.Shadows, ShadowsLabels, 0);
            changed |= EnsureOption(Plugin.Cfg.Textures, TexturesLabels, 0);
            changed |= EnsureOption(Plugin.Cfg.Anisotropic, AnisoLabels, 0);
            changed |= EnsureOption(Plugin.Cfg.Lod, LodLabels, 0);
            changed |= EnsureOption(Plugin.Cfg.CameraAA, CameraAALabels, 0);
            changed |= EnsureOption(Plugin.Cfg.VSync, VSyncLabels, 0);
            changed |= EnsureOption(Plugin.Cfg.FrameLimit, FrameLimitLabels, 0);
            if (!string.Equals(Plugin.Cfg.Language.Value, "zh", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Plugin.Cfg.Language.Value, "en", StringComparison.OrdinalIgnoreCase))
            {
                Plugin.Cfg.Language.Value = "zh";
                changed = true;
            }

            if (changed)
            {
                Plugin.Cfg.Save();
            }

            return null;
        }

        private static bool EnsureOption(BepInEx.Configuration.ConfigEntry<string> entry, string[] labels, int fallbackIndex)
        {
            int idx = IndexOf(labels, entry.Value, -1);
            if (idx >= 0)
            {
                return false;
            }

            entry.Value = labels[Mathf.Clamp(fallbackIndex, 0, labels.Length - 1)];
            return true;
        }

        private static int UpscalerIndex()
        {
            return IndexOf(UpscalerLabels, Plugin.Cfg.Upscaler.Value, 1);
        }

        private static int QualityIndex()
        {
            return IndexOf(QualityLabels, Plugin.Cfg.QualityPreset.Value, 2);
        }

        private static int NearestMsaa(int value)
        {
            int best = 4;
            int bestDist = int.MaxValue;
            foreach (int v in MsaaValues)
            {
                int d = Math.Abs(v - value);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = v;
                }
            }

            return best;
        }

        // ------------------------------------------------------------------------------------
        // URP asset discovery / capture
        // ------------------------------------------------------------------------------------
        private static void EnsureAssets()
        {
            var found = new List<UniversalRenderPipelineAsset>();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset cur)
            {
                found.Add(cur);
            }

            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset q && !found.Contains(q))
            {
                found.Add(q);
            }

            foreach (UniversalRenderPipelineAsset a in Resources.FindObjectsOfTypeAll<UniversalRenderPipelineAsset>())
            {
                if (a != null && !found.Contains(a))
                {
                    found.Add(a);
                }
            }

            foreach (UniversalRenderPipelineAsset a in found)
            {
                if (_states.All(s => s.Asset != a))
                {
                    var st = new UrpState { Asset = a };
                    CaptureUrp(st);
                    _states.Add(st);
                }
            }
        }

        private static int ReadShadowEnum(FieldInfo fi, UniversalRenderPipelineAsset a, int fallback)
        {
            try
            {
                object v = fi?.GetValue(a);
                return v == null ? fallback : Convert.ToInt32(v, CultureInfo.InvariantCulture);
            }
            catch
            {
                return fallback;
            }
        }

        private static int ReadShadowInt(FieldInfo fi, UniversalRenderPipelineAsset a, int fallback)
        {
            try
            {
                object v = fi?.GetValue(a);
                return v == null ? fallback : Convert.ToInt32(v, CultureInfo.InvariantCulture);
            }
            catch
            {
                return fallback;
            }
        }

        private static void CaptureUrp(UrpState s)
        {
            if (s.Captured)
            {
                return;
            }

            UniversalRenderPipelineAsset a = s.Asset;
            s.RenderScale = a.renderScale;
            s.Filter = a.upscalingFilter;
            s.FsrOverride = a.fsrOverrideSharpness;
            s.FsrSharpness = a.fsrSharpness;
            s.Msaa = a.msaaSampleCount;
            s.ShadowDistance = a.shadowDistance;
            s.ShadowCascades = a.shadowCascadeCount;
            s.MainShadowRes = ReadShadowEnum(MainShadowResField, a, a.mainLightShadowmapResolution);
            s.AdditionalShadowRes = ReadShadowEnum(AdditionalShadowResField, a, a.additionalLightsShadowmapResolution);
            s.AdditionalTierLow = ReadShadowInt(AdditionalTierLowField, a, a.additionalLightsShadowResolutionTierLow);
            s.AdditionalTierMedium = ReadShadowInt(AdditionalTierMediumField, a, a.additionalLightsShadowResolutionTierMedium);
            s.AdditionalTierHigh = ReadShadowInt(AdditionalTierHighField, a, a.additionalLightsShadowResolutionTierHigh);
            s.Captured = true;
        }

        private static void CaptureGlobals()
        {
            if (_capturedGlobals)
            {
                return;
            }

            _origAniso = QualitySettings.anisotropicFiltering;
            _origTextureLimit = QualitySettings.globalTextureMipmapLimit;
            _origLodBias = QualitySettings.lodBias;
            _origVSync = QualitySettings.vSyncCount;
            _origTargetFps = Application.targetFrameRate;
            _capturedGlobals = true;
            Plugin.Log.LogInfo($"[Video] original QualitySettings: aniso={_origAniso} textureMipLimit={_origTextureLimit} lodBias={_origLodBias:F2} vsync={_origVSync} targetFps={_origTargetFps} qualityLevel={QualitySettings.GetQualityLevel()}");
        }

        // ------------------------------------------------------------------------------------
        // Lifecycle
        // ------------------------------------------------------------------------------------
        private static bool _startupLogged;

        public static void TryStartupInit()
        {
            if (_initDone)
            {
                return;
            }

            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                return;
            }

            _initDone = true;
            NormalizeConfig();
            EnsureAssets();
            CaptureGlobals();
            Apply();

            if (!_startupLogged)
            {
                _startupLogged = true;
                LogOriginal();
                Plugin.Log.LogInfo($"[Video] {StatusText()}");
                Plugin.Log.LogInfo($"[Video] settings: {FullSummary()}");
            }
        }

        /// <summary>Periodic low-frequency re-apply for camera AA override (camera objects are recreated per scene).</summary>
        public static void Tick()
        {
            if (!_initDone)
            {
                return;
            }

            int aa = IndexOf(CameraAALabels, Plugin.Cfg.CameraAA.Value, 0);
            if (aa == 0)
            {
                return;
            }

            if (Time.unscaledTime < _nextCameraAATick)
            {
                return;
            }

            _nextCameraAATick = Time.unscaledTime + 0.5f;
            try
            {
                ApplyCameraAAOverride(aa);
            }
            catch
            {
            }
        }

        public static void Apply()
        {
            EnsureAssets();
            if (!_capturedGlobals)
            {
                CaptureGlobals();
            }

            foreach (UrpState s in _states)
            {
                ApplyUrp(s);
            }

            ApplyGlobals();
            ApplyCameraAAOverride(IndexOf(CameraAALabels, Plugin.Cfg.CameraAA.Value, 0));
        }

        private static void ApplyUrp(UrpState s)
        {
            CaptureUrp(s);
            UniversalRenderPipelineAsset a = s.Asset;
            int upIdx = UpscalerIndex();
            float scale = QualityScales[QualityIndex()];
            float sharp = NormalizeFloat(Plugin.Cfg.Sharpness);

            // Render scale + upscaling filter
            if (upIdx == 0)
            {
                a.renderScale = 1f;
                a.upscalingFilter = UpscalingFilterSelection.Linear;
                a.fsrOverrideSharpness = s.FsrOverride;
                a.fsrSharpness = s.FsrSharpness;
            }
            else
            {
                a.renderScale = Mathf.Clamp(scale, 0.25f, 1f);
                bool fsr = upIdx == 1 && scale < 0.999f;
                a.upscalingFilter = fsr ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Linear;
                if (fsr)
                {
                    a.fsrOverrideSharpness = true;
                    a.fsrSharpness = sharp;
                }
                else
                {
                    a.fsrOverrideSharpness = s.FsrOverride;
                    a.fsrSharpness = s.FsrSharpness;
                }
            }

            // URP FSR 1.0 expects non-MSAA targets; restore chosen MSAA when FSR is not active.
            bool fsrNow = upIdx == 1 && scale < 0.999f;
            int msaa = fsrNow ? 1 : ConfiguredMsaa;
            if (a.msaaSampleCount != msaa)
            {
                a.msaaSampleCount = msaa;
            }

            ApplyShadows(s);
        }

        private static float NormalizeFloat(BepInEx.Configuration.ConfigEntry<float> entry)
        {
            return Mathf.Clamp01(entry.Value);
        }

        private static void SetShadowEnum(FieldInfo fi, UniversalRenderPipelineAsset a, int value)
        {
            if (fi == null)
            {
                return;
            }

            try
            {
                Type t = fi.FieldType;
                object v = t.IsEnum ? Enum.ToObject(t, value) : (object)value;
                fi.SetValue(a, v);
            }
            catch
            {
            }
        }

        private static void ApplyShadows(UrpState s)
        {
            UniversalRenderPipelineAsset a = s.Asset;
            int idx = IndexOf(ShadowsLabels, Plugin.Cfg.Shadows.Value, 0);
            if (idx <= 0)
            {
                a.shadowDistance = s.ShadowDistance;
                if (a.shadowCascadeCount != s.ShadowCascades)
                {
                    a.shadowCascadeCount = s.ShadowCascades;
                }

                SetShadowEnum(MainShadowResField, a, s.MainShadowRes);
                SetShadowEnum(AdditionalShadowResField, a, s.AdditionalShadowRes);
                SetShadowInt(AdditionalTierLowField, a, s.AdditionalTierLow);
                SetShadowInt(AdditionalTierMediumField, a, s.AdditionalTierMedium);
                SetShadowInt(AdditionalTierHighField, a, s.AdditionalTierHigh);
                return;
            }

            ShadowPreset p = ShadowPresets[Mathf.Clamp(idx, 1, ShadowPresets.Length - 1)];
            a.shadowDistance = p.Distance;
            int cascades = Mathf.Clamp(p.Cascades, 1, 4);
            if (a.shadowCascadeCount != cascades)
            {
                a.shadowCascadeCount = cascades;
            }

            SetShadowEnum(MainShadowResField, a, p.Resolution);
            SetShadowEnum(AdditionalShadowResField, a, p.Resolution);
            SetShadowInt(AdditionalTierLowField, a, Mathf.Max(256, p.Resolution / 4));
            SetShadowInt(AdditionalTierMediumField, a, Mathf.Max(256, p.Resolution / 2));
            SetShadowInt(AdditionalTierHighField, a, p.Resolution);
        }

        private static void SetShadowInt(FieldInfo fi, UniversalRenderPipelineAsset a, int value)
        {
            if (fi == null || fi.FieldType != typeof(int))
            {
                return;
            }

            try
            {
                fi.SetValue(a, value);
            }
            catch
            {
            }
        }

        private static void ApplyGlobals()
        {
            // Textures
            int tex = IndexOf(TexturesLabels, Plugin.Cfg.Textures.Value, 0);
            QualitySettings.globalTextureMipmapLimit = tex <= 0 ? _origTextureLimit : Mathf.Clamp(tex - 1, 0, 3);

            // Anisotropic filtering
            int aniso = IndexOf(AnisoLabels, Plugin.Cfg.Anisotropic.Value, 0);
            switch (aniso)
            {
                case 1: QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; break;
                case 2: QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable; break; // Per Texture
                case 3: QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; break;
                default: QualitySettings.anisotropicFiltering = _origAniso; break;
            }

            // LOD bias
            int lod = IndexOf(LodLabels, Plugin.Cfg.Lod.Value, 0);
            switch (lod)
            {
                case 1: QualitySettings.lodBias = 0.5f; break;
                case 2: QualitySettings.lodBias = 1f; break;
                case 3: QualitySettings.lodBias = 2f; break;
                case 4: QualitySettings.lodBias = 4f; break;
                default: QualitySettings.lodBias = _origLodBias; break;
            }

            // VSync
            int vs = IndexOf(VSyncLabels, Plugin.Cfg.VSync.Value, 0);
            QualitySettings.vSyncCount = vs == 1 ? 0 : (vs == 2 ? 1 : _origVSync);

            // Frame rate cap
            int fl = IndexOf(FrameLimitLabels, Plugin.Cfg.FrameLimit.Value, 0);
            if (fl <= 0)
            {
                Application.targetFrameRate = _origTargetFps;
            }
            else if (FrameLimitLabels[fl] == "Unlimited")
            {
                Application.targetFrameRate = -1;
            }
            else if (int.TryParse(FrameLimitLabels[fl], out int fps))
            {
                Application.targetFrameRate = fps;
            }
        }

        private static void ApplyCameraAAOverride(int aaIndex)
        {
            if (aaIndex <= 0)
            {
                // restore any cameras we changed, in case the user switches back to Default
                if (_origCameraAA.Count == 0)
                {
                    return;
                }

                foreach (Camera c in Camera.allCameras)
                {
                    if (c == null)
                    {
                        continue;
                    }

                    if (c.TryGetComponent(out UniversalAdditionalCameraData d) && _origCameraAA.TryGetValue(c.GetInstanceID(), out AntialiasingMode orig))
                    {
                        d.antialiasing = orig;
                    }
                }

                _origCameraAA.Clear();
                return;
            }

            AntialiasingMode mode = aaIndex == 1 ? AntialiasingMode.None :
                aaIndex == 2 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            foreach (Camera c in Camera.allCameras)
            {
                if (c == null || c.depth >= 90f)
                {
                    continue;
                }

                if (!c.TryGetComponent(out UniversalAdditionalCameraData d))
                {
                    continue;
                }

                int id = c.GetInstanceID();
                if (!_origCameraAA.ContainsKey(id))
                {
                    _origCameraAA[id] = d.antialiasing;
                }

                if (d.antialiasing != mode)
                {
                    d.antialiasing = mode;
                }
            }
        }

        // ------------------------------------------------------------------------------------
        // UI / command helpers
        // ------------------------------------------------------------------------------------
        public static string GetRowLabel(VideoRow row)
        {
            switch (row)
            {
                case VideoRow.Upscaler: return "Upscaler";
                case VideoRow.Quality: return "Upscale quality";
                case VideoRow.Sharpness: return "FSR sharpness";
                case VideoRow.Msaa: return "MSAA";
                case VideoRow.Shadows: return "Shadows";
                case VideoRow.Textures: return "Texture quality";
                case VideoRow.Anisotropic: return "Anisotropic filter";
                case VideoRow.Lod: return "LOD detail";
                case VideoRow.CameraAA: return "Camera AA";
                case VideoRow.VSync: return "VSync";
                case VideoRow.FrameLimit: return "Frame rate limit";
                case VideoRow.ShowFps: return "Show FPS";
                case VideoRow.DebugConsole: return "Debug console";
                case VideoRow.Language: return "Language";
            }

            return row.ToString();
        }

        public static string GetRowLabelDisplay(VideoRow row)
        {
            if (!Loc.Zh)
            {
                return GetRowLabel(row);
            }

            switch (row)
            {
                case VideoRow.Upscaler: return "超分辨率";
                case VideoRow.Quality: return "超分档位";
                case VideoRow.Sharpness: return "FSR 锐度";
                case VideoRow.Msaa: return "MSAA 抗锯齿";
                case VideoRow.Shadows: return "阴影质量";
                case VideoRow.Textures: return "纹理质量";
                case VideoRow.Anisotropic: return "各向异性过滤";
                case VideoRow.Lod: return "LOD 细节";
                case VideoRow.CameraAA: return "相机抗锯齿";
                case VideoRow.VSync: return "垂直同步";
                case VideoRow.FrameLimit: return "帧率上限";
                case VideoRow.ShowFps: return "显示帧率";
                case VideoRow.DebugConsole: return "底部控制台";
                case VideoRow.Language: return "界面语言";
            }

            return GetRowLabel(row);
        }

        public static string GetRowValue(VideoRow row, out bool active)
        {
            active = true;
            switch (row)
            {
                case VideoRow.Upscaler:
                    return UpscalerLabels[UpscalerIndex()];
                case VideoRow.Quality:
                    return QualityLabels[QualityIndex()];
                case VideoRow.Sharpness:
                    active = FsrActive;
                    return Sharpness.ToString("0.00", CultureInfo.InvariantCulture);
                case VideoRow.Msaa:
                    return FsrActive ? "1x (forced by FSR)" : ConfiguredMsaa + "x";
                case VideoRow.Shadows:
                    return Normalize(Plugin.Cfg.Shadows, ShadowsLabels);
                case VideoRow.Textures:
                    return Normalize(Plugin.Cfg.Textures, TexturesLabels);
                case VideoRow.Anisotropic:
                    return Normalize(Plugin.Cfg.Anisotropic, AnisoLabels);
                case VideoRow.Lod:
                    return Normalize(Plugin.Cfg.Lod, LodLabels);
                case VideoRow.CameraAA:
                    return Normalize(Plugin.Cfg.CameraAA, CameraAALabels);
                case VideoRow.VSync:
                    return Normalize(Plugin.Cfg.VSync, VSyncLabels);
                case VideoRow.FrameLimit:
                    return Normalize(Plugin.Cfg.FrameLimit, FrameLimitLabels);
                case VideoRow.ShowFps:
                    return Plugin.Cfg.ShowFps.Value ? "On" : "Off";
                case VideoRow.DebugConsole:
                    return Plugin.Cfg.ShowDebugConsole.Value ? "On" : "Off";
                case VideoRow.Language:
                    return LanguageValue;
            }

            return "";
        }

        public static string GetRowValueDisplay(VideoRow row, out bool active)
        {
            string en = GetRowValue(row, out active);
            if (!Loc.Zh)
            {
                return row == VideoRow.Language ? "English" : en;
            }

            switch (row)
            {
                case VideoRow.Upscaler:
                    return UpscalerLabelsZh[Mathf.Clamp(UpscalerIndex(), 0, UpscalerLabelsZh.Length - 1)];
                case VideoRow.Quality:
                    return QualityLabelsZh[Mathf.Clamp(QualityIndex(), 0, QualityLabelsZh.Length - 1)];
                case VideoRow.Sharpness:
                    active = FsrActive;
                    return Sharpness.ToString("0.00", CultureInfo.InvariantCulture);
                case VideoRow.Msaa:
                    active = true;
                    return FsrActive ? "1x（FSR 强制）" : ConfiguredMsaa + "x";
                case VideoRow.Shadows:
                    return ShadowsLabelsZh[Mathf.Clamp(IndexOf(ShadowsLabels, Plugin.Cfg.Shadows.Value, 0), 0, ShadowsLabelsZh.Length - 1)];
                case VideoRow.Textures:
                    return TexturesLabelsZh[Mathf.Clamp(IndexOf(TexturesLabels, Plugin.Cfg.Textures.Value, 0), 0, TexturesLabelsZh.Length - 1)];
                case VideoRow.Anisotropic:
                    return AnisoLabelsZh[Mathf.Clamp(IndexOf(AnisoLabels, Plugin.Cfg.Anisotropic.Value, 0), 0, AnisoLabelsZh.Length - 1)];
                case VideoRow.Lod:
                    return LodLabelsZh[Mathf.Clamp(IndexOf(LodLabels, Plugin.Cfg.Lod.Value, 0), 0, LodLabelsZh.Length - 1)];
                case VideoRow.CameraAA:
                    return CameraAALabelsZh[Mathf.Clamp(IndexOf(CameraAALabels, Plugin.Cfg.CameraAA.Value, 0), 0, CameraAALabelsZh.Length - 1)];
                case VideoRow.VSync:
                    return VSyncLabelsZh[Mathf.Clamp(IndexOf(VSyncLabels, Plugin.Cfg.VSync.Value, 0), 0, VSyncLabelsZh.Length - 1)];
                case VideoRow.FrameLimit:
                    return FrameLimitLabelsZh[Mathf.Clamp(IndexOf(FrameLimitLabels, Plugin.Cfg.FrameLimit.Value, 0), 0, FrameLimitLabelsZh.Length - 1)];
                case VideoRow.ShowFps:
                    return Plugin.Cfg.ShowFps.Value ? "开启" : "关闭";
                case VideoRow.DebugConsole:
                    return Plugin.Cfg.ShowDebugConsole.Value ? "开启" : "关闭";
                case VideoRow.Language:
                    return "中文";
            }

            return en;
        }

        public static string StatusTextDisplay()
        {
            if (!Loc.Zh)
            {
                return StatusText();
            }

            if (FsrActive)
            {
                return $"FSR 1.0  {QualityLabelsZh[QualityIndex()]}  锐度 {Sharpness.ToString("0.00", CultureInfo.InvariantCulture)}  MSAA 1x";
            }

            if (BilinearActive)
            {
                return $"双线性  {QualityLabelsZh[QualityIndex()]}  MSAA {EffectiveMsaa}x";
            }

            return $"超分关闭（原生 100%）  MSAA {EffectiveMsaa}x";
        }

        public static bool TryParseRow(string token, out VideoRow row)
        {
            switch ((token ?? "").Trim().ToLowerInvariant())
            {
                case "upscaler":
                case "upscale":
                case "scale":
                    row = VideoRow.Upscaler; return true;
                case "quality":
                case "preset":
                case "qualitypreset":
                    row = VideoRow.Quality; return true;
                case "sharpness":
                case "sharp":
                    row = VideoRow.Sharpness; return true;
                case "msaa":
                    row = VideoRow.Msaa; return true;
                case "shadows":
                case "shadow":
                    row = VideoRow.Shadows; return true;
                case "textures":
                case "texture":
                case "tex":
                    row = VideoRow.Textures; return true;
                case "anisotropic":
                case "aniso":
                    row = VideoRow.Anisotropic; return true;
                case "lod":
                    row = VideoRow.Lod; return true;
                case "cameraaa":
                case "camera-aa":
                case "aa":
                    row = VideoRow.CameraAA; return true;
                case "vsync":
                    row = VideoRow.VSync; return true;
                case "framelimit":
                case "fps":
                case "limit":
                    row = VideoRow.FrameLimit; return true;
                case "showfps":
                case "fpsdisplay":
                case "fpscounter":
                    row = VideoRow.ShowFps; return true;
                case "debugconsole":
                case "debugfield":
                case "console":
                case "bottomconsole":
                    row = VideoRow.DebugConsole; return true;
                case "language":
                case "lang":
                case "locale":
                    row = VideoRow.Language; return true;
            }

            row = VideoRow.Upscaler;
            return false;
        }

        private static int ParseLabel(string[] labels, string raw, int fallback = -1)
        {
            raw = (raw ?? "").Trim();
            if (raw.Length == 0)
            {
                return fallback;
            }

            for (int i = 0; i < labels.Length; i++)
            {
                if (string.Equals(labels[i], raw, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i].StartsWith(raw, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i].IndexOf(raw, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return i;
                }
            }

            return fallback;
        }

        public static bool SetValue(VideoRow row, string raw)
        {
            if (!_initDone)
            {
                TryStartupInit();
            }

            raw = (raw ?? "").Trim();
            bool ok = true;
            switch (row)
            {
                case VideoRow.Upscaler:
                {
                    string r = raw.ToLowerInvariant();
                    int idx = r == "off" || r == "0" ? 0 :
                        (r == "fsr" || r == "fsr1" || r == "fsr 1.0" || r == "fsr1.0" || r == "1" ? 1 :
                        (r == "linear" || r == "bilinear" || r == "2" ? 2 : -1));
                    if (idx < 0)
                    {
                        ok = false;
                        break;
                    }

                    Plugin.Cfg.Upscaler.Value = UpscalerLabels[idx];
                    if (idx == 0)
                    {
                        Plugin.Cfg.QualityPreset.Value = QualityLabels[0];
                    }
                    else if (QualityIndex() == 0)
                    {
                        Plugin.Cfg.QualityPreset.Value = QualityLabels[2];
                    }

                    break;
                }
                case VideoRow.Quality:
                {
                    int idx = ParsePreset(raw);
                    if (idx < 0)
                    {
                        ok = false;
                        break;
                    }

                    Plugin.Cfg.QualityPreset.Value = QualityLabels[idx];
                    if (idx == 0)
                    {
                        Plugin.Cfg.Upscaler.Value = UpscalerLabels[0];
                    }
                    else if (UpscalerIndex() == 0)
                    {
                        Plugin.Cfg.Upscaler.Value = UpscalerLabels[1];
                    }

                    break;
                }
                case VideoRow.Sharpness:
                {
                    if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                    {
                        ok = false;
                        break;
                    }

                    Plugin.Cfg.Sharpness.Value = Mathf.Clamp01(v);
                    break;
                }
                case VideoRow.Msaa:
                {
                    if (!int.TryParse(raw, out int v))
                    {
                        ok = false;
                        break;
                    }

                    Plugin.Cfg.Msaa.Value = NearestMsaa(Mathf.Clamp(v, 1, 8));
                    break;
                }
                case VideoRow.Shadows: ok = SetOptionLabel(Plugin.Cfg.Shadows, ShadowsLabels, raw); break;
                case VideoRow.Textures: ok = SetOptionLabel(Plugin.Cfg.Textures, TexturesLabels, raw); break;
                case VideoRow.Anisotropic: ok = SetOptionLabel(Plugin.Cfg.Anisotropic, AnisoLabels, raw); break;
                case VideoRow.Lod: ok = SetOptionLabel(Plugin.Cfg.Lod, LodLabels, raw); break;
                case VideoRow.CameraAA: ok = SetOptionLabel(Plugin.Cfg.CameraAA, CameraAALabels, raw); break;
                case VideoRow.VSync: ok = SetOptionLabel(Plugin.Cfg.VSync, VSyncLabels, raw); break;
                case VideoRow.FrameLimit:
                {
                    int idx = ParseLabel(FrameLimitLabels, raw, -1);
                    if (idx < 0 && int.TryParse(raw, out int fps))
                    {
                        idx = IndexOf(FrameLimitLabels, fps.ToString(), -1);
                        if (idx < 0 && fps <= 0)
                        {
                            idx = IndexOf(FrameLimitLabels, "Unlimited", 7);
                        }
                    }

                    if (idx < 0)
                    {
                        ok = false;
                        break;
                    }

                    Plugin.Cfg.FrameLimit.Value = FrameLimitLabels[idx];
                    break;
                }
                case VideoRow.ShowFps:
                    if (!ParseBool(raw, out bool showFps))
                    {
                        ok = false;
                        break;
                    }

                    Plugin.Cfg.ShowFps.Value = showFps;
                    break;
                case VideoRow.DebugConsole:
                    if (!ParseBool(raw, out bool showConsole))
                    {
                        ok = false;
                        break;
                    }

                    Plugin.Cfg.ShowDebugConsole.Value = showConsole;
                    break;
                case VideoRow.Language:
                {
                    string r = raw.ToLowerInvariant();
                    if (r == "zh" || r == "cn" || r == "中文" || r == "chinese" || r == "1")
                    {
                        Plugin.Cfg.Language.Value = "zh";
                    }
                    else if (r == "en" || r == "english" || r == "英文" || r == "0")
                    {
                        Plugin.Cfg.Language.Value = "en";
                    }
                    else
                    {
                        ok = false;
                    }

                    break;
                }
            }

            if (!ok)
            {
                return false;
            }

            Apply();
            Plugin.Cfg.Save();
            Plugin.Log.LogInfo($"[Video] {GetRowLabel(row)} = {GetRowValue(row, out _)}   ({StatusText()})");
            return true;
        }

        private static bool ParseBool(string raw, out bool value)
        {
            switch ((raw ?? "").Trim().ToLowerInvariant())
            {
                case "on":
                case "true":
                case "1":
                case "yes":
                case "开":
                case "开启":
                    value = true;
                    return true;
                case "off":
                case "false":
                case "0":
                case "no":
                case "关":
                case "关闭":
                    value = false;
                    return true;
                default:
                    value = false;
                    return false;
            }
        }

        private static int ParsePreset(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return -1;
            }

            int idx = ParseLabel(QualityLabels, raw, -1);
            if (idx >= 0)
            {
                return idx;
            }

            if (float.TryParse(raw.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
            {
                if (v > 2f)
                {
                    v /= 100f;
                }

                int best = 0;
                float bestDist = float.MaxValue;
                for (int i = 0; i < QualityScales.Length; i++)
                {
                    float d = Mathf.Abs(QualityScales[i] - v);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = i;
                    }
                }

                if (bestDist < 0.08f)
                {
                    return best;
                }
            }

            return -1;
        }

        private static bool SetOptionLabel(BepInEx.Configuration.ConfigEntry<string> entry, string[] labels, string raw)
        {
            int idx = ParseLabel(labels, raw, -1);
            if (idx < 0)
            {
                return false;
            }

            entry.Value = labels[idx];
            return true;
        }

        public static void Step(VideoRow row, int dir)
        {
            if (!_initDone)
            {
                TryStartupInit();
            }

            if (dir == 0)
            {
                dir = 1;
            }

            bool changed = true;
            switch (row)
            {
                case VideoRow.Upscaler:
                {
                    int cur = UpscalerIndex();
                    int next = Wrap(cur + dir, UpscalerLabels.Length);
                    Plugin.Cfg.Upscaler.Value = UpscalerLabels[next];
                    if (next == 0)
                    {
                        Plugin.Cfg.QualityPreset.Value = QualityLabels[0];
                    }
                    else if (QualityIndex() == 0)
                    {
                        Plugin.Cfg.QualityPreset.Value = QualityLabels[2];
                    }

                    break;
                }
                case VideoRow.Quality:
                {
                    int next = Wrap(QualityIndex() + dir, QualityLabels.Length);
                    Plugin.Cfg.QualityPreset.Value = QualityLabels[next];
                    if (next == 0)
                    {
                        Plugin.Cfg.Upscaler.Value = UpscalerLabels[0];
                    }
                    else if (UpscalerIndex() == 0)
                    {
                        Plugin.Cfg.Upscaler.Value = UpscalerLabels[1];
                    }

                    break;
                }
                case VideoRow.Sharpness:
                {
                    float v = Mathf.Clamp01(Sharpness + dir * 0.05f);
                    v = Mathf.Round(v * 20f) / 20f;
                    Plugin.Cfg.Sharpness.Value = v;
                    break;
                }
                case VideoRow.Msaa:
                {
                    int cur = Array.IndexOf(MsaaValues, ConfiguredMsaa);
                    if (cur < 0)
                    {
                        cur = 2;
                    }

                    int next = Wrap(cur + dir, MsaaValues.Length);
                    Plugin.Cfg.Msaa.Value = MsaaValues[next];
                    break;
                }
                case VideoRow.Shadows: changed = StepOption(Plugin.Cfg.Shadows, ShadowsLabels, dir); break;
                case VideoRow.Textures: changed = StepOption(Plugin.Cfg.Textures, TexturesLabels, dir); break;
                case VideoRow.Anisotropic: changed = StepOption(Plugin.Cfg.Anisotropic, AnisoLabels, dir); break;
                case VideoRow.Lod: changed = StepOption(Plugin.Cfg.Lod, LodLabels, dir); break;
                case VideoRow.CameraAA: changed = StepOption(Plugin.Cfg.CameraAA, CameraAALabels, dir); break;
                case VideoRow.VSync: changed = StepOption(Plugin.Cfg.VSync, VSyncLabels, dir); break;
                case VideoRow.FrameLimit: changed = StepOption(Plugin.Cfg.FrameLimit, FrameLimitLabels, dir); break;
                case VideoRow.ShowFps:
                    Plugin.Cfg.ShowFps.Value = !Plugin.Cfg.ShowFps.Value;
                    break;
                case VideoRow.DebugConsole:
                    Plugin.Cfg.ShowDebugConsole.Value = !Plugin.Cfg.ShowDebugConsole.Value;
                    break;
                case VideoRow.Language:
                    Plugin.Cfg.Language.Value = Loc.ZhRequested ? "en" : "zh";
                    break;
            }

            if (!changed)
            {
                return;
            }

            if (row == VideoRow.CameraAA)
            {
                // if switching back to Default, restore captured cameras; Apply() handles it
            }

            Apply();
            Plugin.Cfg.Save();
            Plugin.Log.LogInfo($"[Video] {GetRowLabel(row)} = {GetRowValue(row, out _)}   ({StatusText()})");
        }

        private static int Wrap(int x, int n)
        {
            return ((x % n) + n) % n;
        }

        private static bool StepOption(BepInEx.Configuration.ConfigEntry<string> entry, string[] labels, int dir)
        {
            int cur = IndexOf(labels, entry.Value, 0);
            int next = Wrap(cur + dir, labels.Length);
            if (next == cur)
            {
                return false;
            }

            entry.Value = labels[next];
            return true;
        }

        public static void ToggleFsr()
        {
            if (!_initDone)
            {
                TryStartupInit();
            }

            if (FsrActive)
            {
                Plugin.Cfg.Upscaler.Value = UpscalerLabels[0];
                Plugin.Cfg.QualityPreset.Value = QualityLabels[0];
            }
            else
            {
                Plugin.Cfg.Upscaler.Value = UpscalerLabels[1];
                if (QualityIndex() == 0)
                {
                    Plugin.Cfg.QualityPreset.Value = QualityLabels[2];
                }
            }

            Apply();
            Plugin.Cfg.Save();
            Plugin.Log.LogInfo($"[Video] F5 -> {StatusText()}");
        }

        public static void CycleQuality()
        {
            if (!_initDone)
            {
                TryStartupInit();
            }

            Step(VideoRow.Quality, 1);
        }

        public static string StatusText()
        {
            int msaa = EffectiveMsaa;
            if (FsrActive)
            {
                return $"FSR 1.0 {QualityLabel} sharp {Sharpness.ToString("0.00", CultureInfo.InvariantCulture)} MSAA {msaa}x";
            }

            if (BilinearActive)
            {
                return $"Bilinear {QualityLabel} MSAA {msaa}x";
            }

            return $"Upscaler OFF (native 100%) MSAA {msaa}x";
        }

        public static string FullSummary()
        {
            return $"upscaler={UpscalerLabels[UpscalerIndex()]} quality={QualityLabels[QualityIndex()]} sharpness={Sharpness.ToString("0.00", CultureInfo.InvariantCulture)} " +
                   $"msaa={ConfiguredMsaa} (effective {EffectiveMsaa}) shadows={Normalize(Plugin.Cfg.Shadows, ShadowsLabels)} textures={Normalize(Plugin.Cfg.Textures, TexturesLabels)} " +
                   $"aniso={Normalize(Plugin.Cfg.Anisotropic, AnisoLabels)} lod={Normalize(Plugin.Cfg.Lod, LodLabels)} cameraAA={Normalize(Plugin.Cfg.CameraAA, CameraAALabels)} " +
                   $"vsync={Normalize(Plugin.Cfg.VSync, VSyncLabels)} frameLimit={Normalize(Plugin.Cfg.FrameLimit, FrameLimitLabels)} " +
                   $"showFps={Plugin.Cfg.ShowFps.Value} debugConsole={Plugin.Cfg.ShowDebugConsole.Value}";
        }

        public static void LogOriginal()
        {
            foreach (UrpState s in _states)
            {
                UniversalRenderPipelineAsset a = s.Asset;
                Plugin.Log.LogInfo($"[Video] asset '{a.name}' original: scale={s.RenderScale:F2} filter={s.Filter} fsrOverride={s.FsrOverride} fsrSharp={s.FsrSharpness:F2} " +
                                   $"msaa={s.Msaa} shadowDistance={s.ShadowDistance:F1} cascades={s.ShadowCascades} shadowRes={s.MainShadowRes}/{s.AdditionalShadowRes}");
            }
        }

        public static void LogStatus()
        {
            EnsureAssets();
            foreach (UrpState s in _states)
            {
                UniversalRenderPipelineAsset a = s.Asset;
                Plugin.Log.LogInfo($"[Video] asset '{a.name}' current: scale={a.renderScale:F2} filter={a.upscalingFilter} fsrOverride={a.fsrOverrideSharpness} fsrSharp={a.fsrSharpness:F2} " +
                                   $"msaa={a.msaaSampleCount} shadowDistance={a.shadowDistance:F1} cascades={a.shadowCascadeCount} shadowRes={ReadShadowEnum(MainShadowResField, a, a.mainLightShadowmapResolution)}/{ReadShadowEnum(AdditionalShadowResField, a, a.additionalLightsShadowmapResolution)}");
            }

            Plugin.Log.LogInfo($"[Video] globals: aniso={QualitySettings.anisotropicFiltering} textureMipLimit={QualitySettings.globalTextureMipmapLimit} lodBias={QualitySettings.lodBias:F2} " +
                               $"vsync={QualitySettings.vSyncCount} targetFps={Application.targetFrameRate}");
            Plugin.Log.LogInfo($"[Video] {FullSummary()}");
        }
    }
}
