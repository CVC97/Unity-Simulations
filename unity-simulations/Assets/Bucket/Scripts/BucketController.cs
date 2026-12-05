using System;
using UnityEngine;


// Runs Newton's bucket: the physics (BucketModel, a fixed step), the Tempo, the frame of reference, the poses of the
// turning parts and the float, and the liquid mirror's lamp and screen. Sits on the Room object, the root of
// everything but the camera: the apparatus' axis is the world's y axis, the liquid's bottom at `liquidBottom`.
//
// Time: the controller's own factor (Tempo, 0.25 … 20), not Unity's time scale, as on the Stirling-Motor: every frame
// integrates Time.deltaTime × factor of simulated time in fixed steps. The spin-up takes minutes, as in the hall, so
// the tabs start faster than real time. Pause goes through SimulationTime (Time.timeScale = 0).
//
// Frames (the Foucault-Pendel's pattern): in the lab's frame the room stands and the bucket turns; in the bucket's
// frame the room turns the other way round the standing bucket (its angle is the Room object's rotation, the camera
// stays). Switching back freezes the room where it is: still a correct lab view, from another side.
//
// Display: the parts turn at most maxDegreesPerFrame in the shown frame (the Stirling's limit: faster, the frames only
// sample the motion and the turntable's six bolts would seem to turn backwards). All shown angles (turntable, float,
// flakes, dye, room) then advance by the same slowed time, so the picture stays consistent; physics and readouts stay
// true, the page says "Bild verlangsamt".
public class BucketController : MonoBehaviour {
    public enum Frame { Lab, Bucket }

    [Header("Parts (placed by the setup)")]
    [SerializeField] private Transform turntable;                               // turntable, glass, ruler: turn with the bucket
    [SerializeField] private Transform motorRotor;                              // the motor's pulley
    [SerializeField] private float motorRatio = 2.2f;                           // turntable pulley / motor pulley
    [SerializeField] private Transform floatBody;                               // the float at the centre
    [SerializeField] private float floatDraft = 0.002f;                         // m of the float under the surface
    [SerializeField] private float liquidBottom = 0.158f;                       // m, y of the liquid's bottom
    [SerializeField] private GameObject mirrorKit;                              // the lamp above, its light, the screen's stand
    [SerializeField] private Transform screen;                                  // the frosted screen (its centre); moved in y
    [SerializeField] private Transform screenHolder;                            // the rod from the arm down to the screen
    [SerializeField] private float armHeight = 0.56f;                           // m, y of the stand's arm
    [SerializeField] private float screenRadius = 0.012f;
    [SerializeField] private Light keyLight;
    [SerializeField] private float keyShareWithLamp = 0.35f;                    // the side spot dimmed in the mirror tab

    [Header("Experiment")]
    [SerializeField, Range(0f, 180f)] private float rpm = 90f;
    [SerializeField] private bool running = false;                              // the motor drives (Anlaufen) or brakes (Anhalten)
    [SerializeField] private bool startRunning = false;                         // the preset's: running at the start
    [SerializeField] private bool startSettled = false;                         // … and liquid already turning with it
    [SerializeField] private Frame frame = Frame.Lab;
    [SerializeField] private bool mirror = false;
    [SerializeField, Range(0.04f, 0.38f)] private float screenHeight = 0.30f;   // m above the liquid's bottom
    // Tempo as a slider in the Inspector, on a log scale: −0.6 = 0.25×, 0 = real time, 1.3 = 20× (the page's range)
    [SerializeField, Range(-0.6f, 1.3f), Tooltip("Tempo, log10: −0.6 = 0.25×, 0 = real time, 0.7 = 5×, 1 = 10×, 1.3 = 20×")]
    private float tempoLog10 = 0f;

    [Header("Numerics")]
    [SerializeField] private float stepSeconds = 0.02f;
    [SerializeField] private int maxStepsPerFrame = 2000;

    [Header("Display")]
    [SerializeField] private float maxDegreesPerFrame = 24f;                    // the turntable's bolts are 60° apart

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float tempo = 1f;
    [SerializeField] private float bucketRpm, centreRpm, rimDropMm;

    private BucketModel model;
    private float timeFactor = 1f;
    private bool resetPending = true;
    private double pendingSimSeconds;
    private float factorDone = 1f;
    private float smoothFrame = 1f / 60f;
    private double roomAngle, shownBucketAngle, shownFloatAngle;
    private float keyBaseIntensity = -1f;

    public BucketModel Model => model;
    public BucketParameters Parameters => model?.Parameters ?? new BucketParameters();
    public float Rpm => rpm;
    public bool Running => running;
    public Frame SelectedFrame => frame;
    public bool Mirror => mirror;
    public float LiquidBottom => liquidBottom;
    public float ScreenRadius => screenRadius;
    // the screen's height above the liquid's bottom, kept 4 mm above the surface under it
    public float ScreenHeight => model == null ? screenHeight : Mathf.Max(screenHeight, (float)model.HeightAt(screenRadius) + 0.004f);
    public float TimeFactor => timeFactor;
    public float ActualTimeFactor => timeFactor * factorDone;
    public bool Lagging => factorDone < 0.95f;
    public int Run { get; private set; }
    public int DyeGeneration { get; private set; }                              // + 1: a fresh dye line (each Anlaufen / Anhalten)
    public float SimDeltaTime { get; private set; }                             // s simulated this frame
    public float DisplayDeltaTime { get; private set; }                         // s shown this frame (≤ SimDeltaTime)
    public bool DisplaySlowed { get; private set; }
    public double RoomAngle => roomAngle;                                       // rad, counter-clockwise from above


    // ---- called by the bridge / Inspector ----

    public void SetRpm(float value) => rpm = Mathf.Clamp(value, 0f, 180f);
    public void SetFrame(Frame value) => frame = value;
    public void SetMirror(bool on) => mirror = on;
    public void SetScreenHeight(float metres) => screenHeight = Mathf.Clamp(metres, 0.04f, 0.38f);
    public void SetStart(bool runningAtStart, bool settled) {
        startRunning = runningAtStart;
        startSettled = settled;
    }

    // Anlaufen (on) / Anhalten (off): the motor drives the bucket to the set rate or brakes it to a stop
    public void SetRunning(bool on) {
        if (on == running) return;
        running = on;
        DyeGeneration++;
    }

    [ContextMenu("Anlaufen")] private void StartBucket() => SetRunning(true);
    [ContextMenu("Anhalten")] private void StopBucket() => SetRunning(false);

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.1f, 50f);
        tempoLog10 = Mathf.Log10(timeFactor);
        tempo = timeFactor;
        pendingSimSeconds = 0;
    }

    [ContextMenu("Neustart")]
    public void Restart() => resetPending = true;


    private void ResetSimulation() {
        model = new BucketModel();
        running = startRunning;
        double w = rpm * Math.PI / 30;
        if (running && startSettled) model.SetRigid(w); else model.SetRest();
        model.CommandRate = running ? w : 0;
        pendingSimSeconds = 0;
        roomAngle = shownBucketAngle = shownFloatAngle = 0;
        DisplaySlowed = false;
        resetPending = false;
        Run++;
        DyeGeneration++;
    }


    void Start() {
        if (resetPending) ResetSimulation();
        ApplyPose();
    }

    void OnValidate() {
        float factor = Mathf.Pow(10f, tempoLog10);
        if (!Mathf.Approximately(factor, timeFactor)) SetTimeFactor(factor);
    }


    void Update() {
        if (resetPending) ResetSimulation();
        model.CommandRate = running ? rpm * Math.PI / 30 : 0;
        double before = model.Time;
        Integrate(Time.deltaTime);
        SimDeltaTime = (float)(model.Time - before);
        AdvanceDisplay(SimDeltaTime);
        ApplyPose();

        bucketRpm = (float)(model.BucketRate * 30 / Math.PI);
        centreRpm = (float)(model.CentreRate * 30 / Math.PI);
        rimDropMm = (float)(1000 * (model.RimHeight - model.CentreHeight));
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
        for (int i = 0; i < steps; i++) model.Step(stepSeconds);
    }

    // the shown time: the simulated one, or less if the fastest shown rotation would pass the frame limit (at the
    // smoothed frame rate, so the seen speed doesn't flicker with the frame time)
    private void AdvanceDisplay(float simDelta) {
        if (Time.unscaledDeltaTime > 0f) smoothFrame = Mathf.Lerp(smoothFrame, Time.unscaledDeltaTime, 0.05f);
        double limit = maxDegreesPerFrame * Mathf.Deg2Rad * Mathf.Clamp(Time.unscaledDeltaTime / smoothFrame, 0.5f, 1.5f);
        double fastest = frame == Frame.Bucket
            ? Math.Max(Math.Abs(model.BucketRate), model.MaxRelativeRate)       // the room turns, and the liquid in the bucket
            : model.MaxRate;
        double shown = simDelta;
        if (fastest * simDelta > limit) shown = limit / fastest;
        DisplayDeltaTime = (float)shown;
        if (simDelta > 0f) DisplaySlowed = shown < 0.98 * simDelta;

        shownBucketAngle += model.BucketRate * shown;
        shownFloatAngle += model.FloatRate * shown;
        if (frame == Frame.Bucket) roomAngle -= model.BucketRate * shown;
    }


    private void ApplyPose() {
        if (model == null) return;
        transform.localRotation = Quaternion.AngleAxis(-(float)(roomAngle * Mathf.Rad2Deg), Vector3.up);
        if (turntable != null) turntable.localRotation = Quaternion.AngleAxis(-(float)(shownBucketAngle * Mathf.Rad2Deg), Vector3.up);
        if (motorRotor != null) motorRotor.localRotation = Quaternion.AngleAxis(-(float)(shownBucketAngle * motorRatio * Mathf.Rad2Deg), Vector3.up);
        if (floatBody != null) {
            floatBody.localPosition = new Vector3(0f, liquidBottom + (float)model.CentreHeight - floatDraft, 0f);
            floatBody.localRotation = Quaternion.AngleAxis(-(float)(shownFloatAngle * Mathf.Rad2Deg), Vector3.up);
        }

        if (mirrorKit != null && mirrorKit.activeSelf != mirror) mirrorKit.SetActive(mirror);
        if (mirror && screen != null) {
            float y = liquidBottom + ScreenHeight;
            screen.localPosition = new Vector3(0f, y, 0f);
            if (screenHolder != null) {
                screenHolder.localPosition = new Vector3(0f, (y + armHeight) / 2, 0f);
                screenHolder.localScale = new Vector3(screenHolder.localScale.x, Mathf.Max(0.001f, (armHeight - y) / 2), screenHolder.localScale.z);
            }
        }
        if (keyLight != null) {
            if (keyBaseIntensity < 0f) keyBaseIntensity = keyLight.intensity;
            keyLight.intensity = keyBaseIntensity * (mirror ? keyShareWithLamp : 1f);
        }
    }


    // ---- helpers for the displays ----

    // the plane facing the camera through the axis: its horizontal direction to the right as seen, and towards the camera
    public static void FacingPlane(Camera cam, out Vector3 right, out Vector3 towards) {
        Vector3 forward = cam != null ? cam.transform.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-8f) forward = cam != null ? cam.transform.up : Vector3.forward;   // looking straight down
        forward.y = 0f;
        forward.Normalize();
        right = Vector3.Cross(Vector3.up, forward);
        towards = -forward;
    }

    // the liquid's surface in world space at the signed distance x from the axis along a horizontal direction
    public Vector3 SurfacePoint(Vector3 direction, float x) =>
        new Vector3(0f, liquidBottom + (float)model.HeightAt(x), 0f) + direction * x;
}
