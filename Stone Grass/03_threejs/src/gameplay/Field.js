// Field: the grid of grass cells (cut / not cut). Pure data + one query. Unity: plain C# class (byte[] cut, int[] cutLog).
// Cells are row-major: index = row * cols + col; cell centre = (x0 + (col + 0.5) * cell, z0 + (row + 0.5) * cell).
export class Field {
  constructor({ x0, z0, cols, rows, cell }) {
    this.x0 = x0; this.z0 = z0; this.cols = cols; this.rows = rows; this.cell = cell;
    this.total = cols * rows;
    this.cut = new Uint8Array(this.total);
    this.cutLog = new Int32Array(this.total); // cell indices in the order they were cut (view reads this, never writes)
    this.cutCount = 0;                        // number of valid entries in cutLog
  }

  reset() { this.cut.fill(0); this.cutCount = 0; }

  cellX(col) { return this.x0 + (col + 0.5) * this.cell; }
  cellZ(row) { return this.z0 + (row + 0.5) * this.cell; }

  // Cuts every uncut cell whose centre lies inside the disc (x, z, r). Row-major order (deterministic). Returns how many.
  cutDisc(x, z, r) {
    const c = this.cell;
    let c0 = Math.floor((x - r - this.x0) / c), c1 = Math.floor((x + r - this.x0) / c);
    let r0 = Math.floor((z - r - this.z0) / c), r1 = Math.floor((z + r - this.z0) / c);
    if (c0 < 0) c0 = 0; if (r0 < 0) r0 = 0;
    if (c1 > this.cols - 1) c1 = this.cols - 1; if (r1 > this.rows - 1) r1 = this.rows - 1;
    const rr = r * r;
    let n = 0;
    for (let row = r0; row <= r1; row++) {
      const dz = this.cellZ(row) - z;
      for (let col = c0; col <= c1; col++) {
        const i = row * this.cols + col;
        if (this.cut[i] !== 0) continue;
        const dx = this.cellX(col) - x;
        if (dx * dx + dz * dz <= rr) { this.cut[i] = 1; this.cutLog[this.cutCount++] = i; n++; }
      }
    }
    return n;
  }
}
