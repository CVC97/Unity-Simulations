using UnityEngine;


// Sparks at the commutator (motor_plan.md §3, §4.1): when the brushes run onto the gaps while current flows, the coil's
// ½ L I² goes into a spark at both brushes. Drawn where the shown armature passes the gaps (so they stay with the
// picture when it is slowed or strobed), as big as the last spark's energy: a flash of glowing dots thrown off along
// the commutator's surface and a short light. A picture of where the energy goes, not a model of the arc; real time,
// so they can be seen in slow motion too. Not with slip rings (no gap), not while paused.
[RequireComponent(typeof(ParticleSystem))]
public class MotorSpark : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private Transform rotor;
    [SerializeField] private Vector3 leftContact = new Vector3(-0.015f, 0f, -0.0875f);  // the brushes, in the rotor's parent space
    [SerializeField] private Vector3 rightContact = new Vector3(0.015f, 0f, -0.0875f);
    [SerializeField] private Light flash;
    [SerializeField] private float referenceEnergy = 0.01f;                     // J: a spark of this size is "full"
    [SerializeField] private float lifetime = 0.12f;                            // s of real time
    [SerializeField] private float flashIntensity = 0.08f;
    [SerializeField] private Color color = new Color(1f, 0.92f, 0.8f);

    private ParticleSystem system;
    private double lastHalfTurn;
    private int lastRun = -1;
    private int lastSparkCount;
    private float flashLeft;

    public float LastShownEnergy { get; private set; }                           // J, for the sound
    public int Shown { get; private set; }                                        // + 1 per drawn spark

    void Awake() => system = GetComponent<ParticleSystem>();

    void LateUpdate() {
        MachineModel m = controller.Machine;
        if (m == null) return;
        double half = System.Math.Floor(controller.DisplayAngle / System.Math.PI);
        if (controller.Run != lastRun) { lastRun = controller.Run; lastHalfTurn = half; lastSparkCount = m.SparkCount; }
        bool crossed = half != lastHalfTurn && Time.deltaTime > 0f;
        lastHalfTurn = half;
        bool sparking = m.SparkCount != lastSparkCount || m.Time - m.LastSparkTime < 2 * System.Math.PI / System.Math.Max(System.Math.Abs(m.AngularVelocity), 0.1);
        lastSparkCount = m.SparkCount;
        if (crossed && sparking && !controller.IsSwing && controller.Rings == MotorRings.Commutator && m.LastSparkEnergy > 1e-6) {
            Emit((float)m.LastSparkEnergy);
        }
        if (flash != null) {
            flashLeft = Mathf.Max(0f, flashLeft - Time.unscaledDeltaTime);
            flash.enabled = flashLeft > 0f;
        }
    }

    private void Emit(float energy) {
        float size = Mathf.Sqrt(Mathf.Clamp01(energy / referenceEnergy));
        int count = Mathf.RoundToInt(Mathf.Lerp(2, 9, size));
        Transform space = rotor.parent;
        foreach (Vector3 contact in new[] { leftContact, rightContact }) {
            Vector3 at = space.TransformPoint(rotor.localPosition + contact);
            float side = Mathf.Sign(contact.x);
            for (int i = 0; i < count; i++) {
                // thrown off along the surface, in the turning sense, and a little outwards
                float sense = controller.Machine.AngularVelocity >= 0 ? 1f : -1f;
                Vector3 tangent = new Vector3(0f, side * sense, 0f);
                Vector3 v = (tangent * Random.Range(0.05f, 0.16f) + new Vector3(side * Random.Range(0.01f, 0.05f), 0f, Random.Range(-0.02f, 0.02f))) * (0.5f + size);
                var p = new ParticleSystem.EmitParams {
                    position = at + Random.insideUnitSphere * 0.001f,
                    velocity = space.TransformVector(v),
                    startSize = Mathf.Lerp(0.0007f, 0.0014f, size) * Random.Range(0.6f, 1.2f),
                    startLifetime = lifetime * Random.Range(0.4f, 1f),
                    startColor = color * Mathf.Lerp(0.6f, 1f, size),
                };
                system.Emit(p, 1);
            }
        }
        if (flash != null) {
            flash.transform.position = space.TransformPoint(rotor.localPosition + new Vector3(0f, 0f, leftContact.z));
            flash.intensity = flashIntensity * size;
            flashLeft = 0.05f;
        }
        LastShownEnergy = energy;
        Shown++;
    }
}
