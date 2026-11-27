// Headless checks for: dough squeeze against a wall, plastic shape, randomised numbers, easy mode after 3 losses, 3000-unit cost.
// Usage: node tools/check_features.mjs
import { readFileSync } from 'node:fs';
import { GameConfig } from '../src/config/GameConfig.js';
import { Crowd } from '../src/gameplay/Crowd.js';
import { EventBus } from '../src/core/EventBus.js';
import { LevelModel } from '../src/gameplay/LevelModel.js';
import { GameController } from '../src/gameplay/GameController.js';
import { mulberry32 } from '../src/core/Rng.js';
import { LEVEL_FILES } from '../src/config/Levels.js';

const load = (i) => new LevelModel(JSON.parse(readFileSync(new URL('../public/assets/FoodRun/Data/' + LEVEL_FILES[i], import.meta.url))));
const ok = (c, m) => { console.log((c ? 'OK   ' : 'FAIL ') + m); if (!c) process.exitCode = 1; };
const ext = (c, gx) => { let a = 1e9, b = -1e9, z0 = 1e9, z1 = -1e9; for (const u of c.units) { a = Math.min(a, gx + u.ox); b = Math.max(b, gx + u.ox); z0 = Math.min(z0, u.oz); z1 = Math.max(z1, u.oz); } return { w: b - a, l: z1 - z0, a, b }; };
const settle = (c, gx, sec) => { for (let i = 0; i < sec * 60; i++) c.update(1 / 60, gx); };

// 1) dough
{
  const lv = load(0), c = new Crowd(GameConfig.crowd, mulberry32(1), lv.unitSize, lv.roadHalfWidth);
  c.add(60, { burst: false }); settle(c, 0, 1);
  const r0 = ext(c, 0);
  settle(c, 2.95, 1.5);                       // pushed against the right wall
  const r1 = ext(c, 2.95);
  ok(r1.b <= lv.roadHalfWidth - GameConfig.crowd.wallMargin + 1e-6, `never past the wall (right edge ${r1.b.toFixed(2)} <= ${(lv.roadHalfWidth - 0.1).toFixed(2)})`);
  ok(r1.w < r0.w * 0.85 && r1.l > r0.l * 1.15, `pressed: narrower and longer (w ${r0.w.toFixed(2)}->${r1.w.toFixed(2)}, l ${r0.l.toFixed(2)}->${r1.l.toFixed(2)})`);
  settle(c, 0, 2);                            // back to the middle: shape is kept
  const r2 = ext(c, 0);
  ok(Math.abs(r2.w - r1.w) < 0.15 && Math.abs(r2.l - r1.l) < 0.3, `shape kept after leaving the wall (w ${r2.w.toFixed(2)}, l ${r2.l.toFixed(2)})`);
  c.add(10);                                  // a gate re-kneads it
  settle(c, 0, 2);
  const r3 = ext(c, 0);
  ok(r3.w > r2.w, `a gate rounds the blob again (w ${r3.w.toFixed(2)})`);
  // no overlap blow-up: nearest neighbour distance stays near the lattice pitch
  const u = c.units; let minD = 1e9; for (let i = 0; i < u.length; i++) for (let j = i + 1; j < u.length; j++) minD = Math.min(minD, Math.hypot(u[i].ox - u[j].ox, u[i].oz - u[j].oz));
  ok(minD > c.unitSize() * 0.4, `units do not stack on each other (min distance ${minD.toFixed(2)}, size ${c.unitSize().toFixed(2)})`);
}

// 2) randomised numbers + easy mode
{
  const bus = new EventBus(), input = { normX: 0.5, update() {}, consumeTouchStart: () => false };
  const g = new GameController({ config: GameConfig, level: load(0), bus, input, rng: mulberry32(7) });
  const seen = new Set(); const base = load(0);
  const ratios = [];
  for (let i = 0; i < 12; i++) { g.restart(); seen.add(g.level.boss.count + '/' + g.level.barriers.map((b) => b.hp).join(',')); ratios.push(g.level.boss.count / base.boss.count); }
  ok(seen.size > 6, `numbers differ between attempts (${seen.size} distinct of 12)`);
  ok(ratios.every((r) => r > 0.75 && r < 1.25), `boss stays within +-25% of 40 (min ${Math.min(...ratios).toFixed(2)}, max ${Math.max(...ratios).toFixed(2)})`);
  g.losses = 0; let avg = 0; for (let i = 0; i < 200; i++) { g.restart(); avg += g.level.boss.count; } avg /= 200;
  g.losses = 3; let avgE = 0; for (let i = 0; i < 200; i++) { g.restart(); avgE += g.level.boss.count; } avgE /= 200;
  ok(g.easy && Math.abs(avgE / avg - 0.7) < 0.03, `4th attempt after 3 losses is easy: boss ${avg.toFixed(1)} -> ${avgE.toFixed(1)} (x${(avgE / avg).toFixed(2)})`);
  g.losses = 2; g.restart(); ok(!g.easy, 'after 2 losses it is still normal');
  g.losses = 0; g.state = 'Running'; g.crowd.remove(g.crowd.units.map((u) => u.id)); g._loseTimer = 0; g.tick(0.016);
  ok(g.state === 'Lose' && g.losses === 1, 'a loss is counted');
}

// 3) 3000 units
{
  const lv = load(1); lv.maxCount = 3000;
  const c = new Crowd(GameConfig.crowd, mulberry32(1), lv.unitSize, lv.roadHalfWidth);
  c.add(3000, { burst: false });
  let t0 = performance.now(); for (let i = 0; i < 120; i++) c.update(1 / 60, 0); const upd = (performance.now() - t0) / 120;
  t0 = performance.now(); c.remove(c.units.slice(0, 40).map((u) => u.id)); const rem = performance.now() - t0;
  console.log(`3000 units: size ${c.unitSize().toFixed(3)} (level floor ${lv.unitSize.floor}), Crowd.update ${upd.toFixed(3)} ms/frame, remove(40) ${rem.toFixed(2)} ms, length ${ext(c, 0).l.toFixed(1)} m`);
  ok(upd < 2, 'Crowd.update well below one frame');
  ok(Math.abs(c.unitSize() - lv.unitSize.floor) < 1e-9, `unit size stays at the floor ${lv.unitSize.floor} with 3000 units (no extra shrinking)`);
  const pr = c.units.length; ok(c.units.every((u) => Number.isFinite(u.tz)) && pr === 2960, 'all remaining units have slots');
}

// 4) hits leave holes, the pack closes up later and slowly (regression: it flickered in and out while a saw kept cutting)
{
  const lv = load(0), c = new Crowd(GameConfig.crowd, mulberry32(1), lv.unitSize, lv.roadHalfWidth);
  c.add(60, { burst: false }); settle(c, 0, 1);
  const pos = () => new Map(c.units.map((u) => [u.id, [u.ox, u.oz]]));
  const move = (a) => { let m = 0; for (const u of c.units) { const p = a.get(u.id); m = Math.max(m, Math.hypot(u.ox - p[0], u.oz - p[1])); } return m; };
  const before = pos();
  c.remove(c.units.filter((u) => Math.abs(u.ox) < 0.8 && u.oz > 0).map((u) => u.id));   // a saw cuts a spot
  settle(c, 0, 0.5);
  ok(move(before) < 0.01, `survivors stay put right after a hit (moved ${move(before).toFixed(3)} m): no flicker`);
  const mid = pos(); settle(c, 0, 1.4);
  const m1 = move(mid); settle(c, 0, 5);
  ok(m1 > 0.1, `later the pack starts to close up (moved ${m1.toFixed(2)} m)`);
  let off = 0; for (const u of c.units) off = Math.max(off, Math.hypot(u.ox - u.tx - c.cx, u.oz - u.tz));
  ok(off < 0.05, `and it is closed up after a few seconds (max distance to slot ${off.toFixed(3)} m)`);
  // continuous cutting keeps the hole open, but never longer than gatherMax
  const c2 = new Crowd(GameConfig.crowd, mulberry32(2), lv.unitSize, lv.roadHalfWidth); c2.add(80, { burst: false }); settle(c2, 0, 1);
  let moved = 0; const p0 = new Map(c2.units.map((u) => [u.id, [u.ox, u.oz]]));
  for (let t = 0; t < 1.5 * 60; t++) { if (t % 8 === 0 && c2.count > 20) c2.remove([c2.units[Math.floor(c2.count / 2)].id]); c2.update(1 / 60, 0); }
  for (const u of c2.units) { const p = p0.get(u.id); if (p) moved = Math.max(moved, Math.hypot(u.ox - p[0], u.oz - p[1])); }
  ok(moved < 0.05, `while hits keep coming the pack does not rush into the gaps (max move ${moved.toFixed(3)} m in 1.5 s)`);
}

// 5) head stays at the group position while units die (regression: units used to fly from the tail to the head after every kill)
{
  const lv = load(1), c = new Crowd(GameConfig.crowd, mulberry32(1), lv.unitSize, lv.roadHalfWidth);
  c.add(2000, { burst: false }); settle(c, 0, 0.5);
  const front = () => Math.max(...c.units.map((u) => u.oz));
  const f0 = front();
  for (let k = 0; k < 12; k++) { const ids = c.units.filter(() => Math.random() < 60 / c.units.length).map((u) => u.id); c.remove(ids); settle(c, 0, 0.12); }
  settle(c, 0, 5);
  ok(Math.abs(front() - f0) < 0.3, `after the close-up the head is back at the group position (front ${front().toFixed(2)} m vs ${f0.toFixed(2)} m)`);
}

// 6) boss fight: the attackers always come from the visible head (the pack closes up each tick, no growing hole at the front)
{
  const lv = load(1), c = new Crowd(GameConfig.crowd, mulberry32(3), lv.unitSize, lv.roadHalfWidth);
  c.add(2000, { burst: false }); settle(c, 0, 0.5);
  const front = () => Math.max(...c.units.map((u) => u.oz));
  const f0 = front(); let worstHead = 0, worstVictim = 0;
  for (let tk = 0; tk < 16; tk++) {
    const victims = [...c.units].sort((a, b) => b.oz - a.oz).slice(0, 40);
    worstVictim = Math.max(worstVictim, f0 - Math.min(...victims.map((u) => u.oz)));
    c.remove(victims.map((u) => u.id), { close: true });
    settle(c, 0, 0.125); worstHead = Math.max(worstHead, f0 - front());
  }
  ok(worstHead < 0.8, `head stays at the apple during the fight (max drop ${worstHead.toFixed(2)} m)`);
  ok(worstVictim < 2.2, `every victim is within ${worstVictim.toFixed(2)} m of the head (in view, short lunge)`);
}

// 7) the close-up after a hit is LOCAL: most units never move, nobody crosses the pack (regression: the whole pack was reshuffled)
{
  const lv = load(0);
  for (const [n, cut, label] of [[60, (u) => Math.abs(u.ox) < 0.8 && u.oz > 0, 'front bite'], [120, (u) => Math.hypot(u.ox - 1, u.oz) < 0.9, 'inner hole'], [120, (u) => u.ox > 1.2 && u.oz < 0.5, 'side bite']]) {
    const c = new Crowd(GameConfig.crowd, mulberry32(1), lv.unitSize, lv.roadHalfWidth);
    c.add(n, { burst: false }); settle(c, 0, 1);
    const before = new Map(c.units.map((u) => [u.id, [u.ox, u.oz]]));
    c.remove(c.units.filter(cut).map((u) => u.id)); settle(c, 0, 6);
    const d = c.units.map((u) => Math.hypot(u.ox - before.get(u.id)[0], u.oz - before.get(u.id)[1]));
    const moved = d.filter((x) => x > 0.3).length, far = d.filter((x) => x > 2).length;
    ok(far === 0 && moved < c.units.length * 0.45, `${label}: only ${moved}/${c.units.length} units moved, none further than 2 m (max ${Math.max(...d).toFixed(2)} m)`);
  }
}

// 8) dragging the pack back and forth between the two walls must not shuffle it (regression: units swapped places left/right, were
//    thrown across the pack in one frame and the pack was re-laid out ~20 times per wall episode)
{
  const lv = load(0);
  for (const n of [40, 80, 200]) {
    const c = new Crowd(GameConfig.crowd, mulberry32(1), lv.unitSize, lv.roadHalfWidth);
    c.add(n, { burst: false }); settle(c, 0, 1);
    let rl = 0; const o = c._relayout.bind(c); c._relayout = () => { rl++; return o(); };
    let prev = null, flips = 0, maxRel = 0;
    for (let i = 0; i < 360; i++) {
      const gx = 2.85 * Math.sin((i / 60) * 3.0); c.update(1 / 60, gx);
      const us = c.units;
      if (prev) {
        const dx = us.map((u, k) => gx + u.ox - prev[k][0]), dz = us.map((u, k) => u.oz - prev[k][1]);
        const med = (a) => [...a].sort((p, q) => p - q)[a.length >> 1]; const mx = med(dx), mz = med(dz);
        for (let k = 0; k < us.length; k++) maxRel = Math.max(maxRel, Math.hypot(dx[k] - mx, dz[k] - mz));
        for (let a = 0; a < us.length; a++) for (let b = a + 1; b < us.length; b++) {
          if (Math.abs(us[a].oz - us[b].oz) > 0.1 || Math.abs(us[a].ox - us[b].ox) > 0.9) continue;
          if ((prev[a][0] < prev[b][0]) !== (gx + us[a].ox < gx + us[b].ox)) flips++;
        }
      }
      prev = us.map((u) => [gx + u.ox, u.oz]);
    }
    ok(rl <= 16 && flips === 0 && maxRel < 0.4, `wall sweep n=${n}: ${rl} re-layouts, ${flips} neighbour swaps, max move relative to the pack ${maxRel.toFixed(2)} m per frame`);
  }
}

// 9) level 3: 5000 units, every unit gets a real lattice slot (no spiral fallback), also when squeezed by a wall; cost of the layout
{
  const lv = load(2); ok(lv.maxCount === 5000, 'level 3 caps the crowd at 5000');
  const c = new Crowd(GameConfig.crowd, mulberry32(5), lv.unitSize, lv.roadHalfWidth);
  c.add(5000, { burst: false }); settle(c, 0, 0.3);
  ok(c.units.every((u) => u.slot >= 0), '5000 units: all on lattice slots');
  let t0 = performance.now(); settle(c, lv.roadHalfWidth - 0.25, 1.5); const upd = (performance.now() - t0) / 90;
  ok(c.units.every((u) => u.slot >= 0), `5000 units squeezed against the wall (rho ${c.rho.toFixed(2)}): all on lattice slots`);
  const r = ext(c, lv.roadHalfWidth - 0.25); ok(r.b <= lv.roadHalfWidth - 0.1 + 1e-6, `never past the wall (right edge ${r.b.toFixed(2)} m)`);
  console.log(`5000 units: pack ${r.w.toFixed(1)} m wide x ${r.l.toFixed(0)} m long, update+relayouts ${upd.toFixed(2)} ms/frame`);
  ok(upd < 4, 'layout cost stays well below a frame');
}
