using UnityEngine;


// The endstation's moving parts (ginix_plan.md §2, §4.6): the two stages glide along their rails to a new z (≈ 0.5 s,
// the motors), their chips drive into the beam or out of it sideways, the waveguide drives into the focus or out
// (≈ 1 s), the flight tube starts just behind the farther stage and ends at the detector, which follows its input
// field. The lattice's chip carries the mesh in its window (a texture of one period, repeated: mip-mapped, so it
// doesn't shimmer), the membrane the object's picture at its real width. Nothing else moves.
public class GinixApparatus : MonoBehaviour {
    [SerializeField] private GinixController controller;
    [SerializeField] private Transform latticeCarriage, latticeSlider;          // along x; the slider along z
    [SerializeField] private Transform objectCarriage, objectSlider;
    [SerializeField] private Transform waveguideSlide;                          // along y
    [SerializeField] private Transform tube, tubeStartFlange, tubeEndFlange;
    [SerializeField] private Transform[] tubeSupports;
    [SerializeField] private Transform detector;
    [SerializeField] private Transform cone;                                    // the Strahlkegel's pyramid (unit: apex 0, base at x = 1)
    [SerializeField] private Renderer meshWindow;                               // the lattice's mesh in the chip's window
    [SerializeField] private Transform pictureHolder;                           // the object's picture: its scale is the width
    [SerializeField] private Renderer picture;
    [SerializeField] private Renderer benchPicture;                             // the same picture on the bench's holder
    [SerializeField] private Transform membraneWindow;                          // the membrane, a little wider than the picture
    [SerializeField] private float glide = 0.16f;                               // SmoothDamp time of the stages (s)
    [SerializeField] private float drive = 0.3f;                                // … of the chips and the waveguide

    public float LatticeX { get; private set; }
    public float ObjectX { get; private set; }
    public float DetectorX { get; private set; }

    private float latticeVel, objectVel, detectorVel, latticeOutVel, objectOutVel, waveguideVel;
    private float latticeOut, objectOut, waveguideUp;
    private Texture2D meshTexture, pictureTexture;
    private double meshDuty = -1;
    private bool meshInverse;
    private int pictureVersion = -1;
    private bool pictureInvert;
    private bool started;

    void Start() {
        Snap();
        started = true;
    }

    // straight to the targets (a new tab's preset may also glide; the first frame doesn't)
    public void Snap() {
        LatticeX = (float)controller.Lattice.z;
        ObjectX = (float)controller.Object.z;
        DetectorX = (float)controller.DetectorZ;
        latticeOut = LatticeIn ? 0 : 1;
        objectOut = ObjectIn ? 0 : 1;
        waveguideUp = controller.Waveguide ? 0 : 1;
        latticeVel = objectVel = detectorVel = latticeOutVel = objectOutVel = waveguideVel = 0;
        Apply();
    }

    private bool LatticeIn => controller.Lattice.on;
    private bool ObjectIn => controller.Object.on && controller.Tab != GinixTab.Carpet;

    void Update() {
        if (!started) return;
        float dt = Time.unscaledDeltaTime;
        LatticeX = Mathf.SmoothDamp(LatticeX, (float)controller.Lattice.z, ref latticeVel, glide, Mathf.Infinity, dt);
        ObjectX = Mathf.SmoothDamp(ObjectX, (float)controller.Object.z, ref objectVel, glide, Mathf.Infinity, dt);
        DetectorX = Mathf.SmoothDamp(DetectorX, (float)controller.DetectorZ, ref detectorVel, glide, Mathf.Infinity, dt);
        latticeOut = Mathf.SmoothDamp(latticeOut, LatticeIn ? 0 : 1, ref latticeOutVel, drive, Mathf.Infinity, dt);
        objectOut = Mathf.SmoothDamp(objectOut, ObjectIn ? 0 : 1, ref objectOutVel, drive, Mathf.Infinity, dt);
        waveguideUp = Mathf.SmoothDamp(waveguideUp, controller.Waveguide ? 0 : 1, ref waveguideVel, drive, Mathf.Infinity, dt);
        Apply();
    }

    private void Apply() {
        SetX(latticeCarriage, LatticeX);
        SetX(objectCarriage, ObjectX);
        latticeSlider.localPosition = new Vector3(0f, 0f, latticeOut * GinixLayout.ChipOutDistance);
        objectSlider.localPosition = new Vector3(0f, 0f, -objectOut * GinixLayout.ChipOutDistance);
        waveguideSlide.localPosition = new Vector3(0f, waveguideUp * GinixLayout.WaveguideParked, 0f);

        // the tube: from just behind the farther stage to the detector
        float start = Mathf.Max(GinixLayout.TubeMinStart, Mathf.Max(LatticeX, ObjectX) + GinixLayout.TubeGap);
        float end = DetectorX;
        float length = Mathf.Max(0.05f, end - start);
        tube.localPosition = new Vector3(start + length / 2, GinixLayout.BeamY, 0f);
        tube.localScale = new Vector3(2 * GinixLayout.TubeRadius, length / 2, 2 * GinixLayout.TubeRadius);
        SetX(tubeStartFlange, start);
        SetX(tubeEndFlange, end);
        for (int i = 0; i < tubeSupports.Length; i++) {
            float t = (i + 0.5f) / tubeSupports.Length;
            SetX(tubeSupports[i], start + t * length);
        }
        SetX(detector, DetectorX);
        cone.localScale = new Vector3(DetectorX, GinixLayout.WindowHalf, GinixLayout.WindowHalf);

        UpdateMesh();
        UpdatePicture();
    }

    private static void SetX(Transform t, float x) {
        Vector3 p = t.localPosition;
        p.x = x;
        t.localPosition = p;
    }


    // ---- the lattice's mesh: one period as a texture, repeated over the window ----

    private void UpdateMesh() {
        GinixLatticeSettings l = controller.Lattice;
        if (meshTexture == null) {
            meshTexture = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "MeshPeriod", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            meshWindow.material.SetTexture("_BaseMap", meshTexture);
        }
        if (l.duty != meshDuty || l.inverse != meshInverse) {
            meshDuty = l.duty;
            meshInverse = l.inverse;
            var pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) {
                for (int x = 0; x < 64; x++) {
                    float cx = Coverage(x, (float)l.duty), cy = Coverage(y, (float)l.duty);
                    float line = 1 - (1 - cx) * (1 - cy);                       // on a stripe in x or in y
                    float material = l.inverse ? 1 - line : line;
                    pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(255 * material));
                }
            }
            meshTexture.SetPixels32(pixels);
            meshTexture.Apply(true);
        }
        // the window's quad is turned to face the source: its local x runs across the beam
        float periods = Mathf.Abs(meshWindow.transform.lossyScale.x) / (float)l.period;
        meshWindow.material.SetTextureScale("_BaseMap", new Vector2(periods, periods));
    }

    private static float Coverage(int i, float duty) {
        float a = i / 64f, b = (i + 1) / 64f;
        return Mathf.Clamp01((Mathf.Min(b, duty) - a) * 64f);
    }


    // ---- the object's picture on the membrane: dark where there is material ----

    private void UpdatePicture() {
        GinixObjectSettings o = controller.Object;
        float w = (float)o.width;
        pictureHolder.localScale = new Vector3(1f, w, w);
        membraneWindow.localScale = new Vector3(membraneWindow.localScale.x, 1.4f * w, 1.4f * w);
        if (controller.ImageVersion == pictureVersion && o.invert == pictureInvert && pictureTexture != null) return;
        pictureVersion = controller.ImageVersion;
        pictureInvert = o.invert;
        GinixImage image = controller.Image;
        const int size = 256;
        if (pictureTexture == null) {
            pictureTexture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "ObjectPicture", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            picture.material.SetTexture("_BaseMap", pictureTexture);
            if (benchPicture != null) benchPicture.material.SetTexture("_BaseMap", pictureTexture);
        }
        var pixels = new Color32[size * size];
        int n = image.Size;
        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                // box average of the picture's pixels under this one (row 0 of the picture at the top)
                int x0 = x * n / size, x1 = Mathf.Max(x0 + 1, (x + 1) * n / size);
                int y0 = (size - 1 - y) * n / size, y1 = Mathf.Max(y0 + 1, (size - y) * n / size);
                int sum = 0, count = 0;
                for (int yy = y0; yy < y1; yy++) for (int xx = x0; xx < x1; xx++) { sum += image.Grey[yy * n + xx]; count++; }
                float grey = sum / (255f * count);
                float material = o.invert ? grey : 1 - grey;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * material));
            }
        }
        pictureTexture.SetPixels32(pixels);
        pictureTexture.Apply(true);
    }
}
