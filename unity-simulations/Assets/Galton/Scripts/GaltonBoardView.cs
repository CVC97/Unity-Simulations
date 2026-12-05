using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;


// The parts of the board that depend on the number of rows, rebuilt for every run (galton_plan.md §2: one scene, the
// pin field rebuilt per preset): the pins (dark steel, from the back panel to the glass), the bins' dividers, the guide
// walls from the neck to the outermost dividers, the hopper's funnel and the gate under its neck, the bin numbers k
// under the bins; the bead rail only in the sample mode. All in the board's coordinates (this object sits on the Board).
public class GaltonBoardView : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private MeshFilter pins;                                  // dark steel
    [SerializeField] private MeshFilter walls;                                 // steel: dividers, guide walls, funnel
    [SerializeField] private Transform gate;                                   // the slide under the neck (a unit cube, scaled)
    [SerializeField] private GameObject rail;                                  // the bead rail with its scale (Stichprobe)
    [SerializeField] private MeshFilter railTicks;                             // the rail's scale on the glass (a tick per bin number)
    [SerializeField] private Transform[] railNumbers;                          // holders of TextMeshPro numbers, a pool
    [SerializeField] private Transform[] binNumbers;                           // holders of TextMeshPro numbers, a pool
    [SerializeField] private float depth = 0.0044f;                            // from the back panel to the glass
    [SerializeField] private float gateTravel = 0.009f;                        // m the slide moves aside when open

    private Mesh pinMesh, wallMesh, railMesh;
    private GaltonBoard board;
    private float gateOpenness;
    private int lastReleased;
    private float sinceRelease = 10f;

    public GaltonBoard Board => board;


    public void Build(GaltonMachine machine) {
        GaltonBoard b = machine.Board;
        bool samples = machine.Settings.SampleMode;
        board = b;
        if (pinMesh == null) {
            pinMesh = new Mesh { name = "Pins", indexFormat = IndexFormat.UInt32 };
            wallMesh = new Mesh { name = "Walls", indexFormat = IndexFormat.UInt32 };
            railMesh = new Mesh { name = "RailTicks" };
            pins.sharedMesh = pinMesh;
            walls.sharedMesh = wallMesh;
            railTicks.sharedMesh = railMesh;
        }
        BuildPins();
        BuildWalls();
        if (rail != null) rail.SetActive(samples);
        if (samples) BuildRailScale(machine);

        for (int k = 0; k < binNumbers.Length; k++) {
            bool on = k < b.Bins;
            binNumbers[k].gameObject.SetActive(on);
            if (!on) continue;
            binNumbers[k].localPosition = new Vector3((float)b.BinCentre(k), (float)(GaltonGeometry.SlideBottom + GaltonGeometry.SlideHeight / 2), binNumbers[k].localPosition.z);
            TextMeshPro text = binNumbers[k].GetComponentInChildren<TextMeshPro>(true);
            if (text != null) text.text = k.ToString();
        }
        float y = (float)(b.Neck.Y - GaltonGeometry.GateBelowNeck - GaltonGeometry.GateThickness / 2);
        gate.localPosition = new Vector3(0f, y, 0f);
        gate.localScale = new Vector3((float)GaltonGeometry.NeckWidth + 0.006f, (float)GaltonGeometry.GateThickness, depth);
        gateOpenness = 0f;
    }

    // the slide follows the gate: open while the gate is, and briefly for a single ball
    void Update() {
        if (board == null || controller.Machine == null) return;
        GaltonMachine m = controller.Machine;
        if (m.Released != lastReleased) {
            lastReleased = m.Released;
            sinceRelease = 0f;
        }
        sinceRelease += Time.deltaTime;
        bool open = !controller.Flipping && (m.GateOpen || sinceRelease < 0.12f);
        gateOpenness = Mathf.MoveTowards(gateOpenness, open ? 1f : 0f, Time.deltaTime / 0.08f);
        Vector3 p = gate.localPosition;
        gate.localPosition = new Vector3(gateOpenness * gateTravel, p.y, p.z);
    }


    // the rail's magnified scale under its ledge: a tick at every bin number, a short one at every half, numbered
    private void BuildRailScale(GaltonMachine m) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        float z = railTicks.transform.localPosition.z, top = (float)GaltonGeometry.RailY - 0.0155f;
        double centre = m.Board.Rows * m.Settings.P;
        int first = (int)System.Math.Ceiling(centre - 6), used = 0;
        for (double k = first; k <= centre + 6; k += 0.5) {
            float x = (float)m.RailX(k);
            if (Mathf.Abs(x) > GaltonGeometry.RailHalfWidth) continue;
            bool whole = System.Math.Abs(k - System.Math.Round(k)) < 1e-9;
            float half = whole ? 0.00035f : 0.00022f, length = whole ? 0.003f : 0.0016f;
            Quad(v, n, tri, new Vector3(x - half, top - length, 0f), new Vector3(x + half, top - length, 0f), new Vector3(x + half, top, 0f), new Vector3(x - half, top, 0f), Vector3.back);
            if (whole && used < railNumbers.Length) {
                railNumbers[used].gameObject.SetActive(true);
                railNumbers[used].localPosition = new Vector3(x, top - 0.0058f, railNumbers[used].localPosition.z);
                TextMeshPro text = railNumbers[used].GetComponentInChildren<TextMeshPro>(true);
                if (text != null) text.text = ((int)System.Math.Round(k)).ToString();
                used++;
            }
        }
        for (int i = used; i < railNumbers.Length; i++) railNumbers[i].gameObject.SetActive(false);
        Fill(railMesh, v, n, tri);
    }


    // ---- meshes ----

    private void BuildPins() {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        const int sides = 12;
        float r = (float)GaltonGeometry.PinRadius, z0 = -depth / 2, z1 = depth / 2;
        for (int row = 0; row < board.Rows; row++) {
            for (int j = 0; j <= row; j++) {
                Vec2d c = board.Pin(row, j);
                var centre = new Vector3((float)c.X, (float)c.Y, 0f);
                int start = v.Count;
                for (int s = 0; s <= sides; s++) {
                    float a = 2 * Mathf.PI * s / sides;
                    var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    v.Add(centre + radial * r + Vector3.forward * z0);
                    v.Add(centre + radial * r + Vector3.forward * z1);
                    n.Add(radial);
                    n.Add(radial);
                }
                for (int s = 0; s < sides; s++) {
                    int i = start + 2 * s;
                    tri.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                }
                // the front end, towards the glass (the back end sits on the panel, never seen)
                int cap = v.Count;
                v.Add(centre + Vector3.forward * z0);
                n.Add(Vector3.back);
                for (int s = 0; s <= sides; s++) {
                    float a = 2 * Mathf.PI * s / sides;
                    v.Add(centre + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r + Vector3.forward * z0);
                    n.Add(Vector3.back);
                }
                for (int s = 0; s < sides; s++) tri.AddRange(new[] { cap, cap + 1 + s + 1, cap + 1 + s });
            }
        }
        Fill(pinMesh, v, n, tri);
    }

    private void BuildWalls() {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        float t = (float)GaltonGeometry.WallThickness;
        // the dividers: the outer two close the outermost bins
        for (int i = 0; i <= board.Bins; i++) {
            float x = (float)board.DividerX(i);
            Plate(v, n, tri, new Vector2(x, (float)GaltonGeometry.BinFloor), new Vector2(x, (float)GaltonGeometry.BinTop), t);
        }
        // the guide walls: from the neck's edges to the outermost dividers' tops
        for (int side = -1; side <= 1; side += 2) {
            Vec2d a = board.WallTop(side), b = board.WallBottom(side);
            Plate(v, n, tri, new Vector2((float)a.X, (float)a.Y), new Vector2((float)b.X, (float)b.Y), t);
            Plate(v, n, tri, new Vector2((float)b.X, (float)b.Y), new Vector2((float)b.X, (float)GaltonGeometry.BinTop), t);
        }
        // the hopper's funnel: from the neck up and out, a little thicker
        for (int side = -1; side <= 1; side += 2) {
            var neck = new Vector2(side * (float)(GaltonGeometry.NeckWidth / 2 + 0.0005), (float)board.Neck.Y);
            var top = new Vector2(side * (float)(GaltonGeometry.HopperTopWidth / 2 + 0.0005), (float)board.HopperTop);
            Plate(v, n, tri, neck, top, 0.001f);
        }
        Fill(wallMesh, v, n, tri);
    }

    // a thin plate from a to b in the board's plane, `thickness` across, the full depth from the panel to the glass
    private void Plate(List<Vector3> v, List<Vector3> n, List<int> tri, Vector2 a, Vector2 b, float thickness) {
        Vector2 along = (b - a).normalized;
        var across = new Vector2(-along.y, along.x) * (thickness / 2);
        float z0 = -depth / 2, z1 = depth / 2;
        Vector3 P(Vector2 p, float z) => new Vector3(p.x, p.y, z);
        // the faces: front (towards the glass), the two long sides, the two ends
        Quad(v, n, tri, P(a - across, z0), P(b - across, z0), P(b + across, z0), P(a + across, z0), Vector3.back);
        Quad(v, n, tri, P(a + across, z0), P(b + across, z0), P(b + across, z1), P(a + across, z1), new Vector3(across.x, across.y, 0f).normalized);
        Quad(v, n, tri, P(a - across, z1), P(b - across, z1), P(b - across, z0), P(a - across, z0), -new Vector3(across.x, across.y, 0f).normalized);
        Quad(v, n, tri, P(b - across, z0), P(b - across, z1), P(b + across, z1), P(b + across, z0), new Vector3(along.x, along.y, 0f));
        Quad(v, n, tri, P(a + across, z0), P(a + across, z1), P(a - across, z1), P(a - across, z0), -new Vector3(along.x, along.y, 0f));
    }

    // a quad whose triangles face along `normal` (wound for Unity's clockwise front faces)
    private static void Quad(List<Vector3> v, List<Vector3> n, List<int> tri, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal) {
        int i = v.Count;
        v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
        for (int k = 0; k < 4; k++) n.Add(normal);
        Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
        if (Vector3.Dot(cross, normal) > 0) tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        else tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
    }

    private static void Fill(Mesh mesh, List<Vector3> v, List<Vector3> n, List<int> tri) {
        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
    }
}
