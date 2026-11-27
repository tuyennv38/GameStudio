// FxSystem: tiny sprite particle helper (gate dust FX-03/E30, boss shards FX-08/E31).
// Unity: ParticleSystem prefabs (Texture Sheet / sprite particles) triggered from events.
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

// grainy white cloud: lots of small soft blobs, denser in the middle, ragged edge (procedural, three variants)
function foamTexture(seed) {
  let a = seed | 0; const rnd = () => { a = (a + 0x6D2B79F5) | 0; let t = Math.imul(a ^ (a >>> 15), 1 | a); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  const S = 256, c = document.createElement('canvas'); c.width = c.height = S; const g = c.getContext('2d');
  const haze = g.createRadialGradient(S / 2, S / 2, 0, S / 2, S / 2, S / 2);
  haze.addColorStop(0, 'rgba(255,255,255,0.62)'); haze.addColorStop(0.55, 'rgba(255,255,255,0.32)'); haze.addColorStop(1, 'rgba(255,255,255,0)');
  g.fillStyle = haze; g.fillRect(0, 0, S, S);
  for (let i = 0; i < 1100; i++) {
    const r = Math.sqrt(rnd()) * S * 0.46, an = rnd() * Math.PI * 2, x = S / 2 + Math.cos(an) * r, y = S / 2 + Math.sin(an) * r;
    const rad = 2 + rnd() * rnd() * 13, fall = 1 - (r / (S * 0.5)) ** 2;
    g.fillStyle = 'rgba(255,255,255,' + (fall * (0.18 + rnd() * 0.5)).toFixed(3) + ')';
    g.beginPath(); g.arc(x, y, rad, 0, Math.PI * 2); g.fill();
  }
  const tex = new THREE.CanvasTexture(c); tex.colorSpace = THREE.SRGBColorSpace; return tex;
}

export class FxSystem {
  constructor({ stage, assets, bus }) {
    this.assets = assets;
    this.root = new THREE.Group(); stage.scene.add(this.root);
    this.items = [];
    bus.on('reset', () => { for (const it of this.items) { this.root.remove(it.s); it.s.material.dispose(); } this.items = []; });
    this.glow = assets.texture(GameConfig.sprites.glow);
    this.circle = assets.texture(GameConfig.sprites.circle);
    this.foamTex = [0, 1, 2].map((i) => foamTexture(1000 + i * 77));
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

  // FOAM at a gate: a grainy cloud that swells over the middle of the pack and thins out, plus bubbles that pop around it.
  // (x, y, z) = centre of the pack, r0 / r1 = outer radius of the pack before / after the gate.
  foam(x, y, z, r0, r1) {
    const F = GameConfig.juice.foam;
    for (let i = 0; i < 3; i++) {
      const m = new THREE.SpriteMaterial({ map: this.foamTex[i], transparent: true, depthWrite: false, depthTest: false, opacity: 0 });
      const s = new THREE.Sprite(m); s.renderOrder = 5; s.material.rotation = Math.random() * 6.28; setThree(s, x, y, z); s.scale.set(0.1, 0.1, 1); this.root.add(s);
      const k = [1, 0.78, 1.18][i];
      this.items.push({ s, kind: 'foam', t: -i * 0.025, life: F.cloudLife * (0.85 + i * 0.1), d0: (r0 * 1.0 + 0.5) * k, d1: (r1 * 1.45 + 0.7) * k, op: F.cloudOpacity * [1, 0.7, 0.55][i], rotV: (Math.random() - 0.5) * 1.4 });
    }
    const n = Math.min(F.bubbles, 10 + Math.round(r1 * 6));
    for (let i = 0; i < n; i++) {
      const m = new THREE.SpriteMaterial({ map: this.foamTex[i % 3], transparent: true, depthWrite: false, depthTest: false, color: 0xffffff, opacity: 0 }); // small grainy puffs (white by construction)
      const s = new THREE.Sprite(m); s.renderOrder = 5;
      const a = Math.random() * Math.PI * 2, rr = Math.sqrt(Math.random()) * r1 * 0.85;
      const p = { x: x + Math.cos(a) * rr, y: y + (Math.random() - 0.3) * 0.5, z: z + Math.sin(a) * rr };
      setThree(s, p.x, p.y, p.z); s.scale.set(0.01, 0.01, 1); this.root.add(s);
      this.items.push({ s, kind: 'bubble', t: -Math.random() * 0.12, life: F.bubbleLife * (0.7 + Math.random() * 0.6), p, v: { x: Math.cos(a) * 0.9, y: 0.5 + Math.random() * 0.8, z: Math.sin(a) * 0.9 }, size: 0.35 + Math.random() * 0.6 });
    }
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

  // a few small round bits that fly out and fall (a hit / a unit bursting). Cheap: capped, so big crowds cannot flood it.
  pop(x, y, z, { n = 3, speed = 3, tint = 0xffc447, size = 0.16, life = 0.38 } = {}) {
    if (this.items.length > 200) return;
    for (let i = 0; i < n; i++) {
      const m = new THREE.SpriteMaterial({ map: this.circle, transparent: true, depthWrite: false, color: tint });
      const s = new THREE.Sprite(m); const sz = size * (0.6 + Math.random() * 0.8); s.scale.set(sz, sz, 1);
      const a = Math.random() * Math.PI * 2, sp = speed * (0.5 + Math.random() * 0.7);
      this.items.push({ s, kind: 'shard', t: 0, life: life * (0.8 + Math.random() * 0.4), p: { x, y, z }, v: { x: Math.cos(a) * sp, y: 1 + Math.random() * 2.5, z: Math.sin(a) * sp }, rot: 0 });
      setThree(s, x, y, z); this.root.add(s);
    }
  }

  update(dt) {
    for (let i = this.items.length - 1; i >= 0; i--) {
      const it = this.items[i]; it.t += dt;
      if (it.t < 0) { it.s.visible = false; continue; } // delayed start
      it.s.visible = true;
      const k = it.t / it.life;
      if (k >= 1) { this.root.remove(it.s); it.s.material.dispose(); this.items.splice(i, 1); continue; }
      if (it.kind === 'foam') {
        const e = 1 - (1 - k) * (1 - k), sc = it.d0 + (it.d1 - it.d0) * e;               // swells fast, then slowly
        it.s.scale.set(sc, sc, 1); it.s.material.rotation += it.rotV * dt;
        const up = Math.min(1, k / 0.12), down = k < 0.18 ? 1 : Math.pow(1 - (k - 0.18) / 0.82, 1.3); // quick fade in, long thinning out
        it.s.material.opacity = it.op * up * down;
      } else if (it.kind === 'bubble') {
        const pop = Math.min(1, k / 0.22), x = pop - 1, e = 1 + 2.7 * x * x * x + 1.7 * x * x;   // easeOutBack pop
        const sc = it.size * e; it.s.scale.set(sc, sc, 1);
        it.p.x += it.v.x * dt; it.p.y += it.v.y * dt; it.p.z += it.v.z * dt; setThree(it.s, it.p.x, it.p.y, it.p.z);
        it.s.material.opacity = 0.6 * (k < 0.7 ? 1 : 1 - (k - 0.7) / 0.3);
      } else if (it.kind === 'dust') {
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
