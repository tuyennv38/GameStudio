#!/usr/bin/env node
// mesh_to_glb.mjs: convert Unity YAML Mesh .asset files (AssetRipper output) to GLB (positions, normals, COLOR_0, UV0, submeshes).
// Usage: node mesh_to_glb.mjs --in <Mesh.asset | dir> --out <dir> [--match <regex>]
// Unity is left-handed: x is negated and triangle winding flipped so the GLB is right-handed (three.js).
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const opt = (k, d) => { const i = args.indexOf('--' + k); return i >= 0 ? args[i + 1] : d; };
const inp = opt('in'), out = opt('out'), match = opt('match') ? new RegExp(opt('match'), 'i') : null;
if (!inp || !out) { console.error('usage: --in <file|dir> --out <dir> [--match regex]'); process.exit(2); }
fs.mkdirSync(out, { recursive: true });

const FMT = { 0: [4, 'f32'], 1: [2, 'f16'], 2: [1, 'u8n'], 3: [1, 's8n'], 4: [2, 'u16n'], 5: [2, 's16n'], 6: [1, 'u8'], 7: [1, 's8'], 8: [2, 'u16'], 9: [2, 's16'], 10: [4, 'u32'], 11: [4, 's32'] };
function f16(h) { const s = (h & 0x8000) ? -1 : 1, e = (h >> 10) & 31, m = h & 1023; if (e === 0) return s * m * 2 ** -24; if (e === 31) return m ? NaN : s * Infinity; return s * (1 + m / 1024) * 2 ** (e - 15); }
function readComp(buf, off, kind) {
  switch (kind) {
    case 'f32': return buf.readFloatLE(off);
    case 'f16': return f16(buf.readUInt16LE(off));
    case 'u8n': return buf[off] / 255;
    case 's8n': return Math.max(buf.readInt8(off) / 127, -1);
    case 'u16n': return buf.readUInt16LE(off) / 65535;
    case 's16n': return Math.max(buf.readInt16LE(off) / 32767, -1);
    case 'u8': return buf[off]; case 's8': return buf.readInt8(off);
    case 'u16': return buf.readUInt16LE(off); case 's16': return buf.readInt16LE(off);
    case 'u32': return buf.readUInt32LE(off); default: return buf.readInt32LE(off);
  }
}

function parse(file) {
  const lines = fs.readFileSync(file, 'utf8').split(/\r?\n/);
  const get = (k) => { const l = lines.find((x) => x.startsWith('  ' + k + ':')); return l ? l.slice(l.indexOf(':') + 1).trim() : ''; };
  const name = get('m_Name');
  const indexFormat = parseInt(get('m_IndexFormat') || '0', 10);
  const indexHex = get('m_IndexBuffer');
  const vcount = parseInt((lines.find((x) => x.startsWith('    m_VertexCount:')) || '0:0').split(':')[1], 10);
  const dataHex = (lines.find((x) => x.startsWith('    _typelessdata:')) || ':').split(':')[1].trim();
  // submeshes
  const subs = []; let cur = null;
  const sIdx = lines.findIndex((x) => x.startsWith('  m_SubMeshes:'));
  for (let i = sIdx + 1; i < lines.length && lines[i].startsWith('  '); i++) {
    const l = lines[i];
    if (!l.startsWith('  - ') && !l.startsWith('    ')) break;
    if (l.startsWith('  - serializedVersion')) { cur = {}; subs.push(cur); continue; }
    if (l.startsWith('  m_') && !l.startsWith('  m_SubMeshes')) break;
    const m = /^\s{4}(firstByte|indexCount|topology|baseVertex|firstVertex|vertexCount):\s*(-?\d+)/.exec(l);
    if (m && cur) cur[m[1]] = parseInt(m[2], 10);
  }
  // channels
  const ch = []; const cIdx = lines.findIndex((x) => x.startsWith('    m_Channels:'));
  for (let i = cIdx + 1; i < lines.length; i++) {
    if (lines[i].startsWith('    - stream:')) { ch.push({ stream: parseInt(lines[i].split(':')[1], 10) }); continue; }
    const m = /^\s{6}(offset|format|dimension):\s*(\d+)/.exec(lines[i]);
    if (m && ch.length) { let n = parseInt(m[2], 10); if (m[1] === "dimension") n &= 15; ch[ch.length - 1][m[1]] = n; continue; }
    if (!lines[i].startsWith('      ') && !lines[i].startsWith('    - ')) break;
  }
  return { name, indexFormat, indexHex, vcount, dataHex, subs, ch };
}

function convert(file) {
  const M = parse(file);
  if (!M.vcount || !M.dataHex) return null;
  const data = Buffer.from(M.dataHex, 'hex');
  const idxBuf = Buffer.from(M.indexHex, 'hex');
  // stream layout: per stream stride = max(offset + size), streams laid out sequentially, 16-byte aligned
  const stride = {}; for (const c of M.ch) { if (!c.dimension) continue; const sz = FMT[c.format][0] * c.dimension; stride[c.stream] = Math.max(stride[c.stream] || 0, c.offset + sz); }
  const base = {}; let acc = 0;
  for (const s of Object.keys(stride).map(Number).sort((a, b) => a - b)) { base[s] = acc; acc += stride[s] * M.vcount; acc = (acc + 15) & ~15; }
  const read = (ci, n) => {
    const c = M.ch[ci]; if (!c || !c.dimension) return null;
    const [sz, kind] = FMT[c.format]; const arr = new Float32Array(M.vcount * n);
    for (let v = 0; v < M.vcount; v++) for (let k = 0; k < n; k++) {
      arr[v * n + k] = k < c.dimension ? readComp(data, base[c.stream] + v * stride[c.stream] + c.offset + k * sz, kind) : 1;
    }
    return arr;
  };
  const pos = read(0, 3); if (!pos) return null;
  const nor = read(1, 3), col = read(3, 4), uv = read(4, 2);
  for (let v = 0; v < M.vcount; v++) { pos[v * 3] = -pos[v * 3]; if (nor) nor[v * 3] = -nor[v * 3]; }
  const isz = M.indexFormat === 1 ? 4 : 2;
  const tris = []; // per submesh Uint32Array
  for (const s of M.subs) {
    if (s.topology !== 0) continue;
    const n = s.indexCount, a = new Uint32Array(n);
    for (let i = 0; i < n; i++) a[i] = (isz === 4 ? idxBuf.readUInt32LE(s.firstByte + i * 4) : idxBuf.readUInt16LE(s.firstByte + i * 2)) + (s.baseVertex || 0);
    for (let i = 0; i + 2 < n; i += 3) { const t = a[i + 1]; a[i + 1] = a[i + 2]; a[i + 2] = t; }
    tris.push(a);
  }
  if (!tris.length) return null;
  // pack binary
  const chunks = []; const views = []; const accessors = []; let off = 0;
  const add = (typed, target, type, ctype, count, minmax) => {
    const b = Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength);
    const pad = (4 - (b.length % 4)) % 4;
    views.push({ buffer: 0, byteOffset: off, byteLength: b.length, target });
    const acc = { bufferView: views.length - 1, componentType: ctype, count, type };
    if (minmax) Object.assign(acc, minmax);
    accessors.push(acc); chunks.push(b); if (pad) chunks.push(Buffer.alloc(pad)); off += b.length + pad;
    return accessors.length - 1;
  };
  const mm = (a) => { const mn = [Infinity, Infinity, Infinity], mx = [-Infinity, -Infinity, -Infinity]; for (let i = 0; i < a.length; i += 3) for (let k = 0; k < 3; k++) { mn[k] = Math.min(mn[k], a[i + k]); mx[k] = Math.max(mx[k], a[i + k]); } return { min: mn, max: mx }; };
  const attrs = {};
  attrs.POSITION = add(pos, 34962, 'VEC3', 5126, M.vcount, mm(pos));
  if (nor) attrs.NORMAL = add(nor, 34962, 'VEC3', 5126, M.vcount);
  if (col) attrs.COLOR_0 = add(col, 34962, 'VEC4', 5126, M.vcount);
  if (uv) { for (let v = 0; v < M.vcount; v++) uv[v * 2 + 1] = 1 - uv[v * 2 + 1]; attrs.TEXCOORD_0 = add(uv, 34962, 'VEC2', 5126, M.vcount); }
  const prims = tris.map((a, i) => ({ attributes: attrs, indices: add(a, 34963, 'SCALAR', 5125, a.length), mode: 4, material: i }));
  const gltf = {
    asset: { version: '2.0', generator: 'mesh_to_glb.mjs' },
    scene: 0, scenes: [{ nodes: [0] }], nodes: [{ mesh: 0, name: M.name }],
    meshes: [{ name: M.name, primitives: prims }],
    materials: tris.map((_, i) => ({ name: 'sub' + i, pbrMetallicRoughness: { baseColorFactor: [1, 1, 1, 1], metallicFactor: 0, roughnessFactor: 1 } })),
    buffers: [{ byteLength: off }], bufferViews: views, accessors,
  };
  let json = Buffer.from(JSON.stringify(gltf)); json = Buffer.concat([json, Buffer.alloc((4 - (json.length % 4)) % 4, 0x20)]);
  const bin = Buffer.concat(chunks);
  const head = Buffer.alloc(12); head.write('glTF', 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(12 + 8 + json.length + 8 + bin.length, 8);
  const j = Buffer.alloc(8); j.writeUInt32LE(json.length, 0); j.write('JSON', 4);
  const b = Buffer.alloc(8); b.writeUInt32LE(bin.length, 0); b.write('BIN\0', 4);
  return { name: M.name, glb: Buffer.concat([head, j, json, b, bin]), verts: M.vcount, subs: tris.length, hasColor: !!col, hasUV: !!uv };
}

const files = fs.statSync(inp).isDirectory()
  ? fs.readdirSync(inp).filter((f) => f.endsWith('.asset')).map((f) => path.join(inp, f)) : [inp];
const rows = ['name\tverts\tsubmeshes\tcolor\tuv\tfile'];
for (const f of files) {
  if (match && !match.test(path.basename(f))) continue;
  try {
    const r = convert(f); if (!r) continue;
    const fn = r.name.replace(/[^\w.-]+/g, '_') + '.glb';
    fs.writeFileSync(path.join(out, fn), r.glb);
    rows.push([r.name, r.verts, r.subs, r.hasColor ? 1 : 0, r.hasUV ? 1 : 0, fn].join('\t'));
  } catch (e) { console.error('skip', path.basename(f), e.message); }
}
fs.writeFileSync(path.join(out, 'CATALOG.tsv'), rows.join('\n') + '\n');
console.log(rows.length - 1 + ' mesh(es) -> ' + out);
