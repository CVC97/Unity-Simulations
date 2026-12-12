using System;
using System.Collections.Generic;


// The lights of the station (thin_films_plan.md §3): the halogen lamp behind the diffuser, the sodium lamp, and the
// halogen through an interference filter.
public enum LightKind { White, Sodium, Filter }


// Spectra and colours: the CIE 1931 observer (ThinFilmCie), the lamp's spectrum, XYZ → linear sRGB white-balanced to
// the halogen lamp by Bradford's transform (the eye adapts to the lamp in the hall: a thick film looks white, not
// orange). Colours are linear RGB with the lamp's white = (1, 1, 1).
public static class ThinFilmColour {
    public const double LampKelvin = 3200;
    public const double SodiumD2 = 588.995, SodiumD1 = 589.592;                // nm; D2 : D1 = 2 : 1
    public const double FilterFwhm = 10;                                         // nm
    public const double FilterMin = 400, FilterMax = 700;

    // Planck's law, relative (λ in nm)
    public static double Planck(double nm, double kelvin) {
        double l = nm * 1e-9;
        const double c2 = 1.438776877e-2;                                       // m K
        double x = c2 / (l * kelvin);
        return 1.0 / (Math.Pow(nm / 560.0, 5) * (Math.Exp(Math.Min(x, 700)) - 1));
    }

    // the colour matching functions at any λ (linear between the table's nanometres; 0 outside 380–780)
    public static (double x, double y, double z) Cmf(double nm) {
        double u = nm - ThinFilmCie.First;
        if (u < 0 || nm > ThinFilmCie.Last) return (0, 0, 0);
        int i = Math.Min((int)u, ThinFilmCie.Last - ThinFilmCie.First - 1);
        double t = u - i;
        return (ThinFilmCie.X[i] + t * (ThinFilmCie.X[i + 1] - ThinFilmCie.X[i]),
                ThinFilmCie.Y[i] + t * (ThinFilmCie.Y[i + 1] - ThinFilmCie.Y[i]),
                ThinFilmCie.Z[i] + t * (ThinFilmCie.Z[i + 1] - ThinFilmCie.Z[i]));
    }

    public static (double x, double y) Chromaticity(double nm) {
        (double x, double y, double z) = Cmf(nm);
        double s = x + y + z;
        return (x / s, y / s);
    }


    // ---- XYZ → balanced linear sRGB ----

    private static readonly double[,] Bradford = {
        { 0.8951, 0.2664, -0.1614 },
        { -0.7502, 1.7135, 0.0367 },
        { 0.0389, -0.0685, 1.0296 },
    };
    private static readonly double[,] XyzToSrgb = {
        { 3.2404542, -1.5371385, -0.4985314 },
        { -0.9692660, 1.8760108, 0.0415560 },
        { 0.0556434, -0.2040259, 1.0572252 },
    };
    private static readonly double[] D65 = { 0.95047, 1.0, 1.08883 };

    private static double[,] balance;                                          // XYZ → RGB, the lamp's white → (1, 1, 1)
    private static double lampY;                                                // the lamp's luminance on the 1 nm grid

    // XYZ (of light reflected from the lamp, in the lamp's units: the lamp itself has Y = 1) → linear RGB
    public static (double r, double g, double b) ToRgb(double x, double y, double z) {
        double[,] m = Balance();
        return (m[0, 0] * x + m[0, 1] * y + m[0, 2] * z,
                m[1, 0] * x + m[1, 1] * y + m[1, 2] * z,
                m[2, 0] * x + m[2, 1] * y + m[2, 2] * z);
    }

    public static double[,] Balance() {
        if (balance != null) return balance;
        // the lamp's white
        double wx = 0, wy = 0, wz = 0;
        for (int nm = ThinFilmCie.First; nm <= ThinFilmCie.Last; nm++) {
            double s = Planck(nm, LampKelvin);
            int i = nm - ThinFilmCie.First;
            wx += s * ThinFilmCie.X[i]; wy += s * ThinFilmCie.Y[i]; wz += s * ThinFilmCie.Z[i];
        }
        lampY = wy;
        double[] w = { wx / wy, 1, wz / wy };
        double[] cs = Mul(Bradford, w), cd = Mul(Bradford, D65);
        var scale = new double[3, 3];
        for (int k = 0; k < 3; k++) scale[k, k] = cd[k] / cs[k];
        double[,] adapt = Mul(Inverse(Bradford), Mul(scale, Bradford));
        double[,] m = Mul(XyzToSrgb, adapt);
        double[] white = Mul(m, w);
        for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) m[r, c] /= white[r];
        balance = m;
        return m;
    }

    // the lamp's luminance on the 1 nm grid (to normalise sums over its spectrum)
    public static double LampY {
        get { Balance(); return lampY; }
    }

    // a colour with a negative channel (a spectral colour outside sRGB) made displayable by adding white
    public static (double r, double g, double b) Displayable((double r, double g, double b) c) {
        double low = Math.Min(c.r, Math.Min(c.g, c.b));
        return low < 0 ? (c.r - low, c.g - low, c.b - low) : c;
    }

    // a monochromatic line's colour, displayable, at the luminance of its own XYZ (for the lamp: scaled after)
    public static (double r, double g, double b) LineRgb(double nm) {
        (double x, double y, double z) = Cmf(nm);
        return Displayable(ToRgb(x, y, z));
    }

    // a spectral colour for the monitor's band: displayable, brightest channel 1
    public static (double r, double g, double b) SpectralColour(double nm) {
        (double r, double g, double b) = LineRgb(nm);
        double max = Math.Max(r, Math.Max(g, b));
        return max > 0 ? (r / max, g / max, b / max) : (0, 0, 0);
    }

    public static double Luminance((double r, double g, double b) c) {
        // Y of linear sRGB (the balance keeps Y: the lamp's white has Y = 1 and maps to (1, 1, 1))
        return 0.2126729 * c.r + 0.7151522 * c.g + 0.0721750 * c.b;
    }


    // ---- a light as weighted lines (for the monochromatic lights: the shader sums them per pixel) ----

    public struct Line {
        public double Nm, Weight;                                                // weights sum to 1
        public double R, G, B;                                                   // the line's colour × weight, displayable
    }

    // the lines of a light and its colour (R = 1); the colour is scaled so its brightest channel is 1 (each light set
    // to the same brightness, as the eye adapts; stated)
    public static List<Line> Lines(LightKind kind, double filterNm, out (double r, double g, double b) colour) {
        var lines = new List<Line>();
        if (kind == LightKind.Sodium) {
            lines.Add(new Line { Nm = SodiumD2, Weight = 2.0 / 3 });
            lines.Add(new Line { Nm = SodiumD1, Weight = 1.0 / 3 });
        } else if (kind == LightKind.Filter) {
            // a Gaussian of 10 nm FWHM on the halogen spectrum, seven samples across ± 2 σ
            double sigma = FilterFwhm / 2.3548, total = 0;
            for (int k = -3; k <= 3; k++) {
                double nm = filterNm + k * 2 * sigma / 3, u = (nm - filterNm) / sigma;
                double w = Math.Exp(-0.5 * u * u) * Planck(nm, LampKelvin);
                lines.Add(new Line { Nm = nm, Weight = w });
                total += w;
            }
            for (int k = 0; k < lines.Count; k++) { Line l = lines[k]; l.Weight /= total; lines[k] = l; }
        } else {
            for (int nm = 380; nm <= 780; nm += 5) lines.Add(new Line { Nm = nm, Weight = Planck(nm, LampKelvin) });
            double total = 0;
            foreach (Line l in lines) total += l.Weight;
            for (int k = 0; k < lines.Count; k++) { Line l = lines[k]; l.Weight /= total; lines[k] = l; }
        }
        double cr = 0, cg = 0, cb = 0;
        for (int k = 0; k < lines.Count; k++) {
            Line l = lines[k];
            (double x, double y, double z) = Cmf(l.Nm);
            (double r, double g, double b) = kind == LightKind.White ? ToRgb(x, y, z) : LineRgb(l.Nm);
            l.R = r * l.Weight; l.G = g * l.Weight; l.B = b * l.Weight;
            lines[k] = l;
            cr += l.R; cg += l.G; cb += l.B;
        }
        double max = Math.Max(cr, Math.Max(cg, cb));
        for (int k = 0; k < lines.Count; k++) { Line l = lines[k]; l.R /= max; l.G /= max; l.B /= max; lines[k] = l; }
        colour = (cr / max, cg / max, cb / max);
        return lines;
    }

    // the spectrum of a light on the 1 nm grid (relative, the peak 1), for the monitor's plot
    public static double Spectrum(LightKind kind, double filterNm, double nm) {
        switch (kind) {
            case LightKind.Sodium: {
                double w = 0.35;                                                // the drawn line's half width (nm)
                return Math.Exp(-Sq((nm - SodiumD2) / w)) + 0.5 * Math.Exp(-Sq((nm - SodiumD1) / w));
            }
            case LightKind.Filter: {
                double sigma = FilterFwhm / 2.3548;
                return Math.Exp(-0.5 * Sq((nm - filterNm) / sigma)) * Planck(nm, LampKelvin) / Planck(filterNm, LampKelvin);
            }
            default:
                return Planck(nm, LampKelvin) / Planck(780, LampKelvin);
        }
    }

    private static double Sq(double x) => x * x;


    // ---- the colour seen: R(λ) over the light's spectrum ----

    // the colour of a film (linear RGB, the lamp's white = 1) in the light; for white light integrated over 380–780 nm
    // in 2 nm steps, for the others over their lines
    public static (double r, double g, double b) FilmColour(FilmKind film, double d, double cos0, LightKind kind, double filterNm, bool transmitted = false) {
        if (kind == LightKind.White) {
            double x = 0, y = 0, z = 0;
            for (int nm = 380; nm <= 780; nm += 2) {
                double s = Planck(nm, LampKelvin) * 2 / LampY, f = ThinFilmOptics.Reflectance(film, d, cos0, nm);
                if (transmitted) f = 1 - f;
                int i = nm - ThinFilmCie.First;
                x += s * f * ThinFilmCie.X[i]; y += s * f * ThinFilmCie.Y[i]; z += s * f * ThinFilmCie.Z[i];
            }
            return ToRgb(x, y, z);
        }
        List<Line> lines = Lines(kind, filterNm, out _);
        double r = 0, g = 0, b = 0;
        foreach (Line l in lines) {
            double f = ThinFilmOptics.Reflectance(film, d, cos0, l.Nm);
            if (transmitted) f = 1 - f;
            r += f * l.R; g += f * l.G; b += f * l.B;
        }
        return (r, g, b);
    }


    // ---- small matrix helpers ----

    private static double[] Mul(double[,] m, double[] v) {
        var o = new double[3];
        for (int r = 0; r < 3; r++) o[r] = m[r, 0] * v[0] + m[r, 1] * v[1] + m[r, 2] * v[2];
        return o;
    }

    private static double[,] Mul(double[,] a, double[,] b) {
        var o = new double[3, 3];
        for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) {
            double s = 0;
            for (int k = 0; k < 3; k++) s += a[r, k] * b[k, c];
            o[r, c] = s;
        }
        return o;
    }

    private static double[,] Inverse(double[,] m) {
        double a = m[0, 0], b = m[0, 1], c = m[0, 2], d = m[1, 0], e = m[1, 1], f = m[1, 2], g = m[2, 0], h = m[2, 1], i = m[2, 2];
        double det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
        return new[,] {
            { (e * i - f * h) / det, (c * h - b * i) / det, (b * f - c * e) / det },
            { (f * g - d * i) / det, (a * i - c * g) / det, (c * d - a * f) / det },
            { (d * h - e * g) / det, (b * g - a * h) / det, (a * e - b * d) / det },
        };
    }
}


// The colour table of a film in white light (thin_films_plan.md §3): linear RGB of the reflected light over the
// thickness (Steps entries from 0 to MaxNm) and the angle (Rows rows, cos θ₀ from 1 down to MinCos), the lamp's white
// = 1. The shader looks it up per pixel; the GPU's mipmaps average a pixel's range of thicknesses (no moiré on fine
// fringes). Beyond MaxNm the shader blends to the incoherent value per row (Far). Built row by row (Build), ≈ 30 ms a
// row in .NET.
public sealed class ColourLut {
    public const int Steps = 2048, Rows = 16;
    public const double MaxNm = 6000, MinCos = 0.25;
    public const int LambdaStep = 2;

    public readonly FilmKind Film;
    public readonly float[] Rgb = new float[3 * Steps * Rows];                 // row-major: [row][step][rgb]
    public readonly float[] Far = new float[3 * Rows];                         // the incoherent colour per row
    public int RowsDone { get; private set; }
    public bool Done => RowsDone >= Rows;

    public ColourLut(FilmKind film) { Film = film; }

    public static double StepNm => MaxNm / (Steps - 1);
    public static double RowCos(int row) => 1 - (1 - MinCos) * row / (Rows - 1);

    public void BuildAll() {
        while (!Done) BuildRow();
    }

    // the next row of the table
    public void BuildRow() {
        int row = RowsDone;
        if (row >= Rows) return;
        double cos0 = RowCos(row);
        var acc = new double[3 * Steps];
        double[,] m = ThinFilmColour.Balance();
        double fr = 0, fg = 0, fb = 0;
        for (int nm = 380; nm <= 780; nm += LambdaStep) {
            int i = nm - ThinFilmCie.First;
            double s = ThinFilmColour.Planck(nm, ThinFilmColour.LampKelvin) * LambdaStep / ThinFilmColour.LampY;
            double x = s * ThinFilmCie.X[i], y = s * ThinFilmCie.Y[i], z = s * ThinFilmCie.Z[i];
            double wr = m[0, 0] * x + m[0, 1] * y + m[0, 2] * z;
            double wg = m[1, 0] * x + m[1, 1] * y + m[1, 2] * z;
            double wb = m[2, 0] * x + m[2, 1] * y + m[2, 2] * z;

            double n1 = ThinFilmMedia.Layer(Film, nm), nOut = ThinFilmMedia.Surround(Film, nm);
            double c0 = Fresnel.CosIn(nOut, cos0), c1 = Fresnel.CosIn(n1, cos0);
            double rs = Fresnel.Rs(nOut, c0, n1, c1), rp = Fresnel.Rp(nOut, c0, n1, c1);
            // symmetric layer: r₁₂ = −r₀₁
            double as2 = rs * rs, ap2 = rp * rp;
            double fs = 0, fp = 0;
            if (Film != FilmKind.Soap) (fs, fp) = ThinFilmOptics.OuterFace(nOut, cos0);
            double dDelta = 4 * Math.PI * n1 * c1 * StepNm / nm;
            double cd = Math.Cos(dDelta), sd = Math.Sin(dDelta);
            double c = 1, sn = 0;                                               // cos δ, sin δ by rotation
            for (int k = 0; k < Steps; k++) {
                // Airy with r₀₁ r₁₂ = −r²: R = 2r²(1 − cos δ) / (1 + r⁴ − 2r² cos δ)
                double Rs = 2 * as2 * (1 - c) / (1 + as2 * as2 - 2 * as2 * c);
                double Rp = 2 * ap2 * (1 - c) / (1 + ap2 * ap2 - 2 * ap2 * c);
                if (Film != FilmKind.Soap) {
                    Rs = Airy.Stack(fs, Airy.Stack(Rs, fs));
                    Rp = Airy.Stack(fp, Airy.Stack(Rp, fp));
                }
                double R = 0.5 * (Rs + Rp);
                acc[3 * k] += wr * R; acc[3 * k + 1] += wg * R; acc[3 * k + 2] += wb * R;
                double nc = c * cd - sn * sd;
                sn = sn * cd + c * sd;
                c = nc;
                if ((k & 255) == 255) { double norm = 1 / Math.Sqrt(c * c + sn * sn); c *= norm; sn *= norm; }
            }
            double inc = ThinFilmOptics.ReflectanceIncoherent(Film, cos0, nm);
            fr += wr * inc; fg += wg * inc; fb += wb * inc;
        }
        int o = 3 * Steps * row;
        for (int k = 0; k < Steps; k++) {
            (double r, double g, double b) = ThinFilmColour.Displayable((acc[3 * k], acc[3 * k + 1], acc[3 * k + 2]));
            Rgb[o + 3 * k] = (float)r; Rgb[o + 3 * k + 1] = (float)g; Rgb[o + 3 * k + 2] = (float)b;
        }
        (double ir, double ig, double ib) = ThinFilmColour.Displayable((fr, fg, fb));
        Far[3 * row] = (float)ir; Far[3 * row + 1] = (float)ig; Far[3 * row + 2] = (float)ib;
        RowsDone++;
    }

    // the table at a thickness and angle (bilinear), for tests and the probe
    public (double r, double g, double b) At(double nm, double cos0) {
        double v = Math.Max(0, Math.Min(Rows - 1, (1 - cos0) / (1 - MinCos) * (Rows - 1)));
        int r0 = Math.Min((int)v, Rows - 2);
        double tv = v - r0;
        double u = Math.Max(0, Math.Min(Steps - 1, nm / StepNm));
        int k0 = Math.Min((int)u, Steps - 2);
        double tu = u - k0;
        double Sample(int ch) {
            double a = Rgb[3 * (Steps * r0 + k0) + ch] * (1 - tu) + Rgb[3 * (Steps * r0 + k0 + 1) + ch] * tu;
            double b = Rgb[3 * (Steps * (r0 + 1) + k0) + ch] * (1 - tu) + Rgb[3 * (Steps * (r0 + 1) + k0 + 1) + ch] * tu;
            return a * (1 - tv) + b * tv;
        }
        return (Sample(0), Sample(1), Sample(2));
    }
}
