using System.Collections.Generic;
using TMPro;
using UnityEngine;


// The bench oscilloscope beside the engine, in XY mode: x = the volume (displacement pick-up on the piston rod),
// y = the pressure (the line from the head). A bright spot runs with the crank and leaves a phosphor trace that fades
// over one or two turns, so the loop stays closed but changes show (stirling_plan.md §4.7). White-grey phosphor, not
// green: the warm accent is the coil's alone. An instrument, not a helper: it stays when the helpers are off; only the
// ideal cycle (dim, dashed) is a helper. In the Vier-Takte tab it names the current phase.
//
// Sits on the Screen object: its local x-y plane is the screen (centred, width × height), facing −z (the viewer).
// Volume fixed from the engine's smallest to its largest; pressure auto-ranged slowly (AC coupling with a gain that
// follows the loop, and the ideal cycle when shown), as one would set up the scope for each experiment.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Oscilloscope : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    [SerializeField] private float width = 0.13f, height = 0.10f;               // m, the screen
    [SerializeField] private float margin = 0.08f;                              // share of the screen kept free at each edge
    [SerializeField] private float lineWidth = 0.0011f;                         // m
    [SerializeField] private float decayTurns = 1.3f;                           // the trace fades over this many turns …
    [SerializeField] private float decaySeconds = 3f;                           // … and in real time (a standing engine)
    [SerializeField] private float traceBrightness = 0.9f;                      // additive, below the bloom
    [SerializeField] private float spotBrightness = 3f;                         // the spot blooms
    [SerializeField] private float spotSize = 0.0035f;
    [SerializeField] private float rangeSmoothing = 1.2f;                       // s of real time
    [SerializeField] private float idealBrightness = 0.35f;
    [SerializeField] private float dash = 0.004f;                               // m on the screen
    [SerializeField] private Color phosphor = new Color(0.85f, 0.88f, 0.9f);
    [SerializeField] private TextMeshPro phaseLabel;                            // top left of the screen
    // the ideal cycle's isotherms named with their temperatures (Carlo, 2026-11-28: the reservoirs' temperatures came
    // too short): T_H on the upper, hotter one, T_C on the lower; in the Kältemaschine the head is the cold reservoir
    [SerializeField] private TextMeshPro hotIsothermLabel, coldIsothermLabel;
    // where along the volume: T_H to the right (the upper isotherm is lowest there, room above it), T_C to the left
    // (the lower one is highest there, room below; at 0.72 it fell off the screen: Carlo, 2026-11-29)
    [SerializeField] private float hotLabelAt = 0.72f, coldLabelAt = 0.3f;
    [SerializeField] private float isothermLabelGap = 0.006f;                   // m above / below the line
    [SerializeField] private MeshFilter graticule;                              // a child, built here once

    public bool ShowIdeal { get; set; }
    public bool ShowPhases { get; set; }

    private Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();
    private float pLow = 0.9e5f, pHigh = 1.3e5f;                                // Pa, the shown range (smoothed)
    private bool hasRange;
    private long clearedAt;                                                     // samples before this are gone


    void Awake() {
        mesh = new Mesh { name = "Phosphor" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        if (graticule != null) graticule.sharedMesh = GraticuleMesh();
    }

    public void Clear() {
        clearedAt = controller.SampleCount;
        hasRange = false;
    }


    void LateUpdate() {
        StirlingModel m = controller.Model;
        if (m == null) return;
        StirlingGeometry g = m.Geometry;
        long total = controller.SampleCount;
        long first = System.Math.Max(System.Math.Max(clearedAt, total - controller.SampleCapacity + 1), 0);
        if (total == 0) return;
        StirlingController.Sample newest = controller.GetSample(total - 1);
        float now = Time.unscaledTime;

        // the range: the loop's (≈ the last two turns) and the ideal cycle's, with some headroom; followed slowly
        float lo = float.MaxValue, hi = float.MinValue;
        for (long i = first; i < total; i++) {
            StirlingController.Sample s = controller.GetSample(i);
            if (System.Math.Abs(newest.Angle - s.Angle) > 4 * Mathf.PI) continue;
            lo = Mathf.Min(lo, s.Pressure);
            hi = Mathf.Max(hi, s.Pressure);
        }
        double vMin = g.MinVolume, vMax = g.MaxVolume;
        double tHot = m.HotTemperature, tCold = m.ColdTemperature;
        if (ShowIdeal) {
            lo = Mathf.Min(lo, (float)m.IdealPressure(vMax, System.Math.Min(tHot, tCold)));
            hi = Mathf.Max(hi, (float)m.IdealPressure(vMin, System.Math.Max(tHot, tCold)));
        }
        float span = Mathf.Max(hi - lo, 0.06e5f);
        float mid = 0.5f * (lo + hi);
        float targetLow = mid - 0.5f * span, targetHigh = mid + 0.5f * span;
        if (!hasRange) { pLow = targetLow; pHigh = targetHigh; hasRange = true; }
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / rangeSmoothing);
        pLow = Mathf.Lerp(pLow, targetLow, k);
        pHigh = Mathf.Lerp(pHigh, targetHigh, k);

        Vector2 ToScreen(double volume, double pressure) {
            float x = Mathf.InverseLerp((float)vMin, (float)vMax, (float)volume);
            float y = Mathf.InverseLerp(pLow, pHigh, (float)pressure);
            float w = width * (1 - 2 * margin), h = height * (1 - 2 * margin);
            return new Vector2(-w / 2 + x * w, -h / 2 + Mathf.Clamp(y, -0.05f, 1.05f) * h);
        }

        vertices.Clear();
        colors.Clear();
        triangles.Clear();

        // the trace, oldest first; each segment's brightness from its age in turns and in real time
        Vector2 previous = default;
        bool hasPrevious = false;
        for (long i = first; i < total; i++) {
            StirlingController.Sample s = controller.GetSample(i);
            Vector2 point = ToScreen(s.Volume, s.Pressure);
            float turns = (float)(System.Math.Abs(newest.Angle - s.Angle) / (2 * Mathf.PI));
            float age = Mathf.Exp(-turns / decayTurns) * Mathf.Exp(-(now - s.RealTime) / decaySeconds);
            if (hasPrevious && age > 0.01f) Segment(previous, point, lineWidth, phosphor * (traceBrightness * age));
            previous = point;
            hasPrevious = true;
        }

        // the spot at the current state
        Vector2 spot = ToScreen(m.Volume, m.Pressure);
        Quad(spot, spotSize, phosphor * spotBrightness);

        // the ideal cycle: two isotherms joined by two isochores, dashed
        if (ShowIdeal) {
            const int n = 48;
            var loop = new List<Vector2>(2 * n + 4);
            for (int i = 0; i <= n; i++) {                                      // hot isotherm, expanding
                double v = vMin + (vMax - vMin) * i / n;
                loop.Add(ToScreen(v, m.IdealPressure(v, tHot)));
            }
            for (int i = n; i >= 0; i--) {                                      // cold isotherm, compressed
                double v = vMin + (vMax - vMin) * i / n;
                loop.Add(ToScreen(v, m.IdealPressure(v, tCold)));
            }
            loop.Add(loop[0]);                                                  // the isochore at V_min
            Dashed(loop, phosphor * idealBrightness);
        }
        PlaceIsothermLabels(ToScreen, vMin, vMax, tHot, tCold, m);

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        if (phaseLabel != null) {
            bool show = ShowPhases && controller.Operation == StirlingController.Mode.Engine && m.AngularVelocity > 0.5;
            phaseLabel.enabled = show;
            if (show) phaseLabel.text = PhaseText(m.PhaseAt(m.Angle));
        }
    }

    private void PlaceIsothermLabels(System.Func<double, double, Vector2> toScreen, double vMin, double vMax,
                                     double tHead, double tColdEnd, StirlingModel m) {
        if (hotIsothermLabel == null || coldIsothermLabel == null) return;
        hotIsothermLabel.enabled = coldIsothermLabel.enabled = ShowIdeal;
        if (!ShowIdeal) return;
        double upper = System.Math.Max(tHead, tColdEnd), lower = System.Math.Min(tHead, tColdEnd);
        double vh = vMin + hotLabelAt * (vMax - vMin), vc = vMin + coldLabelAt * (vMax - vMin);
        Vector2 a = toScreen(vh, m.IdealPressure(vh, upper)), b = toScreen(vc, m.IdealPressure(vc, lower));
        float limit = height / 2 - 0.004f;                                      // keep the text on the screen
        hotIsothermLabel.transform.localPosition = new Vector3(a.x, Mathf.Clamp(a.y + isothermLabelGap, -limit, limit), -0.001f);
        coldIsothermLabel.transform.localPosition = new Vector3(b.x, Mathf.Clamp(b.y - isothermLabelGap, -limit, limit), -0.001f);
        SetIfChanged(hotIsothermLabel, IsothermText("H", upper));
        SetIfChanged(coldIsothermLabel, IsothermText("C", lower));
    }

    private static string IsothermText(string index, double kelvin) {
        int c = Mathf.RoundToInt((float)(kelvin - 273.15));
        return $"<i>T</i><sub>{index}</sub> = {(c < 0 ? "−" + (-c) : c.ToString())} °C";
    }

    private static void SetIfChanged(TextMeshPro t, string text) {
        if (t.text != text) t.text = text;
    }

    public static string PhaseText(StirlingModel.Phase phase) => phase switch {
        StirlingModel.Phase.Compression => "VERDICHTEN",
        StirlingModel.Phase.Heating => "ERWÄRMEN",
        StirlingModel.Phase.Expansion => "EXPANDIEREN",
        _ => "ABKÜHLEN",
    };


    // ---- mesh pieces, in the screen's plane, slightly in front of it ----

    private const float Front = -0.0008f;

    private void Segment(Vector2 a, Vector2 b, float w, Color c) {
        Vector2 d = b - a;
        float length = d.magnitude;
        if (length < 1e-6f) return;
        Vector2 side = new Vector2(-d.y, d.x) / length * (w / 2);
        Vector2 along = d / length * (w / 2);                                   // overlap the joints
        int i = vertices.Count;
        vertices.Add(V(a - side - along));
        vertices.Add(V(a + side - along));
        vertices.Add(V(b + side + along));
        vertices.Add(V(b - side + along));
        for (int k = 0; k < 4; k++) colors.Add(c);
        AddQuadTriangles(i);
    }

    private void Quad(Vector2 centre, float size, Color c) {
        Vector2 a = new Vector2(size / 2, 0f), b = new Vector2(0f, size / 2);
        int i = vertices.Count;
        vertices.Add(V(centre - a - b, -0.0002f));
        vertices.Add(V(centre - a + b, -0.0002f));
        vertices.Add(V(centre + a + b, -0.0002f));
        vertices.Add(V(centre + a - b, -0.0002f));
        for (int k = 0; k < 4; k++) colors.Add(c);
        AddQuadTriangles(i);
    }

    private void Dashed(List<Vector2> points, Color c) {
        float carried = 0f;                                                     // distance along the line, for the pattern
        for (int i = 1; i < points.Count; i++) {
            Vector2 a = points[i - 1], b = points[i];
            float length = Vector2.Distance(a, b);
            float t = 0f;
            while (t < length) {
                float phase = (carried + t) % (2 * dash);
                float run = Mathf.Min(length - t, (phase < dash ? dash : 2 * dash) - phase);
                if (phase < dash) Segment(Vector2.Lerp(a, b, t / length), Vector2.Lerp(a, b, (t + run) / length), lineWidth * 0.8f, c);
                t += Mathf.Max(run, 1e-5f);
            }
            carried += length;
        }
    }

    private void AddQuadTriangles(int i) {                                     // no allocation: ~1500 quads per frame
        triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
    }

    private static Vector3 V(Vector2 p, float z = Front) => new Vector3(p.x, p.y, z);


    // a dim grid of 10 × 8 divisions, with small ticks on the centre lines
    private Mesh GraticuleMesh() {
        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        Color line = new Color(1f, 1f, 1f, 1f);
        const float w = 0.00035f;
        for (int i = 0; i <= 10; i++) {
            float x = -width / 2 + width * i / 10;
            Segment(new Vector2(x, -height / 2), new Vector2(x, height / 2), i == 5 ? 1.6f * w : w, line);
        }
        for (int j = 0; j <= 8; j++) {
            float y = -height / 2 + height * j / 8;
            Segment(new Vector2(-width / 2, y), new Vector2(width / 2, y), j == 4 ? 1.6f * w : w, line);
        }
        for (int i = 0; i < 50; i++) {
            float x = -width / 2 + width * i / 50;
            Segment(new Vector2(x, -0.0015f), new Vector2(x, 0.0015f), w, line);
        }
        for (int j = 0; j < 40; j++) {
            float y = -height / 2 + height * j / 40;
            Segment(new Vector2(-0.0015f, y), new Vector2(0.0015f, y), w, line);
        }
        var grid = new Mesh { name = "Graticule" };
        grid.SetVertices(vertices);
        grid.SetColors(colors);
        grid.SetTriangles(triangles, 0);
        grid.RecalculateBounds();
        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        return grid;
    }
}
