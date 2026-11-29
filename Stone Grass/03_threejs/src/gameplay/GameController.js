// GameController: the whole rule set as a state machine. NO rendering, NO three.js, NO DOM, NO Math.random, NO wall-clock.
// Unity: GameController (plain C# class) whose Tick(dt) is called by Bootstrap; events -> C# events.
//
// States: 'Idle' (tutorial, waiting for the first drag) -> 'Mowing' <-> 'Selling'. There is no Win/Lose (spec §4/§5 NOT_OBSERVED, endless game).
// Contract (names kept for the Unity port and the parity trace):
//   constructor({ config, level, bus, input, rng })   input = { update(dt), dirX, dirZ, consumeTouchStart() }
//   tick(dt) / reset() / restart() / state / setSawCount(n)
// Events: see docs/EVENTS.md.

export class GameController {
  constructor({ config, level, bus, input, rng = null }) {
    this.cfg = config; this.level = level; this.bus = bus; this.input = input; this.rng = rng;
    // Flying-block pool, allocated once (no per-block objects at runtime).
    this.flying = [];
    for (let i = 0; i < config.gauge.poolSize; i++) this.flying.push({ active: false, t: 0, sx: 0, sz: 0, slot: 0 });
    this.sawCount = config.saws.startCount;
    this.reset();
  }

  reset() {
    this.level.reset();
    const lv = this.level, m = this.cfg.mower;
    this.state = 'Idle';
    this.time = 0;                       // seconds since the first input
    this.x = lv.start.x; this.z = lv.start.z; this.heading = m.startHeading; this.speed = 0;
    this.gauge = 0;                      // blocks landed in the trolley tower (0..max)
    this.full = false;
    this.coins = 0; this.collected = 0;  // collected = total blocks ever landed (level progress)
    this.blockAcc = 0;                   // fractional blocks from cut cells
    this.queue = 0;                      // whole blocks waiting to be launched
    this.cubeCd = 0; this.air = 0;       // launch cooldown, blocks in flight
    for (const c of this.flying) c.active = false;
    this.sellAcc = 0; this.payAcc = 0; this.payT = 0; this.sold = 0; this.sales = 0;
    this.sawX = this.x; this.sawZ = this.z; // last saw centre (origin of flying blocks)
    this.bus.emit('reset', {});
    this.bus.emit('state', { state: this.state });
  }

  _setState(s) { this.state = s; this.bus.emit('state', { state: s }); }

  setSawCount(n) { this.sawCount = n < 1 ? 1 : (n > 3 ? 3 : n); }

  // Saw centre i in gameplay axes. right vector = (cos h, -sin h).
  sawPos(i, out) {
    const lat = this.cfg.saws.lateral[this.sawCount][i], f = this.cfg.saws.forward;
    const s = Math.sin(this.heading), c = Math.cos(this.heading);
    out.x = this.x + s * f + c * lat;
    out.z = this.z + c * f - s * lat;
  }

  tick(dt) {
    dt = Math.min(dt, 0.05);
    this.input.update(dt);
    if (this.state === 'Idle') {
      if (this.input.consumeTouchStart()) this._setState('Mowing');
      return;
    }
    this.time += dt;
    this._moveMower(dt);
    this._cutGrass();
    this._launchBlocks(dt);
    this._landBlocks(dt);
    this._checkSell();
    this._sell(dt);
  }

  _moveMower(dt) {
    const m = this.cfg.mower, dx = this.input.dirX, dz = this.input.dirZ;
    const mag = Math.sqrt(dx * dx + dz * dz);
    let target = 0;
    if (mag > m.deadzone) {
      const want = Math.atan2(dx, dz);
      let d = want - this.heading;
      while (d > Math.PI) d -= 2 * Math.PI;
      while (d < -Math.PI) d += 2 * Math.PI;
      const step = m.turnRate * dt;
      this.heading += d > step ? step : (d < -step ? -step : d);
      target = m.speed;
    }
    const a = m.accel * dt;
    if (this.speed < target) this.speed = Math.min(target, this.speed + a); else this.speed = Math.max(target, this.speed - a);
    this.x += Math.sin(this.heading) * this.speed * dt;
    this.z += Math.cos(this.heading) * this.speed * dt;
    const b = this.level.bounds;
    if (this.x < b.xMin) this.x = b.xMin; else if (this.x > b.xMax) this.x = b.xMax;
    if (this.z < b.zMin) this.z = b.zMin; else if (this.z > b.zMax) this.z = b.zMax;
  }

  // FEEL-01: every uncut cell touched by a saw is cut at once; cut cells turn into blocks at gauge.yieldPerCell each.
  _cutGrass() {
    const p = this._p || (this._p = { x: 0, z: 0 });
    let cells = 0;
    for (let i = 0; i < this.sawCount; i++) {
      this.sawPos(i, p);
      cells += this.level.field.cutDisc(p.x, p.z, this.cfg.saws.radius);
      if (i === 0 || cells > 0) { this.sawX = p.x; this.sawZ = p.z; }
    }
    if (cells > 0) {
      if (this.full) { this.blockAcc = 0; return; } // GAP: cutting while full (NOT_OBSERVED) gives nothing
      this.blockAcc += cells * this.cfg.gauge.yieldPerCell;
      const whole = Math.floor(this.blockAcc);
      this.queue += whole; this.blockAcc -= whole;
    }
  }

  // FEEL-02: one block leaves the saw every spawnInterval while blocks are queued.
  _launchBlocks(dt) {
    const g = this.cfg.gauge;
    if (this.cubeCd > 0) this.cubeCd -= dt;
    while (this.queue > 0 && this.cubeCd <= 0) {
      if (this.gauge + this.air >= g.max) { this.queue = 0; break; }
      let c = null;
      for (let i = 0; i < this.flying.length; i++) if (!this.flying[i].active) { c = this.flying[i]; break; }
      if (c === null) { this.queue = 0; break; }
      c.active = true; c.t = 0; c.sx = this.sawX; c.sz = this.sawZ; c.slot = this.gauge + this.air;
      this.air++; this.queue--; this.cubeCd += g.spawnInterval;
      this.bus.emit('block:launched', { slot: c.slot });
    }
    if (this.queue === 0 && this.cubeCd < 0) this.cubeCd = 0;
  }

  _landBlocks(dt) {
    const g = this.cfg.gauge;
    for (let i = 0; i < this.flying.length; i++) {
      const c = this.flying[i];
      if (!c.active) continue;
      c.t += dt / g.flight;
      if (c.t >= 1) {
        c.active = false; this.air--;
        this.gauge++; this.collected++;
        this.bus.emit('gauge:changed', { count: this.gauge });
        if (this.gauge >= g.max && !this.full) { this.full = true; this.bus.emit('gauge:full', { count: this.gauge }); }
      }
    }
  }

  _checkSell() {
    if (this.state === 'Mowing' && this.gauge > 0 && this.level.inPad(this.x, this.z)) {
      this.sellAcc = 0; this.payAcc = 0; this.payT = 0; this.sold = 0;
      this._setState('Selling');
      this.bus.emit('sell:start', { count: this.gauge });
    }
  }

  // FEEL-04: the tower drains into the funnel; coins are paid in steps of payBatch.
  _sell(dt) {
    if (this.state !== 'Selling') return;
    const s = this.cfg.sell;
    if (!this.level.inPad(this.x, this.z)) { this._setState('Mowing'); this.bus.emit('sell:cancel', {}); return; }
    this.sellAcc += s.blocksPerSec * dt;
    let n = Math.floor(this.sellAcc);
    if (n > this.gauge) n = this.gauge;
    this.sellAcc -= Math.floor(this.sellAcc);
    if (n > 0) {
      this.gauge -= n; this.sold += n; this.payAcc += n * s.coinPerBlock;
      if (this.full && this.gauge < this.cfg.gauge.max) this.full = false;
      this.bus.emit('sell:blocks', { n, count: this.gauge });
      this.bus.emit('gauge:changed', { count: this.gauge });
    }
    this.payT += dt;
    const done = this.gauge === 0;
    if (this.payT >= s.payBatch || done) {
      this.payT = 0;
      const gain = Math.floor(this.payAcc);
      if (gain > 0) { this.payAcc -= gain; this.coins += gain; this.bus.emit('sell:paid', { gain, coins: this.coins }); }
    }
    if (done) {
      this.sales++;
      this.bus.emit('sell:done', { sold: this.sold, coins: this.coins });
      this._setState('Mowing');
    }
  }

  restart() { this.reset(); }
}
