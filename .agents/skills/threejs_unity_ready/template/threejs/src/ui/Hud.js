// Hud: DOM overlay anchored by % of the stage (Unity: Canvas, CanvasScaler 720x1600 "match width", RectTransform anchors).
// place(el, {x, y, w}): x,y = centre as % of the stage from the top-left, w = width as % of the stage width.
// Keep every on-screen position as these three numbers: they map 1:1 to Unity (anchoredPosition = (x% * 720, -(y% * canvasHeight))).
import { GameConfig } from '../config/GameConfig.js';

export function place(el, { x, y, w }) {
  el.style.position = 'absolute';
  el.style.left = x + '%';
  el.style.top = y + '%';
  el.style.width = w + '%';
  el.style.height = 'auto';
  el.style.transform = 'translate(-50%, -50%)';
}

export class Hud {
  constructor({ root, assets, font, labels, game, bus }) {
    this.root = root; this.assets = assets; this.font = font; this.labels = labels; this.game = game; this.bus = bus;
    root.innerHTML = '';
    // TODO: HUD elements from gameplay_spec.md (hint, counters, win/lose panels, buttons). Buttons: set data-ui-button="1"
    //       so PointerInput does not treat the press as a gameplay drag.
    bus.on('reset', () => this.onReset());
    this.onReset();
  }
  onReset() { /* show idle elements, hide result panels */ }
}
