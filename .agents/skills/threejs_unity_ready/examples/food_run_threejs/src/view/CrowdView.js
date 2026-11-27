// CrowdView: renders the crowd (up to 2000+ units) as ONE InstancedMesh of camera-facing quads + count badge + ground shadow.
// Instances are written back-to-front every frame (painter's order) so alpha blending stays correct without per-sprite objects.
// Per-instance tint (colour) and alpha (custom attribute) keep the spawn fade; ghosts (killed units) use spare instances.
// Unity: CrowdView with a pooled SpriteRenderer list, or one batched mesh updated from a native array (same data, same order).
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

const C = GameConfig.colors;
const CAPACITY = 6800; // alive units (Level 3 reaches 5000) + ghosts of units that just died (<= 1500)

export class CrowdView {
  constructor({ stage, assets, labels, game, bus, fx }) {
    this.fx = fx;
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
    this.mesh.renderOrder = 3; // always drawn over the boss sprite / barriers (transparent sort by object centre would put the units behind the apple)
    this.root.add(this.mesh);
    this._pos = new THREE.Vector3(); this._scl = new THREE.Vector3(); this._mat = new THREE.Matrix4(); this._col = new THREE.Color();
    this._items = [];
    for (let i = 0; i < CAPACITY; i++) this._items.push({ x: 0, y: 0, z: 0, w: 0, h: 0, r: 1, g: 1, b: 1, a: 1, key: 0, rot: 0 });
    this._q = new THREE.Quaternion(); this._roll = new THREE.Quaternion(); this._zAxis = new THREE.Vector3(0, 0, 1); this._pops = 0;

    this.squash = { t: 1 };
    this.hidden = false; this.fade = 1;
    this.ghosts = []; this.spawnIds = new Map(); this.badgePunch = 9; this.badgeBase = null;

    this.badge = this.labels.makeSprite(this.labels.badge('1', C.navy), 0.6);
    this.badge.material.depthTest = false; this.badge.renderOrder = 10; this.root.add(this.badge);
    this.badgeText = ''; this.shownCnt = 0;

    const glowTex = assets.texture(GameConfig.sprites.glow);
    // ground shadows of the airborne units (flat quads on the road, one instance per airborne unit)
    const sgeo = new THREE.PlaneGeometry(1, 1); sgeo.rotateX(-Math.PI / 2);
    this.unitShadows = new THREE.InstancedMesh(sgeo, new THREE.MeshBasicMaterial({ map: assets.texture(GameConfig.sprites.glow), color: 0x000000, transparent: true, opacity: GameConfig.jump.shadowOpacity, depthWrite: false }), CAPACITY);
    this.unitShadows.instanceMatrix.setUsage(THREE.DynamicDrawUsage); this.unitShadows.frustumCulled = false; this.unitShadows.count = 0; this.unitShadows.renderOrder = 2;
    this.root.add(this.unitShadows);
    this._sh = new Float32Array(CAPACITY * 3); this._shM = new THREE.Matrix4(); this._shP = new THREE.Vector3(); this._shS = new THREE.Vector3(); this._shQ = new THREE.Quaternion();
    this.shadow = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ map: glowTex, color: 0x000000, transparent: true, opacity: 0.4, depthWrite: false }));
    this.shadow.rotation.x = -Math.PI / 2; this.root.add(this.shadow);

    bus.on('gate:applied', (e) => {
      // newborns start from the centre; those whose slot is further out pop in slightly later => a ripple spreading outwards
      const J = GameConfig.juice, byId = new Map(); for (const u of this.game.crowd.units) byId.set(u.id, u);
      let maxR = 1e-6; for (const id of e.ids) { const u = byId.get(id); if (u) maxR = Math.max(maxR, Math.hypot(u.tx, u.tz)); }
      for (const id of e.ids) { const u = byId.get(id); this.spawnIds.set(id, u ? -J.ripple * (Math.hypot(u.tx, u.tz) / maxR) : 0); }
      this.badgePunch = 0;
    });
    bus.on('unit:killed', (e) => this._kill(e.id, e.cause, e.src));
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

  // How a unit leaves, by cause (it stays visible for a moment and shows WHAT hit it):
  //  boss    -> it lunges at the apple in a short hop (each one a little later than the previous), squashes flat on the apple and pops
  //  saw     -> it is cut on the spot (shrinks and fades in ~0.16 s), the neighbours stay put: the blade leaves a bite-shaped notch
  //  barrier -> it is thrown forward / up through the splitting barrier
  //  fall    -> it drops into the gap
  _kill(id, cause, src) {
    const p = this.lastPose.get(id); if (!p) return;
    this.lastPose.delete(id);
    if (this.ghosts.length >= 1500) return;
    const gh = { x: p.x, y: p.y, z: p.z, w: p.w, h: p.h, t: 0, delay: 0, kind: 'pop', life: 0.25, popped: false };
    const R = Math.random;
    if (cause === 'fall') { gh.kind = 'fall'; gh.life = 0.55; }
    else if (cause === 'boss') {
      const b = this.game.level.boss, tx = p.x * 0.5, tz = b.z - b.radius * 0.6, dist = Math.hypot(tx - p.x, tz - p.z);
      gh.kind = 'lunge'; gh.delay = R() * 0.1; gh.tx = tx; gh.tz = tz; gh.ty = p.h * 0.5 + R() * 0.5; gh.dur = Math.min(0.34, Math.max(0.1, dist / 14));
      gh.life = gh.delay + gh.dur + 0.16;
    } else if (cause === 'saw') {
      // like the video: the blade just bites a clean notch out of the pack. The units under it disappear on the spot, the rest
      // stay exactly where they are (no flying around).
      gh.kind = 'cut'; gh.delay = R() * 0.05; gh.life = gh.delay + 0.16;
    } else if (cause === 'barrier') {
      const dx = (R() - 0.5) * 1.2, dz = 1, l = Math.hypot(dx, dz), sp = 4 + R() * 3;
      gh.kind = 'knock'; gh.vx = dx / l * sp; gh.vz = dz / l * sp; gh.vy = 2.5 + R() * 3.5; gh.spin = (R() - 0.5) * 16; gh.rot = 0; gh.life = 0.5;
      this._pop(p.x, p.y + p.h * 0.5, p.z, 2, 2.5);
    }
    this.ghosts.push(gh);
  }

  _pop(x, y, z, n, speed) { // rate-limited per frame, the fx system caps the total
    if (!this.fx || this._pops >= 8) return;
    this._pops++; this.fx.pop(x, y, z, { n, speed });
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
    let nsh = 0;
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
            // one parabola for everybody, evaluated at the unit's OWN z: the front unit lands first, the rest follow
            const js = level.jumpState(gp, g.z + u.oz * GameConfig.jump.lag); lift = js.offset;
            // squash while sliding up the ramp, stretch on take-off, squash again on landing
            if (js.phase === 'ramp') { sx = 1.08; sy = 0.9; } else if (js.phase === 'launch') { sx = 0.93; sy = 1.14; } else if (js.phase === 'land') { sx = 1.1; sy = 0.9; }
          }
        }
        let pp = this.lastPose.get(u.id); if (!pp) { pp = {}; this.lastPose.set(u.id, pp); }
        y += lift;
        if (lift > GameConfig.jump.shadowMin && !level.gaps.some((q) => wz > q.zStart && wz < q.zEnd) && nsh < CAPACITY) { const o = nsh++ * 3; this._sh[o] = wx; this._sh[o + 1] = wz; this._sh[o + 2] = size * (0.95 / (1 + lift * 0.55)); } // shadow shrinks as the unit climbs
        // spawn fade: transparent cyan -> opaque (FX-03, 200-300 ms)
        let a = 1, k = 1, ek = 1;
        const st = this.spawnIds.get(u.id);
        if (st !== undefined) {
          const t = st + dt; k = Math.max(0, Math.min(1, t / GameConfig.crowd.spawnFade));
          if (t >= GameConfig.crowd.spawnFade) this.spawnIds.delete(u.id); else this.spawnIds.set(u.id, t);
          a = 0.35 + 0.65 * k; // newborns start translucent
          const x = k - 1, c1 = GameConfig.juice.popOvershoot, c3 = c1 + 1; ek = 1 + c3 * x * x * x + c1 * x * x; // easeOutBack: pops a little past 1, then settles
        }
        const pop = 0.35 + 0.65 * ek; // newborn pops up while it spills out
        sumX += u.ox * sq; sumZ += u.oz;
        const it = items[n++];
        it.rot = 0; it.x = wx; it.y = y; it.z = wz; it.w = size * this.aspect * sq * pop * sx; it.h = size * pop * sy;
        const w = 1 - k; // newborns are pale and slightly cool (reference frames), solid orange once settled
        it.r = 1 + 0.1 * w; it.g = 1 + 0.9 * w; it.b = 1 + 2.2 * w; it.a = a * this.fade;
        const dx = wx - cam.x, dy = y - cam.y, dz = -wz - cam.z; it.key = dx * dx + dy * dy + dz * dz;
        pp.x = wx; pp.y = y; pp.z = wz; pp.w = it.w; pp.h = it.h;
      }
    }
    this._pops = 0;
    for (let i = this.ghosts.length - 1; i >= 0; i--) {
      const gh = this.ghosts[i]; gh.t += dt;
      if (gh.t >= gh.life) { this.ghosts.splice(i, 1); continue; }
      if (n >= CAPACITY || this.fade <= 0) continue;
      let x = gh.x, y = gh.y, z = gh.z, sx = 1, sy = 1, a = 1, rot = 0;
      if (gh.kind === 'lunge') {
        const tt = gh.t - gh.delay;
        if (tt >= 0) {
          const f = Math.min(1, tt / gh.dur), e = f * f;                       // accelerates into the apple
          x = gh.x + (gh.tx - gh.x) * e; z = gh.z + (gh.tz - gh.z) * e;
          y = gh.y + (gh.ty - gh.y) * e + Math.sin(Math.PI * f) * 0.7;          // short hop
          sx = 0.88; sy = 1.18;                                                 // stretched in flight
          if (f >= 1) {
            if (!gh.popped) { gh.popped = true; this._pop(x, y + gh.h * 0.3, z, 3, 3); }
            const r = Math.min(1, (tt - gh.dur) / 0.16);                        // squashed flat on the apple, then gone
            sx = 1 + 0.6 * r; sy = 1 - 0.75 * r; a = 1 - r * r;
          }
        }
      } else if (gh.kind === 'cut') {
        const f = Math.max(0, Math.min(1, (gh.t - gh.delay) / (gh.life - gh.delay)));
        sx = sy = 1 - 0.5 * f; a = 1 - f * f;
      } else if (gh.kind === 'knock') {
        gh.vy -= 16 * dt; gh.x += gh.vx * dt; gh.z += gh.vz * dt; gh.y = Math.max(0.05, gh.y + gh.vy * dt);
        if (gh.y <= 0.05) { gh.vy *= -0.35; gh.vx *= 0.7; gh.vz *= 0.7; }
        x = gh.x; y = gh.y; z = gh.z; rot = gh.rot += gh.spin * dt;
        const k = 1 - gh.t / gh.life; sx = sy = 0.3 + 0.7 * k; a = Math.min(1, k * 2.2);
      } else if (gh.kind === 'fall') {
        y = gh.y - 4.5 * gh.t; sx = sy = Math.pow(0.985, gh.t * 60); a = 1 - gh.t / gh.life;
      } else { const k = 1 - gh.t / gh.life; sx = sy = 0.25 + 0.75 * k * k; a = k; }
      const it = items[n++];
      it.x = x; it.y = y; it.z = z; it.w = gh.w * sx; it.h = gh.h * sy; it.rot = rot;
      it.r = 1; it.g = 1; it.b = 1; it.a = a * this.fade;
      const dx = x - cam.x, dy = y - cam.y, dz = -z - cam.z; it.key = dx * dx + dy * dy + dz * dz;
    }

    // back-to-front (painter's order) so blending is correct
    const order = items.slice(0, n).sort((p, q) => q.key - p.key);
    const quat = this.stage.camera.quaternion;
    const mesh = this.mesh, alpha = this.alphaAttr.array;
    for (let i = 0; i < n; i++) {
      const it = order[i];
      this._pos.set(it.x, it.y, -it.z); this._scl.set(it.w, it.h, 1);
      if (it.rot) { this._roll.setFromAxisAngle(this._zAxis, it.rot); this._q.copy(quat).multiply(this._roll); this._mat.compose(this._pos, this._q, this._scl); }
      else this._mat.compose(this._pos, quat, this._scl);
      mesh.setMatrixAt(i, this._mat);
      this._col.setRGB(it.r, it.g, it.b); mesh.setColorAt(i, this._col);
      alpha[i] = it.a;
    }
    mesh.count = n;
    for (let i = 0; i < nsh; i++) {
      const o = i * 3, s = this._sh[o + 2];
      this._shP.set(this._sh[o], 0.035, -this._sh[o + 1]); this._shS.set(s * this.aspect * 1.05, 1, s * 0.62);
      this._shM.compose(this._shP, this._shQ, this._shS); this.unitShadows.setMatrixAt(i, this._shM);
    }
    this.unitShadows.count = this.fade > 0 ? nsh : 0; this.unitShadows.instanceMatrix.needsUpdate = true;
    mesh.instanceMatrix.needsUpdate = true; mesh.instanceColor.needsUpdate = true; this.alphaAttr.needsUpdate = true;

    // badge + shadow
    const cnt = crowd.count, fr = crowd.formationRadius();
    const cx = cnt > 0 ? sumX / cnt : 0, cz = cnt > 0 ? sumZ / cnt : 0;
    let maxFront = 0; for (const u of crowd.units) if (u.oz > maxFront) maxFront = u.oz;
    this.badge.visible = cnt > 0 && !this.hidden && g.state !== 'Win';
    if (cnt > 0) {
      // during the fight the number follows the units that actually reach the apple (they lunge 0.1-0.4 s after the tick)
      if (g.state === 'Fighting' || g.state === 'Finished') { this.shownCnt += (cnt - this.shownCnt) * Math.min(1, dt * 9); if (Math.abs(cnt - this.shownCnt) < 0.5) this.shownCnt = cnt; } else this.shownCnt = cnt;
      const txt = String(Math.round(this.shownCnt));
      if (txt !== this.badgeText) { this.labels.setSpriteTexture(this.badge, this.labels.badge(txt, C.navy), 0.62); this.badgeText = txt; this.badgeBase = { x: this.badge.scale.x, y: this.badge.scale.y }; }
      if (!this.badgeBase) this.badgeBase = { x: this.badge.scale.x, y: this.badge.scale.y };
      // punch: the number pops bigger for a moment when it changes
      let bp = 1; const J = GameConfig.juice;
      if (this.badgePunch < J.badgePunchTime) { this.badgePunch += dt; bp = 1 + J.badgePunch * Math.sin(Math.PI * Math.min(1, this.badgePunch / J.badgePunchTime)); }
      this.badge.scale.set(this.badgeBase.x * bp, this.badgeBase.y * bp, 1);
      setThree(this.badge, g.x + cx, level.heightAt(g.z) + size * 1.05 + 0.55, g.z + Math.max(Math.min(fr * 0.55, 3), maxFront + size * 0.2)); // sits on top of the crowd (behind its centre)
    }
    const reach = Math.min(fr, 4); // the pack is long: no shadow while any part of it is over a gap
    this.shadow.visible = cnt > 0 && !this.hidden && !level.gaps.some((gp) => g.z + reach > gp.zStart - 1 && g.z - reach < gp.zEnd + 1);
    const sw = (fr * 2 + size) * sq * 1.15;
    this.shadow.scale.set(sw, sw * 0.8, 1);
    setThree(this.shadow, g.x + cx, level.heightAt(g.z) + 0.02, g.z + cz);
  }
}
