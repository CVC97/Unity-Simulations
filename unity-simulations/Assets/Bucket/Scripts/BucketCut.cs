using UnityEngine;


// The helper "Schnitt" (Carlo, 2026-12-06: from the side the paraboloid hides inside the glass, only the rim line
// shows): the half of glass and liquid towards the camera is cut away, as in a textbook's cut-away drawing. The cut
// is the plane through the axis that faces the camera, the plane the guides, the velocity arrows and the forces are
// drawn in, so the ideal parabola lies on the cut face. A drawing device, not the apparatus: a chip, off with the
// master switch.
// Glass, its floor, the rings and the rest mark are axisymmetric, so their halves (under `cutRoot`, built by the setup
// with z ≥ 0) simply face the camera instead of turning with the turntable; the whole parts are hidden meanwhile. The
// liquid cuts itself (BucketSurface.SetCut: half the surface, half its side wall, the section face); the flakes and the
// dye on the removed half are not drawn (BucketFlow). The float stays whole. Sits on the Room.
public class BucketCut : MonoBehaviour {
    [SerializeField] private GameObject[] whole;                                // the turning glass parts, hidden while cut
    [SerializeField] private Transform cutRoot;                                 // their halves (local z ≥ 0), shown while cut
    [SerializeField] private BucketSurface surface;

    public bool On { get; set; }
    public Vector3 Towards { get; private set; } = Vector3.back;                // horizontal, from the axis to the camera

    private Camera cam;
    private bool shown;


    void Start() => Apply(true);

    void LateUpdate() {
        if (cam == null) cam = Camera.main;
        BucketController.FacingPlane(cam, out _, out Vector3 towards);
        Towards = towards;
        Apply(false);
        if (On) {
            Quaternion facing = Quaternion.LookRotation(-towards, Vector3.up);   // local +z away from the camera
            cutRoot.rotation = facing;
            surface.transform.rotation = facing;
        }
    }

    private void Apply(bool force) {
        if (!force && shown == On) return;
        shown = On;
        foreach (GameObject part in whole) {
            if (part != null) part.SetActive(!On);
        }
        cutRoot.gameObject.SetActive(On);
        surface.SetCut(On);
    }
}
