using System.Collections.Generic;
using TMPro;
using UnityEngine;


// The bench oscilloscope beside the apparatus, in y–t mode (the Stirling's oscilloscope with a time base, motor_plan.md
// §2): channel 1 the voltage at the apparatus' terminals (white), channel 2 the current through them (the current's
// copper hue, as the dots of the Strom helper). A sweep starts at a trigger: for the machine each new turn (φ through 0),
// so the picture of a steady machine stands still; for the swing its passage through the middle. Without a trigger it
// runs freely. The time base follows the speed (about two and a half turns on the screen), the channels' scales follow
// the signals (1-2-5 steps, up at once, down only after a while), as an auto-set would; the screen names them. The last
// sweeps fade like phosphor. An instrument, not a helper.
//
// Sits on the Screen object: its local x-y plane is the screen (centred, width × height), facing −z (the viewer).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class MotorScope : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private float width = 0.13f, height = 0.10f;               // m, the screen (10 × 8 divisions)
    [SerializeField] private float lineWidth = 0.0010f;
    [SerializeField] private float traceBrightness = 0.9f;
    [SerializeField] private float spotBrightness = 3f;
    [SerializeField] private float spotSize = 0.0032f;
    [SerializeField] private float fadeSeconds = 1.2f;                          // the last sweeps fade at least this slowly
    [SerializeField] private float maxDivisions = 3.6f;                         // a signal's peak may reach this (of 4)
    [SerializeField] private Color voltageColor = new Color(0.85f, 0.88f, 0.9f);
    [SerializeField] private Color currentColor = new Color(1f, 0.55f, 0.3f);
    [SerializeField] private TextMeshPro voltageLabel;                          // top left: "U  5 V/Div"
    [SerializeField] private TextMeshPro currentLabel;                          // top right: "I  0,5 A/Div"
    [SerializeField] private TextMeshPro timeLabel;                             // bottom right: "20 ms/Div"
    [SerializeField] private MeshFilter graticule;

    private Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();

    private struct Sweep { public long First, Last; public double Start; public float EndedAt; }
    private readonly List<Sweep> sweeps = new List<Sweep>();                    // finished ones, newest last (at most 2)
    private Sweep live;
    private bool hasLive;
    private long processed;
    private int lastRun = -1;
    private double timePerDivision = 0.02, pendingDivision = 0.02;
    private float pendingSince;
    private Range voltage = new Range(1f), current = new Range(0.5f);

    // a channel's scale per division, auto-set
    private class Range {
        public float PerDivision;
        private float lowSince = -1f;
        public Range(float start) { PerDivision = start; }
        public void Follow(float peak, float maxDivisions, float now) {
            float needed = Mathf.Max(peak / maxDivisions, 1e-4f);
            float fit = Snap(needed);
            if (fit > PerDivision) { PerDivision = fit; lowSince = -1f; return; }
            if (fit < PerDivision) {
                if (lowSince < 0f) lowSince = now;
                if (now - lowSince > 1.5f) { PerDivision = fit; lowSince = -1f; }
            } else {
                lowSince = -1f;
            }
        }
    }

    // the smallest 1-2-5 step at or above the value
    public static float Snap(float value) {
        float decade = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(value)));
        foreach (float m in new[] { 1f, 2f, 5f, 10f }) {
            if (m * decade >= value * 0.999f) return m * decade;
        }
        return 10f * decade;
    }


    void Awake() {
        mesh = new Mesh { name = "Phosphor" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        if (graticule != null) graticule.sharedMesh = GraticuleMesh();
    }

    void LateUpdate() {
        if (controller.Machine == null) return;
        float now = Time.unscaledTime;
        if (controller.Run != lastRun) {
            lastRun = controller.Run;
            sweeps.Clear();
            hasLive = false;
            processed = controller.SampleCount;
        }
        ChooseTimeBase(now);
        double sweepSeconds = 10 * timePerDivision;
        controller.SampleInterval = sweepSeconds / 700;

        // new samples: open, close and start sweeps
        long total = controller.SampleCount;
        if (total - processed > controller.SampleCapacity - 16) processed = total - controller.SampleCapacity + 16;
        for (long i = processed; i < total; i++) {
            MotorController.Sample s = controller.GetSample(i);
            if (!hasLive) { live = new Sweep { First = i, Last = i, Start = s.Time }; hasLive = true; continue; }
            double age = s.Time - live.Start;
            bool full = age >= sweepSeconds;
            if (full && (s.Trigger || age >= 1.6 * sweepSeconds || !Triggered)) {
                live.EndedAt = now;
                sweeps.Add(live);
                if (sweeps.Count > 2) sweeps.RemoveAt(0);
                live = new Sweep { First = i, Last = i, Start = s.Time };
            } else if (!full) {
                live.Last = i;
            }
        }
        processed = total;
        if (!hasLive) return;

        // the scales from the signals on the screen
        float peakU = 0f, peakI = 0f;
        foreach (Sweep sweep in sweeps) Peaks(sweep, ref peakU, ref peakI);
        Peaks(live, ref peakU, ref peakI);
        voltage.Follow(peakU, maxDivisions, now);
        current.Follow(peakI, maxDivisions, now);

        vertices.Clear();
        colors.Clear();
        triangles.Clear();
        float fade = Mathf.Max(fadeSeconds, 1.5f * (float)(sweepSeconds / Mathf.Max(controller.ActualTimeFactor, 1e-4f)));
        foreach (Sweep sweep in sweeps) {
            float age = Mathf.Exp(-(now - sweep.EndedAt) / fade);
            if (age > 0.02f) DrawSweep(sweep, sweepSeconds, 0.7f * age);
        }
        DrawSweep(live, sweepSeconds, 1f);
        MotorController.Sample newest = controller.GetSample(live.Last);
        float x = X(newest.Time - live.Start, sweepSeconds);
        Quad(new Vector2(x, Y(newest.Current, current.PerDivision)), spotSize, currentColor * spotBrightness);
        Quad(new Vector2(x, Y(newest.Voltage, voltage.PerDivision)), spotSize, voltageColor * spotBrightness);

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        SetIfChanged(voltageLabel, $"<i>U</i>  {Format(voltage.PerDivision, "V")}/Div");
        SetIfChanged(currentLabel, $"<i>I</i>  {Format(current.PerDivision, "A")}/Div");
        SetIfChanged(timeLabel, $"{Format((float)timePerDivision, "s")}/Div");
    }

    // the machine triggers on each turn while it turns; the swing on its passage through the middle
    private bool Triggered => controller.IsSwing || System.Math.Abs(controller.Machine.AngularVelocity) > 1.0;

    // about two and a half turns on the screen; the swing, and the machine standing, 0.2 s per division. A new time
    // base only after it has been wanted for a moment (no flicker while the speed changes)
    private void ChooseTimeBase(float now) {
        double wanted = 0.2;
        double omega = System.Math.Abs(controller.Machine.AngularVelocity);
        if (!controller.IsSwing && omega > 1.0) wanted = Snap((float)(2.5 * 2 * System.Math.PI / omega / 10));
        wanted = System.Math.Min(wanted, 0.2);
        if (System.Math.Abs(wanted - pendingDivision) > 1e-9) { pendingDivision = wanted; pendingSince = now; }
        if (System.Math.Abs(pendingDivision - timePerDivision) > 1e-9 && now - pendingSince > 0.6f) {
            timePerDivision = pendingDivision;
            sweeps.Clear();
            hasLive = false;
        }
    }

    private void Peaks(Sweep sweep, ref float peakU, ref float peakI) {
        for (long i = sweep.First; i <= sweep.Last; i++) {
            MotorController.Sample s = controller.GetSample(i);
            peakU = Mathf.Max(peakU, Mathf.Abs(s.Voltage));
            peakI = Mathf.Max(peakI, Mathf.Abs(s.Current));
        }
    }

    private void DrawSweep(Sweep sweep, double sweepSeconds, float brightness) {
        long count = sweep.Last - sweep.First + 1;
        long stride = System.Math.Max(1, count / 900);
        Vector2 prevU = default, prevI = default;
        bool has = false;
        for (long i = sweep.First; i <= sweep.Last; i += stride) {
            MotorController.Sample s = controller.GetSample(i);
            float x = X(s.Time - sweep.Start, sweepSeconds);
            var u = new Vector2(x, Y(s.Voltage, voltage.PerDivision));
            var c = new Vector2(x, Y(s.Current, current.PerDivision));
            if (has) {
                Segment(prevI, c, lineWidth, currentColor * (traceBrightness * brightness));
                Segment(prevU, u, lineWidth, voltageColor * (traceBrightness * brightness));
            }
            prevU = u;
            prevI = c;
            has = true;
        }
    }

    private float X(double t, double sweepSeconds) => -width / 2 + width * Mathf.Clamp01((float)(t / sweepSeconds));
    private float Y(float value, float perDivision) => Mathf.Clamp(value / perDivision, -4.1f, 4.1f) * height / 8;

    // 0,5 mV, 5 V, 20 ms, 2 A …
    public static string Format(float value, string unit) {
        string prefix = "";
        if (value < 9.99e-4f) { value *= 1e6f; prefix = "µ"; }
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
