using System;
using System.Collections.Generic;
using System.Numerics;


// The two monitors' images (plan §3): the object plane and the detector, on a grid of n × n samples over the window
// (2048 binned detector pixels, projected back onto the object plane: the carpet repo's convention). Sample (i, j) sits
// at x = (i − n/2) dx, y = (j − n/2) dx, row 0 at the top (the picture's rows).
public sealed class GinixHologramResult {
    public int N;
    public double Dx;                                                           // grid step at the object plane
    public float[] ObjectIntensity;                                             // |u o|² just behind the object
    public float[] ObjectPhase;                                                 // rad: arg o (the object's), else arg u (the lattice's field)
    public float[] Detector;                                                    // the hologram, flat-field corrected
    public double VisibilityObject = -1, VisibilityDetector = -1;               // the lattice's (−1: none)
    public int LatticeSamples;                                                  // per period, at the detector
    public int GridSize;                                                        // the object part's FFT size (n or padded)
    public GinixGeometry Geometry;
}


// Field behind the object u·o = u + u(o − 1): the lattice's field u alone goes to the detector exactly and
// periodically (GinixLattice, 1D); the object's part u(o − 1) has finite support and goes with a zero-padded 2D FFT
// over z_eff(O → D) in object coordinates (scaled by M = z_D/z_O onto the detector). The detector records
// |U_D + V|² = |U_D|² + 2 Re(U_D* V) + |V|²: the first term exactly (separable, blurred per factor), the rest on the
// grid, blurred there by the pixel (the grid cell's box) and the projected source (a Gaussian). Without the lattice
// u = 1. The step enumerator yields between slices of work (WebGL has no threads).
public static class GinixHologram {
    public static GinixHologramResult Compute(GinixSetup s, int n) {
        var result = new GinixHologramResult();
        foreach (int _ in Steps(s, n, result)) { }
        return result;
    }

    public static IEnumerable<int> Steps(GinixSetup s, int n, GinixHologramResult r) {
        double zL = s.LatticeZ, zO = s.ObjectZ, zD = s.DetectorZ;
        double lambda = s.Wavelength;
        bool lattice = s.LatticeActive, obj = s.ObjectActive;
        r.N = n;
        r.Geometry = new GinixGeometry(s);
        double dx = s.Window * zO / zD / n;                                     // object plane
        r.Dx = dx;
        r.ObjectIntensity = new float[n * n];
        r.ObjectPhase = new float[n * n];
        r.Detector = new float[n * n];
        r.VisibilityObject = r.VisibilityDetector = -1;

        // ---- the lattice alone: exact intensities at both planes, on the grid ----
        GinixLattice lat = s.MakeLattice();
        double dxLat = dx * zL / zO;                                            // the grid step in lattice coordinates
        double zEffLO = GinixLattice.EffectiveDistance(zL, zO), zEffLD = GinixLattice.EffectiveDistance(zL, zD);
        double srcO = s.SourceFwhm * Math.Max(0, zO - zL) / zO;                 // FWHM in lattice coordinates
        double srcD = s.SourceFwhm * Math.Max(0, zD - zL) / zD;
        var latO = new double[n * n];
        var latD = new double[n * n];
        if (lattice) {
            LatticeImage(lat, zEffLO, dxLat, srcO, n, latO, out _);
            yield return 0;
            LatticeImage(lat, zEffLD, dxLat, srcD, n, latD, out r.LatticeSamples);
            yield return 0;
            // the visibilities as the carpet app reports them: the physical pixel, the exact periodic profile
            double pxLat = s.PixelSize * zL / zD;
            r.VisibilityObject = GinixLattice.Visibility(lat.ProfileAt(zEffLO, pxLat, srcO, out _));
            r.VisibilityDetector = GinixLattice.Visibility(lat.ProfileAt(zEffLD, pxLat, srcD, out _));
            yield return 0;
        } else {
            for (int i = 0; i < n * n; i++) latO[i] = latD[i] = 1;
        }

        if (!obj) {
            // no object: the object plane shows the lattice's pattern, its phase that of the lattice's field
            var phase = new double[n * n];
            if (lattice) FieldPhase(lat, zEffLO, dxLat, n, phase);
            for (int i = 0; i < n * n; i++) {
                r.ObjectIntensity[i] = (float)latO[i];
                r.ObjectPhase[i] = (float)phase[i];
                r.Detector[i] = (float)latD[i];
            }
            r.GridSize = n;
            yield break;
        }

        // ---- the object's part ----
        (double delta, double beta) = s.ObjectIndex;
        var o = new GinixObject(s.Image, s.Invert, s.ObjectThickness, delta, beta, s.EnergyKeV, s.ObjectWidth);
        double zEffOD = GinixLattice.EffectiveDistance(zO, zD);
        double sigmaD = s.SourceFwhm * (zD - zO) / zO * GinixLattice.FwhmToSigma;   // object coordinates
        // the grid: the window, padded where the object reaches its edge, by the propagation's spread at the grid's
        // band limit plus the blur; at most twice the window
        double spread = lambda * zEffOD / (2 * dx) + 3 * sigmaD + 4 * dx;
        bool reachesEdge = s.ObjectWidth / 2 + spread > n * dx / 2;
        int N = reachesEdge ? Math.Min(2 * n, Fft.NextPowerOfTwo(n + 2 * (int)Math.Ceiling(spread / dx))) : n;
        int pad = (N - n) / 2;
        r.GridSize = N;

        var vre = new double[N * N];
        var vim = new double[N * N];
        var transmitted = new double[N * N];                                    // |o|² − 1
        o.Sample(N, dx, 0, vre, vim, transmitted);                              // o − 1
        if (pad > 0) Taper(vre, vim, N, pad);
        yield return 0;

        // the lattice's field at both planes on the grid, band-limited to it: u = t_str + c S(x) S(y)
        (Complex tStr, Complex tSq) = lattice ? lat.Transmissions : (Complex.One, Complex.One);
        Complex c = tSq - tStr;
        var sOre = new double[N]; var sOim = new double[N];
        var sDre = new double[N]; var sDim = new double[N];
        if (lattice) {
            SampledField(lat, zEffLO, dxLat, N, sOre, sOim);
            SampledField(lat, zEffLD, dxLat, N, sDre, sDim);
        }

        // the object plane: intensity and phase just behind the object; v = u (o − 1) for the propagation
        for (int j = 0; j < N; j++) {
            for (int i = 0; i < N; i++) {
                int k = j * N + i;
                Complex u = tStr + c * new Complex(sOre[i], sOim[i]) * new Complex(sOre[j], sOim[j]);
                var om1 = new Complex(vre[k], vim[k]);
                Complex v = u * om1;
                vre[k] = v.Real;
                vim[k] = v.Imaginary;
                int fi = i - pad, fj = j - pad;
                if (fi < 0 || fj < 0 || fi >= n || fj >= n) continue;
                int f = fj * n + fi;
                Complex oo = Complex.One + om1;
                r.ObjectIntensity[f] = (float)(latO[f] * (1 + transmitted[k]));
                // the phase the object imprints (arg o): the lattice's own phase (0.84 π) added to it would wrap
                r.ObjectPhase[f] = (float)oo.Phase;
            }
            if ((j + 1) % 128 == 0) yield return 0;
        }

        // to the detector: e^{−iπ λ z_eff (fx² + fy²)}, separable
        foreach (int step in Fft2D.Forward(vre, vim, N)) yield return step;
        double[] fq = Fft.Frequencies(N, dx);
        var kre = new double[N];
        var kim = new double[N];
        for (int i = 0; i < N; i++) {
            double ph = -Math.PI * lambda * zEffOD * fq[i] * fq[i];
            kre[i] = Math.Cos(ph);
            kim[i] = Math.Sin(ph);
        }
        for (int j = 0; j < N; j++) {
            for (int i = 0; i < N; i++) {
                int k = j * N + i;
                double ar = kre[i] * kre[j] - kim[i] * kim[j], ai = kre[i] * kim[j] + kim[i] * kre[j];
                double xr = vre[k], xi = vim[k];
                vre[k] = xr * ar - xi * ai;
                vim[k] = xr * ai + xi * ar;
            }
        }
        yield return 0;
        foreach (int step in Fft2D.Inverse(vre, vim, N)) yield return step;

        // the cross terms and |V|² on the grid
        for (int j = 0; j < N; j++) {
            for (int i = 0; i < N; i++) {
                int k = j * N + i;
                Complex uD = tStr + c * new Complex(sDre[i], sDim[i]) * new Complex(sDre[j], sDim[j]);
                double xr = vre[k], xi = vim[k];
                vre[k] = 2 * (uD.Real * xr + uD.Imaginary * xi) + xr * xr + xi * xi;
                vim[k] = 0;
            }
        }
        yield return 0;

        // blurred by the pixel (the grid cell) and the projected source
        foreach (int step in Fft2D.Forward(vre, vim, N)) yield return step;
        var h = new double[N];
        for (int i = 0; i < N; i++) {
            h[i] = GinixLattice.Sinc(fq[i] * dx) * Math.Exp(-2 * Math.PI * Math.PI * sigmaD * sigmaD * fq[i] * fq[i]);
        }
        for (int j = 0; j < N; j++) {
            for (int i = 0; i < N; i++) {
                int k = j * N + i;
                double w = h[i] * h[j];
                vre[k] *= w;
                vim[k] *= w;
            }
        }
        foreach (int step in Fft2D.Inverse(vre, vim, N)) yield return step;

        for (int j = 0; j < n; j++) {
            for (int i = 0; i < n; i++) {
                r.Detector[j * n + i] = (float)(latD[j * n + i] + vre[(j + pad) * N + i + pad]);
            }
        }
    }


    // the lattice's blurred intensity on the grid: I(x_i, y_j) = Σ_k L_k(x_i) R_k(y_j), the pixel = the grid cell
    private static void LatticeImage(GinixLattice lat, double zEff, double dxLat, double source, int n, double[] image, out int samples) {
        samples = lat.Sampling(Math.Max(dxLat, source));
        lat.CellFactors(zEff, samples, dxLat, source, out double[][] L, out double[][] R);
        var lx = new double[4, n];
        var ry = new double[4, n];
        for (int i = 0; i < n; i++) {
            double u = (i - n / 2) * dxLat;
            for (int k = 0; k < 4; k++) {
                lx[k, i] = lat.SamplePeriodic(L[k], u);
                ry[k, i] = lat.SamplePeriodic(R[k], u);
            }
        }
        for (int j = 0; j < n; j++) {
            for (int i = 0; i < n; i++) {
                image[j * n + i] = lx[0, i] * ry[0, j] + lx[1, i] * ry[1, j] + lx[2, i] * ry[2, j] + lx[3, i] * ry[3, j];
            }
        }
    }

    // S propagated over zEff, band-limited to the grid (|f| ≤ 1/2dx in lattice coordinates), sampled at the grid's
    // positions x_i = (i − N/2) dx
    public static void SampledField(GinixLattice lat, double zEff, double dxLat, int N, double[] re, double[] im) {
        int n = lat.Sampling(dxLat);
        var sre = new double[n];
        var sim = new double[n];
        double nyquist = 0.5 / dxLat;
        lat.StripeField(zEff, n, f => Math.Abs(f) <= nyquist ? 1 : 0, sre, sim);
        for (int i = 0; i < N; i++) {
            double u = (i - N / 2) * dxLat;
            re[i] = lat.SamplePeriodic(sre, u);
            im[i] = lat.SamplePeriodic(sim, u);
        }
    }

    private static void FieldPhase(GinixLattice lat, double zEff, double dxLat, int n, double[] phase) {
        var sre = new double[n];
        var sim = new double[n];
        SampledField(lat, zEff, dxLat, n, sre, sim);
        (Complex tStr, Complex tSq) = lat.Transmissions;
        Complex c = tSq - tStr;
        for (int j = 0; j < n; j++) {
            for (int i = 0; i < n; i++) {
                phase[j * n + i] = (tStr + c * new Complex(sre[i], sim[i]) * new Complex(sre[j], sim[j])).Phase;
            }
        }
    }

    // o − 1 brought smoothly to zero across the outer half of the padding, so the object cut at the grid's edge doesn't
    // wrap around as a sharp edge (only what lies within the propagation's spread of the window reaches it)
    private static void Taper(double[] re, double[] im, int N, int pad) {
        var w = new double[N];
        for (int i = 0; i < N; i++) {
            double e = Math.Min(i, N - 1 - i) / Math.Max(1.0, pad / 2.0);
            w[i] = e >= 1 ? 1 : 0.5 - 0.5 * Math.Cos(Math.PI * Math.Max(0, e));
        }
        for (int j = 0; j < N; j++) {
            for (int i = 0; i < N; i++) {
                double t = w[i] * w[j];
                re[j * N + i] *= t;
                im[j * N + i] *= t;
            }
        }
    }
}
