using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation (cloud_chamber_plan.md §6). Fields missing in the page's JSON keep the
// defaults below, so a preset never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class CloudPreset {
    public string tab = "background";                                           // the page's tab (only reported back)
    public string source = "none";                                              // "none" | "am241" | "ra226" | "sr90" | "thoron"
    public bool sourceIn = false;
    public string absorber = "none";                                            // "none" | "paper" | "aluminium"
    public float field = 0f;                                                    // T at the source, signed (+ = up)
    public string exposure = "live";                                            // "live" | "long"
    public float timeScale = 1f;                                                // Tempo, 1 = real time
    public bool paused = false;
    public CloudHelperFlags show = new CloudHelperFlags();
}


[Serializable]
public class CloudReadyMessage {
    public string source = "cloud";
    public string type = "ready";
}


[Serializable]
public class CloudRateReport {
    public int alpha, electron, muon;
}


[Serializable]
public class CloudPickReport {
    public bool valid;                                                          // false: nothing measured
    public string kind;                                                         // "alpha" | "electron" | "positron" | "muon"
    public string label;                                                        // α, β⁻, e⁻, e⁺, μ
    public string emitter;                                                      // "am241", "rn222", … ("" for the background)
    public float lengthCm;
    public bool whole;                                                          // the whole track in the layer
    public float energyMeV;                                                     // −1: not measurable
    public float radiusCm, momentumMeV;                                         // −1: no field
    public int charge;                                                          // from the curl (0: no field)
    public float fieldT;
    public float trueEnergyMeV;                                                 // the simulation's own value, to compare
}


// ~10 Hz in real time, also while paused.
[Serializable]
public class CloudStateMessage {
    public string source = "cloud";
    public string type = "state";
    public int run;
    public float time;                                                          // s simulated
    public string tab;
    public string emitter;                                                      // the chamber's source setting ("source" is the sender)
    public bool sourceIn;                                                       // wanted
    public bool sourceActive;                                                   // in place and acting
    public string absorber;
    public float field;
    public string exposure;
    public float exposureTime;                                                  // s simulated with the shutter open
    public CloudRateReport ratesPerMinute = new CloudRateReport();             // over the last minute
    public CloudRateReport counts = new CloudRateReport();                     // since Neustart
    public int tracksAlive, droplets;
    public CloudPickReport picked = new CloudPickReport();
    public float timeScale, actualTimeScale;
    public bool lagging, paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message). Modelled on CradleBridge. No other component on WebBridge may
// have a method named like a command (SendMessage reaches them all).
public class CloudBridge : MonoBehaviour {
    [SerializeField] private CloudController controller;
    [SerializeField] private CloudHelpers helpers;
    [SerializeField] private CloudViews views;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private Camera cam;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"tab\":\"alpha\",\"source\":\"am241\",\"sourceIn\":true,\"show\":{\"labels\":true,\"ruler\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly CloudStateMessage state = new CloudStateMessage();
    private float sinceState;
    private string tab = "background";

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new CloudPreset();
        if (!TryOverwrite(json, preset)) return;
        tab = preset.tab;
        controller.Configure(preset.source, preset.sourceIn, preset.absorber, preset.field, preset.exposure == "long");
        controller.SetTimeFactor(preset.timeScale);
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
        views.Show("start");
    }

    // partial: {"paths":true} changes only the paths
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetSource(string kind) => controller.SetSource(kind);
    public void SetSourceIn(float on) => controller.SetSourceIn(on > 0.5f);
    public void SetAbsorber(string kind) => controller.SetAbsorber(kind);
    public void SetField(float tesla) => controller.SetField(tesla);
    public void SetExposure(string kind) => controller.SetExposure(kind == "long");
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "start" | "source" | "top"
    public void Restart() => controller.Restart();                              // Neustart: the chamber cleared

    // a double-click: {"x":…,"y":…} from the canvas' bottom left (0…1); measures the nearest track, or clears
    public void PickAt(string json) {
        var at = new PointAt();
        if (TryOverwrite(json, at)) controller.PickAt(cam, at.x, at.y);
        sinceState = stateInterval;                                             // answer at once
    }

    // a test hook for screenshots (any camera pose, offset from the plate's centre); the page doesn't use it
    public void SetCamera(string json) {
        var pose = new CameraPose();
        if (TryOverwrite(json, pose)) views.Pose(pose.yaw, pose.pitch, pose.distance, new Vector3(pose.x, pose.y, pose.z));
    }

    [Serializable]
    private class PointAt { public float x = 0.5f, y = 0.5f; }

    [Serializable]
    private class CameraPose { public float yaw = 0f, pitch = 50f, distance = 1f, x, y, z; }


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                          // the Tempo is the controller's own
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = false;                             // design notes §9: the page's own keys stay the page's
#endif
        Post(JsonUtility.ToJson(new CloudReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        CloudChamberModel m = controller.Model;
        if (sinceState < stateInterval || m == null) return;
        sinceState = 0f;

        state.run = controller.Run;
        state.time = (float)m.Time;
        state.tab = tab;
        state.emitter = controller.Source;
        state.sourceIn = controller.SourceWanted;
        state.sourceActive = m.Settings.SourceIn;
        state.absorber = controller.Absorber;
        state.field = controller.Field;
        state.exposure = controller.LongExposure ? "long" : "live";
        state.exposureTime = (float)controller.ExposureSeconds;
        state.ratesPerMinute.alpha = m.PerMinute(CloudChamberModel.Category.Alpha);
        state.ratesPerMinute.electron = m.PerMinute(CloudChamberModel.Category.Electron);
        state.ratesPerMinute.muon = m.PerMinute(CloudChamberModel.Category.Muon);
        state.counts.alpha = m.VisibleTotals[0];
        state.counts.electron = m.VisibleTotals[1];
        state.counts.muon = m.VisibleTotals[2];
        state.tracksAlive = controller.Live.Count;
        state.droplets = controller.DropletsAlive;
        Report(controller.Measurement, controller.Picked, state.picked);
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.ActualTimeFactor;
        state.lagging = controller.Lagging;
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
    }

    private static void Report(TrackMeasurement m, CloudController.LiveTrack picked, CloudPickReport r) {
        r.valid = m != null && picked != null;
        if (!r.valid) return;
        CloudTrack t = picked.Track;
        r.kind = t.IsAlpha ? "alpha" : t.IsMuon ? "muon" : t.Kind == ParticleKind.Positron ? "positron" : "electron";
        r.label = CloudLabels.Text(t).Replace("<sup>", "").Replace("</sup>", "").Replace("−", "⁻").Replace("+", "⁺");
        r.emitter = t.Source;
        r.lengthCm = (float)m.LengthCm;
        r.whole = m.Whole;
        r.energyMeV = (float)m.EnergyMeV;
        r.radiusCm = (float)m.RadiusCm;
        r.momentumMeV = (float)m.MomentumMeV;
        r.charge = m.Charge;
        r.fieldT = (float)m.FieldT;
        r.trueEnergyMeV = (float)t.Energy;
    }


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
            Debug.LogWarning($"CloudBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
