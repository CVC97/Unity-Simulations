using System;
using System.Collections.Generic;


// The Talbot carpet (plan §5, the tab): the carpet repo's two modes, ported from get_object_carpet and get_carpet.
//   "object":  the lattice fixed at z_L, the object plane scanned behind it (the Talbot carpet), the columns even in
//              z_eff (the textbook's linear Talbot axis); the transverse axis in lattice coordinates is the same in every
//              column (the pattern and the back-projected pixel grow together): a rectangle, which in the beam is a
//              wedge with its apex at the source.
//   "lattice": the plane fixed (the object plane or the detector), the lattice scanned; the columns even in z_L; the
//              projected period changes with z_L: a fan.
// Each column is one period's profile through the middle of a gap (carpet: _carpet_rows), resolved by the physical
// detector pixel projected back and the projected source (the carpet app's resolution model), shown over a strip of
// StripPeriods periods: the window holds 1178 periods per metre of z_L, far too many to see, so the carpet shows a few
// (a stated choice, as any textbook carpet).
public sealed class GinixCarpetResult {
    public string Mode, At;                                                     // "object" | "lattice"; "object" | "detector"
    public int Columns, Rows;
    public double From, To;                                                     // the scanned interval (z of the scanned element)
    public double[] Positions;                                                  // per column, m
    public double[] TalbotFraction;                                             // z_eff/z_T per column
    public double[] Visibility;                                                 // per column, −1 where invalid
    public float[] Carpet;                                                      // [row * Columns + column], row 0 at the top; NaN where invalid
    public double[] OrderPositions;                                             // the Talbot orders (z_eff = m z_T/2) within the interval
    public int[] Orders;
    public double StripLattice;                                                 // the strip's width in lattice coordinates (object mode)
    public double StripAtPlane;                                                 // … at the fixed plane (lattice mode)
    public int Samples;                                                         // per period
}


public static class GinixCarpet {
    public const int StripPeriods = 4;

    public static GinixCarpetResult Compute(GinixSetup s, string mode, string at, double from, double to, int columns, int rows) {
        var r = new GinixCarpetResult();
        foreach (int _ in Steps(s, mode, at, from, to, columns, rows, r)) { }
        return r;
    }

    public static IEnumerable<int> Steps(GinixSetup s, string mode, string at, double from, double to, int columns, int rows,
                                         GinixCarpetResult r) {
        GinixLattice lat = s.MakeLattice();
        double g = lat.Period, zD = s.DetectorZ, zT = lat.TalbotDistance;
        bool objectScan = mode != "lattice";
        r.Mode = objectScan ? "object" : "lattice";
        r.At = at == "detector" ? "detector" : "object";
        r.Columns = columns;
        r.Rows = rows;
        r.From = Math.Min(from, to);
        r.To = Math.Max(from, to);
        r.Positions = new double[columns];
        r.TalbotFraction = new double[columns];
        r.Visibility = new double[columns];
        r.Carpet = new float[rows * columns];
        for (int i = 0; i < r.Carpet.Length; i++) r.Carpet[i] = float.NaN;

        double zL = s.LatticeZ;
        double zPlane = r.At == "detector" ? zD : s.ObjectZ;
        var zLats = new double[columns];
        var zPlanes = new double[columns];
        if (objectScan) {
            // even in z_eff behind the lattice; a scan starting at or before the lattice starts half a step behind it
            double lo = Math.Max(r.From, zL), hi = Math.Max(r.To, zL * 1.0001);
            bool clipped = r.From <= zL;
            double eLo = clipped ? 0 : GinixLattice.EffectiveDistance(zL, lo), eHi = GinixLattice.EffectiveDistance(zL, hi);
            double step = clipped ? (eHi - eLo) / (columns - 0.5) : (eHi - eLo) / Math.Max(1, columns - 1);
            for (int c = 0; c < columns; c++) {
                double e = eLo + (clipped ? c + 0.5 : c) * step;
                zLats[c] = zL;
                zPlanes[c] = zL * zL / (zL - e);
            }
            r.StripLattice = StripPeriods * g;
            r.StripAtPlane = r.StripLattice * s.ObjectZ / zL;
        } else {
            double hi = Math.Min(r.To, zPlane * 0.9999), lo = Math.Min(r.From, hi);
            for (int c = 0; c < columns; c++) {
                zLats[c] = columns > 1 ? lo + (hi - lo) * c / (columns - 1) : lo;
                zPlanes[c] = zPlane;
            }
            // K periods at the scan's far end (the smallest projected period); fewer where the lattice is nearer the source
            r.StripAtPlane = StripPeriods * g * zPlane / Math.Max(hi, 1e-9);
            r.StripLattice = StripPeriods * g;
        }

        // one sampling for all columns: the finest resolution among them (carpet: cell_sampling over the scan)
        double finest = double.MaxValue;
        for (int c = 0; c < columns; c++) {
            if (!(zLats[c] > 0 && zLats[c] < zPlanes[c])) continue;
            double pixel = s.PixelSize * zLats[c] / zD;
            double source = s.SourceFwhm * (zPlanes[c] - zLats[c]) / zPlanes[c];
            finest = Math.Min(finest, Math.Max(pixel, source));
        }
        int n = lat.Sampling(finest);
        r.Samples = n;

        for (int c = 0; c < columns; c++) {
            double zl = zLats[c], z = zPlanes[c];
            r.Positions[c] = objectScan ? z : zl;
            r.Visibility[c] = -1;
            if (!(zl > 0 && zl < z)) continue;
            double zEff = GinixLattice.EffectiveDistance(zl, z);
            r.TalbotFraction[c] = zEff / zT;
            double[] p = lat.ProfileFast(zEff, n, s.PixelSize * zl / zD, s.SourceFwhm * (z - zl) / z);
            r.Visibility[c] = GinixLattice.Visibility(p);
            // the rows across the strip: lattice coordinates (object mode), or the plane's positions projected back
            for (int row = 0; row < rows; row++) {
                double t = (row + 0.5) / rows - 0.5;
                double u = objectScan ? t * r.StripLattice : t * r.StripAtPlane * zl / z;
                r.Carpet[row * columns + c] = (float)lat.SamplePeriodic(p, u + lat.GapMiddle);   // the strip centred on a gap
            }
            if ((c + 1) % 16 == 0) yield return 0;
        }

        // the Talbot orders inside the interval
        var orders = new List<int>();
        var positions = new List<double>();
        if (objectScan) {
            double[] zs = lat.TalbotObjectPositions(zL);
            for (int m = 0; m < zs.Length; m++) {
                if (zs[m] >= r.From && zs[m] <= r.To) { orders.Add(m + 1); positions.Add(zs[m]); }
            }
        } else {
            foreach ((int m, double z) in lat.TalbotLatticePositions(zPlane)) {
                if (z >= r.From && z <= r.To) { orders.Add(m); positions.Add(z); }
            }
        }
        r.Orders = orders.ToArray();
        r.OrderPositions = positions.ToArray();
    }


    // the lattice's 2D pattern over a square of StripPeriods periods (lattice coordinates) at a plane: the carpet tab's
    // second monitor, at the marked position; resolved like the carpet
    public static float[] StripImage(GinixSetup s, double zLattice, double zPlane, int n) {
        GinixLattice lat = s.MakeLattice();
        var image = new float[n * n];
        if (!(zLattice > 0 && zLattice < zPlane)) {
            for (int i = 0; i < image.Length; i++) image[i] = 1;
            return image;
        }
        double zEff = GinixLattice.EffectiveDistance(zLattice, zPlane);
        double pixel = s.PixelSize * zLattice / s.DetectorZ;
        double source = s.SourceFwhm * (zPlane - zLattice) / zPlane;
        int samples = lat.Sampling(Math.Max(pixel, source));
        lat.CellFactors(zEff, samples, pixel, source, out double[][] L, out double[][] R);
        double width = StripPeriods * lat.Period;
        var lx = new double[4, n];
        var ry = new double[4, n];
        for (int i = 0; i < n; i++) {
            double u = ((i + 0.5) / n - 0.5) * width + lat.GapMiddle;               // centred on a gap
            for (int k = 0; k < 4; k++) {
                lx[k, i] = lat.SamplePeriodic(L[k], u);
                ry[k, i] = lat.SamplePeriodic(R[k], u);
            }
        }
        for (int j = 0; j < n; j++) {
            for (int i = 0; i < n; i++) {
                image[j * n + i] = (float)(lx[0, i] * ry[0, j] + lx[1, i] * ry[1, j] + lx[2, i] * ry[2, j] + lx[3, i] * ry[3, j]);
            }
        }
        return image;
    }
}
