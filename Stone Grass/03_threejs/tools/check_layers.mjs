// Portability lint: the layers that become plain C# in Unity must stay free of engine / browser APIs.
//   src/gameplay, src/config, src/core/{EventBus,Rng,Coords}: no three.js, no DOM, no wall-clock, no Math.random().
//   src/view, src/ui: may use three.js / DOM, but must not import each other's internals the wrong way (view -> gameplay is read-only).
// Usage: node tools/check_layers.mjs     (exit code 1 on any violation)
import { readdirSync, readFileSync, statSync, existsSync } from 'node:fs';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('..', import.meta.url)); // decodes %20 etc. (paths with spaces)
const PURE_DIRS = ['src/gameplay', 'src/config'];
const PURE_FILES = ['src/core/EventBus.js', 'src/core/Rng.js', 'src/core/Coords.js'];
const FORBIDDEN = [
  [/from\s+['"]three['"]|require\(['"]three['"]\)/, 'imports three.js'],
  [/\bdocument\./, 'uses document'], [/\bwindow\./, 'uses window'], [/\blocalStorage\b/, 'uses localStorage'],
  [/\bMath\.random\s*\(/, 'calls Math.random() (use the seeded rng passed in)'],
  [/\bDate\.now\s*\(|\bperformance\.now\s*\(/, 'reads the wall clock (pass dt in)'],
  [/\bsetTimeout\s*\(|\bsetInterval\s*\(|\brequestAnimationFrame\s*\(/, 'uses real-time timers (drive everything from tick(dt))'],
];

function walk(dir) {
  const out = [];
  for (const f of readdirSync(dir)) {
    const p = join(dir, f);
    if (statSync(p).isDirectory()) out.push(...walk(p)); else if (/\.(m?js)$/.test(f)) out.push(p);
  }
  return out;
}

const files = [];
for (const d of PURE_DIRS) if (existsSync(join(root, d))) files.push(...walk(join(root, d)));
for (const f of PURE_FILES) if (existsSync(join(root, f))) files.push(join(root, f));

let bad = 0;
for (const file of files) {
  const lines = readFileSync(file, 'utf8').split(/\r?\n/);
  lines.forEach((line, i) => {
    const code = line.replace(/\/\/.*$/, '');
    for (const [re, why] of FORBIDDEN) if (re.test(code)) { console.log(`${relative(root, file)}:${i + 1}: ${why}`); bad++; }
  });
}
console.log(bad === 0 ? `layers OK (${files.length} files checked)` : `${bad} violation(s)`);
process.exit(bad === 0 ? 0 : 1);
