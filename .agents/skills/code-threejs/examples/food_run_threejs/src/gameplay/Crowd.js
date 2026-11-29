// Crowd: the group of burger units. Pure logic (no rendering).
// Unity: CrowdModel (plain C# class) + CrowdView (MonoBehaviour pooling SpriteRenderers).
// Unit offsets are relative to the group centre, in gameplay space (x right, z forward).

const GOLDEN = 2.39996323;

// Hex-packed lattice (rows staggered by half a unit) sorted from the centre outwards, in units of one unit size;
// unit i takes lattice[i]. Shape measured on the video (39 units: ~6 units wide, ~4.4 deep on screen, ~5 rows):
// rows are rowDz apart and the pack is stretched along z by depthStretch so it reads as a round blob from the camera.
const LATTICES = new Map();
const slotKey = (r, xh) => (r + 400) * 1024 + (xh + 512);
function latticeFor(cfg) {
  const key = cfg.rowDz + '/' + cfg.depthStretch;
  let pts = LATTICES.get(key);
  if (!pts) {
    pts = [];
    for (let r = -600; r <= 600; r++) for (let c = -32; c <= 32; c++) pts.push({ x: c + (Math.abs(r) % 2 ? 0.5 : 0), z: r * cfg.rowDz, r });
    const k = cfg.depthStretch;
    pts.sort((a, b) => a.x * a.x + (a.z / k) * (a.z / k) - (b.x * b.x + (b.z / k) * (b.z / k)) || a.x - b.x);
    pts.map = new Map(); // (row, 2x) -> lattice index, for neighbour lookups
    for (let j = 0; j < pts.length; j++) pts.map.set(slotKey(pts[j].r, Math.round(pts[j].x * 2)), j);
    LATTICES.set(key, pts);
  }
  return pts;
}

const NEIGH = [[0, 2], [0, -2], [1, 1], [1, -1], [-1, 1], [-1, -1]]; // hex neighbours as (row, 2x) offsets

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
    // dough state (see GameConfig.crowd.dough): rho = plastic width ratio (1 = natural round blob), cx = lateral offset of the pack
    // against the group centre (the pack slides away from a wall the group is pushed into)
    this.rho = 1; this._rhoUsed = 1; this._rhoGoal = 1; this.cx = 0; this._cxPrev = 0; this._fast = 0;
    this.sizeT = 1; this._sizeSeen = -1; // size progress 0 (big) .. 1 (final size)
    this._dirty = false; this._gatherT = 0; this._gatherCap = 0; this._slow = 0; // pending close-up after hits
    this._gathering = false; this._stepT = 0; this._rank = new Int32Array(this.lattice.length).fill(-1); this._order = []; this._occ = new Int32Array(this.lattice.length);
    this._ext0 = 0; this._half = 0; this._u = 1; this._lastIdx = 0; this._L = Infinity;
  }
  get count() { return this.units.length; }
  // half the width of the pack across the road (outermost unit edge)
  get halfWidth() { return this._half + this.unitSize() * 0.5; }

  unitSize(n = this.count) {
    const c = this.cfg;
    const { floor = c.unitSizeMin, hold = Infinity } = this.sizeRule;
    if (c.fixedSize) { const t = this.sizeT, e = t * t * (3 - 2 * t); return Math.max(c.unitSizeMin, Math.min(c.unitSizeMax, c.unitSizeMax + (floor - c.unitSizeMax) * e)); } // set by GameController from the run progress
    let s = Math.max(floor, c.unitSizeMax / (1 + c.unitSizeShrink * Math.sqrt(Math.max(0, n - 1))));
    if (n > hold) s = floor * Math.sqrt(hold / n); // big crowds: shrink only as much as needed to stay inside the road
    return Math.min(c.unitSizeMax, Math.max(c.unitSizeMin, s));
  }
  unitRadius() { return this.unitSize() * this.cfg.unitRadiusScale; }
  // radius of the whole formation
  formationRadius(n = this.count) {
    if (n === this._frN) return this._frVal;
    const p = this.lattice[n === this.units.length && n > 0 ? this._lastIdx : this._nth(Math.max(1, n), this.unitSize(n))];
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

  // first n lattice points (centre outwards) with |x| <= L: { last index, widest |x|, how many were found }
  _select(n, L) {
    const lat = this.lattice; let cnt = 0, last = -1, maxX = 0;
    for (let j = 0; j < lat.length; j++) {
      const ax = Math.abs(lat[j].x);
      if (ax <= L) { cnt++; last = j; if (ax > maxX) maxX = ax; if (cnt === n) break; }
    }
    return { last, maxX, cnt };
  }

  // slots in lattice order, skipping the points outside the strip. The strip is the lane (a big crowd fills it, then grows along z),
  // narrowed by the dough squeeze: the same number of units in a narrower strip simply needs more rows, i.e. the pack gets longer.
  _relayout() {
    const n = this.units.length, lat = this.lattice;
    const size = this.unitSize(n), u = size * this.cfg.packing, Llane = this._limit(size) / u;
    const sel0 = this._select(n, Llane);
    this._ext0 = sel0.cnt === n ? sel0.maxX : Llane;    // natural half width (lattice units): what the pack would be without any squeeze
    // which lattice points the pack occupies, centre outwards. Round blob: the points nearest to the centre. Squeezed dough: the points
    // inside an ELLIPSE of the same area (x semi-axis x rho, z semi-axis / rho), so the outline stays smooth and rounded all the way round
    // (a column strip gave a boxy rectangle with sharp corners). The lane still clips it at the road edges.
    let chosen;
    if (this.rho >= 1 || this._ext0 <= 1) {
      chosen = []; for (let jj = 0; jj < lat.length && chosen.length < n; jj++) if (Math.abs(lat[jj].x) <= Llane) chosen.push(jj);
    } else {
      const k = this.cfg.depthStretch, ax = 1 / this.rho, bz = this.rho;
      const R2 = (n * this.cfg.rowDz) / (Math.PI * k);
      let cand = [];
      for (let f = 1.4; f < 400; f *= 1.6) {
        cand = []; const lim = R2 * f;
        for (let jj = 0; jj < lat.length; jj++) {
          const p = lat[jj]; if (Math.abs(p.x) > Llane) continue;
          const d = (p.x * ax) ** 2 + ((p.z / k) * bz) ** 2;
          if (d <= lim) cand.push({ j: jj, d });
        }
        if (cand.length >= n) break;
      }
      cand.sort((p, q) => p.d - q.d || lat[p.j].x - lat[q.j].x);
      chosen = cand.slice(0, n).map((c) => c.j);
    }
    let maxX = 0; for (const jj of chosen) { const ax2 = Math.abs(lat[jj].x); if (ax2 > maxX) maxX = ax2; }
    this._Llane = Llane; this._rhoUsed = this.rho; this._u = u; this._half = maxX * u; this._lastIdx = chosen.length ? chosen[chosen.length - 1] : 0;
    // 1) the slots of this layout; rank[j] = place of lattice point j in that order
    this._gathering = false;
    for (const q of this._order) this._rank[q] = -1;
    this._order.length = 0;
    const sx = new Float64Array(n), sz = new Float64Array(n), sj = new Int32Array(n);
    for (let i = 0; i < n; i++) {
      if (i < chosen.length) { const jj = chosen[i]; sx[i] = lat[jj].x * u; sz[i] = lat[jj].z * u; sj[i] = jj; this._rank[jj] = i; this._order.push(jj); }
      else { const sl = this.slot(i, n); sx[i] = sl.x; sz[i] = sl.z; sj[i] = -1; } // fallback for absurdly large crowds
    }
    // 2) head anchor: slide a long pack backwards so its front is at most headMax ahead of the group position
    const back0 = this._backShift(sz, n); if (back0 > 0) for (let i = 0; i < n; i++) sz[i] -= back0;
    // 3) hand the slots to the units by NEAREST FREE SLOT (outermost units choose first), so every unit moves as little as possible.
    //    (Array order made units fly between the head and the tail; row-major rank order made the first unit of a row wrap to the end
    //    of the previous row, i.e. cross the whole pack, whenever the row lengths changed.)
    this._assign(sx, sz, sj, n);
    this._back = back0;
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
    if (burst && !first) { this.rho = 1; this._rhoGoal = 1; } // a gate kneads the dough back into a round blob
    this._dirty = false;
    this._relayout();
    if (!burst || first) for (const u of this.units) { u.ox = u.tx + this.cx; u.oz = u.tz; }
    else this._push = this.cfg.pushTime; // the whole pack is pushed outward quickly while the newcomers spill out
    return ids;
  }

  // remove by id list, returns removed ids
  // close: true = the pack closes up at once (boss fight / barriers: the units behind must step up to the front so the attackers
  // always come from the head, in view); false = leave holes and gather later (saws, falls)
  remove(ids, { close = false } = {}) {
    const set = new Set(ids);
    const out = this.units.filter((u) => set.has(u.id)).map((u) => u.id);
    this.units = this.units.filter((u) => !set.has(u.id));
    if (out.length && close) { this._dirty = false; this._relayout(); this._slow = 0; this._fast = 0.35; }
    else if (out.length) {
      // leave the hole: the survivors keep their slots, the pack closes up later (see update)
      this._gatherT = this._dirty ? Math.min(this.cfg.gatherDelay, this._gatherCap) : this.cfg.gatherDelay;
      if (!this._dirty) this._gatherCap = this.cfg.gatherMax;
      this._dirty = true; this._gathering = false; this._frN = -1;
    }
    return out;
  }

  // Slots -> units. Rows are filled in order front to back from the units sorted by their z (rank transport along z: nobody has to cross
  // the pack lengthways), and INSIDE a row the units are matched to the slots by x. The second step matters: the units given to one row
  // are a run of the z-sorted list (e.g. the right end of one old row plus the left end of the next), and matching them in list order
  // would send the right-hand units to the left slots, i.e. across the whole pack, every time the row lengths change.
  _assign(sx, sz, sj, n) {
    const units = this.units, rowStep = Math.max(0.05, this.cfg.rowDz * this._u * 0.5);
    const so = new Array(n); for (let i = 0; i < n; i++) so[i] = i;
    so.sort((p, q) => sz[q] - sz[p] || sx[p] - sx[q]);                       // slots: rows front to back, left to right
    const uo = units.slice().sort((p, q) => Math.round(q.oz / rowStep) - Math.round(p.oz / rowStep) || p.ox - q.ox);
    let i = 0;
    while (i < n) {
      let j = i; const z0 = sz[so[i]]; while (j < n && Math.abs(sz[so[j]] - z0) < 1e-6) j++;   // slots so[i..j) are one row
      const run = uo.slice(i, j).sort((p, q) => p.ox - q.ox);                  // the units for this row, left to right
      for (let k = 0; k < run.length; k++) { const un = run[k], q = so[i + k]; un.tx = sx[q]; un.tz = sz[q]; un.slot = sj[q]; }
      i = j;
    }
  }

  _backShift(sz, n) {
    const hm = this.cfg.headMax;
    if (hm === undefined || n <= 0) return 0;
    let front = -Infinity; for (let i = 0; i < n; i++) if (sz[i] > front) front = sz[i];
    return Math.max(0, front - hm);
  }

  // One step of the local close-up. Holes = free slots among the first n slots of the layout. Each hole pulls in its OUTERMOST occupied
  // neighbour (the unit moves one slot), so the hole moves to the rim and vanishes; units far from the hole stay where they are.
  // A hole with no occupied neighbour farther out is filled by the nearest unit that sits outside the target shape.
  _compactStep() {
    const n = this.units.length, lat = this.lattice, rank = this._rank, order = this._order, occ = this._occ, map = lat.map, units = this.units;
    if (!n) { this._gathering = false; return; }
    for (const q of order) occ[q] = 0;
    for (let i = 0; i < n; i++) { const sl = units[i].slot; if (sl >= 0) occ[sl] = i + 1; }
    const lim = Math.min(n, order.length), holes = [];
    for (let k = 0; k < lim; k++) if (!occ[order[k]]) holes.push(order[k]);
    if (!holes.length) { this._gathering = false; this._refreshTargets(); return; }
    const stuck = []; let moved = 0;
    for (const h of holes) {
      const p = lat[h], xh = Math.round(p.x * 2);
      let best = -1, bestRank = rank[h];
      for (const [dr, dx] of NEIGH) {
        const nj = map.get(slotKey(p.r + dr, xh + dx));
        if (nj !== undefined && occ[nj] && rank[nj] > bestRank) { best = nj; bestRank = rank[nj]; }
      }
      if (best >= 0) { const ui = occ[best] - 1; units[ui].slot = h; occ[h] = ui + 1; occ[best] = 0; moved++; } else stuck.push(h);
    }
    // a hole whose outer neighbours are holes too just waits for the next step. When nothing can move any more, what is left are notches
    // at the rim: the pack is closed up (we do NOT pull units across the pack to make the outline round again; that looked like a reshuffle)
    if (moved === 0) this._gathering = false;
    this._refreshTargets();
  }

  // targets of every unit from its slot (after the close-up moved some units); the head anchor is re-applied to the occupied slots
  _refreshTargets() {
    const u = this._u, lat = this.lattice, units = this.units; let front = -Infinity, maxX = 0;
    for (const un of units) if (un.slot >= 0) { const z = lat[un.slot].z * u; if (z > front) front = z; }
    const hm = this.cfg.headMax, back = hm !== undefined && Number.isFinite(front) ? Math.max(0, front - hm) : 0;
    for (const un of units) if (un.slot >= 0) { const q = lat[un.slot]; un.tx = q.x * u; un.tz = q.z * u - back; if (Math.abs(un.tx) > maxX) maxX = Math.abs(un.tx); }
    this._half = maxX; this._frN = -1;
  }

  // Dough: called every frame with the group centre x. If the group is pushed into a wall deeper than the dead zone, the pack is
  // squeezed (rho only ever goes down, so the new shape stays when the group leaves the wall) and slid away from the wall so it
  // never sticks out of the road. Returns true while the pack is pressed against a wall.
  _knead(dt, gx, xMax) {
    const D = this.cfg.dough, u = this._u;
    if (!(D && Number.isFinite(xMax)) || this.units.length < 2) { this.cx = 0; return false; }
    const H0 = this._ext0 * u;                                  // natural half width (distance of the outermost slot centre)
    if (this.rho > D.minWidth && this._ext0 > 1) {
      const e0 = Math.abs(gx) + H0 - xMax;                      // how far the natural pack would stick out
      const over = e0 - D.deadzone * 2 * H0;
      if (over > 0) this._rhoGoal = Math.min(this._rhoGoal, Math.max(D.minWidth, 1 - over / (2 * H0)));
    }
    // the squeeze itself is gradual (squeezeRate per second): the pack flows into its new shape over a few tenths of a second instead of
    // snapping, so the units are never thrown across the pack in a single frame
    if (this.rho > this._rhoGoal + 1e-4) {
      this.rho = Math.max(this._rhoGoal, this.rho - D.squeezeRate * dt);
      if (Math.abs(this.rho - this._rhoUsed) >= 0.04 || this.rho <= this._rhoGoal + 1e-4) this._relayout(); // re-lay out in small shape steps (the units flow gradually)
    }
    const H = this._half;                                       // realised half width after the squeeze
    const cLo = -xMax - gx + H, cHi = xMax - gx - H;            // the pack must stay between the walls
    if (cLo > cHi) { this.cx = 0; return false; }
    const want = Math.max(cLo, Math.min(cHi, 0));
    const pressed = want !== 0;
    this.cx = Math.max(cLo, Math.min(cHi, this.cx));            // hard limit: never past a wall
    this.cx += (want - this.cx) * (1 - Math.exp(-D.relaxRate * dt));
    return pressed;
  }

  // 0 = start (biggest), 1 = final size. Relayout while the size is changing so the slots follow the units' size.
  setSizeProgress(t) {
    t = Math.max(0, Math.min(1, t));
    if (t === this.sizeT) return;
    this.sizeT = t;
    if (Math.abs(this.unitSize() - this._sizeSeen) > 0.004) { this._sizeSeen = this.unitSize(); this._relayout(); }
  }

  update(dt, groupX = 0) {
    const size = this.unitSize();
    const xMax = Math.max(0, this.roadHalf - this.cfg.wallMargin - size * 0.5);
    const pressed = this._knead(dt, groupX, xMax);
    if (this._dirty) {                       // holes from hits: wait, then close up slowly
      this._gatherCap -= dt; this._gatherT = Math.min(this._gatherT, Math.max(0, this._gatherCap));
      this._gatherT -= dt;
      if (this._gatherT <= 0) { this._dirty = false; this._gathering = true; this._stepT = 0; }
    }
    if (this._gathering) {                   // local close-up: holes travel outwards one slot per step
      this._stepT -= dt;
      if (this._stepT <= 0) { this._stepT = this.cfg.gatherStep; this._compactStep(); this._slow = 0.3; }
    } else if (this._slow > 0) this._slow -= dt;
    const slow = this._slow > 0 && !this._dirty;
    if (this._fast > 0) this._fast -= dt;
    const rate = this._push > 0 ? this.cfg.pushRate : this._fast > 0 ? this.cfg.closeRate : pressed && this.cfg.dough ? this.cfg.dough.pressRate : slow ? this.cfg.gatherRate : this.cfg.easeRate;
    const kBase = 1 - Math.exp(-rate * dt);
    if (this._push > 0) this._push -= dt;
    const kBloom = 1 - Math.exp(-this.cfg.bloomRate * dt);
    // the pack slides away from a wall as ONE body: when cx changes every unit moves by the same amount at once (only the small leftover
    // is eased), so units never lag behind the shift, pile up on the wall line and then spread out again
    const dcx = this.cx - this._cxPrev; this._cxPrev = this.cx;
    if (dcx !== 0) for (const u of this.units) u.ox += dcx;
    const lo = -xMax - groupX, hi = xMax - groupX; // allowed ox range (world x inside the walls)
    for (const u of this.units) {
      if (u.delay > 0) { u.delay -= dt; continue; }
      u.age += dt;
      const k = u.age < this.cfg.bloomTime ? kBloom : kBase; // newcomers spill out more slowly
      let ex = u.tx + this.cx;
      if (ex > hi) ex = hi; else if (ex < lo) ex = lo;
      u.ox += (ex - u.ox) * k;
      u.oz += (u.tz - u.oz) * k;
      if (u.ox > hi) u.ox = hi; else if (u.ox < lo) u.ox = lo; // safety while the group is dragged quickly into a wall
    }
  }
}
