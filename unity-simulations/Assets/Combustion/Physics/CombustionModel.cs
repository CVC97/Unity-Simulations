using System;


public enum CombustionFuel { Petrol, Diesel }


// Everything the model needs besides the mechanism; estimated (no measured engine), chosen so that the loops, the
// efficiencies and the limits come out as in the textbooks (combustion_plan.md §3). Each value is checked by a test.
public class CombustionParameters {
    public CombustionGeometry Geometry = new CombustionGeometry();

    // surroundings: the hall; the intake air a little warmer; the crankcase open
    public double AmbientPressure = 1.0e5;                                      // Pa
    public double AmbientTemperature = 293.15;                                  // K
    public double IntakeTemperature = 300;                                      // K, in the intake plenum
    public double ExhaustBackPressure = 1.02e5;                                 // Pa, the exhaust pipe

    // fuels: lower heating values, stoichiometric air/fuel ratios
    public double PetrolHeatingValue = 43.0e6, DieselHeatingValue = 42.8e6;     // J/kg
    public double PetrolAirFuel = 14.7, DieselAirFuel = 14.5;
    public double DieselLatentHeat = 0.25e6;                                    // J/kg, the spray evaporating

    // gas exchange
    public double DischargeCoefficient = 0.65;                                  // valves
    public double PlenumVolume = 0.6e-3;                                        // m³, after the throttle
    public double ThrottleDiameter = 0.032;
    public double ThrottleCoefficient = 0.8;
    // the throttle's characteristic (an electronic throttle: load → open area share), so that the indicated mean
    // pressure grows about linearly with the load at 2000 rpm; the flow saturates from ≈ 20° flap angle on
    public double[] ThrottleLoads = { 0, 0.1, 0.25, 0.5, 0.75, 0.9, 1 };
    public double[] ThrottleShares = { 0.0004, 0.0087, 0.016, 0.031, 0.061, 0.2, 1 };
    public double PortBufferScale = 2e-7;                                       // kg: below this a port's own gas is used up
    public double ExhaustBufferTime = 4e-3;                                     // s: gas in the exhaust port moves on

    // heat: Hohenberg's correlation against one wall temperature (head, piston, liner); the head cooled by its fins
    public double HohenbergConstant = 130;
    public double WallCapacity = 2250;                                          // J/K
    public double WallToAmbient = 25;                                           // W/K: ≈ 180 °C at full load
    public double CoolingTemperature = 293.15;

    // petrol: spark ignition, a Wiebe burn, knock by the Livengood–Wu integral of Douaud–Eyzat's ignition delay
    public double SparkAdvanceDeg = 25;                                         // before the firing TDC
    public double OttoWiebeA = 5, OttoWiebeM = 2;
    public double OttoBurnDeg = 60;                                             // 0 … 99.3 % burnt, undiluted (MBT ≈ 25° BTDC)
    public double ResidualSlowing = 2;                                          // the burn lengthens with the residual gas
    public double OctaneNumber = 95;
    public double KnockCalibration = 4;                                         // × the delay: the knock limit at ε ≈ 10 … 10.5
    public double KnockBurnDeg = 4;                                             // the end gas, once it autoignites

    // diesel: injection, ignition delay (Wolfer, integrated), premixed + diffusion Wiebe burn
    public double InjectionAdvanceDeg = 8;                                      // start of injection before TDC
    public double InjectionRate = 0.012;                                        // kg/s, while the needle is open
    public double MaxFuelPerCycle = 24e-6;                                      // kg (λ ≈ 1.35 at full load)
    public double IgnitionDelayConstant = 0.44e-3;                              // s:  τ = C p^−1.19 exp(4650 K / T)
    public double IgnitionPressureExponent = 1.19;
    public double IgnitionActivation = 4650;                                    // K
    public double PremixedShare = 0.6;                                          // of the fuel injected before ignition
    public double PremixedTime = 0.4e-3;                                        // s: the premixed spike
    public double PremixedMinDeg = 3;
    public double DiffusionExtraDeg = 40;                                       // after the end of injection
    public double DiffusionWiebeM = 0.8;
    public double MisfireAfterTdcDeg = 90;                                      // no ignition by then: misfire

    // shaft: flywheel; friction mean effective pressure (Chen–Flynn-like), against the motion
    public double Inertia = 0.3;                                                // kg m²
    public double FrictionBase = 0.25e5;                                        // Pa
    public double FrictionPeakPressure = 0.005;                                 // × the cycle's peak pressure
    public double FrictionSpeed = 0.08e5;                                       // Pa per m/s of mean piston speed
    public double FrictionSpeedSquared = 0.006e5;                               // Pa per (m/s)²
    public double StictionSpeed = 1.0;                                          // rad/s, width of the tanh

    // the electric dynamometer (Pendelmaschine): holds the bench speed (first order), or cranks as the starter
    public double BenchResponse = 0.3;                                          // s
    public double StarterTorque = 120;                                          // N m at standstill, at the crank
    public double StarterRpm = 350;                                             // its no-load speed (overrunning clutch)

    // idle governor of the free-running engine (throttle or fuel quantity)
    public double IdleRpm = 850;
    public double IdleLoadPetrol = 0.08, IdleLoadDiesel = 0.12;
    public double GovernorGain = 2, GovernorIntegral = 1;                       // per (relative speed error), per s
    public double GovernorFilter = 0.15;                                        // s, twice: it sees the mean speed, not the ripple
    public double GovernorDamping = 0.3;                                        // s: derivative action (the plenum lags)

    // numerics: RK4, the step limited in time and in crank angle
    public double MaxStep = 1e-4;                                               // s
    public double MaxStepDeg = 0.25;
}


// One cylinder, one zone (combustion_plan.md §3, the standard "0D" engine model): the gas in the cylinder is one ideal
// gas mixture with mass m, internal energy E and the masses of unburnt fuel and of combustion products in it; the
// pressure is uniform. The first law with the mass flows through the valves and the injector:
//     dE/dt = −p dV/dt + Q̇_comb − Q̇_wall + Σ ṁ h,      p = m R T / V,   T from E/m and the products' share
// Gas exchange through the valves by the compressible orifice equation, from the intake plenum (after the throttle:
// its pressure from the throttle and the valve flow) and into the exhaust pipe. Gas pushed back into a port returns
// first when the flow turns (port buffers): so the throttled engine draws its own exhaust back, the residual gas.
// Combustion as heat release by Wiebe functions: petrol from the spark, knock when the Livengood–Wu integral over the
// unburnt end gas (Douaud–Eyzat's delay) reaches 1 before the flame has burnt it (then the rest burns at once); diesel
// from the start of injection after an ignition delay (Wolfer's correlation, integrated, so a cold or low-ε engine
// does not ignite), a premixed spike and a long diffusion burn. Wall heat by Hohenberg.
// Shaft: flywheel against friction; the dynamometer either holds the bench speed or cranks as a starter.
// One state vector with the energy integrals inside, RK4, a step of at most 0.25° crank angle; events (spark, start of
// injection, ignition, knock, valve closing) are checked between steps. Cycles are closed at every 720°.
public class CombustionModel {
    public enum Shaft { Free, Bench }
    public enum Stroke { Intake, Compression, Power, Exhaust }

    // per-cycle values, sampled at the end of each full cycle (gas-exchange TDC to gas-exchange TDC)
    public struct Cycle {
        public double Duration;                                                 // s
        public CombustionFuel Fuel;
        public double CompressionRatio;
        public double Work;                                                     // ∮ p dV (net indicated), J
        public double PumpingWork;                                              // ∫ p dV over exhaust and intake strokes (< 0)
        public double FuelSupplied;                                             // kg (petrol: in the fresh charge; diesel: injected)
        public double FuelBurnt;                                                // kg
        public double HeatReleased;                                             // J, burnt × heating value
        public double WallHeat;                                                 // J, out of the gas
        public double IntakeEnthalpy, ExhaustEnthalpy;                          // J, net through each valve, into the cylinder positive
        public double InjectedEnthalpy;                                         // J
        public double EnergyChange;                                             // J, the gas's E at the end minus at the start
        public double FrictionWork, MachineWork;                                // J; machine: into the shaft positive (brake < 0)
        public double PeakPressure;                                             // Pa
        public double PeakAngleDeg;                                             // after the firing TDC
        public double MeanExhaustTemperature;                                   // K, mass-averaged out of the exhaust valve
        public double TrappedMass;                                              // kg, at intake closing
        public double ResidualShare;                                            // products' share at intake closing
        public double Lambda;                                                   // air / (stoichiometric air for the fuel)
        public double BdcPressure, BdcTemperature, BdcMass;                     // at the start of compression (ideal cycle)
        public double HeatingValue;
        public bool Fired, Knock, Misfire;
        public double StartSpeed, EndSpeed;                                     // rad/s

        public double Frequency => Duration > 0 ? 1 / Duration : 0;
        public double FuelEnergy => FuelSupplied * HeatingValue;
        public double Efficiency => FuelEnergy > 0 ? Work / FuelEnergy : 0;
        public double IndicatedPower => Work * Frequency;
        public double BrakePower => -MachineWork * Frequency;                   // > 0: the dynamometer takes power
        public double BrakeEfficiency => FuelEnergy > 0 ? -MachineWork / FuelEnergy : 0;
        // the exhaust's share of the energy balance: net enthalpy out plus the unburnt fuel's heating value
        public double ExhaustLoss => -(IntakeEnthalpy + ExhaustEnthalpy + InjectedEnthalpy) + (FuelSupplied - FuelBurnt) * HeatingValue;
    }

    // state vector
    private const int TH = 0, W = 1, M = 2, E = 3, MF = 4, MP = 5, PPL = 6, TW = 7, KN = 8, IGN = 9, MINJ = 10, GOV = 11,
                      BIM = 12, BIH = 13, BIP = 14, BIF = 15, BEM = 16, BEH = 17, BEP = 18, BEF = 19, WF = 20, WF2 = 21;
    // accumulators (per cycle as differences)
    private const int AW = 22, AWP = 23, AQW = 24, AHI = 25, AHE = 26, AHJ = 27, AQC = 28, AFS = 29, AFB = 30,
                      AFR = 31, AMW = 32, AMX = 33, AMO = 34;
    private const int N = 35;

    private readonly CombustionParameters p;
    private readonly CombustionGeometry g;
    private readonly double[] y = new double[N];
    private readonly double[] k1 = new double[N], k2 = new double[N], k3 = new double[N], k4 = new double[N],
                              tmp = new double[N], before = new double[N], cycleStart = new double[N], end = new double[N];

    public CombustionModel(CombustionParameters parameters = null) {
        p = parameters ?? new CombustionParameters();
        g = p.Geometry;
        SetUp(0, 0, 400);
    }

    public CombustionParameters Parameters => p;
    public CombustionGeometry Geometry => g;


    // ---- inputs ----
    public CombustionFuel Fuel = CombustionFuel.Petrol;
    public double Load = 1;                                                     // 0 … 1: petrol throttle, diesel fuel quantity
    public bool Firing = true;                                                  // fuel and ignition on
    public Shaft Operation = Shaft.Bench;
    public double BenchSpeed = 2000 * 2 * Math.PI / 60;                         // rad/s
    public bool StarterEngaged;                                                 // free shaft: the machine cranks
    public bool Governor;                                                       // free shaft: the idle governor sets the load
    public double WallTimeScale = 1;                                            // > 1 while settling out of sight
    public double SparkAdvanceDeg { get => p.SparkAdvanceDeg; set => p.SparkAdvanceDeg = value; }

    // the compression ratio changes at the next gas-exchange TDC (the head moves; there the cylinder is open)
    public double CompressionRatio => g.CompressionRatio;
    public double PendingCompressionRatio { get; private set; } = double.NaN;
    public void SetCompressionRatio(double value) {
        value = Math.Max(4, Math.Min(25, value));
        if (Math.Abs(value - g.CompressionRatio) < 1e-9) { PendingCompressionRatio = double.NaN; return; }
        PendingCompressionRatio = value;
    }
    public void SetCompressionRatioNow(double value) {
        g.CompressionRatio = Math.Max(4, Math.Min(25, value));
        PendingCompressionRatio = double.NaN;
    }


    // ---- state ----
    public double Time { get; private set; }
    public double Angle => y[TH];
    public double CycleAngle => CombustionGeometry.CycleAngle(y[TH]);
    public double AngularVelocity => y[W];
    public double Rpm => y[W] * 60 / (2 * Math.PI);
    public double Mass => y[M];
    public double Volume => g.Volume(y[TH]);
    public double ProductShare => y[MP] / y[M];
    public double FuelInCylinder => y[MF];
    public double Temperature => CombustionGas.Temperature(y[E] / y[M], ProductShare);
    public double Pressure => y[M] * CombustionGas.GasConstant(ProductShare) * Temperature / Volume;
    public double PlenumPressure => y[PPL];
    public double WallTemperature => y[TW];
    public double EffectiveLoad => CurrentLoad(y);
    public double ThrottleShare => Fuel == CombustionFuel.Diesel ? 1 : ThrottleShareFor(CurrentLoad(y));
    public double MachineTorque { get; private set; }                           // N m into the shaft (brake < 0)
    public double GasTorque { get; private set; }
    public double HeatReleaseRate { get; private set; }                         // W
    public double IntakeFlow { get; private set; }                              // kg/s into the cylinder (back < 0)
    public double ExhaustFlow { get; private set; }                             // kg/s out of the cylinder (back < 0)
    public double WallHeatFlow { get; private set; }                            // W out of the gas
    public double HeatingValue => Fuel == CombustionFuel.Diesel ? p.DieselHeatingValue : p.PetrolHeatingValue;
    public double AirFuel => Fuel == CombustionFuel.Diesel ? p.DieselAirFuel : p.PetrolAirFuel;
    public Stroke CurrentStroke => StrokeAt(y[TH]);

    public int CycleCount { get; private set; }
    public bool HasCycle { get; private set; }
    public Cycle LastCycle { get; private set; }
    public double LastCycleEnded { get; private set; } = double.NegativeInfinity;

    // ---- this cycle's combustion, for the pictures (two-zone rendering of the one-zone model) ----
    public bool SparkFired { get; private set; }
    public double SparkAngle { get; private set; }                              // unwrapped θ
    public bool Burning => ottoBurning || dieselIgnited;
    public bool Knocked { get; private set; }
    public double KnockAngle { get; private set; }
    public bool Injecting { get; private set; }                                 // the injection of this cycle has started
    public double InjectionStart { get; private set; }                          // θ
    public double InjectionLength { get; private set; }                         // rad
    public double FuelThisCycle { get; private set; }                           // kg to inject (diesel)
    public bool Ignited => dieselIgnited;
    public double IgnitionAngle { get; private set; }                           // θ
    public bool MisfireThisCycle { get; private set; }
    public double KnockIntegral => y[KN];
    public double IgnitionIntegral => y[IGN];
    public double InjectedThisCycle => y[MINJ];


    // ---- per-cycle combustion state (set by events) ----
    private double cycleStartAngle;
    private bool trackKnock;
    private bool ottoBurning;
    private double burnStart, burnLength, burnFuel;                            // θ0, Δθ (rad), fuel at the spark
    private double knockX;                                                      // burnt share when the end gas ignited
    private double sparkPressure, sparkTemperature, sparkKappa;
    private bool dieselWaiting, dieselIgnited;
    private double premixedFuel, diffusionFuel, premixedLength, diffusionLength;
    private double peakPressure, peakAngle;
    private double trappedMass, residualShare, lambda;
    private double bdcPressure, bdcTemperature, bdcMass;
    private bool firedThisCycle;
    private double lastPeakPressure = 30e5;                                     // for the friction model


    // ---- set up ----

    // at rest or turning, the cylinder full of air at ambient pressure, the plenum likewise, the ports empty
    public void SetUp(double angle, double omega, double wallTemperature) {
        if (!double.IsNaN(PendingCompressionRatio)) SetCompressionRatioNow(PendingCompressionRatio);
        Array.Clear(y, 0, N);
        y[TH] = angle;
        y[W] = omega;
        y[WF] = y[WF2] = omega;
        double v = g.Volume(angle);
        y[M] = p.AmbientPressure * v / (CombustionGas.AirR * p.IntakeTemperature);
        y[E] = y[M] * CombustionGas.InternalEnergy(p.IntakeTemperature, 0);
        y[PPL] = p.AmbientPressure;
        y[TW] = wallTemperature;
        cycleStartAngle = 4 * Math.PI * Math.Floor(angle / (4 * Math.PI));
        ResetCombustion();
        Restart();
    }

    public void SetVelocity(double omega) { y[W] = omega; y[WF] = y[WF2] = omega; }

    // the cylinder's charge set directly (tests): mass, temperature, unburnt fuel and products in it
    public void SetCharge(double mass, double temperature, double fuel, double products) {
        y[M] = mass;
        y[MF] = fuel;
        y[MP] = products;
        y[E] = mass * CombustionGas.InternalEnergy(temperature, products / mass);
        Array.Copy(y, cycleStart, N);
    }

    // the cycle in progress so far
    public double WorkThisCycle => y[AW] - cycleStart[AW];
    public double HeatReleasedThisCycle => y[AQC] - cycleStart[AQC];
    public double InternalEnergyNow => y[E];
    public void SetWallTemperature(double kelvin) => y[TW] = kelvin;

    // forget the cycle in progress and the integrals (keeps the state)
    public void Restart() {
        for (int i = AW; i < N; i++) y[i] = 0;
        Time = 0;
        CycleCount = 0;
        HasCycle = false;
        LastCycleEnded = double.NegativeInfinity;
        Array.Copy(y, cycleStart, N);
        cycleValid = false;                                                     // the first (partial) cycle is not reported
        peakPressure = 0;
    }

    private bool cycleValid;

    private void ResetCombustion() {
        trackKnock = false;
        ottoBurning = false;
        Knocked = false;
        SparkFired = false;
        dieselWaiting = false;
        dieselIgnited = false;
        Injecting = false;
        MisfireThisCycle = false;
        firedThisCycle = false;
        FuelThisCycle = 0;
        y[KN] = 0;
        y[IGN] = 0;
        y[MINJ] = 0;
    }


    // ---- helpers ----

    public static Stroke StrokeAt(double theta) {
        double c = CombustionGeometry.CycleAngle(theta);
        if (c < Math.PI) return Stroke.Intake;
        if (c < 2 * Math.PI) return Stroke.Compression;
        if (c < 3 * Math.PI) return Stroke.Power;
        return Stroke.Exhaust;
    }

    // Wiebe: x = 1 − exp(−a z^(m+1)), z = (θ − θ₀)/Δθ; its derivative per rad
    public static double Wiebe(double z, double a, double m) => z <= 0 ? 0 : 1 - Math.Exp(-a * Math.Pow(z, m + 1));
    public static double WiebeRate(double z, double length, double a, double m) {
        if (z <= 0) return 0;
        double zm = Math.Pow(z, m);
        return a * (m + 1) / length * zm * Math.Exp(-a * zm * z);
    }

    // the throttle's open area share for a load (petrol); the visible flap angle is acos(1 − share)
    public double ThrottleShareFor(double load) {
        double[] x = p.ThrottleLoads, a = p.ThrottleShares;
        load = Math.Max(0, Math.Min(1, load));
        int i = 1;
        while (i < x.Length - 1 && load > x[i]) i++;
        double t = (load - x[i - 1]) / (x[i] - x[i - 1]);
        return Math.Exp(Math.Log(a[i - 1]) + t * (Math.Log(a[i]) - Math.Log(a[i - 1])));     // log-linear between the knots
    }

    // the butterfly's angle for an open area share (1 − cos α), deg
    public static double ThrottleAngleDeg(double share) => Math.Acos(Math.Max(0, Math.Min(1, 1 - share))) * 180 / Math.PI;

    private double CurrentLoad(double[] s) {
        if (Operation == Shaft.Free && Governor) {
            double idle = p.IdleRpm * 2 * Math.PI / 60;
            double error = (idle - s[WF]) / idle;
            double rising = (s[WF] - s[WF2]) / p.GovernorFilter / idle;           // d(mean speed)/dt, relative
            double baseLoad = Fuel == CombustionFuel.Diesel ? p.IdleLoadDiesel : p.IdleLoadPetrol;
            return Math.Max(0, Math.Min(1, baseLoad + p.GovernorGain * (error - p.GovernorDamping * rising) + s[GOV]));
        }
        return Math.Max(0, Math.Min(1, Load));
    }

    public double MeanPistonSpeed(double omega) => g.Stroke * Math.Abs(omega) / Math.PI;

    public double FrictionTorque(double omega) {
        double sp = MeanPistonSpeed(omega);
        double fmep = p.FrictionBase + p.FrictionPeakPressure * lastPeakPressure + p.FrictionSpeed * sp + p.FrictionSpeedSquared * sp * sp;
        return fmep * g.Displacement / (4 * Math.PI) * Math.Tanh(omega / p.StictionSpeed);
    }

    // Douaud–Eyzat: the end gas's ignition delay, s
    public double KnockDelay(double pressure, double unburntT) =>
        p.KnockCalibration * 17.68e-3 * Math.Pow(p.OctaneNumber / 100, 3.402) * Math.Pow(pressure / 101325, -1.7) * Math.Exp(3800 / unburntT);

    // Wolfer: the diesel spray's ignition delay, s (p in bar)
    public double IgnitionDelay(double pressure, double t) =>
        p.IgnitionDelayConstant * Math.Pow(pressure / 1e5, -p.IgnitionPressureExponent) * Math.Exp(p.IgnitionActivation / t);

    // the unburnt gas ahead of the flame, compressed isentropically from its state at the spark
    public double UnburntTemperatureAt(double pressure, double meanT) {
        if (!SparkFired && !ottoBurning) return meanT;
        return sparkTemperature * Math.Pow(pressure / sparkPressure, (sparkKappa - 1) / sparkKappa);
    }
    public double UnburntTemperature => UnburntTemperatureAt(Pressure, Temperature);

    // share of the fuel burnt in this cycle at crank angle θ (petrol: of the fuel at the spark; diesel: of the fuel
    // to inject), from the burn laws
    public double BurnFractionAt(double theta) {
        if (ottoBurning) {
            double x = Wiebe((theta - burnStart) / burnLength, p.OttoWiebeA, p.OttoWiebeM);
            if (Knocked && theta >= KnockAngle) {
                double k = knockX + (1 - knockX) * Wiebe((theta - KnockAngle) / Rad(p.KnockBurnDeg), 5, 2);
                return Math.Max(k, x);
            }
            return x;
        }
        if (dieselIgnited && FuelThisCycle > 0) {
            double z = theta - IgnitionAngle;
            return (premixedFuel * Wiebe(z / premixedLength, 5, 2) + diffusionFuel * Wiebe(z / diffusionLength, 5, p.DiffusionWiebeM)) / FuelThisCycle;
        }
        return 0;
    }

    // the burnt share of the charge's mass (for the flame's size): the burnt fuel with its air
    public double BurntChargeShare {
        get {
            return Math.Min(1, FuelBurntThisCycle * (1 + AirFuel) / y[M]);
        }
    }

    // the fuel burnt in this cycle so far (from the burn laws), kg; the share burnt when the end gas autoignited
    public double FuelBurntThisCycle =>
        ottoBurning ? burnFuel * BurnFractionAt(y[TH]) : dieselIgnited ? FuelThisCycle * BurnFractionAt(y[TH]) : 0;
    public double KnockShare => knockX;

    private static double Rad(double deg) => deg * Math.PI / 180;

    // fuel burnt per rad at θ (before the soft cap by the fuel and air present)
    private double BurnPerRad(double theta) {
        if (ottoBurning) {
            if (Knocked && theta >= KnockAngle) return burnFuel * (1 - knockX) * WiebeRate((theta - KnockAngle) / Rad(p.KnockBurnDeg), Rad(p.KnockBurnDeg), 5, 2);
            return burnFuel * WiebeRate((theta - burnStart) / burnLength, burnLength, p.OttoWiebeA, p.OttoWiebeM);
        }
        if (dieselIgnited) {
            double z = theta - IgnitionAngle;
            return premixedFuel * WiebeRate(z / premixedLength, premixedLength, 5, 2)
                 + diffusionFuel * WiebeRate(z / diffusionLength, diffusionLength, 5, p.DiffusionWiebeM);
        }
        return 0;
    }

    // injected fuel per rad at θ: a sin² window over the injection, so the cycle's amount comes in exactly
    private double InjectionPerRad(double theta) {
        if (!Injecting || InjectionLength <= 0) return 0;
        double x = theta - InjectionStart;
        if (x <= 0 || x >= InjectionLength) return 0;
        double s = Math.Sin(Math.PI * x / InjectionLength);
        return FuelThisCycle * 2 / InjectionLength * s * s;
    }


    // ---- physics ----

    // a port's own gas (pushed back from the cylinder) mixed with the gas behind it, as it flows into the cylinder
    private struct Inflow { public double H, F, Fuel, T, R, Kappa, BufferShare; }

    private Inflow PortGas(double bm, double bh, double bp, double bf, double hBehind, double fuelBehind) {
        var g0 = new Inflow();
        double w = bm > 1e-12 ? bm / (bm + p.PortBufferScale) : 0;
        double hb = w > 0 ? bh / bm : 0, fb = w > 0 ? bp / bm : 0, ffb = w > 0 ? bf / bm : 0;
        g0.BufferShare = w;
        g0.H = w * hb + (1 - w) * hBehind;
        g0.F = w * fb;
        g0.Fuel = w * ffb + (1 - w) * fuelBehind;
        g0.T = CombustionGas.TemperatureFromEnthalpy(g0.H, g0.F);
        g0.R = CombustionGas.GasConstant(g0.F);
        g0.Kappa = CombustionGas.Kappa(g0.T, g0.F);
        return g0;
    }

    private void Derivatives(double[] s, double[] d, bool record) {
        double th = s[TH], w = s[W], m = s[M], pl = s[PPL], tw = s[TW];
        double phi = CombustionGeometry.CycleAngle(th);
        double v = g.Volume(th), dVdTh = g.VolumeDerivative(th);
        double f = s[MP] / m, ff = s[MF] / m;
        double t = CombustionGas.Temperature(s[E] / m, f);
        double r = CombustionGas.GasConstant(f);
        double pressure = m * r * t / v;
        double kappa = CombustionGas.Kappa(t, f);
        double hCyl = CombustionGas.Enthalpy(t, f);
        bool petrol = Fuel == CombustionFuel.Petrol;
        double load = CurrentLoad(s);

        // ---- intake valve (into the cylinder positive), the plenum behind it, the throttle before that
        double freshFuel = petrol && Firing ? 1 / (1 + p.PetrolAirFuel) : 0;
        double hFresh = CombustionGas.Enthalpy(p.IntakeTemperature, 0);
        double aIn = p.DischargeCoefficient * g.IntakeArea(phi);
        double mIn = 0, hIn = 0, fIn = 0, fuelIn = 0, bufferInShare = 0;
        if (aIn > 0) {
            if (pl > pressure) {
                Inflow gas = PortGas(s[BIM], s[BIH], s[BIP], s[BIF], hFresh, freshFuel);
                mIn = CombustionGas.Orifice(aIn, pl, gas.T, gas.R, gas.Kappa, pressure);
                hIn = gas.H; fIn = gas.F; fuelIn = gas.Fuel; bufferInShare = gas.BufferShare;
            } else {
                mIn = -CombustionGas.Orifice(aIn, pressure, t, r, kappa, pl);
                hIn = hCyl; fIn = f; fuelIn = ff;
            }
        }
        double throttleArea = p.ThrottleCoefficient * Math.PI / 4 * p.ThrottleDiameter * p.ThrottleDiameter
                              * (petrol ? ThrottleShareFor(load) : 1);
        double kAir = CombustionGas.Kappa(p.AmbientTemperature, 0);
        double mThrottle = pl < p.AmbientPressure
            ? CombustionGas.Orifice(throttleArea, p.AmbientPressure, p.AmbientTemperature, CombustionGas.AirR, kAir, pl)
            : -CombustionGas.Orifice(throttleArea, pl, p.IntakeTemperature, CombustionGas.AirR, kAir, p.AmbientPressure);

        // ---- exhaust valve (into the cylinder positive: backflow), the exhaust port behind it
        double aEx = p.DischargeCoefficient * g.ExhaustArea(phi);
        double mEx = 0, hEx = 0, fEx = 0, fuelEx = 0, bufferExShare = 0;
        if (aEx > 0) {
            if (p.ExhaustBackPressure > pressure) {
                Inflow gas = PortGas(s[BEM], s[BEH], s[BEP], s[BEF], CombustionGas.Enthalpy(p.AmbientTemperature, 0), 0);
                mEx = CombustionGas.Orifice(aEx, p.ExhaustBackPressure, gas.T, gas.R, gas.Kappa, pressure);
                hEx = gas.H; fEx = gas.F; fuelEx = gas.Fuel; bufferExShare = gas.BufferShare;
            } else {
                mEx = -CombustionGas.Orifice(aEx, pressure, t, r, kappa, p.ExhaustBackPressure);
                hEx = hCyl; fEx = f; fuelEx = ff;
            }
        }

        // ---- injection and combustion
        double injection = InjectionPerRad(th) * w;                             // kg/s
        double hInjected = CombustionGas.Enthalpy(p.AmbientTemperature, 0) - p.DieselLatentHeat;
        double air = Math.Max(0, m - s[MF] - s[MP]);
        double available = Math.Max(0, Math.Min(s[MF], air / AirFuel));
        double burn = BurnPerRad(th) * w * (available / (available + 2e-8));   // kg fuel/s
        if (burn < 0) burn = 0;
        double heat = HeatingValue * burn;

        // ---- wall heat (Hohenberg; p in bar, V in m³)
        double sp = MeanPistonSpeed(w);
        double hWall = p.HohenbergConstant * Math.Exp(-0.06 * Math.Log(v) + 0.8 * Math.Log(pressure / 1e5) - 0.4 * Math.Log(t)
                                                      + 0.8 * Math.Log(sp + 1.4));
        double wallArea = 2 * g.Area + Math.PI * g.Bore * (v / g.Area);
        double qWall = hWall * wallArea * (t - tw);

        // ---- shaft
        double gasTorque = (pressure - p.AmbientPressure) * dVdTh;
        double friction = FrictionTorque(w);
        double accel, machine;
        if (Operation == Shaft.Bench) {
            accel = (BenchSpeed - w) / p.BenchResponse;
            machine = p.Inertia * accel - gasTorque + friction;
        } else {
            double starterSpeed = p.StarterRpm * 2 * Math.PI / 60;
            machine = StarterEngaged && w < starterSpeed ? p.StarterTorque * Math.Min(1, 1 - w / starterSpeed) : 0;
            accel = (gasTorque - friction + machine) / p.Inertia;
        }

        // ---- the derivatives
        d[TH] = w;
        d[W] = accel;
        d[M] = mIn + mEx + injection;
        d[E] = -pressure * dVdTh * w + heat - qWall + mIn * hIn + mEx * hEx + injection * hInjected;
        d[MF] = mIn * fuelIn + mEx * fuelEx + injection - burn;
        d[MP] = mIn * fIn + mEx * fEx + (1 + AirFuel) * burn;
        d[PPL] = CombustionGas.AirR * p.IntakeTemperature / p.PlenumVolume * (mThrottle - mIn);
        d[TW] = WallTimeScale * (qWall - p.WallToAmbient * (tw - p.CoolingTemperature)) / p.WallCapacity;
        d[KN] = trackKnock ? 1 / KnockDelay(pressure, Math.Min(UnburntTemperatureAt(pressure, t), 4000)) : 0;
        d[IGN] = dieselWaiting && s[MINJ] > 0 ? 1 / IgnitionDelay(pressure, t) : 0;
        d[MINJ] = injection;
        // idle governor: integral action, held when the output is saturated in the error's direction
        if (Operation == Shaft.Free && Governor) {
            double idle = p.IdleRpm * 2 * Math.PI / 60, error = (idle - s[WF]) / idle;
            bool saturated = (load >= 1 && error > 0) || (load <= 0 && error < 0);
            d[GOV] = saturated ? 0 : p.GovernorIntegral * error;
        } else {
            d[GOV] = 0;
        }
        d[WF] = (w - s[WF]) / p.GovernorFilter;
        d[WF2] = (s[WF] - s[WF2]) / p.GovernorFilter;
        // port buffers: what is pushed back into a port, and what of it flows back
        if (mIn < 0) {
            d[BIM] = -mIn; d[BIH] = -mIn * hIn; d[BIP] = -mIn * fIn; d[BIF] = -mIn * fuelIn;
        } else {
            double share = bufferInShare * mIn, bm = Math.Max(s[BIM], 1e-12);
            d[BIM] = -share; d[BIH] = -share * s[BIH] / bm; d[BIP] = -share * s[BIP] / bm; d[BIF] = -share * s[BIF] / bm;
        }
        double leak = 1 / p.ExhaustBufferTime;
        if (mEx < 0) {
            d[BEM] = -mEx; d[BEH] = -mEx * hEx; d[BEP] = -mEx * fEx; d[BEF] = -mEx * fuelEx;
        } else {
            double share = bufferExShare * mEx, bm = Math.Max(s[BEM], 1e-12);
            d[BEM] = -share; d[BEH] = -share * s[BEH] / bm; d[BEP] = -share * s[BEP] / bm; d[BEF] = -share * s[BEF] / bm;
        }
        d[BEM] -= leak * s[BEM]; d[BEH] -= leak * s[BEH]; d[BEP] -= leak * s[BEP]; d[BEF] -= leak * s[BEF];

        // accumulators
        double pdv = pressure * dVdTh * w;
        d[AW] = pdv;
        d[AWP] = phi < Math.PI || phi >= 3 * Math.PI ? pdv : 0;                 // exhaust and intake strokes
        d[AQW] = qWall;
        d[AHI] = mIn * hIn;
        d[AHE] = mEx * hEx;
        d[AHJ] = injection * hInjected;
        d[AQC] = heat;
        // fuel supplied: petrol in the fresh part of the intake flow (what came back from the port was counted when it
        // first came in), diesel injected
        d[AFS] = (mIn > 0 ? (1 - bufferInShare) * mIn * freshFuel : 0) + injection;
        d[AFB] = burn;
        d[AFR] = friction * w;
        d[AMW] = machine * w;
        d[AMX] = mEx < 0 ? -mEx * t : 0;
        d[AMO] = mEx < 0 ? -mEx : 0;

        if (record) {
            MachineTorque = machine;
            GasTorque = gasTorque;
            HeatReleaseRate = heat;
            IntakeFlow = mIn;
            ExhaustFlow = -mEx;
            WallHeatFlow = qWall;
        }
    }

    // the step the next Advance will take: at most MaxStep, and at most MaxStepDeg of crank angle
    public double NextStep(double limit) {
        double h = Math.Min(limit, p.MaxStep);
        double w = Math.Abs(y[W]);
        double angle = Rad(p.MaxStepDeg);
        if (w * h > angle) h = angle / w;
        return h;
    }

    // one RK4 step of at most `limit` seconds; returns the step taken
    public double Advance(double limit) {
        double h = NextStep(limit);
        Step(h);
        return h;
    }

    public void Step(double h) {
        Derivatives(y, k1, false);
        for (int i = 0; i < N; i++) tmp[i] = y[i] + 0.5 * h * k1[i];
        Derivatives(tmp, k2, false);
        for (int i = 0; i < N; i++) tmp[i] = y[i] + 0.5 * h * k2[i];
        Derivatives(tmp, k3, false);
        for (int i = 0; i < N; i++) tmp[i] = y[i] + h * k3[i];
        Derivatives(tmp, k4, false);
        Array.Copy(y, before, N);
        for (int i = 0; i < N; i++) y[i] += h / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]);
        // buffers can't hold less than nothing (round-off at the end of a backflow)
        for (int i = BIM; i <= BEF; i++) if (y[i] < 0) y[i] = 0;
        if (y[MF] < 0) y[MF] = 0;
        Time += h;
        Events(h);
    }

    // the instantaneous readouts (torques, flows, heat release) at the current state; once per frame is enough
    public void UpdateReadouts() => Derivatives(y, tmp, true);


    // ---- events between steps, in the order of the cycle ----

    private bool Crossed(double from, double to, double atDeg) {
        double a = Rad(atDeg);
        return from < a && to >= a;
    }

    private void Events(double h) {
        double from = before[TH] - cycleStartAngle, to = y[TH] - cycleStartAngle;
        if (to < 0) {                                                           // turned back past the cycle's start
            cycleStartAngle -= 4 * Math.PI;
            cycleValid = false;
            ResetCombustion();
            return;
        }
        double pressure = Pressure, t = Temperature;
        if (pressure > peakPressure) { peakPressure = pressure; peakAngle = to; }
        if (to > from) {
            if (Crossed(from, to, 180)) { bdcPressure = pressure; bdcTemperature = t; bdcMass = y[M]; }
            if (Crossed(from, to, g.IntakeClosesDeg)) {
                trappedMass = y[M];
                residualShare = ProductShare;
                double air = y[M] - y[MF] - y[MP];
                lambda = y[MF] > 1e-9 ? air / (AirFuel * y[MF]) : double.PositiveInfinity;
                if (Fuel == CombustionFuel.Petrol) { trackKnock = true; y[KN] = 0; }
            }
            if (Fuel == CombustionFuel.Petrol) PetrolEvents(from, to, pressure, t);
            else DieselEvents(from, to);
        }
        if (to >= 4 * Math.PI) CloseCycle(h);
    }

    private void PetrolEvents(double from, double to, double pressure, double t) {
        double sparkAt = 360 - p.SparkAdvanceDeg;
        if (!ottoBurning && Crossed(from, to, sparkAt) && Firing && y[MF] > 1e-8) {
            ottoBurning = true;
            SparkFired = true;
            firedThisCycle = true;
            SparkAngle = cycleStartAngle + Rad(sparkAt);
            burnStart = SparkAngle;
            double residual = ProductShare;
            burnLength = Rad(p.OttoBurnDeg * (1 + p.ResidualSlowing * Math.Max(0, residual)));
            burnFuel = y[MF];
            sparkPressure = pressure;
            sparkTemperature = t;
            sparkKappa = CombustionGas.Kappa(t, ProductShare);
        }
        // the end gas autoignites: knock (or, before the spark, pre-ignition: then it all burns at once)
        if (trackKnock && !Knocked && y[KN] >= 1 && y[MF] > 1e-8) {
            double x = ottoBurning ? BurnFractionAt(y[TH]) : 0;
            if (x < 0.95) {
                Knocked = true;
                KnockAngle = y[TH];
                if (!ottoBurning) {
                    ottoBurning = true;
                    firedThisCycle = true;
                    burnStart = y[TH];
                    burnLength = Rad(p.KnockBurnDeg);
                    burnFuel = y[MF];
                    sparkPressure = pressure; sparkTemperature = t; sparkKappa = CombustionGas.Kappa(t, ProductShare);
                    knockX = 0;
                } else {
                    knockX = x;
                }
            }
        }
        // the flame has done its work: the end gas is gone
        if (trackKnock && (Crossed(from, to, 360 + 150) || (ottoBurning && BurnFractionAt(y[TH]) > 0.98))) trackKnock = false;
    }

    private void DieselEvents(double from, double to) {
        double soi = 360 - p.InjectionAdvanceDeg;
        if (!Injecting && Crossed(from, to, soi) && Firing) {
            double q = CurrentLoad(y) * p.MaxFuelPerCycle;
            if (q > 1e-9) {
                FuelThisCycle = q;
                Injecting = true;
                InjectionStart = cycleStartAngle + Rad(soi);
                InjectionLength = Math.Max(Rad(1), Math.Abs(y[W]) * q / p.InjectionRate);
                dieselWaiting = true;
                y[IGN] = 0;
                y[MINJ] = 0;
            }
        }
        if (dieselWaiting && y[IGN] >= 1) {
            dieselWaiting = false;
            dieselIgnited = true;
            firedThisCycle = true;
            IgnitionAngle = y[TH];
            double injected = Math.Min(y[MINJ], FuelThisCycle);
            premixedFuel = p.PremixedShare * injected;
            diffusionFuel = FuelThisCycle - premixedFuel;
            premixedLength = Math.Max(Rad(p.PremixedMinDeg), Math.Abs(y[W]) * p.PremixedTime);
            double injectionLeft = Math.Max(0, InjectionStart + InjectionLength - y[TH]);
            diffusionLength = injectionLeft + Rad(p.DiffusionExtraDeg);
        }
        if (dieselWaiting && Crossed(from, to, 360 + p.MisfireAfterTdcDeg)) {
            dieselWaiting = false;
            MisfireThisCycle = true;
        }
    }

    private void CloseCycle(double h) {
        double target = cycleStartAngle + 4 * Math.PI;
        double frac = (target - before[TH]) / (y[TH] - before[TH]);
        for (int i = 0; i < N; i++) end[i] = before[i] + frac * (y[i] - before[i]);
        double endTime = Time - h + frac * h;
        double D(int i) => end[i] - cycleStart[i];

        if (cycleValid) {
            double peak = peakPressure;
            var c = new Cycle {
                Duration = endTime - cycleStartTime,
                Fuel = Fuel,
                CompressionRatio = g.CompressionRatio,
                Work = D(AW),
                PumpingWork = D(AWP),
                FuelSupplied = D(AFS),
                FuelBurnt = D(AFB),
                HeatReleased = D(AQC),
                WallHeat = D(AQW),
                IntakeEnthalpy = D(AHI),
                ExhaustEnthalpy = D(AHE),
                InjectedEnthalpy = D(AHJ),
                EnergyChange = D(E),
                FrictionWork = D(AFR),
                MachineWork = D(AMW),
                PeakPressure = peak,
                PeakAngleDeg = peakAngle * 180 / Math.PI - 360,
                MeanExhaustTemperature = D(AMO) > 0 ? D(AMX) / D(AMO) : p.AmbientTemperature,
                TrappedMass = trappedMass,
                ResidualShare = residualShare,
                Lambda = Fuel == CombustionFuel.Diesel
                    ? (FuelThisCycle > 0 ? (trappedMass * (1 - residualShare)) / (AirFuel * FuelThisCycle) : double.PositiveInfinity)
                    : lambda,
                BdcPressure = bdcPressure,
                BdcTemperature = bdcTemperature,
                BdcMass = bdcMass,
                HeatingValue = HeatingValue,
                Fired = firedThisCycle,
                Knock = Knocked,
                Misfire = MisfireThisCycle || (Firing && !firedThisCycle),
                StartSpeed = cycleStart[W],
                EndSpeed = end[W],
            };
            LastCycle = c;
            HasCycle = true;
            CycleCount++;
            LastCycleEnded = endTime;
            if (c.Fired) lastPeakPressure = peak;
            else lastPeakPressure = Math.Max(peak, 10e5);
        }

        cycleStartAngle = target;
        cycleStartTime = endTime;
        Array.Copy(end, cycleStart, N);
        cycleValid = true;
        peakPressure = 0;
        ResetCombustion();
        // the head moves at the gas-exchange TDC (the clearance volume changes; the gas keeps its mass and energy)
        if (!double.IsNaN(PendingCompressionRatio)) SetCompressionRatioNow(PendingCompressionRatio);
    }

    private double cycleStartTime;

}
