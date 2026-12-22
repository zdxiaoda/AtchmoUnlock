using System;
using System.IO;
using System.Text;

namespace AtchmoMod.Patcher
{
    /// <summary>
    /// Settings read by the preloader patcher from BepInEx/config/AtchmoMod.patcher.ini.
    /// The default file is embedded in the patcher assembly (AtchmoMod.patcher.ini) and written on first run.
    /// </summary>
    internal sealed class PatcherSettings
    {
        public bool ForceOffline = true;
        public string MonitorMode = "Single";
        public bool DisableConfigOverrideRequest = true;
        public bool EnableErrorDetail = true;
        public bool DebugField = true;
        public bool UnlockArchiveLives = true;
        public bool UnlockSteamDlc = true;
        public bool HideRealtimeTab = true;
        public bool SkipWorldTimeSetup = true;
        public bool SkipSteam = true;
        public string SteamLanguage = "schinese";

        public static string ConfigPath
        {
            get
            {
                // <game>/BepInEx/patchers/AtchmoMod.Patcher.dll -> <game>/BepInEx/config/AtchmoMod.patcher.ini
                string patcherDir = Path.GetDirectoryName(typeof(PatcherSettings).Assembly.Location);
                string bepInExDir = Path.GetFullPath(Path.Combine(patcherDir ?? ".", ".."));
                return Path.Combine(bepInExDir, "config", "AtchmoMod.patcher.ini");
            }
        }

        private static string ReadEmbeddedDefault()
        {
            try
            {
                using (Stream stream = typeof(PatcherSettings).Assembly.GetManifestResourceStream("AtchmoMod.patcher.ini"))
                {
                    if (stream == null)
                    {
                        return string.Empty;
                    }

                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        return reader.ReadToEnd();
                    }
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public static PatcherSettings Load(out bool createdDefaultFile)
        {
            createdDefaultFile = false;
            string defaultContent = ReadEmbeddedDefault();
            string path = ConfigPath;
            string text = null;

            try
            {
                if (!File.Exists(path) && defaultContent.Length > 0)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, defaultContent, new UTF8Encoding(false));
                    createdDefaultFile = true;
                }

                if (File.Exists(path))
                {
                    text = File.ReadAllText(path);
                }
            }
            catch
            {
                // Read-only install: fall back to the embedded defaults.
            }

            if (string.IsNullOrEmpty(text))
            {
                text = defaultContent;
            }

            var s = new PatcherSettings();
            if (string.IsNullOrEmpty(text))
            {
                return s;
            }

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[')
                {
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();
                int comment = value.IndexOf(';');
                if (comment >= 0)
                {
                    value = value.Substring(0, comment).Trim();
                }

                switch (key.ToLowerInvariant())
                {
                    case "forceoffline": s.ForceOffline = ParseBool(value, s.ForceOffline); break;
                    case "monitormode": s.MonitorMode = NormalizeMonitorMode(value); break;
                    case "disableconfigoverriderequest": s.DisableConfigOverrideRequest = ParseBool(value, s.DisableConfigOverrideRequest); break;
                    case "enabledetail":
                    case "enableerrordetail": s.EnableErrorDetail = ParseBool(value, s.EnableErrorDetail); break;
                    case "debugfield": s.DebugField = ParseBool(value, s.DebugField); break;
                    case "unlockarchivelives": s.UnlockArchiveLives = ParseBool(value, s.UnlockArchiveLives); break;
                    case "unlocksteamdlc": s.UnlockSteamDlc = ParseBool(value, s.UnlockSteamDlc); break;
                    case "hiderealtimetab": s.HideRealtimeTab = ParseBool(value, s.HideRealtimeTab); break;
                    case "skipworldtimesetup": s.SkipWorldTimeSetup = ParseBool(value, s.SkipWorldTimeSetup); break;
                    case "skipsteam": s.SkipSteam = ParseBool(value, s.SkipSteam); break;
                    case "steamlanguage": s.SteamLanguage = NormalizeLanguage(value); break;
                }
            }

            return s;
        }

        private static bool ParseBool(string value, bool fallback)
        {
            switch (value.Trim().ToLowerInvariant())
            {
                case "true":
                case "1":
                case "yes":
                case "on":
                    return true;
                case "false":
                case "0":
                case "no":
                case "off":
                    return false;
                default:
                    return fallback;
            }
        }

        private static string NormalizeMonitorMode(string value)
        {
            switch (value.Trim().ToLowerInvariant())
            {
                case "single": return "Single";
                case "vr": return "VR";
                case "keep": return "Keep";
                default: return "Single";
            }
        }

        private static string NormalizeLanguage(string value)
        {
            switch (value.Trim().ToLowerInvariant())
            {
                case "japanese":
                case "ja":
                    return "japanese";
                case "english":
                case "en":
                    return "english";
                case "schinese":
                case "zh-hans":
                case "zh":
                    return "schinese";
                default:
                    return "schinese";
            }
        }
    }
}
