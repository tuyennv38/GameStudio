// Tunable constants, same numbers as src/config/GameConfig.js (every value is INF/OBS from the video analysis).
// Pure data; kept as double so the gameplay replays bit-for-bit against the three.js build.
// Units: world metres, seconds. Gameplay axes: x right, y up, z forward (identical in Unity).
namespace FoodRun
{
    public static class GameConfig
    {
        // run
        public const double RunSpeed = 10;
        public const double ClampMargin = 0.25;
        public const double FollowSmooth = 0.10;

        // crowd
        public const double UnitSizeMax = 1.5;
        public const double UnitSizeMin = 0.28;
        public const double UnitSizeShrink = 0.32;
        public const double Packing = 1.0;
        public const double Spacing = 0.62;
        public const double DepthSquash = 0.8;
        public const double EaseRate = 9;
        public const double UnitRadiusScale = 0.25;
        public const double BloomStagger = 0.14;
        public const double BloomRate = 5.5;
        public const double BloomTime = 0.6;

        // saw
        public const double SawTick = 0.125;
        public const double SawFraction = 0.22;
        public const int SawMinPerTick = 2;
        public const double SawSpin = 5; // rad/s, counter-clockwise seen from the camera

        // boss fight
        public const double FightTick = 0.125;
        public const int FightPerTick = 4;
        public const double FightStopGap = 1.4;

        // lose / win timeline
        public const double LoseDelay = 0.4;
        public const double FriesPopAt = 0.3;
        public const double CoinAt = 0.6;
        public const double CardAt = 1.4;
        public const double DollyDuration = 1.6;

        // camera
        public const float CamFov = 60f;
        public const float CamOffsetX = 0f, CamOffsetY = 7f, CamOffsetZ = -9f;
        public const float CamLookAhead = 7f;
        public const float CamFollowLag = 0.25f;
        public const float CamDollyY = 5f, CamDollyZ = -3f;

        // colours (sRGB hex)
        public const string Navy = "#1b2a6b";
        public const string EnemyRed = "#d4231f";
        public const string GateGlass = "#5fe0e0";
        public const string GearTint = "#9fd2ff";
        public const string RoadStripe = "#cde6fb";
        public const string SkyTop = "#1f63d6";
        public const string SkyBottom = "#4a9af0";
        public const string Fog = "#d6ecff";
        public const string Pillar = "#243a8c";
        public const string CoinRed = "#e8352b";
        public const string Gauge = "#7bd62b";

        // sprite paths (relative to Assets/FoodRun/Art/, without extension)
        public const string SprBurger = "Characters/burger_unit_c";
        public const string SprBossSmile = "Characters/apple_smile";
        public const string SprBossAngry = "Characters/apple_boss_a";
        public const string SprBossPanic = "Characters/apple_boss_b";
        public const string SprFries = "Characters/fries_smile";
        public const string SprSaw = "Obstacles/saw_disc";
        public const string SprGlow = "Fx/fx_soft_glow";
        public const string SprShardA = "Fx/shard_red_a";
        public const string SprShardB = "Fx/shard_red_b";
        public const string SprCircle = "Util/util_circle_white";
        public const string SprGear = "UI/ui_settings_gear";
        public const string SprDragHint = "UI/ui_drag_to_move";
        public const string SprButton = "UI/ui_button_green";
    }
}
