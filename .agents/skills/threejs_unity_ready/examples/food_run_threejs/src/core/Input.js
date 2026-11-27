// Input abstraction. Unity: IGameInput + PointerInput (Input System, Pointer/Touchscreen) + AutopilotInput (tests).
// Contract: update(dt); normX in [0,1] (0 = left edge of the screen, 1 = right); consumeTouchStart().

export class PointerInput {
  // opts: { levels: [multipliers], defaultIndex, storageKey } - sensitivity steps; the chosen step is kept in localStorage
  constructor(element, opts = {}) {
    this.levels = opts.levels || [1];
    this._storageKey = opts.storageKey || null;
    this.sensIndex = Math.min(this.levels.length - 1, Math.max(0, opts.defaultIndex ?? 0));
    try { const v = this._storageKey && Number(localStorage.getItem(this._storageKey)); if (Number.isInteger(v) && v >= 0 && v < this.levels.length && localStorage.getItem(this._storageKey) !== null) this.sensIndex = v; } catch (e) { /* storage blocked: keep the default */ }
    this.normX = 0.5;
    this._touched = false;
    this.enabled = true;
    // RELATIVE drag: where the finger lands does not matter, only how far it moves. Pressing without moving keeps the
    // group exactly where it is; dragging moves it by the same fraction of the screen. (normX is also written back by the
    // game when the group hits the road limit, so there is no dead zone to drag through.)
    const pos = (e) => { const r = element.getBoundingClientRect(); return (e.clientX - r.left) / r.width; };
    const move = (e) => { const x = pos(e); this.normX = Math.min(1, Math.max(0, this.normX + (x - this._last) * this.sensitivity)); this._last = x; };
    this._down = false; this._last = 0;
    element.addEventListener('pointerdown', (e) => {
      if (!this.enabled) return;
      if (e.target.closest && e.target.closest('[data-ui-button]')) return;
      this._down = true; this._touched = true; this._last = pos(e);
      element.setPointerCapture?.(e.pointerId);
    });
    element.addEventListener('pointermove', (e) => { if (this._down && this.enabled) move(e); });
    const up = () => { this._down = false; };
    element.addEventListener('pointerup', up);
    element.addEventListener('pointercancel', up);
  }
  get sensitivity() { return this.levels[this.sensIndex]; }
  // dir = +1 / -1: next / previous step; returns the new multiplier
  stepSensitivity(dir) {
    this.sensIndex = Math.min(this.levels.length - 1, Math.max(0, this.sensIndex + dir));
    try { if (this._storageKey) localStorage.setItem(this._storageKey, String(this.sensIndex)); } catch (e) { /* ignore */ }
    return this.sensitivity;
  }
  get canStep() { return { up: this.sensIndex < this.levels.length - 1, down: this.sensIndex > 0 }; }
  update() {}
  reset() { this.normX = 0.5; this._down = false; } // new run: the group is back in the middle
  sync(n) { this.normX = n; }                       // the game reports where the group really is allowed to be
  consumeTouchStart() { const t = this._touched; this._touched = false; return t; }
}

// Plays the game by itself (QA/dev only, ?autoplay=1). Reads only public game state.
export class AutopilotInput {
  constructor(game, { startDelay = 0.6, dodge = true } = {}) {
    this.game = game; this.normX = 0.5; this._touched = false; this._t = 0;
    this.startDelay = startDelay; this.dodge = dodge; this._idle = 0;
  }
  update(dt) {
    this._t += dt;
    const g = this.game;
    // (re)start after every reset / level change: touch once the game has been idle for startDelay seconds
    if (g.state === 'Idle') { this._idle += dt; if (this._idle > this.startDelay) { this._touched = true; this._idle = 0; } } else this._idle = 0;
    if (g.state !== 'Running') return;
    const hw = g.level.roadHalfWidth;
    let target = 0;
    // pick the best next gate lane
    const gate = g.level.gates.find((x) => !x.done && x.z > g.z - 0.1 && x.z - g.z < 22);
    if (gate) {
      const n = g.crowd.count;
      const val = (s) => (s.op === 'add' ? n + s.value : n * s.value);
      target = val(gate.left) >= val(gate.right) ? -hw / 2 : hw / 2;
    }
    // aim for the jump pad when a gap is coming
    for (const gap of g.level.gaps) {
      if (gap.pad.z - g.z < 11 && g.z < gap.pad.z + gap.pad.depth) target = Math.min(hw - 0.3, (gap.pad.xMin + gap.pad.xMax) / 2 + 0.6);
    }
    if (this.dodge) {
      for (const s of g.level.saws) {
        const dz = s.z - g.z;
        const overGap = g.level.gaps.some((gp) => s.z > gp.zStart - 1 && s.z < gp.zEnd + 1); // jump over it instead
        if (dz > -1 && dz < 14 && !s.row && !overGap) {
          const sx = g.level.sawX(s, g.time);
          target = sx > 0 ? Math.min(target, sx - 2.0) : Math.max(target, sx + 2.0);
          target = Math.max(-hw + 0.3, Math.min(hw - 0.3, target));
        }
      }
    }
    this.normX = 0.5 + target / (2 * hw);
  }
  consumeTouchStart() { const t = this._touched; this._touched = false; return t; }
}
