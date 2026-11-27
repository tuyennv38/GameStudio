// FxSystem: tiny sprite particle helper (gate dust FX-03/E30, boss shards FX-08/E31).
// Unity: ParticleSystem prefabs (Texture Sheet / sprite particles) triggered from events.
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

export class FxSystem {
  constructor({ stage, assets, bus }) {
    this.assets = assets;
    this.root = new THREE.Group(); stage.scene.add(this.root);
    this.items = [];
    bus.on('reset', () => { for (const it of this.items) { this.root.remove(it.s); it.s.material.dispose(); } this.items = []; });
    this.glow = assets.texture(GameConfig.sprites.glow);
    this.shardTex = [assets.texture(GameConfig.sprites.shardA), assets.texture(GameConfig.sprites.shardB)];
  }

  // white flash over the whole crowd, ~120 ms (video: bright cloud for 2-3 frames at 20 fps right as the count changes)
  // r0 = radius of the pack before the gate, r1 = after: the cloud starts as big as the old pack and grows to the new one
  dust(x, y, z, r0 = 0.5, r1 = r0) {
    const d0 = Math.max(1.0, r0 * 2.4), d1 = Math.max(1.4, r1 * 2.7);
    const mk = (blending, life, op) => {
      const m = new THREE.SpriteMaterial({ map: this.glow, transparent: true, depthWrite: false, depthTest: false, color: 0xffffff, blending });
      const s = new THREE.Sprite(m); setThree(s, x, y, z); s.renderOrder = 5; s.scale.set(d0, d0, 1); this.root.add(s);
      this.items.push({ s, kind: 'dust', t: 0, life, d0, d1, op });
    };
    mk(THREE.NormalBlending, 0.12, 0.95);                                              // the white cloud
    if (GameConfig.juice.flashGlow > 0) mk(THREE.AdditiveBlending, 0.2, GameConfig.juice.flashGlow); // soft glow that lingers a bit longer
  }

  // ~40 red pieces, ~2.2 s, biggest burst in the first 0.5-0.7 s
  shatter(x, y, z) {
    for (let i = 0; i < 40; i++) {
      const m = new THREE.SpriteMaterial({ map: this.shardTex[i % 2], transparent: true, depthWrite: false });
      const s = new THREE.Sprite(m);
      const sz = 0.2 + Math.random() * 0.25; s.scale.set(sz * 1.2, sz, 1);
      const a = Math.random() * Math.PI * 2, sp = 2.5 + Math.random() * 5;
      this.items.push({
        s, kind: 'shard', t: 0, life: 1.6 + Math.random() * 0.6,
        p: { x, y, z }, v: { x: Math.cos(a) * sp * 0.9, y: 3 + Math.random() * 5, z: Math.sin(a) * sp * 0.9 },
        rot: (Math.random() - 0.5) * 8,
      });
      setThree(s, x, y, z); this.root.add(s);
    }
  }

  update(dt) {
    for (let i = this.items.length - 1; i >= 0; i--) {
      const it = this.items[i]; it.t += dt;
      const k = it.t / it.life;
      if (k >= 1) { this.root.remove(it.s); it.s.material.dispose(); this.items.splice(i, 1); continue; }
      if (it.kind === 'dust') {
        const e = 1 - (1 - k) * (1 - k); const sc = it.d0 + (it.d1 - it.d0) * e; it.s.scale.set(sc, sc, 1); it.s.material.opacity = it.op * (1 - k * k);
      } else {
        it.v.y -= 14 * dt;
        it.p.x += it.v.x * dt; it.p.y = Math.max(0.05, it.p.y + it.v.y * dt); it.p.z += it.v.z * dt;
        if (it.p.y <= 0.05) { it.v.y *= -0.3; it.v.x *= 0.7; it.v.z *= 0.7; }
        setThree(it.s, it.p.x, it.p.y, it.p.z);
        it.s.material.rotation += it.rot * dt;
        it.s.material.opacity = k > 0.75 ? 1 - (k - 0.75) / 0.25 : 1;
      }
    }
  }
}
