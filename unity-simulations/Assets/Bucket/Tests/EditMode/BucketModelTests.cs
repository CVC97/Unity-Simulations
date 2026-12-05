using System;
using NUnit.Framework;


// Checks of BucketModel and BucketOptics (bucket_plan.md §3) with the estimated bucket and the controller's step
// (0.02 s). Run in Unity: Window → General → Test Runner → EditMode → Run All. Plain NUnit, no UnityEngine, so the same
// file also runs outside Unity (dotnet test, design_notes.md §11).
public class BucketModelTests {
    private const double Step = 0.02;                       // s, the controller's step
    private const double G = 9.81, R = 0.10, H = 0.12, Nu = 1.0e-6;

    private static double W(double rpm) => rpm * Math.PI / 30;

    private static void Run(BucketModel m, double seconds) {
        double end = m.Time + seconds - 1e-9;
        while (m.Time < end) m.Step(Step);
    }

    // a motor that follows its set point at once (for the textbook cases)
    private static BucketParameters InstantMotor() => new BucketParameters { MotorTime = 1e-6, MotorMaxAcceleration = 1e9 };


    // ---- the surface ----

    [Test]
    public void SolidBodyGivesTheParaboloid() {
        foreach (double rpm in new[] { 30.0, 90.0, 180.0 }) {
            var m = new BucketModel();
            m.SetRigid(W(rpm));
            double w = W(rpm), drop = w * w * R * R / (4 * G);
            Assert.AreEqual(H - drop, m.CentreHeight, 1e-12, $"centre at {rpm} rpm");
            Assert.AreEqual(H + drop, m.RimHeight, 1e-12, $"rim at {rpm} rpm: as far above the rest level as the centre below");
            Assert.AreEqual(drop, m.IdealDrop(w), 1e-15);
            foreach (double r in new[] { 0.0, 0.0123, 0.05, 0.0707, 0.0999 }) {
                Assert.AreEqual(H - drop + w * w * r * r / (2 * G), m.HeightAt(r), 1e-12, $"h({r}) at {rpm} rpm");
                Assert.AreEqual(r * w * w / G, m.SlopeAt(r), 1e-12, $"dh/dr({r}) at {rpm} rpm");
            }
            Assert.IsFalse(m.Dry);
        }
    }

    [Test]
    public void VolumeIsConservedThroughSpinUpAndSpinDown() {
        var m = new BucketModel();
        double v0 = Math.PI * R * R * H;
        m.CommandRate = W(180);
        for (int k = 0; k < 6000; k++) {
            m.Step(Step);
            Assert.AreEqual(v0, m.Volume, 1e-9 * v0, $"spin-up, t = {m.Time:0.00} s");
        }
        m.CommandRate = 0;
        for (int k = 0; k < 6000; k++) {
            m.Step(Step);
            Assert.AreEqual(v0, m.Volume, 1e-9 * v0, $"spin-down, t = {m.Time:0.00} s");
        }
    }

    [Test]
    public void TheCentreStaysWetUpToTheSlidersEnd() {
        var m = new BucketModel();
        m.CommandRate = W(250);                                                 // above the end: the motor stops at 180 rpm
        Run(m, 600);
        Assert.AreEqual(W(180), m.BucketRate, 1e-9);
        Assert.IsFalse(m.Dry);
        Assert.Greater(m.CentreHeight, 0.025, "≈ 3 cm left at the centre");
        Assert.Less(m.RimHeight, 0.28 - 0.04, "the rim stays well below the glass's top");
    }


    // ---- spin-up and spin-down ----

    // a small change of the bucket's rate relaxes with the Greenspan–Howard time H / √(νΩ) (one bottom, a free surface);
    // measured at r = R/√2, where the paraboloid has the rest depth
    [Test]
    public void SmallChangeRelaxesWithTheGreenspanHowardTime() {
        foreach (double rpm in new[] { 30.0, 60.0, 120.0 }) {
            var m = new BucketModel(InstantMotor());
            m.SetRigid(W(rpm));
            m.CommandRate = 1.02 * W(rpm);
            m.Step(Step);
            double x = R / Math.Sqrt(2), d0 = m.BucketRate - m.RateAt(x), t0 = m.Time;
            while (m.BucketRate - m.RateAt(x) > d0 / Math.E) m.Step(Step);
            double tau = H / Math.Sqrt(Nu * W(rpm));
            Assert.AreEqual(tau, m.Time - t0, 0.03 * tau, $"{rpm} rpm");
        }
    }

    // Wedemeyer's closed form for an impulsive start with a flat surface, a fixed transport k and an inviscid interior:
    // the liquid at rest shrinks into r_f = R e^(−t/τ), τ = H / (k √(νΩ)); outside, v/(Ωr) = (1 − r_f²/r²) / (1 − r_f²/R²).
    // (With the radial viscosity on, the model's front runs ahead of it by about √(νt), a few mm.)
    [Test]
    public void SpinUpFromRestFollowsWedemeyersSolution() {
        BucketParameters p = InstantMotor();
        p.Gravity = 1e7;                                                        // a flat surface
        p.RadialViscosity = 0;
        p.EkmanTransport = p.KarmanTransport = p.BoedewadtTransport = 0.443;
        var m = new BucketModel(p);
        double w = W(90), tau = H / (0.443 * Math.Sqrt(Nu * w));
        m.CommandRate = w;
        foreach (double t in new[] { 30.0, 60.0, 120.0, 200.0 }) {
            Run(m, t - m.Time);
            double front = R * Math.Exp(-m.Time / tau), q = front * front / (R * R);
            for (int k = 1; k < 50; k++) {
                double r = k * R / 50;
                if (Math.Abs(r - front) < 0.006) continue;                      // near the kink: the front's position below
                double share = r <= front ? 0 : (1 - front * front / (r * r)) / (1 - q);
                Assert.AreEqual(share, m.RateAt(r) / w, 0.02, $"t = {t} s, r = {r:0.000} m (front at {front:0.000} m)");
            }
            // the front's position: where the liquid has 20 % of the bucket's rate, within a millimetre (its toe, a cell
            // or two wide, runs a little ahead)
            double edge = 0;
            while (edge < R && m.RateAt(edge) < 0.2 * w) edge += 1e-5;
            double expected = front / Math.Sqrt(1 - 0.2 * (1 - q));             // the closed form's 20 % point
            Assert.AreEqual(expected, edge, 0.001, $"t = {t} s");
        }
    }

    [Test]
    public void SpinUpFromRestStartsAtTheWall() {
        var m = new BucketModel();
        double w = W(90), tauE = H / Math.Sqrt(Nu * w);                         // ≈ 39 s
        m.CommandRate = w;
        Run(m, tauE);
        double inner = m.RateAt(0.2 * R), middle = m.RateAt(0.5 * R), outer = m.RateAt(0.9 * R);
        Assert.Greater(outer, middle, "the outer liquid turns first");
        Assert.GreaterOrEqual(middle, inner);
        Assert.Less(m.FloatRate, 0.05 * w, "the float at the centre still stands");
        Assert.Less(m.RimHeight - m.CentreHeight, 0.5 * 2 * m.IdealDrop(w), "the surface still far from the paraboloid");
        // the middle reaches 1 − 1/e of the bucket's rate after a few τ_E (order of magnitude: Wedemeyer gives ≈ 2.5 τ_E
        // with a flat surface; spin-up experiments in closed cylinders agree with his model within some ten per cent)
        while (m.RateAt(0.5 * R) < (1 - 1 / Math.E) * w) m.Step(Step);
        Assert.That(m.Time / tauE, Is.InRange(1.0, 3.0));
    }

    [Test]
    public void SteadyRotationIsRigid() {
        var m = new BucketModel();
        m.CommandRate = W(90);
        Run(m, 600);
        Assert.AreEqual(BucketModel.Stage.Rigid, m.CurrentStage);
        Assert.Less(m.MaxRelativeRate, 2e-3 * W(90), "in the bucket's frame the liquid stands still");
        Assert.AreEqual(2 * m.IdealDrop(W(90)), m.RimHeight - m.CentreHeight, 2e-3 * 2 * m.IdealDrop(W(90)));
        Assert.AreEqual(m.BucketRate, m.FloatRate, 2e-3 * W(90));
    }

    [Test]
    public void AfterTheBucketStopsTheLiquidTurnsOn() {
        var m = new BucketModel();
        m.SetRigid(W(90));
        m.CommandRate = 0;
        double lastL = m.AngularMomentum, lastDiff = m.RimHeight - m.CentreHeight;
        for (int s = 1; s <= 180; s++) {
            Run(m, 1);
            double l = m.AngularMomentum, diff = m.RimHeight - m.CentreHeight;
            Assert.LessOrEqual(l, lastL, $"angular momentum at {s} s");
            Assert.LessOrEqual(diff, lastDiff + 1e-12, $"the surface flattens, {s} s");
            Assert.AreEqual(BucketModel.Stage.SpinDown, m.CurrentStage);
            lastL = l;
            lastDiff = diff;
            if (s == 10) {
                Assert.AreEqual(0, m.BucketRate, 1e-12, "the bucket stands after its ramp");
                Assert.Greater(m.FloatRate, 0.5 * W(90), "10 s after the stop the liquid still turns");
                Assert.Greater(m.RimHeight - m.CentreHeight, 0.3 * 2 * m.IdealDrop(W(90)), "and its surface is still curved");
            }
        }
        Assert.Less(m.FloatRate, 0.15 * W(90), "after three minutes nearly at rest");
    }

    [Test]
    public void MotorRampsAndTheBucketAngleIntegratesIt() {
        var m = new BucketModel();
        m.CommandRate = W(90);
        Run(m, 2);
        Assert.AreEqual(2 * 3.0, m.BucketRate, 1e-9, "the ramp: 3 rad/s²");
        Assert.AreEqual(0.5 * 3.0 * 2 * 2, m.BucketAngle, 1e-9);
        Run(m, 8);
        Assert.AreEqual(W(90), m.BucketRate, 1e-6);
    }


    // ---- the liquid mirror ----

    [Test]
    public void ParallelRaysMeetAtTheFocus() {
        foreach (double rpm in new[] { 45.0, 90.0, 180.0 }) {
            var m = new BucketModel();
            m.SetRigid(W(rpm));
            double w = W(rpm), focus = m.CentreHeight + G / (2 * w * w);
            Assert.AreEqual(focus, BucketOptics.FocalHeight(m), 1e-12);
            // all rays, also those from the steep rim at 180 rpm that leave downwards
            for (int k = 1; k < 100; k++) {
                double r = k * R / 100;
                Assert.IsTrue(BucketOptics.Crossing(r, m.HeightAt(r), m.SlopeAt(r), focus, out double at), $"{rpm} rpm, r = {r}");
                Assert.AreEqual(0, at, 1e-9, $"{rpm} rpm, r = {r}");
            }
            var bins = new double[16];
            BucketOptics.Spot spot = BucketOptics.ScreenSpot(m, focus, 0.012, 400, bins);
            Assert.AreEqual(1, spot.Caught, 1e-12, "the whole ring of light on the screen");
            Assert.Less(spot.RmsRadius, 1e-9, "a point");
            // all of it in the innermost bin: the light of the ring 1.2 cm … R, (R² − 1.2²) / 2, on the bin's ∫ r dr
            double ring = 0.012 / bins.Length;
            Assert.AreEqual((R * R - 0.012 * 0.012) / (ring * ring), bins[0], 1e-6 * bins[0]);
            for (int b = 1; b < bins.Length; b++) Assert.AreEqual(0, bins[b]);
            BucketOptics.Spot above = BucketOptics.ScreenSpot(m, focus + 0.01, 0.012, 400, null);
            Assert.Greater(above.RmsRadius, 1e-4, "out of focus: a disc");
        }
    }

    // a flat mirror sends the light straight back: the screen gets none, it shadows exactly the light it would get
    [Test]
    public void FlatMirrorSendsNothingToTheScreen() {
        var m = new BucketModel();
        var bins = new double[8];
        BucketOptics.Spot spot = BucketOptics.ScreenSpot(m, H + 0.05, 0.012, 4000, bins);
        Assert.AreEqual(0, spot.Caught, 1e-12);
        foreach (double b in bins) Assert.AreEqual(0, b, 1e-12);
        Assert.IsTrue(double.IsPositiveInfinity(BucketOptics.FocalHeight(m)));
    }

    [Test]
    public void DuringSpinUpThereIsNoSharpFocus() {
        var m = new BucketModel();
        m.CommandRate = W(90);
        Run(m, 60);
        double best = double.PositiveInfinity;
        for (double z = m.CentreHeight + 0.002; z < 0.6; z += 0.002) {
            BucketOptics.Spot s = BucketOptics.ScreenSpot(m, z, 0.012, 400, null);
            if (s.Caught > 0.5) best = Math.Min(best, s.RmsRadius);
        }
        Assert.IsTrue(double.IsInfinity(best) || best > 1e-3, $"best spot with half the light: {best * 1000:0.00} mm");
    }
}
