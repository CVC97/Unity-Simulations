using System;


// "Vom Schatten zum Hologramm" (ginix_plan.md §10): a plane wave through a picture (the artificial tiger, purely
// absorbing or a pure phase object), propagated to a detector at the Fresnel number F = Δx²/(λz) per pixel, as at the
// beamline (Carlo, 2026-12-15: direct contrast at F ≈ 1); the picture is PicturePixels wide, so its own Fresnel number
// is PicturePixels² F. Only F matters: in units of the grid's sample the transfer function is exp(−iπ λz f²).
//
// The grid (Size² samples) holds the picture in its middle quarter (w = Size/4 samples) and the detector's window is its
// middle half. On the periodic grid a component that travels further than to the window's edge would wrap round and
// come in from the other side; really it leaves the detector. Those components are cut smoothly (a band limit that
// shrinks with the distance), so the window shows what a detector of that size records. The object's spectrum is
// computed once per object; every distance costs one inverse FFT. Below an object's F of ZoomFrom the pattern outgrows a window of
// twice the picture's width (the far field grows with z), so the window grows as √(ZoomFrom/F), with the rings: the grid's step grows with
// it, the picture is sampled anew and its spectrum computed for that step (one FFT more); the monitor states the scale.
public sealed class GinixFresnel {
    public readonly int Size, Window, Width;                                    // grid, window, the picture's width (samples)
    public const int PicturePixels = 256;                                       // the picture's width in pixels (F's pixel)
    public const double MinFresnel = 2e-6, MaxFresnel = 10;                     // per pixel; at MaxFresnel the contact image
    public const double ZoomFrom = 4;                                           // the object's F below which the window grows

    // the whole picture's Fresnel number w²/(λz)
    public static double ObjectFresnel(double fresnel) => (double)PicturePixels * PicturePixels * fresnel;

    public enum Kind { Absorbing, Phase }

    private readonly double[] spectrumRe, spectrumIm, re, im, contact, zoomRe, zoomIm;   // contact: |o|², a sample's mean
    private GinixObject obj;
    public bool Prepared { get; private set; }

    // a grid of size² samples (a power of two): 1024 for the picture at rest, 512 while it changes (the preview)
    public GinixFresnel(int size = 1024) {
        Size = size;
        Window = size / 2;
        Width = size / 4;
        int n = size * size;
        spectrumRe = new double[n]; spectrumIm = new double[n]; re = new double[n]; im = new double[n];
        contact = new double[n]; zoomRe = new double[n]; zoomIm = new double[n];
    }

    // the window's width in units of the picture's width: 2, growing below ZoomFrom with the far field's rings
    public static double WindowWidth(double fresnel) => 2 * Zoom(fresnel);
    public static double Zoom(double fresnel) {
        double whole = ObjectFresnel(Math.Max(fresnel, MinFresnel));
        return whole >= ZoomFrom ? 1 : Math.Sqrt(ZoomFrom / whole);
    }

    // the regimes by the pixel's Fresnel number, as at the beamline: the first fringe √(λz) = Δx/√F. Contact only at
    // z = 0 (MaxFresnel); direct contrast down to F = 0.1 (fringes up to ≈ 3 pixels, the picture still the object's);
    // below, the fringes of all edges overlap (holographic), until the whole picture's own F drops below 1 (far field)
    public static string Regime(double fresnel) =>
        fresnel >= MaxFresnel ? "contact" : fresnel >= 0.1 ? "edges" : ObjectFresnel(fresnel) >= 1 ? "holographic" : "farField";

    // a value from the page arrives as a float (SendMessage): 0.01 would be 0.0099999998, below the boundary
    public static double FromFloat(double f) {
        if (!(f > 0)) return f;
        int digits = Math.Max(0, Math.Min(15, 5 - (int)Math.Floor(Math.Log10(f))));   // six significant digits
        return Math.Round(f, digits);
    }

    // the object: absorbing (strength = the share of the intensity a black pixel absorbs, 0 … 1) or a phase object
    // (strength = the phase shift of a black pixel, rad); black = the full strength, white = none (inverted on request)
    public void Prepare(GinixImage image, Kind kind, double strength, bool invert) {
        // as a thin layer of a made-up material: δ k d = phase, 2 β k d = −ln T
        const double keV = 8, thickness = 1e-6;
        double k = XRay.WaveNumber(keV);
        double delta = 0, beta = 0;
        if (kind == Kind.Phase) delta = Math.Max(0, strength) / (k * thickness);
        else beta = -Math.Log(Math.Max(1e-6, 1 - Math.Min(1, Math.Max(0, strength)))) / (2 * k * thickness);
        obj = new GinixObject(image, invert, thickness, delta, beta, keV, Width);
        obj.Sample(Size, 1.0, 0, spectrumRe, spectrumIm, contact);              // o − 1, |o|² − 1, a sample = 1 length unit
        for (int i = 0; i < Size * Size; i++) {
            spectrumRe[i] += 1;                                                 // o
            contact[i] += 1;
        }
        Fft2D.Run(Fft2D.Forward(spectrumRe, spectrumIm, Size));
        Prepared = true;
    }

    // the picture sampled with a coarser step (the far field's growing window) and its spectrum
    private void Resample(double step) {
        obj.Sample(Size, step, 0, zoomRe, zoomIm);
        for (int i = 0; i < Size * Size; i++) zoomRe[i] += 1;
        Fft2D.Run(Fft2D.Forward(zoomRe, zoomIm, Size));
    }

    // the intensity in the window (Window² values, row 0 at the top) at the Fresnel number; at F ≥ MaxFresnel the
    // contact image itself
    public void Propagate(double fresnel, float[] window) {
        if (!Prepared) throw new InvalidOperationException("GinixFresnel: Prepare first");
        int o = (Size - Window) / 2;
        if (fresnel >= MaxFresnel) {
            for (int j = 0; j < Window; j++) for (int i = 0; i < Window; i++) window[j * Window + i] = (float)contact[(j + o) * Size + i + o];
            return;
        }
        fresnel = Math.Max(fresnel, MinFresnel);
        double step = Zoom(fresnel);                                            // the grid's step, in the base sample
        double[] sre = spectrumRe, sim = spectrumIm;
        if (step > 1) {
            Resample(step);
            sre = zoomRe;
            sim = zoomIm;
        }
        double lambdaZ = (double)Width * Width / ObjectFresnel(fresnel);        // λz in base samples²
        double[] f = Fft.Frequencies(Size, step);
        // the band limit: a component of frequency f travels λz f; beyond the window's far edge seen from the picture's
        // far edge ((window + picture)/2) it can't reach the window any more
        double fCut = (Window * step + Width) / 2.0 / lambdaZ;
        var kr = new double[Size];
        var ki = new double[Size];
        for (int i = 0; i < Size; i++) {
            double a = Math.Abs(f[i]) / fCut;
            double cut = a <= 0.85 ? 1 : a >= 1 ? 0 : 0.5 + 0.5 * Math.Cos(Math.PI * (a - 0.85) / 0.15);
            double ph = -Math.PI * lambdaZ * f[i] * f[i];
            kr[i] = cut * Math.Cos(ph);
            ki[i] = cut * Math.Sin(ph);
        }
        for (int j = 0; j < Size; j++) {
            for (int i = 0; i < Size; i++) {
                int k = j * Size + i;
                double ar = kr[i] * kr[j] - ki[i] * ki[j], ai = kr[i] * ki[j] + ki[i] * kr[j];
                re[k] = sre[k] * ar - sim[k] * ai;
                im[k] = sre[k] * ai + sim[k] * ar;
            }
        }
        // the zero frequency (the plane wave itself) is never cut
        re[0] = sre[0];
        im[0] = sim[0];
        Fft2D.Run(Fft2D.Inverse(re, im, Size));
        for (int j = 0; j < Window; j++) {
            for (int i = 0; i < Window; i++) {
                int k = (j + o) * Size + i + o;
                window[j * Window + i] = (float)(re[k] * re[k] + im[k] * im[k]);
            }
        }
    }
}
