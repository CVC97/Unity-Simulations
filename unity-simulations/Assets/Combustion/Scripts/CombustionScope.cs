using System.Collections.Generic;
using TMPro;
using UnityEngine;


// The bench oscilloscope beside the engine, in XY mode (the Stirling-Motor's, combustion_plan.md §4.4): x = the volume
// (from the crank angle encoder), y = the pressure (the transducer in the head). A bright spot runs with the crank and
// leaves a phosphor trace that fades over one to two cycles (720° each), so the loop stays closed but changes show.
// Two scales: linear (the textbook's pV diagram: Otto's peak, Diesel's broad top) and log p over log V, where
// compression and expansion become nearly straight lines and the gas exchange's pumping loop at ≈ 1 bar, invisible on
// the linear scale, opens up (the Teillast tab). An instrument, not a helper: only the air-standard cycle (dashed, with
// its efficiency) is a helper. In the Viertakt tab it names the stroke.
//
// Sits on the Screen object: its local x-y plane is the screen (centred, width × height), facing −z (the viewer).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CombustionScope : MonoBehaviour {
    [SerializeField] private CombustionController controller;
    [SerializeField] private float width = 0.13f, height = 0.10f;               // m, the screen
    [SerializeField] private float margin = 0.07f;                              // share of the screen kept free at each edge
    [SerializeField] private float lineWidth = 0.0011f;                         // m
    [SerializeField] private float decayCycles = 1.3f;                          // the trace fades over this many cycles …
    [SerializeField] private float decaySeconds = 3f;                           // … and in real time (a standing engine)
    [SerializeField] private float traceBrightness = 0.9f;
    [SerializeField] private float spotBrightness = 3f;
    [SerializeField] private float spotSize = 0.0035f;
    [SerializeField] private float rangeSmoothing = 1.0f;                       // s of real time
    [SerializeField] private float idealBrightness = 0.35f;
    [SerializeField] private float ambientBrightness = 0.18f;                   // the 1 bar line
    [SerializeField] private float dash = 0.004f;
    [SerializeField] private float logFloor = 0.15e5f;                          // Pa: the log scale's lowest pressure
    [SerializeField] private Color phosphor = new Color(0.85f, 0.88f, 0.9f);
    [SerializeField] private TextMeshPro strokeLabel;                           // top left of the screen
    [SerializeField] private TextMeshPro idealLabel;                            // top right: the air-standard cycle's η
    [SerializeField] private TextMeshPro scaleLabel;                            // bottom right: "lg p – lg V"
    [SerializeField] private TextMeshPro ambientLabel;                          // "1 bar" at the line's left end
    [SerializeField] private MeshFilter graticule;

    public bool ShowIdeal { get; set; }
    public bool ShowPhases { get; set; }
    public bool LogScale { get; set; }

    private Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();
    private float pHigh = 60e5f, pLowLog = 0.2e5f;                              // the shown range (smoothed)
    private bool hasRange, lastLog;
    private long clearedAt;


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
        CombustionModel m = controller.Model;
        if (m == null) return;
        CombustionGeometry g = m.Geometry;
        long total = controller.SampleCount;
        if (total == 0) return;
        long first = System.Math.Max(System.Math.Max(clearedAt, total - controller.SampleCapacity + 1), 0);
        CombustionController.Sample newest = controller.GetSample(total - 1);
        float now = Time.unscaledTime;
        bool hasCycle = controller.TryGetCycle(out CombustionModel.Cycle cycle);
        CombustionIdealCycle ideal = ShowIdeal && hasCycle && cycle.FuelEnergy > 0 ? controller.IdealFor(cycle) : null;

        // the range: the loop's (≈ the last cycle) and the ideal cycle's, with headroom; followed slowly
        float hi = float.MinValue, lo = float.MaxValue;
        for (long i = first; i < total; i++) {
            CombustionController.Sample s = controller.GetSample(i);
            if (newest.Angle - s.Angle > 4 * Mathf.PI) continue;
            hi = Mathf.Max(hi, s.Pressure);
            lo = Mathf.Min(lo, s.Pressure);
        }
        if (ideal != null) hi = Mathf.Max(hi, (float)ideal.P3);
        float targetHigh = Mathf.Max(hi * 1.12f, 10e5f);
        float targetLowLog = Mathf.Clamp(lo * 0.7f, logFloor * 0.3f, logFloor);
        if (!hasRange || lastLog != LogScale) { pHigh = targetHigh; pLowLog = targetLowLog; hasRange = true; lastLog = LogScale; }
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / rangeSmoothing);
        pHigh = Mathf.Lerp(pHigh, targetHigh, k);
        pLowLog = Mathf.Lerp(pLowLog, targetLowLog, k);

        double vMin = g.ClearanceVolume, vMax = g.MaxVolume;
        float lnV0 = Mathf.Log((float)vMin), lnV1 = Mathf.Log((float)vMax);
        float lnP0 = Mathf.Log(pLowLog), lnP1 = Mathf.Log(pHigh);
        float w = width * (1 - 2 * margin), h = height * (1 - 2 * margin);
        Vector2 ToScreen(double volume, double pressure) {
            float x, y;
            if (LogScale) {
                x = Mathf.InverseLerp(lnV0, lnV1, Mathf.Log(Mathf.Max((float)volume, 1e-9f)));
                y = (Mathf.Log(Mathf.Max((float)pressure, 1f)) - lnP0) / (lnP1 - lnP0);
            } else {
                x = Mathf.InverseLerp((float)vMin, (float)vMax, (float)volume);
                y = (float)pressure / pHigh;
            }
            return new Vector2(-w / 2 + x * w, -h / 2 + Mathf.Clamp(y, -0.04f, 1.06f) * h);
        }

        vertices.Clear();
        colors.Clear();
        triangles.Clear();

        // the 1 bar line, dim and dashed: below it the engine sucks, above it it pushes out
        float ambient = (float)m.Parameters.AmbientPressure;
        Vector2 a0 = ToScreen(vMin, ambient), a1 = ToScreen(vMax, ambient);
        Dashed(new List<Vector2> { a0, a1 }, phosphor * ambientBrightness, 0.6f);
        if (ambientLabel != null) {
            ambientLabel.transform.localPosition = new Vector3(a1.x - 0.008f, a1.y + 0.0045f, -0.001f);
        }

        // the trace, oldest first; each segment's brightness from its age in cycles and in real time. The real-time
        // fade is for a standing engine; turning, it is stretched to the cycle's real duration (at 0.02× an idling
        // cycle takes 7 s: with 3 s the loop was gone before it closed; Carlo's screenshots, 2026-11-29)
        float cycleSeconds = (float)(4 * System.Math.PI / System.Math.Max(System.Math.Abs(m.AngularVelocity), 1e-3)
                                     / System.Math.Max(controller.ActualTimeFactor, 1e-4));
        float fade = System.Math.Abs(m.AngularVelocity) > 1 ? Mathf.Max(decaySeconds, 2.5f * cycleSeconds) : decaySeconds;
        Vector2 previous = default;
        bool hasPrevious = false;
        for (long i = first; i < total; i++) {
            CombustionController.Sample s = controller.GetSample(i);
            Vector2 point = ToScreen(s.Volume, s.Pressure);
            float cycles = (float)((newest.Angle - s.Angle) / (4 * Mathf.PI));
            float age = Mathf.Exp(-Mathf.Abs(cycles) / decayCycles) * Mathf.Exp(-(now - s.RealTime) / fade);
            if (hasPrevious && age > 0.01f) Segment(previous, point, lineWidth, phosphor * (traceBrightness * age));
            previous = point;
            hasPrevious = true;
        }
        Quad(ToScreen(newest.Volume, newest.Pressure), spotSize, phosphor * spotBrightness);

        // the air-standard cycle, dashed
        if (ideal != null) {
            var loop = new List<Vector2>();
            foreach ((double v, double p) in ideal.Loop(48)) loop.Add(ToScreen(v, p));
            Dashed(loop, phosphor * idealBrightness, 0.8f);
        }
        if (idealLabel != null) {
            idealLabel.enabled = ideal != null;
            if (ideal != null) {
                string name = ideal.Kind == CombustionFuel.Petrol ? "OTTO" : "DIESEL";
                SetIfChanged(idealLabel, $"{name}  <i>η</i> = {Mathf.RoundToInt((float)ideal.Efficiency * 100)} %");
            }
        }
        if (scaleLabel != null) SetIfChanged(scaleLabel, LogScale ? "LOG" : "");

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        if (strokeLabel != null) {
            bool show = ShowPhases && System.Math.Abs(m.AngularVelocity) > 1;
            strokeLabel.enabled = show;
            if (show) SetIfChanged(strokeLabel, StrokeText(CombustionModel.StrokeAt(controller.DisplayAngle)));
        }
    }

    public static string StrokeText(CombustionModel.Stroke stroke) => stroke switch {
        CombustionModel.Stroke.Intake => "1  ANSAUGEN",
        CombustionModel.Stroke.Compression => "2  VERDICHTEN",
        CombustionModel.Stroke.Power => "3  ARBEITEN",
        _ => "4  AUSSTOSSEN",
    };

    private static void SetIfChanged(TextMeshPro t, string text) {
        if (t.text != text) t.text = text;
    }


    // ---- mesh pieces, in the screen's plane, slightly in front of it ----

    private const float Front = -0.0008f;

    private void Segment(Vector2 a, Vector2 b, float lw, Color c) {
        Vector2 d = b - a;
        float length = d.magnitude;
        if (length < 1e-6f) return;
        Vector2 side = new Vector2(-d.y, d.x) / length * (lw / 2);
        Vector2 along = d / length * (lw / 2);
        int i = vertices.Count;
        vertices.Add(V(a - side - along));
        vertices.Add(V(a + side - along));
        vertices.Add(V(b + side + along));
        vertices.Add(V(b - side + along));
        for (int q = 0; q < 4; q++) colors.Add(c);
        AddQuadTriangles(i);
    }

    private void Quad(Vector2 centre, float size, Color c) {
        Vector2 a = new Vector2(size / 2, 0f), b = new Vector2(0f, size / 2);
        int i = vertices.Count;
        vertices.Add(V(centre - a - b, -0.0002f));
        vertices.Add(V(centre - a + b, -0.0002f));
        vertices.Add(V(centre + a + b, -0.0002f));
        vertices.Add(V(centre + a - b, -0.0002f));
        for (int q = 0; q < 4; q++) colors.Add(c);
        AddQuadTriangles(i);
    }

    private void Dashed(List<Vector2> points, Color c, float widthShare) {
        float carried = 0f;
        for (int i = 1; i < points.Count; i++) {
            Vector2 a = points[i - 1], b = points[i];
            float length = Vector2.Distance(a, b);
            float t = 0f;
            while (t < length) {
                float phase = (carried + t) % (2 * dash);
                float run = Mathf.Min(length - t, (phase < dash ? dash : 2 * dash) - phase);
                if (phase < dash) Segment(Vector2.Lerp(a, b, t / length), Vector2.Lerp(a, b, (t + run) / length), lineWidth * widthShare, c);
                t += Mathf.Max(run, 1e-5f);
            }
            carried += length;
        }
    }

    private void AddQuadTriangles(int i) {
        triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
    }

    private static Vector3 V(Vector2 p, float z = Front) => new Vector3(p.x, p.y, z);


    // a dim grid of 10 × 8 divisions, with small ticks on the centre lines
    private Mesh GraticuleMesh() {
        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        Color line = Color.white;
        const float lw = 0.00035f;
        for (int i = 0; i <= 10; i++) {
            float x = -width / 2 + width * i / 10;
            Segment(new Vector2(x, -height / 2), new Vector2(x, height / 2), i == 5 ? 1.6f * lw : lw, line);
        }
        for (int j = 0; j <= 8; j++) {
            float y = -height / 2 + height * j / 8;
            Segment(new Vector2(-width / 2, y), new Vector2(width / 2, y), j == 4 ? 1.6f * lw : lw, line);
        }
        for (int i = 0; i < 50; i++) {
            float x = -width / 2 + width * i / 50;
            Segment(new Vector2(x, -0.0015f), new Vector2(x, 0.0015f), lw, line);
        }
        for (int j = 0; j < 40; j++) {
            float y = -height / 2 + height * j / 40;
            Segment(new Vector2(-0.0015f, y), new Vector2(0.0015f, y), lw, line);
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
