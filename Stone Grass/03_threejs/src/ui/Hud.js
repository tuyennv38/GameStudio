// Hud: DOM overlay anchored by % of the stage (Unity: Canvas, CanvasScaler 720x1600 "match width", RectTransform anchors).
// place(el, {x, y, w, h}): x,y = centre as % of the stage from the top-left, w = width as % of the stage width, h = height as % of the stage height.
// Every on-screen position is these numbers (spec §1 table). READ-ONLY on the game; the only input back is none (no buttons in the core loop).
// Sprites from the asset pack: stars, joystick ring/knob, hand, green arrows. Icons without a sprite (gear, gem, coin, bonus icons,
// gauge, shop) are drawn with code (MANIFEST rows E01-E03, E05-E07 are "(code)" GAPs).
import { GameConfig } from '../config/GameConfig.js';

export function place(el, { x, y, w, h }) {
  el.style.position = 'absolute';
  el.style.left = x + '%'; el.style.top = y + '%'; el.style.width = w + '%';
  el.style.height = h !== undefined ? h + '%' : 'auto';
  el.style.transform = 'translate(-50%, -50%)';
}

function canvasIcon(size, draw) {
  const c = document.createElement('canvas'); c.width = c.height = size; draw(c.getContext('2d'), size);
  c.style.display = 'block'; return c;
}
const drawGear = (g, s) => { g.translate(s / 2, s / 2); g.fillStyle = '#3a3d44'; for (let i = 0; i < 8; i++) { g.rotate(Math.PI / 4); g.fillRect(-s * 0.09, -s * 0.46, s * 0.18, s * 0.2); } g.beginPath(); g.arc(0, 0, s * 0.33, 0, 7); g.fill(); g.fillStyle = '#d7dbe0'; g.beginPath(); g.arc(0, 0, s * 0.13, 0, 7); g.fill(); };
const drawGem = (g, s) => { g.fillStyle = '#2fc6ff'; g.beginPath(); g.moveTo(s * 0.5, s * 0.92); g.lineTo(s * 0.06, s * 0.38); g.lineTo(s * 0.25, s * 0.1); g.lineTo(s * 0.75, s * 0.1); g.lineTo(s * 0.94, s * 0.38); g.closePath(); g.fill(); g.fillStyle = 'rgba(255,255,255,0.45)'; g.beginPath(); g.moveTo(s * 0.25, s * 0.1); g.lineTo(s * 0.5, s * 0.38); g.lineTo(s * 0.75, s * 0.1); g.closePath(); g.fill(); };
const drawCoin = (g, s) => { g.fillStyle = '#e6a812'; g.beginPath(); g.arc(s / 2, s / 2, s * 0.46, 0, 7); g.fill(); g.fillStyle = '#ffd43b'; g.beginPath(); g.arc(s / 2, s / 2, s * 0.36, 0, 7); g.fill(); g.fillStyle = '#b87800'; g.font = `bold ${s * 0.5}px sans-serif`; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText('$', s / 2, s / 2 + 2); };
const drawFlag = (g, s) => { for (let r = 0; r < 4; r++) for (let c = 0; c < 4; c++) { g.fillStyle = (r + c) & 1 ? '#fff' : '#111'; g.fillRect(s * 0.1 + c * s * 0.2, s * 0.1 + r * s * 0.2, s * 0.2, s * 0.2); } };
const drawPot = (g, s) => { g.fillStyle = '#e8721c'; g.beginPath(); g.moveTo(s * 0.15, s * 0.35); g.lineTo(s * 0.85, s * 0.35); g.lineTo(s * 0.72, s * 0.92); g.lineTo(s * 0.28, s * 0.92); g.closePath(); g.fill(); g.fillStyle = '#3aa63a'; g.beginPath(); g.arc(s * 0.5, s * 0.25, s * 0.2, 0, 7); g.fill(); };
const drawBasket = (g, s) => { g.strokeStyle = '#fff'; g.lineWidth = s * 0.09; g.beginPath(); g.moveTo(s * 0.1, s * 0.2); g.lineTo(s * 0.25, s * 0.2); g.lineTo(s * 0.35, s * 0.62); g.lineTo(s * 0.8, s * 0.62); g.lineTo(s * 0.88, s * 0.32); g.lineTo(s * 0.28, s * 0.32); g.stroke(); g.fillStyle = '#fff'; g.beginPath(); g.arc(s * 0.42, s * 0.8, s * 0.07, 0, 7); g.arc(s * 0.74, s * 0.8, s * 0.07, 0, 7); g.fill(); };

export class Hud {
  constructor({ root, assets, game, bus, stage }) {
    this.root = root; this.assets = assets; this.game = game; this.bus = bus; this.stage = stage;
    this.input = game.input; this.sp = { x: 0, y: 0 }; this.cache = {}; this.texts = []; this.ti = 0;
    root.innerHTML = '';
    const el = (tag, css = '', parent = root) => { const e = document.createElement(tag); if (css) e.style.cssText = css; parent.appendChild(e); return e; };
    const img = (key, parent = root) => { const i = assets.image(key).cloneNode(); i.style.display = 'block'; i.style.width = '100%'; parent.appendChild(i); return i; };
    const pill = (box, icon, side) => {
      const p = el('div', 'position:absolute;inset:0;background:#2a2d33;border-radius:999px;box-shadow:inset 0 0 0 0.3cqw #14161a;', box);
      const ic = el('div', `position:absolute;${side}:-2%;top:50%;width:${box.dataset.ic}%;transform:translateY(-50%);`, box); ic.appendChild(icon);
      const t = el('div', 'position:absolute;inset:0;display:flex;align-items:center;justify-content:center;color:#fff;font:900 3.4cqw Arial Black,Arial,sans-serif;padding-left:8%;', box);
      void p; return t;
    };
    // E01 settings gear (7,8) w7
    const e1 = el('div'); place(e1, { x: 7, y: 8, w: 7 }); e1.appendChild(canvasIcon(96, drawGear)); e1.firstChild.style.width = '100%';
    // E02 gem counter (70,7.3) w24 h3 ; E03 coin counter (88,7.3) w18
    const e2 = el('div'); e2.dataset.ic = '26'; place(e2, { x: 70, y: 7.3, w: 24, h: 3 }); const ic2 = canvasIcon(64, drawGem); ic2.style.width = '100%'; this.gemText = pill(e2, ic2, 'left'); this.gemText.textContent = '0';
    const e3 = el('div'); e3.dataset.ic = '30'; place(e3, { x: 88, y: 7.3, w: 18, h: 3 }); const ic3 = canvasIcon(64, drawCoin); ic3.style.width = '100%'; this.coinText = pill(e3, ic3, 'left');
    // E04 progress bar (67,12) w49 h2.2 + 3 stars at x=70/80/90 ; E05 bonus icons under the stars (15.5)
    const e4 = el('div', 'background:#25272c;border-radius:999px;overflow:hidden;box-shadow:inset 0 0 0 0.3cqw #101114;'); place(e4, { x: 67, y: 12, w: 49, h: 2.2 });
    this.barFill = el('div', 'position:absolute;left:0;top:0;bottom:0;width:0%;background:#f08a1c;', e4);
    this.stars = [70, 80, 90].map((x) => { const s = el('div'); place(s, { x, y: 12, w: 6 }); const empty = img('emptyStar', s); const full = img('star', s); full.style.cssText += 'position:absolute;inset:0;display:none;'; return { empty, full }; });
    [[70, drawFlag], [80, drawCoin], [91, drawGem]].forEach(([x, f]) => { const b = el('div'); place(b, { x, y: 15.5, w: 4.2 }); const c = canvasIcon(48, f); c.style.width = '100%'; b.appendChild(c); });
    // E06 vertical gauge "n / 360": pot at the top (7,21), bar (7,28.5) w4 h14, rotated text
    const pot = el('div'); place(pot, { x: 7, y: 21.2, w: 6 }); const pc = canvasIcon(64, drawPot); pc.style.width = '100%'; pot.appendChild(pc);
    const bar = el('div', 'background:#0d0d10;border-radius:1.2cqw;overflow:hidden;box-shadow:0 0 0 0.4cqw #26272b;'); place(bar, { x: 7, y: 29, w: 4, h: 13 });
    this.gaugeClip = el('div', 'position:absolute;inset:0;background:linear-gradient(to top,#3ad03a 0%,#e8d62a 60%,#e23030 100%);clip-path:inset(100% 0 0 0);', bar);
    this.gaugeText = el('div', 'position:absolute;left:50%;top:50%;transform:translate(-50%,-50%) rotate(-90deg);white-space:nowrap;color:#fff;font:900 3.2cqw Arial Black,Arial,sans-serif;text-shadow:0 0 1cqw #000,0 0 0.3cqw #000;'); place(this.gaugeText, { x: 7, y: 29, w: 13 }); this.gaugeText.style.height = 'auto'; this.gaugeText.style.textAlign = 'center'; this.gaugeText.style.transform = 'translate(-50%, -50%) rotate(-90deg)'; this.gaugeText.style.width = 'auto';
    // E07 shop button (95,20): blue, cut by the right edge
    const shop = el('div', 'background:#2a74d9;border-radius:1.6cqw;box-shadow:inset 0 0 0 0.4cqw #17407f;'); place(shop, { x: 95, y: 20, w: 12, h: 5 });
    const sb = canvasIcon(64, drawBasket); sb.style.cssText += 'position:absolute;left:12%;top:50%;width:58%;transform:translateY(-50%);'; shop.appendChild(sb);
    // E20 floating joystick, E21 tutorial hand
    this.ring = el('div', 'display:none;'); place(this.ring, { x: 50, y: 50, w: 12 }); img('joystickRing', this.ring);
    this.knob = el('div', 'display:none;'); place(this.knob, { x: 50, y: 50, w: 6 }); img('joystickKnob', this.knob);
    this.hand = el('div'); this.hand.className = 'hint-bob'; place(this.hand, { x: 55, y: 59, w: 15 }); img('hand', this.hand);
    // E19 floating "+N$" texts (pool)
    for (let i = 0; i < 8; i++) {
      const t = el('div', 'display:none;white-space:nowrap;color:#ffe23a;font:900 5cqw Arial Black,Arial,sans-serif;-webkit-text-stroke:0.5cqw #5a3a00;paint-order:stroke fill;text-shadow:0 0.5cqw 0 #5a3a00;');
      this.texts.push({ el: t, age: 99, x: 0, y: 0 });
    }
    bus.on('sell:paid', (e) => this._float(e.gain));
    bus.on('reset', () => { for (const t of this.texts) { t.age = 99; t.el.style.display = 'none'; } });
  }

  _float(gain) {
    const t = this.texts[this.ti++ % this.texts.length], g = this.game;
    this.stage.project(g.x, 1.6, g.z, this.sp);
    t.x = this.sp.x + ((this.ti % 3) - 1) * 6; t.y = this.sp.y - 4; t.age = 0; t.el.textContent = '+' + gain + '$'; t.el.style.display = 'block';
  }

  update(dt) {
    const g = this.game, c = this.cache, inp = this.input;
    if (c.coins !== g.coins) { c.coins = g.coins; this.coinText.textContent = String(g.coins); }
    if (c.gauge !== g.gauge) {
      c.gauge = g.gauge; this.gaugeText.textContent = g.gauge + ' / ' + GameConfig.gauge.max;
      this.gaugeClip.style.clipPath = `inset(${(100 - 100 * g.gauge / GameConfig.gauge.max).toFixed(1)}% 0 0 0)`;
    }
    const p = Math.min(1, g.collected / GameConfig.progress.target);
    if (c.p !== p) { c.p = p; this.barFill.style.width = (p * 100).toFixed(1) + '%'; this.stars.forEach((s, i) => { const on = p >= GameConfig.progress.stars[i]; s.full.style.display = on ? 'block' : 'none'; }); }
    // joystick: shown only while the finger is down (E20); hand only before the first drag (E21)
    this.hand.style.display = g.state === 'Idle' ? 'block' : 'none';
    const show = inp.touching === true && inp.originX !== undefined && inp.knobX !== undefined && inp.stageW > 0;
    this.ring.style.display = this.knob.style.display = show ? 'block' : 'none';
    if (show) {
      this.ring.style.left = (inp.originX / inp.stageW * 100) + '%'; this.ring.style.top = (inp.originY / inp.stageH * 100) + '%';
      this.knob.style.left = (inp.knobX / inp.stageW * 100) + '%'; this.knob.style.top = (inp.knobY / inp.stageH * 100) + '%';
    }
    for (const t of this.texts) {
      if (t.age > GameConfig.juice.floatTextLife) { t.el.style.display = 'none'; continue; }
      t.age += dt; const u = t.age / GameConfig.juice.floatTextLife;
      t.el.style.left = t.x + '%'; t.el.style.top = (t.y - u * 6) + '%'; t.el.style.opacity = String(1 - u * u); t.el.style.transform = 'translate(-50%,-50%)';
    }
  }
}
