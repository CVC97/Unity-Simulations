using System;
using UnityEngine;


// What may be shown. A plain serializable class, so the page can send it as JSON (inside a preset, or alone for a
// partial change: JsonUtility.FromJsonOverwrite only touches the fields named in the JSON). The field names are the
// JSON keys.
[Serializable]
public class StirlingHelperFlags {
    public bool gas = true;                                                     // the gas made visible (motes)
    public bool ideal = false;                                                  // the ideal cycle on the oscilloscope
    public bool energy = false;                                                 // Q_H, Q_C, W as arrows, widths ∝ power
    public bool strobe = false;                                                 // the stroboscope freezes the engine
    public bool labels = true;                                                  // the energy arrows' symbols (only with them)
}


// Switchboard for everything that helps reading the machine but isn't part of the apparatus. In the editor the
// Inspector toggles work live, because the flags are applied every frame. All off = the bare experiment with its
// instruments: the oscilloscope (with its loop) and the brake stay, like the Foucault-Pendel's degree ring.
public class StirlingHelpers : MonoBehaviour {
    [SerializeField] private StirlingController controller;
    [SerializeField] private GasMotes gas;
    [SerializeField] private Oscilloscope scope;
    [SerializeField] private GameObject energy;
    [SerializeField] private GameObject labels;

    [SerializeField] private StirlingHelperFlags show = new StirlingHelperFlags();

    public StirlingHelperFlags Show => show;                                    // a reference: changes apply in the next frame


    void LateUpdate() {
        if (gas.enabled != show.gas) gas.enabled = show.gas;
        scope.ShowIdeal = show.ideal;
        SetActive(energy, show.energy);
        // the labels belong to the energy arrows: with the arrows off nothing places them, and drawn on top of
        // everything they showed through the base plate at the engine's origin (Carlo's screenshots, 2026-11-28)
        SetActive(labels, show.labels && show.energy);
        controller.Strobe = show.strobe;
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
