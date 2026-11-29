// LevelModel: runtime wrapper over level_m01.json. Unity: LevelData (ScriptableObject) + runtime copy.
export class LevelModel {
  constructor(data) {
    this.data = data;
    this.id = data.id;
    this.name = data.name || data.id;
    this.maxCount = data.maxCount ?? Infinity; // cap of the crowd (level 2 reaches 2000)
    this.unitSize = data.unitSize || {}; // { floor, hold }: the crowd units stop shrinking at `floor` (until `hold` units)
    this.roadHalfWidth = data.roadHalfWidth;
    this.cameraScale = data.cameraScale ?? 1; // wider roads pull the camera back so the whole road stays in view (unit size is unchanged)
    this.startCount = data.startCount;
    this.finishZ = data.finish.z;
    this.runway = data.runway;
    this.reset();
  }

  reset() {
    const d = this.data;
    this.gates = d.gates.map((g, i) => ({
      index: i, z: g.z, left: { ...g.left }, right: { ...g.right },
      done: false, takenSide: null,
    }));
    this.saws = d.saws.map((s) => ({ ...s }));
    this.barriers = d.runway.barriers.map((b, i) => ({ ...b, index: i, broken: false }));
    this.boss = { ...d.boss, alive: true, hp: d.boss.count, state: 'smile', triggered: false };
    this.gaps = (d.gaps || []).map((g) => ({ ...g, pad: { ...g.pad }, jump: { ...g.jump } }));
    this.sawScale = 1; this.variation = { f: 1, easy: 1 };
  }

  // Re-roll the obstacle numbers for a new attempt (called by GameController.reset after reset()).
  // One level-wide factor f scales the boss, every barrier and the gate "+N" bonuses together, so crowd-vs-boss stays about the same
  // (equal difficulty); a small independent jitter per boss/barrier makes the numbers visibly different. "x N" gates are left alone.
  // easy (<1): the boss count, barrier hp and saw cut are multiplied by it (e.g. 0.7 = 30% easier).
  vary(rng, cfg, easy = 1) {
    this.sawScale = easy;
    const f = cfg.randomize ? 1 + (rng() * 2 - 1) * cfg.scatter : 1;
    const jit = () => (cfg.randomize ? 1 + (rng() * 2 - 1) * cfg.itemJitter : 1);
    for (const g of this.gates) for (const side of [g.left, g.right]) if (side.op === 'add') side.value = Math.max(1, Math.round(side.value * f));
    this.boss.count = Math.max(1, Math.round(this.boss.count * f * jit() * easy)); this.boss.hp = this.boss.count;
    for (const b of this.barriers) b.hp = Math.max(1, Math.round(b.hp * f * jit() * easy));
    this.variation = { f, easy };
  }

  // Jump ramp + gap (Unity: JumpPad / Gap components on the track).
  // The pad is a low ramp inclined at jump.rampAngleDeg (~30 deg). Units slide up it (y = run * tan) and leave
  // the top keeping the ramp's slope, then follow a parabola y = rise + tan*s - k*s^2 that lands just past
  // the gap, so the take-off reads as "sliding up and being launched" rather than a symmetric hop.
  _tan(gap) { return Math.tan((gap.jump.rampAngleDeg * Math.PI) / 180); }
  rampRise(gap) { return gap.pad.depth * this._tan(gap); }
  rampEndZ(gap) { return gap.pad.z + gap.pad.depth; }
  flightLength(gap) { return gap.zEnd + gap.jump.landingMargin - this.rampEndZ(gap); }
  // { offset, phase: 'ramp' | 'launch' | 'fly' | 'land' | null, t } for a jumping unit at worldZ
  jumpState(gap, worldZ) {
    const p = gap.pad, tan = this._tan(gap);
    if (worldZ <= p.z) return { offset: 0, phase: null, t: 0 };
    if (worldZ < this.rampEndZ(gap)) return { offset: (worldZ - p.z) * tan, phase: 'ramp', t: (worldZ - p.z) / p.depth };
    const L = this.flightLength(gap), s = worldZ - this.rampEndZ(gap), t = s / L;
    if (t >= 1) return { offset: 0, phase: null, t: 1 };
    const hr = this.rampRise(gap), k = (hr + tan * L) / (L * L);
    return { offset: Math.max(0, hr + tan * s - k * s * s), phase: t < 0.18 ? 'launch' : t > 0.88 ? 'land' : 'fly', t };
  }
  jumpOffset(gap, worldZ) { return this.jumpState(gap, worldZ).offset; }

  // saw x at time t (patrol = sine, otherwise static)
  sawX(saw, t) {
    if (!saw.patrol) return saw.x;
    return saw.x + saw.patrol.amplitude * Math.sin(t * saw.patrol.angularSpeed + saw.patrol.phase);
  }

  // the track is flat now (the rainbow runway replaced the stairs); kept as the single place to add terrain later
  heightAt() { return 0; }
  get runwayEndZ() { return this.runway.endZ; }
}
