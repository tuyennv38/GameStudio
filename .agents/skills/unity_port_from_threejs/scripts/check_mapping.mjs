#!/usr/bin/env node
// Checks that the Unity project follows the STANDARD MAPPING of the three.js project (references/MAPPING.md):
//   classes   every JS class (core/gameplay/view/ui) has a C# class (same name, or the name given in UNITY_PORT_MAP.json)
//   methods   every method/getter of a gameplay/core class exists in the C# class (camelCase/_private -> PascalCase)
//   events    every bus.emit('a:b') of the JS gameplay has a GameEvents.EmitAB in C#
//   config    every numeric leaf of GameConfig.js exists in GameConfig.cs with the SAME VALUE
//   data      every Data/*.json of the three.js project exists in Unity with identical content
//
// Usage:
//   node check_mapping.mjs --threejs <project> --unity-scripts <Assets/<Name>/Scripts> [--unity-data <Assets/<Name>/Data>] [--map <UNITY_PORT_MAP.json>]
// The map defaults to <project>/UNITY_PORT_MAP.json (optional). Exit 0 only when nothing is missing or different.
//
// UNITY_PORT_MAP.json (all keys optional):
//   { "classes":  { "EventBus": "GameEvents", "Assets": "FoodRunAssets" },
//     "methods":  { "Crowd.slot": "Slot" },                 // JS "Class.method" -> C# member name
//     "ignoreMethods": ["Class.method", "Class.*"],        // JS-only helpers
//     "events":   { "a:b": "EmitAB" },
//     "config":   { "camera.fov": "CamFov" },               // JS "section.key" -> C# const name
//     "ignoreConfig": ["sprites.*", "colors.*"],            // sections/keys that are not ported as constants
//     "ignoreClasses": ["DevBar"] }
import { readFileSync, readdirSync, statSync, existsSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

const arg = (n) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : undefined; };
const tj = arg('threejs'), us = arg('unity-scripts'), ud = arg('unity-data');
if (!tj || !us) { console.error('usage: node check_mapping.mjs --threejs <project> --unity-scripts <dir> [--unity-data <dir>] [--map <json>]'); process.exit(2); }
const mapPath = arg('map') || join(tj, 'UNITY_PORT_MAP.json');
const MAP = existsSync(mapPath) ? JSON.parse(readFileSync(mapPath, 'utf8').replace(/^﻿/, '')) : {};
const M = { classes: {}, methods: {}, ignoreMethods: [], events: {}, config: {}, ignoreConfig: [], ignoreClasses: [], ...MAP };

const read = (p) => readFileSync(p, 'utf8').replace(/\r\n/g, '\n');
const walk = (dir, ext, acc = []) => { for (const n of readdirSync(dir)) { const f = join(dir, n); if (statSync(f).isDirectory()) walk(f, ext, acc); else if (n.endsWith(ext)) acc.push(f); } return acc; };
const pascal = (s) => s.replace(/^_+/, '').replace(/(^|[-:_.])(\w)/g, (_, __, c) => c.toUpperCase());
const upFirst = (s) => s.replace(/^_+/, '').replace(/^\w/, (c) => c.toUpperCase());
const globMatch = (pat, s) => new RegExp('^' + pat.replace(/[.+^${}()|[\]\\]/g, '\\$&').replace(/\*/g, '.*') + '$').test(s);

const csFiles = walk(resolve(us), '.cs').map((f) => ({ f, t: read(f) }));
const csAll = csFiles.map((x) => x.t).join('\n');
const problems = [], notes = [];
const stat = { classes: 0, methods: 0, events: 0, config: 0, data: 0 };

// ---------- classes + methods ----------
const jsRoot = join(resolve(tj), 'src');
const SKIP_DIRS = new Set(['dev']);
const jsFiles = [];
for (const d of readdirSync(jsRoot)) { const p = join(jsRoot, d); if (statSync(p).isDirectory() && !SKIP_DIRS.has(d)) for (const f of walk(p, '.js')) jsFiles.push({ dir: d, f, t: read(f) }); }
const KEYWORDS = new Set(['if', 'for', 'while', 'switch', 'catch', 'function', 'constructor', 'return']);
for (const { dir, t } of jsFiles) {
  const lines = t.split('\n');
  for (let i = 0; i < lines.length; i++) {
    const m = /^(?:export\s+)?class\s+(\w+)/.exec(lines[i]); if (!m) continue;
    const cls = m[1]; if (M.ignoreClasses.includes(cls)) continue;
    stat.classes++;
    const target = M.classes[cls] || cls;
    const decl = csFiles.find((x) => new RegExp('\\b(class|struct|interface)\\s+' + target + '\\b').test(x.t));
    if (!decl) { problems.push(`class: ${cls} (src/${dir}) -> C# class '${target}' not found`); continue; }
    if (dir !== 'gameplay' && dir !== 'core') continue;   // methods are checked for the pure layers only
    // class body by brace counting
    let depth = 0, started = false; const body = [];
    for (let j = i; j < lines.length; j++) {
      const l = lines[j];
      if (started && depth === 1) body.push(l);
      for (const ch of l) { if (ch === '{') { depth++; started = true; } else if (ch === '}') depth--; }
      if (started && depth === 0) break;
    }
    for (const l of body) {
      const mm = /^ {2}(?:static\s+)?(get\s+|set\s+)?(_?[A-Za-z]\w*)\s*\([^)]*\)\s*\{/.exec(l); if (!mm) continue;
      const name = mm[2]; if (KEYWORDS.has(name)) continue;
      const key = cls + '.' + name;
      if (M.ignoreMethods.some((p) => globMatch(p, key))) continue;
      stat.methods++;
      const want = M.methods[key] || upFirst(name);
      if (!new RegExp('\\b' + want + '\\b').test(decl.t)) problems.push(`method: ${key} -> C# '${want}' not found in ${decl.f.split(/[\\/]/).pop()}`);
    }
  }
}

// ---------- events ----------
const emitted = new Set();
for (const { dir, t } of jsFiles) if (dir === 'gameplay') for (const m of t.matchAll(/emit\(\s*'([\w:-]+)'/g)) emitted.add(m[1]);
for (const ev of [...emitted].sort()) {
  stat.events++;
  const want = M.events[ev] || 'Emit' + pascal(ev);
  if (!new RegExp('\\b' + want + '\\b').test(csAll)) problems.push(`event: '${ev}' -> C# '${want}' not found`);
}

// ---------- config values ----------
const cfgJs = join(resolve(tj), 'src/config/GameConfig.js');
const csCfgFile = csFiles.find((x) => /static class GameConfig\b/.test(x.t));
if (existsSync(cfgJs) && csCfgFile) {
  const cfg = (await import(pathToFileURL(cfgJs).href)).GameConfig;
  const consts = new Map();
  for (const m of csCfgFile.t.matchAll(/const\s+\w+\s+([^;]+);/g))   // also handles `const float A = 1f, B = 2f;`
    for (const part of m[1].split(',')) { const kv = /^\s*(\w+)\s*=\s*(.+?)\s*$/.exec(part); if (kv) consts.set(kv[1], kv[2]); }
  const num = (s) => { const v = parseFloat(String(s).replace(/[fdFD]$/, '')); return Number.isNaN(v) ? null : v; };
  const leaves = [];
  const walkObj = (o, path) => { for (const [k, v] of Object.entries(o)) {
    const p = path ? path + '.' + k : k;
    if (typeof v === 'number') leaves.push([p, k, path, v]); else if (v && typeof v === 'object' && !Array.isArray(v)) walkObj(v, p); } };
  walkObj(cfg, '');
  for (const [p, k, section, v] of leaves) {
    if (M.ignoreConfig.some((pat) => globMatch(pat, p))) continue;
    stat.config++;
    const cands = [M.config[p], pascal(k), pascal((section || '').split('.').join('_')) + pascal(k)].filter(Boolean);
    const name = cands.find((c) => consts.has(c));
    if (!name) { problems.push(`config: ${p} = ${v} -> no C# const (tried ${cands.join(', ')})`); continue; }
    const cv = num(consts.get(name));
    if (cv === null || Math.abs(cv - v) > 1e-9) problems.push(`config: ${p} = ${v} but C# ${name} = ${consts.get(name)}`);
  }
}

// ---------- data ----------
if (ud) {
  const dataRoots = []; const pub = join(resolve(tj), 'public', 'assets');
  if (existsSync(pub)) for (const g of readdirSync(pub)) { const d = join(pub, g, 'Data'); if (existsSync(d)) dataRoots.push(d); }
  for (const dr of dataRoots) for (const f of readdirSync(dr).filter((n) => n.endsWith('.json'))) {
    stat.data++;
    const u = join(resolve(ud), f);
    if (!existsSync(u)) problems.push(`data: ${f} missing in Unity Data`);
    else if (read(u).trim() !== read(join(dr, f)).trim()) problems.push(`data: ${f} differs between three.js and Unity`);
  }
}

console.log(`checked: ${stat.classes} classes, ${stat.methods} methods, ${stat.events} events, ${stat.config} config values, ${stat.data} data files`);
if (problems.length) { console.log(`MAPPING PROBLEMS (${problems.length}):\n  ` + problems.join('\n  ')); console.log('MAPPING FAILED'); process.exit(1); }
console.log('MAPPING OK');
