# StoneGrass (Unity 6000.3.26f1, URP) - port of the three.js prototype (M01)

Source of truth: `Stone Grass/03_threejs` (see its `UNITY_PORTING.md`). This project is a line-by-line port of the pure logic plus
view/HUD rebuilt with the patterns of `unity_port_from_threejs`. Open `Assets/StoneGrass/Scenes/M01.unity` (created by the menu
`StoneGrass > Setup Project`, idempotent). Needs MCP for Unity only for automated QA.

## Layout (`Assets/StoneGrass`)
- `Scripts/Config/GameConfig.cs`: same numbers as `GameConfig.js` (checked by `check_mapping.mjs`).
- `Scripts/Core`: `GameEvents` (EventBus), `Rng`, `MiniJson`. `Scripts/Gameplay`: `Field`, `LevelModel`, `GameController` (pure C#, no Unity types).
- `Scripts/Input/GameInputs.cs`: `PointerInput` (floating joystick, radius 6 % of the screen width, `Feed(...)` for tests), `AutopilotInput`.
- `Scripts/View`: `StageCam` (Stage.js), `WorldView`, `FxSystem` (+`Burst`), `GameAssets`, `Mats`/`MeshKit`. `Scripts/UI/Hud.cs`.
- `Shaders`: `StoneGrass/Basic` and `StoneGrass/Instanced` reproduce three's MeshBasic/MeshLambert look with the same hemisphere + sun lights.
- `Art`: PNG and GLB copied byte for byte from `03_threejs/public/assets/StoneGrass/Art`. `Data/level.json`, `Tests/trace_seed1.txt` identical to three.js.
- `Scripts/Editor/GlbImporter.cs`: Unity has no native glTF import; the 12 GLBs (one mesh, float attributes, no node transform) are read by a small
  ScriptedImporter (no extra package). `ProjectSetup`: colour space, URP asset, asset table, scene.

## Intentional differences (also listed in the report)
- Project is in **Gamma** colour space like the web build; the shaders decode sRGB to linear, light, and encode back themselves.
- Gameplay axes = Unity axes. three.js drew (x, y, -z), so GLB vertices/normals are mirrored in z at import (winding flipped) and every
  JS rotation about x/y is mirrored (`WorldView` comments).
- Grass: 9216 blades via `Graphics.RenderMeshPrimitives` from a `GraphicsBuffer` (only the rows near the camera are drawn); cut grass is a
  48 x 96 point-filtered mask texture instead of 4608 instanced quads. Tower (360), flying (24) and sell (48) blocks: same buffers.
- Particles: `ParticleSystem` (billboard, size = three point size x tan(fov/2)). HUD: uGUI, Canvas 720 x 1600 match width, icons drawn by `Painter`; "$" and numbers are legacy `Text`.
- "SELL" on the pad is a `TextMesh` (the web build draws it on a canvas texture).
- Input: `Feed(pressed, justPressed, pos, screenW, screenH)` (JS has no screen height argument because the DOM gives y from the top).

## Dev helpers (`Bootstrap`)
`Autoplay`, `Saws` (1-3), `ShowFps`, `Frozen`; `DebugRunFor`, `DebugRunUntil`, `DebugRunUntilGauge`, `DebugSettle`, `DebugStepTimed`.
Parity: menu `StoneGrass > Run Parity Test` or `StoneGrass.ParityTest.Run()`; offline: `node .agents/skills/unity_port_from_threejs/scripts/offline_parity.mjs ...`.
