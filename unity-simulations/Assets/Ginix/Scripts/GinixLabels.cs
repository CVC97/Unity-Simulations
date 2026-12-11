using TMPro;
using UnityEngine;


// The planes' labels with their distances (Beschriftung): the focus, the lattice, the object plane, the detector; a
// constant size on the screen, turned to the camera, the lattice's raised when it would sit on the object's.
public class GinixLabels : MonoBehaviour {
    [SerializeField] private GinixController controller;
    [SerializeField] private GinixApparatus apparatus;
    [SerializeField] private Camera cam;
    [SerializeField] private Transform focus, lattice, objectPlane, detector;   // holders; their TMP child shows the text
    [SerializeField] private float sizePerMetre = 0.16f;                        // the text's scale per metre of camera distance (font size 1 = 0.1 m)
    [SerializeField] private float maxScale = 0.6f;

    private TextMeshPro latticeText, objectText, detectorText;

    // set by GinixViews while the monitors are looked at: the labels are drawn on top and would cover the screens
    public static bool Suppressed;

    void Awake() {
        latticeText = lattice.GetComponentInChildren<TextMeshPro>(true);
        objectText = objectPlane.GetComponentInChildren<TextMeshPro>(true);
        detectorText = detector.GetComponentInChildren<TextMeshPro>(true);
    }

    void LateUpdate() {
        bool shown = !Suppressed;
        focus.gameObject.SetActive(shown);
        objectPlane.gameObject.SetActive(shown);
        detector.gameObject.SetActive(shown);
        bool latticeOn = controller.Lattice.on && shown;
        lattice.gameObject.SetActive(latticeOn);
        latticeText.text = "Gitter  " + GinixFormat.Position(controller.Lattice.z);
        objectText.text = (controller.Object.on && controller.Tab != GinixTab.Carpet ? "Objekt  " : "Objektebene  ") + GinixFormat.Position(controller.Object.z);
        detectorText.text = "Detektor  " + GinixFormat.Position(controller.DetectorZ);

        Place(focus, 0f, -1.4f);
        Place(objectPlane, apparatus.ObjectX, 1.4f);
        // the lattice's label one line higher when the two would overlap on the screen
        float lift = 1.4f;
        if (latticeOn) {
            Vector3 a = cam.WorldToScreenPoint(GinixLayout.OnBeam(apparatus.LatticeX));
            Vector3 b = cam.WorldToScreenPoint(GinixLayout.OnBeam(apparatus.ObjectX));
            if (Mathf.Abs(a.x - b.x) < 0.12f * Screen.width) lift = 3.0f;
            Place(lattice, apparatus.LatticeX, lift);
        }
        Place(detector, apparatus.DetectorX, 3.2f);
    }

    // above (or below) the point on the beam, `lines` text heights away; scaled with the distance to the camera
    private void Place(Transform holder, float x, float lines) {
        Vector3 anchor = GinixLayout.OnBeam(x);
        float distance = Vector3.Distance(cam.transform.position, anchor);
        float scale = Mathf.Min(maxScale, sizePerMetre * distance);
        holder.position = anchor + cam.transform.up * (lines * scale * 0.1f);   // in text heights
        holder.rotation = cam.transform.rotation;
        holder.localScale = Vector3.one * scale;
    }
}
