using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation. Fields missing in the page's JSON keep the defaults below, so a preset
// never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class BucketPreset {
    public float rpm = 90f;                                                     // Drehzahl, the motor's set point (0–180)
    public bool running = false;                                                // the motor on at the start (Anlaufen pressed)
    public bool settled = false;                                                // … and the liquid already turning with it
    public string frame = "lab";                                                // "lab" | "bucket"
    public bool mirror = false;                                                 // the lamp above and the screen
    public float screenCm = 30f;                                                // the screen's height above the liquid's bottom
    public float timeScale = 1f;                                                // Tempo, 1 = real time
    public bool paused = false;
    public BucketHelperFlags show = new BucketHelperFlags();
}


[Serializable]
public class BucketReadyMessage {
    public string source = "bucket";
    public string type = "ready";
}


// ~10 Hz in real time, also while paused. Rates in U/min (counter-clockwise from above positive), lengths in mm.
[Serializable]
public class BucketStateMessage {
    public string source = "bucket";
    public string type = "state";
    public int run;                                                             // +1 on every (re)start
    public float time;                                                          // s simulated since the start
    public bool running;                                                        // the motor drives (else it brakes or stands)
    public float rpm;                                                           // the set point
    public float bucketRpm;
    public float waterRpmCentre;                                                // the float's: the liquid at the axis
    public float waterRpmRim;                                                   // the liquid at 0.9 R (at the wall it is the bucket's)
    public float heightDiffMm;                                                  // rim − centre of the surface
    public float idealDiffMm;                                                   // the steady paraboloid's at the bucket's rate, ω²R²/2g
    public float centreDepthMm;
    public float focalLengthMm;                                                 // the vertex's g/(2ω₀²); −1 while the liquid stands there
    public float screenCm;                                                      // the screen's height above the liquid's bottom (mirror)
    public float spotMm;                                                        // the light's rms radius on the screen; −1: none on it
    public float spotShare;                                                     // share of the light on the screen
    public string frame;                                                        // "lab" | "bucket"
    public string stage;                                                        // "rest" | "spinup" | "rigid" | "spindown"
    public bool displaySlowed;
    public float timeScale, actualTimeScale;
    public bool lagging;
    public bool paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). Modelled on StirlingBridge.
public class BucketBridge : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private BucketHelpers helpers;
    [SerializeField] private BucketMirror mirror;
    [SerializeField] private BucketViews views;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"rpm\":90,\"running\":true,\"timeScale\":5,\"show\":{\"flow\":true,\"profile\":true,\"ideal\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly BucketStateMessage state = new BucketStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new BucketPreset();
        if (!TryOverwrite(json, preset)) return;

        controller.SetRpm(preset.rpm);
        controller.SetStart(preset.running, preset.settled);
        controller.SetFrame(preset.frame == "bucket" ? BucketController.Frame.Bucket : BucketController.Frame.Lab);
        controller.SetMirror(preset.mirror);
        controller.SetScreenHeight(preset.screenCm / 100f);
        controller.SetTimeFactor(preset.timeScale);
        controller.Restart();                                                   // a preset is a fresh start

        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
    }

    // partial: {"flow":false} changes only the flow
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetRpm(float rpm) => controller.SetRpm(rpm);
    public void SetRunning(float on) => controller.SetRunning(on > 0.5f);      // Anlaufen (1) / Anhalten (0)
    public void SetFrame(string name) => controller.SetFrame(name == "bucket" ? BucketController.Frame.Bucket : BucketController.Frame.Lab);
    public void SetScreenHeight(float cm) => controller.SetScreenHeight(cm / 100f);
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "start" | "top"
    public void Restart() => controller.Restart();


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                               // the Tempo is the controller's own
        Post(JsonUtility.ToJson(new BucketReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        if (sinceState < stateInterval || controller.Model == null) return;
        sinceState = 0f;

        BucketModel m = controller.Model;
        const double toRpm = 30 / Math.PI;
        state.run = controller.Run;
        state.time = (float)m.Time;
        state.running = controller.Running;
        state.rpm = controller.Rpm;
        state.bucketRpm = (float)(m.BucketRate * toRpm);
        state.waterRpmCentre = (float)(m.FloatRate * toRpm);
        state.waterRpmRim = (float)(m.RateAt(0.9 * m.Radius) * toRpm);
        state.heightDiffMm = (float)(1000 * (m.RimHeight - m.CentreHeight));
        state.idealDiffMm = (float)(2000 * m.IdealDrop(m.BucketRate));
        state.centreDepthMm = (float)(1000 * m.CentreHeight);
        double focus = BucketOptics.FocalHeight(m);
        state.focalLengthMm = double.IsInfinity(focus) ? -1f : (float)(1000 * (focus - m.CentreHeight));
        state.screenCm = 100f * controller.ScreenHeight;
        BucketOptics.Spot spot = mirror.LastSpot;
        state.spotShare = controller.Mirror ? (float)spot.Caught : 0f;
        state.spotMm = controller.Mirror && spot.Caught > 1e-3 ? (float)(1000 * spot.RmsRadius) : -1f;
        state.frame = controller.SelectedFrame == BucketController.Frame.Bucket ? "bucket" : "lab";
        state.stage = StageName(m.CurrentStage);
        state.displaySlowed = controller.DisplaySlowed;
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.ActualTimeFactor;
        state.lagging = controller.Lagging;
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
    }

    public static string StageName(BucketModel.Stage stage) => stage switch {
        BucketModel.Stage.SpinUp => "spinup",
        BucketModel.Stage.Rigid => "rigid",
        BucketModel.Stage.SpinDown => "spindown",
        _ => "rest",
    };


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
            Debug.LogWarning($"BucketBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
