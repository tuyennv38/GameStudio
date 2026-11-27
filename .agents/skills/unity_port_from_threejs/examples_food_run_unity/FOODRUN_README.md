# Food Run M01 - Unity port (6000.3.26f1, URP)

Port 1:1 of the three.js prototype (`../../06_threejs`). Open `Assets/FoodRun/Scenes/M01.unity` and press Play.
Drag horizontally in the Game view (portrait 720x1600 recommended).

## Layout
```text
Assets/FoodRun/
  Art/            PNG sprites (Characters, Obstacles, UI, Fx, Util, Font) - import rules in Editor/FoodRunSetup.cs
  Data/           level_m01.json + level_m02.json (same files as the three.js build; level 2 = up to 2000 units, played after level 1, NEXT LEVEL cycles), FoodRunAssets.asset (key -> Sprite table)
  Shaders/        FoodRunUnlitFog (unlit + fog), FoodRunSky (gradient background)
  Scenes/M01.unity   Main Camera + one `FoodRun` object with the Bootstrap component
  Scripts/
    Core/ Config/ Gameplay/   pure C# (no UnityEngine), bit-identical to src/gameplay of the three.js build
    Input/            PointerInput (mouse/touch), AutopilotInput (QA)
    View/ UI/         WorldView, CrowdView, BossView, FxSystem, StageCam, Hud ... (same names as the three.js views)
    Editor/           FoodRunSetup (menu FoodRun > Setup Project), importer rules
  Tests/            ParityTest.cs + trace_seed1.txt (level 1) + trace_m02_seed1.txt (level 2), produced by `node tools/simulate.mjs --level N --seed 1 --trace ...`
```

## Checks
- `FoodRun > Run Parity Test` (or `FoodRun.ParityTest.Run()`): replays the level headless with seed 1 and the autopilot and compares
  the trace of level 1 (86 lines) and level 2 (108 lines) with the three.js run. Expected: `L1 PARITY OK` and `L2 PARITY OK`.
- Bootstrap inspector: `Autoplay` (autopilot plays), `Seed` (-1 = random), `Frozen` (dev). Dev helpers `DebugFastForwardTo`, `DebugRunUntil`,
  `DebugSettle` step the whole game at a fixed 60 Hz (the Editor throttles frames when unfocused).
- Color space is Gamma (same blending as the three.js canvas).
- FPS readout: green text in the top-left corner (Bootstrap.ShowFps, press F in Play mode to hide/show).

## Synced with three.js (spawn / jump / levels)
- Spawn: newcomers born at the centre, bloom 0.3 s, the old pack pushed out as fast (PushRate/PushTime), white flash over the crowd (FxSystem.Dust, additive glow), easeOutBack pop, ripple, badge punch; lattice shape from the video (Packing 0.85, RowDz 0.9).
- Sideways follow 15% faster (FollowSmooth 0.087).
- Jump: the whole crowd takes off, flies one arc and lands together (GameController.CheckGaps, CrowdView uses the crowd z). A crowd whose centre misses the ramp falls into the gap.
- Levels: GameController(levels), LoadLevel/NextLevel, GameEvents.LevelLoaded -> WorldView.Rebuild; HUD title "Level N" and NEXT LEVEL button. Add levels through FoodRunAssets.MoreLevels.
- Crowd view: one dynamic quad mesh sorted back to front (2000 units ~1.2 ms/frame for the whole frame step in the Editor), colour alpha per vertex, "wash to white" on uv2.x read by FoodRunUnlitFog.
- Unit size: shrinks with the count down to `unitSize.floor` of the level (L1 0.5, L2 0.2 until `hold` 900 units, then just enough to stay on the road); road colours brightened (RoadStripe, Fog, Pillar). Parity traces regenerated (L1/L2 OK).

## Performance: spawning and killing many objects without lag
Measured in the Editor on Level 2 with the autopilot (`Bootstrap.DebugStepTimed` gives per-subsystem ms and managed bytes):

| | before | after |
|---|---|---|
| frame that changes the crowd (gate / saw / boss tick) | 13-17 ms, ~1 MB garbage | ~1-2 ms, ~3 KB |
| steady frame (2000 units) | ~19 KB/frame average | 0.1 KB |
| worst frame of a whole run | 144 ms (win card) | 12 ms |
| win-card animation | ~65 ms/frame | ~5 ms/frame |

What was done (keep these rules when adding content):
- The count number (crowd, boss) is a `Labels.LiveBadge`: ring and digit tiles are rendered once at start, a new number is a byte copy into a reused texture. Never build a Painter/Texture per number (that was 15 ms and 1 MB each).
- Crowd units, view poses and FX sprites are pooled (`Crowd._pool`, `CrowdView._posePool`, `FxSystem._pool` + `Prewarm`). Nothing is Instantiated or Destroyed during play.
- Hot paths use no LINQ and reuse scratch lists (`GameController.PickFront`, saw picks with a stable comparison so results equal the three.js sort).
- The crowd is one dynamic mesh (see above); the HUD caches rendered text and pre-renders it in `Hud.TickWarm`; the gauge track is drawn once and the arc only walks its own band.

- Pack width: a big pack fills the lane edge to edge, extra units line up along z. Pushed against a wall the units that would stick out slide onto the wall and forward (`Crowd.Update(dt, groupX)`, `WallSpread`), so the crowd becomes a wedge instead of a circle.
- Input: RELATIVE drag (`PointerInput.Feed`): pressing without moving keeps the group where it is, only dragging moves it; `Reset()` on a new run, `Sync()` writes the reachable position back. Traces regenerated (L1/L2 parity OK).
- Sensitivity buttons: "-" (top-left) and "+" (top-right) change how far the group moves per drag, 0.5 .. 3.0 in steps of 0.1 (default 1.0, label "X1.0" in the middle, remembered in PlayerPrefs `foodrun.sensitivity.v2`). `PointerInput.StepSensitivity`, `Hud.BuildSensitivity`. The buttons swallow the press (`Hud.IsOverButton`) so they never start a run; the gear icon moved below the "-" button. Same numbers as the three.js build (x0.9 -> 0.09, x3 -> 0.30, x0.5 -> 0.05 for a 0.1-screen drag).
- Sensitivity buttons are easy to hit: they react when the finger goes DOWN (no need to release inside the circle), the touch area is the drawn circle grown by 55% of its size on every side (`Hud.InsidePadded`), holding a button repeats the step (after 0.4 s, every 0.12 s) and the held button shrinks a little as feedback.
