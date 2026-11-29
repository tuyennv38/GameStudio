// Headless simulation (no browser, no three.js) + parity trace.
// Usage: node tools/simulate.mjs --seed 1 --trace tools/trace_seed1.txt [--saws 1|2|3]
// The trace is the contract between the three.js build and the Unity port: Unity's ParityTest replays the same seed and
// the autopilot and must reproduce this file line by line.
// Scenario (one level, M01): the autopilot mows lanes until the tower is full (360), drives to the SELL pad and sells once.
import { readFileSync, writeFileSync } from 'node:fs';
import { GameConfig } from '../src/config/GameConfig.js';
import { EventBus } from '../src/core/EventBus.js';
import { AutopilotInput } from '../src/core/Input.js';
import { mulberry32 } from '../src/core/Rng.js';
import { LevelModel } from '../src/gameplay/LevelModel.js';
import { GameController } from '../src/gameplay/GameController.js';

const arg = (k) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const seed = arg('--seed') !== null ? Number(arg('--seed')) : null;
const tracePath = arg('--trace');
const saws = arg('--saws') !== null ? Number(arg('--saws')) : GameConfig.saws.startCount;
const level = new LevelModel(JSON.parse(readFileSync(new URL('../public/assets/StoneGrass/Data/level.json', import.meta.url))));
const bus = new EventBus();
const stub = { dirX: 0, dirZ: 0, update() {}, consumeTouchStart: () => false };
const game = new GameController({ config: GameConfig, level, bus, input: stub, rng: seed !== null ? mulberry32(seed) : null });
game.setSawCount(saws);
game.input = new AutopilotInput(game);

const trace = [];
const f2 = (v) => v.toFixed(2); // NOTE: JS prints "-0.00" for tiny negatives, the C# test must do the same
let tick = 0;
const T = () => `t${tick}`;
bus.on('state', (e) => trace.push(`${T()} state ${e.state}`));
bus.on('gauge:full', (e) => trace.push(`${T()} gauge:full ${e.count}`));
bus.on('sell:start', (e) => trace.push(`${T()} sell:start ${e.count}`));
bus.on('sell:paid', (e) => trace.push(`${T()} sell:paid +${e.gain} coins=${e.coins}`));
bus.on('sell:done', (e) => trace.push(`${T()} sell:done sold=${e.sold} coins=${e.coins}`));
bus.on('sell:cancel', () => trace.push(`${T()} sell:cancel`));

let firstLaunch = false, lastGauge = 0;
bus.on('block:launched', (e) => { if (!firstLaunch) { firstLaunch = true; trace.push(`${T()} block:launched first slot=${e.slot}`); } });
bus.on('gauge:changed', (e) => { if (e.count % 60 === 0 && e.count !== lastGauge) trace.push(`${T()} gauge ${e.count}`); lastGauge = e.count; });

const MAX = 60 * 240;
for (; tick < MAX && game.sales < 1; tick++) {
  game.tick(1 / 60);
  if (tick % 30 === 0) trace.push(`${T()} ${game.state} x=${f2(game.x)} z=${f2(game.z)} h=${f2(game.heading)} gauge=${game.gauge} coins=${game.coins} cut=${game.level.field.cutCount}`);
}
trace.push(`end ${game.state} tick=${tick} sales=${game.sales} coins=${game.coins} collected=${game.collected} cut=${game.level.field.cutCount} x=${f2(game.x)} z=${f2(game.z)}`);
if (tracePath) writeFileSync(tracePath, trace.join('\n') + '\n');
console.log(trace.slice(-6).join('\n'));
if (game.sales < 1) { console.error('FAIL: autopilot did not complete a sale'); process.exit(1); }
