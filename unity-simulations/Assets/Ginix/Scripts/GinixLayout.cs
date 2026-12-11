using UnityEngine;


// Where things stand in the hutch (ginix_plan.md §2), shared by the scene setup and the scripts that move parts. World
// coordinates: y up, the beam along +x at BeamY, the focus (the source) at x = 0, so a part's x is its distance from
// the source; z towards the back. The camera looks from the front (−z) and a little upstream.
public static class GinixLayout {
    public const float BeamY = 1.4f;

    // the rails the two stages ride on, beside the beam: the lattice's behind it, the object's in front
    public const float RailTop = 1.30f;
    public const float LatticeRailZ = 0.17f, ObjectRailZ = -0.17f;
    public const float RailStart = -0.08f, RailEnd = 4.7f;

    // the chips: in the beam (z = 0) or driven out sideways
    public const float ChipOutDistance = 0.11f;

    // the flight tube (vacuum, Ø 20 cm) from just behind the farther stage to the detector
    public const float TubeRadius = 0.10f;
    public const float TubeGap = 0.06f;                                         // behind the farther stage
    public const float TubeMinStart = 0.32f;

    // the waveguide's slide above the focus: parked this far above the beam
    public const float WaveguideParked = 0.012f;

    // the detector's window: 2048 binned pixels of 30.08 µm
    public const float WindowHalf = 0.0308f;

    // the KB tank upstream of the focus
    public const float TankStart = -1.05f, TankEnd = -0.15f, TankRadius = 0.225f, SnoutEnd = -0.025f, SnoutRadius = 0.02f;

    public static Vector3 OnBeam(double distance) => new Vector3((float)distance, BeamY, 0f);
}
