using System.Collections.Generic;
using UnityEngine;


// Thin ribbons drawn into one mesh every frame (the helpers' lines on the glass: the curves, the ticks, the red ball's
// path). Unlike Newtons Eimer's (BucketLines, which face the eye), these lie flat in the board's plane, in the mesh's
// own coordinates (the helpers are children of the board). Vertex colours, for the material Noir/Line.
public class GaltonLines {
    private readonly Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color32> colors = new List<Color32>();
    private readonly List<int> triangles = new List<int>();
    public float Z;                                                             // the plane: just in front of the glass

    public GaltonLines(MeshFilter filter, string name, float z) {
        mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;
        Z = z;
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

    private Vector3 P(Vector2 p) => new Vector3(p.x, p.y, Z);

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color) {
        int i = vertices.Count;
        vertices.Add(P(a)); vertices.Add(P(b)); vertices.Add(P(c)); vertices.Add(P(d));
        for (int k = 0; k < 4; k++) colors.Add(color);
        triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
    }

    public void Segment(Vector2 from, Vector2 to, float width, Color32 color) {
        Vector2 along = to - from;
        if (along.sqrMagnitude < 1e-12f) return;
        Vector2 across = new Vector2(-along.y, along.x).normalized * (width / 2);
        Quad(from - across, to - across, to + across, from + across, color);
    }

    // a polyline; dashed if dash > 0 (each run at least 0.01 mm, the lesson of BucketLines: a run a rounding error short
    // of the period no longer moved on, and the loop hung the page)
    public void Polyline(IList<Vector2> points, float width, Color32 color, float dash = 0f, float gap = 0f) {
        float period = dash + gap, travelled = 0f;
        for (int i = 0; i + 1 < points.Count; i++) {
            Vector2 a = points[i], b = points[i + 1];
            float length = Vector2.Distance(a, b);
            if (dash <= 0f) { Segment(a, b, width, color); continue; }
            float s = 0f;
            while (s < length) {
                float phase = Mathf.Repeat(travelled + s, period);
                bool on = phase < dash;
                float run = Mathf.Max(1e-5f, Mathf.Min((on ? dash : period) - phase, length - s));
                if (on) Segment(Vector2.Lerp(a, b, s / length), Vector2.Lerp(a, b, Mathf.Min(1f, (s + run) / length)), width, color);
                s += run;
            }
            travelled += length;
        }
    }

    // a ring (a lit pin): `segments` pieces round a centre
    public void Ring(Vector2 centre, float radius, float width, Color32 color, int segments = 16) {
        for (int i = 0; i < segments; i++) {
            float a0 = 2 * Mathf.PI * i / segments, a1 = 2 * Mathf.PI * (i + 1) / segments;
            Vector2 p0 = centre + radius * new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
            Vector2 p1 = centre + radius * new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
            Vector2 n0 = (p0 - centre).normalized * (width / 2), n1 = (p1 - centre).normalized * (width / 2);
            Quad(p0 - n0, p1 - n1, p1 + n1, p0 + n0, color);
        }
    }

    public static Color32 Grey(float brightness) {
        byte v = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(brightness));
        return new Color32(v, v, v, 255);
    }

    public static Color32 Scale(Color32 c, float f) =>
        new Color32((byte)(c.r * Mathf.Clamp01(f)), (byte)(c.g * Mathf.Clamp01(f)), (byte)(c.b * Mathf.Clamp01(f)), 255);
}
