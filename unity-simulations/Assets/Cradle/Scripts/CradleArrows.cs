using UnityEngine;


// The Impuls and Kraft helpers (cradle_plan.md §4.5), drawn on top (Noir/Line):
//   Impuls  a white arrow (as ω on the Kreisel) at each ball, along the row, ∝ its momentum; a little above the centre,
//           so it doesn't cover the contacts' arrows. In the Zeitlupe they hand the momentum on from ball to ball.
//   Kraft   at each pressed contact a pair of red arrows (as D and F_C), the force on each ball, from the contact point
//           into the ball, ∝ the force (4 kN to 3 cm: at the plan's 6 cm the arrows of two contacts crossed inside the
//           ball between them); the one on the left ball a little below the line of centres, the other a little above,
//           so the two arrows into a middle ball don't cover each other. Only while a contact presses: in the Zeitlupe.
// An arrow shorter than its head reads as a dot (the Elektromotor's lesson): an arrow shows from `showLength` on and
// hides below `hideLength` (no flicker at the threshold), its label with it; small values are in the HUD as numbers.
public class CradleArrows : MonoBehaviour {
    [SerializeField] private CradleController controller;
    [SerializeField] private VectorArrow3D[] momentum;                          // 7
    [SerializeField] private VectorArrow3D[] forceLeft, forceRight;             // 6 each: on ball k, on ball k + 1
    [SerializeField] private float metresPerMomentum = 0.26f;                   // m per kg m/s: a steel ball at 1 m/s 6.8 cm
    [SerializeField] private float metresPerNewton = 7.5e-6f;                   // 4 kN → 3 cm
    [SerializeField] private float forceStagger = 0.003f;                       // m, below / above the line of centres
    [SerializeField] private float momentumLift = 0.6f;                         // of the radius, above the centre
    [SerializeField] private float showLength = 0.013f, hideLength = 0.009f;    // m; the momentum's head is 11 mm long
    [SerializeField] private float forceShowLength = 0.009f, forceHideLength = 0.006f;   // the forces' heads 7 mm

    public bool ShowMomentum { get; set; }
    public bool ShowForce { get; set; }

    private bool[] momentumLarge = new bool[7], leftLarge = new bool[6], rightLarge = new bool[6];

    void LateUpdate() {
        CradleModel m = controller.Model;
        if (m == null) return;
        Vector3 row = controller.RowDirection;
        for (int i = 0; i < momentum.Length; i++) {
            bool on = ShowMomentum && i < m.N;
            Show(momentum[i], on);
            if (!on) continue;
            Vector3 start = controller.BallCentre(i) + transform.up * (momentumLift * (float)m.Radius[i]);
            Vector3 v = row * (float)(m.Mass[i] * m.VelocityX(i)) * metresPerMomentum;
            Draw(momentum[i], ref momentumLarge[i], start, v, showLength, hideLength);
        }
        for (int k = 0; k < forceLeft.Length; k++) {
            bool on = ShowForce && k < m.Pairs;
            Show(forceLeft[k], on);
            Show(forceRight[k], on);
            if (!on) continue;
            Vector3 at = controller.ContactPoint(k);
            Vector3 n = (controller.BallCentre(k + 1) - controller.BallCentre(k)).normalized;
            float length = (float)m.Force[k] * metresPerNewton;
            Vector3 up = transform.up * forceStagger;
            Draw(forceLeft[k], ref leftLarge[k], at - up, -n * length, forceShowLength, forceHideLength);
            Draw(forceRight[k], ref rightLarge[k], at + up, n * length, forceShowLength, forceHideLength);
        }
    }

    // a zero vector hides the arrow and, through VectorArrow3D.Visible, its label
    private static void Draw(VectorArrow3D arrow, ref bool large, Vector3 start, Vector3 vector, float show, float hide) {
        float length = vector.magnitude;
        large = large ? length >= hide : length >= show;
        arrow.Draw(start, large ? vector : Vector3.zero);
    }

    private static void Show(VectorArrow3D arrow, bool on) {
        if (arrow != null && arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
    }
}
