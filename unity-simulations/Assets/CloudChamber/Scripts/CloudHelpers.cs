using System;
using UnityEngine;


// What may be shown (cloud_chamber_plan.md §4.5). A plain serializable class, so the page can send it as JSON (inside a
// preset, or alone for a partial change). The field names are the JSON keys.
[Serializable]
public class CloudHelperFlags {
    public bool labels = false;                                                 // Teilchen: α, β⁻, μ … at each fresh track
    public bool ruler = false;                                                  // Maßstab: a centimetre grid on the plate
    public bool paths = false;                                                  // Bahn: the paths outside the layer
    public bool field = false;                                                  // Feld: ⊙ / ⊗ on the plate
}


// Switchboard for everything that helps reading the chamber but isn't part of it. All off = the bare chamber. The
// measured track (red, its circle) is the measurement's, not a helper.
public class CloudHelpers : MonoBehaviour {
    [SerializeField] private CloudLabels labels;
    [SerializeField] private GameObject ruler;
    [SerializeField] private CloudPaths paths;
    [SerializeField] private CloudFieldSymbols fieldSymbols;

    [SerializeField] private CloudHelperFlags show = new CloudHelperFlags();

    public CloudHelperFlags Show => show;                                       // a reference: changes apply in the next frame

    void Update() {
        labels.Show = show.labels;
        if (ruler.activeSelf != show.ruler) ruler.SetActive(show.ruler);
        paths.ShowPaths = show.paths;
        fieldSymbols.Show = show.field;
    }
}
