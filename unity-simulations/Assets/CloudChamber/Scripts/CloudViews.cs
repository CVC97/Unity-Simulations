using UnityEngine;


// Prepared camera views (cloud_chamber_plan.md §2): the start view from the front above at ≈ 50° (the plate fills the
// view, the light strip at the side), "Quelle heranholen" straight down onto the source's area, and the plate's centre
// from above. The double-click is taken by the measurement, so the close view comes from the stage button only. The
// camera glides there as after a drag (OrbitCamera.SetView); the orbit's target is the ViewTarget object (the plate's
// centre).
public class CloudViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Transform orbitTarget;
    [SerializeField] private CloudController controller;
    [SerializeField] private float sourcePitch = 86f, sourceDistance = 0.2f, sourceYaw = 0f;
    [SerializeField] private float topPitch = 87f, topDistance = 0.78f;

    public string Current { get; private set; } = "start";

    public void Show(string name) {
        switch (name) {
            case "source":
            case "close": {
                // above the source, shifted towards where its tracks go (−x)
                Vector3 at = controller.ToWorld(CloudGeometry.SourcePosition + new Vec3d(-0.03, 0, 0));
                orbit.SetView(sourceYaw, sourcePitch, sourceDistance, at - orbitTarget.position);
                Current = "source";
                break;
            }
            case "top":
                orbit.SetView(0f, topPitch, topDistance, controller.ToWorld(new Vec3d(0, 0.005, 0)) - orbitTarget.position);
                Current = "top";
                break;
            default:
                orbit.ResetView();
                Current = "start";
                break;
        }
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }
}
