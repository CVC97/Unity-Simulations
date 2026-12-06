using System;
using System.Runtime.InteropServices;
using UnityEngine;


// A complete page state for the simulation. Fields missing in the page's JSON keep the defaults below, so a preset
// never depends on what ran before. The field names are the JSON keys.
[Serializable]
public class MotorPreset {
    public string apparatus = "machine";                                        // "swing" | "machine"
    public string circuit = "supply";                                           // "supply" | "open" | "short" (swing) | "lamp" (machine)
    public string rings = "commutator";                                         // "commutator" | "slip"
    public string field = "radial";                                             // "radial" | "uniform"
    public bool switchOn = false;                                               // the supply's output on at the start
    public float voltage = 12f;                                                 // V, the supply for the machine (0–12)
    public float current = 3f;                                                  // A, the supply for the swing (0–5)
    public bool reversed = false;                                               // the swing's supply poled the other way
    public bool flipped = false;                                                // the swing's magnet: south pole above
    public bool brake = false;                                                  // the brake on the flywheel fitted
    public float load = 0f;                                                     // N m, its torque (0–0.3)
    public bool drive = false;                                                  // the drive motor fitted
    public bool driveOn = false;                                                // … and its belt on, running
    public float driveRpm = 600f;                                               // its set speed at the armature (0–1200)
    public bool settle = false;                                                 // start running, settled out of sight (3 s)
    public float timeScale = 1f;                                                // Tempo, 1 = real time
    public bool paused = false;
    public MotorHelperFlags show = new MotorHelperFlags();
}


[Serializable]
public class MotorReadyMessage {
    public string source = "motor";
    public string type = "ready";
}


// ~10 Hz in real time, also while paused. Signs: the current into terminal A (motor sense), the voltage A − B; the
// swing's angle positive into the magnet. Means over the last full turn (or half a second, standing or slow).
[Serializable]
public class MotorStateMessage {
    public string source = "motor";
    public string type = "state";
    public int run;                                                             // +1 on every (re)start
    public float time;                                                          // s simulated since the start
    public string apparatus, circuit;
    public bool switchOn, driveOn;
    public float voltage, current;                                              // V, A now (what the meters get)
    public float voltageMean, voltageRms, currentMean, currentRms;              // the machine: over the last turn
    public float emf, emfRms;                                                   // V, the coil's EMF at the terminals, mean and rms
    public float rpm;                                                           // the machine: mean over the last turn
    public float rpmNow;
    public float torque;                                                        // N m, electromagnetic, mean
    public float electricalPower;                                               // W, U I at the terminals (into the machine > 0)
    public float mechanicalPower;                                               // W, converted (motor > 0, generator < 0)
    public float sourcePower;                                                   // W, out of the supply (< 0: it takes energy)
    public float lampPower;                                                     // W
    public float drivePower;                                                    // W, the drive into the shaft
    public float lampKelvin;
    public float sparkMj;                                                       // mJ, the last spark at the commutator
    public float swingAngleDeg;                                                 // the swing
    public float swingForceMn;                                                  // mN, on the rod (into the magnet > 0)
    public float swingEmfMv;                                                    // mV, induced in the rod
    public float swingFieldMt;                                                  // mT at the rod
    public bool strobe, displaySlowed;
    public float timeScale, actualTimeScale;
    public bool lagging;
    public bool paused;
}


// The page ↔ simulation contract (design_notes.md, section 5). The page holds the Unity canvas itself and calls
//   unityInstance.SendMessage("WebBridge", method, value)
// with a number or a string, so switches come as 0/1 and structured data as a JSON string. Back to the page goes JSON
// through SimBridge.jslib → window.onSimMessage(message) (Assets/Shared/Plugins). Modelled on StirlingBridge.
public class MotorBridge : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private MotorHelpers helpers;
    [SerializeField] private MotorViews views;
    [SerializeField] private MotorSound sound;
    [SerializeField] private SimulationTime simTime;
    [SerializeField] private float stateInterval = 0.1f;                        // s of real time

    [Header("Editor test")]
    [SerializeField, TextArea(3, 8)] private string testPreset =
        "{\"apparatus\":\"machine\",\"circuit\":\"supply\",\"switchOn\":true,\"timeScale\":0.05,\"show\":{\"current\":true,\"forces\":true,\"field\":true}}";
    [SerializeField, TextArea(3, 8)] private string lastMessage;

    private readonly MotorStateMessage state = new MotorStateMessage();
    private float sinceState;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SimPostToPage(string json);                     // Assets/Shared/Plugins/SimBridge.jslib
#endif


    // ---- called from JavaScript via SendMessage ----

    public void ApplyPreset(string json) {
        var preset = new MotorPreset();
        if (!TryOverwrite(json, preset)) return;
        bool apparatusChanged = (preset.apparatus == "swing") != controller.IsSwing;

        controller.SetApparatus(preset.apparatus == "swing" ? MotorController.Apparatus.Swing : MotorController.Apparatus.Machine);
        controller.SetCircuit(ParseCircuit(preset.circuit));
        controller.SetRings(preset.rings == "slip" ? MotorRings.SlipRings : MotorRings.Commutator);
        controller.SetField(preset.field == "uniform" ? MotorField.Uniform : MotorField.Radial);
        controller.SetSwitch(preset.switchOn);
        controller.SetVoltage(preset.voltage);
        controller.SetSupplyCurrent(preset.current);
        controller.SetReversed(preset.reversed);
        controller.SetMagnetFlipped(preset.flipped);
        controller.SetBrakeFitted(preset.brake);
        controller.SetLoad(preset.load);
        controller.SetDriveFitted(preset.drive);
        controller.SetDriveEngaged(preset.driveOn);
        controller.SetDriveRpm(preset.driveRpm);
        controller.SetSettle(preset.settle);
        controller.SetTimeFactor(preset.timeScale);
        controller.Restart();                                                   // a preset is a fresh start

        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(preset.show), helpers.Show);
        simTime.SetUnityPaused(preset.paused);
        if (apparatusChanged || views.Current != "scope") views.Show(views.Current == "scope" ? "scope" : "start");
    }

    // partial: {"current":false} changes only the current's dots
    public void SetHelpers(string json) => TryOverwrite(json, helpers.Show);

    public void SetSwitch(float on) => controller.SetSwitch(on > 0.5f);         // Einschalten (1) / Ausschalten (0)
    public void SetVoltage(float volts) => controller.SetVoltage(volts);
    public void SetCurrent(float amperes) => controller.SetSupplyCurrent(amperes);
    public void SetReversed(float on) => controller.SetReversed(on > 0.5f);
    public void SetFlipped(float on) => controller.SetMagnetFlipped(on > 0.5f);
    public void SetCircuit(string name) => controller.SetCircuit(ParseCircuit(name));
    public void SetRings(string name) => controller.SetRings(name == "slip" ? MotorRings.SlipRings : MotorRings.Commutator);
    public void SetField(string name) => controller.SetField(name == "uniform" ? MotorField.Uniform : MotorField.Radial);
    public void SetLoad(float newtonMetres) => controller.SetLoad(newtonMetres);
    public void SetDrive(float on) => controller.SetDriveEngaged(on > 0.5f);
    public void SetDriveRpm(float rpm) => controller.SetDriveRpm(rpm);
    public void Push() => controller.Push();                                    // Anstoßen (the swing)
    public void SetTimeScale(float factor) => controller.SetTimeFactor(factor);
    public void SetPaused(float on) => simTime.SetUnityPaused(on > 0.5f);
    public void SetSound(float on) => sound.SetOn(on > 0.5f);
    public void SetView(string name) => views.Show(name);                       // "start" | "scope"
    public void Restart() => controller.Restart();

    // for checks (headless screenshots, design_notes.md section 5): any camera pose, {"yaw":10,"pitch":15,"distance":0.4,
    // "x":0,"y":0,"z":0} with x, y, z the offset from the view target
    public void SetCamera(string json) {
        var pose = new CameraPose();
        if (TryOverwrite(json, pose)) views.Pose(pose.yaw, pose.pitch, pose.distance, new Vector3(pose.x, pose.y, pose.z));
    }

    [Serializable]
    private class CameraPose { public float yaw = 0f, pitch = 15f, distance = 0.6f, x, y, z; }

    private static MotorCircuit ParseCircuit(string name) => name switch {
        "open" => MotorCircuit.Open,
        "short" => MotorCircuit.Short,
        "lamp" => MotorCircuit.Lamp,
        _ => MotorCircuit.Supply,
    };

    private static string CircuitName(MotorCircuit c) => c switch {
        MotorCircuit.Open => "open",
        MotorCircuit.Short => "short",
        MotorCircuit.Lamp => "lamp",
        _ => "supply",
    };


    [ContextMenu("Apply test preset")]
    private void ApplyTestPreset() => ApplyPreset(testPreset);


    void Start() {
        simTime.SetUnityTimeScale(1f);                                               // the Tempo is the controller's own
        Post(JsonUtility.ToJson(new MotorReadyMessage()));
    }


    // after the controller's Update, so the state is this frame's; real time, so the page also hears while paused
    void LateUpdate() {
        sinceState += Time.unscaledDeltaTime;
        if (sinceState < stateInterval || controller.Machine == null) return;
        sinceState = 0f;

        MachineModel m = controller.Machine;
        SwingModel s = controller.Swing;
        MachineModel.Means a = m.LastMeans;
        state.run = controller.Run;
        state.time = (float)controller.SimTime;
        state.apparatus = controller.IsSwing ? "swing" : "machine";
        state.circuit = CircuitName(controller.Circuit);
        state.switchOn = controller.SwitchedOn;
        state.driveOn = controller.DriveFitted && controller.DriveEngaged;
        state.voltage = controller.TerminalVoltage;
        state.current = controller.TerminalCurrent;
        state.voltageMean = (float)a.Voltage;
        state.voltageRms = (float)a.VoltageRms;
        state.currentMean = (float)a.Current;
        state.currentRms = (float)a.CurrentRms;
        state.emf = (float)a.Emf;
        state.emfRms = (float)a.EmfRms;
        state.rpm = (float)a.Rpm;
        state.rpmNow = (float)m.Rpm;
        double omega = a.Rpm * Math.PI / 30;
        state.torque = Math.Abs(omega) > 0.5 ? (float)(a.MechanicalPower / omega) : (float)m.ElectromagneticTorque;
        state.electricalPower = (float)a.ElectricalPower;
        state.mechanicalPower = (float)a.MechanicalPower;
        state.sourcePower = (float)a.SourcePower;
        state.lampPower = (float)a.LampPower;
        state.drivePower = (float)a.DrivePower;
        state.lampKelvin = (float)m.LampKelvin;
        state.sparkMj = m.Time - m.LastSparkTime < 0.5 ? (float)(1000 * m.LastSparkEnergy) : 0f;
        state.swingAngleDeg = (float)(s.Angle * 180 / Math.PI);
        state.swingForceMn = (float)(1000 * s.Force);
        state.swingEmfMv = (float)(1000 * s.Emf);
        state.swingFieldMt = (float)(1000 * Math.Abs(s.FieldVertical));
        state.strobe = controller.StrobeActive;
        state.displaySlowed = controller.DisplaySlowed;
        state.timeScale = controller.TimeFactor;
        state.actualTimeScale = controller.ActualTimeFactor;
        state.lagging = controller.Lagging;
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
            Debug.LogWarning($"MotorBridge: ignored malformed JSON ({e.Message}): {json}");
            return false;
        }
    }
}
