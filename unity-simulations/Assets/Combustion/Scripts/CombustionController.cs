using System;
using UnityEngine;


// Runs the engine: the physics (CombustionModel, RK4 at ≤ 0.25° crank angle), the Tempo, the poses of the moving parts
// (crank, conrod, piston, the valve train from the camshaft to the valves, the head raised with the compression ratio,
// the throttle flap, the dynamometer), the stroboscope, the starter, and what the instruments and pictures read: the
// oscilloscope's samples and a record of the cycle per degree for the flame and the charge. Sits on the Engine object;
// its local space is the engine's (origin on the floor under the cylinder's axis, y up, the crankshaft along z, the
// flywheel behind at +z).
//
// Time: the controller's own factor (Tempo, 0.005 … 1), not Unity's time scale, as on the Stirling-Motor: every frame
// integrates Time.deltaTime × factor of simulated time. Pause goes through SimulationTime (Time.timeScale = 0). A frame
// does at most maxStepsPerFrame steps; a slower computer then runs slower than asked (Lagging).
//
// Shaft: on the bench the dynamometer (Pendelmaschine) holds the bench speed: it brakes the firing engine and drives
// it without fuel (geschleppt). Free (Viertakt), the engine idles on its own governor; the same machine is the starter.
public class CombustionController : MonoBehaviour {
    public enum Mode { Free, Bench }

    [Header("Parts (placed by the setup)")]
    [SerializeField] private Transform shaft;                                   // rotates about z through the crank axis
    [SerializeField] private Transform piston;                                  // origin at its top face
    [SerializeField] private Transform conrod;                                  // a smooth cylinder, placed between its pins
    [SerializeField] private float conrodDiameter = 0.016f;
    [SerializeField] private Transform head;                                    // glass, head and valve train: moves in y with ε
    [SerializeField] private float headBuiltForRatio = 10f;                     // the ε the setup placed the head at
    [SerializeField] private Transform camshaft;                                // turns at half speed, the other way
    [SerializeField] private Transform intakeTappet, exhaustTappet;             // origin at the cam contact (base circle)
    [SerializeField] private Transform intakePushRod, exhaustPushRod;           // smooth cylinders, tappet → rocker
    [SerializeField] private float pushRodDiameter = 0.006f;
    [SerializeField] private float tappetLength = 0.03f;                        // the push rod starts at its top
    [SerializeField] private Transform intakeRocker, exhaustRocker;             // rotate about z at their pivot
    [SerializeField] private Transform intakeRockerEnd, exhaustRockerEnd;       // the push-rod cup on each rocker
    [SerializeField] private float rockerValveArm = 0.040f;                     // pivot → valve stem, m
    [SerializeField] private Transform intakeValve, exhaustValve;               // origin at the closed position
    [SerializeField] private Transform intakeSpring, exhaustSpring;             // scaled in y with the lift
    [SerializeField] private float springLength = 0.03f;
    [SerializeField] private Transform throttleFlap;                            // turns about local z: 0° shut, 90° open
    [SerializeField] private Transform throttleLever;
    [SerializeField] private Transform machineRotor;                            // the dynamometer, by the belt (1 : 1)

    [Header("Experiment")]
    [SerializeField] private CombustionFuel fuel = CombustionFuel.Petrol;
    [SerializeField, Range(6f, 22f)] private float compressionRatio = 10f;
    [SerializeField, Range(0f, 1f)] private float load = 1f;                    // petrol: throttle; diesel: fuel quantity
    [SerializeField, Range(0f, 45f)] private float sparkAdvance = 25f;          // ° before the firing TDC
    [SerializeField] private Mode mode = Mode.Bench;
    [SerializeField, Range(600f, 3000f)] private float benchRpm = 2000f;
    [SerializeField] private bool firing = true;                                // fuel and ignition on
    [SerializeField] private float startRpm = 2000f;                            // > 0: running from the start (settled first)
    // Tempo as a slider in the Inspector, on a log scale: −2.3 = 0.005×, −1 = 0.1×, 0 = real time (the page's range)
    [SerializeField, Range(-2.3f, 0f), Tooltip("Tempo, log10: −2.3 = 0.005× (deep slow motion), −2 = 0.01×, −1 = 0.1×, 0 = real time")]
    private float tempoLog10 = -1f;

    [Header("Numerics")]
    [SerializeField] private int maxStepsPerFrame = 6000;
    [SerializeField] private int settleCycles = 20;                             // simulated before a running start
    [SerializeField] private float settleWallSpeedUp = 100f;                    // the wall's warm-up hurried meanwhile

    [Header("Display")]
    // The parts turn at most this far per frame (the Stirling-Motor's limit, Carlo 2026-11-28): faster, the frames only
    // sample the motion and the crank would seem to jump or run backwards; then the parts are shown slower than they
    // run, always in the true sense. Physics, oscilloscope, sound and readouts stay true; the page says so.
    [SerializeField] private float maxDegreesPerFrame = 36f;
    [SerializeField] private float headGlide = 0.4f;                            // s: the head moving to a new ε

    [Header("Stroboscope")]
    [SerializeField] private float strobeCrawl = 0.15f;                         // cycles/s the frozen engine seems to turn
    [SerializeField] private float strobeMinRpm = 200f;

    [Header("Starter")]
    [SerializeField] private float firedRpm = 600f;                             // the starter lets go above this
    [SerializeField] private float crankSeconds = 6f;                           // simulated: then it gives up

    [Header("Knock on the pressure trace")]
    // The end gas's autoignition rings the chamber's first circumferential mode, f ≈ 1.84 c / (π B) ≈ 6–7 kHz: the
    // classic knock trace. The one-zone model has no acoustics, so the measured pressure gets this ringing added,
    // with an amplitude from the unburnt share at the knock (an estimate; the page says it is shown, not computed).
    [SerializeField] private float ringShare = 0.5f;                            // × (1 − x_burnt) × p at the knock
    [SerializeField] private float ringDecay = 0.8e-3f;                         // s

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float tempo = 0.1f;
    [SerializeField] private float rpm;
    [SerializeField] private float pressureBar, temperatureC, wallC;
    [SerializeField] private string stroke;

    private CombustionModel model;
    private float timeFactor = 0.1f;
    private bool resetPending = true;
    private double pendingSimSeconds;
    private float factorDone = 1f;
    private double strobePhase;
    private double displayAngle, lastDisplayAngle, lastPhysicsAngle;
    private float smoothFrame = 1f / 60f;
    private float shownHeadOffset = float.NaN;
    private float shownThrottle = float.NaN;
    private float intakeTappetRest, exhaustTappetRest;
    private double crankingSince = double.NaN;
    private float stoppedFor;
    private double lastKnockAngle = double.NaN;
    private double ringStart = double.NaN, ringAmplitude, ringFrequency;

    // the oscilloscope's input: a sample every degree of crank angle (from the integration, so none is skipped), every
    // step while the knock rings
    public struct Sample { public float Volume, Pressure; public double Angle; public float RealTime; }
    private readonly Sample[] samples = new Sample[4096];
    private long sampleCount;
    private double lastSampleAngle;
    private const double SampleSpacing = Math.PI / 180;

    // the cycle per degree of cycle angle, for the pictures (slowed or strobed, they show an angle the physics passed)
    public struct Moment {
        public float Mass;                                                      // kg in the cylinder
        public float Pressure;                                                  // Pa
        public float Temperature, Unburnt, Burnt;                               // K: mean, ahead of and behind the flame
        public float BurntShare, BurntVolume;                                   // of the charge's mass / of the volume
        public float HeatRelease;                                               // W
        public float Soot;                                                      // the diesel flame's luminosity, 0 … ~1
        public float Injected;                                                  // share of this cycle's fuel injected
        public float SinceSpark, SinceKnock, SinceInjection, SinceIgnition;     // s; −1: not (yet) in this cycle
        public bool Diesel;
    }
    private readonly Moment[] record = new Moment[720];
    private double soot;                                                        // kg of fuel in the luminous flame, decaying
    private double lastBurnt, lastRecordTime;
    private int lastRecordSlot = -1;
    private int lastRecordCycle = -1;

    public CombustionModel Model => model;
    public CombustionGeometry Geometry => model?.Geometry ?? new CombustionGeometry();
    public CombustionFuel Fuel => fuel;
    public Mode Operation => mode;
    public float CompressionRatio => compressionRatio;
    public float Load => load;
    public float SparkAdvance => sparkAdvance;
    public float BenchRpm => benchRpm;
    public bool Firing => firing;
    public bool Cranking => model != null && model.StarterEngaged;
    public bool NoStart { get; private set; }                                   // cranked and gave up
    public bool Stopped { get; private set; }                                   // free and standing still
    public float TimeFactor => timeFactor;
    public float ActualTimeFactor => timeFactor * factorDone;
    public bool Lagging => factorDone < 0.95f;
    public int Run { get; private set; }
    public bool Strobe { get; set; }
    public bool StrobeActive { get; private set; }
    public double DisplayAngle => displayAngle;
    public float SeenAngularSpeed { get; private set; }
    public float SeenDeltaAngle { get; private set; }
    public bool DisplaySlowed { get; private set; }
    public long SampleCount => sampleCount;
    public Sample GetSample(long index) => samples[index % samples.Length];
    public int SampleCapacity => samples.Length;
    public float ShownThrottleShare => float.IsNaN(shownThrottle) ? 1f : shownThrottle;
    public float HeadOffset => float.IsNaN(shownHeadOffset) ? 0f : shownHeadOffset;
    // the head's face as drawn (engine space): the chamber's top for the flame and the charge
    public float ShownHeadFace => (float)Geometry.HeadFaceHeightAt(headBuiltForRatio) + HeadOffset;

    // the record at the shown angle (interpolated between degrees)
    public Moment MomentAt(double theta) {
        double deg = CombustionGeometry.CycleAngle(theta) * 180 / Math.PI;
        int i = (int)Math.Floor(deg) % 720;
        return record[i];
    }
    public Moment Shown => MomentAt(displayAngle);


    // ---- called by the bridge / Inspector ----

    public void SetFuel(CombustionFuel value) => fuel = value;
    public void SetCompressionRatio(float value) {
        compressionRatio = Mathf.Clamp(value, 6f, 22f);
        model?.SetCompressionRatio(compressionRatio);
    }
    public void SetLoad(float value) => load = Mathf.Clamp01(value);
    public void SetSpark(float degrees) => sparkAdvance = Mathf.Clamp(degrees, 0f, 45f);
    public void SetMode(Mode value) => mode = value;
    public void SetBenchRpm(float value) => benchRpm = Mathf.Clamp(value, 600f, 3000f);
    public void SetStartRpm(float value) => startRpm = Mathf.Max(0f, value);

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.002f, 2f);
        tempoLog10 = Mathf.Log10(timeFactor);
        tempo = timeFactor;
        pendingSimSeconds = 0;
    }

    [ContextMenu("Neustart")]
    public void Restart() => resetPending = true;

    // Starten: fuel and ignition on; a standing free engine is cranked by the machine until it fires
    [ContextMenu("Starten")]
    public void StartEngine() {
        firing = true;
        NoStart = false;
        if (model != null && mode == Mode.Free && Math.Abs(model.Rpm) < firedRpm) {
            model.StarterEngaged = true;
            crankingSince = model.Time;
        }
    }

    // Abstellen: fuel and ignition off (on the bench the machine then drives the engine: the motored loop)
    [ContextMenu("Abstellen")]
    public void StopEngine() {
        firing = false;
        if (model != null) model.StarterEngaged = false;
        crankingSince = double.NaN;
    }

    public void SetFiring(bool on) {
        if (on) StartEngine(); else StopEngine();
    }


    private void ResetSimulation() {
        model = new CombustionModel();
        ApplyInputs();
        model.SetCompressionRatioNow(compressionRatio);
        bool running = startRpm > 0f || mode == Mode.Bench;
        double omega = mode == Mode.Bench ? benchRpm * 2 * Math.PI / 60 : startRpm * 2 * Math.PI / 60;
        // start in the intake stroke's first quarter (a still position for a standing engine)
        model.SetUp(running ? 0 : 0.4 * Math.PI, running ? omega : 0, running ? 420 : 330);
        if (running) {
            // a running start: let it settle (gas exchange, wall temperature, governor) out of sight; the settled
            // last cycle is kept, so the readouts and the ideal cycle are there from the first frame (at 0.02× the
            // next cycle would take seconds)
            model.WallTimeScale = settleWallSpeedUp;
            int target = settleCycles;
            int guard = 0;
            while (model.CycleCount < target && guard++ < 400000) model.Advance(1e-4);
            model.WallTimeScale = 1;
        }
        pendingSimSeconds = 0;
        displayAngle = lastDisplayAngle = lastPhysicsAngle = model.Angle;
        DisplaySlowed = false;
        lastSampleAngle = model.Angle - 2 * SampleSpacing;
        sampleCount = 0;
        strobePhase = 0;
        stoppedFor = 0f;
        NoStart = false;
        Stopped = false;
        crankingSince = double.NaN;
        lastKnockAngle = double.NaN;
        ringStart = double.NaN;
        soot = 0;
        lastBurnt = 0;
        lastRecordTime = model.Time;
        Array.Clear(record, 0, record.Length);
        shownThrottle = float.NaN;
        resetPending = false;
        Run++;
        AddSample(0f);
        lastRecordSlot = -1;
        Record();
        for (int k = 0; k < record.Length; k++) record[k] = record[lastRecordSlot];   // every angle shows the start state
    }

    private void ApplyInputs() {
        model.Fuel = fuel;
        model.Load = load;
        model.SparkAdvanceDeg = sparkAdvance;
        model.Firing = firing;
        model.Operation = mode == Mode.Bench ? CombustionModel.Shaft.Bench : CombustionModel.Shaft.Free;
        model.Governor = mode == Mode.Free;
        model.BenchSpeed = benchRpm * 2 * Math.PI / 60;
        model.SetCompressionRatio(compressionRatio);                            // takes effect at the next gas-exchange TDC
    }


    void Awake() {
        // the tappets are placed on the cams' base circles by the setup: their rest heights
        if (intakeTappet != null) intakeTappetRest = intakeTappet.localPosition.y;
        if (exhaustTappet != null) exhaustTappetRest = exhaustTappet.localPosition.y;
    }

    void Start() {
        if (resetPending) ResetSimulation();
        ApplyPose();
    }

    void OnValidate() {
        float factor = Mathf.Pow(10f, tempoLog10);
        if (!Mathf.Approximately(factor, timeFactor)) SetTimeFactor(factor);
        if (Application.isPlaying && model != null) ApplyInputs();
    }


    void Update() {
        if (resetPending) ResetSimulation();
        ApplyInputs();
        lastDisplayAngle = displayAngle;
        Integrate(Time.deltaTime);
        model.UpdateReadouts();
        double physicsDelta = model.Angle - lastPhysicsAngle;
        lastPhysicsAngle = model.Angle;
        if (!StrobeActive) AdvanceDisplay(physicsDelta);
        else DisplaySlowed = false;
        SeenDeltaAngle = (float)physicsDelta;
        SeenAngularSpeed = Time.deltaTime > 0 ? (float)(model.AngularVelocity * ActualTimeFactor) : 0f;
        Supervise(Time.deltaTime);
        ApplyPose();

        rpm = (float)model.Rpm;
        pressureBar = (float)(model.Pressure / 1e5);
        temperatureC = (float)(model.Temperature - 273.15);
        wallC = (float)(model.WallTemperature - 273.15);
        stroke = model.CurrentStroke.ToString();
    }


    private void Integrate(float deltaTime) {
        if (deltaTime <= 0f) return;                                            // paused
        double wanted = deltaTime * (double)timeFactor;
        pendingSimSeconds += wanted;
        // stroboscope: one flash per cycle (two turns), a little slower than the cycles come, so the engine seems to
        // crawl through its cycle; it shows the pose at the last flash
        double cycleRate = Math.Abs(model.AngularVelocity) / (4 * Math.PI);
        StrobeActive = Strobe && Math.Abs(model.Rpm) >= strobeMinRpm;
        double flashRate = StrobeActive ? Math.Max(0.5, cycleRate - strobeCrawl) : 0;

        float now = Time.unscaledTime;
        int steps = 0;
        double done = 0;
        while (pendingSimSeconds > 1e-7 && steps < maxStepsPerFrame) {
            double h = model.Advance(pendingSimSeconds);
            pendingSimSeconds -= h;
            done += h;
            steps++;
            AfterStep(now);
            if (StrobeActive) {
                strobePhase += flashRate * h;
                if (strobePhase >= 1) {
                    strobePhase -= Math.Floor(strobePhase);
                    displayAngle = model.Angle;
                }
            }
        }
        if (pendingSimSeconds > 1e-7) pendingSimSeconds = 0;                    // couldn't keep up: drop the rest
        float share = (float)Math.Min(1, done / wanted);
        factorDone = Mathf.Lerp(factorDone, share, 1f - Mathf.Exp(-deltaTime / 0.5f));
    }

    private void AfterStep(float now) {
        // knock: start the ringing of the measured pressure
        if (model.Knocked && model.KnockAngle != lastKnockAngle) {
            lastKnockAngle = model.KnockAngle;
            double t = model.Temperature, c = Math.Sqrt(CombustionGas.Kappa(t, model.ProductShare) * CombustionGas.GasConstant(model.ProductShare) * t);
            ringStart = model.Time;
            ringAmplitude = ringShare * (1 - model.KnockShare) * model.Pressure;
            ringFrequency = 1.84 * c / (Math.PI * model.Geometry.Bore);
        }
        bool ringing = !double.IsNaN(ringStart) && model.Time - ringStart < 6 * ringDecay;
        if (ringing || Math.Abs(model.Angle - lastSampleAngle) >= SampleSpacing) {
            AddSample(now);
            Record();
        }
        if (!ringing) ringStart = double.NaN;
    }

    private float MeasuredPressure() {
        double p = model.Pressure;
        if (!double.IsNaN(ringStart)) {
            double t = model.Time - ringStart;
            p += ringAmplitude * Math.Exp(-t / ringDecay) * Math.Sin(2 * Math.PI * ringFrequency * t);
        }
        return (float)p;
    }

    private void AddSample(float realTime) {
        samples[sampleCount % samples.Length] = new Sample {
            Volume = (float)model.Volume, Pressure = MeasuredPressure(), Angle = model.Angle, RealTime = realTime,
        };
        sampleCount++;
        lastSampleAngle = model.Angle;
    }

    // the pictures' record at this degree of the cycle (two-zone rendering of the one-zone model: the unburnt gas
    // ahead of the flame compressed isentropically, the burnt gas behind it hotter, at the same pressure)
    private void Record() {
        double phi = model.CycleAngle;
        int i = (int)(phi * 180 / Math.PI) % 720;
        int cycle = (int)Math.Floor(model.Angle / (4 * Math.PI));
        if (cycle != lastRecordCycle) { lastRecordCycle = cycle; lastBurnt = 0; }
        double t = model.Temperature, tu = Math.Min(model.UnburntTemperature, t);
        double x = model.BurntChargeShare;
        double tb = x > 0.02 ? Math.Min(3200, Math.Max(t, (t - (1 - x) * tu) / x)) : Math.Max(t, Math.Min(3200, 2.6 * tu));
        double burnt = model.FuelBurntThisCycle;
        bool diesel = fuel == CombustionFuel.Diesel;
        // soot: the diesel's diffusion flame glows with the soot it makes, which then burns out (τ ≈ 1.5 ms)
        double newly = Math.Max(0, burnt - lastBurnt);
        lastBurnt = burnt;
        double since = Math.Max(0, model.Time - lastRecordTime);
        lastRecordTime = model.Time;
        soot = soot * Math.Exp(-since / 1.5e-3) + (diesel ? newly : 0);
        double heatRelease = since > 0 ? newly * model.HeatingValue / since : 0;   // W, from the burn laws
        double w = Math.Max(1, Math.Abs(model.AngularVelocity));
        float Since(bool happened, double angle) => happened ? (float)((model.Angle - angle) / w) : -1f;
        var moment = new Moment {
            Mass = (float)model.Mass,
            Pressure = (float)model.Pressure,
            Temperature = (float)t,
            Unburnt = (float)tu,
            Burnt = (float)tb,
            BurntShare = (float)x,
            BurntVolume = (float)Math.Min(1, x * tb / t),
            HeatRelease = (float)heatRelease,
            Soot = (float)(soot / 3e-6),
            Injected = model.FuelThisCycle > 0 ? (float)(model.InjectedThisCycle / model.FuelThisCycle) : 0f,
            SinceSpark = Since(model.SparkFired, model.SparkAngle),
            SinceKnock = Since(model.Knocked, model.KnockAngle),
            SinceInjection = Since(model.Injecting, model.InjectionStart),
            SinceIgnition = Since(model.Ignited, model.IgnitionAngle),
            Diesel = diesel,
        };
        // the degrees passed since the last sample (samples come every 1 … 1.25°) get this moment too
        int gap = lastRecordSlot < 0 ? 0 : (i - lastRecordSlot + 720) % 720;
        if (gap > 0 && gap < 8) for (int k = 1; k < gap; k++) record[(lastRecordSlot + k) % 720] = moment;
        record[i] = moment;
        lastRecordSlot = i;
    }

    // the shown angle follows the true one, but by at most maxDegreesPerFrame (the Stirling-Motor's logic)
    private void AdvanceDisplay(double physicsDelta) {
        if (Time.unscaledDeltaTime > 0f) smoothFrame = Mathf.Lerp(smoothFrame, Time.unscaledDeltaTime, 0.05f);
        double frameLimit = maxDegreesPerFrame * Mathf.Deg2Rad * Mathf.Clamp(Time.unscaledDeltaTime / smoothFrame, 0.5f, 1.5f);
        double step = Math.Max(-frameLimit, Math.Min(frameLimit, physicsDelta));
        bool slowed = Math.Abs(physicsDelta) > frameLimit;
        // the cycle has 720°: catch up the shorter way round the cycle, so the valves and the flame stay in phase
        double offset = model.Angle - (displayAngle + step);
        offset -= 4 * Math.PI * Math.Round(offset / (4 * Math.PI));
        if (!slowed) {
            double room = 0.5 * (frameLimit - Math.Abs(step));
            step += Math.Max(-room, Math.Min(room, offset));
        }
        displayAngle += step;
        DisplaySlowed = slowed || (DisplaySlowed && Math.Abs(offset) > 0.05);
    }

    // the starter lets go when the engine has fired, or gives up; a free engine that stands is "stopped"
    private void Supervise(float deltaTime) {
        if (deltaTime <= 0f) return;
        if (model.StarterEngaged) {
            if (model.Rpm > firedRpm) { model.StarterEngaged = false; crankingSince = double.NaN; }
            else if (!double.IsNaN(crankingSince) && model.Time - crankingSince > crankSeconds) {
                model.StarterEngaged = false;
                crankingSince = double.NaN;
                NoStart = true;
            }
        }
        if (mode == Mode.Free && !model.StarterEngaged && Math.Abs(model.Rpm) < 50) stoppedFor += deltaTime * timeFactor;
        else stoppedFor = 0f;
        Stopped = mode == Mode.Free && stoppedFor > 0.5f;
        if (Math.Abs(model.Rpm) > firedRpm) NoStart = false;
    }


    // ---- the parts from the shown crank angle, in the engine's local space ----

    private void ApplyPose() {
        if (model == null) return;
        CombustionGeometry g = model.Geometry;
        double th = displayAngle;
        float yc = (float)g.CrankAxisHeight;
        float r = (float)g.CrankRadius;
        if (shaft != null) shaft.localRotation = Quaternion.AngleAxis(-(float)(th * Mathf.Rad2Deg), Vector3.forward);
        if (piston != null) piston.localPosition = new Vector3(0f, (float)g.PistonTopHeight(th), 0f);
        Vector3 pin = new Vector3(r * (float)Math.Sin(th), yc + r * (float)Math.Cos(th), 0f);
        PlaceRod(conrod, pin, new Vector3(0f, (float)g.PistonPinHeight(th), 0f), conrodDiameter);

        // the head glides to the clearance of the compression ratio in use (the physics switches at the gas-exchange TDC)
        float target = (float)(g.HeadFaceHeightAt(g.CompressionRatio) - g.HeadFaceHeightAt(headBuiltForRatio));
        if (float.IsNaN(shownHeadOffset)) shownHeadOffset = target;
        shownHeadOffset = Mathf.MoveTowards(shownHeadOffset, target, Time.unscaledDeltaTime * 0.02f / headGlide);
        if (head != null) head.localPosition = new Vector3(0f, shownHeadOffset, 0f);

        // the valve train: the cam turns the other way at half speed; push-rod lift = valve lift / rocker ratio
        double phi = CombustionGeometry.CycleAngle(th);
        double liftIn = g.IntakeLift(phi), liftEx = g.ExhaustLift(phi);
        if (camshaft != null) camshaft.localRotation = Quaternion.AngleAxis((float)(th * Mathf.Rad2Deg / 2), Vector3.forward);
        Valve(intakeTappet, intakeTappetRest, intakePushRod, intakeRocker, intakeRockerEnd, intakeValve, intakeSpring, liftIn, g);
        Valve(exhaustTappet, exhaustTappetRest, exhaustPushRod, exhaustRocker, exhaustRockerEnd, exhaustValve, exhaustSpring, liftEx, g);

        // the throttle flap: its angle from the open area share (1 − cos α), smoothed (the governor's corrections)
        float share = (float)model.ThrottleShare;
        shownThrottle = float.IsNaN(shownThrottle) ? share : Mathf.Lerp(shownThrottle, share, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.15f));
        float angle = (float)CombustionModel.ThrottleAngleDeg(shownThrottle);
        if (throttleFlap != null) throttleFlap.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
        if (throttleLever != null) throttleLever.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
        if (machineRotor != null) machineRotor.localRotation = Quaternion.AngleAxis(-(float)(th * Mathf.Rad2Deg), Vector3.forward);
    }

    private void Valve(Transform tappet, float tappetRest, Transform pushRod, Transform rocker, Transform rockerEnd,
                       Transform valve, Transform spring, double lift, CombustionGeometry g) {
        float camLift = (float)(lift / g.RockerRatio);
        if (tappet != null) {
            Vector3 at = tappet.localPosition;
            tappet.localPosition = new Vector3(at.x, tappetRest + camLift, at.z);
        }
        if (rocker != null) rocker.localRotation = Quaternion.AngleAxis(-Mathf.Asin(Mathf.Clamp((float)lift / rockerValveArm, -1f, 1f)) * Mathf.Rad2Deg, Vector3.forward);
        if (valve != null) valve.localPosition = new Vector3(valve.localPosition.x, -(float)lift, valve.localPosition.z);
        if (spring != null) spring.localScale = new Vector3(1f, (springLength - (float)lift) / springLength, 1f);
        if (pushRod != null && tappet != null && rockerEnd != null) {
            Vector3 bottom = transform.InverseTransformPoint(tappet.TransformPoint(Vector3.up * tappetLength));
            Vector3 top = transform.InverseTransformPoint(rockerEnd.position);
            PlaceRod(pushRod, bottom, top, pushRodDiameter);
        }
    }

    private void PlaceRod(Transform rod, Vector3 from, Vector3 to, float diameter) {
        if (rod == null) return;
        Vector3 d = to - from;
        rod.localPosition = (from + to) / 2;
        rod.localRotation = Quaternion.FromToRotation(Vector3.up, d);
        rod.localScale = new Vector3(diameter, d.magnitude / 2, diameter);
    }


    // ---- per-cycle readouts, as the page shows them ----

    // the last full cycle, if it ended recently (else the engine stands or creeps: no cycle to report)
    public bool TryGetCycle(out CombustionModel.Cycle cycle) {
        cycle = default;
        if (model == null || !model.HasCycle) return false;
        if (model.Time - model.LastCycleEnded > Math.Max(1.0, 3 * model.LastCycle.Duration)) return false;
        cycle = model.LastCycle;
        return true;
    }

    // the air-standard cycle for the last cycle (same ε, mass at BDC, heat)
    public CombustionIdealCycle IdealFor(CombustionModel.Cycle c) =>
        CombustionIdealCycle.Make(c.Fuel, c.CompressionRatio, model.Geometry.MaxVolumeAt(c.CompressionRatio),
                                  c.BdcPressure, c.BdcTemperature, c.FuelEnergy);
}
