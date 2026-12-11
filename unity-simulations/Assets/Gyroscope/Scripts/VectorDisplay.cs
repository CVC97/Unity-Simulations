using UnityEngine;


// needs a controller on the same GameObject (GyroscopeController)
public class VectorDisplay : MonoBehaviour {
    [Header("Arrows")]
    [SerializeField] private ArrowBase arrowL;
    [SerializeField] private ArrowBase arrowOmega;
    [SerializeField] private ArrowBase arrowD;

    [Header("Visibility")]
    [SerializeField] private bool showL = true;
    [SerializeField] private bool showOmega = true;
    [SerializeField] private bool showD = true;
    public bool ShowL {get => showL; set => showL = value;}
    public bool ShowOmega {get => showOmega; set => showOmega = value;}
    public bool ShowD {get => showD; set => showD = value;}

    [Header("Scale (metres of arrow per physical unit)")]
    [SerializeField] private float scaleL = 11f;                            // m per kg·m²/s
    [SerializeField] private float scaleOmega = 4e-4f;                      // m per rad/s
    [SerializeField] private float scaleD = 2.5f;                           // m per N·m

    [Header("Lead")]
    // m added to the L⃗ and ω⃗ arrows along their own direction. All arrows start at the pivot (all three vectors are
    // taken about it, and ω⃗ is the instantaneous axis through it): only there does L⃗ stand on the axis of the force-free
    // top's cones and ω⃗ on the line where they touch. The lecture gyroscope's rod reaches 0.81 m to the spike, though,
    // and L⃗ is 0.36 m at 300 rpm; so the arrow runs through the rod (drawn dimmed where hidden) and only the part beyond
    // the spike is proportional to the vector. D⃗ stands at right angles to the rod and needs no lead. 0 = proportional.
    [SerializeField] private float lead = 0f;
    // m of the proportional length over which the lead fades in: a nearly zero L⃗ (the hanging top swinging without
    // spin) stays a short arrow instead of a rod-long one that flips round as L⃗ passes through zero
    [SerializeField] private float leadRamp = 0.05f;

    private IGyroscopeModelSource controller;


    // set from the apparatus (ApparatusRig) on every restart
    public void SetScales(float l, float omega, float d) {
        scaleL = l;
        scaleOmega = omega;
        scaleD = d;
    }


    // general function to show or hide vectors; a vector of (nearly) zero length stays hidden, lead or not
    private void DrawOrHide(ArrowBase arrow, bool show, Vector3 vector, Vector3 pivot, float lead = 0f) {
        float length = vector.magnitude;
        if (show && length > 1e-5f) {
            float l = length + lead * Mathf.Min(1f, length / leadRamp);
            arrow.Draw(pivot, vector * (l / length));
        } else {
            arrow.Draw(pivot, Vector3.zero);
        }
    }


    void Awake() {
        controller = GetComponent<IGyroscopeModelSource>();                 // GetComponent also finds components by interface
    }


    // LateUpdate: after the controller's Update has set this frame's pose. The arrows hang under the Gyroscope object,
    // which turns with the top; drawn before that, they were carried along by the frame's change of pose (up to ~2° at
    // tempo 1, swelling and fading with φ̇ during the nutation): L⃗ seemed to wobble although the model keeps it fixed.
    // The labels follow later still (VectorLabel, DefaultExecutionOrder 100).
    void LateUpdate() {
        GyroscopeModel model = controller.Model;
        // no model (controllers Start() has not run yet)
        if (model == null) {
            return;
        }
        Vector3 pivot = transform.position;                                 // Gyroscope sits exactly at the pivot point

        // draw the three arrows according to their respective boolean
        DrawOrHide(arrowL, showL, scaleL * PhysicsToUnity.Vector(model.AngularMomentum), pivot, lead);
        DrawOrHide(arrowOmega, showOmega, scaleOmega * PhysicsToUnity.Vector(model.AngularVelocity), pivot, lead);
        DrawOrHide(arrowD, showD, scaleD * PhysicsToUnity.Vector(model.Torque), pivot);
    }
}