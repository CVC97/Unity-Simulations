using UnityEngine;


// Prepared camera views: the start view (the bucket from the front, a little from above, the tachometer beside it) and
// a view from above into the bucket ("Von oben": the surface, the flakes, the dye spiral, the float), from the page
// (BucketBridge.SetView) or a double-click on the stage. The camera glides there as after a drag (OrbitCamera.SetView);
// dragging and zooming still work from there.
public class BucketViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private float topPitch = 78f;
    [SerializeField] private float topDistance = 0.62f;
    [SerializeField] private Vector3 topOffset = new Vector3(0f, -0.02f, 0f);   // from the target: the surface's middle

    public string Current { get; private set; } = "start";


    public void Show(string name) {
        if (name == "top") {
            orbit.SetView(orbit.transform.eulerAngles.y, topPitch, topDistance, topOffset);
            Current = "top";
        } else {
            orbit.ResetView();
            Current = "start";
        }
    }

    public void Toggle() => Show(Current == "top" ? "start" : "top");
}
