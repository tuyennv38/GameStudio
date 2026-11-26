// Input abstraction. Unity: IGameInput + PointerInput (Input System, Pointer/Touchscreen) + AutopilotInput (tests).
// Contract: update(dt); normX in [0,1] (0 = left edge of the screen, 1 = right); consumeTouchStart().

export class PointerInput {
  constructor(element) {
    this.normX = 0.5;
    this._touched = false;
    this.enabled = true;
    const set = (e) => {
      const r = element.getBoundingClientRect();
      this.normX = Math.min(1, Math.max(0, (e.clientX - r.left) / r.width));
    };
    this._down = false;
    element.addEventListener('pointerdown', (e) => {
      if (!this.enabled) return;
      if (e.target.closest && e.target.closest('[data-ui-button]')) return;
      this._down = true; this._touched = true; set(e);
      element.setPointerCapture?.(e.pointerId);
    });
    element.addEventListener('pointermove', (e) => { if (this._down && this.enabled) set(e); });
    const up = () => { this._down = false; };
    element.addEventListener('pointerup', up);
    element.addEventListener('pointercancel', up);
  }
  update() {}
  consumeTouchStart() { const t = this._touched; this._touched = false; return t; }
}

// Plays the game by itself (QA/dev only, ?autoplay=1). Reads only public game state.
export class AutopilotInput {
  constructor(game, { startDelay = 0.6, dodge = true } = {}) {
    this.game = game; this.normX = 0.5; this._touched = false; this._t = 0;
    this.startDelay = startDelay; this.dodge = dodge; this._started = false;
  }
  update(dt) {
    this._t += dt;
    const g = this.game;
    if (!this._started && this._t > this.startDelay) { this._started = true; this._touched = true; }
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
