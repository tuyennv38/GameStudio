// GameConfig: tunable constants + asset keys. Unity: ScriptableObject "GameConfig" (or a static C# class).
// RULES: pure data (no engine imports). Every number carries its source: OBS (seen in video/spec), INF (inferred),
// DATA (original data), GAP (placeholder). World units are metres, time is seconds.
// Gameplay axes: x = right, y = up, z = forward (same as Unity). Heading h: direction = (sin h, cos h), h = 0 -> +z.

export const GameConfig = {
  design: { width: 720, height: 1600 }, // OBS video_metadata (portrait 9:20)

  mower: {
    speed: 5.5,        // INF m/s, "tốc độ ~không đổi" (spec §2); tuned so one saw fills 360 blocks in ~70 s (OBS 0:03-1:15)
    accel: 30,         // INF m/s^2, stops almost at once when the finger is released (spec §2 "thả = dừng")
    turnRate: 5,       // INF rad/s, "xe quay mượt" (spec §2)
    deadzone: 0.12,    // INF joystick magnitude below which the finger counts as "not steering"
    startHeading: 0,   // OBS 01_layout_grid: mower faces the bridge (+z)
  },

  saws: {
    radius: 0.55,                                   // INF m, disc radius (spec E11: ~14% of screen width, 0.7 of the mower width)
    forward: 2.5,                                   // INF m from the mower centre to the saw centre (spec E11: saw sits just in front of the nose, mower body is 3 m long)
    startCount: 1,                                  // OBS 01_layout_grid (1 saw at the start; 2-3 after an upgrade, spec E11b)
    lateral: { 1: [0], 2: [-0.55, 0.55], 3: [-1.1, 0, 1.1] }, // INF m, saws side by side (spec E11b "cạnh E11 ngang hàng")
    spinSpeed: 18,                                  // INF rad/s (view only, see juice)
  },

  gauge: {
    max: 360,             // OBS spec E06 "n / 360"
    yieldPerCell: 0.28,   // INF blocks per cut grass cell (cell = 0.5 m); gives ~5 blocks/s with one saw (autopilot: full at ~72 s) (OBS ~7->360 in ~70 s)
    spawnInterval: 0.15,  // OBS feel_02: gauge +1 about every 150 ms while cutting dense grass
    flight: 0.23,         // OBS feel_02: 210-250 ms per block (saw -> top of the tower)
    poolSize: 24,         // INF flying-block pool (>= flight / spawnInterval)
    // GAP: cutting while full is NOT_OBSERVED; blocks are simply lost (cells still get cut)
  },

  sell: {
    blocksPerSec: 240,   // INF: whole tower drains in ~1.5 s (OBS feel_05: tower lowers over f11-f21+, whole sale "~0.5-1 s" visible, spec FX-04)
    coinPerBlock: 1.25,  // INF: first sale +451 coins for 360 blocks (OBS storyboard_02 73 -> 524)
    payBatch: 0.33,      // OBS feel_05: coin counter jumps in steps ~330 ms (f10 +135, f18 +123)
  },

  progress: {
    target: 1800,                  // GAP: blocks for a full level bar (spec E04 fill rate only OBS 10-40%)
    stars: [0.56, 0.79, 0.97],     // GAP: bar fractions of the three stars (positions at x=70/80/90 % of the stage, bar 42.5-91.5 %)
  },

  // ---- view-only constants (nothing here changes the trace) ----
  camera: {
    fov: 55,                          // INF vertical, portrait; mower ~20% of screen width (OBS E09)
    offset: { x: 0, y: 11, z: -9.5 }, // INF relative to the followed mower
    lookAhead: 1.5,                   // INF look-at point ahead of the mower (puts the mower near y = 45 %)
    followLag: 0.12,                  // INF s
    sellShiftX: -1.5,                 // OBS feel_05 f0-f6: camera slides so the factory shows on the left (FX-05)
    sellShiftTime: 0.25,              // OBS spec FX-05 ~0.25 s
  },

  juice: {
    dustLife: 0.1,        // OBS feel_01: particles live 2-3 frames (~80-100 ms)
    dustPerFrame: 6,      // INF max dust particles emitted per frame
    mowerModelYaw: 0, // INF: which way the Mower.glb nose points (rig front is -z); checked in the browser
    cubeArc: 1.6,         // INF m, parabola height of a flying block (feel_02)
    cubeTumble: 9,        // INF rad/s, tumbling in flight
    fullFlash: 0.5,       // OBS/INF feel_04: red <-> dark green flicker, ~0.5 s period (irregular in the video)
    sellFlight: 0.4,      // INF s, block from the tower to the funnel (feel_05 f10-f21)
    chevronCount: 5,      // INF E22
    chevronBlink: 0.4,    // INF s
    floatTextLife: 0.9,   // INF s, "+N$" floating text (E19)
  },

  // Models: GLB paths relative to /assets/StoneGrass/Art/ (swap here, never in code). Key = MANIFEST dest.
  models: {
    mower: 'Models/Mower.glb', trolley: 'Models/Trolley.glb', trolleyWheel: 'Models/TrolleyWheel.glb',
    saw1: 'Models/Saw6.glb', saw2: 'Models/Saw8.glb', saw3: 'Models/Saw10.glb',
    grassBlade: 'Models/GrassBlade.glb', bridge: 'Models/Bridge.glb', factory: 'Models/Factory.glb',
    sunflower: 'Models/Sunflower.glb', corn: 'Models/Corn.glb', barrel: 'Models/Barrel.glb',
  },

  // Sprites: PNG paths relative to /assets/StoneGrass/Art/
  sprites: {
    emptyStar: 'UI/EmptyStar.png', star: 'UI/Star.png', joystickRing: 'UI/JoystickRing.png', joystickKnob: 'UI/JoystickKnob.png',
    hand: 'UI/Hand.png', arrowGreen: 'UI/ArrowGreen.png', arrowWhite: 'UI/ArrowWhite.png', sparkle: 'Fx/Sparkle.png',
  },

  // GLBs carry no real colours (Mower/Trolley/Saw/Bridge/props have grey-ish vertex colours, Factory and GrassBlade none).
  // Colours below come from the video (spec §1). recolor = remap of near-grey vertex colours to a flat colour (view only).
  colors: {
    grassTall: '#2f7d2a', grassTallB: '#3d9a30', wheat: '#c9b954', fieldGround: '#2c6b25',
    cutLight: '#7fd04a', cutDark: '#5fb338', road: '#7d7f86', roadDark: '#6a6c73', water: '#2f7fd6',
    bridge: '#9a6b3c', factory: '#9cc4ee', mowerBody: '#f2c01e', mowerNose: '#f3e7c6', sawBody: '#9aa0a6',
    sellPad: '#7a2b55', sellEdge: '#ffffff', towerGreen: '#2f8f2f', towerRed: '#c81f1f', trolley: '#e8b923',
    sky: '#bfe3ff',
  },
};
