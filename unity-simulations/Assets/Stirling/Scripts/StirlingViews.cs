using UnityEngine;


// Prepared camera views: the start view (engine and oscilloscope together) and a close view of the oscilloscope's
// screen ("Bildschirm"), from the page (StirlingBridge.SetView) or a double-click on the stage. The camera glides there
// as after a drag (OrbitCamera.SetView); dragging and zooming still work from there.
public class StirlingViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Transform orbitTarget;                             // the orbit camera's target
    [SerializeField] private Transform screen;                                  // the oscilloscope's screen (faces −z)
    [SerializeField] private float screenDistance = 0.28f;
    [SerializeField] private float screenPitch = 6f;

    public string Current { get; private set; } = "engine";


    public void Show(string name) {
        if (name == "scope") {
            // in front of the screen, along its normal; the orbit offset is relative to the target
            Vector3 normal = -screen.forward;
            float yaw = Mathf.Atan2(-normal.x, -normal.z) * Mathf.Rad2Deg;
            orbit.SetView(yaw, screenPitch, screenDistance, screen.position - orbitTarget.position);
            Current = "scope";
        } else {
            orbit.ResetView();
            Current = "engine";
        }
    }

    public void Toggle() => Show(Current == "scope" ? "engine" : "scope");
}
