using UnityEngine;


// At speed the flywheel's spokes alias (wagon-wheel effect: at 10 rev/s and 60 fps the wheel turns 60° per frame, the
// spokes are 60° apart, so they seem to stand). A blurred disc (the spokes smeared round, a radial alpha texture) takes
// over from the spokes as the angle turned per frame grows, like the Foucault-Pendel's fan; the spokes hide at half.
// The stroboscope freezes the wheel: then the spokes are drawn sharp.
public class FlywheelBlur : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    [SerializeField] private Renderer disc;                                     // transparent, its alpha scaled here
    [SerializeField] private Renderer[] spokes;
    [SerializeField] private int spokeCount = 6;
    [SerializeField] private float fromShare = 0.12f, fullShare = 0.45f;        // of the spoke spacing per frame
    [SerializeField] private float smoothing = 0.15f;                           // s

    private MaterialPropertyBlock block;
    private Color baseColor;
    private float amount;


    void Awake() {
        block = new MaterialPropertyBlock();
        baseColor = disc.sharedMaterial.GetColor("_BaseColor");
    }

    void LateUpdate() {
        float spacing = 2 * Mathf.PI / spokeCount;
        // the true motion, not the drawn one: the parts may be shown slowed (StirlingController.maxDegreesPerFrame),
        // the wheel's blur stays what a camera at this frame rate would see
        float perFrame = Mathf.Abs(controller.SeenDeltaAngle);
        float target = controller.StrobeActive ? 0f
            : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fromShare * spacing, fullShare * spacing, perFrame));
        if (Time.unscaledDeltaTime > 0f && Time.deltaTime > 0f) {              // paused: keep the picture as it is
            amount = Mathf.Lerp(amount, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothing));
        }
        bool showDisc = amount > 0.01f;
        disc.enabled = showDisc;
        if (showDisc) {
            Color c = baseColor;
            c.a *= amount;
            block.SetColor("_BaseColor", c);
            disc.SetPropertyBlock(block);
        }
        bool showSpokes = amount < 0.5f;
        foreach (Renderer r in spokes) {
            if (r.enabled != showSpokes) r.enabled = showSpokes;
        }
    }
}
