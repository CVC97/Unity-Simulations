using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation. Fields missing in the page's JSON keep the defaults below, so a preset
// never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class GaltonPreset {
    public int rows = 16;                                                       // Reihen (4–32)
    public float p = 0.5f;                                                      // Wahrscheinlichkeit rechts (Bernoulli)
    public int balls = 1800;                                                    // in the hopper (capped by the bins: maxBalls)
    public float rate = 30f;                                                    // Zufluss, balls per second
    public bool samples = false;                                                // Stichprobe: samples, means as beads
    public int sampleSize = 20;
    public string model = "bernoulli";                                          // "bernoulli" | "collisions"
    public float tilt = 0f;                                                     // deg, collisions only (+: right side up)
    public bool gate = true;                                                    // the gate open at the start (Loslassen pressed)
    public float timeScale = 1f;                                                // Tempo, 1 = real time
    public bool paused = false;
    public GaltonHelperFlags show = new GaltonHelperFlags();
}


[Serializable]
public class GaltonReadyMessage {
    public string source = "galton";
    public string type = "ready";
}


// ~10 Hz in real time, also while paused. Bin numbers k from 0 (left) to rows; −1: not defined (yet).
[Serializable]
public class GaltonStateMessage {
    public string source = "galton";
    public string type = "state";
    public int run;                                                             // +1 on every new run (preset, Neustart, a change)
    public float time;                                                          // s simulated in this run
    public string model;
    public int rows;
    public float p;
    public int total;                                                           // balls in the hopper at the start (sample tab: one sample)
    public int maxBalls;                                                        // the most the bins take at these rows and p
    public int released, landed, inFlight, remaining;
    public int[] counts;                                                        // per bin (the running sample's in the sample tab)
    public float mean, sd, stdError;                                            // measured, of k (−1: too few balls)
    public float expectedMean, expectedSd, expectedStdError;                    // n p, √(n p q), √(n p q / N)
    public int samples, sampleSize, sampleLanded;
    public float lastSampleMean;                                                // −1: none yet
    public float samplesMean, samplesSd, expectedSamplesSd;                     // the means' mean and scatter, σ/√N
    public string pathText;                                                     // the red ball's decisions so far, "RLRR…"
    public int pathBin;                                                         // … its bin once landed, −1 before
    public bool gate, flipping, railFull;
    public float tilt;
    public float timeScale, actualTimeScale;
    public bool lagging;
    public bool paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). Modelled on BucketBridge.
public class GaltonBridge : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private GaltonHelpers helpers;
    [SerializeField] private GaltonPathView path;
    [SerializeField] private GaltonViews views;
    [SerializeField] private GaltonSound sound;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"rows\":16,\"balls\":1800,\"rate\":30,\"gate\":true,\"show\":{\"curve\":true,\"path\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly GaltonStateMessage state = new GaltonStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new GaltonPreset();
        if (!TryOverwrite(json, preset)) return;
        controller.Configure(preset.rows, preset.p, preset.balls, preset.rate, preset.samples, preset.sampleSize,
                             preset.model == "collisions" ? GaltonModelKind.Collisions : GaltonModelKind.Bernoulli, preset.tilt, preset.gate);
        controller.SetTimeFactor(preset.timeScale);
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
        views.Show("start");
    }

    // partial: {"curve":false} changes only the curve
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetRows(float rows) => controller.SetRows(Mathf.RoundToInt(rows));
    public void SetBias(float p) => controller.SetProbability(p);
    public void SetBalls(float n) => controller.SetBalls(Mathf.RoundToInt(n));
    public void SetRate(float perSecond) => controller.SetRate(perSecond);
    public void SetSampleSize(float n) => controller.SetSampleSize(Mathf.RoundToInt(n));
    public void SetTilt(float deg) => controller.SetTilt(deg);
    public void SetGate(float open) => controller.SetGate(open > 0.5f);         // Loslassen (1) / Anhalten (0)
    public void DropOne() => controller.DropOne();                              // Eine Kugel / Eine Stichprobe
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetSound(float on) => sound.SetOn(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "start" | "pins" | "bins" | "rail"
    // a double-click: {"x":…,"y":…} from the canvas' bottom left (0…1), "detail" if the pointer misses the board
    public void SetViewAt(string json) {
        var at = new ViewAt();
        if (TryOverwrite(json, at)) views.ShowAt(at.x, at.y, at.detail);
    }
    public void Restart() => controller.Restart();                              // Neustart: the board turns over

    // a test hook for screenshots (any camera pose); the page doesn't use it
    public void SetCamera(string json) {
        var pose = new CameraPose();
        if (TryOverwrite(json, pose)) views.Pose(pose.yaw, pose.pitch, pose.distance, new Vector3(pose.x, pose.y, pose.z));
    }

    [Serializable]
    private class ViewAt { public float x = 0.5f, y = 0.5f; public string detail = "pins"; }

    [Serializable]
    private class CameraPose { public float yaw = 0f, pitch = 5f, distance = 1f, x, y, z; }


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                               // the Tempo is the controller's own
        Post(JsonUtility.ToJson(new GaltonReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        GaltonMachine m = controller.Machine;
        if (sinceState < stateInterval || m == null) return;
        sinceState = 0f;

        GaltonTally t = m.Tally;
        GaltonSettings s = m.Settings;
        state.run = controller.Run;
        state.time = (float)m.Time;
        state.model = s.Model == GaltonModelKind.Collisions ? "collisions" : "bernoulli";
        state.rows = m.Board.Rows;
        state.p = (float)t.P;
        state.total = s.SampleMode ? s.SampleSize : m.Total;
        state.maxBalls = controller.MaxBalls;
        state.released = m.Released;
        state.landed = m.Landed;
        state.inFlight = m.InFlight;
        state.remaining = m.Remaining;
        if (state.counts == null || state.counts.Length != t.Counts.Length) state.counts = new int[t.Counts.Length];
        Array.Copy(t.Counts, state.counts, t.Counts.Length);
        state.mean = Defined(t.Mean);
        state.sd = Defined(t.StandardDeviation);
        state.stdError = Defined(t.StandardError);
        state.expectedMean = (float)t.ExpectedMean;
        state.expectedSd = (float)t.ExpectedSd;
        state.expectedStdError = Defined(t.ExpectedStandardError(t.N));
        state.samples = m.Samples.Count;
        state.sampleSize = s.SampleSize;
        state.sampleLanded = m.SampleLanded;
        state.lastSampleMean = m.Samples.Count > 0 ? (float)m.Samples.Means[m.Samples.Count - 1] : -1f;
        state.samplesMean = Defined(m.Samples.Mean);
        state.samplesSd = Defined(m.Samples.StandardDeviation);
        state.expectedSamplesSd = (float)(t.ExpectedSd / Math.Sqrt(Math.Max(1, s.SampleSize)));
        state.pathText = path.PathText;
        state.pathBin = path.PathBin;
        state.gate = controller.GateOpen;
        state.flipping = controller.Flipping;
        state.railFull = m.RailFull;
        state.tilt = controller.TiltDeg;
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.ActualTimeFactor;
        state.lagging = controller.Lagging;
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
    }

    // JSON has no NaN: undefined values go as −1
    private static float Defined(double v) => double.IsNaN(v) || double.IsInfinity(v) ? -1f : (float)v;


    private void Post(string json) {
        lastMessage = json;
#if UNITY_WEBGL && !UNITY_EDITOR
        SimPostToPage(json);
#endif
    }

    private static bool TryOverwrite(string json, object target) {
        try {
            JsonUtility.FromJsonOverwrite(json, target);
            return true;
        } catch (ArgumentException e) {
            Debug.LogWarning($"GaltonBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
