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
        public const double FollowSmooth = 0.087; // 0.10 s before; ~15% faster sideways follow

        // crowd
        public const double UnitSizeMax = 1.5;
        public const double UnitSizeMin = 0.12; // level 2 packs up to 2000 units into the road width
        public const double UnitSizeShrink = 0.32;
        public const double Packing = 0.85;        // hex lattice pitch in unit sizes (<1: neighbours overlap ~15%, like the video)
        public const double RowDz = 0.9;           // lattice row spacing along z (unit sizes)
        public const double WallMargin = 0.1;      // units keep this far from the road edge (plus half their size)
        public const double WallSpread = 0.9;      // pushed against a wall, a unit slides forward by this much per metre it would have gone past the wall
        public const double DepthStretch = 1.0;    // >1 elongates the pack along z, <1 flattens it
        public const double Spacing = 0.62;
        public const double DepthSquash = 0.8;
        public const double EaseRate = 9;
        public const double UnitRadiusScale = 0.25;
        // gate bloom: newcomers are born at the centre and spill out fast; units already there are pushed out just as fast
        public const double BloomStagger = 0.03;
        public const double BloomRate = 22;
        public const double BloomTime = 0.3;
        public const double PushRate = 20;
        public const double PushTime = 0.3;
        public const double SpawnFade = 0.125;     // alpha / pop-in of a newborn (s)

        // game-feel polish (view only, INF; 0 = plain video look)
        public const double JuiceRipple = 0.05;        // s: newborns pop in from the centre outwards
        public const double JuicePopOvershoot = 2.0;   // easeOutBack strength of the newborn pop
        public const double JuiceBadgePunch = 0.4;     // count badge scale punch when the number changes
        public const double JuiceBadgePunchTime = 0.2; // s
        public const double JuiceFlashGlow = 0.55;     // extra soft additive glow under the white flash

        // pointer / finger sensitivity: how far the group moves for a given drag (1 = a full-screen drag crosses the whole road).
        // The two corner buttons step through 0.5 .. 3.0 in steps of 0.1; the choice is remembered (PlayerPrefs).
        public const int SensLevels = 26; public const double SensMin = 0.5, SensStep = 0.1; public const int SensDefaultIndex = 5;
        public const string SensPrefKey = "foodrun.sensitivity.v2";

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
        public const string RoadStripe = "#f2f9ff";
        public const string SkyTop = "#1f63d6";
        public const string SkyBottom = "#4a9af0";
        public const string Fog = "#f4faff";
        public const string Pillar = "#a8cdff";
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
