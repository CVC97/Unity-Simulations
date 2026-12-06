using UnityEngine;


// Unity's own time: the pause (time scale 0) for every simulation, and the Kreisel's slow motion.
//
// The method names must not be the name of any bridge command (SetTimeScale, SetPaused, …): the page's
// unityInstance.SendMessage("WebBridge", cmd, value) calls cmd on *every* component of the WebBridge object, and most
// scenes keep this component there. As SetTimeScale / SetPaused (until 2026-12-06) every page's Tempo also set Unity's
// time scale, on top of the controller's own factor, so the Tempo came out squared (design_notes.md, section 10).
public class SimulationTime : MonoBehaviour {
    public bool Paused { get; private set; }
    public float TimeScale { get; private set; } = 1f;              // the slow-motion factor, also while paused


    public void SetUnityTimeScale(float s) {
        TimeScale = s;
        if (!Paused) {
           Apply(s);
        }
    }


    public void SetUnityPaused(bool paused) {
        Paused = paused;
        if (paused) {
            Time.timeScale = 0f;
        } else {
            Apply(TimeScale);
        }
    }


    public void TogglePause() {
        SetUnityPaused(!Paused);
    }


    private void Apply(float s) {
        Time.timeScale = s;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;
    }
}
