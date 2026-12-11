using System.Collections.Generic;
using UnityEngine;


// Bahn (cloud_chamber_plan.md §4.5): where the fresh tracks run outside the layer, as faint lines: a muon's whole
// straight path through the hood (from above, through the layer, into the plate), so a short stub reads as a steep
// track; the parts of an electron's (or an alpha's) path above the layer. And the measurement's own drawing, not a
// helper: the circle fitted to a measured electron in the field, red, in the layer. Lines (MeshTopology.Lines,
// Noir/Line with vertex colours, additive), rebuilt every frame.
public class CloudPaths : MonoBehaviour {
    [SerializeField] private CloudController controller;
    [SerializeField] private MeshFilter pathsMesh;                              // Noir/Line, additive, vertex colours
    [SerializeField] private MeshFilter circleMesh;                             // Noir/Line, the marker's red
    [SerializeField] private int maxTracks = 60;
    [SerializeField] private Color pathColor = new Color(0.32f, 0.33f, 0.35f, 1f);

    public bool ShowPaths { get; set; }

    private Mesh paths, circle;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> indices = new List<int>();
    private TrackMeasurement drawn;

    void Awake() {
        paths = new Mesh { name = "Paths", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        paths.MarkDynamic();
        pathsMesh.sharedMesh = paths;
        circle = new Mesh { name = "FittedCircle" };
        circleMesh.sharedMesh = circle;
    }

    void LateUpdate() {
        BuildPaths();
        BuildCircle();
    }

    private void BuildPaths() {
        vertices.Clear();
        colors.Clear();
        indices.Clear();
        if (ShowPaths && controller.Model != null) {
            IReadOnlyList<CloudController.LiveTrack> live = controller.Live;
            int count = 0;
            for (int i = live.Count - 1; i >= 0 && count < maxTracks; i--) {
                CloudTrack t = live[i].Track;
                float bright = controller.Brightness(t);
                if (bright < 0.03f || live[i].Visible <= 0) continue;
                count++;
                Color c = pathColor * bright;
                if (t.IsMuon) {
                    // the whole chord, a little into the plate
                    Vec3d a = t.Points[0], b = t.End, d = (b - a).Normalized();
                    if (b.Y <= 1e-6 && d.Y < 0) b = b + d * (0.004 / -d.Y);
                    Line(controller.ToLocal(a), controller.ToLocal(b), c);
                    continue;
                }
                foreach (CloudTrack member in t.Family()) {
                    for (int k = 0; k + 1 < member.Points.Count; k++) {
                        Vec3d a = member.Points[k], b = member.Points[k + 1];
                        if (CloudGeometry.InLayer((a + b) * 0.5)) continue;
                        Line(controller.ToLocal(a), controller.ToLocal(b), c);
                    }
                }
            }
        }
        paths.Clear();
        paths.SetVertices(vertices);
        paths.SetColors(colors);
        paths.SetIndices(indices, MeshTopology.Lines, 0, false);
        paths.bounds = new Bounds(new Vector3(0, 0.1f, 0), new Vector3(0.6f, 0.4f, 0.6f));
    }

    private void Line(Vector3 a, Vector3 b, Color c) {
        indices.Add(vertices.Count);
        vertices.Add(a);
        colors.Add(c);
        indices.Add(vertices.Count);
        vertices.Add(b);
        colors.Add(c);
    }

    // the fitted circle of the measured track (an electron in the field), in the middle of the layer
    private void BuildCircle() {
        TrackMeasurement m = controller.Measurement;
        if (m == drawn) return;
        drawn = m;
        circle.Clear();
        if (m == null || m.RadiusCm <= 0 || m.RadiusCm > 50) return;
        var v = new List<Vector3>();
        var idx = new List<int>();
        const int segments = 96;
        double r = m.RadiusCm / 100, y = CloudGeometry.LayerThickness / 2;
        for (int i = 0; i < segments; i++) {
            // dashed: every other segment
            if (i % 2 == 1) continue;
            for (int k = 0; k < 2; k++) {
                double a = 2 * System.Math.PI * (i + k) / segments;
                v.Add(controller.ToLocal(new Vec3d(m.CentreX + r * System.Math.Cos(a), y, m.CentreZ + r * System.Math.Sin(a))));
                idx.Add(v.Count - 1);
            }
        }
        circle.SetVertices(v);
        circle.SetIndices(idx, MeshTopology.Lines, 0);
    }
}
