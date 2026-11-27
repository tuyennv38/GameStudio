// Headless simulation of M01 (no browser, no three.js). Proves gameplay/ has no rendering dependency.
// Usage: node tools/simulate.mjs [--level 1|2] [--seed N] [--trace file] [--nododge]
import { readFileSync } from 'node:fs';
import { GameConfig } from '../src/config/GameConfig.js';
import { EventBus } from '../src/core/EventBus.js';
import { AutopilotInput } from '../src/core/Input.js';
import { LevelModel } from '../src/gameplay/LevelModel.js';
import { GameController } from '../src/gameplay/GameController.js';
import { mulberry32 } from '../src/core/Rng.js';
import { LEVEL_FILES } from '../src/config/Levels.js';
import { writeFileSync } from 'node:fs';

const cfg = process.argv.includes('--fixed') ? { ...GameConfig, difficulty: { ...GameConfig.difficulty, randomize: false } } : GameConfig; // --fixed: the numbers of the level files (parity traces)
const dodge = !process.argv.includes('--nododge');
const lvArg = process.argv.indexOf('--level');
const lvIdx = lvArg > 0 ? Number(process.argv[lvArg + 1]) - 1 : 0; // 1-based on the command line
const level = new LevelModel(JSON.parse(readFileSync(new URL('../public/assets/FoodRun/Data/' + LEVEL_FILES[lvIdx], import.meta.url))));
const bus = new EventBus();
const input = { normX: 0.5, update() {}, consumeTouchStart: () => false };
const seedArg = process.argv.indexOf('--seed');
const seed = seedArg > 0 ? Number(process.argv[seedArg + 1]) : null;
const traceArg = process.argv.indexOf('--trace');
const tracePath = traceArg > 0 ? process.argv[traceArg + 1] : null;
const game = new GameController({ config: cfg, level, bus, input, rng: seed !== null ? mulberry32(seed) : Math.random });
const ap = new AutopilotInput(game, { dodge });
game.input = ap;

const log = [];
bus.on('gate:applied', (e) => log.push(`t=${game.time.toFixed(2)} z=${game.z.toFixed(0)} gate ${e.side} ${e.op}${e.value}: ${e.before}->${e.after}`));
bus.on('boss:state', (e) => log.push(`t=${game.time.toFixed(2)} z=${game.z.toFixed(0)} boss ${e.state} (crowd ${game.crowd.count})`));
bus.on('win:finish', () => log.push(`finish crossed with ${game.crowd.count}`));
bus.on('result:win', () => log.push('RESULT: WIN'));
bus.on('result:lose', () => log.push('RESULT: LOSE'));
let last = -1;
bus.on('count', ({ count }) => { if (game.state !== 'Idle' && Math.floor(game.z / 20) !== last) { last = Math.floor(game.z / 20); log.push(`  z=${game.z.toFixed(0)} count=${count}`); } });

// parity trace (same format as the Unity ParityTest): one line per event + one state line every 30 ticks
const trace = [];
const f2 = (v) => v.toFixed(2);
bus.on('gate:applied', (e) => trace.push(`gate ${e.gate.index} ${e.side} ${e.op}${e.value} ${e.before}->${e.after}`));
bus.on('boss:state', (e) => trace.push(`boss ${e.state}`));
bus.on('boss:count', (e) => trace.push(`bosscount ${e.count}`));
bus.on('barrier:break', (e) => trace.push(`barrier ${e.index} break`));
bus.on('barrier:blocked', (e) => trace.push(`barrier ${e.index} blocked`));
bus.on('pad:bounce', () => trace.push('pad bounce'));
bus.on('crowd:wiped', () => trace.push('wiped'));
bus.on('state', (e) => trace.push(`state ${e.state}`));
bus.on('win:finish', () => trace.push('win:finish'));
bus.on('win:fries', () => trace.push('win:fries'));
bus.on('win:coin', (e) => trace.push(`win:coin ${e.coins}`));
bus.on('result:win', (e) => trace.push(`result:win ${e.coins} ${e.gauge}`));
bus.on('result:lose', () => trace.push('result:lose'));
let tick = 0, maxCount = 0;
for (; tick < 60 * 60 && !['Win', 'Lose'].includes(game.state); tick++) {
  game.tick(1 / 60);
  maxCount = Math.max(maxCount, game.crowd.count);
  if (tick % 30 === 0) trace.push(`t${tick} ${game.state} z=${f2(game.z)} x=${f2(game.x)} n=${game.crowd.count}`);
}
trace.push(`end ${game.state} z=${f2(game.z)} n=${game.crowd.count} coins=${game.coins} tick=${tick}`);
if (tracePath) writeFileSync(tracePath, trace.join('\n') + '\n');
console.log(log.join('\n'));
console.log('final state:', game.state, 'count:', game.crowd.count, 'max count:', maxCount, 'level:', level.id, 'dodge:', dodge);
