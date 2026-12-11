using System.Collections.Generic;
using UnityEngine;


// Feld (cloud_chamber_plan.md §4.5): the magnet's field as ⊙ (up, out of the plate) and ⊗ (down) on a 2.5 cm grid on
// the plate, the size ∝ √B (the Dipol's symbols), hidden where they would be below a readable size. Lines on the plate,
// rebuilt when the field changes.
public class CloudFieldSymbols : MonoBehaviour {
    [SerializeField] private CloudController controller;
    [SerializeField] private MeshFilter meshFilter;
    [SerializeField] private float spacing = 0.025f;                            // m
    [SerializeField] private float maxRadius = 0.0095f;                         // m, at the strongest field on the grid
    [SerializeField] private float minRadius = 0.0022f;
    [SerializeField] private float height = 0.0008f;                            // m above the plate

    public bool Show { get; set; }

    private Mesh mesh;
    private double builtFor = double.NaN;
    private bool builtShown;

    void Awake() {
        mesh = new Mesh { name = "FieldSymbols" };
        meshFilter.sharedMesh = mesh;
    }

    void LateUpdate() {
        CloudChamberModel model = controller.Model;
        if (model == null) return;
        double strength = model.Field.Strength;
        bool shown = Show && strength != 0;
        if (shown == builtShown && strength == builtFor) return;
        builtShown = shown;
        builtFor = strength;
        mesh.Clear();
        if (!shown) return;

        var v = new List<Vector3>();
        var idx = new List<int>();
        double h = CloudGeometry.PlateHalf, y = CloudGeometry.LayerThickness / 2;
        int n = (int)(2 * h / spacing);
        var values = new double[n, n];
        double strongest = 0;
        for (int i = 0; i < n; i++) {
            for (int j = 0; j < n; j++) {
                var p = new Vec3d(-h + (i + 0.5) * spacing, y, -h + (j + 0.5) * spacing);
                values[i, j] = model.Field.At(p).Y;
                strongest = System.Math.Max(strongest, System.Math.Abs(values[i, j]));
            }
        }
        if (strongest <= 0) return;
        for (int i = 0; i < n; i++) {
            for (int j = 0; j < n; j++) {
                float r = maxRadius * Mathf.Sqrt((float)(System.Math.Abs(values[i, j]) / strongest));
                if (r < minRadius) continue;
                var centre = controller.ToLocal(new Vec3d(-h + (i + 0.5) * spacing, height, -h + (j + 0.5) * spacing));
                Ring(v, idx, centre, r, 24);
                if (values[i, j] > 0) Ring(v, idx, centre, 0.16f * r, 8);       // ⊙: the arrow's point, coming up
                else {                                                          // ⊗: its feathers, going down
                    float d = 0.62f * r;
                    Segment(v, idx, centre + new Vector3(-d, 0, -d), centre + new Vector3(d, 0, d));
                    Segment(v, idx, centre + new Vector3(-d, 0, d), centre + new Vector3(d, 0, -d));
                }
            }
        }
        mesh.SetVertices(v);
        mesh.SetIndices(idx, MeshTopology.Lines, 0);
    }

    private static void Ring(List<Vector3> v, List<int> idx, Vector3 c, float r, int segments) {
        for (int k = 0; k < segments; k++) {
            float a0 = 2 * Mathf.PI * k / segments, a1 = 2 * Mathf.PI * (k + 1) / segments;
            Segment(v, idx, c + new Vector3(r * Mathf.Cos(a0), 0, r * Mathf.Sin(a0)), c + new Vector3(r * Mathf.Cos(a1), 0, r * Mathf.Sin(a1)));
        }
    }

    private static void Segment(List<Vector3> v, List<int> idx, Vector3 a, Vector3 b) {
        idx.Add(v.Count);
        v.Add(a);
        idx.Add(v.Count);
        v.Add(b);
    }
}
