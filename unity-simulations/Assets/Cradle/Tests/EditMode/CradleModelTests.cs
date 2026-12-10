using System;
using System.Collections.Generic;
using NUnit.Framework;


// The Kugelstoßpendel's physics (cradle_plan.md §3). Also run outside Unity with `dotnet test` (design notes §11).
// The numbers the plan asked to record are printed (TestContext) and listed in design_notes.md.
public class CradleModelTests {
    private static CradleSettings Elastic(int balls, int lift, double gapMm = 0) => new CradleSettings {
        Balls = balls, LiftLeft = lift, LiftRight = 0, AngleDeg = 30, GapMm = gapMm, Dissipation = false, AirDrag = false,
    };

    private static CradleModel RunToImpactEnd(CradleSettings s, double limit = 2) {
        var m = new CradleModel(s);
        while (m.Tally.Last == null && m.Time < limit) m.Step(m.NextStep());
        Assert.That(m.Tally.Last, Is.Not.Null, "an impact within the time limit");
        return m;
    }

    // the angle whose release gives `speed` at the bottom
    private static double AngleFor(double speed) {
        double l = CradleGeometry.Length, r = CradleGeometry.Radius;
        double cos = 1 - speed * speed * (l * l + 0.4 * r * r) / (2 * CradleGeometry.Gravity * l * l * l);
        return Math.Acos(cos) * 180 / Math.PI;
    }

    private static void Print(string line) => TestContext.Progress.WriteLine(line);


    // ---- two balls: Hertz's closed forms ----

    private struct Collision {
        public double Speed, ContactTime, MaxOverlap, PeakForce;
        public double MomentumBefore, MomentumAfter, EnergyBefore, EnergyAfter;
        public double V0After, V1After;
    }

    private static Collision TwoBalls(double stepFraction, CradleMaterialKind first = CradleMaterialKind.Steel, bool dissipation = false,
                                      double speed = 0) {
        var s = new CradleSettings {
            Balls = 2, LiftLeft = 1, AngleDeg = speed > 0 ? AngleFor(speed) : 30, Dissipation = dissipation, AirDrag = false,
            StepFraction = stepFraction, OddMaterial = first,
        };
        var m = new CradleModel(s);
        var c = new Collision();
        double prevOverlap = m.Overlap[0], prevTime = 0, start = -1;
        double prevClosing = 0, prevMomentum = 0, prevEnergy = 0;
        while (m.Time < 2) {
            prevOverlap = m.Overlap[0];
            prevTime = m.Time;
            prevClosing = m.Closing[0];
            prevMomentum = m.MomentumX();
            prevEnergy = m.Energy();
            double v0 = m.VelocityX(0), v1 = m.VelocityX(1);
            m.Step(m.NextStep());
            if (start < 0 && m.Overlap[0] > 0) {
                double u = -prevOverlap / (m.Overlap[0] - prevOverlap);
                start = prevTime + u * (m.Time - prevTime);
                c.Speed = prevClosing + u * (m.Closing[0] - prevClosing);
                c.MomentumBefore = prevMomentum;
                c.EnergyBefore = prevEnergy;
            }
            if (start >= 0) {
                c.MaxOverlap = Math.Max(c.MaxOverlap, m.Overlap[0]);
                c.PeakForce = Math.Max(c.PeakForce, m.Force[0]);
                if (m.Overlap[0] - m.Memory[0].DeltaP <= 0) {
                    double o0 = prevOverlap - m.Memory[0].DeltaP, o1 = m.Overlap[0] - m.Memory[0].DeltaP;
                    double u = o0 / (o0 - o1);
                    c.ContactTime = prevTime + u * (m.Time - prevTime) - start;
                    c.MomentumAfter = m.MomentumX();
                    c.EnergyAfter = m.Energy();
                    c.V0After = v0 + u * (m.VelocityX(0) - v0);
                    c.V1After = v1 + u * (m.VelocityX(1) - v1);
                    return c;
                }
            }
        }
        Assert.Fail("no collision");
        return c;
    }

    [Test]
    public void TwoBallsFollowHertz() {
        Collision c = TwoBalls(1.0 / 300);
        var probe = new CradleModel(new CradleSettings { Balls = 2 });
        ContactLaw law = probe.Laws[0];
        double mStar = probe.ReducedMass[0];
        double delta = ContactLaw.HertzMaxOverlap(law, mStar, c.Speed);
        double time = ContactLaw.HertzContactTime(law, mStar, c.Speed);
        Print($"steel–steel at {c.Speed:0.0000} m/s: contact {c.ContactTime * 1e6:0.0} µs (Hertz {time * 1e6:0.0}), " +
              $"δ_max {c.MaxOverlap * 1e6:0.00} µm (Hertz {delta * 1e6:0.00}), peak {c.PeakForce:0} N, " +
              $"contact radius {Math.Sqrt(law.RStar * c.MaxOverlap) * 1e3:0.000} mm");
        Assert.That(c.ContactTime, Is.EqualTo(time).Within(1).Percent, "contact time 2.94 δ_max / v");
        Assert.That(c.MaxOverlap, Is.EqualTo(delta).Within(1).Percent, "δ_max");
        Assert.That(c.MomentumAfter, Is.EqualTo(c.MomentumBefore).Within(1e-6 * Math.Abs(c.MomentumBefore)), "momentum");
        Assert.That(c.EnergyAfter, Is.EqualTo(c.EnergyBefore).Within(1e-6 * c.EnergyBefore), "energy");
        Assert.That(c.V1After, Is.EqualTo(c.Speed).Within(1e-3 * c.Speed), "equal masses: the velocity handed on");

        Collision half = TwoBalls(1.0 / 600);
        Assert.That(half.V0After, Is.EqualTo(c.V0After).Within(1e-4 * c.Speed), "halving the small step: first ball");
        Assert.That(half.V1After, Is.EqualTo(c.V1After).Within(1e-4 * c.Speed), "halving the small step: second ball");
    }

    [Test]
    public void OtherBallsFollowHertz() {
        foreach (CradleMaterialKind kind in new[] { CradleMaterialKind.Aluminium, CradleMaterialKind.Carbide }) {
            Collision c = TwoBalls(1.0 / 300, kind);
            var probe = new CradleModel(new CradleSettings { Balls = 2, OddMaterial = kind });
            double time = ContactLaw.HertzContactTime(probe.Laws[0], probe.ReducedMass[0], c.Speed);
            Print($"{kind}–steel at {c.Speed:0.000} m/s: contact {c.ContactTime * 1e6:0.0} µs, peak {c.PeakForce:0} N");
            Assert.That(c.ContactTime, Is.EqualTo(time).Within(1).Percent, kind.ToString());
        }
    }


    // ---- a free swing ----

    [Test]
    public void FreeSwingHasThePhysicalPendulumsPeriod() {
        // both balls lifted together: they touch without pressing and swing as one
        var m = new CradleModel(new CradleSettings { Balls = 2, LiftLeft = 2, AngleDeg = 30, AirDrag = false });
        var crossings = new List<double>();
        double prev = m.Theta[0], prevTime = 0;
        while (crossings.Count < 2 && m.Time < 5) {
            prev = m.Theta[0];
            prevTime = m.Time;
            m.Step(m.NextStep());
            if (prev < 0 && m.Theta[0] >= 0) crossings.Add(prevTime + (m.Time - prevTime) * (-prev) / (m.Theta[0] - prev));
        }
        double period = crossings[1] - crossings[0];
        double l = CradleGeometry.Length, r = CradleGeometry.Radius;
        double omega0 = Math.Sqrt(CradleGeometry.Gravity * l / (l * l + 0.4 * r * r));
        double k = Math.Sin(15 * Math.PI / 180);
        double exact = 4 * EllipticK(k) / omega0;
        Print($"period at 30°: {period:0.0000000} s (exact {exact:0.0000000} s)");
        Assert.That(period, Is.EqualTo(exact).Within(1e-6 * exact));
        Assert.That(m.Force[0], Is.LessThan(1e-6), "swinging together, the balls don't press");
    }

    private static double EllipticK(double k) {
        double a = 1, b = Math.Sqrt(1 - k * k);
        for (int i = 0; i < 30; i++) {
            double an = 0.5 * (a + b);
            b = Math.Sqrt(a * b);
            a = an;
        }
        return Math.PI / (2 * a);
    }


    // ---- gaps: a sequence of two-ball collisions ----

    [Test]
    public void WithGapsNInNOut([Values(1, 2, 3, 4)] int n) {
        CradleModel m = RunToImpactEnd(Elastic(5, n, 1.0));
        CradleImpact im = m.Tally.Last;
        string after = string.Join(" ", Array.ConvertAll(im.VelocitiesAfter, v => (v / im.IncomingSpeed).ToString("0.0000")));
        Print($"gaps, {n} in: v/v_in = {after}");
        for (int i = 0; i < 5; i++) {
            double expected = i >= 5 - n ? im.IncomingSpeed : 0;
            Assert.That(im.VelocitiesAfter[i], Is.EqualTo(expected).Within(1e-3 * im.IncomingSpeed), $"ball {i + 1}");
        }
    }

    [Test]
    public void WithGapsUnequalMassesCollideAsTwoBalls() {
        foreach (CradleMaterialKind kind in new[] { CradleMaterialKind.Aluminium, CradleMaterialKind.Carbide }) {
            var s = Elastic(5, 1, 1.0);
            s.OddMaterial = kind;
            CradleModel m = RunToImpactEnd(s);
            CradleImpact im = m.Tally.Last;
            double m0 = m.Mass[0], m1 = m.Mass[1], v = im.IncomingSpeed;
            string after = string.Join(" ", Array.ConvertAll(im.VelocitiesAfter, x => (x / v).ToString("0.000")));
            Print($"gaps, {kind} ({m0 * 1000:0} g) at the end: v/v_in = {after}");
            Assert.That(im.VelocitiesAfter[4], Is.EqualTo(2 * m0 / (m0 + m1) * v).Within(1e-3 * v), $"{kind}: the last ball");
            if (kind == CradleMaterialKind.Aluminium) {
                Assert.That(im.VelocitiesAfter[0], Is.EqualTo((m0 - m1) / (m0 + m1) * v).Within(1e-3 * v), "aluminium bounces back");
            } else {
                Assert.That(im.VelocitiesAfter[3], Is.GreaterThan(0.05 * v), "carbide pushes a second ball out");
            }
        }
    }


    // ---- touching: the pulse through the row ----

    private static double[] Fractions(CradleModel m) {
        CradleImpact im = m.Tally.Last;
        return Array.ConvertAll(im.VelocitiesAfter, v => v / im.IncomingSpeed);
    }

    [Test]
    public void TouchingRowSendsOutNearlyOneBall() {
        CradleModel hertz = RunToImpactEnd(Elastic(5, 1));
        double[] v = Fractions(hertz);
        double lastShare = v[4] * v[4];
        Print($"touching, Hertz, e = 1: v/v_in = {string.Join(" ", Array.ConvertAll(v, x => x.ToString("0.0000")))}; " +
              $"the last ball {100 * lastShare:0.00} % of the energy; impact {hertz.Tally.Last.Duration * 1e6:0} µs, " +
              $"peak {hertz.Tally.Last.PeakForce:0} N");
        Assert.That(lastShare, Is.GreaterThan(0.9), "the last ball takes most of the energy");
        for (int i = 0; i < 4; i++) Assert.That(Math.Abs(v[i]), Is.LessThan(0.25), $"ball {i + 1} keeps little");
        Assert.That(Math.Abs(v[0]) + Math.Abs(v[1]) + Math.Abs(v[2]) + Math.Abs(v[3]), Is.GreaterThan(1e-3), "but not nothing");

        var linear = Elastic(5, 1);
        linear.LinearLaw = true;
        double[] w = Fractions(RunToImpactEnd(linear));
        Print($"touching, linear springs: v/v_in = {string.Join(" ", Array.ConvertAll(w, x => x.ToString("0.0000")))}; " +
              $"the last ball {100 * w[4] * w[4]:0.00} %");
        Assert.That(w[4] * w[4], Is.LessThan(lastShare - 0.05), "linear springs spread the energy over the row");
    }

    [Test]
    public void TouchingRowTwoInTwoOut() {
        double[] v = Fractions(RunToImpactEnd(Elastic(5, 2)));
        Print($"touching, Hertz, 2 in: v/v_in = {string.Join(" ", Array.ConvertAll(v, x => x.ToString("0.0000")))}");
        Assert.That(v[4], Is.GreaterThan(0.8));
        Assert.That(v[3], Is.GreaterThan(0.8));
    }


    // ---- dissipation ----

    [Test]
    public void RestitutionMatchesItsCalibration() {
        foreach (CradleMaterialKind kind in new[] { CradleMaterialKind.Steel, CradleMaterialKind.Aluminium, CradleMaterialKind.Carbide, CradleMaterialKind.Lead }) {
            Collision c = TwoBalls(1.0 / 300, kind, true, 1.0);
            double e = (c.V1After - c.V0After) / c.Speed;
            double target = ContactLaw.PairRestitution(CradleMaterial.Of(kind), CradleMaterial.Steel);
            Print($"{kind} on steel at {c.Speed:0.000} m/s: e = {e:0.0000}" + (kind == CradleMaterialKind.Lead
                ? $", contact {c.ContactTime * 1e6:0} µs, peak {c.PeakForce:0} N, largest overlap {c.MaxOverlap * 1e6:0} µm"
                : $" (calibrated {target:0.00})"));
            if (kind == CradleMaterialKind.Lead) Assert.That(e, Is.InRange(0.1, 0.35), "lead: plastic");
            else Assert.That(e, Is.EqualTo(target).Within(1).Percent, kind.ToString());
        }
        // and it falls with the speed (Hunt–Crossley): softer impacts are more elastic
        Collision slow = TwoBalls(1.0 / 300, CradleMaterialKind.Steel, true, 0.2);
        double eSlow = (slow.V1After - slow.V0After) / slow.Speed;
        Print($"steel on steel at 0.2 m/s: e = {eSlow:0.0000}");
        Assert.That(eSlow, Is.GreaterThan(0.98));
    }

    [Test]
    public void EnergyNeverGrows() {
        var m = new CradleModel(new CradleSettings { Balls = 5, LiftLeft = 1, AngleDeg = 30 });
        double e0 = m.Energy(), previous = e0;
        int impacts = 0;
        while (m.Time < 10) {
            m.Step(m.NextStep());
            Assert.That(m.Energy(), Is.LessThanOrEqualTo(e0 * (1 + 1e-7)), "never above the start");
            if (m.Tally.Impacts != impacts) {
                impacts = m.Tally.Impacts;
                double e = m.Tally.Last.EnergyAfter;
                Assert.That(e, Is.LessThanOrEqualTo(previous * (1 + 1e-9)), "falls from impact to impact");
                previous = e;
            }
        }
        Assert.That(impacts, Is.GreaterThan(10));
    }


    // ---- the decay: the clean clack turns into a row swinging together ----

    [Test]
    public void RelativeMotionDecaysWhileTheCommonSwingStays() {
        var m = new CradleModel(new CradleSettings { Balls = 5, LiftLeft = 1, AngleDeg = 30 });
        double e0 = m.Energy();
        double halfPeriod = 0.64;
        var rows = new List<string>();
        double nextPrint = 0, halfTime = -1;
        long steps0 = m.StepCount;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (m.Time < 120) {
            m.Step(m.NextStep());
            if (m.Time >= nextPrint) {
                double e = m.Energy(), common = m.CommonEnergy();
                rows.Add($"{m.Time,6:0} s ({m.Time / halfPeriod,4:0} impacts): energy {100 * e / e0,5:0.0} %, common swing {100 * common / e,5:0.0} %");
                if (halfTime < 0 && common > 0.5 * e) halfTime = m.Time;
                nextPrint += m.Time < 20 ? 2 : 10;
            }
        }
        watch.Stop();
        foreach (string row in rows) Print(row);
        Print($"half the energy in the common swing after {halfTime:0.0} s; " +
              $"{(m.StepCount - steps0) / m.Time:0} steps per simulated second, {watch.Elapsed.TotalMilliseconds / m.Time:0.0} ms CPU per simulated second");
        double end = m.Energy();
        // dozens of swings (cradle_plan.md §1): half the energy swings together after 10–30 s, 85 % after two minutes;
        // what is left is about the common mode's share at the start, 1/5 (Hutzler et al.: θ_final = θ₀/N), less the air's
        Assert.That(halfTime, Is.InRange(8.0, 30.0), "the clean clack lasts dozens of swings");
        Assert.That(m.CommonEnergy() / end, Is.GreaterThan(0.85), "after two minutes the row swings together");
        Assert.That(end / e0, Is.InRange(0.12, 0.21), "with about the common mode's share of the energy");
    }


    // ---- the clock ----

    [Test]
    public void SameSettingsSameRun() {
        var a = new CradleModel(new CradleSettings { Balls = 5, LiftLeft = 2, LiftRight = 1, AngleDeg = 25 });
        var b = new CradleModel(new CradleSettings { Balls = 5, LiftLeft = 2, LiftRight = 1, AngleDeg = 25 });
        a.Advance(5);
        b.Advance(5);
        for (int i = 0; i < 5; i++) {
            Assert.That(a.Theta[i], Is.EqualTo(b.Theta[i]));
            Assert.That(a.Omega[i], Is.EqualTo(b.Omega[i]));
        }
    }

    [Test]
    public void ZeitlupeBrakesIntoTheImpact() {
        var m = new CradleModel(new CradleSettings { Balls = 5, LiftLeft = 1, AngleDeg = 30 });
        var slow = new SlowMotion { MinSpeed = 0.1 * m.ReleaseSpeed };
        double real = 0, minFactor = 1, inContactReal = 0;
        int frames = 0;
        while (m.Tally.Impacts == 0 && real < 60) {
            slow.Advance(m, 1.0 / 60, 200000);
            real += 1.0 / 60;
            frames++;
            minFactor = Math.Min(minFactor, slow.Factor);
            if (m.Tally.Current != null) inContactReal += 1.0 / 60;
        }
        Print($"Zeitlupe: the first impact after {real:0.00} s real ({m.Time:0.000} s simulated), slowest {1 / minFactor:0} × " +
              $"slower, {inContactReal:0.00} s real from its first contact to its end");
        Assert.That(minFactor, Is.EqualTo(slow.MinFactor).Within(1e-12), "the impact at the slowest");
        Assert.That(m.Tally.Impacts, Is.EqualTo(1));
        Assert.That(inContactReal, Is.GreaterThan(1.0), "the contact takes seconds");
        // the outgoing ball, far from the next impact: at the full speed again (a quarter swing is 0.32 s)
        for (int i = 0; i < 9; i++) slow.Advance(m, 1.0 / 60, 200000);
        Assert.That(slow.Factor, Is.EqualTo(1).Within(1e-9), "back to real time while the balls swing apart");
    }
}
