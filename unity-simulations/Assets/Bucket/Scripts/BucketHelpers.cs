using System;
using UnityEngine;


// What may be shown. A plain serializable class, so the page can send it as JSON (inside a preset, or alone for a
// partial change: JsonUtility.FromJsonOverwrite only touches the fields named in the JSON). The field names are the
// JSON keys.
[Serializable]
public class BucketHelperFlags {
    public bool flow = false;                                                   // Strömung: rheoscopic flakes and the dye line
    public bool ideal = false;                                                  // the ideal paraboloid, the rest level, the profile
    public bool forces = false;                                                 // the forces on a parcel at the surface
    public bool profile = false;                                                // the velocity along a radius
    public bool rays = false;                                                   // the mirror's rays (only with the mirror)
    public bool cut = false;                                                    // Schnitt: the half towards the camera cut away
    public bool labels = true;                                                  // the forces' symbols (only with them)
}


// Switchboard for everything that helps reading the experiment but isn't part of the apparatus. In the editor the
// Inspector toggles work live, because the flags are applied every frame. All off = the bare experiment with its
// instruments: the tachometer, the float, the ruler on the glass, and in the mirror tab the light on the screen.
public class BucketHelpers : MonoBehaviour {
    [SerializeField] private BucketFlow flow;
    [SerializeField] private GameObject ideal;
    [SerializeField] private GameObject forces;
    [SerializeField] private GameObject profile;
    [SerializeField] private BucketMirror mirror;
    [SerializeField] private GameObject labels;
    [SerializeField] private BucketCut cut;

    [SerializeField] private BucketHelperFlags show = new BucketHelperFlags();

    public BucketHelperFlags Show => show;                                      // a reference: changes apply in the next frame


    void LateUpdate() {
        SetActive(flow.gameObject, show.flow);
        SetActive(ideal, show.ideal);
        SetActive(forces, show.forces);
        SetActive(profile, show.profile);
        mirror.ShowRays = show.rays;
        if (cut != null) cut.On = show.cut;
        // the labels belong to the forces: drawn on top of everything, they would float about without them
        SetActive(labels, show.labels && show.forces);
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
