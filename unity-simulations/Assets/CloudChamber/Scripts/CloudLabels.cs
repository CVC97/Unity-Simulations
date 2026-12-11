using System.Collections.Generic;
using TMPro;
using UnityEngine;


// Teilchen (cloud_chamber_plan.md §4.5): a small grey label at each fresh track that is long enough to be seen (α,
// β⁻ from a source, e⁻ / e⁺ from the background, μ), beside where it starts in the layer, facing the camera and fading
// with the track. A pool of labels; the newest tracks first, none on top of another (the Motor's lesson: below a
// readable size or crowded, a label is noise).
public class CloudLabels : MonoBehaviour {
    [SerializeField] private CloudController controller;
    [SerializeField] private Camera cam;
    [SerializeField] private TextMeshPro[] pool;
    [SerializeField] private float lift = 0.008f;                               // m above the track's start
    [SerializeField] private float spacing = 0.02f;                             // m between labels at least
    [SerializeField] private Color color = new Color(0.62f, 0.63f, 0.65f, 1f);

    public bool Show { get; set; }
    private readonly List<Vector3> placed = new List<Vector3>();

    void LateUpdate() {
        placed.Clear();
        int used = 0;
        if (Show && controller.Model != null) {
            IReadOnlyList<CloudController.LiveTrack> live = controller.Live;
            for (int i = live.Count - 1; i >= 0 && used < pool.Length; i--) {
                CloudController.LiveTrack t = live[i];
                if (t.Visible < MinimumLength(t.Track)) continue;
                float bright = controller.Brightness(t.Track);
                if (bright < 0.05f) continue;
                Vector3 at = Start(t.Track);
                bool crowded = false;
                foreach (Vector3 p in placed) if ((p - at).sqrMagnitude < spacing * spacing) { crowded = true; break; }
                if (crowded) continue;
                placed.Add(at);
                TextMeshPro label = pool[used++];
                if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
                string text = Text(t.Track);
                if (label.text != text) label.text = text;
                label.transform.position = at + Vector3.up * lift;
                label.transform.rotation = cam.transform.rotation;
                Color c = color;
                c.a = 0.85f * bright;
                label.color = c;
            }
        }
        for (int i = used; i < pool.Length; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
    }

    private static float MinimumLength(CloudTrack t) {
        if (t.IsAlpha) return 0.006f;
        if (t.IsMuon) return 0.025f;
        return 0.015f;
    }

    // where the track first is in the layer (world)
    private Vector3 Start(CloudTrack t) {
        foreach (Vec3d p in t.Points) if (CloudGeometry.InLayer(p)) return controller.ToWorld(p);
        return controller.ToWorld(t.Points[0]);
    }

    public static string Text(CloudTrack t) {
        switch (t.Kind) {
            case ParticleKind.Alpha: return "α";
            case ParticleKind.Positron: return t.Origin == TrackOrigin.Source ? "β<sup>+</sup>" : "e<sup>+</sup>";
            case ParticleKind.Electron: return t.Origin == TrackOrigin.Source ? "β<sup>−</sup>" : "e<sup>−</sup>";
            default: return "μ";
        }
    }
}
