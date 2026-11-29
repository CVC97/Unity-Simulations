using System;
using UnityEngine;


// What may be shown. A plain serializable class, so the page can send it as JSON (inside a preset, or alone for a
// partial change: JsonUtility.FromJsonOverwrite only touches the fields named in the JSON). The field names are the
// JSON keys.
[Serializable]
public class CombustionHelperFlags {
    public bool charge = true;                                                  // the charge made visible (motes)
    public bool ideal = false;                                                  // the air-standard cycle on the oscilloscope
    public bool energy = false;                                                 // fuel → work, wall, exhaust as arrows
    public bool strobe = false;                                                 // the stroboscope freezes the cycle
    public bool labels = true;                                                  // the energy arrows' symbols (only with them)
}


// Switchboard for everything that helps reading the engine but isn't part of the apparatus. In the editor the
// Inspector toggles work live, because the flags are applied every frame. All off = the bare experiment with its
// instruments: the oscilloscope, the thermometers, the flame (it is the experiment), like the Stirling-Motor's.
public class CombustionHelpers : MonoBehaviour {
    [SerializeField] private CombustionController controller;
    [SerializeField] private CombustionCharge charge;
    [SerializeField] private CombustionScope scope;
    [SerializeField] private GameObject energy;
    [SerializeField] private GameObject labels;

    [SerializeField] private CombustionHelperFlags show = new CombustionHelperFlags();

    public CombustionHelperFlags Show => show;                                  // a reference: changes apply in the next frame


    void LateUpdate() {
        if (charge.enabled != show.charge) charge.enabled = show.charge;
        scope.ShowIdeal = show.ideal;
        SetActive(energy, show.energy);
        // the labels belong to the arrows: drawn on top of everything, they'd show through the engine without them
        SetActive(labels, show.labels && show.energy);
        controller.Strobe = show.strobe;
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
