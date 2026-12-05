using System;
using UnityEngine;


// What may be shown. A plain serializable class, so the page can send it as JSON (inside a preset, or alone for a
// partial change: JsonUtility.FromJsonOverwrite only touches the fields named in the JSON). The field names are the
// JSON keys.
[Serializable]
public class MotorHelperFlags {
    public bool current = false;                                                // Strom: dots along the conductors
    public bool forces = false;                                                 // Kräfte: on the coil's sides, the torque; on the rod
    public bool field = false;                                                  // Magnetfeld: field lines and B
    public bool strobe = false;                                                 // Stroboskop (the machine)
    public bool labels = true;                                                  // the arrows' symbols (only with them)
}


// Switchboard for everything that helps reading the experiment but isn't part of the apparatus. In the editor the
// Inspector toggles work live, because the flags are applied every frame. All off = the bare experiment with its
// instruments: the meters, the oscilloscope, the supply's display, the lamp, the sparks (they are the experiment).
public class MotorHelpers : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private GameObject current;
    [SerializeField] private MotorForces forces;
    [SerializeField] private GameObject fieldLines;
    [SerializeField] private GameObject forceLabels, fieldLabels;

    [SerializeField] private MotorHelperFlags show = new MotorHelperFlags();

    public MotorHelperFlags Show => show;                                       // a reference: changes apply in the next frame

    void LateUpdate() {
        SetActive(current, show.current);
        forces.ShowForces = show.forces;
        forces.ShowField = show.field;
        SetActive(fieldLines, show.field);
        // the labels belong to their arrows: drawn on top of everything, they'd float about without them
        SetActive(forceLabels, show.labels && show.forces);
        SetActive(fieldLabels, show.labels && show.field);
        controller.Strobe = show.strobe;
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
