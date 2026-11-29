// WorldView: scenery built from code + sprites (Unity: a "World" prefab: Quads/Cubes with an unlit fog material).
// RULES: view code only READS gameplay state and listens to bus events; it never changes game state.
//   - flat things use MeshBasicMaterial (unlit), characters/labels use THREE.Sprite (billboards)
//   - gameplay (x, y, z) -> three via setThree() from core/Coords.js (the only place z is flipped)
//   - one class per visual system (CrowdView, BossView, GateView...), each with update(dt) and bus.on(...) hooks
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

const C = GameConfig.colors;

function skyTexture() {
  const c = document.createElement('canvas'); c.width = 4; c.height = 256;
  const g = c.getContext('2d'); const gr = g.createLinearGradient(0, 0, 0, 256);
  gr.addColorStop(0, C.skyTop); gr.addColorStop(0.55, C.skyBottom); gr.addColorStop(1, C.fog);
  g.fillStyle = gr; g.fillRect(0, 0, 4, 256);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}

export class WorldView {
  constructor({ stage, assets, labels, level, bus }) {
    this.stage = stage; this.assets = assets; this.labels = labels; this.level = level; this.bus = bus;
    this.root = new THREE.Group(); stage.scene.add(this.root);
    stage.scene.background = skyTexture();
    stage.scene.fog = new THREE.Fog(C.fog, 55, 190);
    // TODO: road, gates, hazards, finish... (flat quad: PlaneGeometry + rotation.x = -PI/2, texture top = forward)
    const road = new THREE.Mesh(new THREE.PlaneGeometry(6, 300), new THREE.MeshBasicMaterial({ color: '#ffffff' }));
    road.rotation.x = -Math.PI / 2; setThree(road, 0, 0, 120); this.root.add(road);
  }

  update(dt, game) { /* animate scenery from game state */ }
}
