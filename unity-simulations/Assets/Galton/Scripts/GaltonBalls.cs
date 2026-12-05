using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


// Draws the thousands of steel balls (galton_plan.md §4.2): one low-poly sphere, GPU-instanced in chunks of 1023
// (Graphics.RenderMeshInstanced), no GameObject per ball. The hopper's heap, the balls in flight, the pile in the bins,
// the balls running back during the turn-over, and the beads on the rail. Balls deep in a pile or in the hopper's heap
// take a darker material (they shade each other); the followed ball is red. No shadows from the balls (the spot's
// shadow map with 3000 instances is the cost on phones); they receive the pins' and the frame's.
public class GaltonBalls : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private Mesh sphere;                                       // radius 0.5
    [SerializeField] private Material steel;                                    // instancing on
    [SerializeField] private Material deep;                                     // darker: inside a pile or the heap
    [SerializeField] private Material red;                                      // the followed ball
    [SerializeField] private Material bead;                                     // the samples' means
    [SerializeField] private int deepLayers = 3;                                // layers under a pile's top that count as deep
    [SerializeField] private int litHopperBalls = 140;                          // the heap's top rows

    private const int Chunk = 1023;
    private Matrix4x4[] steelBuffer = new Matrix4x4[4096], deepBuffer = new Matrix4x4[4096], beadBuffer = new Matrix4x4[512];
    private int steelCount, deepCount, beadCount;
    private Matrix4x4 board;
    private Quaternion boardRotation;
    private Vector3 ballScale, beadScale;

    public Vector3 RedPosition { get; private set; }                            // world; for the path display
    public bool RedVisible { get; private set; }


    void LateUpdate() {
        GaltonMachine m = controller.Machine;
        if (m == null) return;
        board = transform.localToWorldMatrix;
        boardRotation = transform.rotation;
        float scale = transform.lossyScale.x;
        ballScale = Vector3.one * (float)GaltonGeometry.BallDiameter * scale;
        beadScale = Vector3.one * (float)GaltonGeometry.BeadDiameter * scale;
        steelCount = deepCount = beadCount = 0;
        RedVisible = false;
        double t = m.Time;
        GaltonBoard b = m.Board;

        // the hopper
        IReadOnlyList<Vec2d> slots = b.HopperSlots;
        int inHopper;
        if (controller.Flip == GaltonController.FlipStage.RunBack) inHopper = controller.RunBackHopperStart;
        else inHopper = Mathf.Min(m.Remaining, slots.Count);
        int litFrom = Mathf.Max(0, Mathf.Min(m.Remaining, slots.Count) - litHopperBalls);
        for (int i = 0; i < inHopper; i++) Add(slots[i], i >= litFrom);

        // the run back into the hopper while the board stands upside down: each ball falls to its place, the nearest
        // first (an animation, no physics; the page says so)
        if (controller.Flip == GaltonController.FlipStage.RunBack) {
            IReadOnlyList<Vector2> from = controller.RunFrom;
            float u = controller.FlipProgress;
            for (int i = 0; i < from.Count; i++) {
                int slot = controller.RunBackHopperStart + i;
                if (slot >= slots.Count) break;
                var target = new Vector2((float)slots[slot].X, (float)slots[slot].Y);
                float delay = 0.45f * i / Mathf.Max(1, from.Count);
                float s = Mathf.Clamp01((u - delay) / 0.55f);
                Vector2 p = Vector2.Lerp(from[i], target, s * s);
                Add(new Vec2d(p.x, p.y), true);
            }
        } else {
            // the balls on the board
            foreach (GaltonBall ball in m.Active) {
                if (ball.ReleaseTime > t) continue;
                if (ball.Red) { DrawRed(ball.PositionAt(t)); continue; }
                Add(ball.PositionAt(t), true);
            }
            foreach (GaltonBall ball in m.Piled) {
                if (ball.Red) { DrawRed(ball.PositionAt(t)); continue; }
                Add(ball.PositionAt(t), m.TopLayer(ball.Bin) - ball.Layer < deepLayers);
            }
            foreach (GaltonBall ball in m.Draining) Add(ball.PositionAt(t), true);
        }
        foreach (GaltonBead bd in m.Beads) {
            if (beadCount >= beadBuffer.Length) System.Array.Resize(ref beadBuffer, beadBuffer.Length * 2);
            beadBuffer[beadCount++] = Matrix4x4.TRS(board.MultiplyPoint3x4(Local(bd.PositionAt(t))), boardRotation, beadScale);
        }

        Draw(steel, steelBuffer, steelCount);
        Draw(deep, deepBuffer, deepCount);
        Draw(bead, beadBuffer, beadCount);
    }

    private static Vector3 Local(Vec2d p) => new Vector3((float)p.X, (float)p.Y, 0f);

    private void Add(Vec2d p, bool lit) {
        Matrix4x4 matrix = Matrix4x4.TRS(board.MultiplyPoint3x4(Local(p)), boardRotation, ballScale);
        if (lit) {
            if (steelCount >= steelBuffer.Length) System.Array.Resize(ref steelBuffer, steelBuffer.Length * 2);
            steelBuffer[steelCount++] = matrix;
        } else {
            if (deepCount >= deepBuffer.Length) System.Array.Resize(ref deepBuffer, deepBuffer.Length * 2);
            deepBuffer[deepCount++] = matrix;
        }
    }

    private void DrawRed(Vec2d p) {
        Vector3 world = board.MultiplyPoint3x4(Local(p));
        RedPosition = world;
        RedVisible = true;
        var rp = Params(red);
        Graphics.RenderMesh(rp, sphere, 0, Matrix4x4.TRS(world, boardRotation, ballScale));
    }

    private RenderParams Params(Material material) => new RenderParams(material) {
        worldBounds = new Bounds(transform.position, Vector3.one * 2.5f),
        shadowCastingMode = ShadowCastingMode.Off,
        receiveShadows = true,
        layer = gameObject.layer,
    };

    private void Draw(Material material, Matrix4x4[] buffer, int count) {
        if (count == 0 || material == null) return;
        RenderParams rp = Params(material);
        for (int start = 0; start < count; start += Chunk) {
            Graphics.RenderMeshInstanced(rp, sphere, 0, buffer, Mathf.Min(Chunk, count - start), start);
        }
    }
}
