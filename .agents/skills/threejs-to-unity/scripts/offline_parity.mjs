#!/usr/bin/env node
// Offline parity check of the PORTED C# gameplay against the three.js traces, WITHOUT the Unity Editor.
// It compiles only the pure gameplay files with the .NET SDK (`dotnet`) and replays the autopilot headless,
// so a port can be checked while Unity is closed, reloading, or its MCP bridge is down.
//
// Usage:
//   node offline_parity.mjs --scripts <Assets/<Game>/Scripts> --data <Assets/<Game>/Data> --tests <Assets/<Game>/Tests> \
//        --levels level_m01.json:trace_seed1.txt,level_m02.json:trace_m02_seed1.txt [--seed 1]
//
// Conventions it relies on (they are what the template follows):
//   - <scripts>/Core, Config, Gameplay: plain C# files. Any file that uses `UnityEngine` types is skipped (so Dispose.cs etc. drop out).
//   - <scripts>/Input/*.cs: a class `AutopilotInput` (no Unity types inside it) - it is extracted from whichever file holds it.
//   - <tests>/ParityTest.cs: `public static List<string> Replay(int seed, string levelJson)` and a nested `StubInput` class;
//     both are extracted verbatim, so the offline run uses EXACTLY the same replay code as the in-Editor test.
//   - the namespace is read from the first `namespace X` found under Gameplay.
// Prints `L<n> PARITY OK|MISMATCH ...` per level and exits non-zero on a mismatch.
import { readFileSync, writeFileSync, readdirSync, existsSync, mkdirSync, mkdtempSync, rmSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { spawnSync } from 'node:child_process';

const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : d; };
const scripts = resolve(arg('scripts')), data = resolve(arg('data')), tests = resolve(arg('tests'));
const levels = (arg('levels') || '').split(',').filter(Boolean).map((s) => s.split(':'));
const seed = Number(arg('seed', '1'));
if (!scripts || !data || !tests || levels.length === 0) { console.error('missing --scripts/--data/--tests/--levels (see header)'); process.exit(2); }

const read = (p) => readFileSync(p, 'utf8').replace(/\r\n/g, '\n');
const UNITY = /\busing\s+UnityEngine|\bUnityEngine\.[A-Za-z]/; // a file that really uses Unity types cannot be compiled offline (a comment mentioning it is fine)
const csFiles = (dir) => (existsSync(dir) ? readdirSync(dir).filter((f) => f.endsWith('.cs')).map((f) => join(dir, f)) : []);

const compile = [];
for (const sub of ['Core', 'Config', 'Gameplay']) for (const f of csFiles(join(scripts, sub))) if (!UNITY.test(read(f))) compile.push(f);
const ns = (compile.map((f) => /namespace\s+([\w.]+)/.exec(read(f))).find(Boolean) || [])[1];
if (!ns) { console.error('no namespace found under Gameplay/Core'); process.exit(2); }

// AutopilotInput: cut the class out of the Input folder
let auto = null;
for (const f of csFiles(join(scripts, 'Input'))) {
  const s = read(f), i = s.indexOf('public sealed class AutopilotInput'); if (i < 0) continue;
  auto = s.slice(i).replace(/\n\}\s*$/, '');
}
if (!auto) { console.error('AutopilotInput not found under Input/'); process.exit(2); }

// Replay + StubInput: cut them out of ParityTest.cs
const pt = read(join(tests, 'ParityTest.cs'));
const j = pt.indexOf('public static List<string> Replay'), k = pt.indexOf('public static string Run');
const st = pt.indexOf('private sealed class StubInput');
if (j < 0 || k < 0 || st < 0) { console.error('Replay / Run / StubInput markers not found in ParityTest.cs'); process.exit(2); }
const replay = pt.slice(j, k), stub = pt.slice(st).replace(/\n\s*\}\s*\n\}\s*$/, '\n');

const work = mkdtempSync(join(tmpdir(), 'offline_parity_'));
try {
  writeFileSync(join(work, 'Autopilot.cs'), `using System;\nusing System.Linq;\nnamespace ${ns}\n{\n    ${auto}\n}\n`);
  const pairs = levels.map(([lv, tr]) => `new[]{@"${join(data, lv)}", @"${join(tests, tr)}"}`).join(',');
  writeFileSync(join(work, 'Program.cs'), `using System;using System.Collections.Generic;using System.IO;using System.Text;
namespace ${ns} { public static class OfflineParity {
${replay}
${stub}
public static int Main(string[] a){ int bad=0, n=0; foreach (var p in new[]{${pairs}}){ n++;
 var exp=new List<string>(File.ReadAllLines(p[1])); while(exp.Count>0&&exp[exp.Count-1].Length==0)exp.RemoveAt(exp.Count-1);
 var act=Replay(${seed}, File.ReadAllText(p[0])); int diffs=0,m=Math.Max(exp.Count,act.Count);
 for(int i=0;i<m;i++){ string e=i<exp.Count?exp[i]:"<none>", c=i<act.Count?act[i]:"<none>"; if(e!=c){ diffs++; if(diffs<=5) Console.WriteLine("L"+n+" line "+(i+1)+" js: "+e+" | cs: "+c); } }
 Console.WriteLine("L"+n+" "+(diffs==0?"PARITY OK":"MISMATCH")+" js="+exp.Count+" cs="+act.Count+" diffs="+diffs+"  ("+Path.GetFileName(p[0])+")"); if(diffs!=0) bad++; }
 return bad==0?0:1; }
}}
`);
  const items = [...compile, join(work, 'Autopilot.cs'), join(work, 'Program.cs')].map((f) => `<Compile Include="${f}"/>`).join('');
  writeFileSync(join(work, 'parity.csproj'), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><Nullable>disable</Nullable><EnableDefaultCompileItems>false</EnableDefaultCompileItems><LangVersion>latest</LangVersion><RollForward>Major</RollForward></PropertyGroup><ItemGroup>${items}</ItemGroup></Project>`);
  const r = spawnSync('dotnet', ['run', '-c', 'Release', '--project', join(work, 'parity.csproj')], { encoding: 'utf8', cwd: work });
  process.stdout.write((r.stdout || '') + (r.stderr && r.status ? r.stderr.split('\n').filter((l) => /error|warn.*CS/.test(l)).slice(0, 15).join('\n') + '\n' : ''));
  process.exitCode = r.status === null ? 2 : r.status;
} finally { try { rmSync(work, { recursive: true, force: true }); } catch { /* temp dir cleanup is best-effort */ } }
