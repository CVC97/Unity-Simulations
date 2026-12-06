using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation. Fields missing in the page's JSON keep the defaults below, so a preset
// never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class DipolePreset {
    public string tab = "radiation";                                            // "radiation" | "polarisation" | "standing" | "lecher"
    public string antenna = "halfwave";                                         // "hertz" | "halfwave" (Abstrahlung; the other tabs λ/2)
    public string transmitter = "steady";                                       // "steady" (on since long ago) | "switchOn" (now) | "off"
    public float receiverDistance = 0.8f;                                       // m from the transmitter
    public float receiverAngleDeg = 0f;                                         // turned about the line of sight; 0 = parallel
    public bool reflector = true;                                               // the plate (Stehende Welle)
    public float reflectorDistance = 1.4f;                                      // m from the transmitter
    public string lecherEnd = "short";                                          // "short" (the bar) | "open"
    public float barPosition = 0.69f;                                           // m from the coupling loop
    public float lampPosition = 0.5f;                                           // m from the coupling loop
    public float cyclesPerSecond = 0.5f;                                        // the Zeitlupe
    public bool paused = false;
    public DipoleHelperFlags show = new DipoleHelperFlags();
}


[Serializable]
public class DipoleReadyMessage {
    public string source = "dipole";
    public string type = "ready";
}


// ~10 Hz in real time, also while paused. Powers in mW, lengths in m.
[Serializable]
public class DipoleStateMessage {
    public string source = "dipole";
    public string type = "state";
    public int run;                                                             // +1 on every restart
    public string tab, antenna;
    public float phaseDeg;                                                      // the transmitter's phase now (0–360)
    public float frequencyMHz, wavelength;
    public float cyclesPerSecond;
    public float slowdown;                                                      // the real frequency / the shown one
    public bool transmitterOn;                                                  // heading on (Einschalten) or off
    public float transmitterLevel;                                              // its oscillation now, 0 … 1
    public float receiverDistance, receiverAngleDeg;
    public float receiverPower;                                                 // the lamp's now
    public float receiverPowerSteady;                                           // … once the wave is there
    public float receiverPowerParallel;                                         // … at the same place, parallel
    public float receiverKelvin;
    public bool reflector;
    public float reflectorDistance;
    public float receiverToPlate;                                               // m
    public string lecherEnd;
    public float lecherLength;                                                  // m: to the bar, or the wires' length
    public float barPosition, lampPosition;
    public float voltageLampPower, barLampPower;
    public float voltageLampKelvin, barLampKelvin;
    public float nodeSpacing;                                                   // λ/2
    public bool paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). Modelled on MotorBridge.
public class DipoleBridge : MonoBehaviour {
    [SerializeField] private DipoleController controller;
    [SerializeField] private DipoleHelpers helpers;
    [SerializeField] private DipoleViews views;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"tab\":\"radiation\",\"antenna\":\"halfwave\",\"transmitter\":\"switchOn\",\"show\":{\"eLines\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly DipoleStateMessage state = new DipoleStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new DipolePreset();
        if (!TryOverwrite(json, preset)) return;
        DipoleTab before = controller.Tab;
        controller.SetTab(ParseTab(preset.tab));
        controller.SetAntenna(preset.antenna == "hertz" ? AntennaKind.Hertz : AntennaKind.Linear);
        controller.SetReceiverDistance(preset.receiverDistance);
        controller.SetReceiverAngle(preset.receiverAngleDeg);
        controller.SetReflector(preset.reflector);
        controller.SetReflectorDistance(preset.reflectorDistance);
        controller.SetLecherShorted(preset.lecherEnd != "open");
        controller.SetBarPosition(preset.barPosition);
        controller.SetLampPosition(preset.lampPosition);
        controller.SetCyclesPerSecond(preset.cyclesPerSecond);
        controller.Restart(preset.transmitter);
        restartMode = preset.transmitter;
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
        if (before != controller.Tab || views.Current != "top") views.Show(views.Current == "top" ? "top" : "start");
    }

    private string restartMode = "steady";

    // partial: {"bField":true} changes only the B symbols
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetAntenna(string name) => controller.SetAntenna(name == "hertz" ? AntennaKind.Hertz : AntennaKind.Linear);
    public void SetTransmitter(float on) => controller.SetTransmitter(on > 0.5f);   // Einschalten (1) / Ausschalten (0)
    public void SetReceiverDistance(float metres) => controller.SetReceiverDistance(metres);
    public void SetReceiverAngle(float degrees) => controller.SetReceiverAngle(degrees);
    public void SetReflector(float on) => controller.SetReflector(on > 0.5f);
    public void SetReflectorDistance(float metres) => controller.SetReflectorDistance(metres);
    public void SetLecherEnd(string name) => controller.SetLecherShorted(name != "open");
    public void SetBarPosition(float metres) => controller.SetBarPosition(metres);
    public void SetLampPosition(float metres) => controller.SetLampPosition(metres);
    public void SetCyclesPerSecond(float cycles) => controller.SetCyclesPerSecond(cycles);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "start" | "top"
    public void Restart() => controller.Restart(restartMode);                   // the tab's start: Abstrahlung switches on anew

    // for checks (headless screenshots, design_notes.md section 5): any camera pose, {"yaw":10,"pitch":15,"distance":2,
    // "x":0,"y":0,"z":0} with x, y, z the offset from the view target (the transmitter's feed point)
    public void SetCamera(string json) {
        var pose = new CameraPose();
        if (TryOverwrite(json, pose)) views.Pose(pose.yaw, pose.pitch, pose.distance, new Vector3(pose.x, pose.y, pose.z));
    }

    [Serializable]
    private class CameraPose { public float yaw = 0f, pitch = 10f, distance = 2f, x, y, z; }

    private static DipoleTab ParseTab(string name) => name switch {
        "polarisation" => DipoleTab.Polarisation,
        "standing" => DipoleTab.Standing,
        "lecher" => DipoleTab.Lecher,
        _ => DipoleTab.Radiation,
    };

    private static string TabName(DipoleTab t) => t switch {
        DipoleTab.Polarisation => "polarisation",
        DipoleTab.Standing => "standing",
        DipoleTab.Lecher => "lecher",
        _ => "radiation",
    };


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                          // the Zeitlupe is the controller's own
        Post(JsonUtility.ToJson(new DipoleReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        if (sinceState < stateInterval || controller.Bench == null) return;
        sinceState = 0f;

        Antenna a = controller.Transmitter;
        state.run = controller.Run;
        state.tab = TabName(controller.Tab);
        state.antenna = a.Kind == AntennaKind.Hertz ? "hertz" : "halfwave";
        state.phaseDeg = (float)(360 * (controller.Tau - Math.Floor(controller.Tau)));
        state.frequencyMHz = (float)(a.Frequency / 1e6);
        state.wavelength = (float)a.Wavelength;
        state.cyclesPerSecond = controller.CyclesPerSecond;
        state.slowdown = (float)(a.Frequency / controller.CyclesPerSecond);
        state.transmitterOn = controller.TransmitterOn;
        state.transmitterLevel = (float)controller.TransmitterLevel;
        state.receiverDistance = controller.ReceiverDistance;
        state.receiverAngleDeg = (float)controller.Receiver.AngleDeg;
        state.receiverPower = (float)(1000 * controller.ReceiverPower);
        state.receiverPowerSteady = (float)(1000 * controller.ReceiverPowerSteady);
        state.receiverPowerParallel = (float)(1000 * controller.ReceiverPowerParallel);
        state.receiverKelvin = (float)controller.ReceiverLamp.Kelvin;
        state.reflector = controller.Bench.Reflector;
        state.reflectorDistance = controller.ReflectorDistance;
        state.receiverToPlate = controller.ReflectorDistance - controller.ReceiverDistance;
        state.lecherEnd = controller.LecherShorted ? "short" : "open";
        state.lecherLength = (float)controller.Line.Length;
        state.barPosition = controller.BarPosition;
        state.lampPosition = controller.LampPosition;
        state.voltageLampPower = (float)(1000 * controller.VoltageLampPower);
        state.barLampPower = (float)(1000 * controller.BarLampPower);
        state.voltageLampKelvin = (float)controller.Line.VoltageLamp.Kelvin;
        state.barLampKelvin = (float)controller.Line.BarLamp.Kelvin;
        state.nodeSpacing = (float)(controller.Line.Wavelength / 2);
        state.paused = simTime.Paused;
        Post(JsonUtility.ToJson(state));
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
            Debug.LogWarning($"DipoleBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
