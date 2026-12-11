using System.Collections.Generic;
using UnityEngine;


// Runs the Nebelkammer: the physics (CloudChamberModel) at the controller's own Tempo, never Unity's time scale
// (cloud_chamber_plan.md §3, design notes §10): every frame advances the model by Time.deltaTime × Tempo; the pause goes
// through SimulationTime (Time.timeScale = 0) and freezes the droplets too, since their clock is the model's. Each new
// track becomes droplets (DropletModel → CloudDropletRenderer) and, in the long exposure, stamps on the plate's picture
// (CloudExposure); the drizzle falls at the same pace. The live tracks are kept for the labels, the paths and picking.
// Sits on the Chamber object, whose local frame is the physics' with z flipped (Unity is left-handed).
public class CloudController : MonoBehaviour {
    [Header("Parts (placed by the setup)")]
    [SerializeField] private CloudDropletRenderer droplets;
    [SerializeField] private CloudExposure exposure;
    [SerializeField] private CloudApparatus apparatus;

    [Header("Experiment")]
    [SerializeField] private string source = "none";
    [SerializeField] private bool sourceIn = false;
    [SerializeField] private string absorber = "none";
    [SerializeField] private float field = 0f;
    [SerializeField] private bool longExposure = false;
    // Tempo as a slider in the Inspector, on a log scale: −1 = 0.1×, 0 = real time, 1.3 = 20×
    [SerializeField, Range(-1f, 1.3f)] private float tempoLog10 = 0f;

    [Header("Look and budget")]
    [SerializeField] private int seed = 20261211;
    [SerializeField] private float drizzlePerSecond = 220f;
    [SerializeField] private int maxTracksPerFrame = 400;
    [SerializeField] private float maxSimulatedPerFrame = 0.4f;                 // s; beyond: lagging ("Bild verlangsamt")
    [SerializeField] private float trackKeep = 3.4f;                            // s a track is kept for picking and labels

    [Header("Readout (written in Play mode)")]
    [SerializeField] private float simulatedTime;
    [SerializeField] private int liveTracks;
    [SerializeField] private float tempo = 1f;

    public sealed class LiveTrack {
        public CloudTrack Track;
        public CloudDropletRenderer.Range Range;
        public float Visible;                                                   // m in the layer
    }

    private CloudChamberModel model;
    private DropletModel dropletModel;
    private CloudRandom dropletRng, drizzleRng;
    private readonly List<DropletSeed> seeds = new List<DropletSeed>();
    private readonly List<LiveTrack> live = new List<LiveTrack>();
    private float timeFactor = 1f, factorDone = 1f;
    private LiveTrack picked;

    public CloudChamberModel Model => model;
    public IReadOnlyList<LiveTrack> Live => live;
    public LiveTrack Picked => picked;
    public TrackMeasurement Measurement { get; private set; }
    public int Run { get; private set; }
    public string Source => source;
    public bool SourceWanted => sourceIn;
    public string Absorber => absorber;
    public float Field => field;
    public bool LongExposure => longExposure;
    public double ExposureSeconds => exposure != null ? exposure.Seconds : 0;
    public float TimeFactor => timeFactor;
    public float ActualTimeFactor => timeFactor * factorDone;
    public bool Lagging => factorDone < 0.95f;
    public double Time => model != null ? model.Time : 0;
    public int DropletsAlive { get; private set; }
    public CloudApparatus Apparatus => apparatus;


    // ---- called by the bridge / Inspector ----

    // a preset: the chamber cleared, the source where the preset says (at once, no sliding)
    public void Configure(string sourceKind, bool inserted, string absorberKind, float tesla, bool exposureLong) {
        source = sourceKind;
        sourceIn = inserted;
        absorber = absorberKind;
        field = tesla;
        longExposure = exposureLong;
        apparatus.Show(source, absorber, field, sourceIn, false);
        exposure.SetOn(longExposure);
        Restart();
        Apply();
    }

    public void SetSource(string kind) { source = kind; apparatus.Show(source, absorber, field, sourceIn, true); Apply(); }
    public void SetSourceIn(bool on) { sourceIn = on; apparatus.Show(source, absorber, field, sourceIn, true); Apply(); }
    public void SetAbsorber(string kind) { absorber = kind; apparatus.Show(source, absorber, field, sourceIn, true); Apply(); }
    public void SetField(float tesla) { field = Mathf.Clamp(tesla, -0.3f, 0.3f); apparatus.Show(source, absorber, field, sourceIn, true); Apply(); }

    public void SetExposure(bool on) {
        longExposure = on;
        exposure.SetOn(on);
        if (!on) exposure.Clear();
    }

    public void SetTimeFactor(float value) {
        timeFactor = Mathf.Clamp(value, 0.05f, 20f);
        tempoLog10 = Mathf.Log10(timeFactor);
        tempo = timeFactor;
    }

    // Neustart: the chamber cleared (droplets, the exposure, the counts, the measurement); the time runs on
    [ContextMenu("Neustart")]
    public void Restart() {
        if (model == null) Build();
        Unpick();
        droplets.Clear();
        exposure.Clear();
        model.ClearCounts();
        live.Clear();
        Run++;
    }

    // the physics' settings from what is wanted and where the rod is: the source counts once it is in
    private void Apply() {
        if (model == null) return;
        var s = new CloudSettings {
            Source = source,
            SourceIn = sourceIn && apparatus.SourceArrived,
            Absorber = absorber,
            Field = field,
        };
        CloudSettings now = model.Settings;
        if (s.Source != now.Source || s.SourceIn != now.SourceIn || s.Absorber != now.Absorber || s.Field != now.Field) model.Configure(s);
    }

    private void Build() {
        model = new CloudChamberModel((ulong)seed);
        dropletModel = new DropletModel(model.Gas);
        dropletRng = new CloudRandom((ulong)seed, 101);
        drizzleRng = new CloudRandom((ulong)seed, 102);
    }


    void Awake() {
        if (model == null) Build();
    }

    void Start() {
        SetTimeFactor(Mathf.Pow(10f, tempoLog10));
        apparatus.Show(source, absorber, field, sourceIn, false);
        exposure.SetOn(longExposure);
        Apply();
    }

    void OnValidate() {
        float factor = Mathf.Pow(10f, tempoLog10);
        if (Application.isPlaying && !Mathf.Approximately(factor, timeFactor)) SetTimeFactor(factor);
    }


    void Update() {
        if (model == null) return;
        Apply();                                                                // the rod may have arrived
        float dt = UnityEngine.Time.deltaTime * timeFactor;
        if (dt > 0f) {
            double want = Mathf.Min(dt, maxSimulatedPerFrame);
            double done = model.Advance(want, maxTracksPerFrame);
            foreach (CloudTrack t in model.NewTracks) Add(t);
            int drizzle = drizzleRng.Poisson(drizzlePerSecond * done);
            if (drizzle > 0) {
                seeds.Clear();
                DropletModel.Drizzle(drizzleRng, drizzle, seeds);
                droplets.Add(seeds, 0, seeds.Count, model.Time);
            }
            exposure.Expose(done);
            float doneShare = (float)(done / dt);
            factorDone = Mathf.Lerp(factorDone, Mathf.Clamp01(doneShare), 1f - Mathf.Exp(-UnityEngine.Time.unscaledDeltaTime / 0.5f));
        }
        Prune();
        droplets.SetTime(model.Time);
        simulatedTime = (float)model.Time;
        liveTracks = live.Count;
    }

    private void Add(CloudTrack track) {
        seeds.Clear();
        int n = dropletModel.Seed(track, dropletRng, seeds);
        float visible = (float)track.VisibleLength();
        if (n == 0 && visible <= 0) return;
        CloudDropletRenderer.Range range = droplets.Add(seeds, 0, n, track.Time);
        exposure.Stamp(seeds, 0, n);
        live.Add(new LiveTrack { Track = track, Range = range, Visible = visible });
    }

    private void Prune() {
        int alive = 0;
        for (int i = live.Count - 1; i >= 0; i--) {
            LiveTrack t = live[i];
            if (t == picked) { alive += t.Range.Count; continue; }
            if (model.Time - t.Track.Time > trackKeep || !t.Range.Valid(droplets) && t.Range.Count > 0) live.RemoveAt(i);
            else alive += t.Range.Count;
        }
        DropletsAlive = alive;
    }


    // ---- picking ----

    // a double-click at a point of the stage (viewport 0…1 from the bottom left): the track nearest to it within a few
    // pixels is measured (and turns red), or the measurement is cleared; true if a track was picked
    public bool PickAt(Camera cam, float u, float v) {
        var click = new Vector2(u * cam.pixelWidth, v * cam.pixelHeight);
        float limit = Mathf.Max(10f, 0.018f * cam.pixelHeight);
        LiveTrack best = null;
        float bestDistance = limit;
        foreach (LiveTrack t in live) {
            if (t.Visible < 0.002f || model.Time - t.Track.Time > 2.6) continue;
            foreach (CloudTrack member in t.Track.Family()) {
                Vector3 previous = default;
                bool havePrevious = false;
                foreach (Vec3d p in member.Points) {
                    if (!CloudGeometry.InLayer(p)) { havePrevious = false; continue; }
                    Vector3 s = cam.WorldToScreenPoint(ToWorld(p));
                    if (s.z <= 0) { havePrevious = false; continue; }
                    if (havePrevious) {
                        float d = SegmentDistance(click, previous, s);
                        if (d < bestDistance) { bestDistance = d; best = t; }
                    } else {
                        float d = Vector2.Distance(click, s);
                        if (d < bestDistance) { bestDistance = d; best = t; }
                    }
                    previous = s;
                    havePrevious = true;
                }
            }
        }
        Unpick();
        if (best == null) return false;
        picked = best;
        droplets.Hold(best.Range, true, model.Time);
        Measurement = TrackMeasurement.Of(best.Track, model);
        return true;
    }

    public void Unpick() {
        if (picked != null) droplets.Hold(picked.Range, false, model.Time);
        picked = null;
        Measurement = null;
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b) {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0;
        return Vector2.Distance(p, a + t * ab);
    }


    // ---- for the displays ----

    // a point of the physics frame in the world
    public Vector3 ToWorld(Vec3d p) => transform.TransformPoint(new Vector3((float)p.X, (float)p.Y, -(float)p.Z));
    public Vector3 ToLocal(Vec3d p) => new Vector3((float)p.X, (float)p.Y, -(float)p.Z);

    // how bright a track is now (0 … 1): forming, then fading like its droplets
    public float Brightness(CloudTrack t) {
        if (picked != null && picked.Track == t) return 1f;
        float age = (float)(model.Time - t.Time);
        return Mathf.SmoothStep(0f, 1f, age / 0.25f) * (1f - Mathf.SmoothStep(0f, 1f, (age - 1.2f) / 1.2f));
    }
}
