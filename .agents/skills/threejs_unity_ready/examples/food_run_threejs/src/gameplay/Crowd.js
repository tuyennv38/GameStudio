// Crowd: the group of burger units. Pure logic (no rendering).
// Unity: CrowdModel (plain C# class) + CrowdView (MonoBehaviour pooling SpriteRenderers).
// Unit offsets are relative to the group centre, in gameplay space (x right, z forward).

const GOLDEN = 2.39996323;

// Hex-packed lattice (rows staggered by half a unit, rows overlap in depth) sorted from the centre
// outwards, in units of one unit size. Looks like the tidy rows in the video; unit i takes lattice[i].
const ROW_DZ = 0.6;
const LATTICE = (() => {
  const pts = [];
  for (let r = -26; r <= 26; r++) for (let c = -30; c <= 30; c++) pts.push({ x: c + (Math.abs(r) % 2 ? 0.5 : 0), z: r * ROW_DZ });
  pts.sort((a, b) => a.x * a.x + a.z * a.z - (b.x * b.x + b.z * b.z) || a.x - b.x);
  return pts;
})();

export class Crowd {
  constructor(cfg, rng = Math.random) {
    this.cfg = cfg;
    this.rng = rng;
    this.units = [];
    this._nextId = 1;
  }
  get count() { return this.units.length; }

  unitSize(n = this.count) {
    const c = this.cfg;
    const s = c.unitSizeMax / (1 + c.unitSizeShrink * Math.sqrt(Math.max(0, n - 1)));
    return Math.min(c.unitSizeMax, Math.max(c.unitSizeMin, s));
  }
  unitRadius() { return this.unitSize() * this.cfg.unitRadiusScale; }
  // radius of the whole formation
  formationRadius(n = this.count) {
    const p = LATTICE[Math.min(Math.max(1, n), LATTICE.length) - 1];
    return this.unitSize(n) * (Math.hypot(p.x, p.z) + 0.6);
  }

  slot(i, n) {
    const u = this.unitSize(n) * this.cfg.packing;
    if (i < LATTICE.length) return { x: LATTICE[i].x * u, z: LATTICE[i].z * u };
    const r = u * 0.62 * Math.sqrt(i), a = i * GOLDEN; // fallback for very large crowds
    return { x: r * Math.cos(a), z: r * Math.sin(a) * this.cfg.depthSquash };
  }

  _relayout() {
    const n = this.units.length;
    for (let i = 0; i < n; i++) {
      const s = this.slot(i, n);
      this.units[i].tx = s.x; this.units[i].tz = s.z;
    }
  }

  // New units are born at the crowd centre and spill outwards to their slots (gate bloom effect).
  // Each newcomer has a tiny random delay so they pour out instead of moving as a block.
  add(n, { burst = true } = {}) {
    const ids = [];
    const first = this.units.length === 0;
    for (let k = 0; k < n; k++) {
      const id = this._nextId++;
      const jitter = 0.05;
      this.units.push({
        id, tx: 0, tz: 0,
        ox: burst && !first ? (this.rng() - 0.5) * jitter : 0,
        oz: burst && !first ? (this.rng() - 0.5) * jitter : 0,
        delay: burst && !first ? this.rng() * this.cfg.bloomStagger : 0,
        age: burst && !first ? 0 : 99,
      });
      ids.push(id);
    }
    this._relayout();
    if (!burst || first) for (const u of this.units) { u.ox = u.tx; u.oz = u.tz; }
    return ids;
  }

  // remove by id list, returns removed ids
  remove(ids) {
    const set = new Set(ids);
    const out = this.units.filter((u) => set.has(u.id)).map((u) => u.id);
    this.units = this.units.filter((u) => !set.has(u.id));
    this._relayout();
    return out;
  }

  update(dt) {
    const kBase = 1 - Math.exp(-this.cfg.easeRate * dt);
    const kBloom = 1 - Math.exp(-this.cfg.bloomRate * dt);
    for (const u of this.units) {
      if (u.delay > 0) { u.delay -= dt; continue; }
      u.age += dt;
      const k = u.age < this.cfg.bloomTime ? kBloom : kBase; // newcomers spill out more slowly
      u.ox += (u.tx - u.ox) * k;
      u.oz += (u.tz - u.oz) * k;
    }
  }
}
