using UnityEngine;


// Runs the Kugelstoßpendel: the row (CradleModel), the Zeitlupe beim Stoß (SlowMotion), the Tempo, lifting and
// releasing, and the pose of the balls on the screen. Sits on the Cradle object; the physics' plane (x along the row, y
// up, the pivot line at y = 0) is this object's local x-y plane shifted up by `pivotHeight`.
//
// Time: the controller's own factor, Tempo × Zeitlupe, never Unity's time scale (cradle_plan.md §3, design notes §10);
// every frame advances the model by Time.deltaTime × Tempo of real time, which the Zeitlupe turns into simulated time
// step by step. Pause goes through SimulationTime (Time.timeScale = 0). The snow's particle systems run at the same
// factor, so in the Zeitlupe they stand still in the air (plan §4.4).
//
// Lifting is drawn: a change of the balls, the angle or the material, and Neustart, lift the balls to their release
// pose over `liftSeconds` of real time (a held row); Loslassen releases it.
public class CradleController : MonoBehaviour {
    [Header("Parts (placed by the setup)")]
    [SerializeField] private Transform[] pivots;                                // 7: a ball's suspension, turned about local z by θ
    [SerializeField] private MeshRenderer[] balls;                              // 7: the ball under each
    [SerializeField] private Material steel, aluminium, carbide, lead;
    [SerializeField] private ParticleSystem[] snow;
    [SerializeField] private Transform leftArc, rightArc;                       // the scale arcs, centred on the outer hooks
    [SerializeField] private float pivotHeight = 0.53f;                         // m above this object

    [Header("Experiment")]
    [SerializeField, Range(2, 7)] private int ballCount = 5;
    [SerializeField, Range(0, 6)] private int liftLeft = 1;
    [SerializeField, Range(0, 6)] private int liftRight = 0;
    [SerializeField, Range(10f, 45f)] private float angleDeg = 30f;
    [SerializeField] private bool gaps = false;
    [SerializeField] private float gapMm = 1f;
    [SerializeField] private CradleMaterialKind oddMaterial = CradleMaterialKind.Steel;
    [SerializeField] private bool oddMiddle = false;
    [SerializeField] private bool slowMotion = false;
    // Tempo as a slider in the Inspector, on a log scale: −1.3 = 0.05×, 0 = real time, 1 = 10×
    [SerializeField, Range(-1.3f, 1f), Tooltip("Tempo, log10: −1.3 = 0.05×, 0 = real time, 1 = 10×")]
    private float tempoLog10 = 0f;

    [Header("Numerics")]
    [SerializeField] private int maxStepsPerFrame = 12000;                      // beyond: lagging ("Bild verlangsamt")
    [SerializeField] private float liftSeconds = 0.8f;

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float tempo = 1f;
    [SerializeField] private float zeitlupe = 1f;
    [SerializeField] private int impacts;

    private CradleModel model;
    private readonly SlowMotion slow = new SlowMotion();
    private bool held = true;
    private double[] liftFrom, liftTo;
    private float liftClock;
    private bool rebuild = true;
    private float factorDone = 1f;
    private float timeFactor = 1f;

    public CradleModel Model => model;
    public SlowMotion Slow => slow;
    public int Run { get; private set; }
    public bool Held => held;
    public bool Lifting => held && liftClock < liftSeconds;
    public bool SlowMotionOn => slowMotion;
    public bool Gaps => gaps;
    public float GapMm => gapMm;
    public float TimeFactor => timeFactor;
    // simulated seconds per real second now: Tempo × Zeitlupe × what the device manages
    public float ActualTimeFactor => held ? 0f : timeFactor * (float)slow.Factor * factorDone;
    public float Slowdown => held ? 1f : (float)slow.Factor;                    // the Zeitlupe's factor alone
    public bool Lagging => !held && factorDone < 0.95f;
    public float PivotHeight => pivotHeight;
    public double FrameSimulated { get; private set; }                          // s simulated in this frame

    // "rest" (held, nothing lifted), "lifted" (held), "swinging", "impact"
    public string Stage {
        get {
            if (held) return liftLeft + liftRight > 0 ? "lifted" : "rest";
            return model != null && model.Tally.Current != null ? "impact" : "swinging";
        }
    }


    // ---- called by the bridge / Inspector ----

    // a preset: everything at once, lifted at once (no lifting drawn), held
    public void Configure(int count, int left, int right, float angle, bool withGaps, float gap, CradleMaterialKind odd, bool middle, bool zeitlupe) {
        ballCount = Mathf.Clamp(count, CradleGeometry.MinBalls, CradleGeometry.MaxBalls);
        liftLeft = Mathf.Clamp(left, 0, ballCount);
        liftRight = Mathf.Clamp(right, 0, ballCount - liftLeft);
        angleDeg = Mathf.Clamp(angle, 10f, 45f);
        gaps = withGaps;
        gapMm = Mathf.Clamp(gap, 0.2f, 3f);
        oddMaterial = odd;
        oddMiddle = middle;
        slowMotion = zeitlupe;
        BuildModel();
        model.Lift();
        held = true;
        liftClock = liftSeconds;
    }

    public void SetBalls(int count) {
        ballCount = Mathf.Clamp(count, CradleGeometry.MinBalls, CradleGeometry.MaxBalls);
        liftLeft = Mathf.Min(liftLeft, ballCount);
        liftRight = Mathf.Min(liftRight, ballCount - liftLeft);
        Relift(true);
    }
    public void SetLiftLeft(int n) { liftLeft = Mathf.Clamp(n, 0, ballCount); liftRight = Mathf.Min(liftRight, ballCount - liftLeft); Relift(false); }
    public void SetLiftRight(int n) { liftRight = Mathf.Clamp(n, 0, ballCount); liftLeft = Mathf.Min(liftLeft, ballCount - liftRight); Relift(false); }
    public void SetAngle(float deg) { angleDeg = Mathf.Clamp(deg, 10f, 45f); Relift(false); }
    public void SetGaps(bool on) { gaps = on; Relift(true); }
    public void SetOddMaterial(CradleMaterialKind kind) { oddMaterial = kind; Relift(true); }
    public void SetOddMiddle(bool middle) { oddMiddle = middle; Relift(true); }
    public void SetSlowMotion(bool on) => slowMotion = on;

    public int LiftLeft => liftLeft;
    public int LiftRight => liftRight;
    public int BallCount => ballCount;
    public float AngleDeg => angleDeg;
    public CradleMaterialKind OddMaterial => oddMaterial;
    public bool OddMiddle => oddMiddle;

    // Loslassen: the held row starts to swing (a lift still under way is taken as it stands)
    [ContextMenu("Loslassen")]
    public void Release() {
        if (!held || model == null) return;
        model.Hold((double[])model.Theta.Clone());
        held = false;
        slow.Reset();
        factorDone = 1f;
    }

    // Neustart: the balls lifted again
    [ContextMenu("Neustart")]
    public void Restart() => Relift(false);

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.01f, 20f);
        tempoLog10 = Mathf.Log10(timeFactor);
        tempo = timeFactor;
    }


    private CradleSettings Settings() => new CradleSettings {
        Balls = ballCount, LiftLeft = liftLeft, LiftRight = liftRight, AngleDeg = angleDeg, GapMm = gaps ? gapMm : 0,
        OddMaterial = oddMaterial, OddMiddle = oddMiddle,
    };

    private void BuildModel() {
        model = new CradleModel(Settings());
        slow.Reset();
        slow.MinSpeed = 0.1 * model.ReleaseSpeed;
        Run++;
        rebuild = false;
        ApplyMaterials();
    }

    // lift to the release pose and hold, from where the balls are (a new number of balls: from rest); `structural`
    // (other balls, gaps, material) only documents the caller: every change builds a new row
    private void Relift(bool structural) {
        bool keep = model != null && model.N == ballCount;
        double[] from = keep ? (double[])model.Theta.Clone() : new double[ballCount];
        BuildModel();
        model.Lift();
        liftTo = (double[])model.Theta.Clone();
        liftFrom = from;
        liftClock = 0f;
        held = true;
        model.Hold(liftFrom);
    }


    void Start() {
        SetTimeFactor(Mathf.Pow(10f, tempoLog10));
        if (rebuild) {
            BuildModel();
            model.Lift();
            held = true;
            liftClock = liftSeconds;
        }
        Pose();
    }

    void OnValidate() {
        float factor = Mathf.Pow(10f, tempoLog10);
        if (Application.isPlaying && !Mathf.Approximately(factor, timeFactor)) SetTimeFactor(factor);
    }


    void Update() {
        FrameSimulated = 0;
        if (model == null) return;
        if (held) {
            if (liftClock < liftSeconds && Time.deltaTime > 0f) {
                liftClock = Mathf.Min(liftSeconds, liftClock + Time.deltaTime);
                float u = Mathf.SmoothStep(0f, 1f, liftClock / liftSeconds);
                var pose = new double[model.N];
                for (int i = 0; i < model.N; i++) pose[i] = liftFrom[i] + u * (liftTo[i] - liftFrom[i]);
                model.Hold(pose);
            }
        } else if (Time.deltaTime > 0f) {
            slow.Enabled = slowMotion;
            float wanted = Time.deltaTime * timeFactor;
            double before = model.Time;
            int stepsBefore = (int)model.StepCount;
            // the real time the Zeitlupe could cover; with too many steps it stops early (lagging)
            slow.Advance(model, wanted, maxStepsPerFrame);
            FrameSimulated = model.Time - before;
            float done = slow.Lagging ? 0.5f : 1f;
            factorDone = Mathf.Lerp(factorDone, done, 1f - Mathf.Exp(-Time.deltaTime / 0.5f));
        }
        Pose();
        UpdateSnow();
        zeitlupe = Slowdown;
        impacts = model.Tally.Impacts;
    }

    // the snow runs at the simulation's pace: it stops in the air in the Zeitlupe
    private void UpdateSnow() {
        float pace = held ? Mathf.Min(timeFactor, 2f) : Mathf.Min(ActualTimeFactor, 2f);
        foreach (ParticleSystem system in snow) {
            if (system == null) continue;
            var main = system.main;
            main.simulationSpeed = pace;
        }
    }

    private void Pose() {
        for (int i = 0; i < pivots.Length; i++) {
            bool on = i < model.N;
            if (pivots[i].gameObject.activeSelf != on) pivots[i].gameObject.SetActive(on);
            if (!on) continue;
            pivots[i].localPosition = new Vector3((float)model.PivotX[i], pivotHeight, 0f);
            pivots[i].localRotation = Quaternion.Euler(0f, 0f, (float)(model.Theta[i] * Mathf.Rad2Deg));
        }
        if (leftArc != null) leftArc.localPosition = new Vector3((float)model.PivotX[0], leftArc.localPosition.y, leftArc.localPosition.z);
        if (rightArc != null) rightArc.localPosition = new Vector3((float)model.PivotX[model.N - 1], rightArc.localPosition.y, rightArc.localPosition.z);
    }

    private void ApplyMaterials() {
        for (int i = 0; i < balls.Length; i++) {
            Material m = steel;
            if (i < model.N) {
                switch (model.Materials[i].Kind) {
                    case CradleMaterialKind.Aluminium: m = aluminium; break;
                    case CradleMaterialKind.Carbide: m = carbide; break;
                    case CradleMaterialKind.Lead: m = lead; break;
                }
            }
            balls[i].sharedMaterial = m;
        }
    }


    // ---- for the displays ----

    // a point of the physics' plane in the world (x along the row, y from the pivot line)
    public Vector3 World(double x, double y, float z = 0f) => transform.TransformPoint(new Vector3((float)x, pivotHeight + (float)y, z));
    public Vector3 BallCentre(int i) => World(model.BallX(i), model.BallY(i));
    // where pair k touches (between the centres, on the line of centres)
    public Vector3 ContactPoint(int k) {
        double r0 = model.Radius[k], r1 = model.Radius[k + 1];
        double x0 = model.BallX(k), y0 = model.BallY(k), x1 = model.BallX(k + 1), y1 = model.BallY(k + 1);
        double d = System.Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        double u = (r0 + 0.5 * (d - r0 - r1)) / d;
        return World(x0 + u * (x1 - x0), y0 + u * (y1 - y0));
    }
    public Vector3 RowDirection => transform.right;
}
