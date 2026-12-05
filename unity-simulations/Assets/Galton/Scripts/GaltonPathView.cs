using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;


// "Ein Weg" (galton_plan.md §4.4): the red ball's path. Its trace on the glass, the pins it touched lit as rings, and
// (Bernoulli) its decisions written beside the top of the pin field as it makes them, "R L R R …", then the bin it ends
// in: k = the number of R. With real collisions the trace and the touched pins only: there is no decision to write.
public class GaltonPathView : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private Transform textHolder;
    [SerializeField] private TextMeshPro text;
    [SerializeField] private float width = 0.0006f;
    [SerializeField] private float z = -0.0049f;

    public bool Show;

    private static readonly Color32 Red = new Color32(224, 25, 47, 255);
    private GaltonLines lines;
    private readonly List<Vector2> points = new List<Vector2>();
    private readonly StringBuilder builder = new StringBuilder();
    private string shown = "";

    public string PathText { get; private set; } = "";                         // for the page: "RLRR…", or "" without a red ball
    public int PathBin { get; private set; } = -1;                              // its bin once landed, else −1


    void Awake() {
        lines = new GaltonLines(GetComponent<MeshFilter>(), "Path", z);
    }

    void LateUpdate() {
        lines.Clear();
        GaltonMachine m = controller.Machine;
        GaltonBall ball = m?.RedBall;
        bool on = Show && ball != null && !controller.Flipping && ball.State != GaltonBall.Phase.Gone;
        PathText = "";
        PathBin = -1;
        if (on) {
            double t = m.Time;
            points.Clear();
            foreach ((double time, Vec2d p) in m.RedTrace) {
                if (time > t) break;
                points.Add(GaltonController.ToVector(p));
            }
            points.Add(GaltonController.ToVector(ball.PositionAt(t)));
            lines.Polyline(points, width, GaltonLines.Scale(Red, 0.75f));
            foreach ((int row, int j, double time) in m.RedPins) {
                if (time > t || row >= m.Board.Rows) continue;
                lines.Ring(GaltonController.ToVector(m.Board.Pin(row, j)), (float)GaltonGeometry.PinRadius + 0.0009f, 0.0006f, GaltonLines.Grey(0.95f));
            }

            bool landed = ball.State == GaltonBall.Phase.Landed;
            builder.Clear();
            if (m.Settings.Model == GaltonModelKind.Bernoulli) {
                // a decision shows once the ball leaves its pin (it is drawn before, but not seen)
                for (int r = 0; r < ball.Rows; r++) {
                    double leaves = r + 1 < ball.Rows ? ball.PinTimes[r + 1] : ball.MouthTime;
                    if (leaves > t + 0.02 && !landed) break;
                    if (builder.Length > 0 && ball.Rows <= 16) builder.Append(' ');
                    builder.Append((ball.Decisions >> r & 1) != 0 ? 'R' : 'L');
                }
                PathText = builder.ToString().Replace(" ", "");
            }
            if (landed) {
                PathBin = ball.Bin;
                builder.Append(m.Settings.Model == GaltonModelKind.Bernoulli ? $"  →  k = {ball.Bin}" : $"Fach k = {ball.Bin}");
            }
            Vec2d at = new Vec2d(0.03 + 0.1, m.Board.FirstRowY + 0.008);
            textHolder.localPosition = new Vector3((float)at.X, (float)at.Y, z);
        }
        string s = on ? builder.ToString() : "";
        if (s != shown) {
            shown = s;
            text.text = s;
        }
        if (text.gameObject.activeSelf != on) text.gameObject.SetActive(on);
        lines.Apply();
    }
}
