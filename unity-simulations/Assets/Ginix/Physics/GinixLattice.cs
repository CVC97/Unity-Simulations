using System;
using System.Numerics;


// The lattice's field and intensity behind it: a port of Carlo's carpet repository (carpet.py, TwoDistanceCarpet;
// its design notes §1), exact for the periodic lattice in a cone beam.
//
// Lengths are in lattice coordinates (the Fresnel scaling theorem: lattice → plane at z is a parallel-beam
// propagation over z_eff = z_L (z − z_L)/z with all transverse lengths divided by M = z/z_L). One period is propagated
// with a periodic FFT, so there is no seam. The mesh is separable: with s(x) the coverage of a sample by the gap
// between stripes, S = P[s] its propagated field and t_str, t_sq the transmissions of the stripes and the squares,
//     u(x, y) = t_str + c S(x) S(y),   c = t_sq − t_str
//     I(x, y) = Σ_k L_k(x) R_k(y):  L = [|t_str|², |c|²|S|², 2 Re(wS), −2 Im(wS)],  R = [1, |S|², Re S, Im S],  w = t_str* c
// so every distance costs only 1D FFTs. The resolution (pixel box × source Gaussian) is a filter on each factor.
public sealed class GinixLattice {
    public const double FwhmToSigma = 0.42466090014400953;                     // 1 / (2 √(2 ln 2))
    public const int MinSamples = 2048, MaxSamples = 16384;                     // per period (carpet: n_cell_min, max)

    public double Period = 10e-6;                                               // g, m
    public double Duty = 1.0 / 3;                                               // line width / period
    public double Thickness = 8.5e-6;                                           // m
    public double Delta = 7.67e-6, Beta = 1.86e-7;                              // the material at the energy
    public double Wavelength = 1.5498e-10;                                      // m
    public bool Inverse;                                                        // stripes cut out of a plate: material squares

    public double K => 2 * Math.PI / Wavelength;
    public double LineWidth => Duty * Period;
    public double TalbotDistance => 2 * Period * Period / Wavelength;           // z_T = 2 g²/λ
    public double PhaseShift => Delta * K * Thickness;                          // rad
    public double Absorption => 1 - Math.Exp(-2 * Beta * K * Thickness);        // intensity

    // the profile's cut runs through the middle of a gap (carpet: y = (b + g)/2)
    public double GapMiddle => (LineWidth + Period) / 2;

    public Complex PlateTransmission => Complex.Exp(-new Complex(Beta, Delta) * K * Thickness);

    // (t_str, t_sq): the stripe grid and the squares
    public (Complex stripes, Complex squares) Transmissions =>
        Inverse ? (Complex.One, PlateTransmission) : (PlateTransmission, Complex.One);

    public static double EffectiveDistance(double z1, double z2) => z1 * (z2 - z1) / z2;


    // ---- sampling ----

    // samples per period the resolution asks for: two per resolution element, a power of two in [2048, 16384]
    // (carpet: required_cell_sampling, clipped as cell_sampling)
    public int Sampling(double resolution) {
        if (!(resolution > 0)) return MaxSamples;
        int n = Fft.NextPowerOfTwo((int)Math.Ceiling(Math.Min(2 * Period / resolution, 1 << 24)));
        return Math.Max(MinSamples, Math.Min(MaxSamples, n));
    }

    // the material fraction of [0, b) in each of the n samples of one period
    public double[] LineCoverage(int n) {
        var m = new double[n];
        double dx = Period / n;
        for (int i = 0; i < n; i++) m[i] = Math.Max(0, Math.Min(1, (LineWidth - i * dx) / dx));
        return m;
    }

    // the sample centres in lattice coordinates
    public double[] CellAxis(int n) {
        var u = new double[n];
        for (int i = 0; i < n; i++) u[i] = (i + 0.5) * Period / n;
        return u;
    }


    // ---- propagation ----

    // FFT of the gap's coverage s = 1 − m (cached per n: every distance starts from it)
    private int spectrumN = -1;
    private double spectrumPeriod, spectrumDuty;
    private double[] spectrumRe, spectrumIm;

    private void GapSpectrum(int n, out double[] re, out double[] im) {
        if (spectrumN != n || spectrumPeriod != Period || spectrumDuty != Duty) {
            double[] m = LineCoverage(n);
            spectrumRe = new double[n];
            spectrumIm = new double[n];
            for (int i = 0; i < n; i++) spectrumRe[i] = 1 - m[i];
            Fft.Of(n).Forward(spectrumRe, spectrumIm);
            spectrumN = n;
            spectrumPeriod = Period;
            spectrumDuty = Duty;
        }
        re = spectrumRe;
        im = spectrumIm;
    }

    // S = P_zEff[s] on the cell (n samples per period), as its spectrum times the Fresnel kernel e^{−iπλz f²} times an
    // optional real, even filter (the resolution, or a band limit); then back to the cell
    public void StripeField(double zEff, int n, Func<double, double> filter, double[] re, double[] im) {
        GapSpectrum(n, out double[] sre, out double[] sim);
        double[] f = Fft.Frequencies(n, Period / n);
        double a = Math.PI * Wavelength * Math.Max(zEff, 0);
        for (int i = 0; i < n; i++) {
            double phase = -a * f[i] * f[i];
            double kr = Math.Cos(phase), ki = Math.Sin(phase);
            double h = filter != null ? filter(f[i]) : 1;
            re[i] = (sre[i] * kr - sim[i] * ki) * h;
            im[i] = (sre[i] * ki + sim[i] * kr) * h;
        }
        Fft.Of(n).Inverse(re, im);
    }

    // the resolution as a filter in lattice coordinates: the pixel's box (sinc) and the source's Gaussian
    public static Func<double, double> Resolution(double pixelWidth, double sourceFwhm) {
        double sigma = sourceFwhm * FwhmToSigma;
        return f => Sinc(f * pixelWidth) * Math.Exp(-2 * Math.PI * Math.PI * sigma * sigma * f * f);
    }

    public static double Sinc(double x) {
        if (Math.Abs(x) < 1e-12) return 1;
        double p = Math.PI * x;
        return Math.Sin(p) / p;
    }

    // the four separable factors of the blurred intensity on the cell: I(x, y) = Σ_k L[k][x] R[k][y]
    public void CellFactors(double zEff, int n, double pixelWidth, double sourceFwhm, out double[][] L, out double[][] R) {
        var sre = new double[n];
        var sim = new double[n];
        StripeField(zEff, n, null, sre, sim);
        (Complex tStr, Complex tSq) = Transmissions;
        Complex c = tSq - tStr;
        Complex w = Complex.Conjugate(tStr) * c;
        double c2 = c.Real * c.Real + c.Imaginary * c.Imaginary;
        double t2 = tStr.Real * tStr.Real + tStr.Imaginary * tStr.Imaginary;
        L = new double[4][];
        R = new double[4][];
        for (int k = 0; k < 4; k++) {
            L[k] = new double[n];
            R[k] = new double[n];
        }
        for (int i = 0; i < n; i++) {
            double s2 = sre[i] * sre[i] + sim[i] * sim[i];
            double wr = w.Real * sre[i] - w.Imaginary * sim[i];
            double wi = w.Real * sim[i] + w.Imaginary * sre[i];
            L[0][i] = t2; L[1][i] = c2 * s2; L[2][i] = 2 * wr; L[3][i] = -2 * wi;
            R[0][i] = 1; R[1][i] = s2; R[2][i] = sre[i]; R[3][i] = sim[i];
        }
        Func<double, double> h = Resolution(pixelWidth, sourceFwhm);
        double[] f = Fft.Frequencies(n, Period / n);
        var hf = new double[n];
        for (int i = 0; i < n; i++) hf[i] = h(f[i]);
        var im = new double[n];
        for (int k = 1; k < 4; k++) {                                           // the constants (k = 0) stay
            FilterReal(L[k], im, hf);
            FilterReal(R[k], im, hf);
        }
    }

    private static void FilterReal(double[] x, double[] scratch, double[] h) {
        int n = x.Length;
        Array.Clear(scratch, 0, n);
        Fft fft = Fft.Of(n);
        fft.Forward(x, scratch);
        for (int i = 0; i < n; i++) {
            x[i] *= h[i];
            scratch[i] *= h[i];
        }
        fft.Inverse(x, scratch);
    }

    // linear periodic interpolation of a cell function (n samples per period) at lattice coordinate u
    public double SamplePeriodic(double[] F, double u) {
        int n = F.Length;
        double j = u / (Period / n) - 0.5;
        double j0 = Math.Floor(j);
        double w = j - j0;
        int a = (int)(((long)j0 % n + n) % n);
        int b = (a + 1) % n;
        return (1 - w) * F[a] + w * F[b];
    }

    // the profile along x through the middle of a gap, on the cell's own samples
    public double[] Profile(double[][] L, double[][] R) {
        int n = L[0].Length;
        var r = new double[4];
        for (int k = 0; k < 4; k++) r[k] = SamplePeriodic(R[k], GapMiddle);
        var p = new double[n];
        for (int i = 0; i < n; i++) p[i] = L[0][i] * r[0] + L[1][i] * r[1] + L[2][i] * r[2] + L[3][i] * r[3];
        return p;
    }

    // (I_max − I_min)/(I_max + I_min) over one period of the profile (carpet: _visibility_from_profile)
    public static double Visibility(double[] profile) {
        double max = double.MinValue, min = double.MaxValue;
        foreach (double v in profile) {
            if (v > max) max = v;
            if (v < min) min = v;
        }
        return max + min > 0 ? (max - min) / (max + min) : 0;
    }

    // the same profile with four FFTs instead of eight (the carpet's columns): the filter H is real and even, so it
    // commutes with Re, Im and the constant w, and every factor comes from S_f = P[s] filtered and (|S|²)_f:
    //     P(x) = |t_str|² + |c|² r1 (|S|²)_f(x) + 2 r2 Re(w S_f)(x) − 2 r3 Im(w S_f)(x),
    // r1, r2, r3 = (|S|²)_f, Re S_f, Im S_f at the gap's middle
    public double[] ProfileFast(double zEff, int n, double pixelWidth, double sourceFwhm) {
        GapSpectrum(n, out double[] sre, out double[] sim);
        double[] f = Fft.Frequencies(n, Period / n);
        Func<double, double> filter = Resolution(pixelWidth, sourceFwhm);
        double a = Math.PI * Wavelength * Math.Max(zEff, 0);
        var specRe = new double[n];
        var specIm = new double[n];
        var hf = new double[n];
        var re = new double[n];
        var im = new double[n];
        for (int i = 0; i < n; i++) {
            double phase = -a * f[i] * f[i];
            double kr = Math.Cos(phase), ki = Math.Sin(phase);
            specRe[i] = sre[i] * kr - sim[i] * ki;
            specIm[i] = sre[i] * ki + sim[i] * kr;
            hf[i] = filter(f[i]);
            re[i] = specRe[i];
            im[i] = specIm[i];
        }
        Fft fft = Fft.Of(n);
        fft.Inverse(re, im);                                                    // S
        var ar = new double[n];
        var ai = new double[n];
        for (int i = 0; i < n; i++) ar[i] = re[i] * re[i] + im[i] * im[i];
        fft.Forward(ar, ai);
        for (int i = 0; i < n; i++) {
            ar[i] *= hf[i];
            ai[i] *= hf[i];
            re[i] = specRe[i] * hf[i];
            im[i] = specIm[i] * hf[i];
        }
        fft.Inverse(ar, ai);                                                    // (|S|²)_f
        fft.Inverse(re, im);                                                    // S_f
        double r1 = SamplePeriodic(ar, GapMiddle), r2 = SamplePeriodic(re, GapMiddle), r3 = SamplePeriodic(im, GapMiddle);
        (Complex tStr, Complex tSq) = Transmissions;
        Complex c = tSq - tStr;
        Complex w = Complex.Conjugate(tStr) * c;
        double t2 = tStr.Real * tStr.Real + tStr.Imaginary * tStr.Imaginary;
        double c2 = c.Real * c.Real + c.Imaginary * c.Imaginary;
        var p = new double[n];
        for (int i = 0; i < n; i++) {
            double wr = w.Real * re[i] - w.Imaginary * im[i];
            double wi = w.Real * im[i] + w.Imaginary * re[i];
            p[i] = t2 + c2 * r1 * ar[i] + 2 * r2 * wr - 2 * r3 * wi;
        }
        return p;
    }

    // the profile at a plane: zEff from the lattice, the pixel and source widths in lattice coordinates
    public double[] ProfileAt(double zEff, double pixelWidth, double sourceFwhm, out int n) {
        n = Sampling(Math.Max(pixelWidth, sourceFwhm));
        CellFactors(zEff, n, pixelWidth, sourceFwhm, out double[][] L, out double[][] R);
        return Profile(L, R);
    }


    // ---- the Talbot orders ----

    // object positions behind a fixed lattice where z_eff = m z_T/2: z = z_L²/(z_L − m z_T/2), m z_T/2 < z_L
    public double[] TalbotObjectPositions(double zLattice, int maxOrder = 50) {
        var list = new System.Collections.Generic.List<double>();
        double half = TalbotDistance / 2;
        for (int m = 1; m <= maxOrder && m * half < zLattice; m++) list.Add(zLattice * zLattice / (zLattice - m * half));
        return list.ToArray();
    }

    // lattice positions where z_eff = m z_T/2 for a plane at z: two per order, (z ∓ √(z² − 2 z m z_T))/2
    public (int order, double z)[] TalbotLatticePositions(double zPlane, int maxOrder = 50) {
        var list = new System.Collections.Generic.List<(int, double)>();
        double half = TalbotDistance / 2;
        int mMax = Math.Min((int)Math.Floor(zPlane / 4 / half), maxOrder);
        for (int m = 1; m <= mMax; m++) {
            double s = Math.Sqrt(Math.Max(zPlane * zPlane - 4 * zPlane * m * half, 0));
            list.Add((m, (zPlane - s) / 2));
            if (s > 0) list.Add((m, (zPlane + s) / 2));
        }
        list.Sort((p, q) => p.Item2.CompareTo(q.Item2));
        return list.ToArray();
    }
}
