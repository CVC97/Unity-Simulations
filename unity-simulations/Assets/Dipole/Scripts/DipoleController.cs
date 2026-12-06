using System;
using Complex = System.Numerics.Complex;
using UnityEngine;


public enum DipoleTab { Radiation, Polarisation, Standing, Lecher }

public enum DipoleLampKind { Receiver, LecherVoltage, LecherBar }


// Runs Hertzscher Dipol und Lecher-Leitung: the transmitter (which antenna, switched on or off), the slowed phase,
// the receiver's lamp, the reflector, the Lecher line and its lamps, and which parts of the kit each tab shows. Sits on
// the Lab object. The physics (DipoleBench, LecherLine) lives in the bench's frame: x along the line of sight from the
// transmitter's feed point, y up; the scene is that frame moved to `transmitterCentre`.
//
// Time: the phase τ in the transmitter's cycles runs at `cyclesPerSecond` (0.1 … 1, the page's Zeitlupe): the
// transmitter's 434 MHz slowed by about a billion. The lamps are filaments with a thermal time of 0.1 s: they follow the
// mean power, and that time is not stretched (stretched by 10⁹ it would be three years). Pause goes through
// SimulationTime (Time.timeScale = 0, so Time.deltaTime is 0).
public class DipoleController : MonoBehaviour {
    [Header("Parts (placed by the setup)")]
    [SerializeField] private GameObject halfWaveAntenna;
    [SerializeField] private GameObject hertzAntenna;
    [SerializeField] private GameObject couplingLoop;
    [SerializeField] private Transform receiverRoot;                            // moves along x
    [SerializeField] private Transform receiverRotor;                           // turns about x (the line of sight)
    [SerializeField] private Transform reflectorRoot;                           // moves along x
    [SerializeField] private GameObject lecher;
    [SerializeField] private Transform barRoot, voltageLampRoot;                // slide along x on the wires
    [SerializeField] private Renderer pilotLamp;
    [SerializeField] private Vector3 transmitterCentre = new Vector3(-0.6f, 1.14f, 0f);   // world: the feed point
    [SerializeField] private float lecherStartX = -0.475f;                      // world x of s = 0 (the coupling loop's short)

    [Header("Experiment")]
    [SerializeField] private DipoleTab tab = DipoleTab.Radiation;
    [SerializeField] private AntennaKind antenna = AntennaKind.Linear;
    [SerializeField, Range(0.05f, 2f)] private float cyclesPerSecond = 0.5f;
    [SerializeField, Range(0.3f, 1.6f)] private float receiverDistance = 0.8f;  // m from the transmitter
    [SerializeField, Range(0f, 180f)] private float receiverAngleDeg = 0f;
    [SerializeField] private bool reflectorOn = true;
    [SerializeField, Range(0.8f, 2f)] private float reflectorDistance = 1.4f;
    [SerializeField] private bool lecherShorted = true;
    [SerializeField, Range(0.05f, 1.55f)] private float barPosition = 0.69f;     // m from the coupling loop
    [SerializeField, Range(0f, 1.55f)] private float lampPosition = 0.5f;

    [Header("Look")]
    [SerializeField] private Color pilotOn = new Color(3f, 0.25f, 0.3f);
    [SerializeField] private Color pilotOff = new Color(0.09f, 0.015f, 0.018f);

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float tau;
    [SerializeField] private float receiverMilliwatts, voltageLampMilliwatts, barLampMilliwatts;

    public const double TransmitterPower = 0.5;                                // W radiated
    public const double PruneCycles = 12;                                       // a front this old has left the picture

    private MaterialPropertyBlock block;

    public DipoleBench Bench { get; private set; }
    public Antenna HalfWave { get; private set; }
    public Antenna Hertz { get; private set; }
    public ReceivingDipole Receiver { get; private set; }
    public Filament ReceiverLamp { get; private set; }
    public LecherLine Line { get; private set; }
    public Envelope Envelope { get; } = new Envelope();
    public double Tau { get; private set; }                                     // cycles (rebased now and then)
    public int Run { get; private set; }

    public DipoleTab Tab => tab;
    public AntennaKind AntennaKind => antenna;
    public Antenna Transmitter => Bench.Transmitter;
    public float CyclesPerSecond => cyclesPerSecond;
    public float ReceiverDistance => receiverDistance;
    public float ReceiverAngleDeg => receiverAngleDeg;
    public bool ReflectorOn => reflectorOn;
    public float ReflectorDistance => reflectorDistance;
    public bool LecherShorted => lecherShorted;
    public float BarPosition => barPosition;
    public float LampPosition => lampPosition;
    public Vector3 TransmitterCentre => transmitterCentre;
    public float LecherStartX => lecherStartX;
    public bool TransmitterOn => Envelope.Final > 0.5;
    public bool ReceiverShown => tab == DipoleTab.Polarisation || tab == DipoleTab.Standing;
    public bool ReflectorShown => tab == DipoleTab.Standing && reflectorOn;
    public bool AntennaShown => tab != DipoleTab.Lecher;

    // what the receiver's lamp takes now (with the switching on its way), and steadily, and steadily when parallel
    public double ReceiverPower { get; private set; }
    public double ReceiverPowerSteady { get; private set; }
    public double ReceiverPowerParallel { get; private set; }
    public double VoltageLampPower { get; private set; }
    public double BarLampPower { get; private set; }
    // the level of the transmitter's oscillation at the antenna now (0 … 1)
    public double TransmitterLevel => Envelope.Level(Tau);

    public double LampKelvin(DipoleLampKind kind) => kind switch {
        DipoleLampKind.Receiver => ReceiverLamp.Kelvin,
        DipoleLampKind.LecherVoltage => Line.VoltageLamp.Kelvin,
        _ => Line.BarLamp.Kelvin,
    };


    void Awake() {
        block = new MaterialPropertyBlock();
        HalfWave = Antenna.HalfWave(Radio.KitFrequency, TransmitterPower);
        Hertz = Antenna.Hertzian(Radio.KitFrequency, TransmitterPower);
        Bench = new DipoleBench { Transmitter = HalfWave };
        Receiver = new ReceivingDipole();
        ReceiverLamp = new Filament { RatedPower = 0.03, RatedKelvin = 2500 };
        Line = new LecherLine();
        Envelope.Reset(true);
        ApplySettings();
        Restart("steady");
    }


    // ---- settings (the bridge, the Inspector) ----

    public void SetTab(DipoleTab t) { tab = t; ApplySettings(); }
    public void SetAntenna(AntennaKind kind) { antenna = kind; ApplySettings(); }
    public void SetCyclesPerSecond(float cps) => cyclesPerSecond = Mathf.Clamp(cps, 0.02f, 2f);
    public void SetReceiverDistance(float d) { receiverDistance = d; ApplySettings(); }
    public void SetReceiverAngle(float deg) { receiverAngleDeg = Mathf.Repeat(deg, 360f); ApplySettings(); }
    public void SetReflector(bool on) { reflectorOn = on; ApplySettings(); }
    public void SetReflectorDistance(float d) { reflectorDistance = d; ApplySettings(); }
    public void SetLecherShorted(bool shorted) { lecherShorted = shorted; ApplySettings(); }
    public void SetBarPosition(float s) { barPosition = s; ApplySettings(); }
    public void SetLampPosition(float s) { lampPosition = s; ApplySettings(); }

    // Einschalten / Ausschalten: the antenna's oscillation grows or dies within a cycle; the field follows at c
    public void SetTransmitter(bool on) => Envelope.Switch(on, Tau);

    // "steady": on since long ago; "switchOn": switched on now (the field spreads from the antenna); "off"
    public void Restart(string mode) {
        Tau = 0;
        if (mode == "switchOn") {
            Envelope.Reset(false);
            Envelope.Switch(true, 0);
        } else {
            Envelope.Reset(mode != "off");
        }
        Run++;
        UpdatePhysics(0, true);
    }

    void OnValidate() {
        if (Bench != null) ApplySettings();
    }

    private void ApplySettings() {
        if (Bench == null) return;
        Bench.Transmitter = tab == DipoleTab.Radiation && antenna == AntennaKind.Hertz ? Hertz : HalfWave;
        Bench.Reflector = ReflectorShown;
        reflectorDistance = Mathf.Clamp(reflectorDistance, 0.8f, 2f);
        Bench.ReflectorDistance = reflectorDistance;
        float maxReceiver = ReflectorShown ? reflectorDistance - 0.05f : 1.6f;
        receiverDistance = Mathf.Clamp(receiverDistance, 0.3f, maxReceiver);
        Receiver.Distance = receiverDistance;
        Receiver.AngleDeg = tab == DipoleTab.Standing ? 0 : receiverAngleDeg;
        Line.Shorted = lecherShorted;
        barPosition = Mathf.Clamp(barPosition, 0.05f, (float)Line.OpenLength);
        Line.BarPosition = barPosition;
        lampPosition = Mathf.Clamp(lampPosition, 0f, (float)Line.OpenLength);
        ShowParts();
    }


    // ---- every frame ----

    void Update() {
        if (Bench == null) return;
        float dt = Time.deltaTime;                                              // 0 while paused
        Tau += cyclesPerSecond * dt;
        if (Tau > 32) {                                                         // keep the shader's float precise
            Tau -= 32;
            Envelope.Shift(32);
        }
        Envelope.Prune(Tau, PruneCycles);
        UpdatePhysics(dt, false);
        Pose();
        tau = (float)Tau;
        receiverMilliwatts = (float)(1000 * ReceiverPower);
        voltageLampMilliwatts = (float)(1000 * VoltageLampPower);
        barLampMilliwatts = (float)(1000 * BarLampPower);
    }

    private void UpdatePhysics(float dt, bool reset) {
        double lambda = Transmitter.Wavelength;
        // the receiver: each source's wave arrives with its own delay (the reflection later)
        if (ReceiverShown) {
            Complex now = 0, steady = 0;
            for (int i = 0; i < Bench.SourceCount; i++) {
                Complex v = Bench.OpenCircuitVoltage(i, Receiver);
                steady += v;
                now += v * Envelope.Level(Tau - Bench.PathLength(i, Receiver) / lambda);
            }
            ReceiverPower = Receiver.LampPower(now);
            ReceiverPowerSteady = Receiver.LampPower(steady);
            double angle = Receiver.AngleDeg;
            Receiver.AngleDeg = 0;
            ReceiverPowerParallel = Receiver.LampPower(Bench.OpenCircuitVoltage(Receiver));
            Receiver.AngleDeg = angle;
        } else {
            ReceiverPower = ReceiverPowerSteady = ReceiverPowerParallel = 0;
        }
        // the Lecher line: steady (it rings up within a few dozen cycles; its tab keeps the transmitter on)
        if (tab == DipoleTab.Lecher) {
            double level = Envelope.Level(Tau);
            VoltageLampPower = Line.VoltageLampPower(lampPosition) * level * level;
            BarLampPower = Line.BarLampPower * level * level;
        } else {
            VoltageLampPower = BarLampPower = 0;
        }
        if (reset) {
            ReceiverLamp.Reset(ReceiverPower);
            Line.VoltageLamp.Reset(VoltageLampPower);
            Line.BarLamp.Reset(BarLampPower);
        } else if (dt > 0) {
            ReceiverLamp.Step(dt, ReceiverPower);
            Line.VoltageLamp.Step(dt, VoltageLampPower);
            Line.BarLamp.Step(dt, BarLampPower);
        }
    }


    // ---- the parts ----

    private void ShowParts() {
        SetActive(halfWaveAntenna, AntennaShown && Bench.Transmitter == HalfWave);
        SetActive(hertzAntenna, AntennaShown && Bench.Transmitter == Hertz);
        SetActive(couplingLoop, tab == DipoleTab.Lecher);
        if (receiverRoot != null) SetActive(receiverRoot.gameObject, ReceiverShown);
        if (reflectorRoot != null) SetActive(reflectorRoot.gameObject, ReflectorShown);
        SetActive(lecher, tab == DipoleTab.Lecher);
        if (barRoot != null) SetActive(barRoot.gameObject, tab == DipoleTab.Lecher && lecherShorted);
        Pose();
    }

    private void Pose() {
        if (receiverRoot != null) {
            receiverRoot.position = new Vector3(transmitterCentre.x + receiverDistance, receiverRoot.position.y, receiverRoot.position.z);
            receiverRotor.localRotation = Quaternion.AngleAxis((float)Receiver.AngleDeg, Vector3.right);
        }
        if (reflectorRoot != null) {
            reflectorRoot.position = new Vector3(transmitterCentre.x + reflectorDistance, reflectorRoot.position.y, reflectorRoot.position.z);
        }
        if (barRoot != null) barRoot.position = new Vector3(lecherStartX + barPosition, barRoot.position.y, barRoot.position.z);
        if (voltageLampRoot != null) voltageLampRoot.position = new Vector3(lecherStartX + lampPosition, voltageLampRoot.position.y, voltageLampRoot.position.z);
        if (pilotLamp != null) {
            pilotLamp.GetPropertyBlock(block);
            block.SetColor("_BaseColor", TransmitterOn ? pilotOn : pilotOff);
            pilotLamp.SetPropertyBlock(block);
        }
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
