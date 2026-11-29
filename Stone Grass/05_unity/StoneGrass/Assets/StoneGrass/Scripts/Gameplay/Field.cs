// Port of src/gameplay/Field.js: the grid of grass cells (cut / not cut). Pure data + one query.
// Cells are row-major: index = row * cols + col; cell centre = (x0 + (col + 0.5) * cell, z0 + (row + 0.5) * cell).
using System;

namespace StoneGrass
{
    public sealed class Field
    {
        public readonly double X0, Z0, Cell; public readonly int Cols, Rows, Total;
        public readonly byte[] Cut;
        public readonly int[] CutLog;   // cell indices in the order they were cut (views read this, never write)
        public int CutCount;            // number of valid entries in CutLog

        public Field(FieldData d)
        {
            X0 = d.X0; Z0 = d.Z0; Cols = d.Cols; Rows = d.Rows; Cell = d.Cell;
            Total = Cols * Rows; Cut = new byte[Total]; CutLog = new int[Total]; CutCount = 0;
        }

        public void Reset() { Array.Clear(Cut, 0, Cut.Length); CutCount = 0; }

        public double CellX(int col) { return X0 + (col + 0.5) * Cell; }
        public double CellZ(int row) { return Z0 + (row + 0.5) * Cell; }

        // Cuts every uncut cell whose centre lies inside the disc (x, z, r). Row-major order (deterministic). Returns how many.
        public int CutDisc(double x, double z, double r)
        {
            double c = Cell;
            int c0 = (int)Math.Floor((x - r - X0) / c), c1 = (int)Math.Floor((x + r - X0) / c);
            int r0 = (int)Math.Floor((z - r - Z0) / c), r1 = (int)Math.Floor((z + r - Z0) / c);
            if (c0 < 0) c0 = 0; if (r0 < 0) r0 = 0;
            if (c1 > Cols - 1) c1 = Cols - 1; if (r1 > Rows - 1) r1 = Rows - 1;
            double rr = r * r; int n = 0;
            for (int row = r0; row <= r1; row++)
            {
                double dz = CellZ(row) - z;
                for (int col = c0; col <= c1; col++)
                {
                    int i = row * Cols + col;
                    if (Cut[i] != 0) continue;
                    double dx = CellX(col) - x;
                    if (dx * dx + dz * dz <= rr) { Cut[i] = 1; CutLog[CutCount++] = i; n++; }
                }
            }
            return n;
        }
    }
}
