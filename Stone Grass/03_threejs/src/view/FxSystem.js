// FxSystem: view-only particles, pooled and allocated once. Unity: ParticleSystem (or a pooled quad renderer).
//  FX-01 / FEEL-01: pale grass dust around the saws, 2-3 frames long.
//  FX-04: green grass sparkles in the factory funnel while selling.
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';

const J = GameConfig.juice;

function softDot() {
  const c = document.createElement('canvas'); c.width = c.height = 32; const g = c.getContext('2d');
  const gr = g.createRadialGradient(16, 16, 1, 16, 16, 15); gr.addColorStop(0, 'rgba(255,255,255,1)'); gr.addColorStop(1, 'rgba(255,255,255,0)');
  g.fillStyle = gr; g.fillRect(0, 0, 32, 32); return new THREE.CanvasTexture(c);
}

class Burst {
  constructor(scene, { size, color, map, max }) {
    this.max = max; this.pos = new Float32Array(max * 3); this.vel = new Float32Array(max * 3); this.life = new Float32Array(max); this.age = new Float32Array(max);
    this.seq = 0;
    const g = new THREE.BufferGeometry(); this.attr = new THREE.BufferAttribute(this.pos, 3); g.setAttribute('position', this.attr);
    this.points = new THREE.Points(g, new THREE.PointsMaterial({ size, color, map, transparent: true, depthWrite: false, opacity: 0.9 }));
    this.points.frustumCulled = false; scene.add(this.points);
    for (let i = 0; i < max; i++) this.pos[i * 3 + 1] = -100;
  }
  emit(x, y, z, vx, vy, vz, life) {
    const i = this.seq++ % this.max;
    this.pos[i * 3] = x; this.pos[i * 3 + 1] = y; this.pos[i * 3 + 2] = z;
    this.vel[i * 3] = vx; this.vel[i * 3 + 1] = vy; this.vel[i * 3 + 2] = vz; this.life[i] = life; this.age[i] = 0;
  }
  update(dt) {
    for (let i = 0; i < this.max; i++) {
      if (this.life[i] <= 0) continue;
      this.age[i] += dt;
      if (this.age[i] >= this.life[i]) { this.life[i] = 0; this.pos[i * 3 + 1] = -100; continue; }
      this.pos[i * 3] += this.vel[i * 3] * dt; this.pos[i * 3 + 1] += this.vel[i * 3 + 1] * dt; this.pos[i * 3 + 2] += this.vel[i * 3 + 2] * dt;
    }
    this.attr.needsUpdate = true;
  }
}

export class FxSystem {
  constructor({ stage, assets, bus, level }) {
    this.level = level; this.readIdx = 0; this.n = 0;
    const dot = softDot();
    this.dust = new Burst(stage.scene, { size: 0.45, color: 0xe6efd2, map: dot, max: 96 });
    this.spark = new Burst(stage.scene, { size: 0.5, color: 0x6cd84a, map: assets.texture('sparkle'), max: 64 });
    this.funnel = level.data.factory.funnel;
    bus.on('reset', () => { this.readIdx = 0; });
    bus.on('sell:blocks', (e) => {
      const f = this.funnel, k = Math.min(e.n, 3);
      for (let j = 0; j < k; j++) {
        const a = (this.n++) * 2.399;
        this.spark.emit(f.x + Math.cos(a) * 0.5, f.y + 0.3, -f.z + Math.sin(a) * 0.5, Math.cos(a) * 1.2, 1.4, Math.sin(a) * 1.2, 0.5);
      }
    });
  }

  update(dt, game) {
    const f = this.level.field;
    // new cut cells since last frame -> dust (at most dustPerFrame, the most recent ones)
    let start = Math.max(this.readIdx, f.cutCount - J.dustPerFrame);
    for (let k = start; k < f.cutCount; k++) {
      const i = f.cutLog[k], col = i % f.cols, row = (i / f.cols) | 0, a = (this.n++) * 2.399;
      this.dust.emit(f.cellX(col), 0.25, -f.cellZ(row), Math.cos(a) * 1.4, 0.9, Math.sin(a) * 1.4, J.dustLife);
    }
    this.readIdx = f.cutCount;
    this.dust.update(dt); this.spark.update(dt);
  }
}
