using UnityEngine;


// Prepared camera views: the start view frames what the run uses (from the hopper's top down to the bins, in the
// sample tab down to the rail; more rows, a taller field), and three close views of a tab's detail (Carlo, 2026-12-06:
// one stage button whose target follows the tab, not a button per view):
//   "pins"   the pin field's top rows, where the balls make their decisions and Pascal's numbers stand ("close" too)
//   "bins"   the bins with the mean and σ under them, where the pile meets the curve
//   "rail"   the bottom of the bins, the slide and the bead rail with its scale (the sample tab)
// From the page or a double-click on the stage. The camera glides there as after a drag (OrbitCamera.SetView). In the
// close views a drag slides the view over the board instead of orbiting (OrbitCamera.SetPan; Carlo, 2026-12-06: zoomed
// in on the bins, orbiting turned the board away instead of moving along it), within the detail's area; zooming works
// as everywhere. The start view orbits. A new run (other rows) re-frames the view shown. The orbit's target is
// the board's axle.
public class GaltonViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Camera cam;
    [SerializeField] private GaltonController controller;
    [SerializeField] private float startYaw = -9f, startPitch = 5f, margin = 1.15f;
    [SerializeField] private float closeYaw = -6f, closePitch = 3f, closeDistance = 0.3f;
    [SerializeField] private float detailMargin = 1.08f;

    public string Current { get; private set; } = "start";
    private int framedRun = -1;


    public void Show(string name) {
        GaltonBoard board = controller.Board;
        if (board == null) return;
        Vector3 axle = controller.transform.position;
        float binsHalf = 0.5f * (board.Bins + 0.6f) * (float)GaltonGeometry.Spacing;
        switch (name) {
            case "pins":
            case "close": {
                float y = (float)(board.FirstRowY - 4 * GaltonGeometry.RowSpacing);
                Vector3 centre = controller.transform.TransformPoint(new Vector3(0f, y, 0f)) - axle;
                orbit.SetView(closeYaw, closePitch, closeDistance, centre);
                // the whole pin field, from above the first row down to the bins' tops
                PanWithin(centre, 0.5f * board.Bins * (float)GaltonGeometry.Spacing, (float)GaltonGeometry.BinTop, (float)board.FirstRowY + 0.02f);
                Current = "pins";
                break;
            }
            case "bins":
                // the bins from their tops down to the slide, where the mean and σ are drawn
                Frame((float)GaltonGeometry.BinTop + 0.012f, (float)GaltonGeometry.SlideBottom - 0.006f, binsHalf, closeYaw, closePitch, detailMargin);
                PanWithin(FrameCentre((float)GaltonGeometry.BinTop + 0.012f, (float)GaltonGeometry.SlideBottom - 0.006f),
                          binsHalf, (float)GaltonGeometry.SlideBottom, (float)GaltonGeometry.BinTop);
                Current = "bins";
                break;
            case "rail":
                // the sample's small piles, the slide, the rail with its beads, its scale and the means' brackets
                Frame((float)GaltonGeometry.BinFloor + 0.05f, (float)GaltonGeometry.RailY - 0.026f, (float)GaltonGeometry.RailHalfWidth + 0.01f,
                      closeYaw, closePitch, detailMargin);
                PanWithin(FrameCentre((float)GaltonGeometry.BinFloor + 0.05f, (float)GaltonGeometry.RailY - 0.026f),
                          (float)GaltonGeometry.RailHalfWidth, (float)GaltonGeometry.RailY - 0.026f, (float)GaltonGeometry.BinFloor + 0.05f);
                Current = "rail";
                break;
            default: {
                bool samples = controller.Machine.Settings.SampleMode;
                float top = (float)board.HopperTop + 0.01f;
                float bottom = (float)(samples ? GaltonGeometry.RailY - 0.02 : GaltonGeometry.SlideBottom - 0.01);
                float half = 0.5f * Mathf.Max((float)GaltonGeometry.HopperTopWidth, (board.Bins + 1) * (float)GaltonGeometry.Spacing) + 0.02f;
                Frame(top, bottom, half, startYaw, startPitch, margin);
                Current = "start";
                break;
            }
        }
        framedRun = controller.Run;
    }

    // the camera at a distance that shows the board from `top` to `bottom` and ± `halfWidth` (board coordinates)
    private void Frame(float top, float bottom, float halfWidth, float yaw, float pitch, float m) {
        float tanHalf = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad);
        float distance = m * Mathf.Max(0.5f * (top - bottom) / tanHalf, halfWidth / (tanHalf * Mathf.Max(0.5f, cam.aspect)));
        orbit.SetView(yaw, pitch, distance, new Vector3(0f, 0.5f * (top + bottom), 0f));
    }

    private static Vector3 FrameCentre(float top, float bottom) => new Vector3(0f, 0.5f * (top + bottom), 0f);

    // drags slide the view: the camera's target anywhere over ± halfWidth and bottom … top (board coordinates; the
    // view's own centre always inside)
    private void PanWithin(Vector3 centre, float halfWidth, float bottom, float top) {
        orbit.SetPan(new Vector3(-halfWidth, Mathf.Min(bottom, centre.y), centre.z),
                     new Vector3(halfWidth, Mathf.Max(top, centre.y), centre.z));
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }

    void LateUpdate() {
        if (controller.Board != null && framedRun != controller.Run && !controller.Flipping && Current != "pose") Show(Current);
    }
}
