// Input abstraction. Unity: IGameInput + PointerInput (Input System, Pointer/Touchscreen) + AutopilotInput (tests).
// Contract: update(dt); dirX, dirZ = steering vector in gameplay axes (screen right = +x, screen up = +z), magnitude 0..1,
// (0,0) = finger up; touching; consumeTouchStart(); reset(); sync() (no-op here).
// This game uses a FLOATING JOYSTICK (OBS spec E20): the press point is the joystick centre and the drag offset from it is the
// direction. That is relative to the press point, never an absolute screen position, so a press without a drag steers nowhere.

export class PointerInput {
  // opts: { radius: joystick radius as a fraction of the stage width }
  constructor(element, opts = {}) {
    this.radius = opts.radius ?? 0.06;   // OBS E20: ring 12 % of the stage width -> radius 6 %
    this.dirX = 0; this.dirZ = 0; this.touching = false;
    this.originX = 0; this.originY = 0;  // press point, px inside the stage (read by the HUD to draw the ring)
    this.knobX = 0; this.knobY = 0;      // knob centre, px inside the stage
    this.stageW = 0; this.stageH = 0;    // stage size in px (HUD converts the px above to %)
    this._touched = false; this.enabled = true; this._id = -1;
    const rect = () => element.getBoundingClientRect();
    const move = (e) => {
      const r = rect(), R = this.radius * r.width; this.stageW = r.width; this.stageH = r.height;
      const px = e.clientX - r.left, py = e.clientY - r.top;
      let ox = px - this.originX, oy = py - this.originY;
      const len = Math.sqrt(ox * ox + oy * oy);
      if (len > R) { ox = ox / len * R; oy = oy / len * R; }
      this.knobX = this.originX + ox; this.knobY = this.originY + oy;
      this.dirX = ox / R; this.dirZ = -oy / R;
    };
    element.addEventListener('pointerdown', (e) => {
      if (!this.enabled || this.touching) return;
      if (e.target.closest && e.target.closest('[data-ui-button]')) return;
      const r = rect(); this.stageW = r.width; this.stageH = r.height;
      this.touching = true; this._touched = true; this._id = e.pointerId;
      this.originX = e.clientX - r.left; this.originY = e.clientY - r.top; this.knobX = this.originX; this.knobY = this.originY;
      this.dirX = 0; this.dirZ = 0;
      element.setPointerCapture?.(e.pointerId);
    });
    element.addEventListener('pointermove', (e) => { if (this.touching && e.pointerId === this._id) move(e); });
    const up = (e) => { if (e.pointerId !== this._id) return; this.touching = false; this._id = -1; this.dirX = 0; this.dirZ = 0; };
    element.addEventListener('pointerup', up);
    element.addEventListener('pointercancel', up);
  }
  update() {}
  reset() { this.touching = false; this._id = -1; this.dirX = 0; this.dirZ = 0; }
  sync() {}
  consumeTouchStart() { const t = this._touched; this._touched = false; return t; }
}

// Plays the game by itself (QA/dev only, ?autoplay=1 and tools/simulate.mjs): boustrophedon lanes over the field, goes to the
// SELL pad when the tower is full, waits there until the sale is done. Reads only public game state.
export class AutopilotInput {
  constructor(game, { startDelay = 0.5 } = {}) {
    this.game = game; this.dirX = 0; this.dirZ = 0; this.touching = false;
    this._touched = false; this._idle = 0; this.startDelay = startDelay; this.wp = 0;
    const ap = game.level.data.autopilot; this.ap = ap;
  }
  update(dt) {
    const g = this.game, ap = this.ap;
    if (g.state === 'Idle') {
      this._idle += dt;
      if (this._idle > this.startDelay) { this._touched = true; this._idle = 0; }
      this.dirX = 0; this.dirZ = 0; return;
    }
    if (g.state === 'Selling') { this.dirX = 0; this.dirZ = 0; return; } // park on the pad until paid
    let tx, tz;
    if (g.full) { tx = g.level.padCenterX; tz = g.level.padCenterZ; }
    else {
      // waypoint wp: lane = wp>>1; even lanes go zA->zB, odd lanes zB->zA; wp&1 = end of the lane
      const lane = this.wp >> 1;
      if (lane >= ap.lanes) { this.wp = 0; return; }
      const up = (lane & 1) === 0;
      tx = ap.xFirst + lane * ap.laneStep;
      tz = ((this.wp & 1) === 0) === up ? ap.zA : ap.zB;
      if (g.z < 10 && (g.x > 2 || g.x < -2) && tz > 11) { tx = 0; tz = 10.2; } // cross the bridge first
      else if (g.z < 10.4 && tz > 11) { tx = Math.max(-2, Math.min(2, tx)); }
      const dx0 = tx - g.x, dz0 = tz - g.z;
      if (dx0 * dx0 + dz0 * dz0 < 0.64) this.wp++;
    }
    if (g.full && g.z > 5 && g.z < 12) { tx = 0; } // come back over the bridge
    const dx = tx - g.x, dz = tz - g.z, len = Math.sqrt(dx * dx + dz * dz);
    if (len < 0.05) { this.dirX = 0; this.dirZ = 0; } else { this.dirX = dx / len; this.dirZ = dz / len; }
    this.touching = true;
  }
  reset() { this.wp = 0; this._idle = 0; this.dirX = 0; this.dirZ = 0; }
  sync() {}
  consumeTouchStart() { const t = this._touched; this._touched = false; return t; }
}
