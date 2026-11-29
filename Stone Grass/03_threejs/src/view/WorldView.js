// WorldView: everything 3D in the scene. READ-ONLY on gameplay state (game, level) + bus events. Unity: WorldView MonoBehaviour
// (+ GrassField with GPU instancing, MowerView, TowerView, FlyingBlocksView). Update order each frame: see main.js.
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

const C = GameConfig.colors, J = GameConfig.juice;
const col = (hex) => new THREE.Color(hex);

function hash(i) { let h = Math.imul(i + 1, 0x9E3779B1); h ^= h >>> 15; h = Math.imul(h, 0x85EBCA6B); h ^= h >>> 13; return (h >>> 0) / 4294967296; }

// Copy of the geometry, re-centred on x/z and lifted so that min y = 0 (optionally keep raw origin).
function grounded(geom, { center = true } = {}) {
  const g = geom.clone(); g.computeBoundingBox();
  const b = g.boundingBox;
  if (center) g.translate(-(b.min.x + b.max.x) / 2, -b.min.y, -(b.min.z + b.max.z) / 2);
  return g;
}

// Remaps near-grey vertex colours to flat colours (GLBs carry no real colour, spec §1 colours come from the video).
function recolored(geom, rules) {
  const g = geom.clone(), a = g.attributes.color, n = a.count, out = new Float32Array(n * 3), c = new THREE.Color();
  for (let i = 0; i < n; i++) {
    const r = a.getX(i), gg = a.getY(i), b = a.getZ(i);
    let done = false;
    for (const rule of rules) if (rule.test(r, gg, b)) { c.set(rule.to); out[i * 3] = c.r; out[i * 3 + 1] = c.g; out[i * 3 + 2] = c.b; done = true; break; }
    if (!done) { out[i * 3] = r; out[i * 3 + 1] = gg; out[i * 3 + 2] = b; }
  }
  g.setAttribute('color', new THREE.BufferAttribute(out, 3));
  return g;
}
const isGrey = (r, g, b) => Math.abs(r - g) < 0.09 && Math.abs(g - b) < 0.13;
const RECOLOR = {
  mower: [{ test: (r, g, b) => isGrey(r, g, b) && r > 0.6 && r < 0.85, to: C.mowerBody },
          { test: (r, g, b) => r > 0.88 && g > 0.8 && b > 0.7, to: C.mowerNose }],
  bridge: [{ test: (r, g, b) => r > 0.55, to: C.bridge }, { test: (r, g, b) => r <= 0.55, to: '#5a3a1c' }],
  trolley: [{ test: (r, g, b) => isGrey(r, g, b) || b > r, to: C.trolley }],
};

function blockTexture(fill) {
  const c = document.createElement('canvas'); c.width = c.height = 64;
  const g = c.getContext('2d'); g.fillStyle = '#0a0a0a'; g.fillRect(0, 0, 64, 64); g.fillStyle = fill; g.fillRect(5, 5, 54, 54);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}

function padTexture(w, h) {
  const c = document.createElement('canvas'); c.width = 256; c.height = Math.round(256 * h / w);
  const g = c.getContext('2d'); g.fillStyle = C.sellPad; g.fillRect(0, 0, c.width, c.height);
  g.strokeStyle = C.sellEdge; g.lineWidth = 10; g.strokeRect(5, 5, c.width - 10, c.height - 10);
  g.save(); g.translate(c.width / 2, c.height / 2); g.rotate(-Math.PI / 2); g.fillStyle = '#fff'; g.font = 'bold 120px sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText('SELL', 0, 6); g.restore();
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}

function roadTexture() {
  const c = document.createElement('canvas'); c.width = 256; c.height = 256; const g = c.getContext('2d');
  g.fillStyle = C.road; g.fillRect(0, 0, 256, 256); g.fillStyle = C.roadDark;
  for (let i = 0; i < 18; i++) { g.globalAlpha = 0.25; g.fillRect((hash(i) * 240) | 0, 0, 8 + hash(i + 50) * 14, 256); }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(3, 3); return t;
}

export class WorldView {
  constructor({ stage, assets, level, bus }) {
    this.stage = stage; this.assets = assets; this.level = level; this.bus = bus;
    this.scene = stage.scene; this.t = 0; this.readIdx = 0; this.sellSeq = 0;
    const d = level.data, s = this.scene;
    this._tmp = new THREE.Vector3(); this._tmp2 = new THREE.Vector3(); this._m = new THREE.Matrix4(); this._q = new THREE.Quaternion(); this._e = new THREE.Euler(); this._one = new THREE.Vector3(1, 1, 1);

    s.add(new THREE.HemisphereLight(0xffffff, 0x6a7a55, 1.55));
    const sun = new THREE.DirectionalLight(0xffffff, 1.5); sun.position.set(-6, 14, -4); s.add(sun);

    this._buildGround(d);
    this._buildProps(d);
    this._buildGrass(d);
    this._buildMower(d);
    this._buildTower(d);
    this._buildSellCubes(d);
    this._buildChevrons(d);

    bus.on('reset', () => this._resetGrass());
    bus.on('sell:blocks', (e) => this._onSellBlocks(e));
  }

  _lambert(key, extra = {}) {
    const m = this.assets.mesh(key);
    return new THREE.MeshLambertMaterial({ vertexColors: m.hasColor, ...extra });
  }
  _geom(key) { const m = this.assets.mesh(key); return RECOLOR[key] && m.hasColor ? recolored(m.geometry, RECOLOR[key]) : m.geometry; }

  _plane(w, h, color, x, y, z, map = null) {
    const mesh = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshLambertMaterial({ color: map ? 0xffffff : col(color), map }));
    mesh.rotation.x = -Math.PI / 2; setThree(mesh, x, y, z); this.scene.add(mesh); return mesh;
  }

  _buildGround(d) {
    const lot = d.lot, w = d.water, f = d.field;
    this._plane(400, 400, C.wheat, 0, -0.05, 20);                                                        // E13 distant wheat
    this._plane(lot.xMax - lot.xMin, lot.zMax - lot.zMin, C.road, (lot.xMin + lot.xMax) / 2, 0, (lot.zMin + lot.zMax) / 2, roadTexture()); // E16
    const water = this._plane(120, w.zMax - w.zMin, C.water, 0, -0.02, (w.zMin + w.zMax) / 2);           // E15 water
    water.material = new THREE.MeshBasicMaterial({ color: col(C.water) });
    this._plane(f.cols * f.cell, f.rows * f.cell, C.fieldGround, f.x0 + f.cols * f.cell / 2, 0.005, f.z0 + f.rows * f.cell / 2); // field soil
    const p = d.sellPad, pw = p.xMax - p.xMin, ph = p.zMax - p.zMin;                                     // E17
    const pad = this._plane(pw, ph, C.sellPad, (p.xMin + p.xMax) / 2, 0.03, (p.zMin + p.zMax) / 2, padTexture(pw, ph));
    pad.material = new THREE.MeshBasicMaterial({ map: pad.material.map });
    // bridge (E15) and factory (E18)
    const bg = grounded(this._geom('bridge'));
    const bridge = new THREE.Mesh(bg, this._lambert('bridge')); bridge.scale.setScalar(d.bridge.scale);
    setThree(bridge, d.bridge.x, -0.2, d.bridge.z); this.scene.add(bridge);
    const fg = grounded(this.assets.mesh('factory').geometry);
    const factory = new THREE.Mesh(fg, new THREE.MeshLambertMaterial({ color: col(C.factory) })); factory.scale.setScalar(d.factory.scale);
    setThree(factory, d.factory.x, 0, d.factory.z); factory.rotation.y = d.factory.yawDeg * Math.PI / 180; this.scene.add(factory);
  }

  _buildProps(d) {
    const mk = (key, scale, x, z, ry) => {
      const m = new THREE.Mesh(this._geom(key), this._lambert(key)); m.scale.setScalar(scale); setThree(m, x, 0, z); m.rotation.y = ry; this.scene.add(m);
    };
    d.barrels.forEach((b, i) => mk('barrel', 1, b.x, b.z, hash(i) * 6));                                  // E25
    d.plants.forEach((p, i) => mk(p.type, 0.5, p.x, p.z, hash(i + 9) * 6));                               // E24
  }

  _buildGrass(d) {
    const f = d.field; this.f = this.level.field; const n = f.cols * f.rows;
    const gm = this.assets.mesh('grassBlade').geometry;
    this.blades = new THREE.InstancedMesh(gm, new THREE.MeshBasicMaterial({ color: 0xffffff }), n * 2); // 2 blades per cell
    this.stubble = new THREE.InstancedMesh(new THREE.PlaneGeometry(f.cell, f.cell).rotateX(-Math.PI / 2), new THREE.MeshLambertMaterial({ color: 0xffffff }), n);
    this.blades.frustumCulled = false; this.stubble.frustumCulled = false;
    this.zeroM = new THREE.Matrix4().makeScale(0, 0, 0);
    const a = col(C.grassTall), b = col(C.grassTallB);
    for (let i = 0; i < n * 2; i++) this.blades.setColorAt(i, hash(i + 3) < 0.5 ? a : b);
    this.stubbleColors = [col(C.cutLight), col(C.cutDark)];
    for (let i = 0; i < n; i++) this.stubble.setColorAt(i, this.stubbleColors[((Math.floor(i / f.cols) >> 1) & 1)]);
    this.scene.add(this.blades, this.stubble);
    this._resetGrass();
  }

  _resetGrass() {
    const f = this.level.data.field, n = f.cols * f.rows, m = this._m, q = this._q, e = this._e, sc = this._tmp, pos = this._tmp2;
    for (let i = 0; i < n; i++) {
      const col_ = i % f.cols, row = (i / f.cols) | 0;
      for (let k = 0; k < 2; k++) {
        const idx = i * 2 + k, h1 = hash(idx), h2 = hash(idx + 7), h3 = hash(idx + 13);
        const cx = f.x0 + (col_ + 0.5) * f.cell + (h1 - 0.5) * f.cell * 0.8, cz = f.z0 + (row + 0.5) * f.cell + (h2 - 0.5) * f.cell * 0.8;
        e.set(0, h3 * 6.28, 0); q.setFromEuler(e); pos.set(cx, 0, -cz); sc.set(3.2, 0.7 + h3 * 0.5, 3.2);
        this.blades.setMatrixAt(idx, m.compose(pos, q, sc));
      }
      this.stubble.setMatrixAt(i, this.zeroM);
    }
    this.blades.instanceMatrix.needsUpdate = true; this.stubble.instanceMatrix.needsUpdate = true;
    this.blades.instanceColor.needsUpdate = true; this.stubble.instanceColor.needsUpdate = true;
    this.readIdx = 0;
  }

  _syncGrass() {
    const f = this.f, fd = this.level.data.field;
    if (this.readIdx === f.cutCount) return;
    const m = this._m, q = this._q, sc = this._one, pos = this._tmp2; q.identity();
    for (; this.readIdx < f.cutCount; this.readIdx++) {
      const i = f.cutLog[this.readIdx], col_ = i % fd.cols, row = (i / fd.cols) | 0;
      this.blades.setMatrixAt(i * 2, this.zeroM); this.blades.setMatrixAt(i * 2 + 1, this.zeroM);
      pos.set(f.cellX(col_), 0.02, -f.cellZ(row)); this.stubble.setMatrixAt(i, m.compose(pos, q, sc));
    }
    this.blades.instanceMatrix.needsUpdate = true; this.stubble.instanceMatrix.needsUpdate = true;
  }

  _buildMower(d) {
    const sawMat = this._lambert('saw1');
    this.mower = new THREE.Group(); this.scene.add(this.mower);
    const body = new THREE.Mesh(grounded(this._geom('mower')), this._lambert('mower')); body.scale.setScalar(0.5); body.rotation.y = J.mowerModelYaw;
    this.mower.add(body);
    this.saws = [];
    for (let i = 0; i < 3; i++) {                                     // E11 / E11b: one disc per saw; the model changes with the saw count
      const g = new THREE.Group(), mesh = new THREE.Mesh(grounded(this._geom('saw1')), sawMat); mesh.scale.setScalar(0.33); g.add(mesh);
      const hex = new THREE.Mesh(new THREE.CylinderGeometry(0.16, 0.16, 0.06, 6), new THREE.MeshLambertMaterial({ color: 0xd22020 })); hex.position.y = 0.09; g.add(hex); // red hex hub (E11), GAP: code
      this.mower.add(g); this.saws.push({ g, mesh });
    }
    this.sawMats = [this._lambert('saw1'), this._lambert('saw2'), this._lambert('saw3')];
    this.sawGeoms = [grounded(this._geom('saw1')), grounded(this._geom('saw2')), grounded(this._geom('saw3'))];
    this.trolley = new THREE.Group(); this.scene.add(this.trolley);
    const tg = this._geom('trolley'); const tm = new THREE.Mesh(tg, this._lambert('trolley')); tm.scale.setScalar(0.5); tm.position.y = 0.155; this.trolley.add(tm);
    this.wheels = [];
    for (const sx of [-1, 1]) for (const z of [-0.45, 0.55]) {
      const w = new THREE.Mesh(this.assets.mesh('trolleyWheel').geometry, this._lambert('trolleyWheel')); w.scale.setScalar(0.5);
      w.position.set(sx * 0.4, 0.155, z * 0.5 + 0.05); if (sx < 0) w.rotation.y = Math.PI; this.trolley.add(w); this.wheels.push(w);
    }
    this.wheelSpin = 0;
  }

  _buildTower() {
    this.bw = 0.26; this.bl = 0.3; this.bh = 0.2; this.cols = 3; this.rows = 3;
    this.texG = blockTexture(C.towerGreen); this.texR = blockTexture(C.towerRed);
    this.matG = new THREE.MeshLambertMaterial({ map: this.texG }); this.matR = new THREE.MeshLambertMaterial({ map: this.texR });
    const box = new THREE.BoxGeometry(this.bw, this.bh, this.bl);
    const max = GameConfig.gauge.max;
    this.tower = new THREE.InstancedMesh(box, this.matG, max); this.tower.frustumCulled = false;
    const per = this.cols * this.rows, m = new THREE.Matrix4();
    this.towerBaseY = 0.62; this.towerLocal = [];
    for (let i = 0; i < max; i++) {
      const layer = (i / per) | 0, r = i % per;
      const lx = ((r % this.cols) - (this.cols - 1) / 2) * this.bw, lz = (Math.floor(r / this.cols) - (this.rows - 1) / 2) * this.bl + 0.05, ly = this.towerBaseY + this.bh * (layer + 0.5);
      this.towerLocal.push([lx, ly, lz]); this.tower.setMatrixAt(i, m.makeTranslation(lx, ly, lz));
    }
    this.tower.count = 0; this.trolley.add(this.tower);
    this.flyBlocks = new THREE.InstancedMesh(box, this.matG, GameConfig.gauge.poolSize); this.flyBlocks.frustumCulled = false; this.flyBlocks.count = 0; this.scene.add(this.flyBlocks);
  }

  _buildSellCubes(d) {
    this.sellPool = []; const n = 48; this.sellMesh = new THREE.InstancedMesh(new THREE.BoxGeometry(this.bw, this.bh, this.bl), this.matG, n); this.sellMesh.frustumCulled = false; this.sellMesh.count = 0; this.scene.add(this.sellMesh);
    for (let i = 0; i < n; i++) this.sellPool.push({ on: false, t: 0, sx: 0, sy: 0, sz: 0, spin: 0 });
    this.funnel = d.factory.funnel;
  }

  // FX-04: view-only blocks leaving the tower top for the funnel (the tower itself already shrank with the gauge)
  _onSellBlocks(e) {
    const k = Math.min(e.n, 4);
    this.trolley.updateMatrixWorld(true);
    for (let j = 0; j < k; j++) {
      let p = null; for (const q of this.sellPool) if (!q.on) { p = q; break; }
      if (!p) return;
      const idx = Math.max(0, e.count + j), loc = this.towerLocal[Math.min(idx, this.towerLocal.length - 1)];
      this._tmp.set(loc[0], loc[1], loc[2]); this.trolley.localToWorld(this._tmp);
      p.on = true; p.t = 0; p.sx = this._tmp.x; p.sy = this._tmp.y; p.sz = this._tmp.z; p.spin = hash(this.sellSeq++) * 6;
    }
  }

  _buildChevrons(d) {
    const mk = (key, n, color) => {
      const arr = [];
      for (let i = 0; i < n; i++) {
        const m = new THREE.Mesh(new THREE.PlaneGeometry(1.2, 0.8), new THREE.MeshBasicMaterial({ map: this.assets.texture(key), transparent: true, depthWrite: false }));
        m.rotation.order = 'YXZ'; m.visible = false; this.scene.add(m); arr.push(m);
      }
      return arr;
    };
    this.pathChev = mk('arrowWhite', J.chevronCount);   // E22
    this.tutChev = mk('arrowGreen', 3);                  // E21 on the planks
    this.tutChev.forEach((m, i) => { setThree(m, d.bridge.x, 0.25, d.bridge.z - 1.6 + i * 1.5); m.rotation.set(-Math.PI / 2, 0, Math.PI); });
  }

  update(dt, game) {
    this.t += dt;
    this._syncGrass();
    const yaw = -game.heading;
    // mower + saws
    setThree(this.mower, game.x, 0, game.z); this.mower.rotation.y = yaw;
    const n = game.sawCount, lat = GameConfig.saws.lateral[n];
    this.saws.forEach((s, i) => {
      s.g.visible = i < n;
      if (i < n) {
        s.g.position.set(lat[i], 0.2, -GameConfig.saws.forward); s.mesh.rotation.y += GameConfig.saws.spinSpeed * dt * (i % 2 ? -1 : 1);
        s.mesh.geometry = this.sawGeoms[n - 1]; s.mesh.material = this.sawMats[n - 1];
      }
    });
    // trolley, rigid behind the mower
    const back = this.level.trolleyBack, sx = Math.sin(game.heading), cz = Math.cos(game.heading);
    setThree(this.trolley, game.x - sx * back, 0, game.z - cz * back); this.trolley.rotation.y = yaw;
    this.wheelSpin += game.speed * dt / 0.15; for (const w of this.wheels) w.rotation.x = this.wheelSpin;
    this.trolley.updateMatrixWorld(true);
    // tower (E10 / E10b): count = gauge; red <-> dark green flicker while full (FEEL-03)
    this.tower.count = game.gauge;
    const flick = game.full && Math.floor(this.t / J.fullFlash * 1.0 + 0.0) % 2 === 0;
    const mat = flick ? this.matR : this.matG; this.tower.material = mat;
    this._flying(game); this._sellFlight(dt); this._chevrons(game);
  }

  // FX-02 / FEEL-02: parabola from the saw to the next free slot of the tower, tumbling
  _flying(game) {
    let k = 0; const m = this._m, q = this._q, e = this._e, p = this._tmp, one = this._one;
    for (const c of game.flying) {
      if (!c.active) continue;
      const u = Math.min(1, c.t), ea = 1 - (1 - u) * (1 - u);
      const loc = this.towerLocal[Math.min(c.slot, this.towerLocal.length - 1)];
      this._tmp2.set(loc[0], loc[1], loc[2]); this.trolley.localToWorld(this._tmp2);
      p.set(c.sx + (this._tmp2.x - c.sx) * ea, 0.5 + (this._tmp2.y - 0.5) * ea + Math.sin(Math.PI * ea) * J.cubeArc, -c.sz + (this._tmp2.z + c.sz) * ea);
      e.set(this.t * J.cubeTumble + k, this.t * J.cubeTumble * 0.7, 0); q.setFromEuler(e);
      this.flyBlocks.setMatrixAt(k++, m.compose(p, q, one));
    }
    this.flyBlocks.count = k; this.flyBlocks.instanceMatrix.needsUpdate = true;
  }

  _sellFlight(dt) {
    let k = 0; const m = this._m, q = this._q, e = this._e, p = this._tmp, one = this._one, f = this.funnel;
    for (const s of this.sellPool) {
      if (!s.on) continue;
      s.t += dt / J.sellFlight; if (s.t >= 1) { s.on = false; continue; }
      const ea = s.t * (2 - s.t);
      p.set(s.sx + (f.x - s.sx) * ea, s.sy + (f.y - s.sy) * ea + Math.sin(Math.PI * ea) * 1.2, s.sz + (-f.z - s.sz) * ea);
      e.set(s.spin + this.t * 8, s.spin, 0); q.setFromEuler(e);
      this.sellMesh.setMatrixAt(k++, m.compose(p, q, one));
    }
    this.sellMesh.count = k; this.sellMesh.instanceMatrix.needsUpdate = true;
  }

  // E22 chevrons toward the pad when full (blink), E21 tutorial chevrons while idle
  _chevrons(game) {
    const show = game.full && game.state === 'Mowing', blink = (Math.floor(this.t / J.chevronBlink) & 1) === 0;
    const dx = this.level.padCenterX - game.x, dz = this.level.padCenterZ - game.z, len = Math.sqrt(dx * dx + dz * dz) || 1;
    const ux = dx / len, uz = dz / len, psi = Math.atan2(ux, uz);
    this.pathChev.forEach((m, i) => {
      const dist = 3 + i * 1.5;
      m.visible = show && dist < len - 1;
      if (m.visible) { setThree(m, game.x + ux * dist, 0.06, game.z + uz * dist); m.rotation.set(-Math.PI / 2, -psi, Math.PI); m.material.opacity = blink ? 1 : 0.35; } // the arrow sprites point DOWN in the PNG, hence the half turn
    });
    const idle = game.state === 'Idle'; this.tutChev.forEach((m, i) => { m.visible = idle; m.material.opacity = 0.5 + 0.5 * Math.sin(this.t * 4 - i); });
  }
}
