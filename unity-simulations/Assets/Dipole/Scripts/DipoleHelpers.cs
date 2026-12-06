using System;
using UnityEngine;


// What may be shown. A plain serializable class, so the page can send it as JSON (inside a preset, or alone for a
// partial change: JsonUtility.FromJsonOverwrite only touches the fields named in the JSON). The field names are the
// JSON keys.
[Serializable]
public class DipoleHelperFlags {
    public bool eLines = false;                                                 // Feldlinien E: the contours of Ψ
    public bool glow = false;                                                   // Feldstärke: |E| as a glow
    public bool bField = false;                                                 // Magnetfeld B: ⊙ / ⊗ in the plane
    public bool fronts = false;                                                 // Wellenfronten: crests in the equatorial plane
    public bool pattern = false;                                                // Abstrahlcharakteristik
    public bool lecher = false;                                                 // Spannung und Strom on the Lecher line
    public bool labels = true;                                                  // the curves' symbols (only with them)
}


// Switchboard for everything that helps reading the experiment but isn't part of the apparatus. In the editor the
// Inspector toggles work live, because the flags are applied every frame. All off = the bare experiment: the kit, the
// lamps, the ruler. The simulation shows only what the tab's physics has: no field lines with the reflector (the field
// is no longer axisymmetric), no pattern but in Abstrahlung, the line's curves only on the line.
public class DipoleHelpers : MonoBehaviour {
    [SerializeField] private DipoleController controller;
    [SerializeField] private DipoleFieldView field;
    [SerializeField] private GameObject pattern;
    [SerializeField] private DipoleLecherView lecher;
    [SerializeField] private GameObject lecherLabels;

    [SerializeField] private DipoleHelperFlags show = new DipoleHelperFlags();

    public DipoleHelperFlags Show => show;                                      // a reference: changes apply in the next frame

    void LateUpdate() {
        field.Lines = show.eLines;
        field.Glow = show.glow;
        field.BField = show.bField;
        field.Fronts = show.fronts;
        SetActive(pattern, show.pattern && controller.Tab == DipoleTab.Radiation);
        bool line = show.lecher && controller.Tab == DipoleTab.Lecher;
        SetActive(lecher.gameObject, line);
        SetActive(lecherLabels, line && show.labels);
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
