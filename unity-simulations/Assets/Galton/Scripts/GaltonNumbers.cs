using TMPro;
using UnityEngine;


// Numbers on the glass (galton_plan.md §4.4): "Wege", Pascal's triangle, the number of paths C(r, j) to each pin, just
// above it, for the first rows (they get too long further down, so the last ones fade); "Zählung", the count above each
// pile. Pools of TextMeshPro objects under plain holders, placed for the current board.
public class GaltonNumbers : MonoBehaviour {
    [SerializeField] private GaltonController controller;
    [SerializeField] private Transform[] pascalHolders;                         // rows 0 … 12, row by row
    [SerializeField] private Transform[] countHolders;                          // one per bin (33)
    [SerializeField] private float z = -0.0047f;
    [SerializeField] private Color pascalColor = new Color(0.78f, 0.79f, 0.81f);
    [SerializeField] private Color countColor = new Color(0.82f, 0.83f, 0.85f);

    public bool ShowPascal, ShowCounts;

    private TextMeshPro[] pascal, counts;
    private int[] shownCounts;
    private GaltonBoard placedFor;


    void Awake() {
        pascal = new TextMeshPro[pascalHolders.Length];
        for (int i = 0; i < pascal.Length; i++) pascal[i] = pascalHolders[i].GetComponentInChildren<TextMeshPro>(true);
        counts = new TextMeshPro[countHolders.Length];
        for (int i = 0; i < counts.Length; i++) counts[i] = countHolders[i].GetComponentInChildren<TextMeshPro>(true);
        shownCounts = new int[countHolders.Length];
    }

    void LateUpdate() {
        GaltonMachine m = controller.Machine;
        bool visible = m != null && !controller.Flipping;
        GaltonBoard board = m?.Board;

        // Pascal's numbers: placed once per board; the text is C(r, j), the same on every board
        int i = 0;
        for (int row = 0; i < pascalHolders.Length; row++) {
            for (int j = 0; j <= row && i < pascalHolders.Length; j++, i++) {
                bool on = visible && ShowPascal && row < board.Rows;
                if (pascalHolders[i].gameObject.activeSelf != on) pascalHolders[i].gameObject.SetActive(on);
                if (!on || placedFor == board) continue;
                Vec2d p = board.Pin(row, j);
                pascalHolders[i].localPosition = new Vector3((float)p.X, (float)(p.Y + 0.0045), z);
                pascal[i].text = GaltonBoard.Binomial(row, j).ToString("0");
                Color c = pascalColor;
                c.a = row < 10 ? 1f : row == 10 ? 0.6f : row == 11 ? 0.38f : 0.2f;
                pascal[i].color = c;
            }
        }
        if (visible && ShowPascal) placedFor = board;

        // the counts above the piles
        for (int k = 0; k < countHolders.Length; k++) {
            bool on = visible && ShowCounts && k < board.Bins && m.Tally.Counts[k] > 0;
            if (countHolders[k].gameObject.activeSelf != on) countHolders[k].gameObject.SetActive(on);
            if (!on) continue;
            int c = m.Tally.Counts[k];
            float y = (float)GaltonGeometry.PileTop(c) + 0.0085f;                // clear of the top balls' glints
            countHolders[k].localPosition = new Vector3((float)board.BinCentre(k), y, z);
            if (shownCounts[k] != c) {
                shownCounts[k] = c;
                counts[k].text = c.ToString();
                counts[k].color = countColor;
            }
        }
    }
}
