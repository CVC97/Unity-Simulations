using System;
using TMPro;
using UnityEngine;


// The Talbot carpet laid into the beam (plan §4.7): a sheet in the vertical plane through the axis, each column at its
// object position z, spanning the cone (the detector's window projected back to that z). The carpet's strip of a few
// periods is a rectangle in lattice coordinates, so in the beam it is a wedge with its apex at the source, the same
// shape as the cone: stretched across by the factor the screen states, it fills the cone exactly (a strip of 40 µm at
// the lattice would be invisible). Faint and additive, as the Dipol's field plane.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GinixCarpetSheet : MonoBehaviour {
    [SerializeField] private GinixController controller;
    [SerializeField] private TextMeshPro caption;                               // "quer 500-fach gedehnt", at the sheet's far end
    [SerializeField] private Transform captionHolder;

    private Mesh mesh;
    private Texture2D texture;
    private int shownResult = -1;

    void Awake() {
        mesh = new Mesh { name = "CarpetSheet" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    void OnEnable() => shownResult = -1;

    void LateUpdate() {
        GinixCarpetResult c = controller.CarpetResult;
        if (c == null || c.Mode != "object" || shownResult == controller.Results) return;
        shownResult = controller.Results;
        Build(c);
    }

    private void Build(GinixCarpetResult c) {
        int cols = c.Columns, rows = c.Rows;
        if (texture == null || texture.width != cols || texture.height != rows) {
            texture = new Texture2D(cols, rows, TextureFormat.RGBA32, true) { name = "CarpetSheet", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            GetComponent<MeshRenderer>().material.SetTexture("_MainTex", texture);
        }
        // contrast as on the monitor (percentiles), in inferno; row 0 at the top → the texture's top
        var sorted = new float[c.Carpet.Length];
        int count = 0;
        foreach (float v in c.Carpet) if (!float.IsNaN(v)) sorted[count++] = v;
        Array.Sort(sorted, 0, count);
        float a = count > 0 ? sorted[(int)(0.005 * (count - 1))] : 0, b = count > 0 ? sorted[(int)(0.995 * (count - 1))] : 1;
        float scale = 1f / Mathf.Max(1e-6f, b - a);
        var bytes = new byte[4 * cols * rows];
        for (int r = 0; r < rows; r++) {
            for (int col = 0; col < cols; col++) {
                float v = c.Carpet[r * cols + col];
                int k = 4 * ((rows - 1 - r) * cols + col);
                if (float.IsNaN(v)) continue;                                   // black: adds nothing
                int g = 3 * (int)(255 * Mathf.Clamp01((v - a) * scale));
                bytes[k] = GinixInferno.Rgb[g];
                bytes[k + 1] = GinixInferno.Rgb[g + 1];
                bytes[k + 2] = GinixInferno.Rgb[g + 2];
                bytes[k + 3] = 255;
            }
        }
        texture.SetPixelData(bytes, 0);
        texture.Apply(true);

        // a strip of quads, one per column, from the cone's lower edge to its upper edge
        double zD = controller.DetectorZ;
        var vertices = new Vector3[2 * cols];
        var uv = new Vector2[2 * cols];
        var normals = new Vector3[2 * cols];
        for (int col = 0; col < cols; col++) {
            float x = (float)c.Positions[col];
            float h = (float)(GinixLayout.WindowHalf * c.Positions[col] / zD);
            float u = (col + 0.5f) / cols;
            vertices[2 * col] = new Vector3(x, GinixLayout.BeamY - h, 0f);
            vertices[2 * col + 1] = new Vector3(x, GinixLayout.BeamY + h, 0f);
            uv[2 * col] = new Vector2(u, 0f);
            uv[2 * col + 1] = new Vector2(u, 1f);
            normals[2 * col] = normals[2 * col + 1] = Vector3.back;
        }
        var triangles = new int[6 * (cols - 1)];
        for (int col = 0; col < cols - 1; col++) {
            int i = 2 * col, t = 6 * col;
            triangles[t] = i; triangles[t + 1] = i + 1; triangles[t + 2] = i + 2;
            triangles[t + 3] = i + 1; triangles[t + 4] = i + 3; triangles[t + 5] = i + 2;
        }
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        // the stretch: the window (61.6 mm at the detector) over the strip's width, both projected to the same plane
        double stretch = 2 * GinixLayout.WindowHalf * controller.Lattice.z / (zD * c.StripLattice);
        if (caption != null) {
            caption.text = "quer " + GinixFormat.Sig(stretch, 2) + "-fach gedehnt";
            float xEnd = (float)c.Positions[cols - 1];
            captionHolder.localPosition = new Vector3(xEnd, GinixLayout.BeamY + (float)(GinixLayout.WindowHalf * xEnd / zD) + 0.025f, 0f);
        }
    }
}
