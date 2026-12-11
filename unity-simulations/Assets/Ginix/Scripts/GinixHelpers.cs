using System;
using TMPro;
using UnityEngine;


// What may be shown (the page's chips; JSON keys = field names).
[Serializable]
public class GinixHelperFlags {
    public bool cone = false;                                                   // Strahlkegel: the cone from the focus to the window
    public bool carpetInBeam = false;                                           // Teppich im Strahl (the carpet tab, Objektebene wandert)
    public bool labels = false;                                                 // Beschriftung: the planes with their distances
}


// Switchboard for what helps reading the experiment but isn't part of it. All off = the bare endstation: the beam is
// invisible (X-rays don't scatter visibly in air, so no fog beam, plan §4.2); the monitors and the parameter screen are
// instruments and stay.
public class GinixHelpers : MonoBehaviour {
    [SerializeField] private GinixController controller;
    [SerializeField] private GameObject cone;
    [SerializeField] private GinixCarpetSheet sheet;
    [SerializeField] private GinixLabels labels;
    [SerializeField] private GameObject benchBeam;                              // the bench's parallel beam (the same chip)
    [SerializeField] private GinixHelperFlags show = new GinixHelperFlags();

    public GinixHelperFlags Show => show;

    void LateUpdate() {
        bool bench = controller.Tab == GinixTab.Fresnel;
        SetActive(cone, show.cone && !bench);
        SetActive(benchBeam, show.cone && bench);
        SetActive(sheet.gameObject, show.carpetInBeam && controller.Tab == GinixTab.Carpet && controller.Carpet.mode != "lattice");
        SetActive(labels.gameObject, show.labels && !bench);
    }

    private static void SetActive(GameObject go, bool on) {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
