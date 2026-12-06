using System.Collections.Generic;
using UnityEngine;


// Newtons Eimer's BucketLines (via the Motor's copy): thin ribbons and flat arrows built into one mesh every frame (here
// the Lecher line's curves and the radiation pattern's outline). Ribbons face the eye. Vertex colours, for Noir/Line or
// the additive particle material. Coordinates are the mesh's own (the helpers sit at the world's origin).
public class DipoleLines {
    private readonly Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color32> colors = new List<Color32>();
    private readonly List<int> triangles = new List<int>();

    public DipoleLines(MeshFilter filter, string name) {
        mesh = new Mesh { name = name };
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;
    }

    public void Clear() {
        vertices.Clear();
        colors.Clear();
        triangles.Clear();
    }

    public void Apply() {
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color) {
        int i = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        for (int k = 0; k < 4; k++) colors.Add(color);
        triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
    }

    // a segment as a ribbon of `width` facing the eye
    public void Segment(Vector3 from, Vector3 to, float width, Color32 color, Vector3 eye) {
        Vector3 along = to - from;
        if (along.sqrMagnitude < 1e-12f) return;
        Vector3 across = Vector3.Cross(along, eye - (from + to) / 2).normalized * (width / 2);
        Quad(from - across, to - across, to + across, from + across, color);
    }

    // a polyline; dashed if dash > 0 (dash and gap lengths along the line)
    public void Polyline(IList<Vector3> points, float width, Color32 color, Vector3 eye, float dash = 0f, float gap = 0f) {
        float period = dash + gap, travelled = 0f;
        for (int i = 0; i + 1 < points.Count; i++) {
            Vector3 a = points[i], b = points[i + 1];
            float length = Vector3.Distance(a, b);
            if (dash <= 0f) { Segment(a, b, width, color, eye); continue; }
            // the parts of this piece that fall on a dash
            // each run at least 0.01 mm: a phase a rounding error short of the period gave a run that no longer moved
            // s (s + run == s), and the loop hung the page (the Parabel tab, 2026-12-05)
            float s = 0f;
            while (s < length) {
                float phase = Mathf.Repeat(travelled + s, period);
                bool on = phase < dash;
                float run = Mathf.Max(1e-5f, Mathf.Min((on ? dash : period) - phase, length - s));
                if (on) Segment(Vector3.Lerp(a, b, s / length), Vector3.Lerp(a, b, Mathf.Min(1f, (s + run) / length)), width, color, eye);
                s += run;
            }
            travelled += length;
        }
    }

    // a flat arrow from `from` to `to` lying in the plane with this normal; the head at most half the length
    public void Arrow(Vector3 from, Vector3 to, Vector3 normal, float width, float headWidth, float headLength, Color32 color) {
        Vector3 along = to - from;
        float length = along.magnitude;
        if (length < 1e-5f) return;
        Vector3 dir = along / length;
        Vector3 across = Vector3.Cross(normal, dir).normalized;
        float head = Mathf.Min(headLength, 0.5f * length);
        Vector3 neck = to - dir * head;
        Quad(from - across * width / 2, neck - across * width / 2, neck + across * width / 2, from + across * width / 2, color);
        int i = vertices.Count;
        vertices.Add(neck - across * headWidth / 2); vertices.Add(to); vertices.Add(neck + across * headWidth / 2);
        for (int k = 0; k < 3; k++) colors.Add(color);
        triangles.AddRange(new[] { i, i + 1, i + 2 });
    }

    public static Color32 Grey(float brightness, byte alpha = 255) {
        byte v = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(brightness));
        return new Color32(v, v, v, alpha);
    }
}
