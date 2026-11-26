// Input abstraction. Unity: IGameInput + PointerInput (Input System / legacy) + AutopilotInput (tests).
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
      if (e.target.closest && e.target.closest('[data-ui-button]')) return; // UI buttons swallow the press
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

// Plays the level by itself for QA and the headless parity trace (?autoplay=1, tools/simulate.mjs).
// It may read ONLY public game state. TODO: implement the steering rule for this game (e.g. pick the best lane).
export class AutopilotInput {
  constructor(game, { startDelay = 0.6 } = {}) {
    this.game = game; this.normX = 0.5; this._touched = false; this._t = 0; this.startDelay = startDelay; this._started = false;
  }
  update(dt) {
    this._t += dt;
    if (!this._started && this._t > this.startDelay) { this._started = true; this._touched = true; }
    if (this.game.state !== 'Running') return;
    // TODO: set this.normX from the game state
  }
  consumeTouchStart() { const t = this._touched; this._touched = false; return t; }
}
