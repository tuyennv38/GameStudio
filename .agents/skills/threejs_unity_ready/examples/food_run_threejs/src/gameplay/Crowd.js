// Crowd: the group of burger units. Pure logic (no rendering).
// Unity: CrowdModel (plain C# class) + CrowdView (MonoBehaviour pooling SpriteRenderers).
// Unit offsets are relative to the group centre, in gameplay space (x right, z forward).

const GOLDEN = 2.39996323;

// Hex-packed lattice (rows staggered by half a unit) sorted from the centre outwards, in units of one unit size;
// unit i takes lattice[i]. Shape measured on the video (39 units: ~6 units wide, ~4.4 deep on screen, ~5 rows):
// rows are rowDz apart and the pack is stretched along z by depthStretch so it reads as a round blob from the camera.
const LATTICES = new Map();
function latticeFor(cfg) {
  const key = cfg.rowDz + '/' + cfg.depthStretch;
  let pts = LATTICES.get(key);
  if (!pts) {
    pts = [];
    for (let r = -40; r <= 40; r++) for (let c = -32; c <= 32; c++) pts.push({ x: c + (Math.abs(r) % 2 ? 0.5 : 0), z: r * cfg.rowDz });
    const k = cfg.depthStretch;
    pts.sort((a, b) => a.x * a.x + (a.z / k) * (a.z / k) - (b.x * b.x + (b.z / k) * (b.z / k)) || a.x - b.x);
    LATTICES.set(key, pts);
  }
  return pts;
}

export class Crowd {
  // roadHalf: half width of the road. A big pack fills the lane edge to edge; units that do not fit sideways line up along z.
  // When the group is pushed against a wall the units that would stick out are squeezed to the wall and slide forward instead
  // (update(dt, groupX)): the crowd fans out towards the top of the screen. Infinity = no walls.
  constructor(cfg, rng = Math.random, sizeRule = {}, roadHalf = Infinity) {
    this.cfg = cfg;
    this.roadHalf = roadHalf;
    this._frN = -1; this._frVal = 0;
    this.sizeRule = sizeRule; // per level: units keep size `floor` instead of shrinking further; past `hold` units the pack keeps its width
    this.rng = rng;
    this.lattice = latticeFor(cfg);
    this.units = [];
    this._nextId = 1;
    this._push = 0;
  }
  get count() { return this.units.length; }

  unitSize(n = this.count) {
    const c = this.cfg;
    const { floor = c.unitSizeMin, hold = Infinity } = this.sizeRule;
    let s = Math.max(floor, c.unitSizeMax / (1 + c.unitSizeShrink * Math.sqrt(Math.max(0, n - 1))));
    if (n > hold) s = floor * Math.sqrt(hold / n); // big crowds: shrink only as much as needed to stay inside the road
    return Math.min(c.unitSizeMax, Math.max(c.unitSizeMin, s));
  }
  unitRadius() { return this.unitSize() * this.cfg.unitRadiusScale; }
  // radius of the whole formation
  formationRadius(n = this.count) {
    if (n === this._frN) return this._frVal;
    const p = this.lattice[this._nth(Math.max(1, n), this.unitSize(n))];
    this._frN = n; this._frVal = this.unitSize(n) * (Math.hypot(p.x, p.z) + 0.6);
    return this._frVal;
  }

  // widest slot centre allowed for units of this size: the whole lane minus the steering margin, the unit's own half width and a hair
  _limit(size) { return Math.max(0, this.roadHalf - this.cfg.wallMargin - size * 0.5); }

  // lattice index of the n-th point that fits inside the lane
  _nth(n, size) {
    const L = this._limit(size) / (size * this.cfg.packing), lat = this.lattice;
    let cnt = 0;
    for (let j = 0; j < lat.length; j++) if (Math.abs(lat[j].x) <= L && ++cnt === n) return j;
    return lat.length - 1;
  }

  slot(i, n) {
    const u = this.unitSize(n) * this.cfg.packing;
    if (i < this.lattice.length) return { x: this.lattice[i].x * u, z: this.lattice[i].z * u };
    const r = u * 0.62 * Math.sqrt(i), a = i * GOLDEN; // fallback for very large crowds
    return { x: r * Math.cos(a), z: r * Math.sin(a) * this.cfg.depthSquash };
  }

  // slots in lattice order, skipping the points wider than the lane: a big crowd fills the lane, then grows along z
  _relayout() {
    const n = this.units.length, lat = this.lattice;
    const size = this.unitSize(n), u = size * this.cfg.packing, L = this._limit(size) / u;
    let j = 0;
    for (let i = 0; i < n; i++) {
      while (j < lat.length && Math.abs(lat[j].x) > L) j++;
      const un = this.units[i];
      if (j < lat.length) { un.tx = lat[j].x * u; un.tz = lat[j].z * u; j++; }
      else { const s = this.slot(i, n); un.tx = s.x; un.tz = s.z; } // fallback for absurdly large crowds
    }
    this._frN = -1;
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
    else this._push = this.cfg.pushTime; // the whole pack is pushed outward quickly while the newcomers spill out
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

  update(dt, groupX = 0) {
    const kBase = 1 - Math.exp(-((this._push > 0 ? this.cfg.pushRate : this.cfg.easeRate)) * dt);
    if (this._push > 0) this._push -= dt;
    const kBloom = 1 - Math.exp(-this.cfg.bloomRate * dt);
    const xMax = Math.max(0, this.roadHalf - this.cfg.wallMargin - this.unitSize() * 0.5), spread = this.cfg.wallSpread;
    for (const u of this.units) {
      if (u.delay > 0) { u.delay -= dt; continue; }
      u.age += dt;
      const k = u.age < this.cfg.bloomTime ? kBloom : kBase; // newcomers spill out more slowly
      // wall squeeze: a slot that would end up past a wall is moved onto the wall and slid forward by the overshoot
      let ex = u.tx, ez = u.tz; const wx = groupX + ex;
      if (wx > xMax) { ez += (wx - xMax) * spread; ex = xMax - groupX; }
      else if (wx < -xMax) { ez += (-xMax - wx) * spread; ex = -xMax - groupX; }
      u.ox += (ex - u.ox) * k;
      u.oz += (ez - u.oz) * k;
    }
  }
}
