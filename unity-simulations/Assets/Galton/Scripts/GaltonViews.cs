using UnityEngine;


// Prepared camera views: the start view frames what the run uses (from the hopper's top down to the bins, in the
// sample tab down to the rail; more rows, a taller field), and a close view of the pin field's top rows where the balls
// make their decisions ("Nahansicht", from the page or a double-click on the stage). The camera glides there as after a
// drag (OrbitCamera.SetView); dragging and zooming still work from there. A new run (other rows) re-frames the start
// view if it is shown. The orbit's target is the board's axle.
public class GaltonViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Camera cam;
    [SerializeField] private GaltonController controller;
    [SerializeField] private float startYaw = -9f, startPitch = 5f, margin = 1.15f;
    [SerializeField] private float closeYaw = -6f, closePitch = 3f, closeDistance = 0.3f;

    public string Current { get; private set; } = "start";
    private int framedRun = -1;


    public void Show(string name) {
        GaltonBoard board = controller.Board;
        if (board == null) return;
        Vector3 axle = controller.transform.position;
        if (name == "close") {
            float y = (float)(board.FirstRowY - 4 * GaltonGeometry.RowSpacing);
            orbit.SetView(closeYaw, closePitch, closeDistance, controller.transform.TransformPoint(new Vector3(0f, y, 0f)) - axle);
            Current = "close";
        } else {
            bool samples = controller.Machine.Settings.SampleMode;
            float top = (float)board.HopperTop + 0.01f;
            float bottom = (float)(samples ? GaltonGeometry.RailY - 0.02 : GaltonGeometry.SlideBottom - 0.01);
            float height = top - bottom;
            float width = Mathf.Max((float)GaltonGeometry.HopperTopWidth, (board.Bins + 1) * (float)GaltonGeometry.Spacing) + 0.04f;
            float tanHalf = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad);
            float distance = margin * Mathf.Max(0.5f * height / tanHalf, 0.5f * width / (tanHalf * Mathf.Max(0.5f, cam.aspect)));
            orbit.SetView(startYaw, startPitch, distance, new Vector3(0f, 0.5f * (top + bottom), 0f));
            Current = "start";
        }
        framedRun = controller.Run;
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }

    public void Toggle() => Show(Current == "close" ? "start" : "close");

    void LateUpdate() {
        if (controller.Board != null && framedRun != controller.Run && !controller.Flipping && Current != "pose") Show(Current);
    }
}
