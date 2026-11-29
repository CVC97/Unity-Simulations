using UnityEngine;


// The combustion in the glass cylinder, the page's picture (combustion_plan.md §4.1), drawn from the controller's record
// of the cycle at the shown crank angle (so it stays right when the parts are shown slowed or strobed):
//   Petrol: a short bright spark at the plug, then a thin, faint blue-violet flame front (a premixed flame is that
//   colour; Carlo, 2026-11-29: the exception to "no blue") spreading as a wrinkled sphere from the plug. Its radius
//   holds the burnt gas's volume: two-zone rendering of the one-zone model, the burnt gas behind the front hotter and
//   so taking a larger share of the volume than of the mass. Knock: a brief white flash in the end gas, far side.
//   Diesel: the spray plumes from the injector (Hiroyasu's penetration, the droplets evaporating), then the yellow-
//   orange luminous flame along them, glowing with its soot (the colour of a black body at the burnt gas temperature)
//   and dying out during expansion.
// One particle system that only draws (SetParticles every frame), in the engine's local space; a point light at the
// flame follows the heat release. Not a helper: the flame is the experiment.
[RequireComponent(typeof(ParticleSystem))]
public class CombustionFlame : MonoBehaviour {
    [SerializeField] private CombustionController controller;
    [SerializeField] private Light flameLight;
    [SerializeField] private int frontCount = 2600;
    [SerializeField] private int fillCount = 400;
    [SerializeField] private float frontSize = 0.0018f;
    [SerializeField] private float frontAlpha = 0.07f;                             // a sheet, not dots (first 1400 × 2.8 mm × 0.22: a clump of blue dots)
    [SerializeField] private float fillAlpha = 0.025f;
    [SerializeField] private Color ottoColor = new Color(0.5f, 0.55f, 1f);     // blue-violet, CH* and C₂* light, less saturated
    [SerializeField] private float wrinkle = 0.08f;                             // the front's turbulent wrinkling, share of r
    [SerializeField] private float sparkSeconds = 1.5e-3f;                      // the spark's discharge
    [SerializeField] private float knockSeconds = 0.6e-3f;
    [SerializeField] private int sprayHoles = 6;
    [SerializeField] private float sprayTilt = 75f;                             // ° from the cylinder's axis
    [SerializeField] private int parcelsPerHole = 36;
    [SerializeField] private float sprayAlpha = 0.18f;
    [SerializeField] private float evaporationSeconds = 0.7e-3f;
    [SerializeField] private float injectionPressure = 800e5f;                  // Pa above the gas
    [SerializeField] private float nozzleHole = 0.2e-3f;                        // m
    [SerializeField] private int sootCount = 1500;
    [SerializeField] private float sootSize = 0.0045f;
    [SerializeField] private float sootAlpha = 0.16f;
    [SerializeField] private float lightOtto = 0.05f, lightDiesel = 0.35f, lightSpark = 0.08f, lightKnock = 0.25f;
    [SerializeField] private float heatReference = 6e5f;                        // W: the petrol light's full intensity (≈ the peak at full load)

    private ParticleSystem system;
    private ParticleSystem.Particle[] particles;
    private int used;
    private Vector3[] sphere;                                                   // unit directions, evenly spread
    private float[] wrinklePhase;
    private Vector3[] cloud;                                                    // (√u cos φ, h, √u sin φ): points in the unit cylinder
    private float[] distances;
    private Vector3[] sprayJitter;

    // the front, for the charge's colours: centre (engine space) and radius, 0 while nothing burns
    public Vector3 FrontCentre { get; private set; }
    public float FrontRadius { get; private set; }


    void Awake() {
        system = GetComponent<ParticleSystem>();
        if (!system.isPlaying) system.Play();
        int capacity = frontCount + fillCount + sprayHoles * parcelsPerHole * 3 + sootCount + 64;
        particles = new ParticleSystem.Particle[capacity];
        var random = new System.Random(5);
        sphere = new Vector3[frontCount];
        wrinklePhase = new float[frontCount];
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
        for (int i = 0; i < frontCount; i++) {                                  // a Fibonacci sphere
            float y = 1f - 2f * (i + 0.5f) / frontCount, r = Mathf.Sqrt(1f - y * y), a = golden * i;
            sphere[i] = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            wrinklePhase[i] = (float)random.NextDouble() * 100f;
        }
        cloud = new Vector3[2000];
        distances = new float[cloud.Length];
        for (int i = 0; i < cloud.Length; i++) {
            float u = Mathf.Sqrt((float)random.NextDouble()), phi = (float)(random.NextDouble() * 2 * Mathf.PI);
            cloud[i] = new Vector3(u * Mathf.Cos(phi), (float)random.NextDouble(), u * Mathf.Sin(phi));
        }
        sprayJitter = new Vector3[sprayHoles * parcelsPerHole * 3];
        for (int i = 0; i < sprayJitter.Length; i++) {
            sprayJitter[i] = new Vector3((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1, (float)random.NextDouble());
        }
    }


    void LateUpdate() {
        CombustionModel m = controller.Model;
        if (m == null) return;
        CombustionGeometry g = m.Geometry;
        CombustionController.Moment s = controller.Shown;
        double th = controller.DisplayAngle;
        float radius = (float)g.Bore / 2 - 0.0008f;
        float floor = (float)g.PistonTopHeight(th) + 0.0006f;
        float ceiling = controller.ShownHeadFace - 0.0006f;                     // where the head is drawn (it glides)
        used = 0;
        FrontRadius = 0f;
        float light = 0f;
        Color lightColor = ottoColor;
        float time = Time.time;

        if (!s.Diesel) {
            Vector3 plug = new Vector3((float)g.SparkPlugX, ceiling, 0f);
            FrontCentre = plug;
            // the spark
            if (s.SinceSpark >= 0f && s.SinceSpark < sparkSeconds) {
                float k = 1f - s.SinceSpark / sparkSeconds;
                Add(plug, 0.004f, new Color(0.8f, 0.85f, 1f, 1f) * (2.5f * k));
                light = Mathf.Max(light, lightSpark * k);
                lightColor = new Color(0.8f, 0.85f, 1f);
            }
            // the front: the radius whose sphere (cut by the cylinder) holds the burnt volume
            float xv = s.BurntVolume;
            if (xv > 0.002f && xv < 0.995f && s.SinceSpark >= 0f) {
                float r = RadiusFor(xv, plug, radius, floor, ceiling);
                FrontRadius = r;
                float fade = Mathf.Clamp01((0.995f - xv) / 0.08f);
                for (int i = 0; i < frontCount; i++) {
                    float ri = r * (1f + wrinkle * Mathf.Sin(wrinklePhase[i] + 0.7f * time) * Mathf.Sin(1.3f * wrinklePhase[i]));
                    Vector3 p = plug + sphere[i] * ri;
                    if (!Inside(p, radius, floor, ceiling)) continue;
                    Add(p, frontSize, new Color(ottoColor.r, ottoColor.g, ottoColor.b, frontAlpha * fade));
                }
                // a faint glow of the burnt gas behind the front
                for (int i = 0; i < fillCount && i < cloud.Length; i++) {
                    Vector3 p = Point(cloud[i], radius, floor, ceiling);
                    if ((p - plug).sqrMagnitude > r * r) continue;
                    Add(p, frontSize * 2f, new Color(ottoColor.r, ottoColor.g, ottoColor.b, fillAlpha * fade));
                }
                light = Mathf.Max(light, lightOtto * Mathf.Clamp01(s.HeatRelease / heatReference));
            }
            // knock: the end gas, far from the plug, autoignites
            if (s.SinceKnock >= 0f && s.SinceKnock < knockSeconds) {
                float k = 1f - s.SinceKnock / knockSeconds;
                for (int i = 0; i < 160; i++) {
                    Vector3 p = Point(cloud[i * 7 % cloud.Length], radius, floor, ceiling);
                    if ((p - plug).magnitude < FrontRadius * 0.95f) continue;
                    Add(p, 0.004f, new Color(1f, 0.95f, 0.85f, 0.6f * k));
                }
                light = Mathf.Max(light, lightKnock * k);
                lightColor = new Color(1f, 0.95f, 0.85f);
            }
        } else {
            Vector3 tip = new Vector3((float)g.InjectorX, ceiling, 0f);
            FrontCentre = tip;
            float density = s.Mass / Mathf.Max(1e-7f, (float)g.Volume(th));
            float injectSeconds = m.InjectionLength > 0 ? (float)(m.InjectionLength / System.Math.Max(1, System.Math.Abs(m.AngularVelocity))) : 0f;
            // the sprays: parcels leave the holes while the needle is open, fly out (Hiroyasu) and evaporate
            if (s.SinceInjection >= 0f && s.SinceInjection < injectSeconds + evaporationSeconds && s.Injected > 0f) {
                int j = 0;
                for (int hole = 0; hole < sprayHoles; hole++) {
                    float az = (hole + 0.5f) * 2 * Mathf.PI / sprayHoles;
                    float tilt = sprayTilt * Mathf.Deg2Rad;
                    var axis = new Vector3(Mathf.Sin(tilt) * Mathf.Cos(az), -Mathf.Cos(tilt), Mathf.Sin(tilt) * Mathf.Sin(az));
                    for (int k = 0; k < parcelsPerHole; k++) {
                        float leftAt = injectSeconds * k / parcelsPerHole;
                        float age = s.SinceInjection - leftAt;
                        if (age <= 0f || age > evaporationSeconds) { j += 3; continue; }
                        float reach = Penetration(age, density);
                        float alpha = sprayAlpha * (1f - age / evaporationSeconds);
                        for (int q = 0; q < 3; q++, j++) {
                            Vector3 jit = sprayJitter[j % sprayJitter.Length];
                            float along = reach * (0.75f + 0.25f * jit.z);
                            Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
                            Vector3 up = Vector3.Cross(side, axis);
                            float spread = along * Mathf.Tan(8f * Mathf.Deg2Rad);
                            Vector3 p = tip + axis * along + (side * jit.x + up * jit.y) * spread;
                            if (!Inside(p, radius, floor, ceiling)) continue;
                            Add(p, 0.0018f, new Color(0.85f, 0.86f, 0.88f, alpha));
                        }
                    }
                }
            }
            // the soot flame along the plumes, spreading and burning out
            if (s.Soot > 0.005f && s.SinceIgnition >= 0f) {
                Color hue = Blackbody(s.Burnt);
                float glow = Mathf.Clamp01(s.Soot);
                float spread = 0.003f + 0.006f * Mathf.Clamp01(s.SinceIgnition / 1.2e-3f);
                float reachAll = Penetration(Mathf.Max(s.SinceIgnition, 1e-5f) + 0.4e-3f, density);
                int perHole = sootCount / sprayHoles;
                for (int hole = 0; hole < sprayHoles; hole++) {
                    float az = (hole + 0.5f) * 2 * Mathf.PI / sprayHoles;
                    float tilt = sprayTilt * Mathf.Deg2Rad;
                    var axis = new Vector3(Mathf.Sin(tilt) * Mathf.Cos(az), -Mathf.Cos(tilt), Mathf.Sin(tilt) * Mathf.Sin(az));
                    Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
                    Vector3 up = Vector3.Cross(side, axis);
                    for (int k = 0; k < perHole; k++) {
                        Vector3 c = cloud[(hole * perHole + k) % cloud.Length];
                        float along = Mathf.Lerp(0.008f, Mathf.Max(0.01f, reachAll), c.y);
                        Vector3 p = tip + axis * along + (side * c.x + up * c.z) * (spread * (0.5f + along / 0.04f));
                        if (!Inside(p, radius, floor, ceiling)) {
                            // flattened against the piston or the liner: pulled back inside
                            p.y = Mathf.Clamp(p.y, floor, ceiling);
                            Vector2 xz = new Vector2(p.x, p.z);
                            if (xz.magnitude > radius) { xz = xz.normalized * radius; p.x = xz.x; p.z = xz.y; }
                        }
                        Add(p, sootSize, new Color(hue.r, hue.g, hue.b, sootAlpha * glow));
                    }
                }
                light = Mathf.Max(light, lightDiesel * glow);
                lightColor = hue;
            }
        }

        system.SetParticles(particles, used);
        if (flameLight != null) {
            flameLight.enabled = light > 0.002f;
            flameLight.intensity = light;
            flameLight.color = lightColor;
            flameLight.transform.localPosition = new Vector3(0f, 0.5f * (floor + ceiling), 0f);
        }
    }


    // Hiroyasu: the liquid core at constant speed until breakup, then the spray grows with √t
    private float Penetration(float t, float gasDensity) {
        const float liquid = 830f;
        float dp = injectionPressure;
        float rhoA = Mathf.Max(gasDensity, 1f);
        float breakup = 28.65f * liquid * nozzleHole / Mathf.Sqrt(rhoA * dp);
        if (t < breakup) return 0.39f * Mathf.Sqrt(2 * dp / liquid) * t;
        return 2.95f * Mathf.Pow(dp / rhoA, 0.25f) * Mathf.Sqrt(nozzleHole * t);
    }

    // the radius about the plug that holds `share` of the chamber's volume (the sphere cut by piston, head and liner):
    // the k-th nearest of a fixed set of points spread evenly through the chamber
    private float RadiusFor(float share, Vector3 centre, float radius, float floor, float ceiling) {
        for (int i = 0; i < cloud.Length; i++) distances[i] = (Point(cloud[i], radius, floor, ceiling) - centre).magnitude;
        System.Array.Sort(distances);
        int k = Mathf.Clamp(Mathf.RoundToInt(share * (cloud.Length - 1)), 0, cloud.Length - 1);
        return distances[k];
    }

    private static Vector3 Point(Vector3 unit, float radius, float floor, float ceiling) =>
        new Vector3(unit.x * radius, Mathf.Lerp(floor, ceiling, unit.y), unit.z * radius);

    private static bool Inside(Vector3 p, float radius, float floor, float ceiling) =>
        p.y >= floor && p.y <= ceiling && p.x * p.x + p.z * p.z <= radius * radius;

    private void Add(Vector3 position, float size, Color color) {
        if (used >= particles.Length) return;
        particles[used].position = position;
        particles[used].startColor = color;
        particles[used].startSize = size;
        particles[used].startLifetime = 1e6f;
        particles[used].remainingLifetime = 1e6f;
        used++;
    }

    // a black body's colour (Mitchell Charity's table, CIE 1964), linear, max channel 1 (as the Stirling's coil)
    private static readonly (float kelvin, Color32 rgb)[] Table = {
        (1000f, new Color32(255, 56, 0, 255)), (1500f, new Color32(255, 109, 0, 255)), (2000f, new Color32(255, 137, 18, 255)),
        (2500f, new Color32(255, 161, 72, 255)), (3000f, new Color32(255, 180, 107, 255)),
    };

    public static Color Blackbody(float kelvin) {
        if (kelvin <= Table[0].kelvin) return ((Color)Table[0].rgb).linear;
        for (int i = 1; i < Table.Length; i++) {
            if (kelvin <= Table[i].kelvin) {
                float t = Mathf.InverseLerp(Table[i - 1].kelvin, Table[i].kelvin, kelvin);
                return Color.Lerp(Table[i - 1].rgb, Table[i].rgb, t).linear;
            }
        }
        return ((Color)Table[Table.Length - 1].rgb).linear;
    }
}
