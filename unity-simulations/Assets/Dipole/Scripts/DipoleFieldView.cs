using UnityEngine;


// Feeds the field shader (Noir/DipoleField) every frame: the antenna, the phase, the switching, the sources (the
// transmitter, and with the reflector its image), what to draw. Two surfaces: the vertical plane through the bench's
// line of sight (field lines, field strength, B) and the transmitter's equatorial plane (wave fronts). The flags come
// from DipoleHelpers.
public class DipoleFieldView : MonoBehaviour {
    [SerializeField] private DipoleController controller;
    [SerializeField] private Renderer plane;
    [SerializeField] private Renderer disc;

    public bool Lines { get; set; }
    public bool Glow { get; set; }
    public bool BField { get; set; }
    public bool Fronts { get; set; }

    private MaterialPropertyBlock block;

    private static readonly int Kind = Shader.PropertyToID("_Kind"), K = Shader.PropertyToID("_K"),
        Lambda = Shader.PropertyToID("_Lambda"), HalfLength = Shader.PropertyToID("_HalfLength"),
        CosKH = Shader.PropertyToID("_CosKH"), Tau = Shader.PropertyToID("_Tau"),
        EnvInitial = Shader.PropertyToID("_EnvInitial"), EnvRamp = Shader.PropertyToID("_EnvRamp"),
        EnvTimes = Shader.PropertyToID("_EnvTimes"), EnvSteps = Shader.PropertyToID("_EnvSteps"),
        Source0 = Shader.PropertyToID("_Source0"), Source1 = Shader.PropertyToID("_Source1"),
        PlateX = Shader.PropertyToID("_PlateX"), LinesId = Shader.PropertyToID("_Lines"),
        GlowId = Shader.PropertyToID("_Glow"), BId = Shader.PropertyToID("_BField"), FrontsId = Shader.PropertyToID("_Fronts"),
        NearRadius = Shader.PropertyToID("_NearRadius");

    // the materials' own strengths (set by the setup), so the flags only switch them
    private float lineStrength = 1f, glowStrength = 1f, bStrength = 1f, frontStrength = 1f;

    void Awake() {
        block = new MaterialPropertyBlock();
        if (plane != null) {
            Material m = plane.sharedMaterial;
            lineStrength = m.GetFloat(LinesId);
            glowStrength = m.GetFloat(GlowId);
            bStrength = m.GetFloat(BId);
        }
        if (disc != null) frontStrength = disc.sharedMaterial.GetFloat(FrontsId);
    }

    void LateUpdate() {
        if (controller.Bench == null) return;
        bool antenna = controller.AntennaShown;
        bool image = controller.Bench.Reflector;
        bool lines = Lines && antenna && !image;
        bool planeOn = antenna && (lines || Glow || BField);
        bool discOn = antenna && Fronts;
        if (plane != null && plane.enabled != planeOn) plane.enabled = planeOn;
        if (disc != null && disc.enabled != discOn) disc.enabled = discOn;
        if (!planeOn && !discOn) return;

        Antenna a = controller.Transmitter;
        Envelope env = controller.Envelope;
        Vector3 c = controller.TransmitterCentre;
        block.Clear();
        block.SetFloat(Kind, a.Kind == AntennaKind.Hertz ? 0f : 1f);
        block.SetFloat(K, (float)a.K);
        block.SetFloat(Lambda, (float)a.Wavelength);
        block.SetFloat(HalfLength, (float)a.HalfLength);
        block.SetFloat(CosKH, (float)System.Math.Cos(a.K * a.HalfLength));
        block.SetFloat(Tau, (float)controller.Tau);
        block.SetFloat(EnvInitial, (float)env.Initial);
        block.SetFloat(EnvRamp, (float)env.Ramp);
        block.SetVector(EnvTimes, new Vector4((float)env.Times[0], (float)env.Times[1], (float)env.Times[2], (float)env.Times[3]));
        block.SetVector(EnvSteps, new Vector4((float)env.Steps[0], (float)env.Steps[1], (float)env.Steps[2], (float)env.Steps[3]));
        block.SetVector(Source0, new Vector4(c.x, c.y, c.z, 1f));
        float mirror = c.x + 2 * controller.ReflectorDistance;
        block.SetVector(Source1, image ? new Vector4(mirror, c.y, c.z, -1f) : new Vector4(0f, 0f, 0f, 0f));
        block.SetFloat(PlateX, image ? c.x + controller.ReflectorDistance : 1000f);
        // the Hertzian dipole's lines crowd into a point: fade them inside its rods' reach
        block.SetFloat(NearRadius, a.Kind == AntennaKind.Hertz ? 0.03f : 0f);

        if (planeOn) {
            block.SetFloat(LinesId, lines ? lineStrength : 0f);
            block.SetFloat(GlowId, Glow ? glowStrength : 0f);
            block.SetFloat(BId, BField ? bStrength : 0f);
            block.SetFloat(FrontsId, 0f);
            plane.SetPropertyBlock(block);
        }
        if (discOn) {
            block.SetFloat(LinesId, 0f);
            block.SetFloat(GlowId, 0f);
            block.SetFloat(BId, 0f);
            block.SetFloat(FrontsId, frontStrength);
            disc.SetPropertyBlock(block);
        }
    }
}
