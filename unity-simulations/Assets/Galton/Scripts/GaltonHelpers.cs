using System;
using UnityEngine;


// What may be shown. A plain serializable class, so the page can send it as JSON (inside a preset, or alone for a
// partial change: JsonUtility.FromJsonOverwrite only touches the fields named in the JSON). The field names are the
// JSON keys.
[Serializable]
public class GaltonHelperFlags {
    public bool curve = false;                                                  // Verteilung: the binomial on the glass, its Gauss curve dashed
    public bool pascal = false;                                                 // Wege: the number of paths to each pin
    public bool path = false;                                                   // Ein Weg: a red ball, its path and decisions
    public bool stats = false;                                                  // Mittelwert und σ under the bins
    public bool errors = false;                                                 // Streuung: ± √(N p_k q_k) on the curve
    public bool counts = false;                                                 // Zählung: the count above each pile
}


// Switchboard for everything that helps reading the experiment but isn't part of the apparatus. In the editor the
// Inspector toggles work live, because the flags are applied every frame. All off = the bare experiment: the board, the
// balls, the scales on the glass (bin numbers, counts), in the sample tab the beads.
public class GaltonHelpers : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private GaltonGuides guides;
    [SerializeField] private GaltonPathView path;
    [SerializeField] private GaltonNumbers numbers;

    [SerializeField] private GaltonHelperFlags show = new GaltonHelperFlags();

    public GaltonHelperFlags Show => show;                                      // a reference: changes apply in the next frame


    void Update() {
        guides.ShowCurve = show.curve;
        guides.ShowStats = show.stats;
        guides.ShowErrors = show.errors;
        numbers.ShowPascal = show.pascal;
        numbers.ShowCounts = show.counts;
        controller.FollowPath = show.path;
        path.Show = show.path;
    }
}
