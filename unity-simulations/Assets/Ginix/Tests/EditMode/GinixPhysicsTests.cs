using System;
using System.Numerics;
using NUnit.Framework;


// The GINIX physics (ginix_plan.md §3): the port of Carlo's carpet repository against carpet.py's own numbers, the
// sign, the Fresnel scaling against direct Fresnel integrals, the object's path against a brute-force propagation,
// the carpet, the materials. Also run outside Unity with `dotnet test` (design notes §11). The reference numbers were
// generated once with carpet.py in Carlo's venv (2026-12-11, xraylib 4.3).
public class GinixPhysicsTests {
    private const double ZDet = 5.23167;

    private static GinixLattice CarpetLattice(double keV) {
        (double delta, double beta) = GinixMaterials.Index("Si", keV);
        return new GinixLattice { Wavelength = XRay.Wavelength(keV), Delta = delta, Beta = beta };
    }

    // carpet.py: TwoDistanceCarpet(energy, binning = 8, z_det = 5.23167, z_lat, z_obj, source_size).visibility(plane)
    private static readonly (double zl, double zo, double keV, double source, double visObject, double visDetector)[] CarpetVisibilities = {
        (0.009071, 0.15, 8, 0.0, 0.9996009416, 0.9703344832),
        (0.009071, 0.15, 8, 5e-07, 0.8219571846, 0.8092326230),
        (0.009071, 0.15, 8, 1e-06, 0.5047472253, 0.4854592671),
        (0.009071, 0.15, 10, 0.0, 0.9613567924, 0.9648171958),
        (0.009071, 0.15, 10, 5e-07, 0.7058403258, 0.6963828502),
        (0.009071, 0.15, 10, 1e-06, 0.3893685896, 0.3728797577),
        (1.733, 3.467, 8, 0.0, 0.5241222856, 0.9345114069),
        (1.733, 3.467, 8, 5e-07, 0.4979753793, 0.9269538798),
        (1.733, 3.467, 8, 1e-06, 0.4549094260, 0.9086304960),
        (1.733, 3.467, 10, 0.0, 0.4127176035, 0.5899537442),
        (1.733, 3.467, 10, 5e-07, 0.4013787622, 0.5675063808),
        (1.733, 3.467, 10, 1e-06, 0.3905534648, 0.5327055233),
    };

    // the carpet app's resolution: the physical pixel 3.76 µm projected back, the source s (z − z_L)/z
    private static double CarpetVisibility(GinixLattice lat, double zl, double z, double source) {
        double pixel = 3.76e-6 * zl / ZDet;
        double[] p = lat.ProfileAt(GinixLattice.EffectiveDistance(zl, z), pixel, source * (z - zl) / z, out _);
        return GinixLattice.Visibility(p);
    }


    // ---- the port against carpet.py ----

    [Test]
    public void VisibilitiesMatchCarpetPy() {
        foreach (var c in CarpetVisibilities) {
            GinixLattice lat = CarpetLattice(c.keV);
            Assert.That(CarpetVisibility(lat, c.zl, c.zo, c.source), Is.EqualTo(c.visObject).Within(1e-6), $"object {c}");
            Assert.That(CarpetVisibility(lat, c.zl, ZDet, c.source), Is.EqualTo(c.visDetector).Within(1e-6), $"detector {c}");
        }
    }

    // get_lattice_at(plane, nx = 16)[row]: pixel centres (i − nx/2) p_lat with the binned pixel, the physical one as blur
    [Test]
    public void ImagesMatchCarpetPy() {
        double[] detectorRow3 = { 0.5775527457, 0.5340300841, 0.491137818, 0.4497945912, 0.4109910531, 0.3758237473, 0.3454321925,
            0.3208654459, 0.3029005227, 0.2919607062, 0.288183455, 0.2915597586, 0.302141377, 0.3202429932, 0.3464651602, 0.3815173386 };
        double[] objectRow5 = { 0.4599357532, 0.4320577929, 0.4048340544, 0.379145903, 0.3556432898, 0.3348724015, 0.3174599858,
            0.3042362957, 0.2961904401, 0.2942996418, 0.2993233243, 0.3116144468, 0.3310933129, 0.3574412998, 0.3903528574, 0.429756168 };
        GinixLattice lat = CarpetLattice(8);
        const double zl = 0.009071, zo = 0.15, source = 0.5e-6;
        foreach ((double z, int row, double[] expected) in new[] { (ZDet, 3, detectorRow3), (zo, 5, objectRow5) }) {
            double pixel = 3.76e-6 * zl / ZDet, src = source * (z - zl) / z;
            int n = lat.Sampling(Math.Max(pixel, src));
            lat.CellFactors(GinixLattice.EffectiveDistance(zl, z), n, pixel, src, out double[][] L, out double[][] R);
            double pLat = 8 * 3.76e-6 * zl / ZDet;
            double x = (row - 8) * pLat;
            for (int j = 0; j < 16; j++) {
                double y = (j - 8) * pLat, value = 0;
                for (int k = 0; k < 4; k++) value += lat.SamplePeriodic(L[k], x) * lat.SamplePeriodic(R[k], y);
                Assert.That(value, Is.EqualTo(expected[j]).Within(1e-7), $"z = {z}, pixel {j}");
            }
        }
    }

    [Test]
    public void ProfileMatchesCarpetPy() {
        GinixLattice lat = CarpetLattice(8);
        double zl = 0.009071, pixel = 3.76e-6 * zl / ZDet, src = 0.5e-6 * (ZDet - zl) / ZDet;
        double[] p = lat.ProfileAt(GinixLattice.EffectiveDistance(zl, ZDet), pixel, src, out int n);
        Assert.That(n, Is.EqualTo(2048));
        Assert.That(p[0], Is.EqualTo(0.19663024077316055).Within(1e-9));
        Assert.That(p[n / 3], Is.EqualTo(0.19750821050389963).Within(1e-9));
        Assert.That(p[n / 2], Is.EqualTo(0.9848476176617424).Within(1e-9));
    }

    // the carpet's four-FFT profile equals the full separable one; carpet columns equal single-position profiles
    [Test]
    public void CarpetColumnsAreSinglePositionProfiles() {
        GinixLattice lat = CarpetLattice(8);
        foreach ((double zEff, double pixel, double src) in new[] { (0.005, 1e-8, 0.0), (0.3, 6e-9, 2e-7), (0.9, 1.2e-6, 4e-7) }) {
            double[] full = lat.ProfileAt(zEff, pixel, src, out int n);
            double[] fast = lat.ProfileFast(zEff, n, pixel, src);
            for (int i = 0; i < n; i += 7) Assert.That(fast[i], Is.EqualTo(full[i]).Within(1e-10));
        }
        var s = new GinixSetup { LatticeZ = 1.733, ObjectZ = 3.467, ObjectOn = false, SourceFwhm = 0 };
        GinixCarpetResult carpet = GinixCarpet.Compute(s, "object", "object", 1.8, 5.0, 24, 64);
        for (int c = 0; c < carpet.Columns; c += 5) {
            double z = carpet.Positions[c];
            Assert.That(carpet.Visibility[c], Is.EqualTo(CarpetVisibility(lat, 1.733, z, 0)).Within(1e-9), $"column {c}");
        }
        GinixCarpetResult fan = GinixCarpet.Compute(s, "lattice", "detector", 0.5, 3.0, 12, 32);
        for (int c = 0; c < fan.Columns; c += 3) {
            Assert.That(fan.Visibility[c], Is.EqualTo(CarpetVisibility(lat, fan.Positions[c], ZDet, 0)).Within(1e-9), $"fan column {c}");
        }
        // the Talbot orders in the scan: the first behind 1.733 m at 2.761 m (carpet.py)
        Assert.That(carpet.OrderPositions.Length, Is.EqualTo(1));
        Assert.That(carpet.OrderPositions[0], Is.EqualTo(2.7609938817939517).Within(1e-9));
    }

    // carpet.py: talbot_object_positions() and talbot_positions("detector") at z_L = 1.733 m, 8 keV
    [Test]
    public void TalbotPositionsMatchCarpetPy() {
        GinixLattice lat = CarpetLattice(8);
        double[] objects = lat.TalbotObjectPositions(1.733);
        Assert.That(objects, Is.EqualTo(new[] { 2.7609938817939517, 6.786894856067745 }).Within(1e-9));
        (int order, double z)[] lattices = lat.TalbotLatticePositions(ZDet);
        double[] expected = { 0.7538759222627744, 2.313857406276362, 2.9178125937236383, 4.477794077737226 };
        int[] orders = { 1, 2, 2, 1 };
        Assert.That(lattices.Length, Is.EqualTo(4));
        for (int i = 0; i < 4; i++) {
            Assert.That(lattices[i].z, Is.EqualTo(expected[i]).Within(1e-9));
            Assert.That(lattices[i].order, Is.EqualTo(orders[i]));
        }
    }

    // at z_eff = z_T/2 the intensity is the transmission's |t|² shifted by half a period in x and y (carpet notes)
    [Test]
    public void HalfTalbotImageIsTheTransmissionShifted() {
        GinixLattice lat = CarpetLattice(8);
        const int n = 4096;
        lat.CellFactors(lat.TalbotDistance / 2, n, 0, 0, out double[][] L, out double[][] R);
        (Complex tStr, Complex tSq) = lat.Transmissions;
        double g = lat.Period, b = lat.LineWidth;
        var rng = new Random(3);
        for (int k = 0; k < 200; k++) {
            int i = rng.Next(n), j = rng.Next(n);
            double x = (i + 0.5) * g / n, y = (j + 0.5) * g / n;
            double xs = (x + g / 2) % g, ys = (y + g / 2) % g;
            if (Math.Abs(xs - b) < 2 * g / n || Math.Abs(ys - b) < 2 * g / n || xs < 2 * g / n || ys < 2 * g / n) continue;   // edges
            bool gap = xs >= b && ys >= b;
            Complex t = gap ? tSq : tStr;
            double expected = t.Magnitude * t.Magnitude;
            double value = 0;
            for (int f = 0; f < 4; f++) value += L[f][i] * R[f][j];
            Assert.That(value, Is.EqualTo(expected).Within(2e-3), $"({i}, {j})");
        }
    }


    // ---- geometry ----

    [Test]
    public void GeometryAtTheDefaults() {
        var s = new GinixSetup();
        var geo = new GinixGeometry(s);
        Assert.That(s.Wavelength, Is.EqualTo(1.549802e-10).Within(1e-15));
        Assert.That(geo.ObjectToDetector.Magnification, Is.EqualTo(34.878).Within(1e-3));
        Assert.That(geo.ObjectToDetector.EffectiveDistance, Is.EqualTo(0.15 * (ZDet - 0.15) / ZDet).Within(1e-12));
        Assert.That(geo.PixelAtObject, Is.EqualTo(8.6244e-7).Within(1e-10));
        Assert.That(geo.ObjectToDetector.FresnelPixel, Is.EqualTo(0.03294).Within(1e-4));
        Assert.That(geo.FieldOfViewObject, Is.EqualTo(1.7663e-3).Within(1e-7));
        Assert.That(geo.Talbot, Is.EqualTo(1.29049).Within(1e-4));
        Assert.That(geo.LatticeToDetector.Magnification, Is.EqualTo(576.75).Within(0.01));
        Assert.That(geo.PeriodAtObject, Is.EqualTo(165.36e-6).Within(1e-8));
        Assert.That(geo.LatticeToObject.OverTalbot, Is.EqualTo(0.009071 * (0.15 - 0.009071) / 0.15 / 1.29049).Within(1e-5));
        Assert.That(geo.LatticePhase / Math.PI, Is.EqualTo(0.84).Within(0.005), "8.5 µm Si at 8 keV");
        Assert.That(geo.LatticeAbsorption, Is.EqualTo(0.12).Within(0.005));
        Assert.That(geo.FinestFringe, Is.EqualTo(4.75e-6).Within(0.05e-6));
    }


    // ---- the sign and the scaling ----

    // a weak phase edge: a bright fringe on the vacuum side, a dark one inside the material (carpet notes, the TIE)
    [Test]
    public void BrightFringeOnTheVacuumSide() {
        const int size = 1024;                                                  // a sharp edge: picture pixels finer than the grid
        var grey = new byte[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) grey[y * size + x] = (byte)(x < size / 2 ? 0 : 255);
        var s = new GinixSetup {
            LatticeOn = false, ObjectMaterial = "C", ObjectThickness = 0.5e-6, ObjectWidth = 1.2e-3, SourceFwhm = 0,
            Image = new GinixImage(size, grey),
        };
        const int n = 1024;
        GinixHologramResult r = GinixHologram.Compute(s, n);
        int row = n / 2, edge = n / 2;                                          // the edge at x = 0
        double vacuum = 0, material = 0;
        for (int i = edge; i < edge + 4; i++) vacuum = Math.Max(vacuum, r.Detector[row * n + i] - 1);
        for (int i = edge - 4; i < edge; i++) material = Math.Min(material, r.Detector[row * n + i] - 1);
        Assert.That(vacuum, Is.GreaterThan(0.01), "bright on the vacuum side");
        Assert.That(material, Is.LessThan(-0.01), "dark in the material");
    }

    // source → plane 1 → plane 2 → detector in 1D: Fresnel scaling with TF propagators against the direct Fresnel
    // integrals of the spherical wave (with the quadratic phases), each step by brute force
    [Test]
    public void FresnelScalingInTwoStepsMatchesDirectIntegrals() {
        double lambda = XRay.Wavelength(8), k = 2 * Math.PI / lambda;
        const double z1 = 0.01, z2 = 0.05, z3 = 0.2;
        Complex T1(double x) => Complex.Exp(new Complex(-0.02, 1.0) * Math.Exp(-x * x / (3e-6 * 3e-6))) * Window(x, 11e-6);
        Complex T2(double x) => Complex.Exp(new Complex(-0.01, 0.5) * Math.Exp(-(x - 10e-6) * (x - 10e-6) / (20e-6 * 20e-6)));

        // scaled: plane-1 coordinates, TF over z_eff12; plane 2 at M12 × the same grid, TF over z_eff23
        const int n = 8192;
        double dx = 60e-6 / n, m12 = z2 / z1, m23 = z3 / z2;
        var re = new double[n];
        var im = new double[n];
        for (int i = 0; i < n; i++) {
            Complex t = T1((i - n / 2) * dx);
            re[i] = t.Real;
            im[i] = t.Imaginary;
        }
        Propagate1D(re, im, dx, lambda, z1 * (z2 - z1) / z2);
        for (int i = 0; i < n; i++) {
            Complex a = new Complex(re[i], im[i]) * T2((i - n / 2) * dx * m12) / Math.Sqrt(m12);
            re[i] = a.Real;
            im[i] = a.Imaginary;
        }
        Propagate1D(re, im, dx * m12, lambda, z2 * (z3 - z2) / z3);

        // direct: ψ1 = t1 e^{ikx²/2z1} on a fine grid; to plane 2 by the Fresnel integral; × t2; to the detector points
        double h = 10e-9;
        int n1 = (int)(30e-6 / h), n2 = (int)(150e-6 / h);
        var psi1 = new Complex[n1];
        for (int i = 0; i < n1; i++) {
            double x = (i - n1 / 2) * h;
            psi1[i] = T1(x) * Complex.Exp(Complex.ImaginaryOne * k * x * x / (2 * z1));
        }
        var psi2 = new Complex[n2];
        Complex norm12 = Complex.Sqrt(1 / (Complex.ImaginaryOne * lambda * (z2 - z1))) * h;
        for (int j = 0; j < n2; j++) {
            double X = (j - n2 / 2) * h;
            Complex sum = 0;
            for (int i = 0; i < n1; i++) {
                double d = X - (i - n1 / 2) * h;
                sum += psi1[i] * Complex.Exp(Complex.ImaginaryOne * k * d * d / (2 * (z2 - z1)));
            }
            psi2[j] = sum * norm12 * T2(X);
        }
        Complex norm23 = Complex.Sqrt(1 / (Complex.ImaginaryOne * lambda * (z3 - z2))) * h;
        double worst = 0;
        for (int p = -40; p <= 40; p++) {
            int i = n / 2 + p * 64;                                             // detector points on the scaled grid
            double Y = (i - n / 2) * dx * m12 * m23;
            Complex sum = 0;
            for (int j = 0; j < n2; j++) {
                double d = Y - (j - n2 / 2) * h;
                sum += psi2[j] * Complex.Exp(Complex.ImaginaryOne * k * d * d / (2 * (z3 - z2)));
            }
            double direct = (sum * norm23).Magnitude;
            direct *= direct;
            double scaled = (re[i] * re[i] + im[i] * im[i]) / m23;
            worst = Math.Max(worst, Math.Abs(direct - scaled));
        }
        Assert.That(worst, Is.LessThan(2e-3), "intensity at the detector, both ways");
    }

    // a smooth aperture (both ways the same physics: no truncated spherical wave)
    private static double Window(double x, double r) {
        double t = Math.Abs(x) / r;
        return t >= 1 ? 0 : Math.Pow(Math.Cos(0.5 * Math.PI * t), 2);
    }

    private static void Propagate1D(double[] re, double[] im, double dx, double lambda, double z) {
        int n = re.Length;
        Fft fft = Fft.Of(n);
        fft.Forward(re, im);
        double[] f = Fft.Frequencies(n, dx);
        for (int i = 0; i < n; i++) {
            double ph = -Math.PI * lambda * z * f[i] * f[i];
            double c = Math.Cos(ph), s = Math.Sin(ph), a = re[i], b = im[i];
            re[i] = a * c - b * s;
            im[i] = a * s + b * c;
        }
        fft.Inverse(re, im);
    }


    // ---- the object's path ----

    // u + u(o − 1) against a brute-force propagation of u·o on the grid: with a whole number of periods in the window
    // the lattice's field is periodic on the grid, so P[u] there equals the 1D field at the detector, and the cross
    // terms must agree exactly
    [Test]
    public void ObjectPathMatchesBruteForce() {
        const int n = 256;
        var probe = new GinixSetup();
        var s = new GinixSetup {
            LatticeZ = 8 * probe.Period * ZDet / probe.Window, SourceFwhm = 0, ObjectWidth = 0.4e-3,
            Image = Tiger(64), ObjectMaterial = "Au", ObjectThickness = 1e-6,
        };
        GinixHologramResult both = GinixHologram.Compute(s, n);
        Assert.That(both.GridSize, Is.EqualTo(n), "no padding for this object");
        GinixSetup latticeOnly = s.Clone();
        latticeOnly.ObjectOn = false;
        GinixHologramResult lat = GinixHologram.Compute(latticeOnly, n);

        // brute force on the grid
        double zL = s.LatticeZ, zO = s.ObjectZ, zD = s.DetectorZ, dx = s.Window * zO / zD / n, dxLat = dx * zL / zO;
        GinixLattice lattice = s.MakeLattice();
        var sre = new double[n]; var sim = new double[n];
        GinixHologram.SampledField(lattice, GinixLattice.EffectiveDistance(zL, zO), dxLat, n, sre, sim);
        var dre = new double[n]; var dim = new double[n];
        GinixHologram.SampledField(lattice, GinixLattice.EffectiveDistance(zL, zD), dxLat, n, dre, dim);
        (Complex tStr, Complex tSq) = lattice.Transmissions;
        Complex c = tSq - tStr;
        (double delta, double beta) = s.ObjectIndex;
        var obj = new GinixObject(s.Image, false, s.ObjectThickness, delta, beta, s.EnergyKeV, s.ObjectWidth);
        var ore = new double[n * n]; var oim = new double[n * n];
        obj.Sample(n, dx, 0, ore, oim);
        var ure = new double[n * n]; var uim = new double[n * n];               // u
        var wre = new double[n * n]; var wim = new double[n * n];               // u o
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) {
            Complex u = tStr + c * new Complex(sre[i], sim[i]) * new Complex(sre[j], sim[j]);
            Complex w = u * (1 + new Complex(ore[j * n + i], oim[j * n + i]));
            ure[j * n + i] = u.Real; uim[j * n + i] = u.Imaginary;
            wre[j * n + i] = w.Real; wim[j * n + i] = w.Imaginary;
        }
        double zEff = GinixLattice.EffectiveDistance(zO, zD);
        Propagate2D(ure, uim, n, dx, s.Wavelength, zEff);
        Propagate2D(wre, wim, n, dx, s.Wavelength, zEff);
        // P[u] on the grid is the 1D field at the detector (Fresnel scaling composed, periodic)
        double fieldError = 0;
        for (int j = 0; j < n; j += 5) for (int i = 0; i < n; i += 3) {
            Complex uD = tStr + c * new Complex(dre[i], dim[i]) * new Complex(dre[j], dim[j]);
            fieldError = Math.Max(fieldError, (uD - new Complex(ure[j * n + i], uim[j * n + i])).Magnitude);
        }
        Assert.That(fieldError, Is.LessThan(1e-9), "the lattice's field at the detector, both ways");

        var cross = new double[n * n];
        for (int k = 0; k < n * n; k++) {
            cross[k] = wre[k] * wre[k] + wim[k] * wim[k] - (ure[k] * ure[k] + uim[k] * uim[k]);
        }
        Blur2D(cross, n, dx);
        double worst = 0;
        for (int k = 0; k < n * n; k++) worst = Math.Max(worst, Math.Abs(both.Detector[k] - lat.Detector[k] - cross[k]));
        Assert.That(worst, Is.LessThan(1e-5), "the object's terms on the detector");
    }

    private static void Propagate2D(double[] re, double[] im, int n, double dx, double lambda, double z) {
        Fft2D.Run(Fft2D.Forward(re, im, n));
        double[] f = Fft.Frequencies(n, dx);
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) {
            double ph = -Math.PI * lambda * z * (f[i] * f[i] + f[j] * f[j]);
            double c = Math.Cos(ph), s = Math.Sin(ph), a = re[j * n + i], b = im[j * n + i];
            re[j * n + i] = a * c - b * s;
            im[j * n + i] = a * s + b * c;
        }
        Fft2D.Run(Fft2D.Inverse(re, im, n));
    }

    private static void Blur2D(double[] x, int n, double dx) {
        var im = new double[n * n];
        Fft2D.Run(Fft2D.Forward(x, im, n));
        double[] f = Fft.Frequencies(n, dx);
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) {
            double h = GinixLattice.Sinc(f[i] * dx) * GinixLattice.Sinc(f[j] * dx);
            x[j * n + i] *= h;
            im[j * n + i] *= h;
        }
        Fft2D.Run(Fft2D.Inverse(x, im, n));
    }

    // a stand-in for the tiger: stripes in an ellipse, black on white
    private static GinixImage Tiger(int size) {
        var g = new byte[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) {
            double u = (x + 0.5) / size - 0.5, v = (y + 0.5) / size - 0.5;
            bool inside = u * u / 0.16 + v * v / 0.06 < 1;
            bool stripe = Math.Sin(40 * u + 6 * v) > 0.2;
            g[y * size + x] = (byte)(inside && stripe ? 0 : inside ? 160 : 255);
        }
        return new GinixImage(size, g);
    }

    // propagation conserves the integral of the intensity: the detector's mean equals the object plane's
    [Test]
    public void IntensityIsConserved() {
        foreach (bool lattice in new[] { false, true }) {
            var probe = new GinixSetup();
            var s = new GinixSetup {
                LatticeOn = lattice, LatticeZ = 8 * probe.Period * ZDet / probe.Window, SourceFwhm = 300e-9,
                Image = Tiger(128), ObjectWidth = 0.6e-3,
            };
            GinixHologramResult r = GinixHologram.Compute(s, 256);
            double a = 0, b = 0;
            for (int k = 0; k < r.Detector.Length; k++) { a += r.ObjectIntensity[k]; b += r.Detector[k]; }
            if (!lattice) {
                // what is propagated is the pixel-averaged field o, whose |o|² is a little below the mean of |o|² shown at
                // the object plane (edges): the propagation itself conserves |o|²
                (double delta, double beta) = s.ObjectIndex;
                var o = new GinixObject(s.Image, false, s.ObjectThickness, delta, beta, s.EnergyKeV, s.ObjectWidth);
                var re = new double[256 * 256];
                var im = new double[256 * 256];
                o.Sample(256, r.Dx, 0, re, im);
                a = 0;
                for (int k = 0; k < re.Length; k++) a += (1 + re[k]) * (1 + re[k]) + im[k] * im[k];
            }
            // with the lattice the object plane multiplies the exact lattice intensity by the mean |o|², the detector's
            // object terms use the lattice's field band-limited to the grid and the pixel-averaged o: equal to the share
            // of the finest fringes and edges the grid can't hold (≈ 10⁻³)
            Assert.That(b / r.Detector.Length, Is.EqualTo(a / r.Detector.Length).Within(lattice ? 2e-3 : 1e-6), lattice ? "with the lattice" : "the object alone");
        }
    }

    // without lattice and object the detector is flat; a lattice of no thickness changes nothing
    [Test]
    public void EmptyBeamIsFlatAndAThinLatticeIsNone() {
        var empty = new GinixSetup { LatticeOn = false, ObjectOn = false, Image = Tiger(32) };
        GinixHologramResult r = GinixHologram.Compute(empty, 64);
        foreach (float v in r.Detector) Assert.That(v, Is.EqualTo(1).Within(1e-6));
        foreach (float v in r.ObjectIntensity) Assert.That(v, Is.EqualTo(1).Within(1e-6));

        var thin = new GinixSetup { LatticeThickness = 0, Image = Tiger(64) };
        var none = thin.Clone();
        none.LatticeOn = false;
        GinixHologramResult a = GinixHologram.Compute(thin, 128), b = GinixHologram.Compute(none, 128);
        for (int k = 0; k < a.Detector.Length; k++) Assert.That(a.Detector[k], Is.EqualTo(b.Detector[k]).Within(1e-6));
    }

    // a phase object (carbon, ≈ 1 rad, 0.3 % absorbed) is nearly invisible in its own plane and shows in the hologram
    [Test]
    public void PhaseObjectShowsOnlyInTheHologram() {
        var s = new GinixSetup { LatticeOn = false, ObjectMaterial = "C", ObjectThickness = 3.4e-6, ObjectWidth = 1e-3, Image = Tiger(256) };
        GinixHologramResult r = GinixHologram.Compute(s, 256);
        double minO = double.MaxValue, minD = double.MaxValue, maxD = double.MinValue, minPhase = 0;
        for (int k = 0; k < r.Detector.Length; k++) {
            minO = Math.Min(minO, r.ObjectIntensity[k]);
            minD = Math.Min(minD, r.Detector[k]);
            maxD = Math.Max(maxD, r.Detector[k]);
            minPhase = Math.Min(minPhase, r.ObjectPhase[k]);
        }
        Assert.That(minO, Is.GreaterThan(0.99), "in its own plane");
        Assert.That(maxD - minD, Is.GreaterThan(0.1), "in the hologram");
        Assert.That(minPhase, Is.EqualTo(-1.0).Within(0.05), "its phase");
    }


    // ---- materials and the FFT ----

    [Test]
    public void MaterialsMatchXraylib() {
        // xraylib 4.3 Refractive_Index (δ = 1 − Re n, β = Im n)
        (string key, double keV, double delta, double beta)[] reference = {
            ("Si", 8.0, 7.672384e-06, 1.858908e-07), ("Au", 8.0, 4.738506e-05, 4.936740e-06), ("Ta", 8.0, 4.026638e-05, 3.373641e-06),
            ("Au", 17.5, 1.022709e-05, 1.204808e-06), ("Ta", 12.0, 1.793076e-05, 3.227959e-06), ("Si", 11.9, 3.442095e-06, 3.937351e-08),
        };
        foreach (var r in reference) {
            (double d, double b) = GinixMaterials.Index(r.key, r.keV);
            Assert.That(d, Is.EqualTo(r.delta).Within(1e-4).Percent, $"δ {r.key} {r.keV}");     // the reference's 7 digits
            Assert.That(b, Is.EqualTo(r.beta).Within(1e-4).Percent, $"β {r.key} {r.keV}");
        }
        // between table points: within 1 % of xraylib away from edges
        (double d2, double b2) = GinixMaterials.Index("Au", 12.35);
        Assert.That(d2, Is.EqualTo(1.869581e-05).Within(1).Percent);
        Assert.That(b2, Is.EqualTo(2.626138e-06).Within(1).Percent);
        // the Au L3 edge (11.919 keV) stays a step: β more than doubles within 0.1 keV
        Assert.That(GinixMaterials.Index("Au", 12.0).beta / GinixMaterials.Index("Au", 11.9).beta, Is.GreaterThan(2));
        Assert.That(GinixMaterials.Find("PS"), Is.Not.Null);
    }

    // a custom material with tantalum's δ and β gives tantalum's hologram; δ and β stay as given at another energy
    [Test]
    public void CustomMaterialIsItsDeltaAndBeta() {
        var ta = new GinixSetup { LatticeOn = false, Image = Tiger(64) };
        (double delta, double beta) = ta.ObjectIndex;
        GinixSetup custom = ta.Clone();
        custom.ObjectMaterial = GinixSetup.CustomMaterial;
        custom.ObjectDelta = delta;
        custom.ObjectBeta = beta;
        GinixHologramResult a = GinixHologram.Compute(ta, 128), b = GinixHologram.Compute(custom, 128);
        for (int k = 0; k < a.Detector.Length; k++) Assert.That(b.Detector[k], Is.EqualTo(a.Detector[k]).Within(1e-7));
        custom.EnergyKeV = 12;
        Assert.That(custom.ObjectIndex, Is.EqualTo((delta, beta)));
    }

    // ---- Vom Schatten zum Hologramm (GinixFresnel) ----

    private static (double min, double max, double mean) Stats(float[] a) {
        double min = double.MaxValue, max = double.MinValue, sum = 0;
        foreach (float v in a) { min = Math.Min(min, v); max = Math.Max(max, v); sum += v; }
        return (min, max, sum / a.Length);
    }

    // at contact the picture itself: an absorbing tiger's black transmits 1 − A, a phase tiger is invisible; further out
    // the phase tiger appears in its fringes; the intensity is conserved while nothing leaves the window
    [Test]
    public void ShadowBecomesHologram() {
        var f = new GinixFresnel(512);
        var w = new float[f.Window * f.Window];
        GinixImage tiger = Tiger(256);

        f.Prepare(tiger, GinixFresnel.Kind.Absorbing, 0.6, false);
        f.Propagate(GinixFresnel.MaxFresnel, w);
        (double min, double max, double mean0) = Stats(w);
        Assert.That(min, Is.EqualTo(0.4).Within(1e-3), "black transmits 40 %");
        Assert.That(max, Is.EqualTo(1).Within(1e-6));
        // conserved between two planes while nothing leaves the window (the contact image is the mean of |o|² over a
        // sample, what propagates the sample's mean o: their edges differ by a little)
        f.Propagate(0.15, w);
        double mean1 = Stats(w).mean;
        Assert.That(mean1, Is.EqualTo(mean0).Within(1e-3));
        f.Propagate(0.015, w);
        Assert.That(Stats(w).mean, Is.EqualTo(mean1).Within(1e-5), "conserved");

        f.Prepare(tiger, GinixFresnel.Kind.Phase, 1.0, false);
        f.Propagate(GinixFresnel.MaxFresnel, w);
        (min, max, _) = Stats(w);
        Assert.That(max - min, Is.LessThan(0.02), "a phase object at contact: (nearly) nothing");
        f.Propagate(1.5, w);
        double nearly = Stats(w).max - Stats(w).min;
        f.Propagate(0.0015, w);
        (min, max, _) = Stats(w);
        Assert.That(max - min, Is.GreaterThan(0.3), "holographic: the phase tiger in its fringes");
        Assert.That(max - min, Is.GreaterThan(3 * nearly));
        Assert.That(min, Is.GreaterThanOrEqualTo(0));
    }

    [Test]
    public void FresnelRegimes() {
        Assert.That(GinixFresnel.Regime(GinixFresnel.MaxFresnel), Is.EqualTo("contact"));
        Assert.That(GinixFresnel.Regime(1), Is.EqualTo("edges"));
        Assert.That(GinixFresnel.Regime(GinixFresnel.FromFloat(0.1f)), Is.EqualTo("edges"));
        Assert.That(GinixFresnel.Regime(0.05), Is.EqualTo("holographic"));
        Assert.That(GinixFresnel.Regime(1e-3), Is.EqualTo("holographic"));
        Assert.That(GinixFresnel.Regime(1e-5), Is.EqualTo("farField"));
        Assert.That(GinixFresnel.ObjectFresnel(1.0 / 65536), Is.EqualTo(1).Within(1e-12), "the whole picture: 256 pixels");
    }

    [Test]
    public void FftMatchesTheDefinition() {
        const int n = 64;
        var rng = new Random(1);
        var re = new double[n]; var im = new double[n];
        for (int i = 0; i < n; i++) { re[i] = rng.NextDouble() - 0.5; im[i] = rng.NextDouble() - 0.5; }
        var x = new Complex[n];
        for (int i = 0; i < n; i++) x[i] = new Complex(re[i], im[i]);
        Fft.Of(n).Forward(re, im);
        for (int k = 0; k < n; k++) {
            Complex sum = 0;
            for (int j = 0; j < n; j++) sum += x[j] * Complex.Exp(new Complex(0, -2 * Math.PI * j * k / n));
            Assert.That((sum - new Complex(re[k], im[k])).Magnitude, Is.LessThan(1e-12));
        }
        Fft.Of(n).Inverse(re, im);
        for (int i = 0; i < n; i++) Assert.That((x[i] - new Complex(re[i], im[i])).Magnitude, Is.LessThan(1e-14));
        // 2D in steps equals 2D at once, and back
        const int m = 32;
        var a = new double[m * m]; var b = new double[m * m];
        for (int i = 0; i < m * m; i++) a[i] = rng.NextDouble();
        var a0 = (double[])a.Clone();
        Fft2D.Run(Fft2D.Forward(a, b, m));
        Assert.That(a[0], Is.EqualTo(Sum(a0)).Within(1e-9));
        Fft2D.Run(Fft2D.Inverse(a, b, m));
        for (int i = 0; i < m * m; i++) Assert.That(a[i], Is.EqualTo(a0[i]).Within(1e-12));
    }

    private static double Sum(double[] x) {
        double s = 0;
        foreach (double v in x) s += v;
        return s;
    }
}
