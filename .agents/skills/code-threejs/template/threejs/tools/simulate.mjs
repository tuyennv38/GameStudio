// Headless simulation (no browser, no three.js) + parity trace.
// Usage: node tools/simulate.mjs --seed 1 --trace tools/trace_seed1.txt
// The trace is the contract between the three.js build and the Unity port: Unity's ParityTest replays the same seed and
// the autopilot and must reproduce this file line by line. Add one trace line per event you care about (see below).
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
const level = new LevelModel(JSON.parse(readFileSync(new URL('../public/assets/__GAME__/Data/level.json', import.meta.url))));
const bus = new EventBus();
const stub = { normX: 0.5, update() {}, consumeTouchStart: () => false };
const game = new GameController({ config: GameConfig, level, bus, input: stub, rng: seed !== null ? mulberry32(seed) : Math.random });
game.input = new AutopilotInput(game);

const trace = [];
const f2 = (v) => v.toFixed(2); // NOTE: JS prints "-0.00" for tiny negatives, the C# test must do the same
bus.on('state', (e) => trace.push(`state ${e.state}`));
bus.on('result:win', () => trace.push('result:win'));
bus.on('result:lose', () => trace.push('result:lose'));
// TODO: bus.on('<your event>', (e) => trace.push(`<name> ${...}`)) for every gameplay event

let tick = 0;
for (; tick < 60 * 120 && !['Win', 'Lose'].includes(game.state); tick++) {
  game.tick(1 / 60);
  if (tick % 30 === 0) trace.push(`t${tick} ${game.state} z=${f2(game.z)} x=${f2(game.x)}`); // one state line per 30 ticks
}
trace.push(`end ${game.state} z=${f2(game.z)} tick=${tick}`);
if (tracePath) writeFileSync(tracePath, trace.join('\n') + '\n');
console.log(trace.slice(-5).join('\n'));
