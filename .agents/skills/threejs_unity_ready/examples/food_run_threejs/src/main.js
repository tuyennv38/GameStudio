// Bootstrap. Unity: a "Bootstrap" scene script that wires GameController, views and UI.
import { GameConfig } from './config/GameConfig.js';
import { EventBus } from './core/EventBus.js';
import { PointerInput, AutopilotInput } from './core/Input.js';
import { LevelModel } from './gameplay/LevelModel.js';
import { GameController } from './gameplay/GameController.js';
import { Assets } from './view/Assets.js';
import { BitmapFont } from './view/BitmapFont.js';
import { Labels } from './view/Labels.js';
import { Stage } from './view/Stage.js';
import { WorldView } from './view/WorldView.js';
import { CrowdView } from './view/CrowdView.js';
import { BossView } from './view/BossView.js';
import { FxSystem } from './view/FxSystem.js';
import { Hud } from './ui/Hud.js';
import { mountDevBar } from './dev/DevBar.js';

async function main() {
  const params = new URL(location.href).searchParams;
  const autoplay = params.get('autoplay') === '1';
  const stressN = Number(params.get('stress')) || 0; // ?stress=3000: start with that many units (performance check, unit size rules unchanged)
  const stageEl = document.getElementById('stage');

  const assets = new Assets();
  await assets.loadAll();
  const font = new BitmapFont(assets);
  const labels = new Labels(assets, font);

  const bus = new EventBus();
  const levels = assets.levelsData.map((d) => new LevelModel(d)); // played in order; NEXT LEVEL cycles
  const level = levels[0];
  const pointer = new PointerInput(stageEl, { levels: GameConfig.input.sensitivityLevels, defaultIndex: GameConfig.input.defaultIndex, storageKey: GameConfig.input.storageKey });
  const game = new GameController({ config: GameConfig, level, levels, bus, input: pointer });
  if (autoplay) game.input = new AutopilotInput(game);

  mountDevBar(document.getElementById('devbar'), null, { autoplay });
  const stage = new Stage(stageEl, document.getElementById('gl'));
  const fx = new FxSystem({ stage, assets, bus });
  const world = new WorldView({ stage, assets, labels, level, bus });
  const crowd = new CrowdView({ stage, assets, labels, game, bus, fx });
  const boss = new BossView({ stage, assets, labels, game, bus, fx });
  const hud = new Hud({ root: document.getElementById('ui'), assets, font, labels, game, bus });
  void hud;

  // gate: foam cloud over the middle of the pack (the part of a very long pack that is in view)
  bus.on('gate:applied', (e) => {
    if (!GameConfig.juice.foam.on) { fx.dust(game.x, game.crowd.unitSize() * 0.5, game.z, Math.min(5, game.crowd.formationRadius(e.before)), Math.min(5, game.crowd.formationRadius(e.after))); return; }
    const us = game.crowd.units; let sx = 0, sz = 0, mnz = 1e9, mxz = -1e9;
    for (const u of us) { sx += u.tx; sz += u.tz; if (u.tz < mnz) mnz = u.tz; if (u.tz > mxz) mxz = u.tz; }
    const n = Math.max(1, us.length); const cx = game.x + game.crowd.cx + sx / n; let cz = game.z + sz / n;
    let r1 = 0; for (const u of us) r1 = Math.max(r1, Math.hypot(u.tx - sx / n, u.tz - sz / n));
    let r0 = Math.sqrt(Math.max(1, e.before) / Math.max(1, e.after)) * r1;
    if (mxz - mnz > 9) { cz = game.z - 2.5; r1 = Math.min(r1, 3.2); r0 = Math.min(r0, 2.6); }   // huge pack: the cloud sits on the part in view
    fx.foam(cx, game.crowd.unitSize() * 0.55, cz, r0 + game.crowd.unitSize() * 0.5, r1 + game.crowd.unitSize() * 0.5);
  });
  bus.on('win:finish', () => stage.startDolly(GameConfig.win.dollyDuration)); // FX-11
  bus.on('reset', () => { stage.resetDolly(); stage.camScale = game.level.cameraScale; stage.update(0, 0, true); });

  if (stressN > 0) {
    const li = Number(params.get('level')) ? Number(params.get('level')) - 1 : game.levels.length - 1; // default: the big-crowd level (its unit-size rule stays untouched)
    if (li > 0) game.loadLevel(li);
    game.level.maxCount = Math.max(game.level.maxCount, stressN);
    game.fixedSizeT = 1; game.crowd.setSizeProgress(1); // stress tests use the final size from the start
    game.crowd.add(stressN - game.crowd.count, { burst: false });
    game.bus.emit('count', { count: game.crowd.count });
  }
  stage.camScale = game.level.cameraScale; stage.update(0, game.z, true);
  document.getElementById('loading').remove();
  const perf = (window.__perf = { fps: 0, frames: 0, t0: performance.now(), worst: 0, units: 0 });
  const fpsEl = document.createElement('span'); fpsEl.id = 'fps'; fpsEl.style.cssText = 'margin-left:8px;opacity:.8'; document.getElementById('devbar').appendChild(fpsEl);

  let last = performance.now();
  function frame(now) {
    const raw = now - last;
    const dt = Math.min(0.05, raw / 1000); last = now;
    perf.frames++; perf.worst = Math.max(perf.worst, raw);
    if (now - perf.t0 >= 500) { perf.fps = Math.round((perf.frames * 1000) / (now - perf.t0)); perf.units = game.crowd.count; fpsEl.textContent = perf.fps + ' fps | ' + perf.units + ' units'; perf.frames = 0; perf.t0 = now; }
    game.tick(dt);
    stage.camScale = game.level.cameraScale;
    stage.update(dt, game.z);
    world.update(dt, game);
    crowd.update(dt);
    boss.update(dt);
    fx.update(dt);
    stage.render();
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);

  // debug/QA hook: read-only inspection from the console / tests
  window.__game = game; window.__stage = stage; window.__bus = bus; window.__crowdView = crowd;
  // QA: advance exactly one frame of the whole game (dev only)
  window.__step = (dt) => { game.tick(dt); stage.camScale = game.level.cameraScale; stage.update(dt, game.z); world.update(dt, game); crowd.update(dt); boss.update(dt); fx.update(dt); stage.render(); };
}

main().catch((e) => { console.error(e); const l = document.getElementById('loading'); if (l) l.textContent = 'Error: ' + e.message; });
