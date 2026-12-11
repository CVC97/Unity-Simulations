using UnityEngine;


// Prepared camera views (ginix_plan.md §4.8): Übersicht (from the front, upstream and above: the stages in the light,
// the tube running away to the detector, the desk with the monitors on the right), Probe (the stages close: the
// lattice's mesh and the object on its membrane at their real size), Monitore (the three screens filling the view),
// and from a double-click what it points at (a stage, the monitors, the detector). The camera glides there as after a
// drag (OrbitCamera.SetView). The near clip plane follows the camera's distance to what it looks at: the scene spans
// metres, a close view of the chips millimetres.
public class GinixViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Camera cam;
    [SerializeField] private Transform orbitTarget;
    [SerializeField] private GinixController controller;
    [SerializeField] private GinixApparatus apparatus;
    [SerializeField] private Transform monitors;                                // the middle of the three screens; faces −forward
    [SerializeField] private Transform[] screens;                               // object plane, detector, parameters
    [SerializeField] private Vector2 screenSize = new Vector2(0.48f, 0.30f);
    [SerializeField] private Transform benchDetector;                           // the detector's face (moves with it)
    [SerializeField] private Transform benchMonitor;                            // the bench monitor's screen
    [SerializeField] private Vector3 benchCentre;                               // world: the bench's middle at the beam
    [SerializeField] private float benchYaw = 30f, benchPitch = 18f, benchDistance = 1.95f;

    [System.Serializable]
    private struct View {
        public float yaw, pitch, distance;
        public Vector3 offset;
        public View(float yaw, float pitch, float distance, Vector3 offset) {
            this.yaw = yaw; this.pitch = pitch; this.distance = distance; this.offset = offset;
        }
    }

    // offsets from the view target (the focus)
    [SerializeField] private View overview = new View(38f, 17f, 2.1f, new Vector3(0.9f, -0.25f, -0.3f));
    [SerializeField] private View carpetOverview = new View(24f, 13f, 3.4f, new Vector3(2.3f, -0.22f, -0.3f));
    [SerializeField] private float closeYaw = 62f, closePitch = 14f, closeDistance = 0.013f;
    [SerializeField] private float monitorsDistance = 1.15f, monitorsPitch = 8f, screenDistance = 0.34f;
    [SerializeField] private float detectorYaw = 35f, detectorPitch = 12f, detectorDistance = 1.0f;

    public string Current { get; private set; } = "start";
    private Vector3 lookAt;

    public void Show(string name) {
        if (controller.Tab == GinixTab.Fresnel) { ShowBench(name); return; }
        switch (name) {
            case "sample":
            case "close":
                ShowStage(controller.Tab == GinixTab.Lattice || controller.Tab == GinixTab.Carpet ? apparatus.LatticeX : apparatus.ObjectX);
                break;
            case "monitors":
                Facing(monitors, monitorsDistance);
                Current = "monitors";
                break;
            case "screen0":
            case "screen1":
            case "screen2":
                Facing(screens[name[6] - '0'], screenDistance);
                Current = name;
                break;
            case "detector":
                Go(detectorYaw, detectorPitch, detectorDistance, GinixLayout.OnBeam(apparatus.DetectorX + 0.2f));
                Current = "detector";
                break;
            default: {
                View v = controller.Tab == GinixTab.Carpet ? carpetOverview : overview;
                Go(v.yaw, v.pitch, v.distance, orbitTarget.position + v.offset);
                Current = "start";
                break;
            }
        }
    }

    // the bench: its overview, the detector's face (from upstream, at an angle), its monitor
    private void ShowBench(string name) {
        switch (name) {
            case "sample":
            case "close":
            case "detector": {
                Vector3 face = benchDetector.position;
                Go(55f, 10f, 0.34f, face);                                      // the face looks upstream: from upstream, at an angle
                Current = "sample";
                break;
            }
            case "monitors":
            case "screen0":
                Vector3 normal = -benchMonitor.forward;
                Go(Mathf.Atan2(-normal.x, -normal.z) * Mathf.Rad2Deg, monitorsPitch, screenDistance + 0.05f, benchMonitor.position);
                Current = "screen0";
                break;
            default:
                Go(benchYaw, benchPitch, benchDistance, benchCentre);
                Current = "start";
                break;
        }
    }

    // a stage's chip close up; the stage glides on, the view stays where it was sent
    private void ShowStage(float x) {
        Go(closeYaw, closePitch, closeDistance, GinixLayout.OnBeam(x));
        Current = "sample";
    }

    // straight at a screen (it faces −forward), a little from above; a drag then slides the view along the desk's row of
    // screens instead of orbiting round them (Carlo, 2026-12-11: OrbitCamera's pan mode, as the Galton-Brett's close views)
    private void Facing(Transform screen, float distance) {
        Vector3 normal = -screen.forward;                                       // towards the viewer
        float yaw = Mathf.Atan2(-normal.x, -normal.z) * Mathf.Rad2Deg;
        Go(yaw, monitorsPitch, distance, screen.position);
        Vector3 min = screens[0].position, max = min;
        foreach (Transform t in screens) {
            min = Vector3.Min(min, t.position);
            max = Vector3.Max(max, t.position);
        }
        Vector3 margin = new Vector3(0.2f, 0.15f, 0.2f);
        orbit.SetPan(min - margin - orbitTarget.position, max + margin - orbitTarget.position);
    }

    private void Go(float yaw, float pitch, float distance, Vector3 at) {
        lookAt = at;
        orbit.SetView(yaw, pitch, distance, at - orbitTarget.position);
    }

    // a double-click at a point of the stage (viewport 0…1, from the bottom left): the monitors, the detector, the stage
    // nearest along the beam, else the fallback
    public void ShowAt(float u, float v, string fallback) {
        Ray ray = cam.ViewportPointToRay(new Vector3(u, v, 0f));
        if (controller.Tab == GinixTab.Fresnel) {
            var plane = new Plane(benchMonitor.forward, benchMonitor.position);
            if (plane.Raycast(ray, out float d)) {
                Vector3 local = benchMonitor.InverseTransformPoint(ray.GetPoint(d));
                if (Mathf.Abs(local.x) < screenSize.x / 2 + 0.03f && Mathf.Abs(local.y) < screenSize.y / 2 + 0.03f) { ShowBench("monitors"); return; }
            }
            ShowBench("detector");
            return;
        }
        // a screen: that one close up
        for (int i = 0; i < screens.Length; i++) {
            var plane = new Plane(screens[i].forward, screens[i].position);
            if (!plane.Raycast(ray, out float s)) continue;
            Vector3 local = screens[i].InverseTransformPoint(ray.GetPoint(s));
            if (Mathf.Abs(local.x) < screenSize.x / 2 + 0.02f && Mathf.Abs(local.y) < screenSize.y / 2 + 0.02f) { Show("screen" + i); return; }
        }
        // the beam's vertical plane: the closest point along x
        var beamPlane = new Plane(Vector3.forward, Vector3.zero);
        if (beamPlane.Raycast(ray, out float t)) {
            Vector3 p = ray.GetPoint(t);
            if (Mathf.Abs(p.y - GinixLayout.BeamY) < 0.5f) {
                if (p.x > apparatus.DetectorX - 0.4f) { Show("detector"); return; }
                float dl = controller.Lattice.on ? Mathf.Abs(p.x - apparatus.LatticeX) : float.MaxValue;
                float dob = Mathf.Abs(p.x - apparatus.ObjectX);
                if (Mathf.Min(dl, dob) < 0.6f) { ShowStage(dl < dob ? apparatus.LatticeX : apparatus.ObjectX); return; }
            }
        }
        Show(fallback);
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        lookAt = orbitTarget.position + offset;
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }

    void Start() => lookAt = orbitTarget.position + overview.offset;

    // the near clip plane: a fiftieth of the distance to what the camera looks at
    void LateUpdate() {
        GinixLabels.Suppressed = Current == "monitors" || Current.StartsWith("screen");
        if (controller.Tab == GinixTab.Fresnel && Current == "sample") lookAt = benchDetector.position;
        float d = Vector3.Distance(cam.transform.position, lookAt);
        cam.nearClipPlane = Mathf.Clamp(0.02f * d, 0.0003f, 0.05f);
    }
}
