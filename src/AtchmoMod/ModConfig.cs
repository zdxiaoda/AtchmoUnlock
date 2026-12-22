using BepInEx.Configuration;

namespace AtchmoMod
{
    /// <summary>Runtime plugin settings, stored in BepInEx\config\com.tacitly.atchnomod.cfg.</summary>
    public sealed class ModConfig
    {
        private readonly ConfigFile _cfg;

        // General
        public ConfigEntry<bool> ShowHud;
        public ConfigEntry<bool> ShowFps;
        public ConfigEntry<bool> ShowDebugConsole;
        public ConfigEntry<float> HudScale;
        public ConfigEntry<string> Language;

        // FreeCam
        public ConfigEntry<float> FreeCamSpeed;
        public ConfigEntry<float> FreeCamBoostMultiplier;
        public ConfigEntry<float> FreeCamSlowMultiplier;
        public ConfigEntry<float> FreeCamLookSensitivity;
        public ConfigEntry<float> FreeCamFov;
        public ConfigEntry<float> FreeCamNearClip;
        public ConfigEntry<float> FreeCamFarClip;
        public ConfigEntry<bool> FreeCamInvertY;
        public ConfigEntry<float> FreeCamOrbitDistance;
        public ConfigEntry<float> FreeCamJumpDistance;
        public ConfigEntry<float> FreeCamFollowYawLimit;
        public ConfigEntry<float> FreeCamFollowPitchLimit;
        public ConfigEntry<float> FreeCamFollowMoveRadius;

        // Graphics / Upscale
        public ConfigEntry<string> Upscaler;
        public ConfigEntry<string> QualityPreset;
        public ConfigEntry<float> Sharpness;
        public ConfigEntry<int> Msaa;
        public ConfigEntry<string> Shadows;
        public ConfigEntry<string> Textures;
        public ConfigEntry<string> Anisotropic;
        public ConfigEntry<string> Lod;
        public ConfigEntry<string> CameraAA;
        public ConfigEntry<string> VSync;
        public ConfigEntry<string> FrameLimit;

        public ModConfig(ConfigFile cfg)
        {
            _cfg = cfg;

            ShowHud = cfg.Bind("1. General", "ShowHud", true,
                "Show the on-screen hint overlay (toggle in game with H).");
            ShowFps = cfg.Bind("1. General", "ShowFps", true,
                "Show the FPS counter overlay (toggle in game with F9 or in the F8 Video Settings panel).");
            ShowDebugConsole = cfg.Bind("1. General", "ShowDebugConsole", false,
                "Show the game's bottom debug input field. Hidden by default (toggle in game with F10 or in the F8 Video Settings panel).");
            HudScale = cfg.Bind("1. General", "HudScale", 1.0f,
                new ConfigDescription("Scale factor of the HUD card (0.75 - 2.0).", new AcceptableValueRange<float>(0.75f, 2.0f)));
            Language = cfg.Bind("1. General", "Language", "zh",
                "UI language: zh (Chinese, default) or en (English). Also switchable in the F8 Video Settings panel.");

            FreeCamSpeed = cfg.Bind("2. FreeCam", "MoveSpeed", 3.0f,
                "Free camera move speed in metres per second (mouse wheel also changes it while active).");
            FreeCamBoostMultiplier = cfg.Bind("2. FreeCam", "BoostMultiplier", 3.0f,
                "Speed multiplier while holding Left Shift.");
            FreeCamSlowMultiplier = cfg.Bind("2. FreeCam", "SlowMultiplier", 0.25f,
                "Speed multiplier while holding the right mouse button.");
            FreeCamLookSensitivity = cfg.Bind("2. FreeCam", "LookSensitivity", 2.2f,
                "Mouse look sensitivity while the free camera is active.");
            FreeCamFov = cfg.Bind("2. FreeCam", "FieldOfView", 60f,
                "Vertical field of view of the free camera.");
            FreeCamNearClip = cfg.Bind("2. FreeCam", "NearClip", 0.05f, "Near clip plane of the free camera.");
            FreeCamFarClip = cfg.Bind("2. FreeCam", "FarClip", 500f, "Far clip plane of the free camera.");
            FreeCamInvertY = cfg.Bind("2. FreeCam", "InvertY", false, "Invert vertical mouse look.");
            FreeCamOrbitDistance = cfg.Bind("2. FreeCam", "OrbitDistance", 2.5f,
                "Initial orbit distance when following an actor (V).");
            FreeCamJumpDistance = cfg.Bind("2. FreeCam", "JumpDistance", 2.5f,
                "Distance in front of the selected actor when pressing G.");
            FreeCamFollowYawLimit = cfg.Bind("2. FreeCam", "FollowYawLimit", 35f,
                new ConfigDescription("Semi-free follow camera: max horizontal mouse look offset in degrees (B toggles follow mode).", new AcceptableValueRange<float>(5f, 89f)));
            FreeCamFollowPitchLimit = cfg.Bind("2. FreeCam", "FollowPitchLimit", 25f,
                new ConfigDescription("Semi-free follow camera: max vertical mouse look offset in degrees.", new AcceptableValueRange<float>(5f, 89f)));
            FreeCamFollowMoveRadius = cfg.Bind("2. FreeCam", "FollowMoveRadius", 1.5f,
                new ConfigDescription("Semi-free follow camera: max WASD/up/down positional offset from the game camera in metres (0 = look only).", new AcceptableValueRange<float>(0f, 20f)));

            Upscaler = cfg.Bind("3. Graphics", "Upscaler", "FSR 1.0",
                "Upscaler used when QualityPreset is not Native: 'FSR 1.0' (URP's FSR 1.0) or 'Bilinear' (URP bilinear); 'Off' = native 100%.");
            QualityPreset = cfg.Bind("3. Graphics", "QualityPreset", "Quality 67%",
                "Render-scale tier: Native 100%, Ultra Quality 77%, Quality 67%, Balanced 59%, Performance 50%, Ultra Performance 33%.");
            Sharpness = cfg.Bind("3. Graphics", "Sharpness", 0.3f,
                new ConfigDescription("FSR RCAS sharpness passed to URP (0 = strongest sharpening, 1 = softest).", new AcceptableValueRange<float>(0f, 1f)));
            Msaa = cfg.Bind("3. Graphics", "Msaa", 4,
                new ConfigDescription("MSAA sample count when FSR upscaling is not active (1/2/4/8). FSR forces 1x.", new AcceptableValueList<int>(1, 2, 4, 8)));
            Shadows = cfg.Bind("3. Graphics", "Shadows", "Default",
                "Shadow quality: Default (game original), Off, Low, Medium, High, Ultra.");
            Textures = cfg.Bind("3. Graphics", "Textures", "Default",
                "Texture quality: Default (game original), Full, High, Medium, Low.");
            Anisotropic = cfg.Bind("3. Graphics", "Anisotropic", "Default",
                "Anisotropic filtering: Default (game original), Off, Per Texture, Force On.");
            Lod = cfg.Bind("3. Graphics", "Lod", "Default",
                "Level-of-detail bias: Default (game original), Low, Medium, High, Ultra.");
            CameraAA = cfg.Bind("3. Graphics", "CameraAA", "Default",
                "Camera post anti-aliasing override: Default (game original), Off, FXAA, SMAA.");
            VSync = cfg.Bind("3. Graphics", "VSync", "Default",
                "Vertical sync: Default (game original), Off, On.");
            FrameLimit = cfg.Bind("3. Graphics", "FrameLimit", "Default",
                "Frame rate limit: Default (game original), 30, 60, 90, 120, 144, 240, Unlimited.");
        }

        public void Save()
        {
            try
            {
                _cfg.Save();
            }
            catch
            {
            }
        }
    }
}
