using UnityEngine;


// The charge made visible (helper Ladung, combustion_plan.md §4.2; the Stirling-Motor's gas motes): faint motes in the
// cylinder, as many as it holds of gas (∝ the mass, so a throttled engine draws visibly fewer), spread evenly through the
// space above the piston and carried with it: compression crowds them, expansion thins them out. They come in through
// the intake valve and stream down into the cylinder, and leave through the exhaust valve, those nearest to it first;
// the residual gas stays. Their colour shifts from grey-white to the warm hue with the temperature, behind the petrol
// flame front with the burnt gas's. Jitter faster where the gas is hot (∝ √T). A picture of density and temperature,
// not of molecules (the page says so).
//
// A particle system that only draws (SetParticles every frame), in the engine's local space. Coordinates of a mote:
// (x, z) in the unit disc of the bore, h ∈ 0 … 1 from the piston to the head.
[RequireComponent(typeof(ParticleSystem))]
public class CombustionCharge : MonoBehaviour {
    [SerializeField] private CombustionController controller;
    [SerializeField] private CombustionFlame flame;
    [SerializeField] private int maxCount = 900;
    [SerializeField] private float fullMass = 0.55e-3f;                         // kg: maxCount motes at this mass
    [SerializeField] private float size = 0.0019f;
    [SerializeField] private float brightness = 0.1f;
    [SerializeField] private float streamDegrees = 50f;                         // crank angle to settle after entering
    [SerializeField] private float jitter = 0.25f;                              // share of the bore per √s at 300 K
    [SerializeField] private float coldK = 350f, hotK = 2200f;
    [SerializeField] private float maxTint = 0.8f;
    [SerializeField] private Color coldColor = new Color(0.82f, 0.84f, 0.86f);
    [SerializeField] private Color hotColor = new Color(1f, 0.48f, 0.2f);       // the page's --heat

    private enum State : byte { Free, Inside, Entering, Leaving }

    private ParticleSystem system;
    private ParticleSystem.Particle[] particles;
    private State[] state;
    private Vector3[] at, target;                                               // (x, h, z): unit disc and height share
    private System.Random random = new System.Random(9);
    private int lastRun = -1;
    private double lastAngle;


    void Awake() {
        system = GetComponent<ParticleSystem>();
        if (!system.isPlaying) system.Play();
        particles = new ParticleSystem.Particle[maxCount];
        state = new State[maxCount];
        at = new Vector3[maxCount];
        target = new Vector3[maxCount];
    }

    void OnEnable() {
        if (system != null) system.GetComponent<ParticleSystemRenderer>().enabled = true;
        lastRun = -1;
    }

    void OnDisable() {
        if (system != null) {
            system.Clear();
            system.GetComponent<ParticleSystemRenderer>().enabled = false;
        }
    }

    private Vector3 RandomInside() {
        float u = Mathf.Sqrt((float)random.NextDouble()), a = (float)(random.NextDouble() * 2 * Mathf.PI);
        return new Vector3(u * Mathf.Cos(a), (float)random.NextDouble(), u * Mathf.Sin(a));
    }


    void LateUpdate() {
        CombustionModel m = controller.Model;
        if (m == null) return;
        CombustionGeometry g = m.Geometry;
        CombustionController.Moment s = controller.Shown;
        double th = controller.DisplayAngle;
        int wanted = Mathf.Clamp(Mathf.RoundToInt(s.Mass / fullMass * maxCount), 0, maxCount);

        // a new run: fill the cylinder evenly
        if (controller.Run != lastRun) {
            lastRun = controller.Run;
            for (int i = 0; i < maxCount; i++) {
                state[i] = i < wanted ? State.Inside : State.Free;
                at[i] = target[i] = RandomInside();
            }
            lastAngle = th;
        }
        float turned = (float)System.Math.Abs(th - lastAngle);
        lastAngle = th;
        float settle = 1f - Mathf.Exp(-turned * Mathf.Rad2Deg / streamDegrees);

        double phi = CombustionGeometry.CycleAngle(th);
        bool intakeOpen = g.IntakeLift(phi) > 1e-4, exhaustOpen = g.ExhaustLift(phi) > 1e-4;
        float valveShare = (float)(g.ValveOffset / (g.Bore / 2));
        var intake = new Vector3(0f, 1f, valveShare);                          // the intake valve at the back (+z)
        var exhaust = new Vector3(0f, 1f, -valveShare);
        var injector = new Vector3((float)(g.InjectorX / (g.Bore / 2)), 1f, 0f);

        // count the motes that stay; add or send out to match the mass
        int present = 0;
        for (int i = 0; i < maxCount; i++) if (state[i] == State.Inside || state[i] == State.Entering) present++;
        if (present < wanted) {
            Vector3 from = intakeOpen ? intake : injector;                       // closed valves: only the injector adds
            for (int i = 0; i < maxCount && present < wanted; i++) {
                if (state[i] != State.Free) continue;
                state[i] = State.Entering;
                at[i] = from + new Vector3(0.12f * ((float)random.NextDouble() - 0.5f), -0.02f, 0.12f * ((float)random.NextDouble() - 0.5f));
                target[i] = RandomInside();
                present++;
            }
        } else if (present > wanted && (exhaustOpen || intakeOpen)) {
            // out through the open valve (into the intake when the throttled engine pushes back), nearest first
            Vector3 to = exhaustOpen ? exhaust : intake;
            int excess = present - wanted;
            for (int pass = 0; pass < excess; pass++) {
                int best = -1;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < maxCount; i++) {
                    if (state[i] != State.Inside) continue;
                    float d = (at[i] - to).sqrMagnitude;
                    if (d < bestDistance) { bestDistance = d; best = i; }
                }
                if (best < 0) break;
                state[best] = State.Leaving;
                target[best] = to;
            }
        }

        // move: entering motes stream to their place, leaving ones to the valve; all jitter with the temperature
        float dt = Time.deltaTime * controller.ActualTimeFactor;
        float step = jitter * Mathf.Sqrt(Mathf.Max(dt, 0f) * s.Temperature / 300f);
        for (int i = 0; i < maxCount; i++) {
            switch (state[i]) {
                case State.Free:
                    continue;
                case State.Entering:
                    at[i] = Vector3.Lerp(at[i], target[i], settle);
                    if ((at[i] - target[i]).sqrMagnitude < 0.0025f) state[i] = State.Inside;
                    break;
                case State.Leaving:
                    at[i] = Vector3.Lerp(at[i], target[i], Mathf.Max(settle * 2f, 0f));
                    if ((at[i] - target[i]).sqrMagnitude < 0.01f) state[i] = State.Free;
                    break;
            }
            if (step > 0f && state[i] == State.Inside) {
                Vector3 p = at[i] + new Vector3(Random.value - 0.5f, Random.value - 0.5f, Random.value - 0.5f) * step;
                Vector2 xz = new Vector2(p.x, p.z);
                if (xz.sqrMagnitude > 1f) xz = xz.normalized * (2f - xz.magnitude);
                at[i] = new Vector3(xz.x, Mathf.Abs(p.y) > 1f ? 2f - Mathf.Abs(p.y) : Mathf.Abs(p.y), xz.y);
            }
        }

        // place and colour
        float radius = (float)g.Bore / 2 - 0.0015f;
        float floor = (float)g.PistonTopHeight(th) + 0.0008f;
        float ceiling = controller.ShownHeadFace - 0.0008f;
        Color mean = Tint(s.Temperature), burnt = Tint(s.Burnt), unburnt = Tint(s.Unburnt);
        bool front = flame != null && flame.FrontRadius > 0f && !s.Diesel;
        Vector3 centre = front ? flame.FrontCentre : Vector3.zero;
        float r2 = front ? flame.FrontRadius * flame.FrontRadius : 0f;
        int n = 0;
        for (int i = 0; i < maxCount; i++) {
            if (state[i] == State.Free) continue;
            Vector3 u = at[i];
            var p = new Vector3(u.x * radius, Mathf.Lerp(floor, ceiling, Mathf.Clamp01(u.y)), u.z * radius);
            Color c = front ? ((p - centre).sqrMagnitude < r2 ? burnt : unburnt) : mean;
            c.a = brightness * (state[i] == State.Leaving ? 0.6f : 1f);
            particles[n].position = p;
            particles[n].startColor = c;
            particles[n].startSize = size;
            particles[n].startLifetime = 1e6f;
            particles[n].remainingLifetime = 1e6f;
            n++;
        }
        system.SetParticles(particles, n);
    }

    private Color Tint(float kelvin) {
        float t = Mathf.Clamp01((kelvin - coldK) / (hotK - coldK)) * maxTint;
        return Color.Lerp(coldColor, hotColor, t);
    }
}
