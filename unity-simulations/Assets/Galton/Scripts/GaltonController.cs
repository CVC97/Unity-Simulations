using System;
using System.Collections.Generic;
using UnityEngine;


// Runs the Galton-Brett: the machine (GaltonMachine: the hopper, the gate, the balls, the tally), the Tempo, the
// board's turn-over (Neustart) and, in the collision model, its tilt. Sits on the Board object, whose origin is the
// axle; the board's coordinates (GaltonGeometry, metres) are this object's local x and y, the balls in z = 0.
//
// Time: the controller's own factor (Tempo, 0.05 … 10), not Unity's time scale, as on the Stirling-Motor: every frame
// advances the machine by Time.deltaTime × factor. Pause goes through SimulationTime (Time.timeScale = 0), which also
// halts a turn-over.
//
// A new run (other rows, probability, number of balls, model, tilt; or Neustart) turns the board over in its plane, as
// one resets a real board (galton_plan.md §3): half a turn, the balls run back into the hopper (an animation), the other
// half. Settings changed while the board is empty apply at once.
public class GaltonController : MonoBehaviour {
    [Header("Parts (placed by the setup)")]
    [SerializeField] private GaltonBoardView boardView;

    [Header("Experiment")]
    [SerializeField, Range(4, 32)] private int rows = 16;
    [SerializeField, Range(0.05f, 0.95f)] private float probability = 0.5f;
    [SerializeField] private int balls = 1800;
    [SerializeField, Range(1f, 100f)] private float rate = 30f;
    [SerializeField] private bool sampleMode = false;
    [SerializeField, Range(5, 100)] private int sampleSize = 20;
    [SerializeField] private GaltonModelKind model = GaltonModelKind.Bernoulli;
    [SerializeField, Range(-3f, 3f)] private float tiltDeg = 0f;
    [SerializeField] private bool gateAtStart = true;
    // Tempo as a slider in the Inspector, on a log scale: −1.3 = 0.05×, 0 = real time, 1 = 10×
    [SerializeField, Range(-1.3f, 1f), Tooltip("Tempo, log10: −1.3 = 0.05×, −1 = 0.1×, 0 = real time, 0.7 = 5×, 1 = 10×")]
    private float tempoLog10 = 0f;

    [Header("Numerics")]
    [SerializeField] private float maxSimSecondsPerFrame = 0.25f;               // beyond: lagging

    [Header("Turn-over")]
    [SerializeField] private float halfTurnSeconds = 0.8f;
    [SerializeField] private float runBackSeconds = 1.1f;

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float tempo = 1f;
    [SerializeField] private int landed, inFlight;

    private GaltonMachine machine;
    private GaltonSettings pending;                                             // the next run's settings
    private bool resetPending = true;
    private bool gateOpen;
    private float timeFactor = 1f;
    private float factorDone = 1f;
    private ulong seed = 1;
    private readonly List<GaltonEvent> frameEvents = new List<GaltonEvent>();

    // the turn-over
    public enum FlipStage { None, TurnDown, RunBack, TurnUp }
    private FlipStage flip = FlipStage.None;
    private float flipClock;
    private readonly List<Vector2> runFrom = new List<Vector2>();               // the balls on the board when it is upside down
    private int runBackHopperStart;                                             // hopper slot of the first running ball

    public GaltonMachine Machine => machine;
    public GaltonBoard Board => machine?.Board;
    public FlipStage Flip => flip;
    public bool Flipping => flip != FlipStage.None;
    public float FlipProgress => flipClock / runBackSeconds;                    // in RunBack: 0 … 1
    public IReadOnlyList<Vector2> RunFrom => runFrom;
    public int RunBackHopperStart => runBackHopperStart;
    public float TimeFactor => timeFactor;
    public float ActualTimeFactor => timeFactor * factorDone;
    public bool Lagging => factorDone < 0.95f;
    public bool GateOpen => machine != null && machine.GateOpen;
    public int Run { get; private set; }
    public float TiltDeg => model == GaltonModelKind.Collisions ? tiltDeg : 0f;
    public bool FollowPath { get; set; }
    // the pin contacts and landings of this frame (sound, the red ball's pins); refilled every frame
    public IReadOnlyList<GaltonEvent> FrameEvents => frameEvents;
    public int MaxBalls => GaltonBoard.MaxBalls(rows, model == GaltonModelKind.Bernoulli ? probability : 0.5);


    // ---- called by the bridge / Inspector ----

    public void SetRows(int value) { rows = Mathf.Clamp(value, GaltonGeometry.MinRows, GaltonGeometry.MaxRows); NewRun(); }
    public void SetProbability(float p) { probability = Mathf.Clamp(p, 0.05f, 0.95f); NewRun(); }
    public void SetBalls(int value) { balls = Mathf.Max(1, value); NewRun(); }
    public void SetSampleSize(int value) { sampleSize = Mathf.Clamp(value, 1, 200); NewRun(); }
    public void SetTilt(float deg) { tiltDeg = Mathf.Clamp(deg, -3f, 3f); NewRun(); }
    public void SetRate(float value) {
        rate = Mathf.Clamp(value, 0.5f, 200f);
        machine?.SetRate(rate);
    }

    // a preset: everything at once, then one fresh start (no turn-over)
    public void Configure(int rowsValue, float p, int ballsValue, float rateValue, bool samples, int size, GaltonModelKind kind,
                          float tilt, bool gate) {
        rows = Mathf.Clamp(rowsValue, GaltonGeometry.MinRows, GaltonGeometry.MaxRows);
        probability = Mathf.Clamp(p, 0.05f, 0.95f);
        balls = Mathf.Max(1, ballsValue);
        rate = Mathf.Clamp(rateValue, 0.5f, 200f);
        sampleMode = samples;
        sampleSize = Mathf.Clamp(size, 1, 200);
        model = kind;
        tiltDeg = Mathf.Clamp(tilt, -3f, 3f);
        gateAtStart = gate;
        flip = FlipStage.None;
        resetPending = true;
    }

    // Loslassen / Anhalten
    public void SetGate(bool open) {
        gateOpen = open;
        if (!Flipping) machine?.SetGate(open);
    }

    [ContextMenu("Loslassen")] private void OpenGate() => SetGate(true);
    [ContextMenu("Anhalten")] private void CloseGate() => SetGate(false);

    // Eine Kugel (Stichprobe: eine Stichprobe)
    [ContextMenu("Eine Kugel")]
    public void DropOne() {
        if (!Flipping) machine?.DropOne();
    }

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.01f, 20f);
        tempoLog10 = Mathf.Log10(timeFactor);
        tempo = timeFactor;
    }

    // Neustart: the board turns over (at once if nothing has been released)
    [ContextMenu("Neustart")]
    public void Restart() => NewRun();


    private GaltonSettings CurrentSettings() => new GaltonSettings {
        Rows = rows, P = probability, Balls = Mathf.Min(balls, MaxBalls), Rate = rate, SampleMode = sampleMode, SampleSize = sampleSize,
        Model = model, TiltDeg = tiltDeg, Seed = seed++,
    };

    private void NewRun() {
        pending = CurrentSettings();
        bool empty = machine == null || (machine.Released == 0 && machine.Beads.Count == 0);
        if (empty && !Flipping) {
            resetPending = true;
            return;
        }
        if (!Flipping) StartFlip();
    }

    private void ResetNow() {
        machine = new GaltonMachine(pending ?? CurrentSettings());
        pending = null;
        resetPending = false;
        factorDone = 1f;
        Run++;
        gateOpen = gateAtStart;
        machine.SetRate(rate);
        machine.SetGate(gateOpen);
        boardView.Build(machine);
    }


    void Start() {
        SetTimeFactor(Mathf.Pow(10f, tempoLog10));
        if (resetPending) ResetNow();
        ApplyPose();
    }

    void OnValidate() {
        float factor = Mathf.Pow(10f, tempoLog10);
        if (Application.isPlaying && !Mathf.Approximately(factor, timeFactor)) SetTimeFactor(factor);
    }


    void Update() {
        frameEvents.Clear();
        if (resetPending) ResetNow();
        machine.FollowPath = FollowPath;

        if (Flipping) {
            AdvanceFlip(Time.deltaTime);
        } else if (Time.deltaTime > 0f) {
            float wanted = Time.deltaTime * timeFactor;
            float done = Mathf.Min(wanted, maxSimSecondsPerFrame);
            machine.Advance(done);
            factorDone = Mathf.Lerp(factorDone, done / wanted, 1f - Mathf.Exp(-Time.deltaTime / 0.5f));
            frameEvents.AddRange(machine.Events);
            machine.Events.Clear();
        }
        ApplyPose();
        landed = machine.Landed;
        inFlight = machine.InFlight;
    }


    // ---- the turn-over ----

    private void StartFlip() {
        flip = FlipStage.TurnDown;
        flipClock = 0f;
        machine.SetGate(false);
    }

    private void AdvanceFlip(float dt) {
        flipClock += dt;
        switch (flip) {
            case FlipStage.TurnDown:
                if (flipClock >= halfTurnSeconds) {
                    // upside down: what lies on the board will run back into the new run's hopper
                    runFrom.Clear();
                    double t = machine.Time;
                    var visible = new List<(int order, Vector2 at)>();
                    foreach (GaltonBall b in machine.Piled) visible.Add((b.Bin * 1000 + b.Layer, ToVector(b.PositionAt(t))));
                    foreach (GaltonBall b in machine.Active) visible.Add((-1, ToVector(b.PositionAt(t))));
                    foreach (GaltonBall b in machine.Draining) visible.Add((-1, ToVector(b.PositionAt(t))));
                    visible.Sort((a, b) => a.order.CompareTo(b.order));
                    foreach (var v in visible) runFrom.Add(v.at);
                    int hopperBefore = machine.Remaining;
                    machine = new GaltonMachine(pending ?? CurrentSettings());
                    pending = null;
                    Run++;
                    boardView.Build(machine);
                    // the hopper's own balls stay in its lowest places, the running ones fill the places above
                    runBackHopperStart = Mathf.Min(hopperBefore, machine.Remaining);
                    int room = Mathf.Max(0, machine.Remaining - runBackHopperStart);
                    if (runFrom.Count > room) runFrom.RemoveRange(room, runFrom.Count - room);
                    flip = FlipStage.RunBack;
                    flipClock = 0f;
                }
                break;
            case FlipStage.RunBack:
                if (flipClock >= runBackSeconds) {
                    flip = FlipStage.TurnUp;
                    flipClock = 0f;
                }
                break;
            case FlipStage.TurnUp:
                if (flipClock >= halfTurnSeconds) {
                    flip = FlipStage.None;
                    flipClock = 0f;
                    runFrom.Clear();
                    machine.SetRate(rate);
                    gateOpen = gateAtStart || gateOpen;
                    machine.SetGate(gateOpen);
                    if (pending != null) {                                          // changed again meanwhile
                        if (machine.Released == 0) ResetNow(); else StartFlip();
                    }
                }
                break;
        }
    }

    private float FlipAngle() {
        float half = Mathf.Max(1e-3f, halfTurnSeconds);
        switch (flip) {
            case FlipStage.TurnDown: return 180f * Ease(flipClock / half);
            case FlipStage.RunBack: return 180f;
            case FlipStage.TurnUp: return 180f + 180f * Ease(flipClock / half);
            default: return 0f;
        }
    }

    private static float Ease(float u) {
        u = Mathf.Clamp01(u);
        return u * u * (3 - 2 * u);
    }

    private void ApplyPose() {
        transform.localRotation = Quaternion.AngleAxis(FlipAngle() + TiltDeg, Vector3.forward);
    }


    // ---- for the displays ----

    public static Vector2 ToVector(Vec2d v) => new Vector2((float)v.X, (float)v.Y);

    // a point of the board's plane (z = 0) in the world
    public Vector3 World(Vec2d p, float z = 0f) => transform.TransformPoint(new Vector3((float)p.X, (float)p.Y, z));
}
