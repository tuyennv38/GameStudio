#!/usr/bin/env node
// Step 2 gate: are the gathered gameplay assets consistent with the design spec?
//   - every element of gameplay_spec section 1 (code E01, E02, ...) is covered by at least one asset row in MANIFEST.tsv,
//     or is explicitly declared "built by code" (dest = (code)), otherwise it is reported as UNCOVERED (-> GAP);
//   - every MANIFEST row points to a real file whose pixel size equals the `size` column; no duplicate dest;
//   - every PNG in the gameplay folder is listed in the MANIFEST (no orphan files); every element code used in the
//     MANIFEST exists in the spec.
//
// Usage:
//   node check_asset_coverage.mjs --spec <gameplay_spec.md> --manifest <MANIFEST.tsv> --assets <02_assets/gameplay> [--strict]
//
// MANIFEST.tsv (tab separated, header required): id, dest, size, source_file, element, usage, evidence
//   dest      path inside the gameplay folder (e.g. UI/ui_settings_gear.png) or (code) for an element drawn by code on purpose
//   size      WxH of the PNG
//   element   element codes this asset serves, e.g. E01 or E10/E12 (older manifests: codes inside `usage` are used)
//   evidence  where it was seen: video timestamp / screen file, e.g. t=5.8 01_layout_grid
// Exit code: 1 on file-level errors (missing file, wrong size, duplicate dest, unknown element, orphan file);
//            with --strict also when an element is UNCOVERED. Uncovered elements are otherwise warnings.
import { readFileSync, readdirSync, statSync, existsSync, openSync, readSync, closeSync } from 'node:fs';
import { join, resolve } from 'node:path';

const arg = (n) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : undefined; };
const specPath = arg('spec'), manPath = arg('manifest'), assets = arg('assets'), strict = process.argv.includes('--strict');
if (!specPath || !manPath || !assets) { console.error('usage: node check_asset_coverage.mjs --spec <gameplay_spec.md> --manifest <MANIFEST.tsv> --assets <dir> [--strict]'); process.exit(2); }
const read = (p) => readFileSync(p, 'utf8').replace(/^﻿/, '').replace(/\r\n/g, '\n');

// ---- spec section 1: element table ----
const specLines = read(specPath).split('\n');
let inSec = false; const elements = new Map(), unnamed = [];
for (const l of specLines) {
  if (/^##\s+1[.\s]/.test(l)) { inSec = true; continue; }
  if (inSec && /^##\s/.test(l)) break;
  if (!inSec || !l.startsWith('|') || /^\|\s*-/.test(l)) continue;
  const cells = l.split('|').slice(1, -1).map((c) => c.trim());
  if (cells.length < 2 || /^(Mã|Phần tử)$/i.test(cells[0])) continue;
  if (/^E\d+$/.test(cells[0])) elements.set(cells[0], cells[1]); else unnamed.push(cells[0]);
}

// ---- manifest ----
const mlines = read(manPath).split('\n').filter((l) => l.trim());
const head = mlines[0].split('\t').map((h) => h.trim().toLowerCase());
const col = (n) => head.indexOf(n);
if (col('dest') < 0) { console.error('MANIFEST.tsv needs a header with a `dest` column'); process.exit(2); }
const rows = mlines.slice(1).map((l) => { const c = l.split('\t'); const g = (n) => (col(n) >= 0 ? (c[col(n)] || '').trim() : ''); return { id: g('id'), dest: g('dest'), size: g('size'), element: g('element'), usage: g('usage'), evidence: g('evidence') }; });

const errors = [], warns = [];
const pngSize = (f) => { const b = Buffer.alloc(32); const fd = openSync(f, 'r'); try { readSync(fd, b, 0, 32, 0); } finally { closeSync(fd); } return b.readUInt32BE(16) + 'x' + b.readUInt32BE(20); };   // IHDR width/height: after 8-byte signature + 4-byte length + 4-byte type
const seen = new Set(), covered = new Map(); let codeBuilt = 0;
for (const r of rows) {
  const codes = [...new Set((r.element + ' ' + r.usage).match(/\bE\d+\b/g) || [])];
  for (const c of codes) { if (!covered.has(c)) covered.set(c, []); covered.get(c).push(r.dest); }
  if (r.dest === '(code)') { codeBuilt++; continue; }
  if (seen.has(r.dest)) errors.push(`duplicate dest: ${r.dest}`); seen.add(r.dest);
  const f = join(resolve(assets), r.dest);
  if (!existsSync(f)) { errors.push(`missing file: ${r.dest}`); continue; }
  if (r.size && /\.png$/i.test(f) && pngSize(f) !== r.size.replace(/\s/g, '')) errors.push(`size mismatch: ${r.dest} is ${pngSize(f)}, manifest says ${r.size}`);
  if (elements.size && codes.length === 0) warns.push(`no element code for ${r.dest}`);
}
const listPngs = (d, acc = [], base = d) => { for (const n of readdirSync(d)) { const f = join(d, n); if (statSync(f).isDirectory()) listPngs(f, acc, base); else if (/\.(png|glb)$/i.test(n)) acc.push(f.slice(base.length + 1).replace(/\\/g, '/')); } return acc; };
const orphans = listPngs(resolve(assets)).filter((p) => !seen.has(p));
for (const o of orphans) errors.push(`orphan file (not in MANIFEST): ${o}`);

// ---- coverage ----
let uncovered = [];
if (elements.size) {
  for (const [c, name] of elements) if (!covered.has(c)) uncovered.push(`${c} ${name}`);
  for (const c of covered.keys()) if (!elements.has(c)) errors.push(`MANIFEST uses element ${c} that is not in the spec`);
}

console.log(`spec elements: ${elements.size}${elements.size === 0 ? ' (no E-codes found in section 1: add a `Mã` column E01.. to the spec to enable coverage checks' + (unnamed.length ? `; ${unnamed.length} rows listed by name` : '') + ')' : ''} | manifest rows: ${rows.length} (${codeBuilt} built by code) | PNG in folder: ${seen.size + orphans.length}`);
if (elements.size) console.log(`covered: ${elements.size - uncovered.length}/${elements.size}`);
if (uncovered.length) console.log(`UNCOVERED (${uncovered.length}) - find an asset, or declare '(code)' in the MANIFEST, or record GAP in the spec/README:\n  ` + uncovered.join('\n  '));
if (warns.length) console.log(`warnings (${warns.length}):\n  ` + warns.slice(0, 15).join('\n  ') + (warns.length > 15 ? `\n  ... +${warns.length - 15}` : ''));
if (errors.length) console.log(`ERRORS (${errors.length}):\n  ` + errors.slice(0, 30).join('\n  ') + (errors.length > 30 ? `\n  ... +${errors.length - 30}` : ''));
const bad = errors.length > 0 || (strict && uncovered.length > 0);
console.log(bad ? 'ASSET COVERAGE FAILED' : uncovered.length ? 'ASSET COVERAGE OK (with uncovered elements)' : 'ASSET COVERAGE OK');
process.exit(bad ? 1 : 0);
