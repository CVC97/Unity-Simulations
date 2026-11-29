using System;
using NUnit.Framework;


// Checks of CombustionModel (combustion_plan.md §3) with the estimated engine and the controller's step (≤ 0.25° crank
// angle). Run in Unity: Window → General → Test Runner → EditMode → Run All. Plain NUnit, no UnityEngine, so the same
// file also runs outside Unity (dotnet test, design_notes.md §11).
public class CombustionModelTests {
    private const double Bench = 2000;                                          // rpm, the bench tabs' speed

    private static double Omega(double rpm) => rpm * 2 * Math.PI / 60;
    private static double Rpm(double omega) => omega * 60 / (2 * Math.PI);

    private static void Cycles(CombustionModel m, int n) {
        int c0 = m.CycleCount;
        while (m.CycleCount < c0 + n) m.Advance(1e-4);
    }

    private static void Seconds(CombustionModel m, double s) {
        double end = m.Time + s;
        while (m.Time < end) m.Advance(1e-4);
    }

    // on the bench at a held speed, warmed up (the wall's slow temperature hurried along), then a few real cycles
    private static CombustionModel OnBench(CombustionFuel fuel, double epsilon, double load = 1, double rpm = Bench,
                                           bool firing = true, CombustionParameters p = null) {
        var m = new CombustionModel(p) {
            Fuel = fuel, Load = load, Firing = firing, Operation = CombustionModel.Shaft.Bench, BenchSpeed = Omega(rpm),
        };
        m.SetCompressionRatioNow(epsilon);
        m.SetUp(0, Omega(rpm), 420);
        m.WallTimeScale = 100;
        Cycles(m, 16);
        m.WallTimeScale = 1;
        Cycles(m, 3);
        return m;
    }

    private static double Imep(CombustionModel m) => m.LastCycle.Work / m.Geometry.Displacement;

    [TearDown]
    public void RestoreGas() => CombustionGas.UseRealProperties();


    // ---- the gas ----

    [Test]
    public void GasPropertiesInvertAndKappaFallsWithTemperature() {
        foreach (double f in new[] { 0.0, 0.4, 1.0 }) {
            foreach (double t in new[] { 250.0, 800, 2600 }) {
                Assert.That(CombustionGas.Temperature(CombustionGas.InternalEnergy(t, f), f), Is.EqualTo(t).Within(1e-9 * t));
                Assert.That(CombustionGas.TemperatureFromEnthalpy(CombustionGas.Enthalpy(t, f), f), Is.EqualTo(t).Within(1e-9 * t));
            }
        }
        Assert.That(CombustionGas.Kappa(300, 0), Is.EqualTo(1.40).Within(0.01));
        Assert.That(CombustionGas.Kappa(2000, 1), Is.EqualTo(1.26).Within(0.02));
        Assert.That(CombustionGas.Kappa(2000, 0), Is.LessThan(CombustionGas.Kappa(300, 0)));
        // burning at 298 K changes no sensible energy: the heat released is the heating value
        Assert.That(CombustionGas.InternalEnergy(CombustionGas.ReferenceT, 1),
                    Is.EqualTo(CombustionGas.InternalEnergy(CombustionGas.ReferenceT, 0)).Within(1e-6));
    }

    [Test]
    public void OrificeFlowChokesAndVanishesAtEqualPressure() {
        double a = 1e-4, t = 300, r = 287, k = 1.4;
        double choked = a * 1e5 / Math.Sqrt(r * t) * Math.Sqrt(k) * Math.Pow(2 / (k + 1), (k + 1) / (2 * (k - 1)));
        Assert.That(CombustionGas.Orifice(a, 1e5, t, r, k, 0.3e5), Is.EqualTo(choked).Within(1e-9 * choked));
        Assert.That(CombustionGas.Orifice(a, 1e5, t, r, k, 0.5e5), Is.EqualTo(choked).Within(0.01 * choked), "just below critical");
        Assert.That(CombustionGas.Orifice(a, 1e5, t, r, k, 1e5), Is.EqualTo(0));
        double below = CombustionGas.Orifice(a, 1e5, t, r, k, 0.98499e5), above = CombustionGas.Orifice(a, 1e5, t, r, k, 0.98501e5);
        Assert.That(above, Is.EqualTo(below).Within(1e-3 * below), "continuous where it turns linear");
    }


    // ---- the mechanism ----

    [Test]
    public void GeometryGivesTheCompressionRatioAndKeepsThePartsApart() {
        foreach (double eps in new[] { 6.0, 10, 18, 22 }) {
            var g = new CombustionGeometry { CompressionRatio = eps };
            Assert.That(g.Volume(Math.PI) / g.Volume(0), Is.EqualTo(eps).Within(1e-9 * eps));
            Assert.That(g.Displacement, Is.EqualTo(442e-6).Within(1e-6));
            // the valves at the gas-exchange TDC (overlap) stay clear of the piston
            double clearance = g.HeadFaceHeight - g.PistonTopHeight(0);
            Assert.That(clearance, Is.EqualTo(g.ClearanceHeight).Within(1e-9));
            Assert.That(g.IntakeLift(0) + 0.001, Is.LessThan(clearance), $"intake valve at ε = {eps}");
            Assert.That(g.ExhaustLift(0) + 0.001, Is.LessThan(clearance), $"exhaust valve at ε = {eps}");
        }
        var geometry = new CombustionGeometry();
        for (int i = 1; i < 72; i++) {
            double th = 2 * Math.PI * i / 72, h = 1e-6;
            double numeric = (geometry.Volume(th + h) - geometry.Volume(th - h)) / (2 * h);
            Assert.That(geometry.VolumeDerivative(th), Is.EqualTo(numeric).Within(1e-6 * geometry.Displacement));
        }
        Assert.That(geometry.PistonBottomLowest, Is.GreaterThan(geometry.CrankAxisHeight + geometry.CrankRadius + 0.005),
                    "the skirt clears the crank");
    }

    [Test]
    public void ValvesOpenAndCloseOnTime() {
        var g = new CombustionGeometry();
        double Deg(double d) => d * Math.PI / 180;
        Assert.That(g.IntakeLift(Deg(108)), Is.EqualTo(g.IntakeMaxLift).Within(1e-9), "intake at its middle");
        Assert.That(g.IntakeLift(Deg(300)), Is.EqualTo(0), "intake shut in compression");
        Assert.That(g.ExhaustLift(Deg(400)), Is.EqualTo(0), "exhaust shut in the power stroke");
        Assert.That(g.ExhaustLift(Deg(612.5)), Is.EqualTo(g.ExhaustMaxLift).Within(1e-9), "exhaust at its middle");
        Assert.That(g.ExhaustLift(Deg(10)), Is.GreaterThan(0), "overlap: exhaust still open after TDC");
        Assert.That(g.IntakeLift(Deg(715)), Is.GreaterThan(0), "overlap: intake already open before TDC");
        Assert.That(g.IntakeLift(Deg(360)) + g.ExhaustLift(Deg(360)), Is.EqualTo(0), "both shut at the firing TDC");
    }

    [Test]
    public void StrokesFollowEachOther() {
        Assert.That(CombustionModel.StrokeAt(0.1), Is.EqualTo(CombustionModel.Stroke.Intake));
        Assert.That(CombustionModel.StrokeAt(Math.PI + 0.1), Is.EqualTo(CombustionModel.Stroke.Compression));
        Assert.That(CombustionModel.StrokeAt(2 * Math.PI + 0.1), Is.EqualTo(CombustionModel.Stroke.Power));
        Assert.That(CombustionModel.StrokeAt(3 * Math.PI + 0.1), Is.EqualTo(CombustionModel.Stroke.Exhaust));
        Assert.That(CombustionModel.StrokeAt(8 * Math.PI + 0.1), Is.EqualTo(CombustionModel.Stroke.Intake));
    }

    [Test]
    public void WiebeBurnsAllAndItsRateIntegratesToIt() {
        double length = 1.0, sum = 0, n = 20000;
        for (int i = 0; i < n; i++) sum += CombustionModel.WiebeRate((i + 0.5) / n * 3, length, 5, 2) * 3 / n;
        Assert.That(sum, Is.EqualTo(CombustionModel.Wiebe(3, 5, 2)).Within(1e-6));
        Assert.That(CombustionModel.Wiebe(1, 5, 2), Is.EqualTo(1 - Math.Exp(-5)).Within(1e-12), "99.3 % at Δθ");
    }

    [Test]
    public void ThrottleOpensMonotonically() {
        var m = new CombustionModel();
        double last = 0;
        for (int i = 0; i <= 100; i++) {
            double share = m.ThrottleShareFor(i / 100.0);
            Assert.That(share, Is.GreaterThan(last));
            last = share;
        }
        Assert.That(m.ThrottleShareFor(1), Is.EqualTo(1).Within(1e-12));
        Assert.That(CombustionModel.ThrottleAngleDeg(1), Is.EqualTo(90).Within(1e-9));
    }


    // ---- the ideal cycles ----

    [TestCase(CombustionFuel.Petrol, 10.0)]
    [TestCase(CombustionFuel.Diesel, 18.0)]
    public void IdealCycleWorkIsItsEfficiencyTimesTheHeat(CombustionFuel kind, double eps) {
        var g = new CombustionGeometry { CompressionRatio = eps };
        CombustionIdealCycle c = CombustionIdealCycle.Make(kind, eps, g.MaxVolume, 0.95e5, 330, 1100);
        var loop = c.Loop(4000);
        double work = 0;
        for (int i = 1; i < loop.Count; i++) work += 0.5 * (loop[i].p + loop[i - 1].p) * (loop[i].v - loop[i - 1].v);
        Assert.That(work, Is.EqualTo(c.Efficiency * c.Heat).Within(1e-3 * c.Heat));
        if (kind == CombustionFuel.Diesel) {
            Assert.That(c.Efficiency, Is.LessThan(CombustionIdealCycle.OttoEfficiency(eps)));
            Assert.That(c.P3, Is.EqualTo(c.P2).Within(1e-9 * c.P2), "heat at constant pressure");
        }
        Assert.That(CombustionIdealCycle.DieselEfficiency(eps, 1.000001), Is.EqualTo(CombustionIdealCycle.OttoEfficiency(eps)).Within(1e-5));
    }

    // a closed cylinder (no valves, no wall heat) of an air-standard gas, the charge burnt within ±2° of TDC (the burn
    // resolved by 16 steps): the model's own engine gives the Otto formula
    [Test]
    public void ClosedCycleWithAirStandardGasGivesTheOttoEfficiency() {
        const double cp = 1005;
        CombustionGas.UseConstantProperties(cp);
        var p = new CombustionParameters { HohenbergConstant = 0, KnockCalibration = 1e9, SparkAdvanceDeg = 2, OttoBurnDeg = 4 };
        p.Geometry.IntakeMaxLift = 0;
        p.Geometry.ExhaustMaxLift = 0;
        var m = new CombustionModel(p) { Fuel = CombustionFuel.Petrol, Operation = CombustionModel.Shaft.Bench, BenchSpeed = Omega(Bench) };
        m.SetCompressionRatioNow(10);
        m.SetUp(Math.PI, Omega(Bench), 400);                                    // BDC, start of compression
        double mass = 0.5e-3, fuel = mass / 20;
        m.SetCharge(mass, 330, fuel, 0);
        while (m.Angle < 3 * Math.PI) m.Advance(1e-4);                          // to the end of the power stroke
        double kappa = cp / (cp - CombustionGas.AirR);
        double efficiency = m.WorkThisCycle / m.HeatReleasedThisCycle;
        Assert.That(m.HeatReleasedThisCycle, Is.EqualTo(fuel * p.PetrolHeatingValue).Within(0.01 * fuel * p.PetrolHeatingValue));
        Assert.That(efficiency, Is.EqualTo(1 - Math.Pow(10, 1 - kappa)).Within(2e-3));
    }


    // ---- the running engine ----

    [Test]
    public void MotoredTheLoopIsSmallAndNegative() {
        CombustionModel firing = OnBench(CombustionFuel.Petrol, 10);
        CombustionModel motored = OnBench(CombustionFuel.Petrol, 10, firing: false);
        CombustionModel.Cycle c = motored.LastCycle;
        Assert.That(c.FuelSupplied, Is.EqualTo(0));
        Assert.That(c.Work, Is.LessThan(0), "heat loss and pumping");
        Assert.That(-c.Work, Is.LessThan(0.08 * firing.LastCycle.Work));
        // compression from the start of compression: between the isotherm and the isentrope, near the polytrope 1.3–1.4
        double isentropic = c.BdcPressure * Math.Pow(10, 1.4);
        Assert.That(c.PeakPressure, Is.InRange(0.8 * isentropic, 1.0 * isentropic));
        Assert.That(Math.Abs(c.PeakAngleDeg), Is.LessThan(3), "the motored peak sits at TDC");
        Assert.That(c.BrakePower, Is.LessThan(0), "the dynamometer drives the engine");
    }

    [TestCase(CombustionFuel.Petrol, 10.0)]
    [TestCase(CombustionFuel.Diesel, 18.0)]
    public void EnergyIsKeptPerCycle(CombustionFuel fuel, double eps) {
        CombustionModel m = OnBench(fuel, eps);
        CombustionModel.Cycle c = m.LastCycle;
        double balance = c.Work + c.WallHeat + c.EnergyChange - c.IntakeEnthalpy - c.ExhaustEnthalpy - c.InjectedEnthalpy;
        Assert.That(c.HeatReleased, Is.EqualTo(balance).Within(1e-6 * c.HeatReleased));
        // and the fuel's energy goes to work, wall, exhaust (with the unburnt rest)
        Assert.That(c.FuelEnergy, Is.EqualTo(c.Work + c.WallHeat + c.ExhaustLoss + c.EnergyChange).Within(1e-6 * c.FuelEnergy));
        Assert.That(c.FuelBurnt / c.FuelSupplied, Is.GreaterThan(0.98));
        Assert.That(Math.Abs(c.EnergyChange), Is.LessThan(0.01 * c.FuelEnergy), "a steady cycle");
    }

    [Test]
    public void FullLoadIsRealistic() {
        CombustionModel otto = OnBench(CombustionFuel.Petrol, 10), diesel = OnBench(CombustionFuel.Diesel, 18);
        Assert.That(Imep(otto) / 1e5, Is.InRange(9, 13), "petrol IMEP, naturally aspirated");
        Assert.That(Imep(diesel) / 1e5, Is.InRange(8, 12), "diesel IMEP");
        Assert.That(otto.LastCycle.PeakPressure / 1e5, Is.InRange(45, 75));
        Assert.That(diesel.LastCycle.PeakPressure / 1e5, Is.InRange(60, 95));
        Assert.That(otto.LastCycle.Efficiency, Is.InRange(0.33, 0.43));
        Assert.That(diesel.LastCycle.Efficiency, Is.InRange(0.40, 0.50));
        Assert.That(diesel.LastCycle.Efficiency, Is.GreaterThan(otto.LastCycle.Efficiency));
        Assert.That(otto.LastCycle.Lambda, Is.EqualTo(1).Within(0.03));
        Assert.That(diesel.LastCycle.Lambda, Is.InRange(1.2, 1.6));
        Assert.That(otto.LastCycle.MeanExhaustTemperature, Is.GreaterThan(diesel.LastCycle.MeanExhaustTemperature));
        // both stay below their air-standard cycles
        foreach (CombustionModel m in new[] { otto, diesel }) {
            CombustionModel.Cycle c = m.LastCycle;
            var ideal = CombustionIdealCycle.Make(c.Fuel, c.CompressionRatio, m.Geometry.MaxVolume, c.BdcPressure, c.BdcTemperature, c.FuelEnergy);
            Assert.That(c.Efficiency, Is.LessThan(0.8 * ideal.Efficiency));
        }
    }

    [TestCase(CombustionFuel.Petrol, 7.0, 9.5)]
    [TestCase(CombustionFuel.Diesel, 16.0, 22.0)]
    public void EfficiencyRisesWithTheCompressionRatio(CombustionFuel fuel, double low, double high) {
        var p = new CombustionParameters { KnockCalibration = 1e9 };            // efficiency only, without knock
        double a = OnBench(fuel, low, p: p).LastCycle.Efficiency;
        double b = OnBench(fuel, high, p: new CombustionParameters { KnockCalibration = 1e9 }).LastCycle.Efficiency;
        Assert.That(b, Is.GreaterThan(a + 0.01));
    }

    [Test]
    public void PetrolKnocksAboveItsLimitAtFullLoad() {
        Assert.That(OnBench(CombustionFuel.Petrol, 9.5).LastCycle.Knock, Is.False, "ε = 9.5");
        Assert.That(OnBench(CombustionFuel.Petrol, 10).LastCycle.Knock, Is.False, "ε = 10, the default");
        Assert.That(OnBench(CombustionFuel.Petrol, 11).LastCycle.Knock, Is.True, "ε = 11");
        Assert.That(OnBench(CombustionFuel.Petrol, 11, load: 0.4).LastCycle.Knock, Is.False, "ε = 11 at part load");
        var early = new CombustionParameters { SparkAdvanceDeg = 40 };
        Assert.That(OnBench(CombustionFuel.Petrol, 10, p: early).LastCycle.Knock, Is.True, "ε = 10, spark too early");
    }

    [Test]
    public void KnockRaisesThePeakPressure() {
        var quiet = new CombustionParameters { KnockCalibration = 1e9 };
        double smooth = OnBench(CombustionFuel.Petrol, 12, p: quiet).LastCycle.PeakPressure;
        CombustionModel.Cycle knocking = OnBench(CombustionFuel.Petrol, 12).LastCycle;
        Assert.That(knocking.Knock, Is.True);
        // the end gas autoignites late in the burn, so the rise is small; real knock shows as the chamber's ringing,
        // which the oscilloscope adds to the measured pressure (CombustionController)
        Assert.That(knocking.PeakPressure, Is.GreaterThan(1.01 * smooth));
    }

    [Test]
    public void DieselNeedsAHighCompressionRatioToIgnite() {
        CombustionModel low = OnBench(CombustionFuel.Diesel, 13);
        Assert.That(low.LastCycle.Misfire, Is.True, "ε = 13: too cold at injection");
        Assert.That(low.LastCycle.FuelBurnt, Is.LessThan(0.01 * low.LastCycle.FuelSupplied));
        Assert.That(low.LastCycle.Work, Is.LessThan(0));
        CombustionModel normal = OnBench(CombustionFuel.Diesel, 18);
        Assert.That(normal.LastCycle.Misfire, Is.False);
        Assert.That(normal.LastCycle.Fired, Is.True);
        Assert.That(normal.LastCycle.Knock, Is.False, "no knock for diesel");
    }

    [Test]
    public void PetrolPartLoadIsThrottledDieselIsNot() {
        CombustionModel ottoFull = OnBench(CombustionFuel.Petrol, 10), ottoPart = OnBench(CombustionFuel.Petrol, 10, 0.3);
        CombustionModel dieselFull = OnBench(CombustionFuel.Diesel, 18), dieselPart = OnBench(CombustionFuel.Diesel, 18, 0.3);
        Assert.That(ottoPart.PlenumPressure, Is.LessThan(0.75 * ottoFull.PlenumPressure), "the throttle lowers the intake pressure");
        Assert.That(dieselPart.PlenumPressure, Is.GreaterThan(0.95e5), "no throttle");
        Assert.That(ottoPart.LastCycle.PumpingWork, Is.LessThan(1.5 * ottoFull.LastCycle.PumpingWork), "a larger pumping loop (negative)");
        Assert.That(ottoPart.LastCycle.Efficiency, Is.LessThan(ottoFull.LastCycle.Efficiency - 0.03));
        Assert.That(dieselPart.LastCycle.Efficiency, Is.GreaterThan(dieselFull.LastCycle.Efficiency - 0.02), "quantity control keeps η");
        Assert.That(dieselPart.LastCycle.Efficiency, Is.GreaterThan(ottoPart.LastCycle.Efficiency + 0.05));
    }

    [TestCase(CombustionFuel.Petrol, 10.0)]
    [TestCase(CombustionFuel.Diesel, 18.0)]
    public void BrakePowerRisesWithTheLoad(CombustionFuel fuel, double eps) {
        double last = double.NegativeInfinity;
        foreach (double load in new[] { 0.25, 0.5, 0.75, 1.0 }) {
            double power = OnBench(fuel, eps, load).LastCycle.BrakePower;
            Assert.That(power, Is.GreaterThan(last), $"load {load}");
            last = power;
        }
        Assert.That(last, Is.InRange(5000, 9000), "W at 2000 rpm, full load");
    }


    // ---- the free-running engine ----

    [TestCase(CombustionFuel.Petrol, 10.0)]
    [TestCase(CombustionFuel.Diesel, 18.0)]
    public void TheStarterStartsItAndTheGovernorHoldsTheIdle(CombustionFuel fuel, double eps) {
        var m = new CombustionModel { Fuel = fuel, Operation = CombustionModel.Shaft.Free, Governor = true };
        m.SetCompressionRatioNow(eps);
        m.SetUp(0.3 * Math.PI, 0, 380);
        m.StarterEngaged = true;
        double fired = double.NaN;
        while (m.Time < 3) {
            m.Advance(1e-4);
            if (m.StarterEngaged && m.Rpm > 600) { m.StarterEngaged = false; fired = m.Time; }
        }
        Assert.That(fired, Is.LessThan(1.5), "fires within a second or so of cranking");
        Seconds(m, 8);
        double a0 = m.Angle, t0 = m.Time;
        Seconds(m, 2);
        double mean = Rpm((m.Angle - a0) / (m.Time - t0));
        Assert.That(mean, Is.EqualTo(m.Parameters.IdleRpm).Within(40));
        Assert.That(m.LastCycle.Misfire, Is.False);
    }

    [Test]
    public void WithoutFuelItRunsDown() {
        var m = new CombustionModel { Fuel = CombustionFuel.Petrol, Operation = CombustionModel.Shaft.Free, Governor = true };
        m.SetCompressionRatioNow(10);
        m.SetUp(0, Omega(850), 380);
        Seconds(m, 3);
        m.Firing = false;
        Seconds(m, 20);
        Assert.That(Math.Abs(m.Rpm), Is.LessThan(30));
    }

    [Test]
    public void TheStepIsSmallEnough() {
        // halving the crank-angle step changes the full-load efficiency by less than 0.002
        double coarse = OnBench(CombustionFuel.Diesel, 18).LastCycle.Efficiency;
        var fine = new CombustionParameters { MaxStepDeg = 0.125 };
        Assert.That(OnBench(CombustionFuel.Diesel, 18, p: fine).LastCycle.Efficiency, Is.EqualTo(coarse).Within(0.002));
    }
}
