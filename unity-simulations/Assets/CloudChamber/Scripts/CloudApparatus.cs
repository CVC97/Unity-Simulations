using UnityEngine;


// The parts that change with the experiment (cloud_chamber_plan.md §2): the source holder, a rod through the hood's
// right wall that slides in (the source in the middle of the layer) or out (Quelle einsetzen / entfernen), with the
// absorber sheet bent round its tip; the gas mantle in its dish; the magnet under the plate. The rod slides in real
// time (the pause holds it); the source counts for the physics once it is all the way in.
public class CloudApparatus : MonoBehaviour {
    [SerializeField] private Transform holder;                                  // slides along the chamber's x
    [SerializeField] private GameObject paper, aluminium;                       // the absorber sheets on the holder
    [SerializeField] private GameObject mantle;                                 // the dish with the gas mantle
    [SerializeField] private GameObject magnet;
    [SerializeField] private float outDistance = 0.2f;                          // m: the rod pulled out, the source outside the glass
    [SerializeField] private float speed = 0.2f;                                // m/s

    private float offset;                                                       // 0 = in
    private bool wantIn;
    private Vector3 holderHome;
    private bool homeKnown;

    // the source is where it acts: in, and not moving
    public bool SourceArrived => wantIn && offset <= 1e-4f && holder != null && holder.gameObject.activeSelf;
    public bool Sliding => holder != null && Mathf.Abs(offset - (wantIn ? 0f : outDistance)) > 1e-4f;

    void Awake() {
        if (holder != null && !homeKnown) {
            holderHome = holder.localPosition;
            homeKnown = true;
        }
    }

    // what the tab shows; `animate`: the rod slides, else it is there at once
    public void Show(string source, string absorber, float field, bool inserted, bool animate) {
        Awake();
        bool hasHolder = source == "am241" || source == "ra226" || source == "sr90";
        if (holder != null) holder.gameObject.SetActive(hasHolder);
        wantIn = inserted && hasHolder;
        if (!animate) offset = wantIn ? 0f : outDistance;
        if (paper != null) paper.SetActive(absorber == "paper");
        if (aluminium != null) aluminium.SetActive(absorber == "aluminium");
        if (mantle != null) mantle.SetActive(source == "thoron");
        if (magnet != null) magnet.SetActive(field != 0f);
        Place();
    }

    void Update() {
        float target = wantIn ? 0f : outDistance;
        if (Mathf.Abs(offset - target) > 1e-5f) {
            offset = Mathf.MoveTowards(offset, target, speed * Time.deltaTime);
            Place();
        }
    }

    private void Place() {
        if (holder != null) holder.localPosition = holderHome + new Vector3(offset, 0f, 0f);
    }
}
