// GameController: the whole M01 rule set as a state machine. NO rendering and no three.js import.
// Unity: GameController MonoBehaviour (Update -> tick(dt)); events -> C# events.
//
// States: Idle -> Running <-> Fighting -> Finished -> Win | Lose
// Events emitted (payloads in comments) are the only contract the view/UI layers use.

import { Crowd } from './Crowd.js';

export class GameController {
  constructor({ config, level, levels, bus, input, rng = Math.random }) {
    this.rng = rng;
    this.cfg = config;
    this.levels = levels || [level]; // several levels: nextLevel() cycles through them
    this.levelIndex = 0;
    this.level = this.levels[0];
    this.bus = bus;
    this.input = input;
    this.crowd = new Crowd(config.crowd, this.rng, this.level.unitSize, this.level.roadHalfWidth);
    this.losses = 0;    // lost attempts in a row on this level; after cfg.difficulty.easyAfterLosses the next attempt is easy
    this.easy = false;
    this.reset();
  }

  reset() {
    this.level.reset();
    const dc = this.cfg.difficulty;
    this.easy = !!dc && this.losses >= dc.easyAfterLosses;
    if (dc) this.level.vary(this.rng, dc, this.easy ? dc.easyFactor : 1); // new obstacle numbers every attempt
    this.bus.emit('level:varied', { level: this.level, easy: this.easy, losses: this.losses });
    this.crowd = new Crowd(this.cfg.crowd, this.rng, this.level.unitSize, this.level.roadHalfWidth);
    this.state = 'Idle';
    this.time = 0;       // seconds since the first touch (drives saw patrol)
    this.z = 0;
    this.x = 0;
    this._targetX = 0;
    this._fightAcc = 0;
    this._loseTimer = null;
    this._finishT = 0;
    this._finishFlags = {};
    this._runEnded = false; this._reachedEnd = false; this._endT = 0;
    this.coins = 0;
    this.crowd.sizeT = 0; this.crowd._sizeSeen = -1; // starts big, shrinks on the way to the first gate
    if (this.fixedSizeT !== undefined) this.crowd.sizeT = this.fixedSizeT;
    this.crowd.add(this.level.startCount);
    this.input.reset?.(); // relative drag: the new run starts with the finger "in the middle"
    this.bus.emit('reset', {});
    this.bus.emit('state', { state: this.state });
    this.bus.emit('count', { count: this.crowd.count });
  }

  get levelNumber() { return this.levelIndex + 1; }

  // switch level: views rebuild on 'level:loaded', then everything resets
  loadLevel(i) {
    this.levelIndex = i; this.level = this.levels[i]; this.losses = 0;
    this.bus.emit('level:loaded', { index: i, level: this.level });
    this.reset();
  }
  nextLevel() { this.loadLevel((this.levelIndex + 1) % this.levels.length); }

  get clampX() { return this.level.roadHalfWidth - this.cfg.run.clampMargin; }

  _setState(s) { this.state = s; this.bus.emit('state', { state: s }); }

  tick(dt) {
    dt = Math.min(dt, 0.05);
    this.input.update(dt);
    switch (this.state) {
      case 'Idle':
        if (this.input.consumeTouchStart()) this._setState('Running'); // FX-01
        break;
      case 'Running': this._tickRunning(dt); break;
      case 'Fighting': this._tickFighting(dt); break;
      case 'Finished': this._tickFinished(dt); break;
      default: break;
    }
    this._updateSize();
    if (this.state !== 'Idle') this.crowd.update(dt, this.x);
    if (this._loseTimer !== null) {
      this._loseTimer -= dt;
      if (this._loseTimer <= 0) { this._loseTimer = null; this.losses++; this._setState('Lose'); this.bus.emit('result:lose', { losses: this.losses }); }
    }
  }

  // unit size follows the run progress to the first gate (the same for every level and count); fixedSizeT overrides it (stress tests)
  _updateSize() {
    const g0 = this.level.gates.length ? this.level.gates[0].z : 10;
    this.crowd.setSizeProgress(this.fixedSizeT !== undefined ? this.fixedSizeT : this.state === 'Idle' ? 0 : this.z / g0);
  }

  // ---- movement -------------------------------------------------------
  _steerX(dt) {
    const hw = this.level.roadHalfWidth;
    this._targetX = (this.input.normX - 0.5) * 2 * hw;
    this._targetX = Math.max(-this.clampX, Math.min(this.clampX, this._targetX));
    this.input.sync?.(this._targetX / (2 * hw) + 0.5); // keep the input inside the reachable range (no dead zone at the road edge)
    const k = 1 - Math.exp(-dt / Math.max(0.0001, this.cfg.run.followSmooth));
    this.x += (this._targetX - this.x) * k;
  }

  _tickRunning(dt) {
    this.time += dt;
    this._steerX(dt);
    const prev = this.z;
    this.z += this.cfg.run.speed * dt;
    this._checkGates(prev);
    this._checkGaps();
    this._checkSaws(prev, dt);
    if (this.state === 'Lose' || this._loseTimer !== null) return;
    this._checkBoss();
    if (this.state === 'Running' && this.z >= this.level.finishZ) this._startFinish();
  }

  // ---- gates ------------------------------------------------------------
  _checkGates(prev) {
    for (const g of this.level.gates) {
      if (g.done || !(prev < g.z && this.z >= g.z)) continue;
      const side = this.x < 0 ? 'left' : 'right';
      const lane = g[side];
      const before = this.crowd.count;
      let after = lane.op === 'add' ? before + lane.value : before * lane.value;
      if (after > this.level.maxCount) after = this.level.maxCount; // crowd cap (Infinity when the level has none)
      const ids = this.crowd.add(after - before);
      g.done = true; g.takenSide = side;
      this.bus.emit('gate:applied', { gate: g, side, op: lane.op, value: lane.value, before, after, ids });
      this.bus.emit('count', { count: this.crowd.count });
    }
  }

  // ---- jump ramp + gap ----------------------------------------------------
  // The crowd takes the ramp as one decision (no unit falls by itself): when the FRONT of the pack reaches the ramp and the crowd
  // is over it (margin of half the pack), every unit is marked to jump. Each unit then flies the SAME parabola, but as a function of
  // its OWN z: the unit in front leaves and lands first and the ones behind follow one after another, like a stream.
  // If the crowd misses the ramp, nobody jumps and the units that enter the gap fall.
  _checkGaps() {
    const fell = [];
    let bounced = false;
    for (const gap of this.level.gaps) {
      const p = gap.pad, landZ = this.level.rampEndZ(gap) + this.level.flightLength(gap);
      if (!gap.state && this.z + this._frontOz() * this.cfg.jump.lag >= p.z) {
        const tol = Math.min(this.crowd.formationRadius(), this.crowd.halfWidth) * 0.5; // across the road only (a long pack is not wide)
        if (this.x >= p.xMin - tol && this.x <= p.xMax + tol) {
          gap.state = 'air';
          for (const u of this.crowd.units) { u.air = { gap: gap.id }; u.padDone = true; }
          bounced = true;
        } else gap.state = 'missed';
      }
      if (gap.state === 'air' && this.z + this._rearOz() * this.cfg.jump.lag >= landZ) { gap.state = 'done'; for (const u of this.crowd.units) u.air = null; } // the whole crowd lands together
      if (gap.state === 'missed') for (const u of this.crowd.units) { const wz = this.z + u.oz; if (wz > gap.zStart + 0.3 && wz < gap.zEnd) fell.push(u.id); }
    }
    if (bounced) this.bus.emit('pad:bounce', {});
    if (fell.length) this._killUnits(fell, 'fall');
  }

  _frontOz() { let m = 0; for (const u of this.crowd.units) if (u.oz > m) m = u.oz; return m; }
  _rearOz() { let m = 0; for (const u of this.crowd.units) if (u.oz < m) m = u.oz; return m; }

  // a unit counts as "in the air" (immune to saws) while its jump height exceeds this
  _isAirborne(u) {
    if (!u.air) return false;
    const gap = this.level.gaps.find((q) => q.id === u.air.gap);
    return !!gap && this.level.jumpOffset(gap, this.z + u.oz * this.cfg.jump.lag) > 0.35; // each unit's own height on the shared parabola
  }

  // ---- saws -------------------------------------------------------------
  // Saws cut on a fixed tick (cfg.saw.tick) and each tick removes at most
  // max(minPerTick, ceil(fraction * count)) of the overlapped units (OBS: 73->57->44 in 2x125 ms).
  _checkSaws(prev, dt) {
    const sc = this.cfg.saw;
    this._sawAcc = (this._sawAcc || 0) + dt;
    if (this._sawAcc >= sc.tick) {
      this._sawAcc %= sc.tick;
      const r = this.crowd.unitRadius();
      const hits = []; const seen = new Set(); const srcOf = new Map();
      for (const s of this.level.saws) {
        const sx = this.level.sawX(s, this.time);
        for (const u of this.crowd.units) {
          if (this._isAirborne(u)) continue; // jumped over the saw
          const dx = this.x + u.ox - sx, dz = this.z + u.oz - s.z;
          const d2 = dx * dx + dz * dz;
          const kr = s.radius * (sc.killScale ?? 1) + r * 0.5;
          if (d2 < kr * kr && !seen.has(u.id)) { seen.add(u.id); hits.push({ id: u.id, d2 }); srcOf.set(u.id, { x: sx, z: s.z }); }
        }
      }
      if (hits.length) {
        const cap = Math.max(Math.max(1, Math.round(sc.minPerTick * this.level.sawScale)), Math.ceil(sc.fraction * this.level.sawScale * this.crowd.count));
        hits.sort((a, b) => a.d2 - b.d2);
        this._killUnits(hits.slice(0, cap).map((h) => h.id), 'saw', srcOf);
      }
    }
    // FX-10: crowd squashes when it crosses the saw row
    for (const s of this.level.saws) {
      if (s.row && !s._crossed && this.z >= s.z) {
        s._crossed = true;
        if (s.id === 'row_0' && !this.level.gaps.some((gp) => gp.state === 'air')) this.bus.emit('crowd:squash', {}); // the squash is for running through the blades; a crowd that jumps over them keeps its shape
      }
    }
  }

  // src: where the killing came from (Map id -> {x, z}, or one {x, z} for all): the view flings / lunges the dying units accordingly
  _killUnits(ids, cause, src = null) {
    const removed = this.crowd.remove(ids, { close: cause === 'boss' || cause === 'barrier' });
    for (const id of removed) this.bus.emit('unit:killed', { id, cause, src: src instanceof Map ? src.get(id) : src });
    this.bus.emit('count', { count: this.crowd.count });
    if (this.crowd.count <= 0 && this._loseTimer === null && this.state !== 'Lose' && this.state !== 'Finished' && this.state !== 'Win') {
      this._loseTimer = this.cfg.lose.delay; // 0.4 s before the Lose UI
      this.bus.emit('crowd:wiped', {});
    }
  }

  // ---- boss ---------------------------------------------------------------
  _checkBoss() {
    const b = this.level.boss;
    if (!b.alive) return;
    // the HEAD of the pack (not its centre) stops stopGap short of the apple, so the units that attack are always visible
    const stopZ = b.z - b.radius - this.cfg.fight.stopGap - this._frontOz();
    if (!b.triggered && this.z >= stopZ - 9) { // FX-06: ~0.9 s anticipation
      b.triggered = true; b.state = 'angry';
      this.bus.emit('boss:state', { state: 'angry' });
    }
    if (this.z >= stopZ) {
      this.z = stopZ;
      this._fightAcc = 0;
      b.state = 'panic';
      this.bus.emit('boss:state', { state: 'panic' });
      this._setState('Fighting');
    }
  }

  _tickFighting(dt) {
    this._steerX(dt);
    if (this._loseTimer !== null) return;       // crowd wiped: waiting for the Lose UI
    const b = this.level.boss, f = this.cfg.fight;
    const perTick = b.perTick ?? f.perTick; // levels with big crowds fight faster
    this._fightAcc += dt;
    while (this._fightAcc >= f.tick && this.state === 'Fighting') {
      this._fightAcc -= f.tick;
      b.hp -= perTick;                         // spec: both lose ~4 per tick (level 1)
      this.bus.emit('boss:count', { count: Math.max(0, b.hp), max: b.count });
      const units = [...this.crowd.units].sort((p, q) => q.oz - p.oz).slice(0, Math.min(perTick, this.crowd.count));
      this._killUnits(units.map((u) => u.id), 'boss', { x: 0, z: b.z });
      this.bus.emit('boss:hit', { n: units.length });
      if (b.hp <= 0) { this._bossDies(); return; }
      if (this.crowd.count <= 0) { this.bus.emit('boss:state', { state: 'smile' }); return; }
    }
  }

  _bossDies() {
    const b = this.level.boss;
    b.alive = false; b.hp = 0;
    this.bus.emit('boss:state', { state: 'dead' }); // FX-08: squash then shatter
    this._setState('Running');
  }

  // ---- finish -------------------------------------------------------------
  _startFinish() {
    this._finishT = 0;
    this._finishFlags = {};
    this._runEnded = false; this._endT = 0;
    this._setState('Finished');
    this.bus.emit('win:finish', {});
  }

  // After the finish line the crowd runs down the rainbow runway and rams the rank barriers
  // (#20, #19, #18). Each barrier costs `hp` units and splits in two when the crowd has enough;
  // with fewer units the crowd is used up on it and the run ends there. Either way the level is won.
  _tickFinished(dt) {
    this._finishT += dt;
    this._steerX(dt);
    this.x += (0 - this.x) * Math.min(1, dt * 3);
    if (!this._runEnded) {
      this.z += this.cfg.run.speed * dt;
      for (const b of this.level.barriers) {
        if (b.broken || this.z < b.z - 0.4) continue;
        if (this.crowd.count >= b.hp) {
          const ids = [...this.crowd.units].sort((p, q) => q.oz - p.oz).slice(0, b.hp).map((u) => u.id);
          b.broken = true;
          this._killUnits(ids, 'barrier', { x: 0, z: b.z });
          this.bus.emit('barrier:break', { index: b.index, label: b.label, cost: b.hp });
        } else {
          this._killUnits(this.crowd.units.map((u) => u.id), 'barrier');
          this.z = b.z - 0.4; this._runEnded = true; this._reachedEnd = false;
          this.bus.emit('barrier:blocked', { index: b.index, label: b.label });
          break;
        }
      }
      if (!this._runEnded && this.z >= this.level.runwayEndZ) { this.z = this.level.runwayEndZ; this._runEnded = true; this._reachedEnd = true; }
      if (this._runEnded) this._endT = 0;
      return;
    }
    this._endT += dt;
    const w = this.cfg.win, t = this._endT, fl = this._finishFlags;
    const once = (k, cond, fn) => { if (cond && !fl[k]) { fl[k] = true; fn(); } };
    once('fries', this._reachedEnd && t >= w.friesPopAt, () => this.bus.emit('win:fries', {}));      // FX-12
    once('coin', t >= w.coinAt, () => {                                                              // FX-15
      this.coins += this.level.data.rewards.coinsOnWin;
      this.bus.emit('win:coin', { coins: this.coins });
    });
    once('card', t >= w.cardAt, () => { this._setState('Win'); this.losses = 0; this.bus.emit('result:win', { coins: this.coins, gauge: this.level.data.rewards.gaugePercent }); }); // FX-16
  }

  // public helpers for UI
  restart() { this.reset(); }
}
