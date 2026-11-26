// Tunable constants, same numbers as src/config/GameConfig.js. Keep them `double` for gameplay values (bit-exact parity with JS).
// The generic files (StageCam, TextKit, ProjectSetup) need: CamFov, CamOffset*, CamLookAhead, CamFollowLag, CamDolly*, SprCircle, Navy.
namespace __NS__
{
    public static class GameConfig
    {
        // run (TODO: port from src/config/GameConfig.js)
        public const double RunSpeed = 10;

        // camera
        public const float CamFov = 60f;
        public const float CamOffsetX = 0f, CamOffsetY = 7f, CamOffsetZ = -9f;
        public const float CamLookAhead = 7f;
        public const float CamFollowLag = 0.25f;
        public const float CamDollyY = 5f, CamDollyZ = -3f;

        // colours (sRGB hex)
        public const string Navy = "#1b2a6b";
        public const string Fog = "#d6ecff";
        public const string SkyTop = "#1f63d6";
        public const string SkyBottom = "#4a9af0";

        // sprite keys: path under Assets/__NS__/Art/ without extension
        public const string SprCircle = "Util/util_circle_white";
        public const string SprGlow = "Fx/fx_soft_glow";
    }
}
