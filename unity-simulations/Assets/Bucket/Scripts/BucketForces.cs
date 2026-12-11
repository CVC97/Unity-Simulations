using UnityEngine;


// The helper "Kräfte" (bucket_plan.md §4.5, the Mitrotierend tab): the forces on a small parcel of liquid at the surface,
// 6 cm from the axis in the plane facing the camera (to the right), per unit mass, drawn on top of everything (they
// point into the liquid).
//  Lab's frame:    G⃗ (grey, down) and F⃗_D, the pressure of the liquid around it (white, perpendicular to the surface);
//                  their sum is the centripetal force F⃗_zp = −m r ω² (red, towards the axis) that keeps it on its circle.
//  Bucket's frame: G⃗, F⃗_D and the centrifugal force F⃗_zf = m r Ω_b² (red, outwards), and, while the liquid still moves
//                  in the bucket, the Coriolis force F⃗_C = 2 m Ω_b v_rel (red, radial; hidden below 2 % of g). Turning
//                  rigidly, G⃗ + F⃗_zf is balanced by F⃗_D: the surface is perpendicular to g⃗ + centrifugal acceleration.
// The parcel's rate is the liquid's ω(r), so during spin-up the forces belong to the surface as it is then.
public class BucketForces : MonoBehaviour {
    [SerializeField] private BucketController controller;
    [SerializeField] private VectorArrow3D gravity, pressure, centripetal, centrifugal, coriolis;
    [SerializeField] private Transform parcel;
    [SerializeField] private float radius = 0.06f;                              // m from the axis
    [SerializeField] private float scale = 0.006f;                              // m of arrow per m/s² (g: 5.9 cm)

    private Camera cam;


    void LateUpdate() {
        BucketModel m = controller.Model;
        if (m == null) return;
        if (cam == null) cam = Camera.main;
        BucketController.FacingPlane(cam, out Vector3 right, out _);
        Vector3 at = controller.SurfacePoint(right, radius);
        if (parcel != null) parcel.position = at;

        float g = (float)m.Parameters.Gravity, w = (float)m.RateAt(radius), wb = (float)m.BucketRate;
        float inward = radius * w * w;                                          // the centripetal acceleration
        Vector3 down = Vector3.down * g;
        Vector3 fromPressure = -down - right * inward;                          // ⊥ the surface, slope r ω²/g
        Draw(gravity, at, down);
        Draw(pressure, at, fromPressure);
        bool lab = controller.SelectedFrame == BucketController.Frame.Lab;
        Draw(centripetal, at, lab ? -right * inward : Vector3.zero);
        Draw(centrifugal, at, lab ? Vector3.zero : right * (radius * wb * wb));
        float coriolisOut = 2 * wb * radius * (w - wb);
        Draw(coriolis, at, !lab && Mathf.Abs(coriolisOut) > 0.02f * g ? right * coriolisOut : Vector3.zero);
    }

    private void Draw(VectorArrow3D arrow, Vector3 origin, Vector3 acceleration) {
        if (arrow == null) return;
        bool on = acceleration.sqrMagnitude > 1e-8f;
        if (arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
        if (on) arrow.Draw(origin, acceleration * scale);
    }
}
