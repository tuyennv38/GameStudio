// Tunable constants, same numbers as src/config/GameConfig.js (check_mapping.mjs compares every numeric leaf).
// Gameplay values are `double` for bit-exact parity with the JS build. Naming: Pascal(section) + Pascal(key).
// Gameplay axes: x = right, y = up, z = forward (same as Unity). Heading h: direction = (sin h, cos h), h = 0 -> +z.
namespace StoneGrass
{
    public static class GameConfig
    {
        // design (OBS video_metadata, portrait 9:20): HUD reference resolution
        public const int DesignWidth = 720, DesignHeight = 1600;

        // mower
        public const double MowerSpeed = 5.5, MowerAccel = 30, MowerTurnRate = 5, MowerDeadzone = 0.12, MowerStartHeading = 0;

        // saws (SawsLateral[count][i], index 0 unused)
        public const double SawsRadius = 0.55, SawsForward = 2.5, SawsSpinSpeed = 18;
        public const int SawsStartCount = 1;
        public static readonly double[][] SawsLateral = { null, new[] { 0.0 }, new[] { -0.55, 0.55 }, new[] { -1.1, 0.0, 1.1 } };

        // gauge
        public const int GaugeMax = 360, GaugePoolSize = 24;
        public const double GaugeYieldPerCell = 0.28, GaugeSpawnInterval = 0.15, GaugeFlight = 0.23;

        // sell
        public const double SellBlocksPerSec = 240, SellCoinPerBlock = 1.25, SellPayBatch = 0.33;

        // progress
        public const double ProgressTarget = 1800;
        public static readonly double[] ProgressStars = { 0.56, 0.79, 0.97 };

        // ---- view-only constants (nothing here changes the trace) ----
        public const float CamFov = 55f;
        public const float CamOffsetX = 0f, CamOffsetY = 11f, CamOffsetZ = -9.5f; // gameplay axes (the JS z is flipped by Coords)
        public const float CamLookAhead = 1.5f, CamFollowLag = 0.12f, CamSellShiftX = -1.5f, CamSellShiftTime = 0.25f;

        public const double JuiceDustLife = 0.1, JuiceMowerModelYaw = 0, JuiceCubeArc = 1.6, JuiceCubeTumble = 9, JuiceFullFlash = 0.5,
                            JuiceSellFlight = 0.4, JuiceChevronBlink = 0.4, JuiceFloatTextLife = 0.9;
        public const int JuiceDustPerFrame = 6, JuiceChevronCount = 5;

        // models: key -> GLB path under Assets/StoneGrass/Art/ (same keys and paths as GameConfig.models)
        public static readonly string[][] Models =
        {
            new[] { "mower", "Models/Mower.glb" }, new[] { "trolley", "Models/Trolley.glb" }, new[] { "trolleyWheel", "Models/TrolleyWheel.glb" },
            new[] { "saw1", "Models/Saw6.glb" }, new[] { "saw2", "Models/Saw8.glb" }, new[] { "saw3", "Models/Saw10.glb" },
            new[] { "grassBlade", "Models/GrassBlade.glb" }, new[] { "bridge", "Models/Bridge.glb" }, new[] { "factory", "Models/Factory.glb" },
            new[] { "sunflower", "Models/Sunflower.glb" }, new[] { "corn", "Models/Corn.glb" }, new[] { "barrel", "Models/Barrel.glb" },
        };
        // sprites: key -> PNG path under Assets/StoneGrass/Art/
        public static readonly string[][] Sprites =
        {
            new[] { "emptyStar", "UI/EmptyStar.png" }, new[] { "star", "UI/Star.png" }, new[] { "joystickRing", "UI/JoystickRing.png" },
            new[] { "joystickKnob", "UI/JoystickKnob.png" }, new[] { "hand", "UI/Hand.png" }, new[] { "arrowGreen", "UI/ArrowGreen.png" },
            new[] { "arrowWhite", "UI/ArrowWhite.png" }, new[] { "sparkle", "Fx/Sparkle.png" },
        };

        // colours (sRGB hex) = GameConfig.colors
        public const string GrassTall = "#2f7d2a", GrassTallB = "#3d9a30", Wheat = "#c9b954", FieldGround = "#2c6b25",
            CutLight = "#7fd04a", CutDark = "#5fb338", Road = "#7d7f86", RoadDark = "#6a6c73", Water = "#2f7fd6",
            Bridge = "#9a6b3c", Factory = "#9cc4ee", MowerBody = "#f2c01e", MowerNose = "#f3e7c6", SawBody = "#9aa0a6",
            SellPad = "#7a2b55", SellEdge = "#ffffff", TowerGreen = "#2f8f2f", TowerRed = "#c81f1f", Trolley = "#e8b923",
            Sky = "#bfe3ff";
    }
}
