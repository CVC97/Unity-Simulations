using System;
using UnityEngine;


// What may be shown (thin_films_plan.md §4.7). A plain serializable class, so the page can send it as JSON (inside a
// preset, or alone for a partial change). The field names are the JSON keys.
[Serializable]
public class ThinFilmHelperFlags {
    public bool thickness = false;                                              // Dicke: the profile on the monitor
    public bool spectrum = false;                                               // Spektrum: the measured point's spectrum
    public bool ruler = false;                                                  // Maßstab: millimetres on the wedge and the Newton glass
    public bool rays = false;                                                   // Strahlen: the cut with the two reflections
}


// Switchboard for everything that helps reading the films but isn't part of the experiment. All off = the bare
// experiment (the monitor goes too). The measured point (red) is the measurement's, not a helper.
public class ThinFilmHelpers : MonoBehaviour {
    [SerializeField] private ThinFilmController controller;
    [SerializeField] private ThinFilmMonitor monitor;
    [SerializeField] private GameObject newtonRuler, wedgeRuler;

    [SerializeField] private ThinFilmHelperFlags show = new ThinFilmHelperFlags();

    public ThinFilmHelperFlags Show => show;                                    // a reference: changes apply in the next frame

    void Update() {
        monitor.ShowThickness = show.thickness;
        monitor.ShowSpectrum = show.spectrum;
        monitor.ShowRays = show.rays;
        bool newton = show.ruler && controller.Tab == "newton", wedge = show.ruler && controller.Tab == "wedge";
        if (newtonRuler != null && newtonRuler.activeSelf != newton) newtonRuler.SetActive(newton);
        if (wedgeRuler != null && wedgeRuler.activeSelf != wedge) wedgeRuler.SetActive(wedge);
    }
}
