using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace AtchmoMod
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.tacitly.atchnomod";
        public const string PluginName = "AtchmoUnlock";
        public const string PluginVersion = "1.1.0";

        internal static Plugin Instance;
        internal static ManualLogSource Log;
        internal static ModConfig Cfg;
        internal static string CommandFilePath;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            _harmony = new Harmony(PluginGuid);
            Cfg = new ModConfig(Config);

            Log.LogInfo($"{PluginName} v{PluginVersion} runtime plugin loaded.");
            Log.LogInfo("Offline config, Steam bypass and archive unlock are applied before assembly load by BepInEx/patchers/AtchmoMod.Patcher.dll " +
                        "(settings: BepInEx/config/AtchmoMod.patcher.ini).");

            try
            {
                CommandFilePath = Path.Combine(Paths.BepInExRootPath, "AtchmoMod.cmd");
                CommandConsole.Init(CommandFilePath);
                Log.LogInfo($"Command console ready. Write commands to: {CommandFilePath}");
            }
            catch (Exception e)
            {
                Log.LogWarning("Command console not started: " + e.Message);
            }

            EnsureRuntimeBehaviour();

            // The game reloads its "reset" scene in single mode right after boot, which destroys objects created
            // during Awake (including BepInEx's manager object messages). A PlayerLoop tick re-creates the runtime
            // helper after the scene loads and keeps polling the command file no matter what.
            PlayerLoopHook.Install(OnPlayerLoopUpdate);
        }

        private static void EnsureRuntimeBehaviour()
        {
            RuntimeBehaviour rb = RuntimeBehaviour.Instance;
            if (rb == null)
            {
                rb = RuntimeBehaviour.Create("AtchmoMod.Runtime");
            }

            rb.OnUpdateDelta = FreeCam.Update;
            rb.OnTick = OnLateTick;
        }

        private static void OnLateTick()
        {
            FreeCam.LateUpdate();
        }

        private static void OnPlayerLoopUpdate()
        {
            try
            {
                CommandConsole.Poll();
                if (RuntimeBehaviour.Instance == null)
                {
                    EnsureRuntimeBehaviour();
                    Log.LogInfo("[Runtime] runtime helper created (after scene load).");
                }

                GameHooks.Sync();
                Hud.TickInit();

                try
                {
                    VideoSettings.TryStartupInit();
                }
                catch (Exception e)
                {
                    Log.LogError("[Video] init failed: " + e);
                }
            }
            catch (Exception e)
            {
                Log?.LogError("[Loop] tick failed: " + e);
            }
        }

        private void OnDestroy()
        {
            try
            {
                _harmony?.UnpatchSelf();
            }
            catch (Exception e)
            {
                Log?.LogWarning("Unpatch failed: " + e.Message);
            }
        }
    }
}
