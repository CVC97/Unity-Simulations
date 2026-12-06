using UnityEngine;


// Prepared camera views: the start view frames what the run uses (from the hopper's top down to the bins, in the
// sample tab down to the rail; more rows, a taller field), and three close views of a tab's detail (Carlo, 2026-12-06:
// one stage button whose target follows the tab, not a button per view):
//   "pins"   the pin field's top rows, where the balls make their decisions and Pascal's numbers stand ("close" too)
//   "bins"   the bins with the mean and σ under them, where the pile meets the curve
//   "rail"   the bottom of the bins, the slide and the bead rail with its scale (the sample tab)
// The stage button shows the tab's detail; a double-click shows the one under the pointer (ShowAt; Carlo, 2026-12-06:
// in the first two tabs the statistics could not be brought close): on the pin field the pins around that spot, below
// them the bins, in the sample tab the rail. The camera glides there as after a drag (OrbitCamera.SetView). In the
// close views a drag slides the view over the board instead of orbiting (OrbitCamera.SetPan; Carlo, 2026-12-06: zoomed
// in on the bins, orbiting turned the board away instead of moving along it), over the whole board, so the pins and
// the statistics are one drag apart; zooming works as everywhere. The start view orbits. A new run (other rows)
// re-frames the view shown. The orbit's target is the board's axle.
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
        float binsHalf = 0.5f * (board.Bins + 0.6f) * (float)GaltonGeometry.Spacing;
        switch (name) {
            case "pins":
            case "close":
                ShowPins(0f, (float)(board.FirstRowY - 4 * GaltonGeometry.RowSpacing));
                break;
            case "bins":
                // the bins from their tops down to the slide, where the mean and σ are drawn
                Frame((float)GaltonGeometry.BinTop + 0.012f, (float)GaltonGeometry.SlideBottom - 0.006f, binsHalf, closeYaw, closePitch, detailMargin);
                PanOverBoard(FrameCentre((float)GaltonGeometry.BinTop + 0.012f, (float)GaltonGeometry.SlideBottom - 0.006f));
                Current = "bins";
                break;
            case "rail":
                // the sample's small piles, the slide, the rail with its beads, its scale and the means' brackets
                Frame((float)GaltonGeometry.BinFloor + 0.05f, (float)GaltonGeometry.RailY - 0.026f, (float)GaltonGeometry.RailHalfWidth + 0.01f,
                      closeYaw, closePitch, detailMargin);
                PanOverBoard(FrameCentre((float)GaltonGeometry.BinFloor + 0.05f, (float)GaltonGeometry.RailY - 0.026f));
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

    // the close view under a point of the stage (viewport 0…1, from the bottom left), for a double-click; `fallback`
    // when the pointer is not over the board's plane
    public void ShowAt(float u, float v, string fallback) {
        GaltonBoard board = controller.Board;
        if (board == null) return;
        Transform t = controller.transform;
        Ray ray = cam.ViewportPointToRay(new Vector3(u, v, 0f));
        if (!new Plane(t.forward, t.position).Raycast(ray, out float enter)) { Show(fallback); return; }
        Vector3 p = t.InverseTransformPoint(ray.GetPoint(enter));                // board coordinates
        if (p.y > GaltonGeometry.BinTop) {
            // the pins around the spot; not so low that the view is mostly bins, not above the usual top rows
            float half = 0.5f * board.Bins * (float)GaltonGeometry.Spacing;
            ShowPins(Mathf.Clamp(p.x, -half, half),
                     Mathf.Clamp(p.y, (float)GaltonGeometry.BinTop + 0.06f, (float)(board.FirstRowY - 4 * GaltonGeometry.RowSpacing)));
        } else {
            Show(controller.Machine.Settings.SampleMode ? "rail" : "bins");
        }
    }

    private void ShowPins(float x, float y) {
        Vector3 centre = controller.transform.TransformPoint(new Vector3(x, y, 0f)) - controller.transform.position;
        orbit.SetView(closeYaw, closePitch, closeDistance, centre);
        PanOverBoard(centre);
        Current = "pins";
        framedRun = controller.Run;
    }

    // the camera at a distance that shows the board from `top` to `bottom` and ± `halfWidth` (board coordinates)
    private void Frame(float top, float bottom, float halfWidth, float yaw, float pitch, float m) {
        float tanHalf = Mathf.Tan(0.5f * cam.fieldOfView * Mathf.Deg2Rad);
        float distance = m * Mathf.Max(0.5f * (top - bottom) / tanHalf, halfWidth / (tanHalf * Mathf.Max(0.5f, cam.aspect)));
        orbit.SetView(yaw, pitch, distance, new Vector3(0f, 0.5f * (top + bottom), 0f));
    }

    private static Vector3 FrameCentre(float top, float bottom) => new Vector3(0f, 0.5f * (top + bottom), 0f);

    // drags slide the view: the camera's target anywhere over the board the run uses, from above the first row down to
    // the slide (in the sample tab the rail) and across the bins (board coordinates; the view's own centre always inside)
    private void PanOverBoard(Vector3 centre) {
        GaltonBoard board = controller.Board;
        bool samples = controller.Machine.Settings.SampleMode;
        float half = 0.5f * (board.Bins + 0.6f) * (float)GaltonGeometry.Spacing;
        if (samples) half = Mathf.Max(half, (float)GaltonGeometry.RailHalfWidth);
        float bottom = (float)(samples ? GaltonGeometry.RailY - 0.026 : GaltonGeometry.SlideBottom);
        float top = (float)board.FirstRowY + 0.02f;
        orbit.SetPan(new Vector3(Mathf.Min(-half, centre.x), Mathf.Min(bottom, centre.y), centre.z),
                     new Vector3(Mathf.Max(half, centre.x), Mathf.Max(top, centre.y), centre.z));
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }

    void LateUpdate() {
        if (controller.Board != null && framedRun != controller.Run && !controller.Flipping && Current != "pose") Show(Current);
    }
}
