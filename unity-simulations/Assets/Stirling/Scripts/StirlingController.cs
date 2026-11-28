using System;
using UnityEngine;


// Runs the hot-air engine: the physics (StirlingModel, RK4 with a fixed step), the Tempo, the poses of the moving parts,
// the stroboscope, and the samples the oscilloscope draws. Sits on the Engine object; its local space is the engine's
// (origin on the floor under the cylinder's axis, y up, the crankshaft along z, the flywheel behind at +z).
//
// Time: the controller's own factor (Tempo, 0.05 … 20), not Unity's time scale, as on the Foucault-Pendel: every frame
// integrates Time.deltaTime × factor of simulated time in fixed steps, so slow motion stays smooth and the thermal
// tabs can run faster than real time. Pause goes through SimulationTime (Time.timeScale = 0). A frame does at most
// maxStepsPerFrame steps; a slower computer then runs slower than asked (Lagging).
//
// The setters only note a change; heater, load and motor speed act on the running engine, a preset restarts it.
public class StirlingController : MonoBehaviour {
    public enum Mode { Engine, Driven }

    [Header("Parts (placed by the setup)")]
    [SerializeField] private Transform shaft;                                   // rotates about z through the crank axis
    [SerializeField] private Transform displacer;                               // with its rod and crosshead; origin at its bottom face
    [SerializeField] private Transform piston;                                  // origin at its top face
    [SerializeField] private Transform displacerConrod, pistonConrod;           // smooth cylinders, placed between their pins
    [SerializeField] private float conrodDiameter = 0.007f;
    [SerializeField] private float displacerCrankZ = 0.012f, pistonCrankZ = -0.016f;
    [SerializeField] private Transform motorRotor;                              // turns with the belt
    [SerializeField] private float motorRatio = 2.5f;                           // shaft pulley / motor pulley
    [SerializeField] private GameObject belt;                                   // on in the driven tabs
    [SerializeField] private GameObject brake;                                  // the Prony brake, on in the load tab
    [SerializeField] private Transform brakeWeight;                             // scaled with the load
    [SerializeField] private float brakeLever = 0.14f;                          // m, the weight's distance from the axis

    [Header("Experiment")]
    [SerializeField] private Mode mode = Mode.Engine;
    [SerializeField, Range(0f, 300f)] private float heaterPower = 200f;         // W
    [SerializeField, Range(0f, 1.2f)] private float brakeTorque = 0f;           // N m
    [SerializeField] private bool brakeFitted = false;
    [SerializeField, Range(0f, 900f)] private float motorRpm = 300f;
    [SerializeField] private bool backwards = false;                            // driven against the engine sense
    [SerializeField] private bool warmStart = true;                             // heated at rest before the start
    [SerializeField] private float startRpm = 0f;                               // > 0: running from the start (settled first)
    // Tempo as a slider in the Inspector, on a log scale so slow motion gets half of it: −1.3 = 0.05×, 0 = real
    // time, 1.3 = 20× (the page's range). Works live in Play mode; the page sets it through SetTimeFactor.
    [SerializeField, Range(-1.3f, 1.3f), Tooltip("Tempo, log10: −1.3 = 0.05× (slow motion), −1 = 0.1×, 0 = real time, 1 = 10×, 1.3 = 20×")]
    private float tempoLog10 = 0f;
    [SerializeField] private float pushOmega = 30f;                             // rad/s added by Anwerfen

    [Header("Numerics")]
    [SerializeField] private float stepSeconds = 2.5e-4f;
    [SerializeField] private int maxStepsPerFrame = 6000;
    [SerializeField] private float settleSeconds = 120f;                        // simulated before a running start
    [SerializeField] private float settleStep = 1e-3f;

    [Header("Display")]
    // The parts turn at most this far per frame. Faster, the frames only sample the motion (at 570 rpm and 60 fps the
    // crank turns 57° per frame, at 10× Tempo 300° = seemingly 60° backwards: Carlo, 2026-11-28): then the parts are
    // shown slower than they run, always in the true sense, like the Foucault-Pendel's fan a concession of the picture.
    // Physics, oscilloscope, sound and readouts stay true; the page says "Bild verlangsamt".
    [SerializeField] private float maxDegreesPerFrame = 36f;

    [Header("Stroboscope")]
    [SerializeField] private float strobeCrawl = 0.15f;                         // rev/s the frozen engine seems to turn
    [SerializeField] private float strobeMinRpm = 90f;                          // slower: no flashes, shown live

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float tempo = 1f;                                  // × real time, from the slider above
    [SerializeField] private float rpm;
    [SerializeField] private float hotC, coldC, coilC;

    private StirlingModel model;
    private float timeFactor = 1f;                                              // Tempo, 1 = real time
    private bool resetPending = true;
    private double pendingSimSeconds;
    private float factorDone = 1f;
    private double strobePhase;                                                 // turns of the flash clock
    private double displayAngle, lastDisplayAngle, lastPhysicsAngle;
    private float smoothFrame = 1f / 60f;                                       // s of real time per frame, smoothed
    private float stoppedFor;                                                   // s of real time below the stall speed
    private bool hasRun;

    // the oscilloscope's input: a sample every degree of crank angle (from the integration, so none is skipped)
    public struct Sample { public float Volume, Pressure; public double Angle; public float RealTime; }
    private readonly Sample[] samples = new Sample[2048];
    private long sampleCount;
    private double lastSampleAngle;
    private const double SampleSpacing = Math.PI / 180;

    public StirlingModel Model => model;
    public StirlingGeometry Geometry => model?.Geometry ?? new StirlingGeometry();
    public Mode Operation => mode;
    public float HeaterPower => heaterPower;
    public float BrakeTorque => brakeTorque;
    public bool BrakeFitted => brakeFitted;
    public float MotorRpm => motorRpm;
    public bool Backwards => backwards;
    public float TimeFactor => timeFactor;
    public float ActualTimeFactor => timeFactor * factorDone;
    public bool Lagging => factorDone < 0.95f;
    public int Run { get; private set; }
    public bool Strobe { get; set; }
    public bool StrobeActive { get; private set; }
    public bool Stalled { get; private set; }                                   // ran, was loaded, and stopped
    public double DisplayAngle => displayAngle;                                 // what the parts show (strobe: held)
    // crank angle the parts turn per real second, as seen (for the motion blur and the sound)
    public float SeenAngularSpeed { get; private set; }
    public float DisplayDeltaAngle { get; private set; }                        // rad per frame, as drawn
    public float SeenDeltaAngle { get; private set; }                           // rad per frame, the true motion (blur)
    public bool DisplaySlowed { get; private set; }                             // the parts shown slower than they run
    public long SampleCount => sampleCount;
    public Sample GetSample(long index) => samples[index % samples.Length];
    public int SampleCapacity => samples.Length;


    // ---- called by the bridge / Inspector ----

    public void SetMode(Mode value) => mode = value;
    public void SetHeater(float watts) => heaterPower = Mathf.Clamp(watts, 0f, 300f);
    public void SetLoad(float newtonMetres) => brakeTorque = Mathf.Clamp(newtonMetres, 0f, 1.2f);
    public void SetBrakeFitted(bool on) => brakeFitted = on;
    public void SetMotorRpm(float value) => motorRpm = Mathf.Clamp(value, 0f, 900f);
    public void SetBackwards(bool on) => backwards = on;
    public void SetWarmStart(bool on) => warmStart = on;
    public void SetStartRpm(float value) => startRpm = Mathf.Max(0f, value);

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.01f, 50f);
        tempoLog10 = Mathf.Log10(timeFactor);                                   // the Inspector slider follows the page
        tempo = timeFactor;
        pendingSimSeconds = 0;
    }

    [ContextMenu("Neustart")]
    public void Restart() => resetPending = true;

    // Anwerfen: a flick of the flywheel in the engine sense (engine tabs only)
    [ContextMenu("Anwerfen")]
    public void Push() {
        if (model == null || mode != Mode.Engine) return;
        model.Push(pushOmega);
        Stalled = false;
        stoppedFor = 0f;
    }


    private void ResetSimulation() {
        model = new StirlingModel();
        ApplyInputs();
        double startAngle = model.Geometry.PhaseLead;                           // piston at its top: a still position
        if (warmStart) model.SetWarm(startAngle); else model.SetAmbient(startAngle);
        if (mode == Mode.Engine && startRpm > 0f) {
            // a running start: let it settle (speed and temperatures) out of sight, then start the clocks
            model.SetVelocity(startRpm * 2 * Math.PI / 60);
            double end = settleSeconds;
            while (model.Time < end) model.Step(settleStep);
            model.Restart();
        }
        pendingSimSeconds = 0;
        displayAngle = lastDisplayAngle = lastPhysicsAngle = model.Angle;
        DisplaySlowed = false;
        lastSampleAngle = model.Angle - 2 * SampleSpacing;
        sampleCount = 0;
        strobePhase = 0;
        Stalled = false;
        stoppedFor = 0f;
        hasRun = startRpm > 0f;
        resetPending = false;
        Run++;
        AddSample(0f);
    }

    private void ApplyInputs() {
        model.Operation = mode == Mode.Driven ? StirlingModel.Mode.Driven : StirlingModel.Mode.Engine;
        model.HeaterPower = heaterPower;
        model.BrakeTorque = mode == Mode.Engine && brakeFitted ? brakeTorque : 0;
        model.MotorSpeed = (backwards ? -1 : 1) * motorRpm * 2 * Math.PI / 60;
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
        double physicsDelta = model.Angle - lastPhysicsAngle;
        lastPhysicsAngle = model.Angle;
        if (!StrobeActive) AdvanceDisplay(physicsDelta);
        else DisplaySlowed = false;
        SeenDeltaAngle = (float)physicsDelta;
        DisplayDeltaAngle = (float)(displayAngle - lastDisplayAngle);
        SeenAngularSpeed = Time.deltaTime > 0 ? (float)(model.AngularVelocity * ActualTimeFactor) : 0f;
        DetectStall(Time.deltaTime);
        ApplyPose();

        rpm = (float)model.Rpm;
        hotC = (float)(model.HotTemperature - 273.15);
        coldC = (float)(model.ColdTemperature - 273.15);
        coilC = (float)(model.CoilTemperature - 273.15);
    }


    private void Integrate(float deltaTime) {
        if (deltaTime <= 0f) return;                                            // paused
        pendingSimSeconds += deltaTime * (double)timeFactor;
        int steps = (int)(pendingSimSeconds / stepSeconds);
        float done = 1f;
        if (steps > maxStepsPerFrame) {
            done = (float)(maxStepsPerFrame * stepSeconds / pendingSimSeconds);
            steps = maxStepsPerFrame;
            pendingSimSeconds = steps * (double)stepSeconds;
        }
        factorDone = Mathf.Lerp(factorDone, done, 1f - Mathf.Exp(-deltaTime / 0.5f));
        pendingSimSeconds -= steps * (double)stepSeconds;

        // stroboscope: flashes a little slower than the shaft turns, so the engine seems to crawl forward; it only
        // shows the pose at the last flash. Below strobeMinRpm it would flicker: shown live instead.
        double turnRate = Math.Abs(model.AngularVelocity) / (2 * Math.PI);
        StrobeActive = Strobe && Math.Abs(model.Rpm) >= strobeMinRpm;
        double flashRate = StrobeActive ? Math.Max(0.5, turnRate - strobeCrawl) : 0;

        float now = Time.unscaledTime;
        for (int i = 0; i < steps; i++) {
            model.Step(stepSeconds);
            if (Math.Abs(model.Angle - lastSampleAngle) >= SampleSpacing) AddSample(now);
            if (StrobeActive) {
                strobePhase += flashRate * stepSeconds;
                if (strobePhase >= 1) {
                    strobePhase -= Math.Floor(strobePhase);
                    displayAngle = model.Angle;
                }
            }
        }
    }

    // the shown angle follows the true one, but by at most maxDegreesPerFrame (at the smoothed frame rate, so the seen
    // speed doesn't flicker with the frame time). Below that it shows the true pose again: the phase it lost while
    // slowed is caught up gradually, the shorter way round, with a part of the room left under the limit.
    private void AdvanceDisplay(double physicsDelta) {
        if (Time.unscaledDeltaTime > 0f) smoothFrame = Mathf.Lerp(smoothFrame, Time.unscaledDeltaTime, 0.05f);
        double frameLimit = maxDegreesPerFrame * Mathf.Deg2Rad * Mathf.Clamp(Time.unscaledDeltaTime / smoothFrame, 0.5f, 1.5f);
        double step = Math.Max(-frameLimit, Math.Min(frameLimit, physicsDelta));
        bool slowed = Math.Abs(physicsDelta) > frameLimit;
        double offset = model.Angle - (displayAngle + step);
        offset -= 2 * Math.PI * Math.Round(offset / (2 * Math.PI));            // −π … π
        if (!slowed) {
            double room = 0.5 * (frameLimit - Math.Abs(step));
            step += Math.Max(-room, Math.Min(room, offset));
        }
        displayAngle += step;
        // hysteresis for the page's note: slowed until the shown pose has caught up
        DisplaySlowed = slowed || (DisplaySlowed && Math.Abs(offset) > 0.05);
    }

    private void AddSample(float realTime) {
        samples[sampleCount % samples.Length] = new Sample {
            Volume = (float)model.Volume, Pressure = (float)model.Pressure, Angle = model.Angle, RealTime = realTime,
        };
        sampleCount++;
        lastSampleAngle = model.Angle;
    }

    // stalled: it had run, a load is on, and it has been nearly still for a while (the page says so)
    private void DetectStall(float deltaTime) {
        if (deltaTime <= 0f) return;
        double absRpm = Math.Abs(model.Rpm);
        if (absRpm > 60) hasRun = true;
        if (mode != Mode.Engine) { Stalled = false; return; }
        if (absRpm < 15) stoppedFor += deltaTime * timeFactor; else stoppedFor = 0f;
        if (hasRun && brakeFitted && brakeTorque > 0f && stoppedFor > 1.5f) Stalled = true;
        if (absRpm > 60) Stalled = false;
    }


    // the parts from the shown crank angle, in the engine's local space
    private void ApplyPose() {
        if (model == null) return;
        StirlingGeometry g = model.Geometry;
        double th = displayAngle;
        float yc = (float)g.CrankAxisHeight;
        if (shaft != null) shaft.localRotation = Quaternion.AngleAxis(-(float)(th * Mathf.Rad2Deg), Vector3.forward);

        if (displacer != null) displacer.localPosition = new Vector3(0f, (float)g.DisplacerBottomHeight(th), 0f);
        if (piston != null) piston.localPosition = new Vector3(0f, (float)g.PistonTopHeight(th), 0f);

        // crank pins: the displacer's at θ, the piston's at θ − α (θ = 0: pin at the top; growing towards +x)
        Vector3 Pin(double angle, double radius, float z) =>
            new Vector3((float)(radius * Math.Sin(angle)), yc + (float)(radius * Math.Cos(angle)), z);
        PlaceRod(displacerConrod, Pin(th, g.DisplacerCrank, displacerCrankZ),
                 new Vector3(0f, (float)g.DisplacerPinHeight(th), displacerCrankZ));
        PlaceRod(pistonConrod, Pin(th - g.PhaseLead, g.PistonCrank, pistonCrankZ),
                 new Vector3(0f, (float)g.PistonPinHeight(th), pistonCrankZ));

        bool driven = mode == Mode.Driven;
        if (belt != null && belt.activeSelf != driven) belt.SetActive(driven);
        if (motorRotor != null && driven) {
            motorRotor.localRotation = Quaternion.AngleAxis(-(float)(th * motorRatio * Mathf.Rad2Deg), Vector3.forward);
        }
        bool brakeOn = mode == Mode.Engine && brakeFitted;
        if (brake != null && brake.activeSelf != brakeOn) brake.SetActive(brakeOn);
        if (brakeWeight != null && brakeOn) {
            // the hanging weight's mass gives the torque: m = τ / (g · lever); drawn as a stack growing with it
            float mass = brakeTorque / (9.81f * brakeLever);                    // kg
            brakeWeight.localScale = new Vector3(1f, Mathf.Max(0.05f, mass / 0.4f), 1f);
        }
    }

    private void PlaceRod(Transform rod, Vector3 from, Vector3 to) {
        if (rod == null) return;
        Vector3 d = to - from;
        rod.localPosition = (from + to) / 2;
        rod.localRotation = Quaternion.FromToRotation(Vector3.up, d);
        rod.localScale = new Vector3(conrodDiameter, d.magnitude / 2, conrodDiameter);
    }


    // ---- per-turn readouts, as the page shows them ----

    // the last full turn, if it ended recently (else the engine stands or creeps: no cycle to report)
    public bool TryGetTurn(out StirlingModel.Turn turn) {
        turn = default;
        if (model == null || !model.HasTurn) return false;
        if (model.Time - model.LastTurnEnded > Math.Max(2.0, 3 * model.LastTurn.Duration)) return false;
        turn = model.LastTurn;
        return true;
    }
}
