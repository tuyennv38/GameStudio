#!/usr/bin/env node
// Proves the Unity project uses THE SAME art as the three.js prototype: every PNG of the three.js Art folder must exist in the
// Unity Art folder with identical bytes (sha1), and every sprite path that GameConfig.js references must exist on both sides.
//
// Usage:
//   node check_asset_parity.mjs --threejs-art <.../public/assets/<Game>/Art> --unity-art <.../Assets/<Game>/Art> [--config <.../GameConfig.js>]
//
// Exit code 0 only when nothing is missing or different. Extra files on the Unity side are only reported (e.g. Unity-only material).
import { readFileSync, readdirSync, statSync, existsSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { join, resolve } from 'node:path';

const arg = (n) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : undefined; };
const tj = arg('threejs-art'), un = arg('unity-art'), cfg = arg('config');
if (!tj || !un) { console.error('usage: node check_asset_parity.mjs --threejs-art <dir> --unity-art <dir> [--config <GameConfig.js>]'); process.exit(2); }

function pngs(root, dir = root, acc = new Map()) {
  for (const n of readdirSync(dir)) {
    const f = join(dir, n);
    if (statSync(f).isDirectory()) pngs(root, f, acc);
    else if (n.toLowerCase().endsWith('.png')) acc.set(f.slice(root.length + 1).replace(/\\/g, '/'), createHash('sha1').update(readFileSync(f)).digest('hex'));
  }
  return acc;
}
const A = pngs(resolve(tj)), B = pngs(resolve(un));
const missing = [], different = [], same = [];
for (const [k, h] of A) { if (!B.has(k)) missing.push(k); else if (B.get(k) !== h) different.push(k); else same.push(k); }
const extra = [...B.keys()].filter((k) => !A.has(k));

let unused = [], undefinedRefs = [];
if (cfg && existsSync(cfg)) {
  const refs = [...new Set([...readFileSync(cfg, 'utf8').matchAll(/['"`]([\w./-]+\.png)['"`]/g)].map((m) => m[1]))];
  undefinedRefs = refs.filter((r) => !A.has(r) || !B.has(r));
  unused = [...A.keys()].filter((k) => !refs.includes(k) && !k.startsWith('Font/'));
}

console.log(`three.js art: ${A.size} PNG | Unity art: ${B.size} PNG`);
console.log(`identical: ${same.length} | missing in Unity: ${missing.length} | different bytes: ${different.length} | Unity-only: ${extra.length}`);
if (missing.length) console.log('MISSING IN UNITY:\n  ' + missing.slice(0, 20).join('\n  ') + (missing.length > 20 ? `\n  ... +${missing.length - 20}` : ''));
if (different.length) console.log('DIFFERENT:\n  ' + different.slice(0, 20).join('\n  '));
if (extra.length) console.log('Unity-only (info):\n  ' + extra.slice(0, 10).join('\n  ') + (extra.length > 10 ? `\n  ... +${extra.length - 10}` : ''));
if (cfg) {
  console.log(`sprites referenced by GameConfig.js: ${undefinedRefs.length === 0 ? 'all present on both sides' : 'PROBLEM: ' + undefinedRefs.join(', ')}`);
  if (unused.length) console.log(`(info) ${unused.length} PNG in the art folder are not referenced by GameConfig.js (fine if they are glyphs or reserved)`);
}
const ok = missing.length === 0 && different.length === 0 && undefinedRefs.length === 0;
console.log(ok ? 'ASSET PARITY OK' : 'ASSET PARITY FAILED');
process.exit(ok ? 0 : 1);
