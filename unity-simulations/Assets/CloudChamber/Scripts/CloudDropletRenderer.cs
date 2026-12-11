using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;


// Draws the droplets (cloud_chamber_plan.md §4.2): one mesh of camera-facing quads, a ring buffer of `capacity`
// droplets; a droplet is written once when it forms and then lives on the GPU alone (Noir/CloudDroplet): its age from
// the simulation's clock, growing, sinking, drifting, spreading and fading, lit by the band of light across the plate.
// Only the new droplets are uploaded each frame. The pause freezes them (the clock stops); the Tempo runs them. A
// picked track's droplets are rewritten red and held (they don't fade while measured).
// No GameObject per droplet and no instancing: WebGL 2 has no structured buffers, and the droplets' own data (birth,
// life, drift) would not fit an instance matrix; four vertices per droplet is 15 MB for 65 536 of them.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CloudDropletRenderer : MonoBehaviour {
    [SerializeField] private int capacity = 65536;
    [SerializeField] private float period = 512f;                              // s: the clock in the shader wraps (float precision)

    [StructLayout(LayoutKind.Sequential)]
    private struct Vertex {
        public Vector3 position;                                                // the chamber's local frame (Unity: z flipped)
        public Vector4 a;                                                       // corner x, corner y, birth (mod period), life
        public Vector4 b;                                                       // size, brightness, sink, seed
        public Vector4 c;                                                       // drift x, drift z, flags (1 held, 2 held + red), spread
    }

    private Mesh mesh;
    private Vertex[] vertices;
    private Material material;
    private long head;                                                          // droplets written so far (absolute)
    private int dirtyLo = int.MaxValue, dirtyHi = -1;                           // droplet indices to upload this frame
    private readonly List<(int lo, int hi)> pendingRanges = new List<(int, int)>();
    private static readonly int TimeId = Shader.PropertyToID("_CloudTime"), PeriodId = Shader.PropertyToID("_Period");
    private static readonly Vector2[] Corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };

    public int Capacity => capacity;
    public long Written => head;
    public float Period => period;

    // a block of droplets in the ring: where it starts (absolute) and how many
    public struct Range {
        public long Start;
        public int Count;
        public bool Valid(CloudDropletRenderer r) => Count > 0 && r.head - Start <= r.capacity;
    }


    void Awake() {
        material = GetComponent<MeshRenderer>().sharedMaterial;
        mesh = new Mesh { name = "Droplets" };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertexBufferParams(capacity * 4,
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4));
        vertices = new Vertex[capacity * 4];
        var indices = new int[capacity * 6];
        for (int i = 0; i < capacity; i++) {
            int v = 4 * i, k = 6 * i;
            indices[k] = v; indices[k + 1] = v + 2; indices[k + 2] = v + 1;
            indices[k + 3] = v; indices[k + 4] = v + 3; indices[k + 5] = v + 2;
            for (int c = 0; c < 4; c++) vertices[v + c].a = new Vector4(Corners[c].x, Corners[c].y, 0, 0);
        }
        mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length);
        mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
        mesh.SetIndexBufferData(indices, 0, 0, indices.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        var bounds = new Bounds(new Vector3(0, 0.1f, 0), new Vector3(0.6f, 0.4f, 0.6f));
        mesh.subMeshCount = 1;
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length) { bounds = bounds, vertexCount = vertices.Length },
                        MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        mesh.bounds = bounds;
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    // the droplets of one track (or the drizzle), formed after `time` (s of the simulation); returns their block
    public Range Add(List<DropletSeed> seeds, int from, int count, double time) {
        if (count <= 0) return default;
        count = Mathf.Min(count, capacity);
        int at = (int)(head % capacity);
        if (at + count > capacity) {                                            // keep a block contiguous: wrap to the start
            head += capacity - at;
            at = 0;
        }
        var range = new Range { Start = head, Count = count };
        for (int i = 0; i < count; i++) Write(at + i, seeds[from + i], time);
        head += count;
        Dirty(at, at + count - 1);
        return range;
    }

    private void Write(int index, DropletSeed s, double time) {
        float birth = (float)((time + s.Delay) % period);
        var position = new Vector3((float)s.Position.X, (float)s.Position.Y, -(float)s.Position.Z);
        var b = new Vector4(s.Size, s.Brightness, s.Sink, s.Seed);
        var c = new Vector4(s.DriftX, -s.DriftZ, 0, s.Spread);
        int v = 4 * index;
        for (int k = 0; k < 4; k++) {
            vertices[v + k].position = position;
            vertices[v + k].a = new Vector4(Corners[k].x, Corners[k].y, birth, s.Life);
            vertices[v + k].b = b;
            vertices[v + k].c = c;
        }
    }

    // a picked track: its droplets held and red (`on`), or let go: fading from where they stand now
    public void Hold(Range range, bool on, double time) {
        if (!range.Valid(this)) return;
        int at = (int)(range.Start % capacity);
        for (int i = 0; i < range.Count; i++) {
            int v = 4 * (at + i);
            float life = vertices[v].a.w;
            float flags = on ? 2 : 0;
            // let go: as if it had lived 55 % of its life (where the held ones stand), so it fades from now
            float birth = on ? vertices[v].a.z : (float)((time - 0.55 * life) % period + period) % period;
            for (int k = 0; k < 4; k++) {
                vertices[v + k].c.z = flags;
                vertices[v + k].a.z = birth;
            }
        }
        Dirty(at, at + range.Count - 1);
    }

    // everything gone (Neustart)
    public void Clear() {
        for (int i = 0; i < vertices.Length; i++) vertices[i].a.w = 0;
        head = 0;
        Dirty(0, capacity - 1);
    }

    private void Dirty(int lo, int hi) {
        if (dirtyHi >= 0 && (lo > dirtyHi + 1 || hi < dirtyLo - 1)) {
            pendingRanges.Add((dirtyLo, dirtyHi));                              // a separate block (after a wrap)
            dirtyLo = lo;
            dirtyHi = hi;
            return;
        }
        dirtyLo = Mathf.Min(dirtyLo, lo);
        dirtyHi = Mathf.Max(dirtyHi, hi);
    }

    // the clock the droplets age by (the simulation's time; it stops in the pause)
    public void SetTime(double time) {
        if (material != null) {
            material.SetFloat(TimeId, (float)(time % period));
            material.SetFloat(PeriodId, period);
        }
    }

    void LateUpdate() {
        const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
        if (dirtyHi >= 0) pendingRanges.Add((dirtyLo, dirtyHi));
        foreach ((int lo, int hi) in pendingRanges) {
            mesh.SetVertexBufferData(vertices, 4 * lo, 4 * lo, 4 * (hi - lo + 1), 0, flags);
        }
        pendingRanges.Clear();
        dirtyLo = int.MaxValue;
        dirtyHi = -1;
    }

    void OnDestroy() {
        if (mesh != null) Destroy(mesh);
    }
}
