using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Playables;
using UserClient;
namespace AtchmoMod
{
    /// <summary>
    /// File-based command console polled from the PlayerLoop tick. Write lines to BepInEx\AtchmoMod.cmd while the
    /// game is running; they are consumed and executed (the file is emptied):
    ///
    ///   play 132010                 start archive live 132010 (use the archive live number)
    ///   freecam on|off|toggle       free camera (hotkey F in game)
    ///   follow on|off|toggle        semi-free follow camera: tracks the game camera, mouse = limited offset (hotkey B)
    ///   select 2 / jump / orbit     pick actor for free camera / jump in front / toggle orbit
    ///   pose x y z yaw pitch        place the free camera exactly
    ///   gfx [status]                show current video settings (hotkey F8 opens the in-game panel)
    ///   gfx menu                    open/toggle the in-game VIDEO SETTINGS panel
    ///   gfx <row> <value>           e.g. gfx upscaler fsr | gfx quality 67 | gfx msaa 4 | gfx shadows high
    ///                               rows: upscaler, quality, sharpness, msaa, shadows, textures, aniso, lod,
    ///                                     cameraaa, vsync, framelimit
    ///   fsr on|off|toggle|0.67      shorthand for FSR upscaler (hotkeys F5 / F6 in game)
    ///   fps on|off|toggle           show/hide the FPS counter (hotkey F9)
    ///   console on|off|toggle       show/hide the game's bottom debug input field (hotkey F10, default hidden)
    ///   seek <seconds|+seconds>     jump the live timeline forward / to an absolute time (debug)
    ///   shot name.png               save a screenshot of the game image to the game folder
    ///   diag [urp|cam|live|tracks|hud|loops]
    ///   enter 0 6 / open 0 6 / close  forwarded to the game's own debug command handler
    /// </summary>
    internal static class CommandConsole
    {
        private static string _path;
        private static DateTime _lastWriteUtc = DateTime.MinValue;
        private static long _lastLength = -1;
        private static float _nextPoll;
        private static bool _errorLogged;

        public static void Init(string path)
        {
            _path = path;
        }

        public static void Poll()
        {
            if (_path == null || UnityEngine.Time.unscaledTime < _nextPoll)
            {
                return;
            }

            _nextPoll = UnityEngine.Time.unscaledTime + 0.4f;

            try
            {
                if (!File.Exists(_path))
                {
                    return;
                }

                DateTime writeUtc = File.GetLastWriteTimeUtc(_path);
                long length = new FileInfo(_path).Length;
                if (length == 0 || (writeUtc == _lastWriteUtc && length == _lastLength))
                {
                    return;
                }

                _lastWriteUtc = writeUtc;
                _lastLength = length;

                string text = File.ReadAllText(_path);
                File.WriteAllText(_path, string.Empty, new UTF8Encoding(false));
                _lastLength = 0;

                foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim();
                    if (line.Length > 0)
                    {
                        Execute(line);
                    }
                }
            }
            catch (Exception e)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Plugin.Log.LogWarning("[Cmd] console error: " + e.Message);
                }
            }
        }

        private static void Execute(string line)
        {
            Plugin.Log.LogInfo("[Cmd] " + line);
            try
            {
                string[] a = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                string cmd = a[0].ToLowerInvariant();

                switch (cmd)
                {
                    case "diag":
                        Diag.Run(line);
                        return;

                    case "play":
                        if (a.Length > 1 && int.TryParse(a[1], out int liveNo))
                        {
                            PlayArchiveLive(liveNo);
                        }
                        else
                        {
                            Plugin.Log.LogWarning("[Cmd] usage: play <liveNumber>   e.g. play 132010");
                        }

                        return;

                    case "gfx":
                    case "video":
                        HandleGfx(a);
                        return;

                    case "fsr":
                        HandleFsr(a);
                        return;

                    case "seek":
                        HandleSeek(a);
                        return;

                    case "quit":
                        Plugin.Log.LogInfo("[Cmd] quit -> Application.Quit()");
                        Application.Quit();
                        return;

                    case "freecam":
                        if (a.Length > 1 && a[1].Equals("on", StringComparison.OrdinalIgnoreCase))
                        {
                            FreeCam.SetActive(true);
                        }
                        else if (a.Length > 1 && a[1].Equals("off", StringComparison.OrdinalIgnoreCase))
                        {
                            FreeCam.SetActive(false);
                        }
                        else
                        {
                            FreeCam.SetActive(!FreeCam.Active);
                        }

                        return;

                    case "follow":
                        HandleFollow(a);
                        return;

                    case "select":
                        if (a.Length > 1 && int.TryParse(a[1], out int sel))
                        {
                            FreeCam.SetSelectedActor(sel - 1);
                        }

                        return;

                    case "jump":
                        FreeCam.JumpToSelected();
                        return;

                    case "orbit":
                        FreeCam.ToggleOrbit();
                        return;

                    case "resetcam":
                        FreeCam.ResetPose();
                        return;

                    case "pose":
                        if (a.Length >= 6 &&
                            float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float px) &&
                            float.TryParse(a[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float py) &&
                            float.TryParse(a[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float pz) &&
                            float.TryParse(a[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float yaw) &&
                            float.TryParse(a[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float pitch))
                        {
                            FreeCam.SetPose(px, py, pz, yaw, pitch);
                        }
                        else
                        {
                            Plugin.Log.LogWarning("[Cmd] usage: pose x y z yaw pitch");
                        }

                        return;

                    case "shot":
                        string shotName = a.Length > 1 ? a[1] : "AtchmoMod_shot.png";
                        if (!shotName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        {
                            shotName += ".png";
                        }

                        ScreenshotService.Capture(shotName);
                        return;

                    case "hud":
                        Hud.Toggle();
                        return;

                    case "blackout":
                        ScreenshotService.SetUiBackdrop(a.Length > 1 && a[1].Equals("on", StringComparison.OrdinalIgnoreCase));
                        return;

                    case "fps":
                        HandleOnOff(a, () => Plugin.Cfg.ShowFps.Value, v =>
                        {
                            Plugin.Cfg.ShowFps.Value = v;
                            Plugin.Cfg.Save();
                        });
                        return;

                    case "console":
                    case "debugfield":
                        HandleOnOff(a, () => Plugin.Cfg.ShowDebugConsole.Value, v => BottomConsole.SetVisible(v));
                        return;

                    case "menu":
                        HandleMenu(a);
                        return;

                    case "exitlive":
                        DesktopMenu.ExitLive();
                        return;

                    case "pause":
                        DesktopMenu.TogglePause();
                        return;
                }

                Action<string> handler = GUI_Audience_DebugField.OnEnterCommand;
                if (handler == null)
                {
                    Plugin.Log.LogWarning("[Cmd] no debug command handler registered yet (not in the entrance lobby?)");
                    return;
                }

                handler(line);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[Cmd] '" + line + "' failed: " + e);
            }
        }

        private static void HandleOnOff(string[] a, System.Func<bool> get, System.Action<bool> set)
        {
            bool want;
            if (a.Length > 1 && a[1].Equals("on", StringComparison.OrdinalIgnoreCase))
            {
                want = true;
            }
            else if (a.Length > 1 && a[1].Equals("off", StringComparison.OrdinalIgnoreCase))
            {
                want = false;
            }
            else
            {
                want = !get();
            }

            set(want);
            Plugin.Log.LogInfo($"[Cmd] {a[0]} -> {(want ? "ON" : "OFF")}");
        }

        private static void HandleMenu(string[] a)
        {
            if (a.Length == 1)
            {
                DesktopMenu.Toggle();
                return;
            }

            string sub = a[1].ToLowerInvariant();
            switch (sub)
            {
                case "open": DesktopMenu.Open(); break;
                case "close": DesktopMenu.Close(); break;
                case "up": DesktopMenu.MoveSelection(-1); break;
                case "down": DesktopMenu.MoveSelection(1); break;
                case "ok": DesktopMenu.ActivateSelected(); break;
                case "resume":
                case "freecam":
                case "follow":
                case "pause":
                case "prev":
                case "next":
                case "video":
                case "exit": DesktopMenu.ActivateById(sub); break;
                default:
                    Plugin.Log.LogWarning("[Cmd] usage: menu [open|close|up|down|ok|resume|freecam|follow|pause|prev|next|video|exit]");
                    break;
            }
        }

        private static void HandleFollow(string[] a)
        {
            if (a.Length > 1 && a[1].Equals("off", StringComparison.OrdinalIgnoreCase))
            {
                FreeCam.SetFollow(false);
            }
            else if (a.Length > 1 && a[1].Equals("on", StringComparison.OrdinalIgnoreCase))
            {
                FreeCam.SetFollow(true);
            }
            else
            {
                FreeCam.ToggleFollow();
            }
        }

        private static void HandleGfx(string[] a)
        {
            if (a.Length == 1 || a[1].Equals("status", StringComparison.OrdinalIgnoreCase))
            {
                Plugin.Log.LogInfo("[Video] " + VideoSettings.StatusText() + " | " + VideoSettings.FullSummary());
                VideoSettings.LogStatus();
                return;
            }

            string sub = a[1].ToLowerInvariant();
            if (sub == "menu" || sub == "panel" || sub == "open")
            {
                if (sub == "open" || !VideoMenu.IsOpen)
                {
                    VideoMenu.Open();
                }
                else
                {
                    VideoMenu.Toggle();
                }

                return;
            }
            if (sub == "close")
            {
                VideoMenu.Close();
                return;
            }

            if (!VideoSettings.TryParseRow(a[1], out VideoRow row))
            {
                Plugin.Log.LogWarning("[Cmd] usage: gfx [status|menu|close|open|<row> <value>]");
                return;
            }

            if (a.Length < 3)
            {
                string val = VideoSettings.GetRowValue(row, out _);
                Plugin.Log.LogInfo($"[Video] {VideoSettings.GetRowLabel(row)} = {val}");
                return;
            }

            if (!VideoSettings.SetValue(row, a[2]))
            {
                Plugin.Log.LogWarning($"[Cmd] invalid value '{a[2]}' for {VideoSettings.GetRowLabel(row)}");
            }
        }

        private static void HandleFsr(string[] a)
        {
            if (a.Length == 1)
            {
                Plugin.Log.LogInfo("[Video] " + VideoSettings.StatusText());
                VideoSettings.LogStatus();
                return;
            }

            string arg = a[1].ToLowerInvariant();
            if (arg == "status")
            {
                Plugin.Log.LogInfo("[Video] " + VideoSettings.StatusText());
                VideoSettings.LogStatus();
            }
            else if (arg == "on")
            {
                VideoSettings.SetValue(VideoRow.Upscaler, "FSR 1.0");
            }
            else if (arg == "off")
            {
                VideoSettings.SetValue(VideoRow.Upscaler, "Off");
            }
            else if (arg == "toggle")
            {
                VideoSettings.ToggleFsr();
            }
            else if (float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out float scale))
            {
                VideoSettings.SetValue(VideoRow.Quality, scale.ToString("0.##", CultureInfo.InvariantCulture));
                if (!VideoSettings.FsrActive && scale < 0.999f)
                {
                    VideoSettings.SetValue(VideoRow.Upscaler, "FSR 1.0");
                }
            }
            else
            {
                Plugin.Log.LogWarning("[Cmd] usage: fsr [on|off|toggle|renderScale]   (or use: gfx <row> <value>)");
            }
        }

        private static void HandleSeek(string[] a)
        {
            LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
            PlayableDirector d = mgr == null ? null : mgr.playableDirector;
            if (d == null)
            {
                Plugin.Log.LogWarning("[Cmd] seek: no live timeline director");
                return;
            }

            if (a.Length < 2)
            {
                Plugin.Log.LogInfo($"[Cmd] seek: time={d.time:F2}/{d.duration:F2}");
                return;
            }

            bool relative = a[1].StartsWith("+") || a[1].StartsWith("-");
            if (!double.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double t))
            {
                Plugin.Log.LogWarning("[Cmd] usage: seek <seconds|+seconds>");
                return;
            }

            t = relative ? d.time + t : t;
            t = Math.Max(0.0, Math.Min(d.duration, t));
            d.time = t;
            d.Evaluate();

            // Offline playback's NetLive.AdjustPlayLoc() recomputes timeline.time from StandaloneStartTime every
            // frame, which would undo a debug seek immediately. Rebase that clock so the timeline stays at t.
            try
            {
                LiveSetup setup = mgr.liveSetup;
                NetRoom room = setup == null ? null : setup.Room;
                NetLive live = room == null ? null : room.Live;
                if (live != null)
                {
                    int playing = live.Playing;
                    double begin = live.GetSectionBeginTime(playing);
                    DateTime rebased = DateTime.Now - TimeSpan.FromSeconds(Math.Max(0.0, t - begin));
                    bool set = false;
                    var f = typeof(NetLive).GetField("StandaloneStartTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (f != null)
                    {
                        f.SetValue(live, rebased);
                        set = true;
                    }

                    Plugin.Log.LogInfo($"[Cmd] seek rebase live={live.Number} playing={playing} begin={begin:F2} set={set} start={(live.StandaloneStartTime == DateTime.MinValue ? "min" : live.StandaloneStartTime.ToString("HH:mm:ss.fff"))}");
                }
                else
                {
                    Plugin.Log.LogWarning("[Cmd] seek rebase: live is null");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Cmd] seek clock rebase failed: " + e.Message);
            }

            Plugin.Log.LogInfo($"[Cmd] seek -> {d.time:F2}/{d.duration:F2}");
        }

        /// <summary>Start any archive live by its live number (live_n<number>), using the game's own lobby flow.</summary>
        private static void PlayArchiveLive(int liveNo)
        {
            LiveContentsManager mgr = Ut8.Singleton<LiveContentsManager>.Instance;
            if (mgr == null)
            {
                Plugin.Log.LogWarning("[Cmd] LiveContentsManager not ready yet");
                return;
            }

            ArchiveLiveCategory[] categories = mgr.ArchiveCategories;
            for (int ci = 0; ci < categories.Length; ci++)
            {
                List<ArchiveLiveParamBase> lives = categories[ci].ArchiveLives;
                for (int li = 0; li < lives.Count; li++)
                {
                    if (lives[li].LiveNo != liveNo)
                    {
                        continue;
                    }

                    Action<string> handler = GUI_Audience_DebugField.OnEnterCommand;
                    if (handler == null)
                    {
                        Plugin.Log.LogWarning("[Cmd] entrance lobby is not ready yet (no debug handler)");
                        return;
                    }

                    Plugin.Log.LogInfo($"[Cmd] play {liveNo} -> enter {ci} {li} \"{lives[li].Title}\"");
                    handler($"enter {ci} {li}");
                    return;
                }
            }

            Plugin.Log.LogWarning($"[Cmd] archive live {liveNo} not found");
        }
    }
}
