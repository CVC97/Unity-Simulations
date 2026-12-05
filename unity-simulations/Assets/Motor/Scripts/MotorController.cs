using System;
using UnityEngine;


// Runs Elektromotor und Generator: the two apparatus' physics (SwingModel, MachineModel; a fixed step each), the Tempo,
// the parts' poses, which parts are fitted for the tab (commutator or slip rings, curved or flat poles, brake, drive and
// belt, lamp, the copper bridge), the stroboscope, and the samples the oscilloscope draws. Sits on the Lab object; the
// machine's axis runs along z at `axisHeight` above the origin, the swing's pivot along z above it.
//
// Time: the controller's own factor (Tempo, 0.01 … 1), not Unity's time scale, as on the Stirling-Motor. Pause goes
// through SimulationTime (Time.timeScale = 0).
//
// Display: the armature turns at most maxDegreesPerFrame (the Stirling's limit); faster, it is shown slower than it
// runs, always in the true sense. Everything drawn on it (the coil current's dots, the forces, the sparks) then reads
// the moment the shown angle stands for, from a record of the last turn per degree; the instruments stay true.
public class MotorController : MonoBehaviour {
    public enum Apparatus { Swing, Machine }

    [Header("Parts (placed by the setup)")]
    [SerializeField] private GameObject swingRoot;
    [SerializeField] private GameObject machineRoot;
    [SerializeField] private Transform pendulum;                                // the leads and the rod; turns about z at the pivot
    [SerializeField] private Renderer[] upperPole, lowerPole;                   // the swing magnet's legs (painted by the pole)
    [SerializeField] private Material northPaint, southPaint;
    [SerializeField] private Transform rotor;                                   // armature, coil, commutator, flywheel, pulley
    [SerializeField] private GameObject[] commutator, slipRings;                // the turning part and the brushes each
    [SerializeField] private GameObject curvedShoes, flatPoles;
    [SerializeField] private GameObject armatureIron, coilBoard;                // radial: the double-T armature; uniform: a board
    [SerializeField] private GameObject brake;
    [SerializeField] private Transform brakeWeight;
    [SerializeField] private float brakeLever = 0.10f;                          // m
    [SerializeField] private GameObject driveMotor, belt;
    [SerializeField] private Transform driveRotor;
    [SerializeField] private float driveRatio = 1.5f;                           // machine pulley / drive pulley
    [SerializeField] private GameObject lamp, lampCables;
    [SerializeField] private Transform lampSwitch;                              // its lever, turns about local z
    [SerializeField] private GameObject supplyCables;
    [SerializeField] private GameObject machineCables, swingCables;
    [SerializeField] private GameObject shortBridge;

    [Header("Experiment")]
    [SerializeField] private Apparatus apparatus = Apparatus.Machine;
    [SerializeField] private MotorCircuit circuit = MotorCircuit.Supply;
    [SerializeField] private MotorRings rings = MotorRings.Commutator;
    [SerializeField] private MotorField field = MotorField.Radial;
    [SerializeField] private bool switchedOn = false;                           // the supply's output
    [SerializeField, Range(0f, 12f)] private float supplyVoltage = 12f;         // V (the machine)
    [SerializeField, Range(0f, 5f)] private float supplyCurrent = 3f;           // A (the swing: the supply holds the current)
    [SerializeField] private bool reversed = false;                             // the swing's polarity
    [SerializeField] private bool magnetFlipped = false;                        // the swing's magnet: south pole above
    [SerializeField] private bool brakeFitted = false;
    [SerializeField, Range(0f, 0.3f)] private float loadTorque = 0f;            // N m
    [SerializeField] private bool driveFitted = false;
    [SerializeField] private bool driveEngaged = false;
    [SerializeField, Range(0f, 1200f)] private float driveRpm = 600f;           // the drive's set speed at the armature
    [SerializeField] private bool settle = false;                               // start running, settled out of sight
    // Tempo as a slider in the Inspector, on a log scale: −2 = 0.01×, −1 = 0.1×, 0 = real time (the page's range)
    [SerializeField, Range(-2f, 0f), Tooltip("Tempo, log10: −2 = 0.01×, −1.3 = 0.05×, −1 = 0.1×, 0 = real time")]
    private float tempoLog10 = 0f;

    [Header("Numerics")]
    [SerializeField] private int maxStepsPerFrame = 4000;
    [SerializeField] private float settleSeconds = 3f;

    [Header("Display")]
    [SerializeField] private float maxDegreesPerFrame = 36f;
    [SerializeField] private float axisHeight = 0.14f;                          // m, the machine's shaft above the origin

    [Header("Stroboscope")]
    [SerializeField] private float strobeCrawl = 0.15f;                         // rev/s the frozen armature seems to turn
    [SerializeField] private float strobeMinRpm = 90f;

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float tempo = 1f;
    [SerializeField] private float rpm, current, voltage, swingDeg;

    private SwingModel swing;
    private MachineModel machine;
    private float timeFactor = 1f;
    private bool resetPending = true;
    private double pendingSimSeconds;
    private float factorDone = 1f;
    private double strobePhase;
    private double displayAngle, lastDisplayAngle, lastPhysicsAngle;
    private float smoothFrame = 1f / 60f;

    // the oscilloscope's input: voltage and current at the apparatus' terminals, at the scope's sample interval
    public struct Sample { public double Time; public float Voltage, Current; public bool Trigger; }
    private readonly Sample[] samples = new Sample[8192];
    private long sampleCount;
    private double lastSampleTime;
    private double lastTriggerTurn;

    // the last turn, per degree of the armature's angle: what the pictures on it show when it is drawn slowed
    public struct Moment { public float CoilCurrent, TerminalCurrent, Torque; }
    private readonly Moment[] record = new Moment[360];

    public SwingModel Swing => swing;
    public MachineModel Machine => machine;
    public Apparatus SelectedApparatus => apparatus;
    public bool IsSwing => apparatus == Apparatus.Swing;
    public MotorCircuit Circuit => circuit;
    public MotorRings Rings => rings;
    public MotorField Field => field;
    public bool SwitchedOn => switchedOn;
    public float SupplyVoltage => supplyVoltage;
    public float SupplyCurrent => supplyCurrent;
    public bool Reversed => reversed;
    public bool MagnetFlipped => magnetFlipped;
    public bool BrakeFitted => brakeFitted;
    public float LoadTorque => loadTorque;
    public float DriveRpm => driveRpm;
    public bool DriveFitted => driveFitted;
    public bool DriveEngaged => driveEngaged;
    public float AxisHeight => axisHeight;
    public float TimeFactor => timeFactor;
    public float ActualTimeFactor => timeFactor * factorDone;
    public bool Lagging => factorDone < 0.95f;
    public int Run { get; private set; }
    public bool Strobe { get; set; }
    public bool StrobeActive { get; private set; }
    public bool DisplaySlowed { get; private set; }
    public double DisplayAngle => displayAngle;                                 // rad, what the armature shows
    public float SeenAngularSpeed { get; private set; }                         // rad per real second, true (sound)
    public double SampleInterval { get; set; } = 2e-4;                          // s simulated, set by the scope
    public long SampleCount => sampleCount;
    public Sample GetSample(long index) => samples[index % samples.Length];
    public int SampleCapacity => samples.Length;
    public double SimTime => IsSwing ? swing.Time : machine.Time;

    // the moment the drawn armature stands for: live, or from the record when it is drawn slowed or strobed
    public bool PictureLive => !DisplaySlowed && !StrobeActive;
    public Moment Shown {
        get {
            if (machine == null) return default;
            if (PictureLive) {
                return new Moment { CoilCurrent = (float)machine.CoilCurrent, TerminalCurrent = (float)machine.TerminalCurrent,
                                    Torque = (float)machine.ElectromagneticTorque };
            }
            return record[Degree(displayAngle)];
        }
    }

    // the terminal voltage and current (the meters, the scope)
    public float TerminalVoltage => IsSwing ? (float)swing.Voltage : (float)machine.TerminalVoltage;
    public float TerminalCurrent => IsSwing ? (float)swing.Current : (float)machine.TerminalCurrent;


    // ---- called by the bridge / Inspector ----

    public void SetApparatus(Apparatus value) => apparatus = value;
    public void SetCircuit(MotorCircuit value) => circuit = value;
    public void SetRings(MotorRings value) => rings = value;
    public void SetField(MotorField value) => field = value;
    public void SetSwitch(bool on) => switchedOn = on;
    public void SetVoltage(float volts) => supplyVoltage = Mathf.Clamp(volts, 0f, 12f);
    public void SetSupplyCurrent(float amperes) => supplyCurrent = Mathf.Clamp(amperes, 0f, 5f);
    public void SetReversed(bool on) => reversed = on;
    public void SetMagnetFlipped(bool on) => magnetFlipped = on;
    public void SetBrakeFitted(bool on) => brakeFitted = on;
    public void SetLoad(float newtonMetres) => loadTorque = Mathf.Clamp(newtonMetres, 0f, 0.3f);
    public void SetDriveFitted(bool on) => driveFitted = on;
    public void SetDriveEngaged(bool on) => driveEngaged = on;
    public void SetDriveRpm(float value) => driveRpm = Mathf.Clamp(value, 0f, 1200f);
    public void SetSettle(bool on) => settle = on;

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.005f, 2f);
        tempoLog10 = Mathf.Log10(timeFactor);
        tempo = timeFactor;
        pendingSimSeconds = 0;
    }

    [ContextMenu("Neustart")]
    public void Restart() => resetPending = true;

    // Anstoßen: a push of the swing out of the magnet
    [ContextMenu("Anstoßen")]
    public void Push() {
        if (swing != null && IsSwing) swing.Push();
    }

    [ContextMenu("Einschalten")] private void SwitchOn() => switchedOn = true;
    [ContextMenu("Ausschalten")] private void SwitchOff() => switchedOn = false;


    private void ResetSimulation() {
        swing = new SwingModel();
        swing.Reset();
        machine = new MachineModel();
        ApplyInputs();
        machine.Reset(Math.PI / 2);                                             // the coil's sides under the poles: it starts
        if (!IsSwing && settle) {
            double end = settleSeconds;
            while (machine.Time < end) machine.Step(machine.Parameters.Step);
            machine.RestartClock();
        }
        pendingSimSeconds = 0;
        displayAngle = lastDisplayAngle = lastPhysicsAngle = machine.Angle;
        DisplaySlowed = false;
        sampleCount = 0;
        lastSampleTime = double.NegativeInfinity;
        lastTriggerTurn = Math.Floor(machine.Angle / (2 * Math.PI));
        strobePhase = 0;
        Array.Clear(record, 0, record.Length);
        resetPending = false;
        Run++;
        AddSample();
    }

    private void ApplyInputs() {
        swing.Circuit = circuit == MotorCircuit.Lamp ? MotorCircuit.Open : circuit;
        swing.SupplyOn = switchedOn;
        swing.SupplyCurrent = supplyCurrent;
        swing.Reversed = reversed;
        swing.MagnetFlipped = magnetFlipped;

        machine.Circuit = circuit == MotorCircuit.Short ? MotorCircuit.Open : circuit;
        machine.SupplyOn = switchedOn;
        machine.SupplyVoltage = supplyVoltage;
        machine.Rings = rings;
        machine.FieldShape = field;
        machine.LoadTorque = brakeFitted ? loadTorque : 0;
        machine.DriveEngaged = driveFitted && driveEngaged;
        machine.DriveSpeed = driveRpm * Math.PI / 30;
    }


    void Start() {
        if (resetPending) ResetSimulation();
        ApplyPose();
    }

    void OnValidate() {
        float factor = Mathf.Pow(10f, tempoLog10);
        if (!Mathf.Approximately(factor, timeFactor)) SetTimeFactor(factor);
        if (Application.isPlaying && machine != null) ApplyInputs();
    }


    void Update() {
        if (resetPending) ResetSimulation();
        ApplyInputs();
        lastDisplayAngle = displayAngle;
        Integrate(Time.deltaTime);
        double physicsDelta = machine.Angle - lastPhysicsAngle;
        lastPhysicsAngle = machine.Angle;
        if (!StrobeActive) AdvanceDisplay(physicsDelta);
        else DisplaySlowed = false;
        SeenAngularSpeed = Time.deltaTime > 0 && !IsSwing ? (float)(machine.AngularVelocity * ActualTimeFactor) : 0f;
        ApplyPose();

        rpm = (float)machine.Rpm;
        current = TerminalCurrent;
        voltage = TerminalVoltage;
        swingDeg = (float)(swing.Angle * Mathf.Rad2Deg);
    }


    private void Integrate(float deltaTime) {
        if (deltaTime <= 0f) return;                                            // paused
        double h = IsSwing ? swing.Parameters.Step : machine.Parameters.Step;
        pendingSimSeconds += deltaTime * (double)timeFactor;
        int steps = (int)(pendingSimSeconds / h);
        float done = 1f;
        if (steps > maxStepsPerFrame) {
            done = (float)(maxStepsPerFrame * h / pendingSimSeconds);
            steps = maxStepsPerFrame;
            pendingSimSeconds = steps * h;
        }
        factorDone = Mathf.Lerp(factorDone, done, 1f - Mathf.Exp(-deltaTime / 0.5f));
        pendingSimSeconds -= steps * h;

        if (IsSwing) {
            StrobeActive = false;
            for (int i = 0; i < steps; i++) {
                double before = swing.Angle;
                swing.Step(h);
                bool trigger = before < 0 && swing.Angle >= 0;                  // through the middle, into the magnet
                if (trigger || swing.Time - lastSampleTime >= SampleInterval) AddSample(trigger);
            }
            return;
        }

        // stroboscope: flashes a little slower than the armature turns, which seems to crawl; it shows the pose at the
        // last flash. Below strobeMinRpm it would flicker: shown live instead
        double turnRate = Math.Abs(machine.AngularVelocity) / (2 * Math.PI);
        StrobeActive = Strobe && Math.Abs(machine.Rpm) >= strobeMinRpm;
        double flashRate = StrobeActive ? Math.Max(0.5, turnRate - strobeCrawl) : 0;
        for (int i = 0; i < steps; i++) {
            machine.Step(h);
            int deg = Degree(machine.Angle);
            record[deg] = new Moment { CoilCurrent = (float)machine.CoilCurrent, TerminalCurrent = (float)machine.TerminalCurrent,
                                       Torque = (float)machine.ElectromagneticTorque };
            double turn = Math.Floor(machine.Angle / (2 * Math.PI));
            bool trigger = turn != lastTriggerTurn;                             // a new turn (φ through 0)
            lastTriggerTurn = turn;
            if (trigger || machine.Time - lastSampleTime >= SampleInterval) AddSample(trigger);
            if (StrobeActive) {
                strobePhase += flashRate * h;
                if (strobePhase >= 1) {
                    strobePhase -= Math.Floor(strobePhase);
                    displayAngle = machine.Angle;
                }
            }
        }
    }

    private static int Degree(double angle) {
        double deg = angle * 180 / Math.PI;
        deg -= 360 * Math.Floor(deg / 360);
        return Math.Min(359, (int)deg);
    }

    // the Stirling-Motor's: the shown angle follows the true one by at most maxDegreesPerFrame (at the smoothed frame
    // rate); below that it catches the lost phase up gradually, the shorter way round
    private void AdvanceDisplay(double physicsDelta) {
        if (Time.unscaledDeltaTime > 0f) smoothFrame = Mathf.Lerp(smoothFrame, Time.unscaledDeltaTime, 0.05f);
        double frameLimit = maxDegreesPerFrame * Mathf.Deg2Rad * Mathf.Clamp(Time.unscaledDeltaTime / smoothFrame, 0.5f, 1.5f);
        double step = Math.Max(-frameLimit, Math.Min(frameLimit, physicsDelta));
        bool slowed = Math.Abs(physicsDelta) > frameLimit;
        double offset = machine.Angle - (displayAngle + step);
        offset -= 2 * Math.PI * Math.Round(offset / (2 * Math.PI));
        if (!slowed) {
            double room = 0.5 * (frameLimit - Math.Abs(step));
            step += Math.Max(-room, Math.Min(room, offset));
        }
        displayAngle += step;
        DisplaySlowed = slowed || (DisplaySlowed && Math.Abs(offset) > 0.05);
    }

    private void AddSample(bool trigger = false) {
        samples[sampleCount % samples.Length] = new Sample {
            Time = SimTime, Voltage = TerminalVoltage, Current = TerminalCurrent, Trigger = trigger,
        };
        sampleCount++;
        lastSampleTime = SimTime;
    }


    // ---- poses and what is fitted ----

    private void ApplyPose() {
        if (machine == null) return;
        bool isMachine = !IsSwing;
        SetActive(swingRoot, !isMachine);
        SetActive(machineRoot, isMachine);
        SetActive(swingCables, !isMachine);
        SetActive(machineCables, isMachine);
        SetActive(shortBridge, !isMachine && circuit == MotorCircuit.Short);
        SetActive(supplyCables, circuit == MotorCircuit.Supply);
        bool lampFitted = isMachine && (circuit == MotorCircuit.Lamp || (circuit == MotorCircuit.Open && driveFitted));
        SetActive(lamp, lampFitted);
        SetActive(lampCables, lampFitted);
        if (lampSwitch != null) lampSwitch.localRotation = Quaternion.AngleAxis(circuit == MotorCircuit.Lamp ? -28f : 28f, Vector3.forward);

        if (!isMachine) {
            if (pendulum != null) pendulum.localRotation = Quaternion.AngleAxis((float)(swing.Angle * Mathf.Rad2Deg), Vector3.forward);
            Paint(upperPole, magnetFlipped ? southPaint : northPaint);
            Paint(lowerPole, magnetFlipped ? northPaint : southPaint);
            return;
        }

        float deg = (float)(displayAngle * Mathf.Rad2Deg);
        if (rotor != null) rotor.localRotation = Quaternion.AngleAxis(deg, Vector3.forward);
        SetActive(commutator, rings == MotorRings.Commutator);
        SetActive(slipRings, rings == MotorRings.SlipRings);
        bool radial = field == MotorField.Radial;
        SetActive(curvedShoes, radial);
        SetActive(flatPoles, !radial);
        SetActive(armatureIron, radial);
        SetActive(coilBoard, !radial);
        SetActive(brake, brakeFitted);
        if (brakeWeight != null && brakeFitted) {
            // the hanging weight's mass gives the torque, m = T / (g · lever), drawn as a stack growing with it
            float mass = loadTorque / (9.81f * brakeLever);                     // kg
            brakeWeight.localScale = new Vector3(1f, Mathf.Max(0.04f, mass / 0.3f), 1f);
        }
        SetActive(driveMotor, driveFitted);
        SetActive(belt, driveFitted && driveEngaged);
        if (driveRotor != null && driveFitted && driveEngaged) {
            driveRotor.localRotation = Quaternion.AngleAxis(deg * driveRatio, Vector3.forward);
        }
    }

    private static void Paint(Renderer[] parts, Material material) {
        if (parts == null || material == null) return;
        foreach (Renderer r in parts) if (r != null && r.sharedMaterial != material) r.sharedMaterial = material;
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }

    private static void SetActive(GameObject[] parts, bool on) {
        if (parts == null) return;
        foreach (GameObject go in parts) SetActive(go, on);
    }


    // ---- for the pictures ----

    // the coil's sides in the armature's local frame: side 1 at the top at φ = 0 (+y), side 2 opposite; the positive coil
    // current runs along +z in side 1 (away from the front), back along −z in side 2
    public float CoilRadius => (float)machine.Parameters.CoilRadius;
    public float CoilLength => (float)machine.Parameters.CoilLength;

    // the field at a point of the machine's cross-section (x, y from the axis, m), T: radial in the gap, or uniform
    public Vector2 FieldAt(Vector2 p) {
        MachineParameters mp = machine.Parameters;
        if (field == MotorField.Uniform) return new Vector2((float)mp.Field, 0f);
        float theta = Mathf.Atan2(p.y, p.x);
        float b = (float)(mp.Field * MachineModel.RadialProfile(theta, mp.PoleGapHalfDeg * Math.PI / 180));
        return new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * b;
    }
}
