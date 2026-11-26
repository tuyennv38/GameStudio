// CrowdView: renders Crowd units as billboard sprites + count badge + ground shadow.
// Unity: CrowdView MonoBehaviour with an object pool of SpriteRenderers (Billboard facing camera).
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

const C = GameConfig.colors;

export class CrowdView {
  constructor({ stage, assets, labels, game, bus }) {
    this.stage = stage; this.assets = assets; this.labels = labels; this.game = game;
    this.root = new THREE.Group(); stage.scene.add(this.root);
    this.sprites = new Map(); this.ghosts = [];
    this.tex = assets.texture(GameConfig.sprites.burger);
    this.aspect = assets.image(GameConfig.sprites.burger).width / assets.image(GameConfig.sprites.burger).height;
    this.squash = { t: 1 };
    this.hidden = false; this.fade = 1;

    this.badge = this.labels.makeSprite(this.labels.badge('1', C.navy), 0.6);
    this.badge.material.depthTest = false; this.badge.renderOrder = 10; this.root.add(this.badge);
    this.badgeText = '';

    const glowTex = assets.texture(GameConfig.sprites.glow);
    this.shadow = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ map: glowTex, color: 0x000000, transparent: true, opacity: 0.4, depthWrite: false }));
    this.shadow.rotation.x = -Math.PI / 2; this.root.add(this.shadow);

    bus.on('gate:applied', (e) => { for (const id of e.ids) this._markSpawn(id); this.onPuff?.(e); });
    bus.on('unit:killed', (e) => this._kill(e.id, e.cause));
    bus.on('crowd:squash', () => { this.squash.t = 0; });
    bus.on('win:coin', () => { this.hidden = true; });
    bus.on('reset', () => this.onReset());
    this.spawnIds = new Map();
  }

  onReset() {
    for (const s of this.sprites.values()) { this.root.remove(s); s.material.dispose(); }
    for (const g of this.ghosts) { this.root.remove(g.s); g.s.material.dispose(); }
    this.sprites.clear(); this.ghosts = []; this.spawnIds.clear();
    this.hidden = false; this.squash.t = 1;
  }

  _markSpawn(id) { this.spawnIds.set(id, 0); }

  _make(id) {
    const m = new THREE.SpriteMaterial({ map: this.tex, transparent: true, depthWrite: false });
    const s = new THREE.Sprite(m); s.center.set(0.5, 0);
    this.root.add(s); this.sprites.set(id, s); return s;
  }

  _kill(id, cause) {
    const s = this.sprites.get(id); if (!s) return;
    this.sprites.delete(id); this.ghosts.push({ s, t: 0, fall: cause === 'fall' });
  }

  update(dt) {
    const g = this.game, crowd = g.crowd, size = crowd.unitSize();
    // FX-10 squash curve: 0.25 -> 1 over 0.6 s (ease-out back)
    let sq = 1;
    if (this.squash.t < 1) {
      this.squash.t = Math.min(1, this.squash.t + dt / 0.6);
      const t = this.squash.t; sq = 0.25 + 0.75 * (1 - Math.pow(1 - t, 3)) + Math.sin(t * Math.PI) * 0.06;
    }
    this.fade += ((this.hidden ? 0 : 1) - this.fade) * Math.min(1, dt * 10);
    const level = g.level;
    let cy = 0;
    for (const u of crowd.units) {
      const s = this.sprites.get(u.id) || this._make(u.id);
      const wx = g.x + u.ox * sq, wz = g.z + u.oz;
      let y = level.heightAt(wz);
      let sx = 1, sy = 1;
      if (u.air) {
        const gp = level.gaps.find((q) => q.id === u.air.gap);
        if (gp) {
          const js = level.jumpState(gp, wz); y += js.offset;
          // squash while sliding up the ramp, stretch on take-off, squash again on landing
          if (js.phase === 'ramp') { sx = 1.08; sy = 0.9; } else if (js.phase === 'launch') { sx = 0.93; sy = 1.14; } else if (js.phase === 'land') { sx = 1.1; sy = 0.9; }
        }
      }
      cy = y;
      setThree(s, wx, y, wz);
      // spawn fade: transparent cyan -> opaque (FX-03, 200-300 ms)
      let a = 1, k = 1;
      if (this.spawnIds.has(u.id)) {
        const t = this.spawnIds.get(u.id) + dt; k = Math.min(1, t / 0.28);
        if (t >= 0.28) this.spawnIds.delete(u.id); else this.spawnIds.set(u.id, t);
        a = k;
      }
      s.material.opacity = a * this.fade;
      s.material.color.setRGB(0.5 + 0.5 * k, 0.9 + 0.1 * k, 1);
      const pop = 0.35 + 0.65 * k; // newborn pops up while it spills out
      s.scale.set(size * this.aspect * sq * pop * sx, size * pop * sy, 1);
    }
    for (let i = this.ghosts.length - 1; i >= 0; i--) {
      const gh = this.ghosts[i]; gh.t += dt;
      const life = gh.fall ? 0.55 : 0.12;
      const k = 1 - gh.t / life;
      if (k <= 0) { this.root.remove(gh.s); gh.s.material.dispose(); this.ghosts.splice(i, 1); continue; }
      if (gh.fall) { gh.s.position.y -= 4.5 * dt; gh.s.scale.multiplyScalar(0.985); gh.s.material.opacity = k * this.fade; continue; }
      gh.s.scale.multiplyScalar(0.9 + 0.1 * k); gh.s.material.opacity = k * this.fade;
    }
    // badge + shadow
    const n = crowd.count, fr = crowd.formationRadius();
    this.badge.visible = n > 0 && !this.hidden && g.state !== 'Win';
    if (n > 0) {
      const txt = String(n);
      if (txt !== this.badgeText) { this.labels.setSpriteTexture(this.badge, this.labels.badge(txt, C.navy), 0.62); this.badgeText = txt; }
      setThree(this.badge, g.x, level.heightAt(g.z) + size * 1.05 + 0.55, g.z + fr * 0.55); // sits on top of the crowd (behind its centre), like the video
    }
    this.shadow.visible = n > 0 && !this.hidden && !level.gaps.some((gp) => g.z > gp.zStart - 1 && g.z < gp.zEnd + 1);
    const sw = (fr * 2 + size) * sq * 1.15;
    this.shadow.scale.set(sw, sw * 0.8, 1);
    setThree(this.shadow, g.x, level.heightAt(g.z) + 0.02, g.z);
    void cy;
  }
}
