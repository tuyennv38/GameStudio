// GameConfig: tunable constants. Unity: ScriptableObject "GameConfig".
// Pure data, no engine imports. Units: world metres, seconds.
// Every value is INF/OBS from BUILD_SPEC (no original data exists).

export const GameConfig = {
  design: { width: 720, height: 1600 }, // 9:20, same ratio as the video

  run: {
    speed: 10,          // BUILD_SPEC 2: v = 10 u/s (INF)
    clampMargin: 0.25,  // group centre stays this far inside the road edge
    followSmooth: 0.10, // seconds, finger -> group smoothing (spec 2)
  },

  crowd: {
    // unit size (world height) shrinks as the crowd grows: 1 unit ~21% screen width, big crowd ~3.5%
    unitSizeMax: 1.5,
    unitSizeMin: 0.28,
    unitSizeShrink: 0.32,
    packing: 1.0,       // hex lattice spacing in unit sizes (1.0 = sprites just touch sideways)
    spacing: 0.62,
    depthSquash: 0.8,   // formation is flattened along z
    easeRate: 9,        // 1/s, how fast units glide to their slot
    unitRadiusScale: 0.25,
    // gate bloom: new units are born at the centre and spill out (user feedback)
    bloomStagger: 0.14, bloomRate: 5.5, bloomTime: 0.6,
  },

  saw: { tick: 0.125, fraction: 0.22, minPerTick: 2, spin: 5 }, // spin: rad/s, counter-clockwise seen from the camera // saw cuts per tick (BUILD_SPEC 2, GAP-11)

  fight: { tick: 0.125, perTick: 4, stopGap: 1.4 }, // FX-07: ~4 per 125 ms each side

  lose: { delay: 0.4 }, // OBS 3.9 -> 4.3

  win: {
    // timeline relative to the end of the runway run (OBS: finish 26.3 -> card 28.15)
    // after the run ends (reaching the end of the runway or being used up on a barrier)
    friesPopAt: 0.3,
    coinAt: 0.6,
    cardAt: 1.4,
    dollyDuration: 1.6,
  },

  camera: {
    fov: 60,                       // vertical, fixed (BUILD_SPEC 1c: wider aspect shows more road)
    offset: { x: 0, y: 7, z: -9 }, // relative to group
    lookAhead: 7,
    followLag: 0.25,               // seconds (INF; spec says ~0.8 s to catch up)
    dolly: { y: 5, z: -3 },        // FX-11
  },

  // Sprite assets (paths relative to /assets/FoodRun/Art/). Swap here, no code change.
  sprites: {
    burger: 'Characters/burger_unit_c.png',
    bossSmile: 'Characters/apple_smile.png',
    bossAngry: 'Characters/apple_boss_a.png',
    bossPanic: 'Characters/apple_boss_b.png',
    bossOpen: 'Characters/apple_open_mouth.png',
    enemyMini: 'Characters/apple_smile.png',
    fries: 'Characters/fries_smile.png',
    saw: 'Obstacles/saw_disc.png',
    glow: 'Fx/fx_soft_glow.png',
    shardA: 'Fx/shard_red_a.png',
    shardB: 'Fx/shard_red_b.png',
    circle: 'Util/util_circle_white.png',
    square: 'Util/util_square_white.png',
    gear: 'UI/ui_settings_gear.png',
    dragHint: 'UI/ui_drag_to_move.png',
    button: 'UI/ui_button_green.png',
  },

  colors: {
    navy: '#1b2a6b',
    white: '#ffffff',
    enemyRed: '#d4231f',
    gateGlass: '#5fe0e0',
    gearTint: '#9fd2ff',
    roadStripe: '#cde6fb',
    skyTop: '#1f63d6',
    skyBottom: '#4a9af0',
    fog: '#d6ecff',
    pillar: '#243a8c',
    spike: '#ff9a1f',
    coinRed: '#e8352b',
    gauge: '#7bd62b',
  },
};

// Character -> glyph file in Art/Font (BUILD_SPEC 4.3). Unity: Dictionary<char,Sprite>.
export const GLYPH_FILES = (() => {
  const m = { '+': 'plus', '#': 'hash', '%': 'percent', '!': 'excl', '.': 'dot', e: 'lc_e', l: 'lc_l', v: 'lc_v' };
  for (const c of '0123456789') m[c] = c;
  for (const c of 'ACDEGILMNOPRTVXY') m[c] = 'up_' + c;
  return m;
})();
