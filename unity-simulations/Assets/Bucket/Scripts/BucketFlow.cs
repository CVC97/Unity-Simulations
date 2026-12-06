using UnityEngine;


// The helper "Strömung" (bucket_plan.md §4.3, Carlo 2026-12-04: a rheoscopic liquid): silvery flakes suspended in the
// ink, seen at the surface, and a dye line.
//  - The flakes turn with the liquid at their radius (ω(r) of the model). A flake is a tiny platelet; in a shear flow
//    it tumbles (Jeffery's orbits, about once per 2π / shear) and glints as it turns: its brightness is a base share
//    plus a glint that grows with the shear r dω/dr and flickers with its own tumbling phase. A liquid turning rigidly
//    has no shear: an even, still sheen. The spin-up front, where the liquid shears most, becomes a bright ring moving
//    in from the wall. Suspended, they keep their even spread (the slow radial flow of the interior is not followed).
//  - The dye line: a radial row of drops, laid towards the camera at each Anlaufen / Anhalten (and at the start), carried
//    with the liquid (ω and the interior's radial flow u at the surface), so it winds into a spiral where the liquid
//    lags. Floating, it follows u: during the spin-up it drifts inwards.
// Angles advance with the controller's shown time (slowed with the parts when the frames can't keep up). The particles
// are set every frame in the Room's space (this object sits at the Room's origin). With the cut ("Schnitt", BucketCut)
// those on the removed half, towards the camera, are not drawn.
[RequireComponent(typeof(ParticleSystem))]
public class BucketFlow : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private BucketCut cut;
    [SerializeField] private int flakes = 4000;
    [SerializeField] private int dyeDrops = 160;
    [SerializeField] private float flakeSize = 0.0011f;
    [SerializeField] private float dyeSize = 0.0022f;
    [SerializeField] private float lift = 0.0008f;                              // m above the surface (no flicker with it)
    [SerializeField] private float baseBrightness = 0.07f;
    [SerializeField] private float glintBrightness = 0.6f;
    [SerializeField] private float shearScale = 0.3f;                           // 1/s: the shear at which the glint is ¾ on
    [SerializeField] private float dyeBrightness = 0.45f;

    private ParticleSystem system;
    private ParticleSystem.Particle[] particles;
    private float[] flakeR, flakeAngle, flakeBase, flakePhase;
    private float[] dyeR, dyeAngle;
    private int dyeGeneration = -1;


    void Awake() {
        system = GetComponent<ParticleSystem>();
        particles = new ParticleSystem.Particle[flakes + dyeDrops];
        flakeR = new float[flakes];
        flakeAngle = new float[flakes];
        flakeBase = new float[flakes];
        flakePhase = new float[flakes];
        dyeR = new float[dyeDrops];
        dyeAngle = new float[dyeDrops];
        var random = new System.Random(12);
        float radius = (float)controller.Parameters.Radius - 0.0015f;
        for (int i = 0; i < flakes; i++) {
            flakeR[i] = radius * Mathf.Sqrt((float)random.NextDouble());        // even over the area
            flakeAngle[i] = 2 * Mathf.PI * (float)random.NextDouble();
            flakeBase[i] = 0.35f + 0.65f * (float)random.NextDouble();
            flakePhase[i] = 2 * Mathf.PI * (float)random.NextDouble();
        }
        for (int i = 0; i < particles.Length; i++) {
            particles[i].startLifetime = 1e6f;
            particles[i].remainingLifetime = 1e6f;
            particles[i].startSize = i < flakes ? flakeSize : dyeSize;
        }
    }

    void OnDisable() {
        if (system != null) system.Clear();
    }


    void LateUpdate() {
        BucketModel m = controller.Model;
        if (m == null) return;
        if (controller.DyeGeneration != dyeGeneration) LayDye(m);
        float dt = controller.DisplayDeltaTime, bottom = controller.LiquidBottom;
        bool cutting = cut != null && cut.On;
        Vector3 towards = cutting ? transform.InverseTransformDirection(cut.Towards) : Vector3.zero;   // in the Room's space

        for (int i = 0; i < flakes; i++) {
            float r = flakeR[i];
            flakeAngle[i] = Mathf.Repeat(flakeAngle[i] + (float)m.RateAt(r) * dt, 2 * Mathf.PI);
            float shear = Mathf.Abs((float)m.ShearAt(r));
            flakePhase[i] = Mathf.Repeat(flakePhase[i] + 2f * shear * dt, 2 * Mathf.PI);    // tumbling, twice a glint per turn
            float glint = Tanh(shear / shearScale) * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(flakePhase[i]), 4f);
            float b = baseBrightness * flakeBase[i] + glintBrightness * glint;
            particles[i].position = new Vector3(r * Mathf.Cos(flakeAngle[i]), bottom + (float)m.HeightAt(r) + lift, r * Mathf.Sin(flakeAngle[i]));
            particles[i].startColor = Grey(b);
            particles[i].startSize = cutting && Removed(particles[i].position, towards) ? 0f : flakeSize;
        }
        float radius = (float)m.Radius - 0.001f;
        for (int k = 0; k < dyeDrops; k++) {
            float r = dyeR[k];
            dyeAngle[k] = Mathf.Repeat(dyeAngle[k] + (float)m.RateAt(r) * dt, 2 * Mathf.PI);
            dyeR[k] = Mathf.Clamp(r + (float)m.RadialVelocityAt(r) * dt, 0f, radius);
            r = dyeR[k];
            int i = flakes + k;
            particles[i].position = new Vector3(r * Mathf.Cos(dyeAngle[k]), bottom + (float)m.HeightAt(r) + 1.5f * lift, r * Mathf.Sin(dyeAngle[k]));
            particles[i].startColor = Grey(dyeBrightness);
            particles[i].startSize = cutting && Removed(particles[i].position, towards) ? 0f : dyeSize;
        }
        system.SetParticles(particles, particles.Length);
    }

    // a fresh line from the axis to the wall along the radius facing the camera (in the Room's space)
    private void LayDye(BucketModel m) {
        dyeGeneration = controller.DyeGeneration;
        Camera cam = Camera.main;
        BucketController.FacingPlane(cam, out _, out Vector3 towards);
        Vector3 local = transform.InverseTransformDirection(towards);
        float angle = Mathf.Atan2(local.z, local.x);
        float radius = (float)m.Radius - 0.002f;
        for (int k = 0; k < dyeDrops; k++) {
            dyeR[k] = 0.004f + (radius - 0.004f) * k / (dyeDrops - 1);
            dyeAngle[k] = angle;
        }
    }

    private static bool Removed(Vector3 p, Vector3 towards) => p.x * towards.x + p.z * towards.z > 0f;

    private static float Tanh(float x) {
        float e = Mathf.Exp(-2f * x);
        return (1f - e) / (1f + e);
    }

    private static Color32 Grey(float brightness) {
        byte v = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(brightness));
        return new Color32(v, v, v, 255);
    }
}
