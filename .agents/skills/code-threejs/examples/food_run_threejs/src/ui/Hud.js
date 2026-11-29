// Hud: DOM overlay (HTML/CSS) anchored by % like a Unity Canvas with anchors (BUILD_SPEC 1c).
// Elements: gear (E01), drag hint (E04), dim overlay (E24), win card (E25-E27, E29), lose panel (E28-E29), flying coin (E22).
// Unity: Canvas (Screen Space Overlay, CanvasScaler 720x1600 match=width) + RectTransform anchors given in `place()` calls.
import { GameConfig } from '../config/GameConfig.js';
import { tintedCanvas } from '../view/Assets.js';

const C = GameConfig.colors, S = GameConfig.sprites;

// anchor helper: x,y = % of stage from the top-left, w = % of stage width; anchorY='top'|'center'|'bottom'
function place(el, { x, y, w, anchor = 'top' }) {
  el.style.position = 'absolute';
  el.style.left = x + '%';
  el.style.width = w + '%';
  el.style.height = 'auto';
  el.style.transform = 'translate(-50%, -50%)';
  if (anchor === 'bottom') el.style.bottom = (100 - y) + '%'; else el.style.top = y + '%';
  if (anchor === 'bottom') el.style.transform = 'translate(-50%, 50%)';
}

export class Hud {
  constructor({ root, assets, font, labels, game, bus }) {
    this.root = root; this.assets = assets; this.font = font; this.labels = labels; this.game = game; this.bus = bus;
    root.innerHTML = '';
    this.mk = (tag = 'div', css = '') => { const e = document.createElement(tag); if (css) e.style.cssText = css; return e; };

    // E01 gear
    this.gear = tintedCanvas(assets.image(S.gear), C.gearTint); this.gear.dataset.uiButton = '1';
    place(this.gear, { x: 6.5, y: 15, w: 8 }); this.gear.style.height = 'auto'; root.appendChild(this.gear);
    this.buildSensitivity();
    // E04 hint
    this.hint = assets.image(S.dragHint).cloneNode(); this.hint.draggable = false;
    place(this.hint, { x: 55, y: 89, w: 60 }); this.hint.classList.add('hint-bob'); root.appendChild(this.hint);

    // E24 dim
    this.dim = this.mk('div', 'position:absolute;inset:0;background:rgba(70,70,76,0.62);display:none;');
    root.appendChild(this.dim);

    this.buildWin(); this.buildLose();

    // flying coin (E22) : red coin with "1"
    this.coin = this.coinCanvas(1); this.coin.style.display = 'none'; place(this.coin, { x: 50, y: 58, w: 12 }); root.appendChild(this.coin);

    bus.on('state', ({ state }) => { if (state === 'Running') this.hideIdle(); });
    bus.on('reset', () => this.onReset());
    bus.on('result:lose', () => this.showLose());
    bus.on('win:coin', () => this.flyCoin());
    bus.on('result:win', (e) => this.showWin(e));
    this.onReset();
  }

  // Sensitivity buttons in the two top corners: "-" (left) lowers, "+" (right) raises how far the group moves per drag.
  // They swallow the press (data-ui-button), so they never start a run or steer. Unity: two Buttons anchored top-left / top-right.
  buildSensitivity() {
    const mkBtn = (sym, x) => {
      const b = this.mk('div', 'pointer-events:auto;cursor:pointer;aspect-ratio:1/1;border-radius:50%;background:rgba(27,42,107,0.62);border:0.45vh solid #fff;box-shadow:0 0 0 0.35vh #111;');
      b.dataset.uiButton = '1'; b.setAttribute('role', 'button'); b.setAttribute('aria-label', sym === '+' ? 'Increase sensitivity' : 'Decrease sensitivity');
      const bar = (css) => { const d = this.mk('div', 'position:absolute;left:50%;top:50%;background:#fff;border-radius:99px;transform:translate(-50%,-50%);' + css); b.appendChild(d); };
      bar('width:52%;height:13%;');                 // horizontal bar: "-" and "+"
      if (sym === '+') bar('width:13%;height:52%;'); // vertical bar: only "+"
      place(b, { x, y: 6.2, w: 11 }); this.root.appendChild(b); return b;
    };
    this.sensMinus = mkBtn('-', 8); this.sensPlus = mkBtn('+', 92);
    this.sensLabel = this.mk('div', 'position:absolute;left:50%;top:6.2%;transform:translate(-50%,-50%);padding:0.4vh 2.2vw;border-radius:99px;background:rgba(27,42,107,0.55);color:#fff;font:800 2.6vh system-ui,sans-serif;letter-spacing:0.05em;pointer-events:none;transition:opacity .25s,transform .25s;');
    this.root.appendChild(this.sensLabel);
    const step = (dir) => {
      const inp = this.game.input; if (!inp || !inp.stepSensitivity) return;
      inp.stepSensitivity(dir); this.refreshSensitivity(true);
    };
    this.sensMinus.addEventListener('click', () => step(-1));
    this.sensPlus.addEventListener('click', () => step(+1));
    this.refreshSensitivity(false);
  }

  refreshSensitivity(flash) {
    const inp = this.game.input, ok = inp && inp.stepSensitivity;
    const v = ok ? inp.sensitivity : 1, can = ok ? inp.canStep : { up: false, down: false };
    this.sensLabel.textContent = '×' + (Math.round(v * 100) / 100).toString();
    this.sensMinus.style.opacity = can.down ? '1' : '0.4'; this.sensPlus.style.opacity = can.up ? '1' : '0.4';
    this.sensLabel.style.opacity = flash ? '1' : '0.65';
    this.sensLabel.style.transform = 'translate(-50%,-50%) scale(' + (flash ? 1.25 : 1) + ')';
    clearTimeout(this._sensT); if (flash) this._sensT = setTimeout(() => this.refreshSensitivity(false), 900);
  }

  coinCanvas(n) {
    const c = this.labels.badgeCanvas(String(n), C.coinRed);
    c.style.pointerEvents = 'none'; return c;
  }

  buildWin() {
    const r = this.root;
    this.win = this.mk('div', 'position:absolute;inset:0;display:none;pointer-events:none;');
    const t1 = this.font.render('Level 1', { height: 80, fill: '#fff', outline: C.navy, outlinePx: 8 });
    const t2 = this.font.render('COMPLETED!', { height: 100, fill: '#fff', outline: C.navy, outlinePx: 9 });
    place(t1, { x: 50, y: 12, w: 34 }); place(t2, { x: 50, y: 18, w: 70 });
    this.win.append(t1, t2);
    // E26 gauge
    this.gauge = this.mk('canvas'); this.gauge.width = 520; this.gauge.height = 290; place(this.gauge, { x: 50, y: 52, w: 52 });
    this.win.appendChild(this.gauge);
    // E27 coin counter
    this.counter = this.mk('div', 'display:flex;align-items:center;justify-content:center;gap:2%;');
    place(this.counter, { x: 50, y: 69, w: 34 });
    this.counterIcon = this.coinCanvas('1'); this.counterIcon.style.width = '26%';
    this.counterNum = this.font.render('0', { height: 80, fill: '#fff', outline: C.navy, outlinePx: 7 }); this.counterNum.style.height = '8vh';
    this.counter.append(this.counterIcon, this.counterNum);
    this.win.appendChild(this.counter);
    // E29 NEXT LEVEL (display only; leaving M01 is out of scope)
    this.nextBtn = this.makeButton('NEXT LEVEL', 60); place(this.nextBtn, { x: 50, y: 82, w: 60 });
    this.win.appendChild(this.nextBtn);
    this.nextBtn.addEventListener('click', () => this.game.nextLevel()); // after the last level it cycles back to the first
    this.title1 = t1;
    r.appendChild(this.win);
  }

  buildLose() {
    this.lose = this.mk('div', 'position:absolute;inset:0;display:none;pointer-events:none;');
    const t = this.font.render('EVERYONE DIED.', { height: 100, fill: '#fff', outline: '#111', outlinePx: 9 });
    place(t, { x: 50, y: 32, w: 75 });
    this.tryBtn = this.makeButton('TRY AGAIN', 50); place(this.tryBtn, { x: 50, y: 82, w: 50 });
    this.tryBtn.addEventListener('click', () => this.game.restart());
    this.lose.append(t, this.tryBtn);
    this.root.appendChild(this.lose);
  }

  makeButton(label, widthPct) {
    const b = this.mk('div');
    b.dataset.uiButton = '1';
    b.style.cssText += `pointer-events:auto;cursor:pointer;aspect-ratio:3.3/1;border-radius:2.2vh;background:url(/assets/FoodRun/Art/${S.button}) center/100% 100% no-repeat;box-shadow:0 0 0 0.45vh #111;display:flex;align-items:center;justify-content:center;`;
    const t = this.font.render(label, { height: 70, fill: '#fff', outline: '#111', outlinePx: 6 });
    t.style.height = '56%'; t.style.width = 'auto'; b.appendChild(t);
    return b;
  }

  hideIdle() { this.gear.style.display = 'none'; this.hint.style.display = 'none'; }

  onReset() {
    this.gear.style.display = ''; this.hint.style.display = '';
    this.dim.style.display = 'none'; this.win.style.display = 'none'; this.lose.style.display = 'none';
    this.coin.style.display = 'none';
    this._gaugeAnim = null; this.drawGauge(0);
  }

  showLose() { this.dim.style.display = ''; this.lose.style.display = ''; }

  flyCoin() { // FX-15: ~650 ms, small -> big, drops to lower middle
    const c = this.coin; c.style.display = ''; c.style.transition = 'none';
    c.style.left = '50%'; c.style.top = '50%'; c.style.width = '4%'; c.style.opacity = '0.2';
    requestAnimationFrame(() => requestAnimationFrame(() => {
      c.style.transition = 'all 650ms cubic-bezier(.2,.9,.3,1.15)';
      c.style.top = '86%'; c.style.width = '24%'; c.style.opacity = '1';
    }));
  }

  setTitle() { // 'Level N' follows the level that was just completed
    const c = this.font.render('Level ' + this.game.levelNumber, { height: 80, fill: '#fff', outline: C.navy, outlinePx: 8 });
    this.title1.width = c.width; this.title1.height = c.height; const g = this.title1.getContext('2d'); g.clearRect(0, 0, c.width, c.height); g.drawImage(c, 0, 0);
  }

  showWin({ coins, gauge }) {
    this.setTitle(); // FX-16: grey overlay in 1 frame, coin flies to counter, gauge 7 -> 26 -> 30
    this.dim.style.display = ''; this.win.style.display = '';
    this.counterNum.getContext('2d').clearRect(0, 0, 9999, 9999);
    const c = this.coin;
    c.style.transition = 'all 220ms ease-in'; c.style.top = '69%'; c.style.width = '9%';
    setTimeout(() => {
      c.style.display = 'none';
      const n = this.font.render(String(coins), { height: 80, fill: '#fff', outline: C.navy, outlinePx: 7 });
      this.counterNum.width = n.width; this.counterNum.height = n.height; this.counterNum.getContext('2d').drawImage(n, 0, 0);
    }, 230);
    const t0 = performance.now(), keys = [[0, 7], [0.5, 26], [1, gauge]];
    const tick = (now) => {
      const k = Math.min(1, (now - t0) / 600);
      let v = keys[0][1];
      for (let i = 1; i < keys.length; i++) if (k >= keys[i - 1][0]) { const a = keys[i - 1], b = keys[i]; v = a[1] + (b[1] - a[1]) * Math.min(1, (k - a[0]) / (b[0] - a[0])); }
      this.drawGauge(v);
      if (k < 1 && this.win.style.display !== 'none') requestAnimationFrame(tick);
    };
    requestAnimationFrame(tick);
  }

  drawGauge(pct) {
    const c = this.gauge, g = c.getContext('2d'); const W = c.width, H = c.height;
    g.clearRect(0, 0, W, H);
    const cx = W / 2, cy = H - 40, R = 220;
    g.lineCap = 'round';
    g.lineWidth = 64; g.strokeStyle = 'rgba(20,30,60,0.55)';
    g.beginPath(); g.arc(cx, cy, R, Math.PI, 2 * Math.PI); g.stroke();
    g.lineWidth = 46; g.strokeStyle = C.gauge;
    if (pct > 0) { g.beginPath(); g.arc(cx, cy, R, Math.PI, Math.PI + Math.PI * Math.min(1, pct / 100)); g.stroke(); }
    const txt = this.font.render(Math.round(pct) + '%', { height: 90, fill: '#fff', outline: C.navy, outlinePx: 8 });
    g.drawImage(txt, cx - txt.width / 2, cy - txt.height - 10);
  }
}
