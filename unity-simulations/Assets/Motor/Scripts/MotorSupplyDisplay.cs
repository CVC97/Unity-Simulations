using TMPro;
using UnityEngine;


// The power supply's front: its set value (the voltage for the machine, the current for the swing, which the supply
// holds whatever the rod does) and a red lamp while its output is on.
public class MotorSupplyDisplay : MonoBehaviour {
    [SerializeField] private MotorController controller;
    [SerializeField] private TextMeshPro readout;
    [SerializeField] private Renderer indicator;
    [SerializeField] private Material indicatorOn, indicatorOff;

    private string shownText;

    void LateUpdate() {
        if (controller == null) return;
        bool used = controller.Circuit == MotorCircuit.Supply;
        bool on = used && controller.SwitchedOn;
        if (indicator != null) {
            Material m = on ? indicatorOn : indicatorOff;
            if (indicator.sharedMaterial != m) indicator.sharedMaterial = m;
        }
        string text = !used ? "– – –"
            : controller.IsSwing ? $"{controller.SupplyCurrent:0.0} A".Replace('.', ',')
            : $"{controller.SupplyVoltage:0.0} V".Replace('.', ',');
        if (readout != null && text != shownText) {
            shownText = text;
            readout.text = text;
        }
    }
}
