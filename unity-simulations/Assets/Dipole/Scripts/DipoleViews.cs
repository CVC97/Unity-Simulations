using UnityEngine;


// Prepared camera views, relative to the view target at the transmitter's feed point: each tab's start view (the field
// plane from the front; the receiver seen from the front right; the standing wave between transmitter and plate; the
// Lecher line from above the front) and "Von oben" (the equatorial plane with its wave fronts), from the page
// (DipoleBridge.SetView) or a double-click on the stage. The camera glides there as after a drag (OrbitCamera.SetView).
public class DipoleViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private DipoleController controller;

    [System.Serializable]
    private struct View {
        public float yaw, pitch, distance;
        public Vector3 offset;
        public View(float yaw, float pitch, float distance, Vector3 offset) {
            this.yaw = yaw; this.pitch = pitch; this.distance = distance; this.offset = offset;
        }
    }

    [SerializeField] private View radiation = new View(0f, 6f, 2.4f, new Vector3(0.45f, 0.2f, 0f));
    [SerializeField] private View polarisation = new View(32f, 12f, 1.55f, new Vector3(0.5f, -0.05f, 0f));
    [SerializeField] private View standing = new View(0f, 8f, 2.3f, new Vector3(0.72f, 0.15f, 0f));
    [SerializeField] private View lecher = new View(6f, 32f, 1.6f, new Vector3(0.9f, -0.27f, 0f));      // the line's middle
    [SerializeField] private View top = new View(0f, 84f, 3.3f, new Vector3(0.55f, 0f, 0f));

    public string Current { get; private set; } = "start";

    public void Show(string name) {
        View v;
        if (name == "top") {
            v = top;
            Current = "top";
        } else {
            v = controller.Tab switch {
                DipoleTab.Polarisation => polarisation,
                DipoleTab.Standing => standing,
                DipoleTab.Lecher => lecher,
                _ => radiation,
            };
            Current = "start";
        }
        orbit.SetView(v.yaw, v.pitch, v.distance, v.offset);
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }

    public void Toggle() => Show(Current == "top" ? "start" : "top");
}
