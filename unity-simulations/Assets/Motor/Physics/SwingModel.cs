using System;


// The conductor swing (Leiterschaukel, motor_plan.md §2–3), estimated: a copper rod on two flexible leads, hanging
// between the poles of a large horseshoe magnet lying on its side (the field vertical in the gap), so it swings into
// the magnet and out of it.
public sealed class SwingParameters {
    public double LeadLength = 0.12;                                            // m, pivot to rod
    public double Mass = 0.014;                                                 // kg, the rod (Ø 4 mm, 13 cm of copper)
    public double FieldLength = 0.05;                                           // m, the rod's length between the poles
    public double Field = 0.20;                                                 // T, between the pole plates
    public double PoleDepth = 0.10;                                             // m, the plates along the swing
    public double Fringe = 0.006;                                               // m, the field falls off over this at the edges
    public double AirDamping = 0.10;                                            // 1/s (the velocity's decay rate)
    public double RodResistance = 0.003;                                        // Ω, rod and leads
    public double ShortResistance = 0.017;                                      // Ω, the bridge, the ammeter and its cables
    public double StopDeg = 42;                                                 // the rod would touch the magnet's leg
    public double PushSpeed = 0.15;                                             // m/s, Anstoßen
    public double Gravity = 9.81;
    public double Step = 5e-4;                                                  // s
}


// A pendulum of length l (the leads keep the rod horizontal: it moves as a point), driven by the force on the rod's
// part in the field, F = I L B(x), horizontal, and braked by the air. Moving, the rod induces e = B(x) L v_x: through a
// closed circuit the induced current brakes it (Lenz).
//
// Conventions: α > 0 = into the magnet (+x, towards its yoke); I > 0 = the current along +z through the rod; with the
// north pole above (field downwards) a positive current pushes the rod in. Motor convention at the rod's terminals:
// U = R_rod I + e, with e = σ B L v_x the back EMF (σ = +1 north pole above, −1 turned over), so U I = R I² + F v.
//
// Circuits: the supply as a current source (I = ±I₀, on or off), open (only the voltmeter: I = 0, U = e), or shorted by
// a copper bridge (I = −e / R_loop).
public class SwingModel {
    public SwingParameters Parameters { get; }

    // ---- inputs ----
    public MotorCircuit Circuit = MotorCircuit.Supply;
    public bool SupplyOn = false;
    public double SupplyCurrent = 3;                                            // A, ≥ 0
    public bool Reversed = false;                                               // the supply's polarity turned round
    public bool MagnetFlipped = false;                                          // the south pole above

    // ---- state: α, α̇; energies (J): 0 source (into the rod's terminals), 1 Joule in the loop, 2 air ----
    private double alpha, alphaDot;
    private readonly double[] energy = new double[3];

    public double Time { get; private set; }
    public double Angle => alpha;                                               // rad
    public double AngularVelocity => alphaDot;                                  // rad/s
    public double SourceEnergy => energy[0];
    public double JouleEnergy => energy[1];
    public double AirEnergy => energy[2];
    public bool AtStop { get; private set; }                                    // touched the magnet this step

    public SwingModel(SwingParameters parameters = null) {
        Parameters = parameters ?? new SwingParameters();
    }

    public void Reset(double angle = 0, double rate = 0) {
        alpha = angle;
        alphaDot = rate;
        Array.Clear(energy, 0, energy.Length);
        Time = 0;
    }

    // Anstoßen: a push of PushSpeed out of the magnet (the hand's side), added to the motion
    public void Push() => alphaDot -= Parameters.PushSpeed / Parameters.LeadLength;

    public double Sigma => MagnetFlipped ? -1 : 1;

    // the rod's displacement from the poles' middle (m), its rise (m)
    public double Displacement => Parameters.LeadLength * Math.Sin(alpha);
    public double Rise => Parameters.LeadLength * (1 - Math.Cos(alpha));

    // the field's magnitude at the displacement x, uniform between the plates and falling off at their edges
    public double FieldAt(double x) {
        SwingParameters p = Parameters;
        return p.Field * 0.5 * (Math.Tanh((x + p.PoleDepth / 2) / p.Fringe) - Math.Tanh((x - p.PoleDepth / 2) / p.Fringe));
    }

    // the vertical field component in the gap (T, upwards positive): downwards with the north pole above
    public double FieldVertical => -Sigma * FieldAt(Displacement);

    public double BackEmf(double a, double aDot) {
        SwingParameters p = Parameters;
        double vx = p.LeadLength * aDot * Math.Cos(a);
        return Sigma * FieldAt(p.LeadLength * Math.Sin(a)) * p.FieldLength * vx;
    }

    public double LoopResistance => Parameters.RodResistance + Parameters.ShortResistance;

    public double CurrentAt(double a, double aDot) {
        switch (Circuit) {
            case MotorCircuit.Supply: return SupplyOn ? (Reversed ? -1 : 1) * SupplyCurrent : 0;
            case MotorCircuit.Short: return -BackEmf(a, aDot) / LoopResistance;
            default: return 0;
        }
    }

    public double Current => CurrentAt(alpha, alphaDot);
    public double Emf => BackEmf(alpha, alphaDot);
    public double Voltage => Parameters.RodResistance * Current + Emf;          // the voltmeter at the rod's terminals
    // the horizontal force on the rod (N, +x = into the magnet)
    public double Force => Sigma * Current * Parameters.FieldLength * FieldAt(Displacement);
    // tan α of the equilibrium in a uniform field: I L B / (m g)
    public double EquilibriumTangent(double current) =>
        current * Parameters.FieldLength * Parameters.Field / (Parameters.Mass * Parameters.Gravity);


    // α̈ and the powers (source, Joule, air)
    private double Acceleration(double a, double aDot, out double pSource, out double pJoule, out double pAir) {
        SwingParameters p = Parameters;
        double l = p.LeadLength, m = p.Mass;
        double i = CurrentAt(a, aDot);
        double x = l * Math.Sin(a);
        double force = Sigma * i * p.FieldLength * FieldAt(x);
        double damping = p.AirDamping * m * l * l * aDot;                     // torque
        double e = BackEmf(a, aDot);
        pSource = (p.RodResistance * i + e) * i;
        pJoule = Circuit == MotorCircuit.Short ? LoopResistance * i * i : p.RodResistance * i * i;
        pAir = damping * aDot;
        if (Circuit == MotorCircuit.Short) pSource = 0;                         // no source: the loop is closed in itself
        return (-m * p.Gravity * l * Math.Sin(a) + force * l * Math.Cos(a) - damping) / (m * l * l);
    }

    public void Step(double h) {
        double a0 = alpha, v0 = alphaDot;
        double ka1 = v0, kv1 = Acceleration(a0, v0, out double s1, out double j1, out double r1);
        double ka2 = v0 + h / 2 * kv1, kv2 = Acceleration(a0 + h / 2 * ka1, ka2, out double s2, out double j2, out double r2);
        double ka3 = v0 + h / 2 * kv2, kv3 = Acceleration(a0 + h / 2 * ka2, ka3, out double s3, out double j3, out double r3);
        double ka4 = v0 + h * kv3, kv4 = Acceleration(a0 + h * ka3, ka4, out double s4, out double j4, out double r4);
        alpha += h / 6 * (ka1 + 2 * ka2 + 2 * ka3 + ka4);
        alphaDot += h / 6 * (kv1 + 2 * kv2 + 2 * kv3 + kv4);
        energy[0] += h / 6 * (s1 + 2 * s2 + 2 * s3 + s4);
        energy[1] += h / 6 * (j1 + 2 * j2 + 2 * j3 + j4);
        energy[2] += h / 6 * (r1 + 2 * r2 + 2 * r3 + r4);
        Time += h;

        // the magnet's leg stops the rod (it hardly happens: only a hard push into a strong current)
        double stop = Parameters.StopDeg * Math.PI / 180;
        AtStop = Math.Abs(alpha) > stop;
        if (AtStop) {
            alpha = Math.Sign(alpha) * stop;
            if (alphaDot * alpha > 0) alphaDot = 0;
        }
    }

    // energy of the swing (J): kinetic + potential
    public double MechanicalEnergy {
        get {
            SwingParameters p = Parameters;
            double v = p.LeadLength * alphaDot;
            return 0.5 * p.Mass * v * v + p.Mass * p.Gravity * p.LeadLength * (1 - Math.Cos(alpha));
        }
    }
}
