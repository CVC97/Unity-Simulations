using UnityEngine;


// Prepared camera views: the start view of the apparatus in use (the machine with its instruments, or the swing seen
// from the front left so it swings across the picture) and a close view of the oscilloscope's screen, from the page
// (MotorBridge.SetView) or a double-click on the stage. The camera glides there as after a drag (OrbitCamera.SetView).
public class MotorViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Transform orbitTarget;
    [SerializeField] private MotorController controller;
    [SerializeField] private Transform screen;                                  // the oscilloscope's screen (faces −z)
    [SerializeField] private float screenDistance = 0.28f;
    [SerializeField] private float screenPitch = 6f;
    [SerializeField] private float swingYaw = 40f, swingPitch = 16f, swingDistance = 0.42f;     // into the magnet's opening
    [SerializeField] private Vector3 swingOffset = new Vector3(-0.01f, 0.03f, 0.03f);  // from the target

    public string Current { get; private set; } = "start";

    public void Show(string name) {
        if (name == "scope") {
            Vector3 normal = -screen.forward;
            float yaw = Mathf.Atan2(-normal.x, -normal.z) * Mathf.Rad2Deg;
            orbit.SetView(yaw, screenPitch, screenDistance, screen.position - orbitTarget.position);
            Current = "scope";
        } else if (controller.IsSwing) {
            orbit.SetView(swingYaw, swingPitch, swingDistance, swingOffset);
            Current = "start";
        } else {
            orbit.ResetView();
            Current = "start";
        }
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }

    public void Toggle() => Show(Current == "scope" ? "start" : "scope");
}
