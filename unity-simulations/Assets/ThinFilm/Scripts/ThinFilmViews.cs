using UnityEngine;


// Prepared camera views (thin_films_plan.md §2): the start view (the station from the front, slightly above, the
// light box behind the camera), "Heranholen" close to the object of the tab (the film's middle, the rings' centre, a
// few fringes at the wedge's touching edge) and the monitor's screen. The camera glides there as after a drag
// (OrbitCamera.SetView); the orbit's target is the ViewTarget object (the object's centre).
public class ThinFilmViews : MonoBehaviour {
    [SerializeField] private OrbitCamera orbit;
    [SerializeField] private Camera cam;
    [SerializeField] private Transform orbitTarget;
    [SerializeField] private ThinFilmController controller;
    [SerializeField] private Transform monitorScreen;                           // faces −forward
    [SerializeField] private Vector2 monitorHalf = new Vector2(0.13f, 0.06f);
    [SerializeField] private float soapDistance = 0.17f, newtonDistance = 0.12f, wedgeDistance = 0.035f;
    [SerializeField] private float closePitch = 6f, monitorDistance = 0.22f, monitorPitch = 4f;

    public string Current { get; private set; } = "start";

    public void Show(string name) {
        switch (name) {
            case "close": {
                Transform film = controller.ActiveFilm.transform;
                Vector3 at;
                float distance;
                if (controller.Tab == "newton") {
                    (double cx, double cy) = controller.Glass.Contact;
                    at = film.TransformPoint(new Vector3((float)cx, (float)cy, 0f));
                    distance = newtonDistance;
                } else if (controller.Tab == "wedge") {
                    // the touching edge, where the colours are (a few fringes; with a 70 µm hair 1.5 mm wide)
                    at = film.TransformPoint(new Vector3(-(float)Wedge.SlideLength / 2 + 0.005f, 0f, 0f));
                    distance = wedgeDistance;
                } else {
                    at = film.position;
                    distance = soapDistance;
                }
                orbit.SetView(0f, closePitch, distance, at - orbitTarget.position);
                Current = "close";
                break;
            }
            case "monitor": {
                Vector3 normal = -monitorScreen.forward;
                float yaw = Mathf.Atan2(-normal.x, -normal.z) * Mathf.Rad2Deg;
                orbit.SetView(yaw, monitorPitch, monitorDistance, monitorScreen.position - orbitTarget.position);
                Current = "monitor";
                break;
            }
            default:
                orbit.ResetView();
                Current = "start";
                break;
        }
    }

    // does the point of the stage (viewport 0…1) fall on the monitor's screen (while it is shown)?
    public bool MonitorAt(float u, float v) {
        if (monitorScreen == null || !monitorScreen.gameObject.activeInHierarchy) return false;
        Ray ray = cam.ViewportPointToRay(new Vector3(u, v, 0f));
        var plane = new Plane(monitorScreen.forward, monitorScreen.position);
        if (!plane.Raycast(ray, out float s)) return false;
        Vector3 local = monitorScreen.InverseTransformPoint(ray.GetPoint(s));
        return Mathf.Abs(local.x) < monitorHalf.x && Mathf.Abs(local.y) < monitorHalf.y;
    }

    public void Pose(float yaw, float pitch, float distance, Vector3 offset) {
        orbit.SetView(yaw, pitch, distance, offset);
        Current = "pose";
    }
}
