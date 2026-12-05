using UnityEngine;


// The Strom helper (motor_plan.md §4.2): small glowing dots moving along the conductors in the current's direction
// (the technical one, + to −), as many as the current fills of the ammeter's range, so their density follows its
// needle. A picture, not the electrons' drift (that would be a fraction of a millimetre per second, and the other way);
// the page says so. In the coil the coil's own current (it reverses at the commutator), in the leads and cables the
// current at the terminals. With the armature drawn slowed or strobed, the moment it stands for (MotorController.Shown).
// A particle system that only draws, in world space.
[RequireComponent(typeof(ParticleSystem))]
public class MotorCurrentDots : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private MotorMeter ammeter;
    [SerializeField] private MotorPath[] paths;
    [SerializeField] private float spacing = 0.005f;                            // m between the dots' places
    [SerializeField] private float speed = 0.03f;                               // m per real second
    [SerializeField] private float dotSize = 0.0028f;
    [SerializeField] private Color color = new Color(1f, 0.55f, 0.3f);

    private ParticleSystem system;
    private ParticleSystem.Particle[] particles;
    private float[] phase;                                                       // m, per path
    private Transform cam;


    void Awake() {
        system = GetComponent<ParticleSystem>();
        int slots = 0;
        foreach (MotorPath p in paths) slots += Mathf.CeilToInt(p.Length / spacing) + 1;
        particles = new ParticleSystem.Particle[slots];
        var main = system.main;
        main.maxParticles = Mathf.Max(main.maxParticles, slots);
        phase = new float[paths.Length];
        cam = Camera.main.transform;
    }

    void OnDisable() {
        if (system != null) system.Clear();
    }

    void LateUpdate() {
        if (controller.Machine == null) return;
        float range = Mathf.Max(ammeter != null ? ammeter.Range : 1f, 1e-4f);
        MotorController.Moment shown = controller.Shown;
        int n = 0;
        for (int k = 0; k < paths.Length; k++) {
            MotorPath path = paths[k];
            if (!path.isActiveAndEnabled) continue;
            float current = CurrentIn(path.PathKind, shown, out bool on);
            if (!on) continue;
            float share = Mathf.Clamp01(Mathf.Abs(current) / range);
            if (share < 0.004f) continue;
            if (Time.deltaTime > 0f) phase[k] += Mathf.Sign(current) * speed * Time.unscaledDeltaTime;
            float length = path.Length;
            if (length < 1e-4f) continue;
            Transform space = path.transform;
            int slots = Mathf.FloorToInt(length / spacing);
            for (int j = 0; j < slots && n < particles.Length; j++) {
                if (Hash(k * 7919 + j) >= share) continue;
                float s = Mathf.Repeat(j * spacing + phase[k], length);
                Vector3 p = space.TransformPoint(path.At(s));
                p += (cam.position - p).normalized * path.Lift;
                particles[n].position = p;
                particles[n].startSize = dotSize;
                particles[n].startColor = color;
                particles[n].remainingLifetime = 1e6f;
                particles[n].startLifetime = 1e6f;
                n++;
            }
        }
        system.SetParticles(particles, n);
    }

    private float CurrentIn(MotorPath.Kind kind, MotorController.Moment shown, out bool on) {
        bool machine = !controller.IsSwing;
        MotorCircuit circuit = controller.Circuit;
        switch (kind) {
            case MotorPath.Kind.Coil: on = machine; return shown.CoilCurrent;
            case MotorPath.Kind.Machine: on = machine; return shown.TerminalCurrent;
            case MotorPath.Kind.Swing: on = !machine; return controller.TerminalCurrent;
            case MotorPath.Kind.Supply: on = circuit == MotorCircuit.Supply;
                return machine ? shown.TerminalCurrent : controller.TerminalCurrent;
            case MotorPath.Kind.Lamp: on = machine && circuit == MotorCircuit.Lamp; return shown.TerminalCurrent;
        }
        on = false;
        return 0f;
    }

    // a fixed pseudo-random share per place, so dots appear and go one by one as the current changes
    private static float Hash(int i) {
        uint x = (uint)i * 2654435761u;
        x ^= x >> 15;
        x *= 2246822519u;
        x ^= x >> 13;
        return (x & 0xFFFFFF) / (float)0x1000000;
    }
}
