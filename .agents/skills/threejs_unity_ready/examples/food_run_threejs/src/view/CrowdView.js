// CrowdView: renders the crowd (up to 2000+ units) as ONE InstancedMesh of camera-facing quads + count badge + ground shadow.
// Instances are written back-to-front every frame (painter's order) so alpha blending stays correct without per-sprite objects.
// Per-instance tint (colour) and alpha (custom attribute) keep the spawn fade; ghosts (killed units) use spare instances.
// Unity: CrowdView with a pooled SpriteRenderer list, or one batched mesh updated from a native array (same data, same order).
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

const C = GameConfig.colors;
const CAPACITY = 3400; // alive units (<= 2000) + ghosts of units that just died

export class CrowdView {
  constructor({ stage, assets, labels, game, bus }) {
    this.stage = stage; this.assets = assets; this.labels = labels; this.game = game;
    this.root = new THREE.Group(); stage.scene.add(this.root);
    const img = assets.image(GameConfig.sprites.burger);
    this.aspect = img.width / img.height;

    // one instanced mesh for every unit
    const geo = new THREE.PlaneGeometry(1, 1); geo.translate(0, 0.5, 0); // pivot = bottom centre
    this.alphaAttr = new THREE.InstancedBufferAttribute(new Float32Array(CAPACITY), 1); this.alphaAttr.setUsage(THREE.DynamicDrawUsage);
    geo.setAttribute('instanceAlpha', this.alphaAttr);
    const mat = new THREE.MeshBasicMaterial({ map: assets.texture(GameConfig.sprites.burger), transparent: true, depthWrite: false, side: THREE.DoubleSide });
    mat.onBeforeCompile = (sh) => {
      sh.vertexShader = sh.vertexShader
        .replace('#include <common>', '#include <common>\nattribute float instanceAlpha;\nvarying float vInstAlpha;')
        .replace('#include <begin_vertex>', '#include <begin_vertex>\nvInstAlpha = instanceAlpha;');
      sh.fragmentShader = sh.fragmentShader
        .replace('#include <common>', '#include <common>\nvarying float vInstAlpha;')
        .replace('#include <color_fragment>', '#include <color_fragment>\ndiffuseColor.a *= vInstAlpha;');
    };
    this.mesh = new THREE.InstancedMesh(geo, mat, CAPACITY);
    this.mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    this.mesh.setColorAt(0, new THREE.Color(1, 1, 1)); this.mesh.instanceColor.setUsage(THREE.DynamicDrawUsage);
    this.mesh.frustumCulled = false; this.mesh.count = 0;
    this.root.add(this.mesh);
    this._pos = new THREE.Vector3(); this._scl = new THREE.Vector3(); this._mat = new THREE.Matrix4(); this._col = new THREE.Color();
    this._items = [];
    for (let i = 0; i < CAPACITY; i++) this._items.push({ x: 0, y: 0, z: 0, w: 0, h: 0, r: 1, g: 1, b: 1, a: 1, key: 0 });

    this.squash = { t: 1 };
    this.hidden = false; this.fade = 1;
    this.ghosts = []; this.spawnIds = new Map(); this.badgePunch = 9; this.badgeBase = null;

    this.badge = this.labels.makeSprite(this.labels.badge('1', C.navy), 0.6);
    this.badge.material.depthTest = false; this.badge.renderOrder = 10; this.root.add(this.badge);
    this.badgeText = '';

    const glowTex = assets.texture(GameConfig.sprites.glow);
    this.shadow = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ map: glowTex, color: 0x000000, transparent: true, opacity: 0.4, depthWrite: false }));
    this.shadow.rotation.x = -Math.PI / 2; this.root.add(this.shadow);

    bus.on('gate:applied', (e) => {
      // newborns start from the centre; those whose slot is further out pop in slightly later => a ripple spreading outwards
      const J = GameConfig.juice, byId = new Map(); for (const u of this.game.crowd.units) byId.set(u.id, u);
      let maxR = 1e-6; for (const id of e.ids) { const u = byId.get(id); if (u) maxR = Math.max(maxR, Math.hypot(u.tx, u.tz)); }
      for (const id of e.ids) { const u = byId.get(id); this.spawnIds.set(id, u ? -J.ripple * (Math.hypot(u.tx, u.tz) / maxR) : 0); }
      this.badgePunch = 0;
    });
    bus.on('unit:killed', (e) => this._kill(e.id, e.cause));
    bus.on('crowd:squash', () => { this.squash.t = 0; });
    bus.on('win:coin', () => { this.hidden = true; });
    bus.on('reset', () => this.onReset());
  }

  onReset() {
    this.ghosts = []; this.spawnIds.clear(); this.lastPose.clear();
    this.hidden = false; this.squash.t = 1; this.badgePunch = 9;
  }

  // last drawn pose of every unit, so a killed unit can shrink / fall from where it stood
  lastPose = new Map();

  _kill(id, cause) {
    const p = this.lastPose.get(id); if (!p) return;
    this.lastPose.delete(id);
    if (this.ghosts.length < 1200) this.ghosts.push({ x: p.x, y: p.y, z: p.z, w: p.w, h: p.h, t: 0, fall: cause === 'fall' });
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
    if (this.hidden && this.fade < 0.002) this.fade = 0;
    const level = g.level;
    const cam = this.stage.camera.position;
    const items = this._items; let n = 0, sumX = 0, sumZ = 0; // centroid of the pack: shadow and badge follow it when the crowd is squeezed against a wall

    if (this.fade > 0) {
      for (const u of crowd.units) {
        if (n >= CAPACITY) break;
        const wx = g.x + u.ox * sq, wz = g.z + u.oz;
        let y = level.heightAt(wz);
        let sx = 1, sy = 1, lift = 0;
        if (u.air) {
          const gp = level.gaps.find((q) => q.id === u.air.gap);
          if (gp) {
            // one rainbow arc for the whole crowd: height depends on the crowd's z, not on each unit's own z
            const js = level.jumpState(gp, g.z); lift = js.offset;
            // squash while sliding up the ramp, stretch on take-off, squash again on landing
            if (js.phase === 'ramp') { sx = 1.08; sy = 0.9; } else if (js.phase === 'launch') { sx = 0.93; sy = 1.14; } else if (js.phase === 'land') { sx = 1.1; sy = 0.9; }
          }
        }
        let pp = this.lastPose.get(u.id); if (!pp) { pp = {}; this.lastPose.set(u.id, pp); }
        y += lift; // identical for every unit: the whole pack moves along one arc
        // spawn fade: transparent cyan -> opaque (FX-03, 200-300 ms)
        let a = 1, k = 1, ek = 1;
        const st = this.spawnIds.get(u.id);
        if (st !== undefined) {
          const t = st + dt; k = Math.max(0, Math.min(1, t / GameConfig.crowd.spawnFade));
          if (t >= GameConfig.crowd.spawnFade) this.spawnIds.delete(u.id); else this.spawnIds.set(u.id, t);
          a = k;
          const x = k - 1, c1 = GameConfig.juice.popOvershoot, c3 = c1 + 1; ek = 1 + c3 * x * x * x + c1 * x * x; // easeOutBack: pops a little past 1, then settles
        }
        const pop = 0.35 + 0.65 * ek; // newborn pops up while it spills out
        sumX += u.ox * sq; sumZ += u.oz;
        const it = items[n++];
        it.x = wx; it.y = y; it.z = wz; it.w = size * this.aspect * sq * pop * sx; it.h = size * pop * sy;
        const wash = 1 + 0.9 * (1 - k); // newborns are washed out towards white (video: pale, glowing), not cyan; cyan only comes from the gate glass
        it.r = wash; it.g = wash; it.b = wash; it.a = a * this.fade;
        const dx = wx - cam.x, dy = y - cam.y, dz = -wz - cam.z; it.key = dx * dx + dy * dy + dz * dz;
        pp.x = wx; pp.y = y; pp.z = wz; pp.w = it.w; pp.h = it.h;
      }
    }
    for (let i = this.ghosts.length - 1; i >= 0; i--) {
      const gh = this.ghosts[i]; gh.t += dt;
      const life = gh.fall ? 0.55 : 0.12, k = 1 - gh.t / life;
      if (k <= 0) { this.ghosts.splice(i, 1); continue; }
      if (n >= CAPACITY || this.fade <= 0) continue;
      const it = items[n++];
      let sc, y = gh.y;
      if (gh.fall) { y = gh.y - 4.5 * gh.t; sc = Math.pow(0.985, gh.t * 60); } else sc = 0.35 + 0.65 * k;
      it.x = gh.x; it.y = y; it.z = gh.z; it.w = gh.w * sc; it.h = gh.h * sc;
      it.r = 1; it.g = 1; it.b = 1; it.a = k * this.fade;
      const dx = gh.x - cam.x, dy = y - cam.y, dz = -gh.z - cam.z; it.key = dx * dx + dy * dy + dz * dz;
    }

    // back-to-front (painter's order) so blending is correct
    const order = items.slice(0, n).sort((p, q) => q.key - p.key);
    const quat = this.stage.camera.quaternion;
    const mesh = this.mesh, alpha = this.alphaAttr.array;
    for (let i = 0; i < n; i++) {
      const it = order[i];
      this._pos.set(it.x, it.y, -it.z); this._scl.set(it.w, it.h, 1);
      this._mat.compose(this._pos, quat, this._scl);
      mesh.setMatrixAt(i, this._mat);
      this._col.setRGB(it.r, it.g, it.b); mesh.setColorAt(i, this._col);
      alpha[i] = it.a;
    }
    mesh.count = n;
    mesh.instanceMatrix.needsUpdate = true; mesh.instanceColor.needsUpdate = true; this.alphaAttr.needsUpdate = true;

    // badge + shadow
    const cnt = crowd.count, fr = crowd.formationRadius();
    const cx = cnt > 0 ? sumX / cnt : 0, cz = cnt > 0 ? sumZ / cnt : 0;
    let maxFront = 0; for (const u of crowd.units) if (u.oz > maxFront) maxFront = u.oz;
    this.badge.visible = cnt > 0 && !this.hidden && g.state !== 'Win';
    if (cnt > 0) {
      const txt = String(cnt);
      if (txt !== this.badgeText) { this.labels.setSpriteTexture(this.badge, this.labels.badge(txt, C.navy), 0.62); this.badgeText = txt; this.badgeBase = { x: this.badge.scale.x, y: this.badge.scale.y }; }
      if (!this.badgeBase) this.badgeBase = { x: this.badge.scale.x, y: this.badge.scale.y };
      // punch: the number pops bigger for a moment when it changes
      let bp = 1; const J = GameConfig.juice;
      if (this.badgePunch < J.badgePunchTime) { this.badgePunch += dt; bp = 1 + J.badgePunch * Math.sin(Math.PI * Math.min(1, this.badgePunch / J.badgePunchTime)); }
      this.badge.scale.set(this.badgeBase.x * bp, this.badgeBase.y * bp, 1);
      setThree(this.badge, g.x + cx, level.heightAt(g.z) + size * 1.05 + 0.55, g.z + Math.max(fr * 0.55, maxFront + size * 0.2)); // sits on top of the crowd (behind its centre)
    }
    this.shadow.visible = cnt > 0 && !this.hidden && !level.gaps.some((gp) => g.z > gp.zStart - 1 && g.z < gp.zEnd + 1);
    const sw = (fr * 2 + size) * sq * 1.15;
    this.shadow.scale.set(sw, sw * 0.8, 1);
    setThree(this.shadow, g.x + cx, level.heightAt(g.z) + 0.02, g.z + cz);
  }
}
