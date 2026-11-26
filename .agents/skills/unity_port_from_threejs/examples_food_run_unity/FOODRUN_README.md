# Food Run M01 - Unity port (6000.3.26f1, URP)

Port 1:1 of the three.js prototype (`../../06_threejs`). Open `Assets/FoodRun/Scenes/M01.unity` and press Play.
Drag horizontally in the Game view (portrait 720x1600 recommended).

## Layout
```text
Assets/FoodRun/
  Art/            PNG sprites (Characters, Obstacles, UI, Fx, Util, Font) - import rules in Editor/FoodRunSetup.cs
  Data/           level_m01.json (same file as the three.js build), FoodRunAssets.asset (key -> Sprite table)
  Shaders/        FoodRunUnlitFog (unlit + fog), FoodRunSky (gradient background)
  Scenes/M01.unity   Main Camera + one `FoodRun` object with the Bootstrap component
  Scripts/
    Core/ Config/ Gameplay/   pure C# (no UnityEngine), bit-identical to src/gameplay of the three.js build
    Input/            PointerInput (mouse/touch), AutopilotInput (QA)
    View/ UI/         WorldView, CrowdView, BossView, FxSystem, StageCam, Hud ... (same names as the three.js views)
    Editor/           FoodRunSetup (menu FoodRun > Setup Project), importer rules
  Tests/            ParityTest.cs + trace_seed1.txt (reference trace produced by `node tools/simulate.mjs --seed 1 --trace`)
```

## Checks
- `FoodRun > Run Parity Test` (or `FoodRun.ParityTest.Run()`): replays the level headless with seed 1 and the autopilot and compares
  109 trace lines with the three.js run. Expected: `PARITY OK`.
- Bootstrap inspector: `Autoplay` (autopilot plays), `Seed` (-1 = random), `Frozen` (dev). Dev helpers `DebugFastForwardTo`, `DebugRunUntil`,
  `DebugSettle` step the whole game at a fixed 60 Hz (the Editor throttles frames when unfocused).
- Color space is Gamma (same blending as the three.js canvas).
- FPS readout: green text in the top-left corner (Bootstrap.ShowFps, press F in Play mode to hide/show).
