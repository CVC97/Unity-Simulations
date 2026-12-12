using System;
using System.Collections.Generic;
using NUnit.Framework;


// Seifenhaut und Newtonsche Ringe (thin_films_plan.md §3, tests): Airy against independent formulas and closed forms,
// the CIE colours and the balance, the soap film's sequence, Newton's rings with Hertz's contact, the wedge, the
// drainage model, the burst at Taylor and Culick's speed, the colour table against the direct sum, determinism.
public class ThinFilmPhysicsTests {

    // ---- Airy ----

    // the transmittance by Airy's sum of the transmitted amplitudes, from Fresnel's t coefficients (independent of R)
    private static double Transmittance(double n0, double n1, double n2, double d, double cos0, double nm, bool p) {
        double c0 = Fresnel.CosIn(n0, cos0), c1 = Fresnel.CosIn(n1, cos0), c2 = Fresnel.CosIn(n2, cos0);
        double r01 = p ? Fresnel.Rp(n0, c0, n1, c1) : Fresnel.Rs(n0, c0, n1, c1);
        double r12 = p ? Fresnel.Rp(n1, c1, n2, c2) : Fresnel.Rs(n1, c1, n2, c2);
        double t01 = p ? 2 * n0 * c0 / (n1 * c0 + n0 * c1) : 2 * n0 * c0 / (n0 * c0 + n1 * c1);
        double t12 = p ? 2 * n1 * c1 / (n2 * c1 + n1 * c2) : 2 * n1 * c1 / (n1 * c1 + n2 * c2);
        double delta = 4 * Math.PI * n1 * d * c1 / nm;
        // |t01 t12 e^{iδ/2} / (1 + r01 r12 e^{iδ})|², times the power factor n₂ cos θ₂ / (n₀ cos θ₀)
        double re = 1 + r01 * r12 * Math.Cos(delta), im = r01 * r12 * Math.Sin(delta);
        return t01 * t01 * t12 * t12 / (re * re + im * im) * (n2 * c2) / (n0 * c0);
    }

    [Test]
    public void ReflectanceAndTransmittanceAddToOne() {
        foreach ((double n1, double n2) in new[] { (1.38, 1.52), (1.338, 1.0), (1.0, 1.52), (2.1, 1.45) }) {
            foreach (double cos0 in new[] { 1.0, 0.8, 0.5 }) {
                foreach (double d in new[] { 0.0, 37.0, 140.0, 820.0 }) {
                    (double rs, double rp) = Airy.Layer(1.0, n1, n2, d, cos0, 550);
                    double ts = Transmittance(1.0, n1, n2, d, cos0, 550, false), tp = Transmittance(1.0, n1, n2, d, cos0, 550, true);
                    Assert.AreEqual(1.0, rs + ts, 1e-12, $"s: n1 {n1}, n2 {n2}, cos {cos0}, d {d}");
                    Assert.AreEqual(1.0, rp + tp, 1e-12, $"p: n1 {n1}, n2 {n2}, cos {cos0}, d {d}");
                }
            }
        }
    }

    [Test]
    public void WeakReflectionsGiveTheTwoBeamLimit() {
        // a layer of index 1.01 in air: r ≈ 0.005, two beams with the jump at the front
        double n = 1.01, r = (1 - n) / (1 + n);
        for (double d = 0; d < 1000; d += 37) {
            double delta = 4 * Math.PI * n * d / 550;
            double twoBeam = 2 * r * r * (1 - Math.Cos(delta));
            (double s, _) = Airy.Layer(1, n, 1, d, 1, 550);
            Assert.AreEqual(twoBeam, s, 1e-3 * r * r);                         // the next order is r⁴
        }
    }

    [Test]
    public void AFreeFilmTurnsBlackAsItThins() {
        double previous = 1;
        foreach (double d in new[] { 40.0, 20.0, 10.0, 5.0, 1.0, 0.1 }) {
            double r = ThinFilmOptics.Reflectance(FilmKind.Soap, d, 1, 550);
            Assert.Less(r, previous);
            previous = r;
        }
        Assert.Less(ThinFilmOptics.Reflectance(FilmKind.Soap, 0.1, 1, 550), 1e-6);
        // the opposite for a coating on glass: at zero thickness the bare glass's 4 %
        (double s0, _) = Airy.Layer(1, 1.38, 1.52, 0, 1, 550);
        Assert.AreEqual(Math.Pow(0.52 / 2.52, 2), s0, 1e-12);
    }

    [Test]
    public void QuarterWaveMagnesiumFluorideOnGlass() {
        // R = ((n₀n₂ − n₁²)/(n₀n₂ + n₁²))² = 1.26 %
        double d = 550 / (4 * 1.38);
        (double s, double p) = Airy.Layer(1, 1.38, 1.52, d, 1, 550);
        double closed = Math.Pow((1.52 - 1.38 * 1.38) / (1.52 + 1.38 * 1.38), 2);
        Assert.AreEqual(closed, s, 1e-12);
        Assert.AreEqual(closed, p, 1e-12);
        Assert.AreEqual(0.0126, s, 0.00005);
    }

    [Test]
    public void BrewsterAngleHasNoPReflection() {
        double n = 1.52, cos0 = Math.Cos(Math.Atan(n));
        Assert.AreEqual(0, Fresnel.Rp(1, cos0, n, Fresnel.CosIn(n, cos0)), 1e-12);
        // a free film at its Brewster angle: neither face reflects p, whatever the thickness
        double nf = 1.338, cf = Math.Cos(Math.Atan(nf));
        foreach (double d in new[] { 50.0, 333.0, 2000.0 }) {
            (double s, double p) = Airy.Layer(1, nf, 1, d, cf, 589);
            Assert.AreEqual(0, p, 1e-20);
            Assert.Greater(s, 0);
        }
    }

    [Test]
    public void IncoherentValueIsThePhaseAverage() {
        foreach (FilmKind kind in new[] { FilmKind.Soap, FilmKind.GapAir, FilmKind.GapWater }) {
            foreach (double cos0 in new[] { 1.0, 0.7 }) {
                // the average over one full period of δ at fixed λ
                double n1 = ThinFilmMedia.Layer(kind, 550), period = 550 / (2 * n1 * Fresnel.CosIn(n1, cos0));
                double sum = 0;
                const int steps = 4000;
                for (int k = 0; k < steps; k++) sum += ThinFilmOptics.Reflectance(kind, 10000 + period * (k + 0.5) / steps, cos0, 550);
                Assert.AreEqual(sum / steps, ThinFilmOptics.ReflectanceIncoherent(kind, cos0, 550), 1e-9, kind.ToString());
            }
        }
    }


    // ---- media ----

    [Test]
    public void RefractiveIndices() {
        Assert.AreEqual(1.3333, ThinFilmMedia.Water(589.3), 0.0001);           // water, 20 °C (their fit; tables give 1.3330)
        Assert.AreEqual(1.5168, ThinFilmMedia.Bk7(587.56), 0.0001);            // BK7's n_d
        Assert.Greater(ThinFilmMedia.Water(450), ThinFilmMedia.Water(650));    // normal dispersion
    }


    // ---- colour ----

    [Test]
    public void CieChromaticityOfOrangeLight() {
        (double x, double y) = ThinFilmColour.Chromaticity(590);
        Assert.AreEqual(0.5752, x, 0.0001);
        Assert.AreEqual(0.4242, y, 0.0001);
    }

    [Test]
    public void TheBalancedLampIsWhite() {
        double x = 0, y = 0, z = 0;
        for (int nm = 380; nm <= 780; nm += 2) {
            double s = ThinFilmColour.Planck(nm, ThinFilmColour.LampKelvin) * 2 / ThinFilmColour.LampY;
            (double cx, double cy, double cz) = ThinFilmColour.Cmf(nm);
            x += s * cx; y += s * cy; z += s * cz;
        }
        (double r, double g, double b) = ThinFilmColour.ToRgb(x, y, z);
        Assert.AreEqual(1, r, 2e-3);
        Assert.AreEqual(1, g, 2e-3);
        Assert.AreEqual(1, b, 2e-3);
        // without the balance 3200 K is orange: red above blue
        Assert.Greater(ThinFilmColour.Planck(650, 3200), 2 * ThinFilmColour.Planck(450, 3200));
    }

    [Test]
    public void SoapFilmColourSequence() {
        double Y(double d) => ThinFilmColour.Luminance(ThinFilmColour.FilmColour(FilmKind.Soap, d, 1, LightKind.White, 0));
        // the plan's numbers (n = 1.33; ours is 1.338): 5 nm 0.05 %, 30 nm 1.5 %, 100 nm 7.7 %, 200 nm 0.6 %, thick ≈ 4 %
        Assert.AreEqual(0.0005, Y(5), 0.0002);
        Assert.AreEqual(0.015, Y(30), 0.003);
        Assert.AreEqual(0.077, Y(100), 0.006);
        Assert.AreEqual(0.006, Y(200), 0.003);
        Assert.AreEqual(0.04, Y(5000), 0.004);
        // the luminance's first maximum near 100 nm, its minimum near 200 nm
        double best = 0, bestAt = 0, least = 1, leastAt = 0;
        for (double d = 20; d < 260; d += 1) {
            double y = Y(d);
            if (y > best) { best = y; bestAt = d; }
            if (d > 120 && y < least) { least = y; leastAt = d; }
        }
        Assert.AreEqual(100, bestAt, 15);
        Assert.AreEqual(200, leastAt, 20);
        // 300 nm green (g the largest), 150 nm yellow (r and g over b), 250 nm blue (b the largest)
        (double r3, double g3, double b3) = ThinFilmColour.FilmColour(FilmKind.Soap, 300, 1, LightKind.White, 0);
        Assert.Greater(g3, r3); Assert.Greater(g3, b3);
        (double r1, double g1, double b1) = ThinFilmColour.FilmColour(FilmKind.Soap, 150, 1, LightKind.White, 0);
        Assert.Greater(r1, 1.5 * b1); Assert.Greater(g1, 1.5 * b1);
        (double r2, double g2, double b2) = ThinFilmColour.FilmColour(FilmKind.Soap, 250, 1, LightKind.White, 0);
        Assert.Greater(b2, r2); Assert.Greater(b2, g2);
    }

    [Test]
    public void TheAngleShiftsTheColours() {
        // at 30° the same colour comes ≈ 7 % thicker (cos θ₁ in the film)
        double c1 = Fresnel.CosIn(1.338, Math.Cos(30 * Math.PI / 180));
        Assert.AreEqual(1 / 1.07, c1, 0.01);
    }

    [Test]
    public void ColourTableMatchesTheDirectSum() {
        foreach (FilmKind kind in new[] { FilmKind.Soap, FilmKind.GapAir }) {
            var lut = new ColourLut(kind);
            lut.BuildAll();
            foreach (int row in new[] { 0, 7, 15 }) {
                double cos0 = ColourLut.RowCos(row);
                foreach (int step in new[] { 0, 17, 34, 205, 1300, 2047 }) {
                    double d = step * ColourLut.StepNm;
                    (double r, double g, double b) = ThinFilmColour.Displayable(ThinFilmColour.FilmColour(kind, d, cos0, LightKind.White, 0));
                    int o = 3 * (ColourLut.Steps * row + step);
                    Assert.AreEqual(r, lut.Rgb[o], 2e-5, $"{kind} row {row} d {d:F0} r");
                    Assert.AreEqual(g, lut.Rgb[o + 1], 2e-5, $"{kind} row {row} d {d:F0} g");
                    Assert.AreEqual(b, lut.Rgb[o + 2], 2e-5, $"{kind} row {row} d {d:F0} b");
                }
            }
            // thick: near the incoherent colour (within a few per cent of the light)
            Assert.AreEqual(lut.Far[1], lut.Rgb[3 * (ColourLut.Steps - 1) + 1], 0.02 * Math.Max(0.04, lut.Far[1]) + 0.002);
        }
    }

    [Test]
    public void SodiumLightIsYellowAndItsLinesSumToTheLight() {
        List<ThinFilmColour.Line> lines = ThinFilmColour.Lines(LightKind.Sodium, 0, out (double r, double g, double b) c);
        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual(1, c.r, 1e-9);                                           // the brightest channel 1
        Assert.Greater(c.g, 0.4); Assert.Less(c.b, 0.1);
        double sr = 0;
        foreach (ThinFilmColour.Line l in lines) sr += l.R;
        Assert.AreEqual(c.r, sr, 1e-9);
    }


    // ---- Newton ----

    [Test]
    public void DarkRingsAtSqrtMLambdaR() {
        // the plates just touching, the sphere undeformed: dark where 2d = m λ at normal incidence
        // the first sodium ring: 1.72 mm at R = 5 m (the plan), 3.43 mm at our 20 m
        Assert.AreEqual(1.72e-3 * Math.Sqrt(NewtonGlass.CurvatureRadius / 5), NewtonGlass.DarkRingRadius(1, 589), 0.01e-3);
        for (int m = 1; m <= 10; m++) {
            double want = NewtonGlass.DarkRingRadius(m, 589);
            // find the reflectance minimum near it (thin-gap limit: d = ρ²/2R)
            double best = 1, at = 0;
            for (double rho = want * 0.97; rho < want * 1.03; rho += want * 1e-5) {
                double d = rho * rho / (2 * NewtonGlass.CurvatureRadius) * 1e9;
                double r = ThinFilmOptics.Reflectance(FilmKind.GapAir, d, 1, 589);
                if (r < best) { best = r; at = rho; }
            }
            Assert.AreEqual(want, at, 1e-3 * want, $"ring {m}");
        }
        Assert.AreEqual(5.4e-3 * Math.Sqrt(NewtonGlass.CurvatureRadius / 5), NewtonGlass.DarkRingRadius(10, 589), 0.01 * 5.4e-3);
    }

    [Test]
    public void HertzContact() {
        var glass = new NewtonGlass();
        // 1 N and 10 N of contact force; the plan's numbers at R = 5 m (a 0.46 mm and 1.0 mm, the approach 43 and 200 nm)
        // scale as a ∝ R^⅓ and a²/R ∝ R^−⅓
        double ka = Math.Pow(NewtonGlass.CurvatureRadius / 5, 1.0 / 3);
        foreach ((double force, double a, double approach) in new[] { (1.0, 0.46e-3 * ka, 43e-9 / ka), (10.0, 1.0e-3 * ka, 200e-9 / ka) }) {
            double turns = (force - NewtonGlass.Weight + NewtonGlass.SeatForce) / (3 * NewtonGlass.SpringRate * NewtonGlass.Pitch);
            glass.Turns[0] = glass.Turns[1] = glass.Turns[2] = turns;
            Assert.AreEqual(force, glass.ContactForce, 1e-9);
            double formula = Math.Pow(3 * force * NewtonGlass.CurvatureRadius / (4 * NewtonGlass.EffectiveModulus), 1.0 / 3);
            Assert.AreEqual(formula, glass.ContactRadius, 1e-15);
            Assert.AreEqual(a, glass.ContactRadius, 0.03 * a);
            Assert.AreEqual(approach, glass.Approach, 0.07 * approach);
            // the gap: zero in the contact, continuous at its edge, far out the sphere's parabola less the approach
            Assert.AreEqual(0, glass.GapAtRadius(0.5 * glass.ContactRadius));
            Assert.AreEqual(0, glass.GapAtRadius(glass.ContactRadius * (1 + 1e-9)), 1e-3);
            double far = 0.02;
            // (with the next term of the expansion, 3a³/(2πRr))
            double a3 = Math.Pow(glass.ContactRadius, 3);
            double asymptote = far * far / (2 * NewtonGlass.CurvatureRadius) - glass.Approach + 1.5 * a3 / (Math.PI * NewtonGlass.CurvatureRadius * far);
            Assert.AreEqual(asymptote * 1e9, glass.GapAtRadius(far), 1.0);        // (of 40 µm)
        }
    }

    [Test]
    public void UnequalScrewsMoveTheCentre() {
        var glass = new NewtonGlass();
        glass.Turns[0] = 1; glass.Turns[1] = 0.5; glass.Turns[2] = 0.5;
        (double cx, double cy) = glass.Contact;
        Assert.AreEqual(0, cx, 1e-12);
        Assert.Greater(cy, 0);                                                   // towards screw A (at the top)
        // the torques of the springs and the weight balance about the contact
        double mx = 0, my = 0;
        for (int i = 0; i < 3; i++) {
            (double x, double y) = NewtonGlass.ScrewPosition(i);
            mx += glass.ScrewForce(i) * (x - cx); my += glass.ScrewForce(i) * (y - cy);
        }
        mx += NewtonGlass.Weight * (0 - cx); my += NewtonGlass.Weight * (0 - cy);
        Assert.AreEqual(0, mx, 1e-12);
        Assert.AreEqual(0, my, 1e-12);
        // the contact moves by R α
        Assert.AreEqual(Math.Sqrt(cx * cx + cy * cy), NewtonGlass.CurvatureRadius * glass.Tilt, 1e-12);
    }

    [Test]
    public void ClosingTheGapBringsOneRingPerHalfWavelength() {
        // at a fixed point (3 mm out) the reflectance passes one minimum while the gap at the centre shrinks by λ/2:
        // one ring has come out of the centre
        int minima = 0;
        double prev = double.NaN, prev2 = double.NaN;
        const double rho = 3e-3;
        for (double dmin = 600; dmin >= 600 - 589.0 / 2; dmin -= 0.05) {
            double r = ThinFilmOptics.Reflectance(FilmKind.GapAir, dmin + rho * rho / (2 * NewtonGlass.CurvatureRadius) * 1e9, 1, 589);
            if (prev < prev2 && prev < r) minima++;
            prev2 = prev; prev = r;
        }
        Assert.AreEqual(1, minima);
        // the glass's own model: loose screws leave the dust gap, the seat closes it
        var glass = new NewtonGlass();
        Assert.AreEqual(NewtonGlass.DustNm, glass.CentreGap, 1e-9);
        Assert.IsFalse(glass.InContact);
    }


    // ---- wedge ----

    [Test]
    public void WedgeFringeSpacing() {
        foreach (double um in new[] { 50.0, 80.0 }) {
            double want = Wedge.Spacing(589, um);
            // the minima along the slide, from 10 to 40 mm
            var minima = new List<double>();
            double prev = double.NaN, prev2 = double.NaN;
            for (double x = 0.01; x < 0.04; x += want / 400) {
                double r = ThinFilmOptics.Reflectance(FilmKind.GapAir, Wedge.GapAt(x, um), 1, 589);
                if (prev < prev2 && prev < r) minima.Add(x - want / 400);
                prev2 = prev; prev = r;
            }
            double spacing = (minima[minima.Count - 1] - minima[0]) / (minima.Count - 1);
            Assert.AreEqual(want, spacing, 0.002 * want, $"{um} µm");
        }
        Assert.AreEqual(0.589 * 70 / 100.0 * 1e-3, Wedge.Spacing(589, 50), 1e-9);  // λL/(2D)
    }


    // ---- drainage and burst ----

    [Test]
    public void BandsSinkAtASteadySpeed() {
        foreach (double h in new[] { 150.0, 400.0, 1200.0 }) {
            double y1 = Drainage.BandDepth(h, 120), y2 = Drainage.BandDepth(h, 160), y3 = Drainage.BandDepth(h, 200);
            Assert.AreEqual(y2 - y1, y3 - y2, 1e-12);
            Assert.Greater(y2, y1);
            Assert.AreEqual(h, Drainage.Thickness(y2, 160), 1e-6 * h);
        }
        // the bands' spacing grows
        Assert.Greater(Drainage.BandDepth(400, 200) - Drainage.BandDepth(200, 200), Drainage.BandDepth(400, 120) - Drainage.BandDepth(200, 120));
        // first colours (below 1.5 µm) at the top after ≈ 20 s, black after ≈ 100 s
        Assert.AreEqual(20, Drainage.Offset / (Drainage.Speed * Math.Sqrt(1500 / Drainage.H0)), 2);
        Assert.AreEqual(0, Drainage.BlackDepth(95));
        Assert.Greater(Drainage.BlackDepth(140), 0.008);
    }

    [Test]
    public void TheBlackCapEndsAtSixtyNanometres() {
        double t = 150, edge = Drainage.BlackDepth(t);
        Assert.AreEqual(Drainage.BlackNm, Drainage.Thickness(edge - 1e-5, t), 1e-9);
        Assert.AreEqual(Drainage.BlackJump, Drainage.Thickness(edge + 1e-9, t), 0.01);
        Assert.Greater(Drainage.Thickness(edge + 1e-3, t), Drainage.BlackJump);
        Assert.Greater(Drainage.BlackFraction(t), 0.05);
        Assert.Less(Drainage.BlackFraction(t), 0.2);
    }

    [Test]
    public void TaylorCulickSpeeds() {
        Assert.AreEqual(7.07, Burst.Speed(1000), 0.01);
        Assert.AreEqual(40.8, Burst.Speed(30), 0.1);
    }

    [Test]
    public void HoleInAUniformFilm() {
        double v = Burst.Speed(300);
        double[] t = Burst.ArrivalTimes(0.005, -0.01, (x, y) => 300);
        double R = Drainage.Radius, cell = 2 * R / (Burst.Grid - 1);
        foreach ((double x, double y) in new[] { (0.03, -0.01), (-0.02, 0.02), (0.005, 0.03), (0.025, 0.01) }) {
            int i = (int)Math.Round((x + R) / cell), j = (int)Math.Round((y + R) / cell);
            double px = -R + i * cell, py = -R + j * cell;
            double exact = Math.Sqrt((px - 0.005) * (px - 0.005) + (py + 0.01) * (py + 0.01)) / v;
            Assert.AreEqual(exact, t[j * Burst.Grid + i], 0.04 * exact, $"({x}, {y})");
        }
        // outside the ring: never
        Assert.IsTrue(double.IsInfinity(t[0]));
    }

    [Test]
    public void HoleRunsFasterInTheBlackFilm() {
        // a film black above y = 0, 1 µm below: from the middle, the front reaches the top before the bottom
        double[] t = Burst.ArrivalTimes(0, 0, (x, y) => y > 0 ? 30 : 1000);
        double R = Drainage.Radius, cell = 2 * R / (Burst.Grid - 1);
        int i = (int)Math.Round(R / cell);
        int up = (int)Math.Round((0.03 + R) / cell), down = (int)Math.Round((-0.03 + R) / cell);
        double tUp = t[up * Burst.Grid + i], tDown = t[down * Burst.Grid + i];
        Assert.AreEqual(0.03 / Burst.Speed(30), tUp, 0.05 * tUp);
        Assert.AreEqual(0.03 / Burst.Speed(1000), tDown, 0.05 * tDown);
        Assert.Greater(tDown, 4 * tUp);
    }

    [Test]
    public void SameSeedSameBurst() {
        (double time, double x, double y) Run(ulong seed) {
            var b = new Burst(seed);
            double t = 0;
            while (!b.Step(t, 0.05)) t += 0.05;
            (double x, double y) = b.PointInBlack(t);
            return (t, x, y);
        }
        var a = Run(42);
        var c = Run(42);
        Assert.AreEqual(a, c);
        // the film lives about 1½ – 4 minutes
        var lives = new List<double>();
        for (ulong s = 1; s <= 200; s++) lives.Add(Run(s).time);
        lives.Sort();
        double median = lives[lives.Count / 2];
        Assert.Greater(median, 120);
        Assert.Less(median, 210);
        Assert.Greater(lives[0], 99);
        // the point lies in the black cap
        Assert.Greater(a.y, Drainage.Radius - Drainage.BlackDepth(a.time) - 1e-9);
    }
}
