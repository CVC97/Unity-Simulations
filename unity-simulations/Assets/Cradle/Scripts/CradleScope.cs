using System.Collections.Generic;
using TMPro;
using UnityEngine;


// The bench oscilloscope beside the cradle (cradle_plan.md §2, §4.6; the Verbrennungsmotor's housing, as on the
// Elektromotor's page) as a storage scope: it triggers on an impact's first contact and keeps the trace until the next
// impact. One trace per contact, F₁₂ … (white, stacked with offsets, named at the left): what piezo sensors in the
// balls would measure. Touching balls give overlapping humps marching along the row, gaps separate ones. In the
// Zeitlupe the trace is written as slowly as the impact runs.
// The time base is chosen at the trigger from the expected duration (Hertz's contact time, the gaps' flights), 1-2-5
// per division, and widened when the impact runs longer; the force scale follows the peak (never shrinking within an
// impact). An instrument, not a helper.
//
// Sits on the Screen object: its local x-y plane is the screen (centred, width × height), facing −z (the viewer).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CradleScope : MonoBehaviour {
    [SerializeField] private CradleController controller;
    [SerializeField] private float width = 0.13f, height = 0.10f;               // m, the screen (10 × 8 divisions)
    [SerializeField] private float lineWidth = 0.0009f;
    [SerializeField] private float traceBrightness = 0.9f;
    [SerializeField] private float spotBrightness = 3f;
    [SerializeField] private float spotSize = 0.0028f;
    [SerializeField] private Color traceColor = new Color(0.85f, 0.88f, 0.9f);
    [SerializeField] private TextMeshPro forceLabel;                            // top right: "1 kN/Div"
    [SerializeField] private TextMeshPro timeLabel;                             // bottom right: "50 µs/Div"
    [SerializeField] private TextMeshPro[] laneLabels;                          // 6: F₁₂ … at the left of each lane
    [SerializeField] private MeshFilter graticule;

    private Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();
    private int version = -1, run = -1;
    private double timePerDivision = 5e-5;
    private float forcePerDivision = 1000f;
    private bool hasTrace;

    void Awake() {
        mesh = new Mesh { name = "Phosphor" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        if (graticule != null) graticule.sharedMesh = GraticuleMesh();
    }

    void LateUpdate() {
        CradleModel m = controller.Model;
        if (m == null) return;
        CradleRecord record = m.Tally.Record;
        CradleImpact impact = m.Tally.Shown;
        if (controller.Run != run) {
            run = controller.Run;
            hasTrace = false;
            version = record.Version;
        }
        if (record.Version != version && impact != null) {
            // a new trigger: the time base for what is expected, the force scale anew
            version = record.Version;
            hasTrace = true;
            timePerDivision = Snap(ExpectedDuration(m, impact.IncomingSpeed) / 8.5);
            forcePerDivision = 100f;
        }
        int pairs = m.Pairs;
        for (int k = 0; k < laneLabels.Length; k++) {
            bool on = hasTrace && k < pairs;
            if (laneLabels[k].enabled != on) laneLabels[k].enabled = on;
            if (on) {
                laneLabels[k].transform.parent.localPosition = new Vector3(-width / 2 + 0.0085f, LaneBase(k, pairs) + 0.004f, -0.001f);
                SetIfChanged(laneLabels[k], $"<i>F</i><sub>{k + 1}{k + 2}</sub>");
            }
        }
        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        if (hasTrace && record.Count > 1) {
            int count = record.Count;
            // widen the time base if the impact outgrows the screen; the force scale to the peak (1.8 divisions)
            double last = record.Times[count - 1];
            if (impact != null && impact.Finished) last = System.Math.Min(last, impact.Duration);
            if (last > 10 * timePerDivision) timePerDivision = Snap(last / 9.5);
            float peak = 0f;
            for (int k = 0; k < pairs; k++) for (int i = 0; i < count; i++) peak = Mathf.Max(peak, record.Forces[k][i]);
            float wantedForce = Snap(peak / 1.8f);
            if (wantedForce > forcePerDivision) forcePerDivision = wantedForce;
            double sweep = 10 * timePerDivision;
            int stride = Mathf.Max(1, count / 1200);
            for (int k = 0; k < pairs; k++) {
                float baseY = LaneBase(k, pairs);
                Vector2 prev = default;
                bool has = false;
                for (int i = 0; i < count; i += stride) {
                    if (record.Times[i] > sweep) break;
                    var p = new Vector2(X(record.Times[i], sweep), baseY + Mathf.Min(record.Forces[k][i] / forcePerDivision, 4f) * height / 8);
                    if (has) Segment(prev, p, lineWidth, traceColor * traceBrightness);
                    prev = p;
                    has = true;
                }
                // the writing spot while the impact runs
                if (impact != null && !impact.Finished && has) Quad(prev, spotSize, traceColor * spotBrightness);
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        SetIfChanged(forceLabel, hasTrace ? $"{Format(forcePerDivision, "N")}/Div" : "");
        SetIfChanged(timeLabel, $"{Format((float)timePerDivision, "s")}/Div");
    }

    // what the impact should take: the longest pair's contact (Hertz; a plastic one about its half-swing on the
    // linear branch), the pulse's way along the row, the flights across the gaps
    private static double ExpectedDuration(CradleModel m, double speed) {
        speed = System.Math.Max(speed, 0.05);
        double contact = 0;
        for (int k = 0; k < m.Pairs; k++) {
            ContactLaw law = m.Laws[k];
            double t = law.Plastic
                ? 0.5 * System.Math.PI * System.Math.Sqrt(m.ReducedMass[k] / (System.Math.PI * law.YieldPressure * law.RStar))
                : ContactLaw.HertzContactTime(law, m.ReducedMass[k], speed);
            contact = System.Math.Max(contact, t);
        }
        double gap = m.Spacing - 2 * CradleGeometry.Radius;
        return contact * (1 + 0.6 * (m.Pairs - 1)) + (m.Pairs - 1) * gap / speed;
    }

    // the lanes: 8 divisions shared, the first pair at the top
    private float LaneBase(int k, int pairs) {
        float lane = height / pairs;
        return height / 2 - (k + 1) * lane + 0.08f * lane;
    }

    private float X(double t, double sweep) => -width / 2 + width * Mathf.Clamp01((float)(t / sweep));

    // the smallest 1-2-5 step at or above the value
    private static float Snap(double value) {
        value = System.Math.Max(value, 1e-9);
        float decade = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10((float)value)));
        foreach (float f in new[] { 1f, 2f, 5f, 10f }) {
            if (f * decade >= value * 0.999f) return f * decade;
        }
        return 10f * decade;
    }

    // 50 µs, 2 ms, 1 kN, 500 N …
    public static string Format(float value, string unit) {
        string prefix = "";
        if (unit == "N" && value >= 999f) { value /= 1e3f; prefix = "k"; }
        else if (value < 9.99e-4f) { value *= 1e6f; prefix = "µ"; }
        else if (value < 0.999f) { value *= 1e3f; prefix = "m"; }
        string number = value >= 1f ? Mathf.RoundToInt(value).ToString() : value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        return $"{number} {prefix}{unit}";
    }

    private static void SetIfChanged(TextMeshPro t, string text) {
        if (t != null && t.text != text) t.text = text;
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
