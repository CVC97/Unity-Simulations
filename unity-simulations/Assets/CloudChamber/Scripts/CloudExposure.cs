using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


// The long exposure (cloud_chamber_plan.md §4.6, Belichtung Langzeit): as a photograph with an open shutter, every
// track that forms is added to an image of the plate seen from above (a render texture, half floats where the device
// has them, so thousands of faint stamps add up without banding); a quad on the plate shows it, the live droplets on
// top. Each droplet is stamped once, as a soft dot (Noir/CloudStamp draws straight in the texture's coordinates); the
// picture saturates gently (Noir/CloudPhoto, 1 − e^−x), as film does. Neustart clears it.
public class CloudExposure : MonoBehaviour {
    [SerializeField] private Material stampMaterial;
    [SerializeField] private Renderer photo;                                    // the quad on the plate (Noir/CloudPhoto)
    [SerializeField] private int resolution = 1024;
    [SerializeField] private float dotPixels = 1.4f;                            // a stamp's radius
    [SerializeField] private float stampBrightness = 0.08f;
    [SerializeField] private int maxPerFrame = 60000;

    private RenderTexture texture;
    private Mesh mesh;
    private CommandBuffer commands;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> indices = new List<int>();
    private bool clearPending = true;
    private bool on;

    public double Seconds { get; private set; }                                 // simulated time exposed since the last clear
    public bool On => on;

    void Awake() {
        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
        texture = new RenderTexture(resolution, resolution, 0, format) { name = "Exposure", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        texture.Create();
        mesh = new Mesh { name = "Stamps", indexFormat = IndexFormat.UInt32 };
        mesh.MarkDynamic();
        commands = new CommandBuffer { name = "Exposure" };
        if (photo != null) {
            photo.material.SetTexture("_MainTex", texture);                     // its own instance
            photo.enabled = false;
        }
    }

    public void SetOn(bool value) {
        on = value;
        if (photo != null) photo.enabled = value;
    }

    // the time the shutter has been open (the controller adds the simulated time while it is on)
    public void Expose(double seconds) {
        if (on) Seconds += seconds;
    }

    public void Clear() {
        clearPending = true;
        Seconds = 0;
        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        indices.Clear();
    }

    // droplets into the picture (physics frame: x, z over the plate)
    public void Stamp(List<DropletSeed> seeds, int from, int count) {
        if (!on) return;
        float h = (float)CloudGeometry.PlateHalf;
        float r = 2f * dotPixels / resolution;
        for (int i = from; i < from + count && vertices.Count / 4 < maxPerFrame; i++) {
            DropletSeed s = seeds[i];
            float u = ((float)s.Position.X + h) / (2 * h), v = (-(float)s.Position.Z + h) / (2 * h);   // Unity z = −z
            float x = 2 * u - 1, y = 2 * v - 1;
            var c = new Color(s.Brightness * stampBrightness * (float)CloudGeometry.Sensitivity(s.Position.Y), 0, 0, 1);
            int k = vertices.Count;
            vertices.Add(new Vector3(x - r, y - r, 0)); uvs.Add(new Vector2(-1, -1));
            vertices.Add(new Vector3(x + r, y - r, 0)); uvs.Add(new Vector2(1, -1));
            vertices.Add(new Vector3(x + r, y + r, 0)); uvs.Add(new Vector2(1, 1));
            vertices.Add(new Vector3(x - r, y + r, 0)); uvs.Add(new Vector2(-1, 1));
            colors.Add(c); colors.Add(c); colors.Add(c); colors.Add(c);
            indices.Add(k); indices.Add(k + 2); indices.Add(k + 1);
            indices.Add(k); indices.Add(k + 3); indices.Add(k + 2);
        }
    }

    void LateUpdate() {
        if (!clearPending && vertices.Count == 0) return;
        commands.Clear();
        commands.SetRenderTarget(texture);
        if (clearPending) commands.ClearRenderTarget(false, true, Color.clear);
        clearPending = false;
        if (vertices.Count > 0 && stampMaterial != null) {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4);
            commands.DrawMesh(mesh, Matrix4x4.identity, stampMaterial, 0, 0);
        }
        Graphics.ExecuteCommandBuffer(commands);
        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        indices.Clear();
    }

    void OnDestroy() {
        if (texture != null) texture.Release();
        if (mesh != null) Destroy(mesh);
        commands?.Release();
    }
}
