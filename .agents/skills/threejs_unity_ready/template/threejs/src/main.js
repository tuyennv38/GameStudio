// Bootstrap. Unity: a "Bootstrap" MonoBehaviour that wires GameController, views and HUD (same order).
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
import { FxSystem } from './view/FxSystem.js';
import { Hud } from './ui/Hud.js';
import { mountDevBar } from './dev/DevBar.js';

async function main() {
  const params = new URL(location.href).searchParams;
  const autoplay = params.get('autoplay') === '1';
  const stageEl = document.getElementById('stage');

  const assets = new Assets(); await assets.loadAll();
  const font = new BitmapFont(assets);
  const labels = new Labels(assets, font);

  const bus = new EventBus();
  const level = new LevelModel(assets.levelData);
  const pointer = new PointerInput(stageEl);
  const game = new GameController({ config: GameConfig, level, bus, input: pointer });
  if (autoplay) game.input = new AutopilotInput(game);

  mountDevBar(document.getElementById('devbar'), null, { autoplay });
  const stage = new Stage(stageEl, document.getElementById('gl'));
  const fx = new FxSystem({ stage, assets, bus });
  const world = new WorldView({ stage, assets, labels, level, bus });
  const hud = new Hud({ root: document.getElementById('ui'), assets, font, labels, game, bus });
  void hud;

  bus.on('reset', () => { stage.resetDolly(); stage.update(0, 0, true); });
  stage.update(0, game.z, true);
  document.getElementById('loading').remove();

  let last = performance.now();
  function frame(now) {
    const dt = Math.min(0.05, (now - last) / 1000); last = now;
    game.tick(dt);
    stage.update(dt, game.z);
    world.update(dt, game);
    fx.update(dt);
    stage.render();
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);

  // QA hooks: read-only inspection from the console / browser tests. Freeze with: game.tick = () => {}
  window.__game = game; window.__stage = stage; window.__bus = bus;
}

main().catch((e) => { console.error(e); const l = document.getElementById('loading'); if (l) l.textContent = 'Error: ' + e.message; });
