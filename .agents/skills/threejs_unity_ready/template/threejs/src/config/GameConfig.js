// GameConfig: tunable constants + asset keys. Unity: ScriptableObject "GameConfig" (or a static C# class).
// RULES: pure data (no engine imports). Every number carries its source in a comment: OBS (seen in video/spec),
// INF (inferred), DATA (read from the original data), or GAP (placeholder). World units are metres, time is seconds.
// Gameplay axes: x = right, y = up, z = forward (same as Unity).

export const GameConfig = {
  design: { width: 720, height: 1600 }, // TODO from video_metadata.json (portrait 9:20 here)

  run: {
    speed: 10, // TODO INF: from the spec timeline
  },

  camera: {
    fov: 60,                        // vertical, fixed (wider screens show more of the world)
    offset: { x: 0, y: 7, z: -9 },  // relative to the followed point
    lookAhead: 7,
    followLag: 0.25,
    dolly: { y: 5, z: -3 },
  },

  // Sprite assets: paths relative to /assets/__GAME__/Art/ . Swap here, never in code.
  sprites: {
    circle: 'Util/util_circle_white.png', // used by Labels (count badges). TODO: ensure it exists in 05_gameplay_assets
    glow: 'Fx/fx_soft_glow.png',
    shardA: 'Fx/shard_a.png',
    shardB: 'Fx/shard_b.png',
  },

  colors: {
    navy: '#1b2a6b', white: '#ffffff', fog: '#d6ecff', skyTop: '#1f63d6', skyBottom: '#4a9af0',
  },
};

// Character -> glyph file in Art/Font (loose glyph PNGs, no metrics file). Unity: Dictionary<char,Sprite>.
export const GLYPH_FILES = (() => {
  const m = { '+': 'plus', '#': 'hash', '%': 'percent', '!': 'excl', '.': 'dot' };
  for (const c of '0123456789') m[c] = c;
  for (const c of 'ABCDEFGHIJKLMNOPQRSTUVWXYZ') m[c] = 'up_' + c;
  return m;
})();
