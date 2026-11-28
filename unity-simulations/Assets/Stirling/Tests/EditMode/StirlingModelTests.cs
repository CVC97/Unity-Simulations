using System;
using NUnit.Framework;


// Checks of StirlingModel (stirling_plan.md §3) with the estimated engine and the controller's step (0.25 ms). Run in
// Unity: Window → General → Test Runner → EditMode → Run All. Plain NUnit, no UnityEngine, so the same file also runs
// outside Unity (dotnet test, design_notes.md).
public class StirlingModelTests {
    private const double H = 2.5e-4;                        // s, the controller's step
    private const double Hot = 600, Cold = 295;             // K, for the analysis at fixed temperatures


    private static double Rpm(double omega) => omega * 60 / (2 * Math.PI);
    private static double Omega(double rpm) => rpm * 2 * Math.PI / 60;

    private static void Run(StirlingModel m, double seconds) {
        double end = m.Time + seconds;
        while (m.Time < end) m.Step(H);
    }

    // the speed averaged over `seconds` (the shaft speed ripples within a turn)
    private static double MeanOmega(StirlingModel m, double seconds) {
        double a0 = m.Angle, t0 = m.Time;
        Run(m, seconds);
        return (m.Angle - a0) / (m.Time - t0);
    }

    private static StirlingModel WarmEngine(double heater = 200, double load = 0, StirlingParameters p = null) {
        var m = new StirlingModel(p) { HeaterPower = heater, BrakeTorque = load };
        m.SetWarm();
        return m;
    }

    private static StirlingModel Driven(double rpm) {
        var m = new StirlingModel { Operation = StirlingModel.Mode.Driven, HeaterPower = 0, MotorSpeed = Omega(rpm) };
        m.SetAmbient();
        return m;
    }

    // Schmidt's textbook engine: sinusoidal motion (infinitely long rods)
    private static StirlingParameters Sinusoidal() {
        var p = new StirlingParameters();
        p.Geometry.DisplacerRod = 0;
        p.Geometry.PistonRod = 0;
        return p;
    }


    // ---- Schmidt's closed form ----
    // With sinusoidal motion, V_e/T_H + V_r/T_R + V_c/T_C = K + a cos θ + b sin θ = K + c cos(θ − β), so
    //   p = mR / (K + c cos(θ − β)) = p_mean √(1 − δ²) / (1 + δ cos(θ − β)),   δ = c/K, p_mean = mR / √(K² − c²),
    //   W = ∮ p dV with dV/dθ = A r_p sin(θ − α):  W = mR A r_p sin(β − α) (2π/c) (1 − K/√(K² − c²)).
    private static void SchmidtCoefficients(StirlingGeometry g, double hot, double cold, out double k, out double c, out double beta) {
        double tr = StirlingModel.LogMean(hot, cold);
        double a = g.Area, rd = g.DisplacerCrank, rp = g.PistonCrank, alpha = g.PhaseLead;
        double overlap = Math.Sqrt(rd * rd + rp * rp - 2 * rd * rp * Math.Cos(alpha));   // −min(r_d cos θ − r_p cos(θ − α))
        k = (g.ExpansionDead + a * rd) / hot + g.RegeneratorVolume / tr + (g.CompressionDead + a * overlap) / cold;
        double cosCoeff = -a * rd / hot + a * (rd - rp * Math.Cos(alpha)) / cold;
        double sinCoeff = -a * rp * Math.Sin(alpha) / cold;
        c = Math.Sqrt(cosCoeff * cosCoeff + sinCoeff * sinCoeff);
        beta = Math.Atan2(sinCoeff, cosCoeff);
    }

    [Test]
    public void PressureFollowsSchmidtsClosedForm() {
        var m = new StirlingModel(Sinusoidal());
        SchmidtCoefficients(m.Geometry, Hot, Cold, out double k, out double c, out double beta);
        double delta = c / k, pMean = m.GasConstantTimesMass / Math.Sqrt(k * k - c * c);
        for (int i = 0; i < 36; i++) {
            double th = 2 * Math.PI * i / 36;
            double expected = pMean * Math.Sqrt(1 - delta * delta) / (1 + delta * Math.Cos(th - beta));
            Assert.That(m.PressureAt(th, Hot, Cold), Is.EqualTo(expected).Within(1e-9 * expected), $"θ = {i * 10}°");
        }
    }

    [Test]
    public void WorkPerTurnFollowsSchmidtsClosedForm() {
        var m = new StirlingModel(Sinusoidal());
        StirlingGeometry g = m.Geometry;
        SchmidtCoefficients(g, Hot, Cold, out double k, out double c, out double beta);
        double expected = m.GasConstantTimesMass * g.Area * g.PistonCrank * Math.Sin(beta - g.PhaseLead)
                          * (2 * Math.PI / c) * (1 - k / Math.Sqrt(k * k - c * c));

        m.CycleIntegrals(Hot, Cold, 4000, out double work, out _, out _);

        Assert.That(expected, Is.GreaterThan(0), "an engine for T_H > T_C");
        Assert.That(work, Is.EqualTo(expected).Within(1e-9 * expected));
    }

    [Test]
    public void WithoutLossesTheEfficiencyIsCarnots() {
        // isothermal spaces with a perfect regenerator: the cycle integrals alone, at fixed temperatures
        var m = new StirlingModel();
        m.CycleIntegrals(Hot, Cold, 4000, out double work, out double qe, out double qc);
        Assert.That(work, Is.EqualTo(qe + qc).Within(1e-12 * qe));
        Assert.That(work / qe, Is.EqualTo(StirlingModel.CarnotEfficiency(Hot, Cold)).Within(1e-9));
    }


    // ---- energy bookkeeping, per turn of the running engine ----

    [TestCase(true, TestName = "First law per turn: W = Q_H + Q_C, with losses")]
    [TestCase(false, TestName = "First law per turn: W = Q_H + Q_C, without losses")]
    public void FirstLawPerTurn(bool losses) {
        var p = new StirlingParameters();
        if (!losses) {
            p.RegeneratorEffectiveness = 1;
            p.HeatLeak = 0;
        }
        StirlingModel m = WarmEngine(p: p);
        m.Push(40);
        Run(m, 20);

        StirlingModel.Turn t = m.LastTurn;
        Assert.That(m.HasTurn, Is.True);
        Assert.That(t.Work, Is.GreaterThan(0));
        Assert.That(t.Work, Is.EqualTo(t.HeatHot + t.HeatCold).Within(1e-9 * t.HeatHot));
        // the shaft: gas work (the buffer's ∮ p_b dV is zero per turn) = friction + brake + the flywheel's energy change;
        // the speeds at the turn's end are interpolated linearly within a step, so ½Iω² there is good to O(h²)
        double kinetic = 0.5 * p.Inertia * (t.EndSpeed * t.EndSpeed - t.StartSpeed * t.StartSpeed);
        Assert.That(t.Work, Is.EqualTo(t.FrictionWork + t.BrakeWork + kinetic).Within(1e-4 * t.Work));
    }

    [Test]
    public void EnergyOfTheHeadAndTheColdEndIsKept() {
        StirlingModel m = WarmEngine();
        m.Push(40);
        Run(m, 5);
        double coil0 = m.CoilTemperature, hot0 = m.HotTemperature, cold0 = m.ColdTemperature;
        int turns0 = m.TurnCount;
        double electric = 0, heatHot = 0, heatCold = 0, ambient = 0, water = 0;
        // sum whole turns: start counting at the next turn's end
        while (m.TurnCount == turns0) m.Step(H);
        coil0 = m.CoilTemperature; hot0 = m.HotTemperature; cold0 = m.ColdTemperature;
        int counted = m.TurnCount;
        for (int i = 0; i < 200; i++) {
            while (m.TurnCount == counted) m.Step(H);
            counted = m.TurnCount;
            StirlingModel.Turn t = m.LastTurn;
            electric += t.Electric;
            heatHot += t.HeatHot;
            heatCold += t.HeatCold;
            ambient += t.AmbientLoss;
            water += t.WaterHeat;
        }
        // the turn ends inside a step (interpolated), the temperatures are those at the step's end: compare to the
        // size of one step's heat flow
        StirlingParameters p = m.Parameters;
        double stored = p.CoilCapacity * (m.CoilTemperature - coil0) + p.HeadCapacity * (m.HotTemperature - hot0);
        double storedCold = p.ColdCapacity * (m.ColdTemperature - cold0);
        Assert.That(electric, Is.EqualTo(heatHot + ambient + stored).Within(0.002 * electric));
        Assert.That(-heatCold, Is.EqualTo(water + storedCold).Within(0.002 * -heatCold));
    }

    [Test]
    public void TheRealEngineIsWorseThanCarnotButRuns() {
        StirlingModel m = WarmEngine();
        m.Push(40);
        Run(m, 120);
        StirlingModel.Turn t = m.LastTurn;
        double efficiency = t.Work / t.HeatHot;
        double carnot = StirlingModel.CarnotEfficiency(t.MeanHot, t.MeanCold);
        Assert.That(efficiency, Is.GreaterThan(0.02));
        Assert.That(efficiency, Is.LessThan(0.8 * carnot));
    }


    // ---- the shaft ----

    [Test]
    public void AfterAPushItRunsUpToASteadySpeed() {
        StirlingModel m = WarmEngine();
        m.Push(40);
        Run(m, 300);
        double first = MeanOmega(m, 10);
        Run(m, 50);
        double second = MeanOmega(m, 10);
        Assert.That(Rpm(second), Is.InRange(300, 1000), "idle speed of a lecture engine");
        Assert.That(second, Is.EqualTo(first).Within(0.03 * first));
    }

    [Test]
    public void WithoutAPushItStays() {
        // warm, released at the dead point of the piston (no gas torque from the volume there); it may rock into the
        // nearest equilibrium but must not start by itself
        StirlingModel m = new StirlingModel { HeaterPower = 200 };
        m.SetWarm(m.Geometry.PhaseLead);
        Run(m, 30);
        Assert.That(Math.Abs(m.Angle - m.Geometry.PhaseLead), Is.LessThan(Math.PI));
        Assert.That(Math.Abs(m.AngularVelocity), Is.LessThan(0.5));
        Assert.That(m.HasTurn, Is.False);
    }

    [Test]
    public void TooMuchLoadStallsIt() {
        StirlingModel m = WarmEngine(load: 1.2);
        m.SetVelocity(Omega(400));
        Run(m, 20);
        Assert.That(Math.Abs(MeanOmega(m, 5)), Is.LessThan(Omega(10)));
    }

    [Test]
    public void BrakePowerHasAMaximumAtMediumLoad() {
        double Power(double load) {
            StirlingModel m = WarmEngine(load: load);
            m.SetVelocity(Omega(500));
            Run(m, 240);
            double angle = m.Angle, t0 = m.Time;
            Run(m, 20);
            return load * (m.Angle - angle) / (m.Time - t0);
        }
        double light = Power(0.1), medium = Power(0.45), heavy = Power(0.8);
        Assert.That(medium, Is.GreaterThan(light));
        Assert.That(medium, Is.GreaterThan(heavy));
    }


    // ---- driven by the motor ----

    [Test]
    public void DrivenForwardsItCoolsTheHeadBelowFreezing() {
        StirlingModel m = Driven(300);
        Run(m, 600);
        Assert.That(m.HotTemperature, Is.LessThan(273.15));
        Assert.That(m.LastTurn.HeatHot, Is.GreaterThan(0), "the head gives heat to the gas");
        Assert.That(m.LastTurn.MotorWork, Is.GreaterThan(0), "the motor works");
        Assert.That(m.LastTurn.Work, Is.LessThan(0), "work is done on the gas");
    }

    [Test]
    public void DrivenBackwardsItHeatsTheHead() {
        StirlingModel m = Driven(-300);
        Run(m, 600);
        Assert.That(m.HotTemperature, Is.GreaterThan(m.Parameters.AmbientTemperature + 20));
        Assert.That(m.LastTurn.HeatHot, Is.LessThan(0), "the gas gives heat to the head");
        Assert.That(m.LastTurn.MotorWork, Is.GreaterThan(0));
    }


    // ---- the rest ----

    [Test]
    public void StillTemperaturesAreSteady() {
        // the shaft held still (the motor at zero speed): otherwise the gas torque rocks it and pumps a little heat
        StirlingModel m = WarmEngine();
        m.Operation = StirlingModel.Mode.Driven;
        m.MotorSpeed = 0;
        double coil = m.CoilTemperature, hot = m.HotTemperature, cold = m.ColdTemperature;
        Run(m, 1);
        Assert.That(m.CoilTemperature, Is.EqualTo(coil).Within(1e-6));
        Assert.That(m.HotTemperature, Is.EqualTo(hot).Within(1e-6));
        Assert.That(m.ColdTemperature, Is.EqualTo(cold).Within(1e-6));
    }

    [Test]
    public void PhasesFollowEachOtherInTheEngineSense() {
        var m = new StirlingModel();
        Assert.That(m.PhaseAt(0), Is.EqualTo(StirlingModel.Phase.Compression));
        Assert.That(m.PhaseAt(Math.PI / 2), Is.EqualTo(StirlingModel.Phase.Heating));
        Assert.That(m.PhaseAt(Math.PI), Is.EqualTo(StirlingModel.Phase.Expansion));
        Assert.That(m.PhaseAt(3 * Math.PI / 2), Is.EqualTo(StirlingModel.Phase.Cooling));
        Assert.That(m.PhaseAt(-Math.PI / 2 + 0.01 + 4 * Math.PI), Is.EqualTo(StirlingModel.Phase.Cooling));
    }

    [Test]
    public void GeometryKeepsThePartsApart() {
        var g = new StirlingGeometry();
        double smallest = double.MaxValue;
        for (int i = 0; i < 3600; i++) {
            double th = 2 * Math.PI * i / 3600;
            smallest = Math.Min(smallest, g.DisplacerBottomHeight(th) - g.PistonTopHeight(th));
        }
        Assert.That(smallest, Is.EqualTo(g.Clearance).Within(1e-7));
        Assert.That(g.DisplacerPinHighest, Is.LessThan(g.PistonLowestBottom), "the crosshead stays below the piston");
        Assert.That(g.MinVolume, Is.LessThan(g.MaxVolume));
    }
}
