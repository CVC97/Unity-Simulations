using System;


public enum MotorRings { Commutator, SlipRings }
public enum MotorField { Radial, Uniform }
// what the apparatus' terminals are connected to: nothing but the voltmeter, the power supply, the lamp, a copper bridge
public enum MotorCircuit { Open, Supply, Lamp, Short }


// The demonstration machine (motor_plan.md §2–3), all numbers estimated: a double-T armature of soft iron (Ø 9 cm) with one coil
// between the curved pole shoes of a permanent horseshoe magnet (radial field), or the same coil without iron between
// flat poles (uniform field); a two-segment commutator or two slip rings with carbon brushes; a small flywheel and a
// pulley for the drive belt.
public sealed class MachineParameters {
    public int Turns = 80;
    public double CoilRadius = 0.045;                                           // m, the coil's sides from the axis (the air gap)
    public double CoilLength = 0.090;                                           // m, their active length along the axis
    public double Field = 0.30;                                                 // T, radial: in the air gap under a pole; uniform: everywhere
    public double PoleGapHalfDeg = 20;                                          // radial: half the gap between the pole shoes
    public double CommutatorGapHalfDeg = 5;                                     // half the insulating gap the brushes cross
    public double CoilResistance = 2.5;                                         // Ω (80 turns, 29 m of 0.5 mm copper)
    public double BrushResistance = 0.2;                                        // Ω, both brushes
    public double InductanceRadial = 0.010;                                     // H, the coil on the iron armature
    public double InductanceUniform = 0.002;                                    // H, the same coil in air
    public double InertiaRadial = 9e-3;                                         // kg m²: armature, flywheel (Ø 16 cm), pulley
    public double InertiaUniform = 6.5e-3;                                      // … without the iron
    public double CoulombFriction = 0.008;                                      // N m (bearings, brushes)
    public double ViscousFriction = 4e-5;                                       // N m s
    public double FrictionSpeed = 0.5;                                          // rad/s, below it the dry friction fades out
    public double SupplyResistance = 0.3;                                       // Ω, the supply and its leads
    public double LampWireResistance = 0.2;                                     // Ω, the leads to the lamp
    // the lamp: 12 V, 6 W; the filament's resistance ∝ T^1.2 (tungsten), it radiates ∝ T⁴, time constant at the rating
    public double LampVoltage = 12, LampPower = 6, LampKelvin = 2700, LampExponent = 1.2, LampTimeConstant = 0.08;
    public double AmbientKelvin = 293;
    // the drive: a motor behind, by a belt; its torque falls with the speed (T = c (ω_set − ω), as a DC motor at a
    // fixed voltage), capped
    public double DriveStiffness = 0.03;                                        // N m s
    public double DriveMaxTorque = 0.8;                                         // N m
    public double Step = 1e-4;                                                  // s

    // the coil's flux linkage amplitude N B A (V s): torque per ampere and EMF per rad/s at the coil's best angle
    public double CoilConstant => Turns * Field * 2 * CoilRadius * CoilLength;
    public double LampHotResistance => LampVoltage * LampVoltage / LampPower;
    // filament heat capacity, J/K, from the time constant: C = τ · dP/dT at the rating (≈ 4P/T)
    public double LampCapacity => LampTimeConstant * 4 * LampPower / LampKelvin;
}


// The machine as an electromechanical system: the armature's angle φ and rate ω, the coil current, the lamp's filament
// temperature, plus energy integrals, in one state vector (RK4, a fixed step).
//
// Conventions. φ = 0: the coil's plane across the field (most flux, no torque); φ counter-clockwise as seen from the
// front (commutator end). The coil's EMF and torque come from one function k(φ) = K f(φ) (K = N B A): the EMF
// e = k ω and the torque T = k i (motor convention: e i = T ω), so k_t = k_e and energy is conserved by construction.
// Uniform field: f = sin φ (Φ = B A cos φ). Radial pole shoes: f is a trapezoid, ±1 while the coil's sides are under the
// poles, linear across the gaps between them.
//
// The coil's ends go to the terminals (A, B) through two slip rings (always, the same way round) or through the two
// commutator segments: the connection's sign s flips at every half turn, and across the insulating gaps (±ε about
// φ = 0 and π) the circuit is open. Breaking a current there throws the coil's ½ L i² into a spark at the brush. The
// terminal current is i = s i_c (into A, motor convention), the voltmeter at the terminals reads U = V_A − V_B.
//
// The outer circuit is a Thevenin source (U_th, R_th): the supply (U₀, R_s), the lamp (0, R_lamp(T) + R_w), or nothing.
public class MachineModel {
    public MachineParameters Parameters { get; }

    // ---- inputs ----
    public MotorRings Rings = MotorRings.Commutator;
    public MotorField FieldShape = MotorField.Radial;
    public MotorCircuit Circuit = MotorCircuit.Supply;
    public bool SupplyOn = false;
    public double SupplyVoltage = 12;                                           // V
    public double LoadTorque = 0;                                               // N m, the brake on the flywheel
    public bool DriveEngaged = false;                                           // the belt from the drive motor
    public double DriveSpeed = 0;                                               // rad/s, the drive's set speed (at the armature)

    // ---- state ----
    // 0 φ, 1 ω, 2 i_c, 3 T_lamp, then energies (J): 4 source, 5 Joule in coil and brushes, 6 Joule in supply and leads,
    // 7 lamp, 8 converted (electrical → mechanical, ∫ T_em ω), 9 friction, 10 brake, 11 drive (into the shaft)
    private const int N = 12;
    private readonly double[] y = new double[N];
    private readonly double[] k1 = new double[N], k2 = new double[N], k3 = new double[N], k4 = new double[N], tmp = new double[N];

    public double Time { get; private set; }
    public double Angle => y[0];                                                // rad, unwrapped
    public double AngularVelocity => y[1];                                      // rad/s
    public double Rpm => y[1] * 30 / Math.PI;
    public double CoilCurrent => y[2];                                          // A, in the coil's own sense
    public double LampKelvin => y[3];
    public double SparkEnergy { get; private set; }                             // J, all sparks so far (commutator and switches)
    public double MagneticEnergy => 0.5 * Inductance * y[2] * y[2];
    public double KineticEnergy => 0.5 * Inertia * y[1] * y[1];
    public double SourceEnergy => y[4];
    public double CoilHeat => y[5];
    public double SupplyHeat => y[6];
    public double LampEnergy => y[7];
    public double ConvertedEnergy => y[8];
    public double FrictionEnergy => y[9];
    public double BrakeEnergy => y[10];
    public double DriveEnergy => y[11];

    // the last spark at the commutator (both brushes leave their segments at once): when, how much, and a counter
    public double LastSparkTime { get; private set; } = double.NegativeInfinity;
    public double LastSparkEnergy { get; private set; }
    public int SparkCount { get; private set; }

    public MachineModel(MachineParameters parameters = null) {
        Parameters = parameters ?? new MachineParameters();
        Reset(Math.PI / 2);
    }

    // at rest at angle φ, no current, the lamp cold
    public void Reset(double angle) {
        Array.Clear(y, 0, N);
        y[0] = angle;
        y[3] = Parameters.AmbientKelvin;
        Time = 0;
        SparkEnergy = 0;
        LastSparkTime = double.NegativeInfinity;
        LastSparkEnergy = 0;
        SparkCount = 0;
        ResetMeans();
    }

    public void SetVelocity(double omega) => y[1] = omega;

    // a running start: the energy integrals and the clock from zero, the state kept
    public void RestartClock() {
        for (int i = 4; i < N; i++) y[i] = 0;
        Time = 0;
        SparkEnergy = 0;
        LastSparkTime = double.NegativeInfinity;
        ResetMeans();
    }


    // ---- the machine's functions ----

    public double Inductance => FieldShape == MotorField.Radial ? Parameters.InductanceRadial : Parameters.InductanceUniform;
    public double Inertia => FieldShape == MotorField.Radial ? Parameters.InertiaRadial : Parameters.InertiaUniform;

    // f(φ): the coil's EMF per K ω (and torque per K i) at the angle
    public double Shape(double angle) {
        if (FieldShape == MotorField.Uniform) return Math.Sin(angle);
        return -RadialProfile(angle + Math.PI / 2, Parameters.PoleGapHalfDeg * Math.PI / 180);
    }

    // the radial field's direction factor at a position angle θ from the +x axis (the S pole on the right: +1, field
    // out of the armature; the N pole on the left: −1, into it), linear across the gaps at the top and bottom
    public static double RadialProfile(double theta, double halfGap) {
        double a = Math.Abs(Wrap(theta));                                       // 0 … π from the right
        return Math.Max(-1, Math.Min(1, (Math.PI / 2 - a) / halfGap));
    }

    // −π … π
    public static double Wrap(double angle) => angle - 2 * Math.PI * Math.Floor((angle + Math.PI) / (2 * Math.PI));

    // the connection's sign: slip rings +1; commutator +1 / −1 on the two half turns, 0 across the gaps
    public int Connection(double angle) {
        if (Rings == MotorRings.SlipRings) return 1;
        double eps = Parameters.CommutatorGapHalfDeg * Math.PI / 180;
        double a = angle - Math.PI * Math.Floor(angle / Math.PI);               // 0 … π within the half turn
        if (a < eps || a > Math.PI - eps) return 0;
        return Math.Floor(angle / Math.PI) % 2 == 0 ? 1 : -1;
    }

    public double LampResistance(double kelvin) =>
        Parameters.LampHotResistance * Math.Pow(Math.Max(kelvin, 1) / Parameters.LampKelvin, Parameters.LampExponent);

    public double LampRadiated(double kelvin) {
        MachineParameters p = Parameters;
        double t0 = Math.Pow(p.AmbientKelvin, 4);
        return p.LampPower * (Math.Pow(kelvin, 4) - t0) / (Math.Pow(p.LampKelvin, 4) - t0);
    }

    // the outer circuit as a source with an inner resistance; false: nothing connected
    private bool Outer(double lampKelvin, out double voltage, out double resistance) {
        voltage = 0;
        resistance = 0;
        switch (Circuit) {
            case MotorCircuit.Supply:
                if (!SupplyOn) return false;
                voltage = SupplyVoltage;
                resistance = Parameters.SupplyResistance;
                return true;
            case MotorCircuit.Lamp:
                resistance = LampResistance(lampKelvin) + Parameters.LampWireResistance;
                return true;
            default:
                return false;
        }
    }

    public bool Connected => Connection(y[0]) != 0 && Outer(y[3], out _, out _);

    // the drive's torque on the armature (N m) at the speed ω
    public double DriveTorque(double omega) {
        if (!DriveEngaged) return 0;
        double t = Parameters.DriveStiffness * (DriveSpeed - omega);
        return Math.Max(-Parameters.DriveMaxTorque, Math.Min(Parameters.DriveMaxTorque, t));
    }

    public double FrictionTorque(double omega) =>
        Parameters.CoulombFriction * Math.Tanh(omega / Parameters.FrictionSpeed) + Parameters.ViscousFriction * omega;

    public double BrakeTorque(double omega) => LoadTorque * Math.Tanh(omega / Parameters.FrictionSpeed);


    // ---- readouts of the present state ----

    public int PresentConnection => Connected ? Connection(y[0]) : 0;
    public double CoilEmf => Parameters.CoilConstant * Shape(y[0]) * y[1];      // V, the coil's own (motor convention)
    public double TerminalCurrent => PresentConnection * y[2];                  // A, into terminal A
    // the voltmeter at the terminals: with the machine connected, the outer circuit's voltage; open, the coil's EMF
    // through the brushes (or the outer source's, while the brushes stand on the gaps)
    public double TerminalVoltage {
        get {
            int s = Connection(y[0]);
            bool outer = Outer(y[3], out double u, out double r);
            if (s != 0 && outer) return u - r * s * y[2];
            if (s != 0) return s * CoilEmf;
            return outer ? u : 0;
        }
    }
    public double ElectromagneticTorque => Connected ? Parameters.CoilConstant * Shape(y[0]) * y[2] : 0;
    public double LampPowerNow => Circuit == MotorCircuit.Lamp && Connected ? LampResistance(y[3]) * y[2] * y[2] : 0;


    // ---- integration ----

    public void Step(double h) {
        // what changes between steps: the connection (piecewise constant over a step)
        int s = Connection(y[0]);
        bool outer = Outer(y[3], out _, out _);
        if ((s == 0 || !outer) && y[2] != 0) Spark(false);          // switched off: the spark is at the switch

        Derivatives(y, s, k1);
        Add(y, k1, h / 2, tmp); Derivatives(tmp, s, k2);
        Add(y, k2, h / 2, tmp); Derivatives(tmp, s, k3);
        Add(y, k3, h, tmp); Derivatives(tmp, s, k4);
        for (int i = 0; i < N; i++) y[i] += h / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]);
        Time += h;

        // the brush runs onto the gap with current flowing: the coil's field collapses in a spark
        int after = Connection(y[0]);
        if (after == 0 && s != 0 && y[2] != 0) Spark(true);
        UpdateMeans(h);
    }

    private void Spark(bool atCommutator) {
        double energy = 0.5 * Inductance * y[2] * y[2];
        SparkEnergy += energy;
        y[2] = 0;
        if (atCommutator) {
            LastSparkTime = Time;
            LastSparkEnergy = energy;
            SparkCount++;
        }
    }

    private void Derivatives(double[] s, int connection, double[] d) {
        MachineParameters p = Parameters;
        double phi = s[0], omega = s[1], i = s[2], lampT = s[3];
        bool outer = Outer(lampT, out double u, out double rOuter);
        bool closed = connection != 0 && outer;
        double k = p.CoilConstant * Shape(phi);
        double rCoil = p.CoilResistance + p.BrushResistance;

        double di = 0, torque = 0, pSource = 0, pCoil = 0, pOuter = 0, pLamp = 0;
        if (closed) {
            di = (connection * u - (rCoil + rOuter) * i - k * omega) / Inductance;
            torque = k * i;
            pSource = u * connection * i;
            pCoil = rCoil * i * i;
            if (Circuit == MotorCircuit.Lamp) {
                pLamp = LampResistance(lampT) * i * i;
                pOuter = p.LampWireResistance * i * i;
            } else {
                pOuter = rOuter * i * i;
            }
        }
        double friction = FrictionTorque(omega), brake = BrakeTorque(omega), drive = DriveTorque(omega);
        d[0] = omega;
        d[1] = (torque + drive - friction - brake) / Inertia;
        d[2] = di;
        d[3] = (pLamp - LampRadiated(lampT)) / p.LampCapacity;
        d[4] = pSource;
        d[5] = pCoil;
        d[6] = pOuter;
        d[7] = pLamp;
        d[8] = torque * omega;
        d[9] = friction * omega;
        d[10] = brake * omega;
        d[11] = drive * omega;
    }

    private static void Add(double[] a, double[] b, double f, double[] result) {
        for (int i = 0; i < N; i++) result[i] = a[i] + f * b[i];
    }


    // ---- means over a turn (or, standing or slow, over half a second): what the HUD shows ----

    public struct Means {
        public double Duration;                                                 // s simulated
        public double Voltage, VoltageRms;                                      // the terminal voltage
        public double Current, CurrentRms;                                      // the terminal current
        public double Emf, EmfRms;                                              // the coil's EMF at the terminals (s e)
        public double ElectricalPower;                                          // U i at the terminals (into the machine > 0)
        public double MechanicalPower;                                          // T_em ω (converted, motor > 0)
        public double LampPower, DrivePower, SourcePower;
        public double Rpm;
    }

    public Means LastMeans { get; private set; }
    public bool HasMeans { get; private set; }
    private Means sum;
    private double windowStartAngle;

    private void ResetMeans() {
        sum = default;
        windowStartAngle = y[0];
        HasMeans = false;
        LastMeans = default;
    }

    private void UpdateMeans(double h) {
        double u = TerminalVoltage, i = TerminalCurrent, e = PresentConnection != 0 ? PresentConnection * CoilEmf
                                                                       : Connection(y[0]) * CoilEmf;
        sum.Duration += h;
        sum.Voltage += u * h;
        sum.VoltageRms += u * u * h;
        sum.Current += i * h;
        sum.CurrentRms += i * i * h;
        sum.Emf += e * h;
        sum.EmfRms += e * e * h;
        sum.ElectricalPower += u * i * h;
        sum.MechanicalPower += ElectromagneticTorque * y[1] * h;
        sum.LampPower += LampPowerNow * h;
        sum.DrivePower += DriveTorque(y[1]) * y[1] * h;
        bool outer = Outer(y[3], out double us, out _);
        sum.SourcePower += Circuit == MotorCircuit.Supply && outer ? us * i * h : 0;
        if (Math.Abs(y[0] - windowStartAngle) >= 2 * Math.PI || sum.Duration >= 0.5) {
            double t = sum.Duration;
            LastMeans = new Means {
                Duration = t,
                Voltage = sum.Voltage / t, VoltageRms = Math.Sqrt(sum.VoltageRms / t),
                Current = sum.Current / t, CurrentRms = Math.Sqrt(sum.CurrentRms / t),
                Emf = sum.Emf / t, EmfRms = Math.Sqrt(sum.EmfRms / t),
                ElectricalPower = sum.ElectricalPower / t, MechanicalPower = sum.MechanicalPower / t,
                LampPower = sum.LampPower / t, DrivePower = sum.DrivePower / t, SourcePower = sum.SourcePower / t,
                Rpm = (y[0] - windowStartAngle) / t * 30 / Math.PI,
            };
            HasMeans = true;
            sum = default;
            windowStartAngle = y[0];
        }
    }
}
