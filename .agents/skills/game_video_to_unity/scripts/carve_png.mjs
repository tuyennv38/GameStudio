#!/usr/bin/env node
// Carve every PNG image out of binary data packs (games that are NOT Unity: custom engine, packed asset blobs).
// Scans the bytes of each input file for PNG signatures, follows the chunk structure (length/type/data/CRC) up to IEND,
// validates IHDR, and writes each image as its own file. Nothing is modified in the input.
//
// Usage:
//   node carve_png.mjs --in <file|dir> --out <dir> [--min-dim 1] [--dedupe] [--ext .bin,.dat,.pak,.obb,.apk] [--all-files]
//
//   --in         a file, or a directory scanned recursively
//   --out        output directory (created); gets <seq>_off<offset>_<w>x<h>.png and CATALOG.tsv
//   --min-dim    skip images whose width AND height are below this (default 1 = keep everything, including 2x2 colour swatches)
//   --dedupe     do not write byte-identical duplicates again (they are listed in the catalog as dup_of=<seq>)
//   --ext        when --in is a directory: only scan files with these extensions (default: files with no extension + .bin .dat .pak .obb .data)
//   --all-files  scan every file in the directory
//
// CATALOG.tsv columns: seq, source (relative), offset, width, height, bytes, bitDepth, colorType, sha1, dup_of
import { readFileSync, writeFileSync, readdirSync, statSync, mkdirSync, existsSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { join, relative, extname, resolve } from 'node:path';

const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 && !process.argv[i + 1]?.startsWith('--') ? process.argv[i + 1] : d; };
const flag = (n) => process.argv.includes('--' + n);
const input = arg('in'), out = arg('out');
if (!input || !out) { console.error('usage: node carve_png.mjs --in <file|dir> --out <dir> [--min-dim N] [--dedupe] [--ext a,b] [--all-files]'); process.exit(2); }
const minDim = Number(arg('min-dim', '1')), dedupe = flag('dedupe'), allFiles = flag('all-files');
const exts = new Set((arg('ext', '.bin,.dat,.pak,.obb,.data') || '').split(',').map((s) => s.trim().toLowerCase()).concat(['']));

const SIG = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);

function listFiles(p) {
  const st = statSync(p);
  if (st.isFile()) return [p];
  const res = [];
  for (const name of readdirSync(p)) {
    const f = join(p, name), s = statSync(f);
    if (s.isDirectory()) res.push(...listFiles(f));
    else if (allFiles || exts.has(extname(name).toLowerCase())) res.push(f);
  }
  return res;
}

// returns the end offset (exclusive) of a well-formed PNG starting at `start`, or -1
function pngEnd(buf, start) {
  let p = start + 8, first = true;
  while (p + 12 <= buf.length) {
    const len = buf.readUInt32BE(p), type = buf.toString('latin1', p + 4, p + 8);
    if (len > buf.length - p - 12) return -1;
    if (first) { if (type !== 'IHDR' || len !== 13) return -1; first = false; }
    else if (!/^[A-Za-z]{4}$/.test(type)) return -1;
    p += 12 + len;
    if (type === 'IEND') return p;
  }
  return -1;
}

mkdirSync(out, { recursive: true });
const base = statSync(input).isDirectory() ? resolve(input) : resolve(input, '..');
const rows = [['seq', 'source', 'offset', 'width', 'height', 'bytes', 'bitDepth', 'colorType', 'sha1', 'dup_of'].join('\t')];
const seen = new Map();
let seq = 0, skipped = 0, dups = 0;
for (const file of listFiles(input)) {
  const buf = readFileSync(file);
  let from = 0;
  for (;;) {
    const at = buf.indexOf(SIG, from);
    if (at < 0) break;
    const end = pngEnd(buf, at);
    if (end < 0) { from = at + 1; continue; }
    from = end;
    const w = buf.readUInt32BE(at + 16), h = buf.readUInt32BE(at + 20), depth = buf[at + 24], ctype = buf[at + 25];
    if (w === 0 || h === 0 || w > 16384 || h > 16384 || (w < minDim && h < minDim)) { skipped++; continue; }
    const data = buf.subarray(at, end), sha = createHash('sha1').update(data).digest('hex');
    const rel = relative(base, file).replace(/\\/g, '/') || file;
    let dupOf = '';
    if (seen.has(sha)) { dupOf = seen.get(sha); dups++; if (dedupe) { rows.push([String(seq).padStart(4, '0'), rel, at, w, h, data.length, depth, ctype, sha, dupOf].join('\t')); seq++; continue; } }
    else seen.set(sha, String(seq).padStart(4, '0'));
    const name = `${String(seq).padStart(4, '0')}_off${at}_${w}x${h}.png`;
    writeFileSync(join(out, name), data);
    rows.push([String(seq).padStart(4, '0'), rel, at, w, h, data.length, depth, ctype, sha, dupOf].join('\t'));
    seq++;
  }
}
writeFileSync(join(out, 'CATALOG.tsv'), rows.join('\n') + '\n');
console.log(`carved ${seq - (dedupe ? dups : 0)} PNG file(s) (${seq} found, ${dups} duplicate(s)${dedupe ? ' not rewritten' : ''}, ${skipped} skipped by --min-dim) -> ${resolve(out)}`);
