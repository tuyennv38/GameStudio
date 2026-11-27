// GameConfig: tunable constants. Unity: ScriptableObject "GameConfig".
// Pure data, no engine imports. Units: world metres, seconds.
// Every value is INF/OBS from BUILD_SPEC (no original data exists).

export const GameConfig = {
  design: { width: 720, height: 1600 }, // 9:20, same ratio as the video

  run: {
    speed: 10,          // BUILD_SPEC 2: v = 10 u/s (INF)
    clampMargin: 0.25,  // group centre stays this far inside the road edge
    followSmooth: 0.087, // seconds, finger -> group smoothing (0.10 s before; user asked for ~15% faster sideways follow)
  },

  crowd: {
    // unit size (world height) shrinks as the crowd grows: 1 unit ~21% screen width, big crowd ~3.5%
    // UNIT SIZE: it does NOT depend on the crowd count. After the first drag the units shrink smoothly from unitSizeMax down to the
    // level's `unitSize.floor` while the group runs to the FIRST GATE; from the gate on every unit has the same size for the rest of the level.
    fixedSize: true,
    unitSizeMax: 1.5,
    unitSizeMin: 0.12,  // level 2 packs up to 2000 units into the road width (level 1 never reaches this clamp)
    unitSizeShrink: 0.32,
    packing: 0.85,      // hex lattice pitch in unit sizes (<1: neighbours overlap ~15%, like the video)
    rowDz: 0.9,         // lattice row spacing along z (unit sizes): ~7 rows for 39 units, rows overlap on screen like the video
    wallMargin: 0.1,    // units keep this far from the road edge (plus half their size)
        depthStretch: 1.0,  // >1 elongates the pack along z, <1 flattens it (video: 6 x 4.4 unit widths at 39 units)
    // DOUGH: a pack pressed against a road wall behaves like a lump of dough. The part that would stick out is not rolled over the rest;
    // the pack gets narrower and LONGER (units are pushed to both ends along z) and keeps that shape after it leaves the wall
    // (plastic, no spring back). A gate re-kneads it into a round blob. Narrowing only, never below minWidth of the natural width.
    dough: {
      minWidth: 0.5,    // narrowest the pack can be squeezed to, as a fraction of its natural width
      deadzone: 0.15,   // the wall must be pushed this deep (fraction of the natural width) before the pack starts to deform
      relaxRate: 5,     // 1/s: after leaving the wall the pack slides back under the finger (shape unchanged)
      pressRate: 14,    // 1/s: units follow the squeeze while the pack is pressed (the pack slides away from the wall rigidly, so nothing pokes through)
      squeezeRate: 0.9, // per second: how fast the pack width ratio can go down (0.5 s from round to the narrowest shape)
    },
    // HITS LEAVE HOLES: units killed by a saw / the boss / a barrier just vanish where they were hit. The others do NOT rush into the gap
    // (that made the pack flicker in and out while a saw was still cutting). Only gatherDelay seconds after the LAST hit (at most
    // gatherMax after the first one) the pack closes up, slowly (gatherRate), over about gatherTime seconds.
    closeRate: 16,       // boss fight / barriers: the pack closes up at once and quickly so the attackers come from the visible head
    // The close-up is LOCAL (no reshuffle of the pack): every gatherStep seconds each hole is filled by its neighbour on the outer side,
    // so the gap travels to the rim and disappears while the units far from it do not move at all.
    gatherDelay: 0.7, gatherMax: 2.5, gatherRate: 7, gatherTime: 2.2, gatherStep: 0.07,
    // HEAD ANCHOR: the group position (what the camera follows and what gates / saws / the boss / the finish react to) is the HEAD of
    // the pack, not its centre. A pack whose front would stick out further than headMax ahead of the group position is slid backwards,
    // so a huge crowd (3000) trails behind its head like a train and the head stays in view. Small packs (<~100) are not affected.
    headMax: 2.5,
    spacing: 0.62,
    depthSquash: 0.8,   // formation is flattened along z
    easeRate: 9,        // 1/s, how fast units glide to their slot
    unitRadiusScale: 0.25,
    // gate bloom: new units are born at the centre and spill out (user feedback)
    // video check (20 fps burst at a gate): a flash covers the crowd for ~100 ms and the new pack is complete ~150 ms after the gate
    // FOAM spawn (user reference frames): the pack swells like foam from its centre instead of snapping into place
    bloomStagger: 0.05, bloomRate: 11, bloomTime: 0.45, // newcomers: born at the centre, swell outwards over ~0.4 s
    pushRate: 10, pushTime: 0.45,                       // units already there are pushed outward at the same pace
    spawnFade: 0.32,                                 // alpha/pop-in of a newborn (s): ~3 frames of the 24 fps video
  },

  // pointer / finger sensitivity: how far the group moves for a given drag. The two buttons in the top corners step through these
  // multipliers (1 = a full-screen drag crosses the whole road). The choice is remembered.
  input: { sensitivityLevels: Array.from({ length: 26 }, (_, i) => Math.round((0.5 + i * 0.1) * 100) / 100), defaultIndex: 20, storageKey: 'foodrun.sensitivity.v3' }, // 0.5 .. 3.0 in steps of 0.1, default x2.5 (index 20)

  // game-feel polish on top of what the video shows (INF, view only; set to 0 to get the plain video look)
  juice: {
    ripple: 0.14,        // s: newborns pop in from the centre outwards (delay grows with distance from the centre)
    popOvershoot: 2.0,   // easeOutBack strength of the newborn pop (13% overshoot)
    badgePunch: 0.4,     // count badge scale punch when the number changes
    badgePunchTime: 0.2, // s
    flashGlow: 0.55,     // (old dust flash, unused by the foam)
    // foam cloud at a gate: a grainy white cloud over the middle of the pack + small bubbles popping around it (reference frames:
    // the cloud covers ~60% of the pack, units at the rim are pale and translucent, the cloud thins out within ~0.5 s)
    foam: { on: true, cloudLife: 0.55, cloudOpacity: 0.85, bubbles: 36, bubbleLife: 0.45 },
  },

  // Difficulty: every play the obstacle numbers are re-rolled a little (same difficulty on average), and after several losses in a row
  // the next attempt is made easier.
  difficulty: {
    randomize: true,
    scatter: 0.15,       // whole-level factor f in [1-scatter, 1+scatter]: boss count, barrier hp and gate "+N" bonuses all scale together,
                         // so the crowd-vs-boss ratio (= difficulty) stays about the same
    itemJitter: 0.06,    // extra independent +-6% on the boss and on every barrier
    easyAfterLosses: 3,  // lost this many times in a row on a level -> the next attempt is easy
    easyFactor: 0.7,     // easy attempt: boss count, barrier hp and saw cut x0.7 (-30%)
  },

  // killScale: units under the DRAWN blade are cut (the sprite is 2.8 x radius wide, i.e. visual radius 1.4 x radius), so the bite out of the pack has the saw's shape
  saw: { tick: 0.125, fraction: 0.22, minPerTick: 2, spin: 5, killScale: 1.15 }, // spin: rad/s, counter-clockwise seen from the camera // saw cuts per tick (BUILD_SPEC 2, GAP-11)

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

  // Jump (reference frames: the whole block of units is lifted together, rows only slightly one after another, each airborne unit has its
  // own shadow on the ground): a unit's jump phase follows the crowd z plus its own offset times lag, so the front rows go up and
  // land first but the pack keeps its shape instead of stretching along the run.
  jump: { lag: 0.35, shadowOpacity: 0.34, shadowMin: 0.06 },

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
    roadStripe: '#f2f9ff',
    skyTop: '#1f63d6',
    skyBottom: '#4a9af0',
    fog: '#f4faff',
    pillar: '#a8cdff',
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
