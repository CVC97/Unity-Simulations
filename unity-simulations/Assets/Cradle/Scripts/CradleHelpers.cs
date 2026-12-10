using System;
using UnityEngine;


// What may be shown. A plain serializable class, so the page can send it as JSON (inside a preset, or alone for a
// partial change: JsonUtility.FromJsonOverwrite only touches the fields named in the JSON). The field names are the
// JSON keys.
[Serializable]
public class CradleHelperFlags {
    public bool momentum = false;                                               // Impuls: a white arrow at each ball
    public bool force = false;                                                  // Kraft: red arrows at each pressed contact
    public bool energy = false;                                                 // Energie: bars under the balls and at the side
    public bool labels = true;                                                  // the arrows' symbols (the master switch only)
}


// Switchboard for everything that helps reading the experiment but isn't part of the apparatus. In the editor the
// Inspector toggles work live, because the flags are applied every frame. All off = the bare experiment: the frame,
// the balls, the scale arcs, the oscilloscope.
public class CradleHelpers : MonoBehaviour {
    [SerializeField] private CradleArrows arrows;
    [SerializeField] private CradleEnergyBars bars;
    [SerializeField] private GameObject momentumLabels, forceLabels;

    [SerializeField] private CradleHelperFlags show = new CradleHelperFlags();

    public CradleHelperFlags Show => show;                                      // a reference: changes apply in the next frame


    void Update() {
        arrows.ShowMomentum = show.momentum;
        arrows.ShowForce = show.force;
        bars.Show = show.energy;
        if (momentumLabels.activeSelf != (show.momentum && show.labels)) momentumLabels.SetActive(show.momentum && show.labels);
        if (forceLabels.activeSelf != (show.force && show.labels)) forceLabels.SetActive(show.force && show.labels);
    }
}
