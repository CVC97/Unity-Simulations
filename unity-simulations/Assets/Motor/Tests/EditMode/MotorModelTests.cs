using System;
using NUnit.Framework;


// The machine and the conductor swing (motor_plan.md §3). Also run outside Unity with `dotnet test` (design notes §11).
public class MotorModelTests {
    private static double Rpm(double omega) => omega * 30 / Math.PI;

    private static MachineModel Motor(MotorField field = MotorField.Radial, MotorRings rings = MotorRings.Commutator, double volts = 12) {
        var m = new MachineModel {
            FieldShape = field, Rings = rings, Circuit = MotorCircuit.Supply, SupplyOn = true, SupplyVoltage = volts,
        };
        m.Reset(Math.PI / 2);
        return m;
    }

    private static void Run(MachineModel m, double seconds) {
        double h = m.Parameters.Step;
        int steps = (int)Math.Round(seconds / h);
        for (int i = 0; i < steps; i++) m.Step(h);
    }

    private static void Run(SwingModel s, double seconds) {
        double h = s.Parameters.Step;
        int steps = (int)Math.Round(seconds / h);
        for (int i = 0; i < steps; i++) s.Step(h);
    }


    // ---- the machine ----

    [Test]
    public void TorqueAndEmfComeFromOneFunction() {
        var m = new MachineModel { FieldShape = MotorField.Radial };
        double k = m.Parameters.CoilConstant;
        Assert.That(k, Is.EqualTo(80 * 0.3 * 2 * 0.045 * 0.09).Within(1e-12));
        // the radial shape: full under the poles, zero across the gap, odd and antiperiodic
        Assert.That(m.Shape(Math.PI / 2), Is.EqualTo(1).Within(1e-12));
        Assert.That(m.Shape(0), Is.EqualTo(0).Within(1e-12));
        Assert.That(m.Shape(-Math.PI / 2), Is.EqualTo(-1).Within(1e-12));
        for (double a = 0; a < 2 * Math.PI; a += 0.1) {
            Assert.That(m.Shape(a + Math.PI), Is.EqualTo(-m.Shape(a)).Within(1e-12));
        }
        m.FieldShape = MotorField.Uniform;
        Assert.That(m.Shape(0.7), Is.EqualTo(Math.Sin(0.7)).Within(1e-12));
    }

    [Test]
    public void EnergyIsConservedInTheMotor([Values(MotorField.Radial, MotorField.Uniform)] MotorField field,
                                            [Values(MotorRings.Commutator, MotorRings.SlipRings)] MotorRings rings) {
        MachineModel m = Motor(field, rings);
        m.LoadTorque = 0.05;
        Run(m, 3);
        // electrical: the source = Joule + converted + sparks + stored in the coil
        double electrical = m.SourceEnergy - (m.CoilHeat + m.SupplyHeat + m.ConvertedEnergy + m.SparkEnergy + m.MagneticEnergy);
        Assert.That(Math.Abs(electrical), Is.LessThan(1e-6 * m.SourceEnergy + 1e-9), "electrical balance");
        // mechanical: converted + drive = friction + brake + kinetic
        double mechanical = m.ConvertedEnergy + m.DriveEnergy - (m.FrictionEnergy + m.BrakeEnergy + m.KineticEnergy);
        Assert.That(Math.Abs(mechanical), Is.LessThan(1e-6 * Math.Abs(m.ConvertedEnergy) + 1e-9), "mechanical balance");
    }

    [Test]
    public void EnergyIsConservedInTheGeneratorWithTheLamp() {
        var m = new MachineModel { Circuit = MotorCircuit.Lamp, DriveEngaged = true, DriveSpeed = 600 * Math.PI / 30 };
        m.Reset(0.3);
        Run(m, 4);
        double electrical = m.SourceEnergy - (m.CoilHeat + m.SupplyHeat + m.LampEnergy + m.ConvertedEnergy + m.SparkEnergy + m.MagneticEnergy);
        Assert.That(Math.Abs(electrical), Is.LessThan(1e-6 * Math.Abs(m.ConvertedEnergy)), "electrical balance");
        Assert.That(m.ConvertedEnergy, Is.LessThan(0), "the generator turns mechanical into electrical energy");
        double mechanical = m.ConvertedEnergy + m.DriveEnergy - (m.FrictionEnergy + m.BrakeEnergy + m.KineticEnergy);
        Assert.That(Math.Abs(mechanical), Is.LessThan(1e-6 * m.DriveEnergy), "mechanical balance");
        // the drive's power = the lamp's + the losses (over the last turn)
        MachineModel.Means mean = m.LastMeans;
        Assert.That(mean.LampPower, Is.GreaterThan(2), "the lamp is lit");
        Assert.That(mean.DrivePower, Is.GreaterThan(mean.LampPower));
    }

    [Test]
    public void StartingCurrentIsLargeAndFallsWithTheSpeed() {
        // held by the brake, the motor draws U/R (L/R ≈ 4 ms: risen after 30 ms)
        MachineModel m = Motor();
        double rTotal = m.Parameters.CoilResistance + m.Parameters.BrushResistance + m.Parameters.SupplyResistance;
        m.LoadTorque = 20;
        Run(m, 0.05);
        Assert.That(m.TerminalCurrent, Is.EqualTo(12 / rTotal).Within(0.01 * 12 / rTotal), "starting current U/R");
        // free, it starts with nearly that and the current falls as the back EMF grows
        m = Motor();
        double startCurrent = 0;
        for (int i = 0; i < 500; i++) { m.Step(m.Parameters.Step); startCurrent = Math.Max(startCurrent, m.TerminalCurrent); }
        Assert.That(startCurrent, Is.GreaterThan(0.9 * 12 / rTotal));
        Run(m, 1.5);
        double midCurrent = m.LastMeans.Current;
        Run(m, 6);
        Assert.That(midCurrent, Is.LessThan(startCurrent));
        Assert.That(m.LastMeans.Current, Is.LessThan(0.2 * midCurrent + 0.05));
    }

    [Test]
    public void NoLoadSpeedIsTheVoltageOverTheMeanConstant() {
        MachineModel m = Motor();
        Run(m, 10);
        // between U over the trapezoid's mean and U over its peak: the coil's inductance lets the current run on into
        // the poles, where the EMF exceeds U and the current reverses (it brakes there, drives across the gaps)
        double halfGap = m.Parameters.PoleGapHalfDeg * Math.PI / 180;
        double kMean = m.Parameters.CoilConstant * (1 - halfGap / Math.PI);
        double omega = m.LastMeans.Rpm * Math.PI / 30;
        Assert.That(omega, Is.LessThan(12 / kMean));
        Assert.That(omega, Is.GreaterThan(0.98 * 12 / m.Parameters.CoilConstant));
        Assert.That(m.LastMeans.Current, Is.LessThan(0.1), "a small current carries the friction");
        Assert.That(m.LastMeans.Current, Is.GreaterThan(0));
    }

    [Test]
    public void LoadSlowsTheMotorAndDrawsMoreCurrent() {
        MachineModel m = Motor();
        Run(m, 8);
        double rpm0 = m.LastMeans.Rpm, current0 = m.LastMeans.Current;
        m.LoadTorque = 0.25;
        Run(m, 8);
        Assert.That(m.LastMeans.Rpm, Is.LessThan(0.85 * rpm0));
        Assert.That(m.LastMeans.Current, Is.GreaterThan(current0 + 0.5));
        // torque balance: the mean electromagnetic torque carries the brake and the friction
        double omega = m.LastMeans.Rpm * Math.PI / 30;
        double torque = m.LastMeans.MechanicalPower / omega;
        Assert.That(torque, Is.EqualTo(0.25 + m.FrictionTorque(omega)).Within(0.01));
    }

    [Test]
    public void CommutatorKeepsTheTorqueOneWay() {
        MachineModel m = Motor();
        m.LoadTorque = 0.15;                                                    // loaded: below the EMF's peak (at no load the
        Run(m, 6);                                                              // current reverses under the poles, see above)
        double minTorque = double.MaxValue, maxTorque = double.MinValue;
        int reversals = 0;
        double lastSign = Math.Sign(m.CoilCurrent);
        double start = m.Angle;
        while (m.Angle - start < 4 * Math.PI) {
            m.Step(m.Parameters.Step);
            minTorque = Math.Min(minTorque, m.ElectromagneticTorque);
            maxTorque = Math.Max(maxTorque, m.ElectromagneticTorque);
            double sign = Math.Sign(m.CoilCurrent);
            if (sign != 0 && lastSign != 0 && sign != lastSign) reversals++;
            if (sign != 0) lastSign = sign;
        }
        Assert.That(minTorque, Is.GreaterThan(-1e-3), "no torque against the motion");
        Assert.That(maxTorque, Is.GreaterThan(0));
        Assert.That(reversals, Is.EqualTo(4), "the coil current reverses every half turn");
        Assert.That(m.SparkCount, Is.GreaterThan(0), "and the brushes spark");
    }

    [Test]
    public void WithSlipRingsADcMotorOnlyRocks() {
        // it turns towards φ = π (the coil across the field) and rocks about it; the current brakes it only where the
        // coil's sides are under the poles, so it settles slowly
        MachineModel m = Motor(MotorField.Radial, MotorRings.SlipRings);
        double min = double.MaxValue, max = double.MinValue;
        for (int i = 0; i < 200000; i++) {
            m.Step(m.Parameters.Step);
            min = Math.Min(min, m.Angle);
            max = Math.Max(max, m.Angle);
        }
        Assert.That(max - min, Is.LessThan(2 * Math.PI), "no full turn");
        Assert.That(MachineModel.Wrap(m.Angle - Math.PI), Is.EqualTo(0).Within(0.6));
    }

    [Test]
    public void SlipRingGeneratorGivesASineOfAmplitudeNBAOmega() {
        var m = new MachineModel { FieldShape = MotorField.Uniform, Rings = MotorRings.SlipRings, Circuit = MotorCircuit.Open };
        m.Reset(0);
        double omega = 400 * Math.PI / 30;
        m.SetVelocity(omega);
        m.DriveEngaged = true;
        m.DriveSpeed = omega + m.FrictionTorque(omega) / m.Parameters.DriveStiffness;   // holds ω against the friction
        Run(m, 1);
        double peak = 0, start = m.Angle;
        double vMin = double.MaxValue;
        while (m.Angle - start < 2 * Math.PI) {
            m.Step(m.Parameters.Step);
            peak = Math.Max(peak, m.TerminalVoltage);
            vMin = Math.Min(vMin, m.TerminalVoltage);
        }
        double amplitude = m.Parameters.CoilConstant * m.AngularVelocity;
        Assert.That(peak, Is.EqualTo(amplitude).Within(0.005 * amplitude));
        Assert.That(vMin, Is.EqualTo(-amplitude).Within(0.005 * amplitude), "alternating");
        Assert.That(Math.Abs(m.LastMeans.Voltage), Is.LessThan(0.01 * amplitude), "no mean");
    }

    [Test]
    public void CommutatorRectifies() {
        var m = new MachineModel { FieldShape = MotorField.Uniform, Rings = MotorRings.Commutator, Circuit = MotorCircuit.Open };
        m.Reset(0);
        double omega = 600 * Math.PI / 30;
        m.SetVelocity(omega);
        m.DriveEngaged = true;
        m.DriveSpeed = omega + m.FrictionTorque(omega) / m.Parameters.DriveStiffness;
        Run(m, 1);
        double vMin = double.MaxValue, start = m.Angle;
        while (m.Angle - start < 2 * Math.PI) {
            m.Step(m.Parameters.Step);
            vMin = Math.Min(vMin, m.TerminalVoltage);
        }
        Run(m, 0.2);
        double peak = m.Parameters.CoilConstant * m.AngularVelocity;
        double eps = m.Parameters.CommutatorGapHalfDeg * Math.PI / 180;
        Assert.That(vMin, Is.GreaterThan(-1e-9), "pulsing direct voltage");
        // the mean of |sin| is 2/π; the gaps (open: the voltmeter reads 0) take ε at each end of a half turn
        Assert.That(m.LastMeans.Voltage / peak, Is.EqualTo(2 / Math.PI * Math.Cos(eps)).Within(0.005));
    }

    [Test]
    public void DrivenAboveItsNoLoadSpeedTheMotorFeedsTheSupply() {
        MachineModel m = Motor();
        Run(m, 8);
        Assert.That(m.LastMeans.Current, Is.GreaterThan(0));
        m.DriveEngaged = true;
        m.DriveSpeed = 900 * Math.PI / 30;
        Run(m, 6);
        Assert.That(m.LastMeans.Current, Is.LessThan(-0.3), "the current reverses");
        Assert.That(m.LastMeans.SourcePower, Is.LessThan(0), "the source takes energy");
        Assert.That(m.LastMeans.Emf, Is.GreaterThan(12));
    }

    [Test]
    public void LampLightsWithTheSpeed() {
        var m = new MachineModel { Circuit = MotorCircuit.Lamp, DriveEngaged = true, DriveSpeed = 200 * Math.PI / 30 };
        m.Reset(0.3);
        Run(m, 4);
        double slow = m.LampKelvin;
        m.DriveSpeed = 600 * Math.PI / 30;
        Run(m, 4);
        Assert.That(m.LampKelvin, Is.GreaterThan(slow + 500));
        Assert.That(m.LampKelvin, Is.LessThan(3300));
        // switching the lamp off: the drive works less
        double withLamp = m.LastMeans.DrivePower;
        m.Circuit = MotorCircuit.Open;
        Run(m, 3);
        Assert.That(m.LastMeans.DrivePower, Is.LessThan(0.2 * withLamp));
        Assert.That(m.LastMeans.Rpm, Is.GreaterThan(Rpm(m.DriveSpeed) * 0.97), "and the drive hardly droops");
    }

    [Test]
    public void SwitchedOffTheMotorCoastsAndTheCurrentStops() {
        MachineModel m = Motor();
        Run(m, 8);
        m.SupplyOn = false;
        m.Step(m.Parameters.Step);
        Assert.That(m.TerminalCurrent, Is.EqualTo(0));
        double rpm = m.Rpm;
        Run(m, 0.5);
        Assert.That(m.Rpm, Is.GreaterThan(0.5 * rpm), "it coasts");
        Assert.That(m.TerminalVoltage, Is.GreaterThan(5), "the voltmeter shows the EMF it still makes");
    }


    // ---- the swing ----

    private static SwingModel Swing(double current) {
        var s = new SwingModel { Circuit = MotorCircuit.Supply, SupplyOn = true, SupplyCurrent = current };
        s.Reset();
        return s;
    }

    [Test]
    public void SwingSettlesAtTheForceBalance() {
        SwingModel s = Swing(1);
        Run(s, 300);
        Assert.That(Math.Tan(s.Angle), Is.EqualTo(s.EquilibriumTangent(1)).Within(1e-4));
        Assert.That(s.Angle, Is.GreaterThan(0), "north pole above, current along +z: into the magnet");
    }

    [Test]
    public void ReversingTheCurrentOrTheMagnetSwingsTheOtherWay() {
        SwingModel a = Swing(2);
        a.Reversed = true;
        Run(a, 300);
        SwingModel b = Swing(2);
        b.MagnetFlipped = true;
        Run(b, 300);
        SwingModel c = Swing(2);
        c.Reversed = true;
        c.MagnetFlipped = true;
        Run(c, 300);
        Assert.That(a.Angle, Is.LessThan(-0.05));
        Assert.That(b.Angle, Is.EqualTo(a.Angle).Within(1e-9));
        Assert.That(c.Angle, Is.EqualTo(-a.Angle).Within(1e-9));
    }

    [Test]
    public void FullCurrentStaysClearOfTheMagnet() {
        SwingModel s = Swing(5);
        double max = 0;
        for (int i = 0; i < 4000; i++) {                                        // switched on from rest: the overshoot
            s.Step(s.Parameters.Step);
            max = Math.Max(max, s.Angle);
            Assert.That(s.AtStop, Is.False);
        }
        Assert.That(max * 180 / Math.PI, Is.GreaterThan(25));
    }

    [Test]
    public void ClosedCircuitBrakesTheSwing() {
        double Amplitude(MotorCircuit circuit) {
            var s = new SwingModel { Circuit = circuit };
            s.Reset();
            s.Push();
            Run(s, 8);
            double a = 0;
            for (int i = 0; i < 2000; i++) { s.Step(s.Parameters.Step); a = Math.Max(a, Math.Abs(s.Angle)); }
            return a;
        }
        double open = Amplitude(MotorCircuit.Open), shorted = Amplitude(MotorCircuit.Short);
        Assert.That(shorted, Is.LessThan(0.4 * open));
        Assert.That(open, Is.GreaterThan(0.6 * new SwingParameters().PushSpeed / new SwingParameters().LeadLength
                                         / Math.Sqrt(9.81 / 0.12)), "air alone brakes little");
    }

    [Test]
    public void SwingEnergyBalances([Values(MotorCircuit.Supply, MotorCircuit.Short, MotorCircuit.Open)] MotorCircuit circuit) {
        var s = new SwingModel { Circuit = circuit, SupplyOn = true, SupplyCurrent = 3 };
        s.Reset();
        s.Push();
        double e0 = s.MechanicalEnergy;
        Run(s, 5);
        double balance = e0 + s.SourceEnergy - s.JouleEnergy - s.AirEnergy - s.MechanicalEnergy;
        Assert.That(Math.Abs(balance), Is.LessThan(1e-7));
        if (circuit == MotorCircuit.Open) Assert.That(s.Current, Is.EqualTo(0));
        if (circuit == MotorCircuit.Short) Assert.That(s.JouleEnergy, Is.GreaterThan(s.AirEnergy));
    }

    [Test]
    public void MovingRodInducesBLv() {
        var s = new SwingModel { Circuit = MotorCircuit.Open };
        s.Reset(0, 1.0);                                                        // 0.12 m/s through the middle
        Assert.That(s.Voltage, Is.EqualTo(0.2 * 0.05 * 0.12).Within(1e-9));
    }
}
