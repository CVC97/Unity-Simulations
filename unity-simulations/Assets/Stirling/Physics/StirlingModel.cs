using System;


// Everything the model needs besides the mechanism; estimated (no measured lecture engine), tuned so that the engine
// idles at a few hundred rpm on full heat and gives a few watts on the brake (stirling_plan.md §2, §3).
public class StirlingParameters {
    public StirlingGeometry Geometry = new StirlingGeometry();

    // gas: air, charged to ChargePressure at the ambient temperature at the mean volume (the engine at rest, cold)
    public double ChargePressure = 1.0e5;                                       // Pa
    public double BufferPressure = 1.0e5;                                       // Pa, the air under the piston
    public double CvOverR = 2.5;                                                // c_v / R, diatomic

    public double AmbientTemperature = 293.15;                                  // K, the hall
    public double WaterTemperature = 288.15;                                    // K, the cooling water

    // shaft: flywheel and crank; friction τ₀ + c|ω| against the motion (tanh: smooth through ω = 0)
    public double Inertia = 0.012;                                              // kg m²
    public double FrictionTorque = 0.012;                                       // N m
    public double FrictionViscous = 6.0e-3;                                     // N m s
    public double StictionSpeed = 0.3;                                          // rad/s, width of the tanh

    // losses beyond Schmidt's ideal machine (each tested)
    public double RegeneratorEffectiveness = 0.80;                              // ε: (1 − ε) c_v m ΔT lost per turn
    public double HeatLeak = 0.04;                                              // W/K, head → cold end (glass, displacer)

    // the heater head: coil, glass top and cap; the coil a thin wire with a small heat capacity of its own
    public double HeadCapacity = 60;                                            // J/K
    public double HeadToAmbient = 0.45;                                         // W/K: at rest, 200 W, the head ≈ 420 °C
    public double CoilCapacity = 0.4;                                           // J/K
    public double CoilToHead = 0.35;                                            // W/K: coil ≈ 1000 °C at rest, 760 °C running (200 W)
    public double CoilToAmbient = 0.002;                                        // W/K, radiation besides the head, linearised
    // the cold end: piston, lower glass and the water jacket
    public double ColdCapacity = 400;                                           // J/K
    public double ColdToWater = 6.0;                                            // W/K

    // the motor of the driven tabs: a speed controller, first order towards the set speed
    public double MotorResponse = 0.6;                                          // s
}


// Gas spaces, shaft and the two thermal ends of a beta Stirling engine (stirling_plan.md §3).
//
// Gas: Schmidt's isothermal analysis. The expansion space has the head's temperature T_H, the compression space the
// cold end's T_C, the regenerator gap the logarithmic mean T_R = (T_H − T_C) / ln(T_H/T_C). The pressure is uniform:
//     p = mR / (V_e/T_H + V_r/T_R + V_c/T_C)
// The heat into each space per turn is ∮ p dV of that space; W = ∮ p dV = Q_e + Q_c exactly (V_r is constant).
// With a perfect regenerator this machine has Carnot's efficiency, so the real engine's losses are added:
//   regenerator ineffectiveness (1 − ε) c_v m (T_H − T_C) per turn, a heat leak k (T_H − T_C), shaft friction.
// Shaft:  I ω̇ = (p − p_buffer) dV/dθ − friction − brake        (engine)
//         ω̇ = (ω_set − ω) / τ_motor, the motor gives the torque  (driven)
// Heat:   C_coil Ṫ_coil = P_el − G_coil (T_coil − T_H) − G_ca (T_coil − T_amb)
//         C_H Ṫ_H = G_coil (T_coil − T_H) − Q̇_e − Q̇_regen − Q̇_leak − G_H (T_H − T_amb)
//         C_C Ṫ_C = −Q̇_c + Q̇_regen + Q̇_leak − G_w (T_C − T_water)
// The instantaneous heat into a space is taken as p dV/dt of it: right for every whole turn, and the head's heat
// capacity makes the difference within a turn invisible.
// One state vector, RK4 with a fixed step; the energy integrals are part of the state, so they are integrated with the
// same accuracy as the motion. Turns are closed at every 2π of crank angle travelled (interpolated within the step).
public class StirlingModel {
    public enum Mode { Engine, Driven }
    public enum Phase { Compression, Heating, Expansion, Cooling }

    // per-turn energies in J (heats into the gas positive), sampled at the end of each full turn
    public struct Turn {
        public double Duration;                                                 // s
        public double Direction;                                                // +1 engine sense, −1 backwards
        public double Work;                                                     // ∮ p dV, by the gas
        public double HeatExpansion, HeatCompression;                           // ∮ p dV_e, ∮ p dV_c
        public double RegeneratorLoss, Leak;                                    // head → cold end besides the gas
        public double Electric;                                                 // heater
        public double MotorWork, BrakeWork, FrictionWork;
        public double AmbientLoss;                                              // head and coil → hall
        public double WaterHeat;                                                // cold end → cooling water
        public double MeanHot, MeanCold;                                        // K, time averages
        public double StartSpeed, EndSpeed;                                     // rad/s

        // the hot end's heat into the machine, the cold end's (negative: given off); W = Q_H + Q_C
        public double HeatHot => HeatExpansion + RegeneratorLoss + Leak;
        public double HeatCold => HeatCompression - RegeneratorLoss - Leak;
        public double Frequency => Duration > 0 ? 1 / Duration : 0;
    }

    // state vector indices
    private const int Th = 0, W = 1, TH = 2, TC = 3, TCoil = 4;
    private const int AWork = 5, AQe = 6, AQc = 7, ARegen = 8, ALeak = 9, AElectric = 10, AMotor = 11, ABrake = 12,
                      AFriction = 13, AHot = 14, ACold = 15, AAmbient = 16, AWater = 17;
    private const int N = 18;

    private readonly StirlingParameters p;
    private readonly StirlingGeometry g;
    private readonly double mR;                                                 // J/K, gas amount times R
    private double[] y = new double[N];
    private readonly double[] k1 = new double[N], k2 = new double[N], k3 = new double[N], k4 = new double[N], tmp = new double[N];
    private double turnStartAngle, turnStartTime;
    private double[] turnStart = new double[N];

    public StirlingModel(StirlingParameters parameters = null) {
        p = parameters ?? new StirlingParameters();
        g = p.Geometry;
        mR = p.ChargePressure * g.MeanVolume / p.AmbientTemperature;
        SetAmbient();
    }

    public StirlingParameters Parameters => p;
    public StirlingGeometry Geometry => g;
    public double GasConstantTimesMass => mR;

    // ---- inputs ----
    public Mode Operation = Mode.Engine;
    public double HeaterPower;                                                  // W
    public double BrakeTorque;                                                  // N m, against the motion
    public double MotorSpeed;                                                   // rad/s set point, signed (driven)

    // ---- state ----
    public double Time { get; private set; }
    public double Angle => y[Th];                                               // rad, unwrapped
    public double AngularVelocity => y[W];                                      // rad/s, + = engine sense
    public double HotTemperature => y[TH];                                      // K, the head
    public double ColdTemperature => y[TC];                                     // K, the cooled end
    public double CoilTemperature => y[TCoil];                                  // K
    public int TurnCount { get; private set; }
    public bool HasTurn { get; private set; }
    public Turn LastTurn { get; private set; }
    public double LastTurnEnded { get; private set; } = double.NegativeInfinity;   // s, Time at its end

    // ---- derived, at the current state ----
    public double Pressure => PressureAt(y[Th], y[TH], y[TC]);
    public double Volume => g.TotalVolume(y[Th]);
    public double ExpansionVolume => g.ExpansionVolume(y[Th]);
    public double CompressionVolume => g.CompressionVolume(y[Th]);
    public double RegeneratorTemperature => LogMean(y[TH], y[TC]);
    public double GasTorque => (Pressure - p.BufferPressure) * g.TotalVolumeDerivative(y[Th]);
    public double MotorTorque { get; private set; }                             // N m, driven: what the motor gives
    public double Rpm => y[W] * 60 / (2 * Math.PI);

    // mass shares of the three spaces (sum 1): for the gas motes
    public void MassShares(out double expansion, out double regenerator, out double compression) {
        double th = y[Th];
        double e = g.ExpansionVolume(th) / y[TH], r = g.RegeneratorVolume / LogMean(y[TH], y[TC]),
               c = g.CompressionVolume(th) / y[TC], sum = e + r + c;
        expansion = e / sum;
        regenerator = r / sum;
        compression = c / sum;
    }


    // ---- set up ----

    // everything at the hall's temperature, the cold end at the water's, at rest
    public void SetAmbient(double angle = 0) {
        Array.Clear(y, 0, N);
        y[Th] = angle;
        y[TH] = p.AmbientTemperature;
        y[TCoil] = p.AmbientTemperature;
        y[TC] = p.WaterTemperature;
        Restart();
    }

    // the temperatures the heater gives with the engine at rest (heated for a long time before the lecture)
    public void SetWarm(double angle = 0) {
        Array.Clear(y, 0, N);
        y[Th] = angle;
        StillTemperatures(HeaterPower, out double coil, out double hot, out double cold);
        y[TCoil] = coil;
        y[TH] = hot;
        y[TC] = cold;
        Restart();
    }

    // steady state at rest: no gas heat, a linear network coil → head → (ambient, cold end → water)
    public void StillTemperatures(double power, out double coil, out double hot, out double cold) {
        double gc = p.CoilToHead, ga = p.CoilToAmbient, gh = p.HeadToAmbient, k = p.HeatLeak, gw = p.ColdToWater;
        double ta = p.AmbientTemperature, tw = p.WaterTemperature;
        // cold: k (T_H − T_C) = g_w (T_C − T_w)  →  T_C = (k T_H + g_w T_w) / (k + g_w)
        // head: g_c (T_coil − T_H) = g_h (T_H − T_a) + k (T_H − T_C)
        // coil: P = g_c (T_coil − T_H) + g_a (T_coil − T_a)
        // eliminate: head leak to the water through k and g_w in series
        double kEff = k * gw / (k + gw);
        // head balance: g_c (T_coil − T_H) = (g_h + kEff) T_H − g_h T_a − kEff T_w  =: G T_H − B
        double G = gh + kEff, B = gh * ta + kEff * tw;
        // coil: P + g_a T_a = (g_c + g_a) T_coil − g_c T_H  and  g_c T_coil = (g_c + G) T_H − B
        // → T_coil = ((g_c + G) T_H − B) / g_c
        // → P + g_a T_a = (g_c + g_a) ((g_c + G) T_H − B) / g_c − g_c T_H
        double a = (gc + ga) * (gc + G) / gc - gc;
        hot = (power + ga * ta + (gc + ga) * B / gc) / a;
        coil = ((gc + G) * hot - B) / gc;
        cold = (k * hot + gw * tw) / (k + gw);
    }

    public void SetVelocity(double omega) => y[W] = omega;

    // a flick of the flywheel (Anwerfen)
    public void Push(double deltaOmega) => y[W] += deltaOmega;

    // forget the turn in progress and the integrals (keeps the state)
    public void Restart() {
        for (int i = AWork; i < N; i++) y[i] = 0;
        Time = 0;
        TurnCount = 0;
        HasTurn = false;
        LastTurnEnded = double.NegativeInfinity;
        turnStartAngle = y[Th];
        turnStartTime = 0;
        Array.Copy(y, turnStart, N);
    }


    // ---- physics ----

    public static double LogMean(double hot, double cold) {
        double d = hot - cold;
        if (Math.Abs(d) < 1e-6 * cold) return 0.5 * (hot + cold);
        return d / Math.Log(hot / cold);
    }

    public double PressureAt(double theta, double hot, double cold) {
        double s = g.ExpansionVolume(theta) / hot + g.RegeneratorVolume / LogMean(hot, cold) + g.CompressionVolume(theta) / cold;
        return mR / s;
    }

    // the dominant process of the ideal cycle at this crank angle (Vier Takte): the displacer at the top (gas cold) while
    // the piston rises = compression; the displacer moving down = heating; at the bottom = expansion; moving up = cooling.
    // In the real engine they overlap; this names the one that dominates. Engine sense only.
    public Phase PhaseAt(double theta) {
        double half = g.PhaseLead / 2;
        double t = theta + half;
        t -= 2 * Math.PI * Math.Floor(t / (2 * Math.PI));                       // 0 … 2π, 0 = start of compression
        double heat = g.PhaseLead, expand = Math.PI, cool = Math.PI + g.PhaseLead;
        if (t < heat) return Phase.Compression;
        if (t < expand) return Phase.Heating;
        if (t < cool) return Phase.Expansion;
        return Phase.Cooling;
    }

    // shaft friction against the motion, N m
    public double FrictionAt(double w) =>
        (p.FrictionTorque + p.FrictionViscous * Math.Abs(w)) * Math.Tanh(w / p.StictionSpeed);

    private void Derivatives(double[] s, double[] d) {
        double th = s[Th], w = s[W], hot = s[TH], cold = s[TC], coil = s[TCoil];
        double pressure = PressureAt(th, hot, cold);
        double dVe = g.ExpansionVolumeDerivative(th), dVc = g.CompressionVolumeDerivative(th), dV = dVe + dVc;
        double qe = pressure * dVe * w, qc = pressure * dVc * w;                // W, heat into the spaces
        double turns = Math.Abs(w) / (2 * Math.PI);
        double regen = (1 - p.RegeneratorEffectiveness) * p.CvOverR * mR * (hot - cold) * turns;
        double leak = p.HeatLeak * (hot - cold);
        double sign = Math.Tanh(w / p.StictionSpeed);
        double friction = FrictionAt(w);
        double gasTorque = (pressure - p.BufferPressure) * dV;

        double accel, motorTorque = 0, brake = 0;
        if (Operation == Mode.Engine) {
            brake = BrakeTorque * sign;
            accel = (gasTorque - friction - brake) / p.Inertia;
        } else {
            accel = (MotorSpeed - w) / p.MotorResponse;
            motorTorque = p.Inertia * accel - gasTorque + friction;
        }

        double coilToHead = p.CoilToHead * (coil - hot);
        double coilAmbient = p.CoilToAmbient * (coil - p.AmbientTemperature), headAmbient = p.HeadToAmbient * (hot - p.AmbientTemperature);
        double water = p.ColdToWater * (cold - p.WaterTemperature);
        d[Th] = w;
        d[W] = accel;
        d[TCoil] = (HeaterPower - coilToHead - coilAmbient) / p.CoilCapacity;
        d[TH] = (coilToHead - qe - regen - leak - headAmbient) / p.HeadCapacity;
        d[TC] = (-qc + regen + leak - water) / p.ColdCapacity;
        d[AWork] = pressure * dV * w;
        d[AQe] = qe;
        d[AQc] = qc;
        d[ARegen] = regen;
        d[ALeak] = leak;
        d[AElectric] = HeaterPower;
        d[AMotor] = motorTorque * w;
        d[ABrake] = brake * w;
        d[AFriction] = friction * w;
        d[AHot] = hot;
        d[ACold] = cold;
        d[AAmbient] = coilAmbient + headAmbient;
        d[AWater] = water;
    }

    public void Step(double h) {
        Derivatives(y, k1);
        for (int i = 0; i < N; i++) tmp[i] = y[i] + 0.5 * h * k1[i];
        Derivatives(tmp, k2);
        for (int i = 0; i < N; i++) tmp[i] = y[i] + 0.5 * h * k2[i];
        Derivatives(tmp, k3);
        for (int i = 0; i < N; i++) tmp[i] = y[i] + h * k3[i];
        Derivatives(tmp, k4);
        double[] before = tmp;                                                  // reuse: the state before the step
        Array.Copy(y, before, N);
        for (int i = 0; i < N; i++) y[i] += h / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]);
        Time += h;

        MotorTorque = Operation == Mode.Driven
            ? p.Inertia * (MotorSpeed - y[W]) / p.MotorResponse - GasTorque + FrictionAt(y[W])
            : 0;

        // a full turn travelled since the turn began, either way: close it at the exact angle (linear in the step)
        double travelled = y[Th] - turnStartAngle;
        if (Math.Abs(travelled) >= 2 * Math.PI) {
            double dir = Math.Sign(travelled);
            double target = turnStartAngle + dir * 2 * Math.PI;
            double f = (target - before[Th]) / (y[Th] - before[Th]);
            var end = new double[N];
            for (int i = 0; i < N; i++) end[i] = before[i] + f * (y[i] - before[i]);
            double endTime = Time - h + f * h;
            CloseTurn(end, endTime, dir);
            turnStartAngle = target;
            turnStartTime = endTime;
            Array.Copy(end, turnStart, N);
        }
    }

    private void CloseTurn(double[] end, double endTime, double dir) {
        double duration = endTime - turnStartTime;
        double D(int i) => end[i] - turnStart[i];
        LastTurn = new Turn {
            Duration = duration,
            Direction = dir,
            Work = D(AWork),
            HeatExpansion = D(AQe),
            HeatCompression = D(AQc),
            RegeneratorLoss = D(ARegen),
            Leak = D(ALeak),
            Electric = D(AElectric),
            MotorWork = D(AMotor),
            BrakeWork = D(ABrake),
            FrictionWork = D(AFriction),
            AmbientLoss = D(AAmbient),
            WaterHeat = D(AWater),
            StartSpeed = turnStart[W],
            EndSpeed = end[W],
            MeanHot = D(AHot) / duration,
            MeanCold = D(ACold) / duration,
        };
        HasTurn = true;
        TurnCount++;
        LastTurnEnded = endTime;
    }


    // ---- analysis at fixed temperatures (no dynamics): one turn in the engine sense, Simpson's rule ----

    public void CycleIntegrals(double hot, double cold, int n, out double work, out double heatExpansion, out double heatCompression) {
        if (n % 2 == 1) n++;
        double h = 2 * Math.PI / n;
        work = heatExpansion = heatCompression = 0;
        for (int i = 0; i <= n; i++) {
            double th = i * h;
            double weight = i == 0 || i == n ? 1 : i % 2 == 1 ? 4 : 2;
            double pr = PressureAt(th, hot, cold);
            work += weight * pr * g.TotalVolumeDerivative(th);
            heatExpansion += weight * pr * g.ExpansionVolumeDerivative(th);
            heatCompression += weight * pr * g.CompressionVolumeDerivative(th);
        }
        work *= h / 3;
        heatExpansion *= h / 3;
        heatCompression *= h / 3;
    }


    // ---- the ideal Stirling cycle for comparison: the same gas between the same smallest and largest volume, two
    // isotherms at T_H and T_C joined by two isochores ----

    public double IdealPressure(double volume, double temperature) => mR * temperature / volume;
    public double IdealWork(double hot, double cold) => mR * (hot - cold) * Math.Log(g.MaxVolume / g.MinVolume);
    public static double CarnotEfficiency(double hot, double cold) => 1 - Math.Min(hot, cold) / Math.Max(hot, cold);
}
