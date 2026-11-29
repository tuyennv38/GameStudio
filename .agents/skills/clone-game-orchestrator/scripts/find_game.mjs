#!/usr/bin/env node
// Finds the game folder from a loose name, so nobody has to remember exact folder names or paths.
//   node find_game.mjs "food run 2"          -> ranked candidates (exit 0: one clear match, 3: several, 4: none)
//   node find_game.mjs --list                -> every game folder found with its pipeline status
//   options: --base <dir> (repeatable; extra places to search)  --json
//
// A "game folder" is a directory that has pipeline_state.json (initialised), or a 00_input/ folder (prepared but not initialised),
// or is an "input folder" holding a video / .xapk / .apk directly or in a sub-folder (raw inputs: init_workspace.ps1 can adopt it).
// Searched (depth <= 2): the current directory, the repo root (nearest parent containing .agents), <repo>/workspace_output, and --base.
// Matching ignores case, accents, spaces, '_' '-' '+' and punctuation: "Food Run 2" == "food_run_2" == "foodrun2" == "Food+Run+2".
import { readdirSync, statSync, existsSync, readFileSync } from 'node:fs';
import { join, resolve, dirname, basename, relative } from 'node:path';

const argv = process.argv.slice(2);
const flag = (n) => argv.includes('--' + n);
const bases = []; for (let i = 0; i < argv.length; i++) if (argv[i] === '--base' && argv[i + 1]) bases.push(resolve(argv[i + 1]));
const query = argv.filter((a, i) => !a.startsWith('--') && argv[i - 1] !== '--base').join(' ').trim();
const list = flag('list') || !query;

const norm = (s) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/gi, 'd').toLowerCase().replace(/[^a-z0-9]+/g, '');
const VID = ['.mp4', '.mov', '.mkv', '.webm', '.avi'], APK = ['.xapk', '.apk'];
const SKIP = new Set(['node_modules', '.git', '.agents', '.claude', '.cursor', '.codex', 'Library', 'Temp', 'logs']);
const PIPE_DIRS = /^(00_input|01_design|02_assets|03_threejs|04_review|05_unity)$/;

// repo root = nearest parent with .agents
let repo = process.cwd(); while (!existsSync(join(repo, '.agents')) && dirname(repo) !== repo) repo = dirname(repo);
if (!existsSync(join(repo, '.agents'))) repo = process.cwd();
const roots = [...new Set([process.cwd(), repo, join(repo, 'workspace_output'), ...bases])].filter((d) => existsSync(d));

const subdirs = (d) => { try { return readdirSync(d).filter((n) => !SKIP.has(n)).map((n) => join(d, n)).filter((p) => { try { return statSync(p).isDirectory(); } catch { return false; } }); } catch { return []; } };
const hasInputs = (d, depth = 1) => {
  try {
    for (const n of readdirSync(d)) {
      const p = join(d, n); const st = statSync(p);
      if (st.isFile() && [...VID, ...APK].some((e) => n.toLowerCase().endsWith(e))) return true;
      if (st.isDirectory() && depth > 0 && !SKIP.has(n) && !PIPE_DIRS.test(n) && hasInputs(p, depth - 1)) return true;
    }
  } catch { /* unreadable folder */ }
  return false;
};

const found = new Map();
const consider = (dir) => {
  if (found.has(dir)) return;
  const state = join(dir, 'pipeline_state.json');
  let kind = null, info = {};
  if (existsSync(state)) {
    kind = 'game';
    try { const j = JSON.parse(readFileSync(state, 'utf8').replace(/^﻿/, '')); info = { step: j.current_step || j.current_gate || '?', updated: j.updated_at || '', name: j.game_name || j.project_name || '' }; } catch { info = { step: '?' }; }
  } else if (existsSync(join(dir, '00_input'))) kind = 'prepared';
  else if (hasInputs(dir)) kind = 'inputs';
  if (kind) found.set(dir, { dir, kind, ...info });
};
for (const r of roots) for (const d1 of subdirs(r)) { consider(d1); for (const d2 of subdirs(d1)) consider(d2); }
// drop pipeline sub-folders (00_input, 01_extracted, 04_development...) and children of an already found game/input folder
for (const dir of [...found.keys()]) {
  if (/^dd_/.test(basename(dir)) || found.has(dirname(dir))) found.delete(dir);
}

const score = (name, q) => {
  const a = norm(name), b = norm(q); if (!b) return 0;
  if (a === b) return 100;
  if (a.startsWith(b)) return 80;          // folder name starts with what was said
  if (b.startsWith(a)) return 55;          // what was said is longer than the folder name ("food run 2" vs "food_run"): only a hint
  if (a.includes(b) || b.includes(a)) return 65;
  // similarity (Levenshtein ratio) for typos
  const m = a.length, n = b.length; if (!m || !n) return 0;
  let prev = Array.from({ length: n + 1 }, (_, j) => j);
  for (let i = 1; i <= m; i++) { const cur = [i]; for (let j = 1; j <= n; j++) cur[j] = Math.min(prev[j] + 1, cur[j - 1] + 1, prev[j - 1] + (a[i - 1] === b[j - 1] ? 0 : 1)); prev = cur; }
  const ratio = 1 - prev[n] / Math.max(m, n);
  return ratio >= 0.7 ? Math.round(ratio * 60) : 0;
};

// the same game can exist twice (raw input folder + its pipeline folder): keep the initialised one and remember where the inputs are
const games = [...found.values()].filter((f) => f.kind === 'game');
for (const f of [...found.values()]) if (f.kind !== 'game') { const g = games.find((x) => norm(basename(x.dir)) === norm(basename(f.dir))); if (g) { g.alsoInputs = f.dir; found.delete(f.dir); } }
let rows = [...found.values()].map((f) => ({ ...f, score: list ? 0 : Math.max(score(basename(f.dir), query), f.name ? score(f.name, query) : 0), rel: relative(process.cwd(), f.dir) || '.' }));
if (!list) rows = rows.filter((r) => r.score > 0);
rows.sort((a, b) => b.score - a.score || (b.updated || '').localeCompare(a.updated || '') || a.dir.localeCompare(b.dir));

const label = (r) => `${r.kind === 'game' ? 'game   ' : r.kind === 'prepared' ? 'chuẩn bị' : 'đầu vào '} ${r.dir}${r.step ? `  [${r.step}${r.updated ? ', ' + r.updated : ''}]` : ''}${list ? '' : `  (khớp ${r.score})`}${r.alsoInputs ? `  (đầu vào gốc: ${r.alsoInputs})` : ''}`;
if (flag('json')) console.log(JSON.stringify(rows, null, 2));
else if (rows.length === 0) console.log(list ? 'Chưa thấy thư mục game nào.' : `Không thấy thư mục nào khớp "${query}". Tạo mới? (init_workspace.ps1 -Root "<đường dẫn>")`);
else { console.log(list ? 'Các thư mục game tìm thấy:' : `Ứng viên cho "${query}":`); for (const r of rows) console.log('  ' + label(r)); }

if (list) process.exit(rows.length ? 0 : 4);
const top = rows[0], second = rows[1];
if (!top) process.exit(4);
// one clear match: best score >= 80 and clearly ahead of the next; otherwise ask the user
process.exit(top.score >= 80 && (!second || top.score - second.score >= 20) ? 0 : 3);
