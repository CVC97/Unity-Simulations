using UnityEngine;


// The working gas made visible (helper Gas, the signature of this page): faint motes inside the cylinder, so many in
// each space as that space holds of the gas (m_k ∝ V_k / T_k at the common pressure), spread evenly through it. They
// are carried with the space they are in: a compressed space crowds its motes, an expanding one thins them out; when the
// displacer shifts the gas, motes pass through the gap around it (the regenerator) from one space to the other. Their
// jitter is faster where the gas is hot (∝ √T) and their colour shifts from grey-white to a faint tint of the coil's
// hue with the temperature. A picture of density and temperature, not of molecules (the page says so).
//
// Rendered through a particle system that only draws (no emission, no simulation of its own): SetParticles every frame.
// Positions in the engine's local space (the particle system sits at the engine's origin, simulating locally).
[RequireComponent(typeof(ParticleSystem))]
public class GasMotes : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    // fewer, smaller, much fainter than first (Carlo's screenshots, 2026-11-28: 1400 at 0.55 added up to a solid white
    // fill): seen through the cylinder, dozens overlap on one pixel
    [SerializeField] private int count = 900;
    [SerializeField] private float size = 0.0018f;                              // m
    [SerializeField] private float brightness = 0.1f;                           // alpha of a mote (additive)
    [SerializeField] private float jitter = 0.35f;                              // fraction of a space per second at 300 K
    [SerializeField] private float wallMargin = 0.0015f;                        // m inside the glass
    [SerializeField] private float coldK = 300f, hotK = 750f;                   // the tint grows between these
    [SerializeField] private float maxTint = 0.55f;
    [SerializeField] private Color coldColor = new Color(0.82f, 0.84f, 0.86f);

    private const byte Expansion = 0, Gap = 1, Compression = 2;

    private ParticleSystem system;
    private ParticleSystem.Particle[] particles;
    private byte[] space;
    private float[] u, phi, h;                                                  // r² share, angle, height share in the space
    private int[] counts = new int[3];
    private bool seeded;
    private bool hasShares;
    private float lastShareE, lastShareC;


    void Awake() {
        system = GetComponent<ParticleSystem>();
        if (!system.isPlaying) system.Play();                                   // no emission: it only draws what it is given
        particles = new ParticleSystem.Particle[count];
        space = new byte[count];
        u = new float[count];
        phi = new float[count];
        h = new float[count];
    }

    void OnEnable() {
        if (system != null) system.GetComponent<ParticleSystemRenderer>().enabled = true;
        seeded = false;
        hasShares = false;
    }

    void OnDisable() {
        if (system != null) {
            system.Clear();
            system.GetComponent<ParticleSystemRenderer>().enabled = false;
        }
    }


    private void Seed(float shareE, float shareR) {
        var random = new System.Random(7);
        counts[0] = counts[1] = counts[2] = 0;
        for (int i = 0; i < count; i++) {
            float x = (float)random.NextDouble();
            byte s = x < shareE ? Expansion : x < shareE + shareR ? Gap : Compression;
            space[i] = s;
            counts[s]++;
            u[i] = (float)random.NextDouble();
            phi[i] = (float)(random.NextDouble() * 2 * Mathf.PI);
            h[i] = (float)random.NextDouble();
        }
        seeded = true;
    }


    void LateUpdate() {
        StirlingModel m = controller.Model;
        if (m == null) return;
        StirlingGeometry g = m.Geometry;
        double th = controller.DisplayAngle;
        double hot = m.HotTemperature, cold = m.ColdTemperature;

        // mass shares at the shown angle
        double ve = g.ExpansionVolume(th) / hot, vr = g.RegeneratorVolume / StirlingModel.LogMean(hot, cold),
               vc = g.CompressionVolume(th) / cold, sum = ve + vr + vc;
        float shareE = (float)(ve / sum), shareR = (float)(vr / sum);
        if (!seeded) Seed(shareE, shareR);

        // the gas in the gap moves as a plug: by the mass that passed through it, in gap lengths (down = towards the
        // compression space), so motes come out at the end where the gas leaves
        float shareC = (float)(vc / sum);
        if (hasShares && shareR > 1e-6f) {
            float through = 0.5f * ((lastShareE - shareE) + (shareC - lastShareC));
            float dh = -through / shareR;
            for (int i = 0; i < count; i++) if (space[i] == Gap) h[i] = Mathf.Clamp01(h[i] + dh);
        }
        lastShareE = shareE;
        lastShareC = shareC;
        hasShares = true;

        // move motes between the spaces until the counts match the shares: through the gap, at its ends
        int targetE = Mathf.RoundToInt(shareE * count), targetC = Mathf.RoundToInt(shareC * count);
        Transfer(Expansion, targetE, true);
        Transfer(Compression, targetC, false);

        // jitter ∝ √T, in sim time (frozen while paused, slowed in slow motion)
        float dt = Time.deltaTime * controller.ActualTimeFactor;
        float speedE = jitter * Mathf.Sqrt((float)hot / 300f), speedC = jitter * Mathf.Sqrt((float)cold / 300f);
        for (int i = 0; i < count; i++) {
            float s = space[i] == Expansion ? speedE : space[i] == Compression ? speedC : 0.5f * (speedE + speedC);
            float step = s * Mathf.Sqrt(Mathf.Max(dt, 0f));                     // a random walk: ∝ √dt
            if (step <= 0f) break;
            u[i] = Reflect(u[i] + step * (Random.value - 0.5f));
            h[i] = Reflect(h[i] + step * (Random.value - 0.5f));
            phi[i] += step * 4f * (Random.value - 0.5f);
        }

        // place and colour
        float rBore = (float)g.Bore / 2 - wallMargin;
        float rGap = (float)(g.Bore / 2 - g.DisplacerGap / 2);
        float yDb = (float)g.DisplacerBottomHeight(th), yDt = yDb + (float)g.DisplacerLength;
        float yHead = (float)g.HeadHeight, yPt = (float)g.PistonTopHeight(th);
        Color hue = CoilGlow.Hue;
        Color colorE = Tint((float)hot, hue), colorC = Tint((float)cold, hue);
        for (int i = 0; i < count; i++) {
            float r, y;
            Color c;
            switch (space[i]) {
                case Expansion:
                    r = Mathf.Sqrt(u[i]) * rBore;
                    y = Mathf.Lerp(yDt + 0.001f, yHead - 0.001f, h[i]);
                    c = colorE;
                    break;
                case Compression:
                    r = Mathf.Sqrt(u[i]) * rBore;
                    y = Mathf.Lerp(yPt + 0.001f, yDb - 0.0005f, h[i]);
                    c = colorC;
                    break;
                default:
                    r = rGap;
                    y = Mathf.Lerp(yDb, yDt, h[i]);
                    c = Color.Lerp(colorC, colorE, h[i]);
                    break;
            }
            c.a = brightness;
            particles[i].position = new Vector3(r * Mathf.Cos(phi[i]), y, r * Mathf.Sin(phi[i]));
            particles[i].startColor = c;
            particles[i].startSize = size;
            particles[i].startLifetime = 1e6f;
            particles[i].remainingLifetime = 1e6f;
        }
        system.SetParticles(particles, count);
    }


    // from or to the gap until the space holds `target` motes; the gap's top end opens into the expansion space, its
    // bottom end into the compression space. Motes leave a space from next to the gap's end (low h above the displacer,
    // high h below it, near the wall) and come out of the gap at that end.
    private void Transfer(byte from, int target, bool top) {
        if (counts[from] > target) {
            int n = Candidates(from, i => (top ? h[i] : 1f - h[i]) + 0.3f * (1f - u[i]));
            for (int k = 0; k < n && counts[from] > target; k++) Move(order[k], from, Gap, top ? 1f : 0f);
        } else if (counts[from] < target) {
            int n = Candidates(Gap, i => top ? 1f - h[i] : h[i]);
            for (int k = 0; k < n && counts[from] < target; k++) {
                Move(order[k], Gap, from, top ? 0f : 1f);
                u[order[k]] = 0.8f + 0.2f * Random.value;                       // it enters at the wall
            }
        }
    }

    private int[] order;
    private float[] scores;

    // the motes of one space, best first (order[0 … n−1])
    private int Candidates(byte of, System.Func<int, float> score) {
        if (order == null) { order = new int[count]; scores = new float[count]; }
        int n = 0;
        for (int i = 0; i < count; i++) {
            if (space[i] != of) continue;
            order[n] = i;
            scores[n] = score(i);
            n++;
        }
        System.Array.Sort(scores, order, 0, n);
        return n;
    }

    private void Move(int i, byte from, byte to, float height) {
        space[i] = to;
        counts[from]--;
        counts[to]++;
        h[i] = height;
    }

    private Color Tint(float kelvin, Color hue) {
        float t = Mathf.Clamp01((kelvin - coldK) / (hotK - coldK)) * maxTint;
        return Color.Lerp(coldColor, Color.Lerp(coldColor, hue, 0.85f), t);
    }

    private static float Reflect(float x) {
        if (x < 0f) return -x;
        if (x > 1f) return 2f - x;
        return x;
    }
}
