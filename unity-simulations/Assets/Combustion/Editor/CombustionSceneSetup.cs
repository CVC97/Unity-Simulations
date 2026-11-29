using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// The Verbrennungsmotor (combustion_plan.md): a single-cylinder four-stroke research engine with a glass cylinder, noir.
// CombustionScene.unity started as a file copy of StirlingScene.unity (2026-11-29: camera with rim light, key light,
// volume, snow; plan §7); the steps below take out the Stirling-Motor and build this engine, its instruments and the
// dynamometer from primitives and generated meshes (NoirBuild). They stay rerunnable and overwrite manual changes to
// what they touch, so tune the values here:
//   Combustion → 1 Build engine       removes the Stirling's objects; floor, engine (frame, crank, flywheel, glass
//                                     cylinder with piston, head with valves, rockers, push rods, camshaft and timing
//                                     gears, spark plug and injector, intake with throttle, exhaust), dynamometer,
//                                     oscilloscope, twin thermometer, cables; flame; light, camera, snow.
//   Combustion → 2 Add helpers        charge motes, energy arrows with labels, switchboard
//   Combustion → 3 Use web bridge     CombustionBridge, SimulationTime, sound and views on the WebBridge object
//   Combustion → Set up everything    all three in order (also CombustionSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up, the crankshaft along z (the flywheel behind the engine at +z), the camera in front (−z), a little
// from the left, where the oscilloscope stands. The camshaft and push rods are on the left, intake and exhaust on the
// right. All heights of the mechanism come from CombustionGeometry (the physics), built for ε = 10; the controller
// raises or lowers the head with the glass for other compression ratios.
public static class CombustionSceneSetup {
    private const string Folder = "Assets/Combustion";
    private const string ScenePath = "Assets/Combustion/CombustionScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";
    private const float BuiltRatio = 10f;

    private const float CameraDistance = 1.3f;
    private const float FloorRadius = 1.8f;                                     // ≈ 1.4 camera distances (shared palette)
    private const float CameraYaw = 18f, CameraPitch = 12f;
    private static readonly Vector3 ViewTarget = new Vector3(-0.08f, 0.30f, 0.02f);

    // frame
    private const float BaseTop = 0.02f;
    private const float DeckTop = 0.30f, DeckThickness = 0.012f;
    // the glass cylinder and the head (m); bore and heights from CombustionGeometry
    private const float GlassWall = 0.004f;
    private const float HeadHeight = 0.055f, HeadHalf = 0.056f, FinHalf = 0.066f;
    private const float SpringLength = 0.024f, SpringRadius = 0.0075f;
    // valve train: camshaft on the left, push rods up beside the cylinder, rockers on the head
    private static readonly Vector2 CamAxis = new Vector2(-0.075f, 0.23f);     // the cam gear clears the deck
    private const float CamBase = 0.014f, TappetLength = 0.03f;
    private const float RockerPivotX = -0.040f;
    private const float GearZ = -0.075f, GearThickness = 0.010f;
    private const int CrankGearTeeth = 20;
    // crank and flywheel (z along the shaft)
    private const float WebZ = 0.016f, WebDiameter = 0.13f, WebThickness = 0.012f;
    private const float FrontBearingZ = -0.045f, RearBearingZ = 0.045f;
    private const float FlywheelZ = 0.115f, FlywheelRadius = 0.18f, FlywheelWidth = 0.04f;
    private const int Spokes = 6;
    private const float PulleyZ = 0.175f, PulleyRadius = 0.05f;
    private const float EncoderZ = -0.095f;
    // the dynamometer (Pendelmaschine) behind on the right, by a belt 1 : 1
    private static readonly Vector2 MachineAxis = new Vector2(0.36f, 0.13f);
    private const float MachineDiameter = 0.18f, MachineFrontZ = 0.195f, MachineBackZ = 0.42f;
    // instruments
    private static readonly Vector3 ScopePosition = new Vector3(-0.47f, 0f, 0.0f);
    private const float ScopeWidth = 0.24f, ScopeHeight = 0.16f, ScopeDepth = 0.20f, ScopeFeet = 0.012f;
    private const float ScreenWidth = 0.13f, ScreenHeight = 0.10f;
    private static readonly Vector3 ScreenCentre = new Vector3(-0.04f, ScopeFeet + 0.085f, -ScopeDepth / 2 - 0.0055f);
    private static readonly Vector3 ThermometerPosition = new Vector3(0.33f, 0f, -0.19f);
    private const float GaugeWidth = 0.15f, GaugeHeight = 0.085f, GaugeDepth = 0.06f, DialRadius = 0.026f;

    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32 LightGrey = new Color32(220, 223, 230, 255);
    private static readonly Color Heat = new Color(1f, 0.48f, 0.2f);           // the page's --heat


    [MenuItem("Combustion/1 Build engine")]
    private static void EngineMenu() => Run(BuildEngine);

    [MenuItem("Combustion/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Combustion/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Combustion/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod CombustionSceneSetup.SetUpFromCommandLine -logFile setup.log
    public static void SetUpFromCommandLine() {
        EditorApplication.Exit(SetUpEverything() ? 0 : 1);
    }

    private static bool SetUpEverything() {
        if (!EditorApplication.isPlaying && SceneManager.GetActiveScene().path != ScenePath) {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        return Run(BuildEngine) && Run(AddHelpers) && Run(UseWebBridge);
    }

    private static bool Run(System.Func<Scene, bool> step) {
        if (EditorApplication.isPlaying) {
            Fail("Leave Play mode first: in Play mode the scene can't be saved.");
            return false;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) {
            Fail($"Open {ScenePath} first.");
            return false;
        }
        if (!step(scene)) return false;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    private static void Fail(string message) {
        if (Application.isBatchMode) Debug.LogError("CombustionSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Combustion scene", message, "OK");
    }


    // ---- 1 ----

    private static bool BuildEngine(Scene scene) {
        foreach (string name in new[] { "Gyroscope", "LecturePedestal", "Helpers", "WebBridge", "Floor", "Engine", "Scope",
                                        "ViewTarget", "VectorLabels", "Cables", "Thermometers", "Dynamometer" }) {
            Transform old = NoirEditor.FindInScene(scene, name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        var b = new NoirBuild(Folder);
        var g = new CombustionGeometry { CompressionRatio = BuiltRatio };
        float bore = (float)g.Bore, rIn = bore / 2, rOut = rIn + GlassWall;
        float yc = (float)g.CrankAxisHeight, r = (float)g.CrankRadius;
        float face = (float)g.HeadFaceHeight, headTop = face + HeadHeight;
        float valveZ = (float)g.ValveOffset;

        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        Material steel = shared["LectureSteel"], chrome = shared["LectureChrome"], dark = shared["LectureDarkSteel"],
                 iron = shared["LectureCastIron"], black = shared["LectureBlack"];
        Material glass = b.Transparent("CombustionGlass", new Color(0.55f, 0.58f, 0.6f, 0.05f), 0.95f, true);

        Transform floor = b.CylinderY("Floor", null, 2 * FloorRadius, -0.001f, 0f, shared["LectureFloor"]);
        SceneManager.MoveGameObjectToScene(floor.gameObject, scene);

        Transform engine = NoirBuild.NewRoot(scene, "Engine").transform;

        // ---- frame: a black base plate, bearing pedestals for the crankshaft, four columns carrying the deck plate on
        // which the cylinder stands. Large surfaces in the spot black (shared palette), small ones cast iron.
        Transform frame = NoirBuild.Empty("Frame", engine, Vector3.zero);
        NoirBuild.Box("Base", frame, new Vector3(0.0f, BaseTop / 2, -0.04f), new Vector3(0.36f, BaseTop, 0.24f), black);
        foreach ((string name, float z) in new[] { ("BearingFront", FrontBearingZ), ("BearingRear", RearBearingZ) }) {
            NoirBuild.Box(name, frame, new Vector3(0f, BaseTop + (yc - BaseTop) / 2, z), new Vector3(0.05f, yc - BaseTop, 0.014f), iron);
            b.CylinderZ(name + "Boss", frame, 0.05f, z - 0.009f, z + 0.009f, new Vector2(0f, yc), dark);
        }
        float deckBottom = DeckTop - DeckThickness;
        foreach (float x in new[] { -0.105f, 0.105f }) foreach (float z in new[] { -0.115f, 0.06f }) {
            NoirBuild.Box("Column", frame, new Vector3(x, BaseTop + (deckBottom - BaseTop) / 2, z), new Vector3(0.018f, deckBottom - BaseTop, 0.018f), iron);
        }
        // the deck: a plate with an opening for the piston, four pieces round it, and the collar the glass sits in
        float hole = rOut + 0.002f, deckY = DeckTop - DeckThickness / 2;
        // black: in dark steel the plate read as a light grey table top in the spot (Carlo's screenshots, 2026-11-29)
        NoirBuild.Box("DeckFront", frame, new Vector3(0f, deckY, (-0.125f - hole) / 2), new Vector3(0.23f, DeckThickness, -hole + 0.125f), black);
        NoirBuild.Box("DeckBack", frame, new Vector3(0f, deckY, (0.07f + hole) / 2), new Vector3(0.23f, DeckThickness, 0.07f - hole), black);
        NoirBuild.Box("DeckLeft", frame, new Vector3((-0.115f - hole) / 2, deckY, 0f), new Vector3(0.115f - hole, DeckThickness, 2 * hole), black);
        NoirBuild.Box("DeckRight", frame, new Vector3((0.115f + hole) / 2, deckY, 0f), new Vector3(0.115f - hole, DeckThickness, 2 * hole), black);
        NoirBuild.AddMesh(NoirBuild.Empty("Collar", frame, Vector3.zero), b.StoreMesh(NoirBuild.Tube(rOut + 0.0005f, rOut + 0.009f, DeckTop, DeckTop + 0.024f, 96, true), "Collar"), dark);
        // four studs from the deck through the head: the head slides on them when the compression ratio is set
        foreach (float x in new[] { -0.048f, 0.048f }) foreach (float z in new[] { -0.048f, 0.048f }) {
            b.CylinderY("Stud", frame, 0.008f, DeckTop, headTop + 0.03f, new Vector2(x, z), dark);
        }

        // ---- the head assembly: glass, head, valves, rockers, plug, injector, intake and exhaust. Moves in y with ε.
        Transform head = NoirBuild.Empty("Head", engine, Vector3.zero);
        float glassBottom = DeckTop - 0.003f;
        NoirBuild.AddMesh(NoirBuild.Empty("Glass", head, Vector3.zero), b.StoreMesh(NoirBuild.Tube(rIn, rOut, glassBottom, face + 0.003f, 128, true), "GlassTube"), glass);
        Transform block = NoirBuild.Empty("Block", head, Vector3.zero);
        NoirBuild.Box("Body", block, new Vector3(0f, face + HeadHeight / 2 + 0.0015f, 0f), new Vector3(2 * HeadHalf, HeadHeight - 0.003f, 2 * HeadHalf), dark);
        NoirBuild.AddMesh(NoirBuild.Empty("Flange", block, Vector3.zero), b.StoreMesh(NoirBuild.Tube(rIn, HeadHalf, face, face + 0.006f, 96, true), "HeadFlange"), dark);
        for (int i = 0; i < 6; i++) {                                           // cooling fins
            float y = face + 0.011f + i * 0.0075f;
            NoirBuild.Box($"Fin{i}", block, new Vector3(0f, y, 0f), new Vector3(2 * FinHalf, 0.0022f, 2 * FinHalf), dark);
        }
        // the head's face over the bore (seen from below through the glass): dark, with the valve seats
        b.CylinderY("Face", block, bore - 0.001f, face, face + 0.0015f, black);

        // valves: intake at the back (+z), exhaust in front (−z); origin at the closed position (head face)
        float stemTop = headTop + 0.03f, pivotY = stemTop + 0.004f;
        Transform Valve(string name, float z, float diameter) {
            Transform v = NoirBuild.Empty(name, head, new Vector3(0f, face, z));
            b.CylinderY("Disc", v, diameter, -0.0002f, 0.0026f, steel);
            b.CylinderY("Stem", v, 0.007f, 0.0026f, stemTop - face, steel);
            b.CylinderY("Retainer", v, 0.017f, SpringLength + headTop - face, SpringLength + headTop - face + 0.002f, dark);
            return v;
        }
        Transform intakeValve = Valve("IntakeValve", valveZ, (float)g.IntakeDiameter);
        Transform exhaustValve = Valve("ExhaustValve", -valveZ, (float)g.ExhaustDiameter);
        var springPath = NoirBuild.Helix(SpringRadius, 5.5f, 32);
        for (int i = 0; i < springPath.Count; i++) springPath[i] = new Vector3(springPath[i].x, springPath[i].y * SpringLength, springPath[i].z);
        Mesh springMesh = b.StoreMesh(NoirBuild.TubeAlong(springPath, 0.0011f, 6), "ValveSpring");
        Transform intakeSpring = NoirBuild.AddMesh(NoirBuild.Empty("IntakeSpring", head, new Vector3(0f, headTop, valveZ)), springMesh, steel);
        Transform exhaustSpring = NoirBuild.AddMesh(NoirBuild.Empty("ExhaustSpring", head, new Vector3(0f, headTop, -valveZ)), springMesh, steel);

        // rockers on a shaft at x = −0.04, rocking in the x-y plane: push rod at x = cam axis, valve stem at x = 0
        float pushX = CamAxis.x, armPush = RockerPivotX - pushX, armValve = -RockerPivotX;
        b.CylinderZ("RockerShaft", head, 0.009f, -0.036f, 0.036f, new Vector2(RockerPivotX, pivotY), dark);
        foreach (float z in new[] { -0.032f, 0.032f }) {
            NoirBuild.Box("RockerPost", head, new Vector3(RockerPivotX, (headTop + pivotY) / 2, z), new Vector3(0.012f, pivotY - headTop, 0.006f), iron);
        }
        (Transform rocker, Transform end) Rocker(string name, float z) {
            Transform t = NoirBuild.Empty(name, head, new Vector3(RockerPivotX, pivotY, z));
            float x0 = -armPush - 0.004f, x1 = armValve + 0.004f;
            NoirBuild.Box("Arm", t, new Vector3((x0 + x1) / 2, 0f, 0f), new Vector3(x1 - x0, 0.008f, 0.009f), iron);
            b.CylinderZ("Boss", t, 0.016f, -0.006f, 0.006f, Vector2.zero, iron);
            b.CylinderY("Cup", t, 0.008f, -0.009f, -0.004f, new Vector2(-armPush, 0f), dark);
            Transform e = NoirBuild.Empty("PushRodEnd", t, new Vector3(-armPush, -0.008f, 0f));
            return (t, e);
        }
        (Transform intakeRocker, Transform intakeEnd) = Rocker("IntakeRocker", valveZ);
        (Transform exhaustRocker, Transform exhaustEnd) = Rocker("ExhaustRocker", -valveZ);

        // spark plug (left, between the rockers) and injector (middle); their tips just below the face
        Transform plug = NoirBuild.Empty("SparkPlug", head, new Vector3((float)g.SparkPlugX, 0f, 0f));
        b.CylinderY("Hex", plug, 0.016f, headTop, headTop + 0.008f, dark);
        b.CylinderY("Insulator", plug, 0.010f, headTop + 0.008f, headTop + 0.034f, steel);
        b.CylinderY("Terminal", plug, 0.005f, headTop + 0.034f, headTop + 0.041f, dark);
        b.CylinderY("Electrode", plug, 0.0025f, face - 0.0015f, face, dark);
        Transform injector = NoirBuild.Empty("Injector", head, new Vector3((float)g.InjectorX, 0f, 0f));
        b.CylinderY("Body", injector, 0.012f, headTop, pivotY + 0.006f, dark);
        b.CylinderY("Top", injector, 0.018f, pivotY + 0.006f, pivotY + 0.024f, dark);
        b.CylinderY("Nozzle", injector, 0.004f, face - 0.001f, face, dark);
        // the fuel line and the plug's lead run along the apparatus (Carlo's screenshots, 2026-11-29: as arcs through
        // the air they crossed the whole picture): down the head's side, over the deck, down a column, along the floor
        float deckOn = DeckTop + 0.004f, baseOn = BaseTop + 0.003f;
        NoirBuild.AddMesh(NoirBuild.Empty("FuelLine", head, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(NoirBuild.Join(
            NoirBuild.Bezier(new Vector3(0.009f, pivotY + 0.018f, 0f), new Vector3(0.035f, pivotY + 0.018f, 0f), new Vector3(0.07f, headTop + 0.02f, 0.045f), new Vector3(0.071f, headTop - 0.004f, 0.045f), 16),
            NoirBuild.Bezier(new Vector3(0.071f, headTop - 0.004f, 0.045f), new Vector3(0.071f, 0.4f, 0.045f), new Vector3(0.071f, deckOn + 0.03f, 0.045f), new Vector3(0.08f, deckOn, 0.03f), 16),
            NoirBuild.Bezier(new Vector3(0.08f, deckOn, 0.03f), new Vector3(0.1f, deckOn, -0.03f), new Vector3(0.11f, deckOn, -0.1f), new Vector3(0.12f, deckOn - 0.008f, -0.126f), 16),
            NoirBuild.Bezier(new Vector3(0.12f, deckOn - 0.008f, -0.126f), new Vector3(0.12f, 0.2f, -0.126f), new Vector3(0.12f, 0.1f, -0.126f), new Vector3(0.12f, baseOn, -0.13f), 12),
            NoirBuild.Bezier(new Vector3(0.12f, baseOn, -0.13f), new Vector3(0.17f, baseOn, -0.13f), new Vector3(0.19f, 0.003f, -0.12f), new Vector3(0.22f, 0.003f, -0.08f), 12),
            NoirBuild.Bezier(new Vector3(0.22f, 0.003f, -0.08f), new Vector3(0.24f, 0.003f, 0.05f), new Vector3(0.24f, 0.003f, 0.3f), new Vector3(0.24f, 0.003f, 0.55f), 12)),
            0.0016f, 6), "FuelLine"), dark);
        NoirBuild.AddMesh(NoirBuild.Empty("IgnitionLead", head, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(NoirBuild.Join(
            NoirBuild.Bezier(new Vector3((float)g.SparkPlugX, headTop + 0.04f, 0f), new Vector3((float)g.SparkPlugX, headTop + 0.052f, 0.03f), new Vector3(-0.03f, headTop + 0.01f, 0.074f), new Vector3(-0.03f, headTop - 0.006f, 0.074f), 16),
            NoirBuild.Bezier(new Vector3(-0.03f, headTop - 0.006f, 0.074f), new Vector3(-0.03f, 0.4f, 0.074f), new Vector3(-0.03f, deckOn + 0.03f, 0.074f), new Vector3(-0.05f, deckOn + 0.001f, 0.075f), 16),
            NoirBuild.Bezier(new Vector3(-0.05f, deckOn + 0.001f, 0.075f), new Vector3(-0.08f, deckOn, 0.075f), new Vector3(-0.1f, deckOn, 0.075f), new Vector3(-0.106f, deckOn - 0.01f, 0.074f), 12),
            NoirBuild.Bezier(new Vector3(-0.106f, deckOn - 0.01f, 0.074f), new Vector3(-0.106f, 0.2f, 0.074f), new Vector3(-0.106f, 0.1f, 0.074f), new Vector3(-0.11f, baseOn, 0.075f), 12),
            NoirBuild.Bezier(new Vector3(-0.11f, baseOn, 0.075f), new Vector3(-0.13f, baseOn, 0.078f), new Vector3(-0.14f, 0.003f, 0.09f), new Vector3(-0.15f, 0.003f, 0.12f), 10),
            NoirBuild.Bezier(new Vector3(-0.15f, 0.003f, 0.12f), new Vector3(-0.17f, 0.003f, 0.25f), new Vector3(-0.19f, 0.003f, 0.4f), new Vector3(-0.2f, 0.003f, 0.55f), 10)),
            0.0028f, 8), "IgnitionLead"), black);

        // the intake to the right from the back valve: pipe, throttle body with its flap and a lever, an air horn
        float portY = face + 0.022f;
        Transform intake = NoirBuild.Empty("Intake", head, Vector3.zero);
        // the pipes cast iron (rougher): in dark steel their bends caught the spot and bloomed
        b.CylinderX("Pipe", intake, 0.03f, HeadHalf - 0.004f, 0.125f, new Vector2(portY, valveZ), iron);
        Transform throttleBody = NoirBuild.AddMesh(NoirBuild.Empty("ThrottleBody", intake, new Vector3(0.143f, portY, valveZ)),
            b.StoreMesh(NoirBuild.Tube(0.0165f, 0.021f, -0.018f, 0.018f, 64, true), "ThrottleBody"), iron);
        throttleBody.localRotation = Quaternion.Euler(0f, 0f, 90f);             // the tube's y along x
        Transform throttleAxis = NoirBuild.Empty("ThrottleAxis", intake, new Vector3(0.143f, portY, valveZ));
        Transform flap = NoirBuild.Empty("Flap", throttleAxis, Vector3.zero);
        b.CylinderX("Disc", flap, 0.032f, -0.0008f, 0.0008f, Vector2.zero, steel);
        b.CylinderZ("Spindle", throttleAxis, 0.004f, -0.026f, 0.026f, Vector2.zero, dark);
        Transform lever = NoirBuild.Empty("Lever", throttleAxis, new Vector3(0f, 0f, -0.027f));
        NoirBuild.Box("Arm", lever, new Vector3(0f, 0.014f, 0f), new Vector3(0.004f, 0.028f, 0.003f), steel);
        // a quadrant in front of the lever: 0° (shut, the lever up) to 90° (open, towards the engine), ticks every 15°
        Transform quadrant = NoirBuild.Empty("Quadrant", intake, new Vector3(0.143f, portY, valveZ - 0.0295f));
        for (int i = 0; i <= 6; i++) {
            Transform tick = NoirBuild.Box($"Tick{i}", quadrant, Vector3.zero, new Vector3(0.0008f, i % 3 == 0 ? 0.006f : 0.004f, 0.0006f), steel);
            tick.localRotation = Quaternion.AngleAxis(15f * i, Vector3.forward);
            tick.localPosition = tick.localRotation * new Vector3(0f, 0.032f, 0f);
        }
        NoirBuild.AddMesh(NoirBuild.Empty("Horn", intake, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(new List<Vector3> {
            new Vector3(0.16f, portY, valveZ), new Vector3(0.19f, portY, valveZ) }, 0.019f, 32), "AirHornCore"), iron);
        NoirBuild.AddMesh(NoirBuild.Empty("HornLip", intake, new Vector3(0.19f, portY, valveZ)), b.StoreMesh(NoirBuild.Tube(0.019f, 0.026f, -0.003f, 0.003f, 64, true), "AirHornLip"), iron)
            .localRotation = Quaternion.Euler(0f, 0f, 90f);

        // the exhaust from the front valve: right, then down to the floor and away to the back
        Vector3 exhaustStart = new Vector3(HeadHalf - 0.004f, portY, -valveZ);
        // (it bends down outside the deck's edge, x > 0.13, and runs along the floor at x = 0.17)
        var exhaustPath = NoirBuild.Join(
            NoirBuild.Bezier(exhaustStart, exhaustStart + new Vector3(0.04f, 0f, 0f), new Vector3(0.14f, portY, -valveZ), new Vector3(0.145f, portY - 0.04f, -valveZ - 0.004f), 16),
            NoirBuild.Bezier(new Vector3(0.145f, portY - 0.04f, -valveZ - 0.004f), new Vector3(0.15f, 0.25f, -0.026f), new Vector3(0.15f, 0.05f, -0.026f), new Vector3(0.165f, 0.016f, 0.04f), 24),
            NoirBuild.Bezier(new Vector3(0.165f, 0.016f, 0.04f), new Vector3(0.17f, 0.016f, 0.15f), new Vector3(0.17f, 0.016f, 0.3f), new Vector3(0.17f, 0.016f, 0.6f), 16));
        NoirBuild.AddMesh(NoirBuild.Empty("Exhaust", head, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(exhaustPath, 0.0145f, 16), "ExhaustPipe"), iron);
        // the pressure transducer in the head's front, the thermocouples on the exhaust and on a fin
        Vector3 transducer = new Vector3(-0.03f, face + 0.012f, -HeadHalf);
        b.CylinderZ("PressureTransducer", head, 0.01f, -HeadHalf - 0.014f, -HeadHalf, new Vector2(transducer.x, transducer.y), dark);
        Vector3 exhaustProbe = new Vector3(0.085f, portY + 0.016f, -valveZ);
        b.CylinderY("ExhaustThermocouple", head, 0.005f, portY + 0.012f, portY + 0.026f, new Vector2(exhaustProbe.x, exhaustProbe.z), dark);
        Vector3 headProbe = new Vector3(0.03f, face + 0.026f, FinHalf + 0.004f);   // on a fin's back edge
        NoirBuild.Box("HeadThermocouple", head, headProbe, new Vector3(0.008f, 0.006f, 0.008f), dark);

        // ---- the piston (origin at its top face) and the conrod
        Transform piston = NoirBuild.Empty("Piston", engine, new Vector3(0f, (float)g.PistonTopHeight(0), 0f));
        b.CylinderY("Body", piston, bore - 0.0005f, -(float)g.PistonLength, 0f, steel);
        b.CylinderY("Ring1", piston, bore - 0.0002f, -0.008f, -0.0065f, dark);
        b.CylinderY("Ring2", piston, bore - 0.0002f, -0.0125f, -0.011f, dark);
        b.CylinderY("Crown", piston, bore - 0.006f, -0.0005f, 0.0003f, iron);
        Transform conrod = b.CylinderY("Conrod", engine, 0.016f, 0f, 0.1f, steel);

        // ---- the rotating shaft: crankshaft, webs with counterweights, crank pin, crank gear, encoder, flywheel,
        // pulley; turns about z through the crank axis (origin there). θ = 0: the pin at the top.
        Transform shaft = NoirBuild.Empty("Shaft", engine, new Vector3(0f, yc, 0f));
        b.CylinderZ("Crankshaft", shaft, 0.03f, EncoderZ, PulleyZ + 0.014f, Vector2.zero, steel);
        foreach (float z in new[] { -WebZ, WebZ }) {
            float z0 = z - WebThickness / 2, z1 = z + WebThickness / 2;
            NoirBuild.AddMesh(NoirBuild.Empty("Web", shaft, Vector3.zero),
                b.StoreMesh(NoirBuild.Prism(WebOutline(r, WebDiameter / 2), z0, z1), "CrankWeb" + (z < 0 ? "Front" : "Back")), iron);
        }
        b.CylinderZ("CrankPin", shaft, 0.024f, -WebZ, WebZ, new Vector2(0f, r), chrome);
        float camGearRadius = 2 * Vector2.Distance(CamAxis, new Vector2(0f, yc)) / 3, crankGearRadius = camGearRadius / 2;
        Vector2 toCam = (CamAxis - new Vector2(0f, yc)).normalized;
        float towardsCam = Mathf.Atan2(toCam.y, toCam.x) * Mathf.Rad2Deg;
        float crankPitch = 360f / CrankGearTeeth, camPitch = 360f / (2 * CrankGearTeeth);
        NoirBuild.AddMesh(NoirBuild.Empty("CrankGear", shaft, Vector3.zero), b.StoreMesh(NoirBuild.Prism(
            NoirBuild.GearOutline(CrankGearTeeth, crankGearRadius, towardsCam - 0.45f * crankPitch), GearZ - GearThickness / 2, GearZ + GearThickness / 2), "CrankGear"), steel);
        b.CylinderZ("Encoder", shaft, 0.045f, EncoderZ - 0.004f, EncoderZ + 0.004f, Vector2.zero, dark);
        NoirBuild.Box("EncoderMark", shaft, new Vector3(0f, 0.014f, EncoderZ - 0.0045f), new Vector3(0.003f, 0.014f, 0.001f), steel);
        // flywheel: cast-iron hub, spokes and rim, a bright face on the rim; the blurred disc for high speeds
        Transform flywheel = NoirBuild.Empty("Flywheel", shaft, Vector3.zero);
        b.CylinderZ("Hub", flywheel, 0.06f, FlywheelZ - 0.022f, FlywheelZ + 0.022f, Vector2.zero, iron);
        float rimInner = FlywheelRadius - 0.032f;
        var spokeRenderers = new List<Renderer>();
        for (int i = 0; i < Spokes; i++) {
            float angle = 360f / Spokes * i;
            Transform spoke = NoirBuild.Box($"Spoke{i}", flywheel, Vector3.zero, new Vector3(0.016f, rimInner - 0.024f, 0.012f), iron);
            spoke.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
            spoke.localPosition = spoke.localRotation * new Vector3(0f, 0.024f + (rimInner - 0.024f) / 2, 0f) + new Vector3(0f, 0f, FlywheelZ);
            spokeRenderers.Add(spoke.GetComponent<Renderer>());
        }
        Transform rim = NoirBuild.Empty("Rim", flywheel, new Vector3(0f, 0f, FlywheelZ));
        rim.localRotation = Quaternion.Euler(90f, 0f, 0f);
        NoirBuild.AddMesh(rim, b.StoreMesh(NoirBuild.Tube(rimInner, FlywheelRadius - 0.002f, -FlywheelWidth / 2, FlywheelWidth / 2, 192, true), "FlywheelRim"), iron);
        Transform rimFace = NoirBuild.Empty("RimFace", flywheel, new Vector3(0f, 0f, FlywheelZ));
        rimFace.localRotation = Quaternion.Euler(90f, 0f, 0f);
        NoirBuild.AddMesh(rimFace, b.StoreMesh(NoirBuild.Tube(FlywheelRadius - 0.0025f, FlywheelRadius, -FlywheelWidth / 2 + 0.003f, FlywheelWidth / 2 - 0.003f, 192, true), "FlywheelRimFace"), iron);   // steel: a blooming hot spot
        // the TDC mark on the rim (a white line, as on test-bench flywheels)
        NoirBuild.Box("TdcMark", flywheel, new Vector3(0f, FlywheelRadius + 0.0003f, FlywheelZ), new Vector3(0.003f, 0.001f, FlywheelWidth - 0.008f), chrome);
        Transform blur = NoirBuild.Empty("Blur", flywheel, new Vector3(0f, 0f, FlywheelZ));
        NoirBuild.AddMesh(blur, b.StoreMesh(NoirBuild.Annulus(0.03f, rimInner, 0.008f, 192), "FlywheelBlur"),
            b.BlurMaterial("CombustionFlywheelBlur", b.SpokeCoverTexture("FlywheelBlur", Spokes, 0.016f, 0.03f, rimInner)));
        blur.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var flywheelBlur = flywheel.gameObject.AddComponent<CombustionFlywheelBlur>();
        b.CylinderZ("Pulley", shaft, 2 * PulleyRadius, PulleyZ - 0.008f, PulleyZ + 0.008f, Vector2.zero, steel);
        b.CylinderZ("PulleyRim", shaft, 2 * PulleyRadius + 0.004f, PulleyZ - 0.009f, PulleyZ - 0.007f, Vector2.zero, steel);

        // ---- the camshaft (half speed, the other way) with the cam gear and two cams; tappets; push rods
        Transform camshaft = NoirBuild.Empty("Camshaft", engine, new Vector3(CamAxis.x, CamAxis.y, 0f));
        b.CylinderZ("Shaft", camshaft, 0.016f, GearZ - 0.008f, valveZ + 0.016f, Vector2.zero, steel);
        // a cam gear's gap faces the crank gear's tooth at θ = 0
        NoirBuild.AddMesh(NoirBuild.Empty("CamGear", camshaft, Vector3.zero), b.StoreMesh(NoirBuild.Prism(
            NoirBuild.GearOutline(2 * CrankGearTeeth, camGearRadius, towardsCam + 180f + 0.5f * camPitch - 0.45f * camPitch),
            GearZ - GearThickness / 2, GearZ + GearThickness / 2), "CamGear"), steel);
        b.CylinderZ("CamGearHub", camshaft, 0.03f, GearZ - 0.009f, GearZ + 0.009f, Vector2.zero, iron);
        NoirBuild.Box("CamGearMark", camshaft, new Vector3(0f, camGearRadius * 0.6f, GearZ - GearThickness / 2 - 0.0005f), new Vector3(0.003f, camGearRadius * 0.5f, 0.001f), chrome);
        foreach ((string name, float z, bool intakeCam) in new[] { ("IntakeCam", valveZ, true), ("ExhaustCam", -valveZ, false) }) {
            NoirBuild.AddMesh(NoirBuild.Empty(name, camshaft, Vector3.zero), b.StoreMesh(NoirBuild.Prism(CamOutline(g, intakeCam), z - 0.006f, z + 0.006f), name), steel);
        }
        foreach (float z in new[] { -0.052f, 0.045f }) {                        // the camshaft's bearing posts
            NoirBuild.Box("CamBearing", frame, new Vector3(CamAxis.x, BaseTop + (CamAxis.y - BaseTop) / 2, z), new Vector3(0.026f, CamAxis.y - BaseTop, 0.01f), iron);
            b.CylinderZ("CamBearingBoss", frame, 0.026f, z - 0.007f, z + 0.007f, CamAxis, dark);
        }
        Transform Tappet(string name, float z) {
            Transform t = NoirBuild.Empty(name, engine, new Vector3(CamAxis.x, CamAxis.y + CamBase, z));
            b.CylinderY("Body", t, 0.014f, 0f, TappetLength, steel);
            return t;
        }
        Transform intakeTappet = Tappet("IntakeTappet", valveZ), exhaustTappet = Tappet("ExhaustTappet", -valveZ);
        // the tappet guide: a block the tappets slide in, above the cams' noses
        float guideBottom = CamAxis.y + CamBase + 0.0105f;
        NoirBuild.Box("TappetGuide", frame, new Vector3(CamAxis.x, guideBottom + 0.01f, 0f), new Vector3(0.024f, 0.02f, 2 * valveZ + 0.024f), iron);
        Transform intakePushRod = b.CylinderY("IntakePushRod", engine, 0.006f, 0f, 0.1f, steel);
        Transform exhaustPushRod = b.CylinderY("ExhaustPushRod", engine, 0.006f, 0f, 0.1f, steel);

        // ---- the dynamometer, behind on the right, by a flat belt; a torque arm on its swinging frame
        Transform machine = NoirBuild.NewRoot(scene, "Dynamometer").transform;
        b.CylinderZ("Body", machine, MachineDiameter, MachineFrontZ, MachineBackZ, MachineAxis, dark);
        b.CylinderZ("FrontBell", machine, MachineDiameter * 0.85f, MachineFrontZ - 0.012f, MachineFrontZ, MachineAxis, iron);
        b.CylinderZ("BackBell", machine, MachineDiameter * 0.85f, MachineBackZ, MachineBackZ + 0.012f, MachineAxis, iron);
        foreach (float z in new[] { MachineFrontZ + 0.02f, MachineBackZ - 0.02f }) {
            NoirBuild.Box("Cradle", machine, new Vector3(MachineAxis.x, MachineAxis.y / 2, z), new Vector3(0.12f, MachineAxis.y, 0.02f), iron);
        }
        NoirBuild.Box("TorqueArm", machine, new Vector3(MachineAxis.x + 0.13f, MachineAxis.y, (MachineFrontZ + MachineBackZ) / 2), new Vector3(0.18f, 0.012f, 0.012f), iron);
        NoirBuild.Box("LoadCell", machine, new Vector3(MachineAxis.x + 0.21f, MachineAxis.y / 2, (MachineFrontZ + MachineBackZ) / 2), new Vector3(0.02f, MachineAxis.y - 0.006f, 0.02f), black);   // dark steel: a white bar
        Transform rotor = NoirBuild.Empty("Rotor", machine, new Vector3(MachineAxis.x, MachineAxis.y, 0f));
        b.CylinderZ("Pulley", rotor, 2 * PulleyRadius, PulleyZ - 0.008f, PulleyZ + 0.008f, Vector2.zero, steel);
        b.CylinderZ("Shaft", rotor, 0.03f, PulleyZ, MachineFrontZ - 0.01f, Vector2.zero, steel);
        NoirBuild.Box("Mark", rotor, new Vector3(0f, PulleyRadius * 0.55f, PulleyZ - 0.0085f), new Vector3(0.004f, PulleyRadius * 0.6f, 0.001f), chrome);
        NoirBuild.AddMesh(NoirBuild.Empty("Belt", machine, Vector3.zero), b.StoreMesh(NoirBuild.Belt(new Vector2(0f, yc), PulleyRadius + 0.0015f,
            MachineAxis, PulleyRadius + 0.0015f, PulleyZ, 0.012f, 0.002f), "Belt"), black);
        // the machine's rotor is driven in the engine's frame of reference (the controller turns it with the shaft)
        rotor.SetParent(engine, true);

        // ---- the combustion: flame particles and their light inside the glass
        Transform flameObject = NoirBuild.Empty("Flame", engine, Vector3.zero);
        DrawOnlyParticles(flameObject.gameObject, 6000);
        // HDR × 3: the particles' colours stop at 1 (Color32), the material makes the spark and the soot bloom
        flameObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = b.VertexAdditive("CombustionFlame", new Color(3f, 3f, 3f), b.DotTexture("FlameDot"));
        Transform flameLightObject = NoirBuild.Empty("FlameLight", flameObject, new Vector3(0f, face - 0.01f, 0f));
        Light flameLight = flameLightObject.gameObject.AddComponent<Light>();
        flameLight.type = LightType.Point;
        flameLight.range = 0.2f;                                                // the chamber, the piston's top, the glass
        flameLight.intensity = 0f;
        flameLight.shadows = LightShadows.None;
        flameLight.enabled = false;
        var flame = flameObject.gameObject.AddComponent<CombustionFlame>();

        // ---- the controller on the engine
        var controller = engine.gameObject.AddComponent<CombustionController>();
        NoirBuild.Set(controller, ("shaft", shaft), ("piston", piston), ("conrod", conrod), ("head", head), ("camshaft", camshaft),
            ("intakeTappet", intakeTappet), ("exhaustTappet", exhaustTappet), ("intakePushRod", intakePushRod), ("exhaustPushRod", exhaustPushRod),
            ("intakeRocker", intakeRocker), ("exhaustRocker", exhaustRocker), ("intakeRockerEnd", intakeEnd), ("exhaustRockerEnd", exhaustEnd),
            ("intakeValve", intakeValve), ("exhaustValve", exhaustValve), ("intakeSpring", intakeSpring), ("exhaustSpring", exhaustSpring),
            ("throttleFlap", flap), ("throttleLever", lever), ("machineRotor", rotor));
        NoirBuild.SetFloats(controller, ("headBuiltForRatio", BuiltRatio), ("tappetLength", TappetLength), ("rockerValveArm", armValve),
            ("springLength", SpringLength), ("conrodDiameter", 0.016f), ("pushRodDiameter", 0.006f), ("maxDegreesPerFrame", 36f));
        NoirBuild.Set(flame, ("controller", controller), ("flameLight", flameLight));
        NoirBuild.Set(flywheelBlur, ("controller", controller), ("disc", blur.GetComponent<Renderer>()));
        NoirBuild.SetArray(flywheelBlur, "spokes", spokeRenderers.ToArray());

        // ---- instruments and their cables
        Transform scope = BuildScope(scene, b, controller, shared);
        Transform cables = NoirBuild.NewRoot(scene, "Cables").transform;
        Vector3 input1 = scope.TransformPoint(new Vector3(0.07f, ScopeFeet + 0.028f, -ScopeDepth / 2 - 0.012f));
        Vector3 input2 = scope.TransformPoint(new Vector3(0.095f, ScopeFeet + 0.028f, -ScopeDepth / 2 - 0.012f));
        Vector3 outward = scope.TransformDirection(Vector3.back);
        // pressure: from the transducer down the front of the cylinder, over the deck and the base to the scope
        Vector3 tEnd = new Vector3(transducer.x, transducer.y, -HeadHalf - 0.014f);
        NoirBuild.AddMesh(NoirBuild.Empty("CablePressure", cables, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(NoirBuild.Join(
            NoirBuild.Bezier(tEnd, tEnd + new Vector3(0f, 0f, -0.02f), new Vector3(-0.07f, DeckTop + 0.04f, -0.09f), new Vector3(-0.09f, DeckTop + 0.004f, -0.1f), 20),
            NoirBuild.Bezier(new Vector3(-0.09f, DeckTop + 0.004f, -0.1f), new Vector3(-0.12f, DeckTop, -0.125f), new Vector3(-0.15f, 0.05f, -0.13f), new Vector3(-0.19f, 0.003f, -0.1f), 20),
            NoirBuild.Bezier(new Vector3(-0.19f, 0.003f, -0.1f), new Vector3(-0.25f, 0.003f, -0.08f), input1 + outward * 0.08f + Vector3.down * 0.025f, input1, 32)),
            0.0025f, 8), "CablePressure"), black);
        // crank angle: from the encoder on the shaft's front end, down and over the floor
        Vector3 eStart = new Vector3(-0.02f, yc - 0.01f, EncoderZ - 0.006f);
        NoirBuild.Box("EncoderHead", cables, eStart + new Vector3(0f, 0f, -0.004f), new Vector3(0.016f, 0.02f, 0.008f), dark);
        NoirBuild.AddMesh(NoirBuild.Empty("CableEncoder", cables, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(NoirBuild.Join(
            NoirBuild.Bezier(eStart + new Vector3(0f, -0.01f, -0.004f), eStart + new Vector3(-0.01f, -0.08f, -0.01f), new Vector3(-0.07f, 0.03f, -0.14f), new Vector3(-0.12f, 0.003f, -0.15f), 24),
            NoirBuild.Bezier(new Vector3(-0.12f, 0.003f, -0.15f), new Vector3(-0.2f, 0.003f, -0.14f), input2 + outward * 0.1f + Vector3.down * 0.025f, input2, 32)),
            0.0025f, 8), "CableEncoder"), black);
        BuildThermometers(scene, b, controller, shared, cables, exhaustProbe, headProbe, portY);

        // ---- light, camera, snow
        Transform target = NoirBuild.NewRoot(scene, "ViewTarget").transform;
        target.position = ViewTarget;
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        var orbit = new SerializedObject(cameraObject.GetComponent<OrbitCamera>());
        orbit.FindProperty("target").objectReferenceValue = target;
        orbit.FindProperty("targetOffset").vector3Value = Vector3.zero;
        orbit.FindProperty("yaw").floatValue = CameraYaw;
        orbit.FindProperty("pitch").floatValue = CameraPitch;
        orbit.FindProperty("distance").floatValue = CameraDistance;
        orbit.FindProperty("minDistance").floatValue = 0.2f;
        orbit.FindProperty("maxDistance").floatValue = 2.6f;
        orbit.FindProperty("minPitch").floatValue = 2f;
        orbit.FindProperty("maxPitch").floatValue = 80f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 12f;

        // the Stirling's soft side spot (a compact vertical apparatus), a little narrower for the taller engine; the
        // flame inside is the one warm (or blue) light
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = new Vector3(0f, 0.34f, 0f);
        key.type = LightType.Spot;
        key.transform.position = aim + new Vector3(0.3f, 0.45f, -0.1f).normalized * 1.6f;
        key.transform.LookAt(aim);
        key.range = 4f;
        key.spotAngle = 28f;
        key.innerSpotAngle = 11f;
        key.intensity = 9f;                                                     // the Stirling's illuminance at 1.6 m
        key.shadows = LightShadows.Soft;
        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.06f, -1f));
            rimLight.GetComponent<Light>().intensity = 1.6f;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.06f, 0.06f, 0.063f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.55f;

        const float snowScale = 1.8f;
        foreach ((string name, float rate) in new[] { ("Snow", 40f), ("Snow (fast)", 20f) }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow == null) continue;
            snow.position = new Vector3(-0.1f, 0.8f * snowScale, 0f);
            snow.localScale = Vector3.one * snowScale;
            var emission = snow.GetComponent<ParticleSystem>().emission;
            emission.rateOverTimeMultiplier = rate;
        }

        Debug.Log("Combustion engine built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }

    // a crank web: a disc round the axis with the pin's boss, the counterweight's side heavier (a larger radius)
    private static List<Vector2> WebOutline(float crank, float radius) {
        var points = new List<Vector2>();
        for (int i = 0; i < 96; i++) {
            float a = 2 * Mathf.PI * i / 96;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float up = d.y;                                                     // +1 at the pin, −1 at the counterweight
            float rr = up > 0 ? Mathf.Lerp(radius * 0.62f, crank + 0.02f, up * up) : radius * (0.62f + 0.38f * Mathf.Sqrt(-up));
            points.Add(d * Mathf.Max(rr, 0.02f));
        }
        return points;
    }

    // a cam's outline: its base circle plus the push rod's lift at the crank angle where that point faces up (the
    // camshaft turns by +θ/2 about z, so the point at local angle ψ faces up at θ = −2ψ)
    private static List<Vector2> CamOutline(CombustionGeometry g, bool intake) {
        var points = new List<Vector2>();
        const int n = 180;
        for (int i = 0; i < n; i++) {
            float psi = 360f * i / n;
            double theta = -2 * psi * Mathf.Deg2Rad;
            double phi = CombustionGeometry.CycleAngle(theta);
            double lift = (intake ? g.IntakeLift(phi) : g.ExhaustLift(phi)) / g.RockerRatio;
            Vector3 dir = Quaternion.AngleAxis(psi, Vector3.forward) * Vector3.up;
            points.Add(new Vector2(dir.x, dir.y) * (CamBase + (float)lift));
        }
        return points;
    }

    // a particle system that only draws: a script sets the particles every frame, in local space
    private static ParticleSystem DrawOnlyParticles(GameObject go, int max) {
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.startLifetime = 1e6f;
        main.startSpeed = 0f;
        main.startSize = 0.002f;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = 0.05f;
        return system;
    }


    // the bench oscilloscope (the Stirling's): a black case, a dark-steel front, the screen with its graticule, knobs,
    // two inputs, the axis letters; the stroke at the top left, the ideal cycle's η at the top right, "LOG" at the
    // bottom right, "1 bar" at the atmosphere's line. Turned to face the start view's camera.
    private static Transform BuildScope(Scene scene, NoirBuild b, CombustionController controller, Dictionary<string, Material> shared) {
        Transform scope = NoirBuild.NewRoot(scene, "Scope").transform;
        scope.position = ScopePosition;
        scope.rotation = FacingCamera(ScopePosition);
        Material black = shared["LectureBlack"], dark = shared["LectureDarkSteel"];
        Material text = TMP_Settings.defaultFontAsset.material;
        NoirBuild.Box("Case", scope, new Vector3(0f, ScopeFeet + ScopeHeight / 2, 0f), new Vector3(ScopeWidth, ScopeHeight, ScopeDepth), black);
        NoirBuild.Box("Front", scope, new Vector3(0f, ScopeFeet + ScopeHeight / 2, -ScopeDepth / 2 - 0.002f),
            new Vector3(ScopeWidth - 0.006f, ScopeHeight - 0.006f, 0.004f), dark);
        NoirBuild.Box("Handle", scope, new Vector3(0f, ScopeFeet + ScopeHeight + 0.006f, 0f), new Vector3(ScopeWidth * 0.6f, 0.006f, 0.02f), black);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", scope, 0.016f, 0f, ScopeFeet, new Vector2(x * (ScopeWidth / 2 - 0.02f), z * (ScopeDepth / 2 - 0.02f)), black);
        }
        NoirBuild.Box("ScreenFrame", scope, ScreenCentre + new Vector3(0f, 0f, 0.001f), new Vector3(ScreenWidth + 0.012f, ScreenHeight + 0.012f, 0.001f), black);
        Transform screen = NoirBuild.Empty("Screen", scope, ScreenCentre);
        Transform face = NoirBuild.Box("Face", screen, new Vector3(0f, 0f, 0.0003f), new Vector3(ScreenWidth, ScreenHeight, 0.0006f), b.Unlit("CombustionScreen", new Color(0.012f, 0.012f, 0.013f), false));
        face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform grid = NoirBuild.Empty("Graticule", screen, new Vector3(0f, 0f, 0.0005f));
        grid.gameObject.AddComponent<MeshFilter>();
        var gridRenderer = grid.gameObject.AddComponent<MeshRenderer>();
        gridRenderer.sharedMaterial = b.Unlit("CombustionGraticule", new Color(0.13f, 0.135f, 0.14f), true);
        gridRenderer.shadowCastingMode = ShadowCastingMode.Off;
        screen.gameObject.AddComponent<MeshFilter>();
        var phosphor = screen.gameObject.AddComponent<MeshRenderer>();
        phosphor.sharedMaterial = b.VertexAdditive("CombustionPhosphor", Color.white, null);
        phosphor.shadowCastingMode = ShadowCastingMode.Off;
        phosphor.receiveShadows = false;
        TextMeshPro ScreenText(string name, string content, Vector3 at, float size, TextAlignmentOptions align, float widthShare) {
            Transform holder = NoirBuild.Empty(name + "Holder", screen, at);
            TextMeshPro t = NoirEditor.Label(holder, name, content, new Color(0.8f, 0.83f, 0.85f), text);
            t.fontSize = size;
            t.characterSpacing = 6f;
            t.alignment = align;
            t.rectTransform.sizeDelta = new Vector2(ScreenWidth * widthShare, 0.012f);
            return t;
        }
        TextMeshPro stroke = ScreenText("Stroke", "1  ANSAUGEN", new Vector3(-ScreenWidth / 4 + 0.004f, ScreenHeight / 2 - 0.008f, -0.001f), 0.05f, TextAlignmentOptions.Left, 0.5f);
        TextMeshPro ideal = ScreenText("Ideal", "OTTO", new Vector3(ScreenWidth / 4 - 0.004f, ScreenHeight / 2 - 0.008f, -0.001f), 0.042f, TextAlignmentOptions.Right, 0.5f);
        ideal.color = new Color(0.62f, 0.64f, 0.66f);
        ideal.enabled = false;
        TextMeshPro scale = ScreenText("Scale", "", new Vector3(ScreenWidth / 4 - 0.004f, -ScreenHeight / 2 + 0.007f, -0.001f), 0.04f, TextAlignmentOptions.Right, 0.5f);
        scale.color = new Color(0.62f, 0.64f, 0.66f);
        // the 1 bar label is moved by the scope along with its line (a plain holder would stay; this one is the text)
        TextMeshPro ambient = NoirEditor.Label(screen, "Ambient", "1 bar", new Color(0.45f, 0.46f, 0.48f), text);
        ambient.fontSize = 0.032f;
        ambient.alignment = TextAlignmentOptions.Right;
        ambient.rectTransform.sizeDelta = new Vector2(0.03f, 0.008f);
        var oscilloscope = screen.gameObject.AddComponent<CombustionScope>();
        NoirBuild.Set(oscilloscope, ("controller", controller), ("strokeLabel", stroke), ("idealLabel", ideal), ("scaleLabel", scale),
            ("ambientLabel", ambient), ("graticule", grid.GetComponent<MeshFilter>()));
        NoirBuild.SetFloats(oscilloscope, ("width", ScreenWidth), ("height", ScreenHeight));

        Color letter = new Color(0.62f, 0.64f, 0.66f);
        foreach ((string name, string content, Vector3 at) in new[] {
                     ("LetterV", "<i>V</i>", ScreenCentre + new Vector3(0f, -ScreenHeight / 2 - 0.013f, -0.0005f)),
                     ("LetterP", "<i>p</i>", ScreenCentre + new Vector3(-ScreenWidth / 2 - 0.014f, 0f, -0.0005f)) }) {
            Transform holder = NoirBuild.Empty(name, scope, at);
            TextMeshPro t = NoirEditor.Label(holder, name, content, letter, text);
            t.fontSize = 0.09f;
        }
        for (int row = 0; row < 2; row++) {
            for (int col = 0; col < 3; col++) {
                Transform knob = NoirBuild.Empty($"Knob{row}{col}", scope, new Vector3(0.055f + 0.025f * col, ScopeFeet + 0.125f - 0.037f * row, 0f));
                b.CylinderZ("Cap", knob, 0.014f, -ScopeDepth / 2 - 0.014f, -ScopeDepth / 2 - 0.004f, Vector2.zero, dark);
                b.CylinderZ("Skirt", knob, 0.018f, -ScopeDepth / 2 - 0.006f, -ScopeDepth / 2 - 0.004f, Vector2.zero, dark);
            }
        }
        foreach (float x in new[] { 0.07f, 0.095f }) {
            b.CylinderZ("Input", scope, 0.01f, -ScopeDepth / 2 - 0.012f, -ScopeDepth / 2 - 0.004f, new Vector2(x, ScopeFeet + 0.028f), dark);
        }
        return scope;
    }


    // the twin dial thermometer: ABGAS (0 … 1000 °C) and KOPF (0 … 250 °C), with thermocouple leads from the exhaust
    // pipe and from a fin of the head, along the apparatus and over the floor to sockets on its back
    private static void BuildThermometers(Scene scene, NoirBuild b, CombustionController controller, Dictionary<string, Material> shared,
                                          Transform cables, Vector3 exhaustProbe, Vector3 headProbe, float portY) {
        Transform root = NoirBuild.NewRoot(scene, "Thermometers").transform;
        root.position = ThermometerPosition;
        root.rotation = FacingCamera(ThermometerPosition);
        root.localScale = Vector3.one * 1.35f;
        Material black = shared["LectureBlack"], dark = shared["LectureDarkSteel"];
        Material faceMaterial = b.Unlit("CombustionScreen", new Color(0.012f, 0.012f, 0.013f), false);
        Material tickMaterial = b.Unlit("CombustionDialTicks", new Color(0.55f, 0.56f, 0.58f), true);
        Material needleMaterial = b.Unlit("CombustionNeedle", new Color(0.92f, 0.92f, 0.92f), true);
        Material text = TMP_Settings.defaultFontAsset.material;
        float centreY = ScopeFeet + GaugeHeight / 2;
        NoirBuild.Box("Case", root, new Vector3(0f, centreY, 0f), new Vector3(GaugeWidth, GaugeHeight, GaugeDepth), black);
        NoirBuild.Box("Front", root, new Vector3(0f, centreY, -GaugeDepth / 2 - 0.001f), new Vector3(GaugeWidth - 0.006f, GaugeHeight - 0.006f, 0.002f), dark);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", root, 0.012f, 0f, ScopeFeet, new Vector2(x * (GaugeWidth / 2 - 0.015f), z * (GaugeDepth / 2 - 0.012f)), black);
        }
        Mesh bezelMesh = b.StoreMesh(NoirBuild.Tube(DialRadius, DialRadius + 0.003f, -0.004f, 0.0005f, 96, true), "DialBezel");
        var dials = new[] {
            ("Exhaust", "ABGAS", CombustionDial.Point.Exhaust, 0f, 1000f, 200f, 50f, -0.036f),
            ("Head", "KOPF", CombustionDial.Point.Head, 0f, 250f, 50f, 10f, 0.036f),
        };
        var sockets = new List<Vector3>();
        foreach ((string name, string title, CombustionDial.Point point, float min, float max, float major, float minor, float x) in dials) {
            Transform dial = NoirBuild.Empty("Dial" + name, root, new Vector3(x, centreY - 0.005f, -GaugeDepth / 2 - 0.0025f));
            b.CylinderZ("Face", dial, 2 * DialRadius, 0f, 0.0005f, Vector2.zero, faceMaterial);
            Transform bezel = NoirBuild.Empty("Bezel", dial, Vector3.zero);
            bezel.localRotation = Quaternion.Euler(90f, 0f, 0f);
            NoirBuild.AddMesh(bezel, bezelMesh, dark);
            Transform ticks = NoirBuild.Empty("Ticks", dial, new Vector3(0f, 0f, -0.0003f));
            NoirBuild.AddMesh(ticks, b.StoreMesh(DialTicks(min, max, major, minor, 270f), "DialTicks" + name), tickMaterial);
            ticks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (float v = Mathf.Ceil(min / major) * major; v <= max + 1e-3f; v += major) {
                float a = CombustionDial.NeedleAngle(v, min, max, 270f) * Mathf.Deg2Rad;
                Transform holder = NoirBuild.Empty($"Number{v:0}", dial, new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f) * (0.62f * DialRadius) + new Vector3(0f, 0f, -0.0005f));
                TextMeshPro number = NoirEditor.Label(holder, "Number", $"{v:0}", new Color(0.6f, 0.62f, 0.64f), text);
                number.fontSize = max >= 1000f ? 0.024f : 0.028f;
            }
            Transform readoutHolder = NoirBuild.Empty("ReadoutHolder", dial, new Vector3(0f, -0.62f * DialRadius, -0.0005f));
            TextMeshPro readout = NoirEditor.Label(readoutHolder, "Readout", "20 °C", new Color(0.85f, 0.86f, 0.88f), text);
            readout.fontSize = 0.045f;
            Transform titleHolder = NoirBuild.Empty("TitleHolder", dial, new Vector3(0f, DialRadius + 0.0075f, -0.0005f));
            TextMeshPro caption = NoirEditor.Label(titleHolder, "Title", title, new Color(0.6f, 0.62f, 0.64f), text);
            caption.fontSize = 0.035f;
            caption.characterSpacing = 8f;
            Transform needle = NoirBuild.Empty("Needle", dial, new Vector3(0f, 0f, -0.0012f));
            NoirBuild.Box("Pointer", needle, new Vector3(0f, 0.35f * DialRadius, 0f), new Vector3(0.0012f, 1.0f * DialRadius, 0.0004f), needleMaterial)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            b.CylinderZ("Hub", needle, 0.004f, -0.0018f, 0f, Vector2.zero, dark);
            var gauge = dial.gameObject.AddComponent<CombustionDial>();
            NoirBuild.Set(gauge, ("controller", controller), ("needle", needle), ("readout", readout));
            var so = new SerializedObject(gauge);
            so.FindProperty("point").enumValueIndex = (int)point;
            so.FindProperty("minCelsius").floatValue = min;
            so.FindProperty("maxCelsius").floatValue = max;
            so.ApplyModifiedPropertiesWithoutUndo();
            b.CylinderZ("Socket" + name, root, 0.007f, GaugeDepth / 2, GaugeDepth / 2 + 0.006f, new Vector2(x, ScopeFeet + 0.015f), dark);
            sockets.Add(root.TransformPoint(new Vector3(x, ScopeFeet + 0.015f, GaugeDepth / 2 + 0.006f)));
        }

        // the exhaust's lead down along the exhaust pipe's outside, the head's from its fin down the back right column;
        // both over the floor to the instrument's back (Stirling lesson: along the apparatus, never through the air)
        List<Vector3> Lead(Vector3 from, Vector3 down, Vector3 socket) {
            Vector3 floorAt = new Vector3(down.x, 0.003f, down.z);
            return NoirBuild.Join(
                NoirBuild.Bezier(from, from + Vector3.up * 0.012f, down + Vector3.up * 0.02f, down, 12),
                NoirBuild.Bezier(down, down + Vector3.down * 0.1f, floorAt + Vector3.up * 0.05f, floorAt, 16),
                NoirBuild.Bezier(floorAt, floorAt + (socket - floorAt).normalized * 0.06f, socket + (socket - root.position).normalized * 0.06f + Vector3.down * 0.01f, socket, 24));
        }
        // (the exhaust's down the outside of the exhaust pipe's drop, the head's down outside the deck at the back right)
        Vector3 exhaustTop = exhaustProbe + Vector3.up * 0.026f;
        NoirBuild.AddMesh(NoirBuild.Empty("LeadExhaust", cables, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(
            Lead(exhaustTop, new Vector3(0.168f, portY - 0.05f, -0.03f), sockets[0]), 0.0015f, 6), "ThermocoupleLeadExhaust"), black);
        NoirBuild.AddMesh(NoirBuild.Empty("LeadHead", cables, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(
            Lead(headProbe + new Vector3(0f, 0f, 0.004f), new Vector3(0.124f, portY - 0.03f, 0.064f), sockets[1]), 0.0015f, 6), "ThermocoupleLeadHead"), black);
    }

    // the dial's scale: a tick every `minor`, longer every `major`
    private static Mesh DialTicks(float min, float max, float major, float minor, float sweep) {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (float t = min; t <= max + 1e-3f; t += minor) {
            bool isMajor = Mathf.Abs(Mathf.Repeat(t - min, major)) < 1e-3f;
            float a = CombustionDial.NeedleAngle(t, min, max, sweep) * Mathf.Deg2Rad;
            var dir = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f);
            var across = new Vector3(dir.y, -dir.x, 0f) * ((isMajor ? 0.0009f : 0.0005f) / 2);
            float outer = 0.92f * DialRadius, inner = outer - (isMajor ? 0.006f : 0.0035f);
            int i = v.Count;
            v.AddRange(new[] { dir * inner - across, dir * outer - across, dir * outer + across, dir * inner + across });
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        var mesh = new Mesh { name = "DialTicks" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // the rotation that turns an instrument's front (−z) to the start view's camera
    private static Quaternion FacingCamera(Vector3 position) {
        Quaternion view = Quaternion.Euler(CameraPitch, CameraYaw, 0f);
        Vector3 camera = ViewTarget + view * new Vector3(0f, 0f, -CameraDistance);
        Vector3 toCamera = camera - position;
        toCamera.y = 0f;
        return Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform engine = NoirEditor.FindInScene(scene, "Engine");
        Transform scopeScreen = NoirEditor.FindInScene(scene, "Scope/Screen");
        Transform flameObject = engine != null ? engine.Find("Flame") : null;
        if (engine == null || scopeScreen == null || flameObject == null) {
            Fail("Run Combustion → 1 Build engine first (the scene needs Engine, its Flame and Scope).");
            return false;
        }
        Transform old = engine.Find("Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        var controller = engine.GetComponent<CombustionController>();
        var g = new CombustionGeometry { CompressionRatio = BuiltRatio };
        float face = (float)g.HeadFaceHeight, headTop = face + HeadHeight;
        Transform helpers = NoirBuild.Empty("Helpers", engine, Vector3.zero);

        // the charge: a particle system that only draws (CombustionCharge sets the particles)
        Transform chargeObject = NoirBuild.Empty("Charge", helpers, Vector3.zero);
        DrawOnlyParticles(chargeObject.gameObject, 1200);
        chargeObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = b.VertexAdditive("CombustionMote", Color.white, b.DotTexture("MoteDot"));
        var charge = chargeObject.gameObject.AddComponent<CombustionCharge>();
        NoirBuild.Set(charge, ("controller", controller), ("flame", flameObject.GetComponent<CombustionFlame>()));
        NoirBuild.SetFloats(charge, ("size", 0.0019f), ("brightness", 0.1f));

        // the energy flow: four flat arrows; fuel into the head (from above), work to the flywheel, wall heat from the
        // fins to the left-front, the exhaust out along its pipe to the right
        Transform energy = NoirBuild.Empty("Energy", helpers, Vector3.zero);
        Transform labels = NoirBuild.Empty("Labels", helpers, Vector3.zero);
        Material labelMaterial = NoirEditor.LabelOverlayMaterial(Folder + "/Materials/CombustionLabel.mat", Color.clear);
        var flow = energy.gameObject.AddComponent<CombustionEnergyFlow>();
        var f = new SerializedObject(flow);
        f.FindProperty("controller").objectReferenceValue = controller;
        void FlowArrow(string key, string name, Vector3 anchor, Vector3 outward, bool inward, Color color, float intensity, string symbol) {
            Transform arrow = NoirBuild.Empty(name, energy, Vector3.zero);
            arrow.gameObject.AddComponent<MeshFilter>();
            var r = arrow.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = b.VertexAdditive("CombustionFlow" + name, color * intensity, null);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Transform at = NoirBuild.Empty(name + "Anchor", energy, anchor);
            TextMeshPro label = NoirEditor.Label(labels, "Label" + name, symbol, color, labelMaterial);
            label.fontSize = 0.2f;
            label.fontStyle = FontStyles.Bold;
            label.UpdateMeshPadding();
            SerializedProperty p = f.FindProperty(key);
            p.FindPropertyRelative("mesh").objectReferenceValue = arrow.GetComponent<MeshFilter>();
            p.FindPropertyRelative("anchor").objectReferenceValue = at;
            p.FindPropertyRelative("outward").vector3Value = outward;
            p.FindPropertyRelative("inward").boolValue = inward;
            p.FindPropertyRelative("label").objectReferenceValue = label;
        }
        FlowArrow("fuel", "Fuel", new Vector3(0.02f, headTop + 0.05f, 0f), new Vector3(0.35f, 1f, 0f), true, Heat, 0.45f, "<i>Q</i><sub>B</sub>");
        FlowArrow("work", "Work", new Vector3(0.03f, (float)g.CrankAxisHeight + 0.02f, -0.03f), new Vector3(0.6f, -0.8f, 0f), false, White, 0.45f, "<i>W</i>");
        FlowArrow("wall", "Wall", new Vector3(-FinHalf - 0.004f, face + 0.025f, -0.02f), new Vector3(-1f, 0.35f, 0f), false, LightGrey, 0.3f, "<i>Q</i><sub>W</sub>");
        FlowArrow("exhaust", "Exhaust", new Vector3(0.13f, face - 0.02f, -0.03f), new Vector3(1f, -0.15f, 0f), false, Heat, 0.25f, "<i>Q</i><sub>A</sub>");
        f.ApplyModifiedPropertiesWithoutUndo();

        var board = helpers.gameObject.AddComponent<CombustionHelpers>();
        NoirBuild.Set(board, ("controller", controller), ("charge", charge), ("scope", scopeScreen.GetComponent<CombustionScope>()),
            ("energy", energy.gameObject), ("labels", labels.gameObject));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Combustion helpers added.");
        return true;
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform engine = NoirEditor.FindInScene(scene, "Engine");
        Transform helpers = engine != null ? engine.Find("Helpers") : null;
        Transform screen = NoirEditor.FindInScene(scene, "Scope/Screen");
        if (helpers == null || screen == null) {
            Fail("Run Combustion → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        var simTime = NoirBuild.Ensure<SimulationTime>(go);
        var bridge = NoirBuild.Ensure<CombustionBridge>(go);
        var sound = NoirBuild.Ensure<CombustionSound>(go);
        var views = NoirBuild.Ensure<CombustionViews>(go);
        var controller = engine.GetComponent<CombustionController>();
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");

        NoirBuild.Set(sound, ("controller", controller));
        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("orbitTarget", NoirEditor.FindInScene(scene, "ViewTarget")), ("screen", screen));
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<CombustionHelpers>()),
            ("scope", screen.GetComponent<CombustionScope>()), ("sound", sound), ("views", views), ("simTime", simTime));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses CombustionBridge.");
        return true;
    }
}
