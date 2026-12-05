using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// Elektromotor und Generator (motor_plan.md): the conductor swing and the demonstration machine (a horseshoe magnet with
// curved pole shoes or flat poles, a double-T armature or a coil on a board, commutator or slip rings, a flywheel with a
// brake or a belt from a drive motor), with a twin meter box, a power supply, a lamp and an oscilloscope, noir.
// MotorScene.unity started as a file copy of StirlingScene.unity (camera with rim light, key light, volume, snow); the
// steps below take out the Stirling-Motor and build the lab from primitives and generated meshes (NoirBuild). They stay
// rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   Motor → 1 Build apparatus     removes the Stirling's objects; the Lab (MotorController) with the floor, both apparatus
//                                 at the origin (the controller shows one), the meter box, the supply, the scope, the
//                                 lamp, the cables (each conductor also a MotorPath for the current's dots), the sparks;
//                                 light and camera
//   Motor → 2 Add helpers         the current's dots, the forces and the field (arrows, labels), the field lines; the
//                                 switchboard
//   Motor → 3 Use web bridge      MotorBridge, SimulationTime, the views and the sound on the WebBridge object
//   Motor → Set up everything     all three in order (also MotorSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up; the machine's shaft along z at AxisHeight, its commutator at the front (−z, towards the camera); the
// swing moves along x, into its magnet towards +x. The camera in front, from the left; the scope stands on the left,
// the lamp in front on the left, the meter box in front on the right, the supply behind on the right.
public static class MotorSceneSetup {
    private const string Folder = "Assets/Motor";
    private const string ScenePath = "Assets/Motor/MotorScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";

    private const float CameraDistance = 0.68f;
    private const float FloorRadius = 1.2f;                                     // ≈ 1.4 camera distances (shared palette)
    private const float CameraYaw = 14f, CameraPitch = 17f;
    private static readonly Vector3 ViewTarget = new Vector3(0.03f, 0.10f, -0.03f);

    private const float BaseTop = 0.02f;

    // the machine (m); the coil's electrical size is MachineParameters' (r 4.5 cm, ℓ 9 cm)
    private const float AxisHeight = 0.14f;
    private const float CoreHalf = 0.045f;                                      // armature and magnet, half their length
    private const float ShoeInner = 0.047f, LegInner = 0.068f, LegOuter = 0.095f;
    private const float ShoeHalfAngle = 70f;                                    // deg about the horizontal (the gaps ±20°)
    private const float YokeTop = 0.055f;
    private const float CoilSide = 0.021f, CoilBundle = 0.009f;
    private const float BearingZ = 0.075f;
    private const float CommutatorZ = -0.10f, CommutatorRadius = 0.015f;
    private const float SlipZ1 = -0.0965f, SlipZ2 = -0.1065f;                  // the two rings' middles
    private const float BrushX = 0.033f;                                        // the brush holders' posts
    private const float FlywheelZ0 = 0.088f, FlywheelZ1 = 0.104f, FlywheelRadius = 0.08f;
    private const float PulleyZ0 = 0.112f, PulleyZ1 = 0.128f, PulleyRadius = 0.025f;
    private const float DriveRatio = 1.5f;
    private static readonly Vector2 DriveAxis = new Vector2(0.175f, 0.075f);
    private const float DriveDiameter = 0.08f;
    private const float BrakeLever = 0.10f;
    private const float TerminalX = 0.05f, MachineFront = -0.145f;

    // the swing
    private const float PivotY = 0.22f, GapY = 0.10f, LeadZ = 0.055f, RodHalf = 0.065f, PostZ = 0.08f, SwingFront = -0.12f;

    // the instruments
    private static readonly Vector3 MeterPosition = new Vector3(0.29f, 0f, -0.19f);
    private const float MeterWidth = 0.24f, MeterHeight = 0.12f, MeterDepth = 0.10f, Feet = 0.01f;
    private const float FaceWidth = 0.10f, FaceHeight = 0.068f, NeedlePivot = -0.024f, ScaleRadius = 0.046f;
    private static readonly Vector3 SupplyPosition = new Vector3(0.41f, 0f, 0.12f);
    private const float SupplyWidth = 0.17f, SupplyHeight = 0.10f, SupplyDepth = 0.15f;
    private static readonly Vector3 ScopePosition = new Vector3(-0.44f, 0f, 0.06f);
    private const float ScopeWidth = 0.24f, ScopeHeight = 0.16f, ScopeDepth = 0.20f, ScopeFeet = 0.012f;
    private const float ScreenWidth = 0.13f, ScreenHeight = 0.10f;
    private static readonly Vector3 ScreenCentre = new Vector3(-0.04f, ScopeFeet + 0.085f, -ScopeDepth / 2 - 0.0055f);
    private static readonly Vector3 LampPosition = new Vector3(-0.25f, 0f, -0.20f);

    private static readonly Color32 Red = new Color32(224, 25, 47, 255);       // the collection's vector red
    private static readonly Color32 Yellow = new Color32(245, 209, 10, 255);   // the page's --yellow (B)
    private static readonly Color Copper = new Color(1f, 0.55f, 0.3f);         // the current's hue (dots, scope)
    private static readonly Color Pale = new Color(0.62f, 0.64f, 0.66f);


    [MenuItem("Motor/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("Motor/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Motor/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Motor/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod MotorSceneSetup.SetUpFromCommandLine -logFile setup.log
    public static void SetUpFromCommandLine() {
        EditorApplication.Exit(SetUpEverything() ? 0 : 1);
    }

    private static bool SetUpEverything() {
        if (!EditorApplication.isPlaying && SceneManager.GetActiveScene().path != ScenePath) {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        return Run(BuildApparatus) && Run(AddHelpers) && Run(UseWebBridge);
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
        if (Application.isBatchMode) Debug.LogError("MotorSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Motor scene", message, "OK");
    }


    // the materials of this scene besides the shared metals: the coil's copper (dark, Carlo 2026-12-05: the one warm
    // metal, kept dull), the magnets' paint (red north, grey south), the instruments' faces and lamps
    private class Palette {
        public Material Steel, Dark, Iron, Black, Floor, Copper, RedPaint, GreyPaint;
    }

    private static Material Lit(NoirBuild b, string name, Color color, float metallic, float smoothness) {
        Material mat = b.LoadOrCreate(name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetColor("_EmissionColor", Color.black);
        mat.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(mat);
        return mat;
    }


    // ---- 1 ----

    private static bool BuildApparatus(Scene scene) {
        // everything but camera, light, volume and snow (the Stirling's objects on the first run, the Lab after)
        var keep = new HashSet<string> { "Main Camera", "KeyLight", "Global Volume", "Snow", "Snow (fast)" };
        foreach (GameObject root in scene.GetRootGameObjects()) {
            if (!keep.Contains(root.name)) Object.DestroyImmediate(root);
        }

        var b = new NoirBuild(Folder);
        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        var m = new Palette {
            Steel = shared["LectureSteel"], Dark = shared["LectureDarkSteel"], Iron = shared["LectureCastIron"],
            Black = shared["LectureBlack"], Floor = shared["LectureFloor"],
            Copper = Lit(b, "MotorCopper", new Color32(140, 85, 60, 255), 0.8f, 0.45f),
            RedPaint = Lit(b, "MotorPaintRed", new Color32(150, 26, 34, 255), 0f, 0.3f),
            GreyPaint = Lit(b, "MotorPaintGrey", new Color32(78, 80, 86, 255), 0f, 0.3f),
        };

        Transform lab = NoirBuild.NewRoot(scene, "Lab").transform;
        b.CylinderY("Floor", lab, 2 * FloorRadius, -0.001f, 0f, m.Floor);
        var controller = lab.gameObject.AddComponent<MotorController>();
        Transform cables = NoirBuild.Empty("Cables", lab, Vector3.zero);

        // the instruments first: the cables run to the meter box's sockets
        Transform meters = BuildMeters(b, lab, controller, m);
        Transform supply = BuildSupply(b, lab, controller, m);
        Transform scope = BuildScope(b, lab, controller, m);
        (Transform lamp, Transform lampSwitch) = BuildLamp(b, lab, controller, m);

        BuildMachine(b, lab, controller, m, meters, cables);
        BuildSwing(b, lab, controller, m, meters, cables);

        // the supply's, the lamp's and the scope's cables
        Vector3 boxFront = meters.TransformDirection(Vector3.back);
        Vector3 Socket(Transform t, string name) => t.Find(name).position;
        Transform supplyCables = NoirBuild.Empty("SupplyCables", cables, Vector3.zero);
        Vector3 supplyFront = supply.TransformDirection(Vector3.back);
        Vector3 aroundBox = meters.TransformPoint(new Vector3(MeterWidth / 2 + 0.05f, 0f, 0.02f));
        Cable(b, supplyCables, "SupplyPlus", Socket(supply, "SocketPlus"), supplyFront, supplyFront, Socket(meters, "SocketSourcePlus"), boxFront, boxFront,
              0.01f, m.Black, MotorPath.Kind.Supply, false, aroundBox);
        Cable(b, supplyCables, "SupplyMinus", Socket(meters, "SocketSourceMinus"), boxFront, boxFront, Socket(supply, "SocketMinus"), supplyFront, supplyFront,
              -0.01f, m.Black, MotorPath.Kind.Supply, false, aroundBox + meters.TransformDirection(Vector3.right) * 0.012f);

        Transform lampCables = NoirEditor.FindInScene(scene, "Lab/Cables/LampCables");
        if (lampCables == null) lampCables = NoirBuild.Empty("LampCables", cables, Vector3.zero);
        Vector3 lampFront = lamp.TransformDirection(Vector3.back);
        Cable(b, lampCables, "LampOne", Socket(lamp, "SocketOne"), lampFront, lampFront, Socket(meters, "SocketLampOne"), boxFront, boxFront,
              0.015f, m.Black, MotorPath.Kind.Lamp, false, null);
        Cable(b, lampCables, "LampTwo", Socket(meters, "SocketLampTwo"), boxFront, boxFront, Socket(lamp, "SocketTwo"), lampFront, lampFront,
              0.02f, m.Black, MotorPath.Kind.Lamp, false, null);

        Transform scopeCables = NoirBuild.Empty("ScopeCables", cables, Vector3.zero);
        Vector3 scopeFront = scope.TransformDirection(Vector3.back), boxLeft = meters.TransformDirection(Vector3.left);
        for (int k = 0; k < 2; k++) {
            Vector3 input = scope.TransformPoint(new Vector3(0.07f + 0.025f * k, ScopeFeet + 0.028f, -ScopeDepth / 2 - 0.012f));
            Vector3 output = meters.TransformPoint(new Vector3(-MeterWidth / 2 - 0.006f, Feet + 0.03f, -0.015f + 0.03f * k));
            Cable(b, scopeCables, k == 0 ? "ScopeVoltage" : "ScopeCurrent", input, scopeFront, scopeFront, output, boxLeft, boxLeft,
                  0f, m.Black, null, false, new Vector3(-0.02f + 0.012f * k, 0.003f, -0.215f - 0.01f * k));
        }

        // the controller's parts
        Transform machine = lab.Find("Machine"), swing = lab.Find("Swing");
        Transform rotor = machine.Find("Rotor");
        NoirBuild.Set(controller, ("swingRoot", swing.gameObject), ("machineRoot", machine.gameObject), ("pendulum", swing.Find("Pendulum")),
            ("northPaint", m.RedPaint), ("southPaint", m.GreyPaint), ("rotor", rotor),
            ("curvedShoes", machine.Find("CurvedShoes").gameObject), ("flatPoles", machine.Find("FlatPoles").gameObject),
            ("armatureIron", rotor.Find("ArmatureIron").gameObject), ("coilBoard", rotor.Find("CoilBoard").gameObject),
            ("brake", machine.Find("Brake").gameObject), ("brakeWeight", machine.Find("Brake/Weight")),
            ("driveMotor", machine.Find("Drive").gameObject), ("belt", machine.Find("Belt").gameObject),
            ("driveRotor", machine.Find("Drive/DriveRotor")),
            ("lamp", lamp.gameObject), ("lampCables", lampCables.gameObject), ("lampSwitch", lampSwitch), ("supplyCables", supplyCables.gameObject),
            ("machineCables", cables.Find("MachineCables").gameObject), ("swingCables", cables.Find("SwingCables").gameObject),
            ("shortBridge", meters.Find("ShortBridge").gameObject));
        NoirBuild.SetArray(controller, "upperPole", new Object[] {
            swing.Find("Magnet/LegUpper").GetComponent<Renderer>(), swing.Find("Magnet/YokeUpper").GetComponent<Renderer>() });
        NoirBuild.SetArray(controller, "lowerPole", new Object[] {
            swing.Find("Magnet/LegLower").GetComponent<Renderer>(), swing.Find("Magnet/YokeLower").GetComponent<Renderer>() });
        NoirBuild.SetArray(controller, "commutator", new Object[] { rotor.Find("Commutator").gameObject, machine.Find("CommutatorBrushes").gameObject });
        NoirBuild.SetArray(controller, "slipRings", new Object[] { rotor.Find("SlipRings").gameObject, machine.Find("SlipRingBrushes").gameObject });
        NoirBuild.SetFloats(controller, ("brakeLever", BrakeLever), ("driveRatio", DriveRatio), ("axisHeight", AxisHeight), ("maxDegreesPerFrame", 36f));

        // the sparks at the commutator (the experiment, not a helper)
        BuildSparks(b, machine, controller, rotor);

        LightAndCamera(scene);

        Selection.activeGameObject = lab.gameObject;
        Debug.Log("Motor apparatus built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }


    // ---- the machine ----

    private static void BuildMachine(NoirBuild b, Transform lab, MotorController controller, Palette m, Transform meters, Transform cables) {
        Transform machine = NoirBuild.Empty("Machine", lab, Vector3.zero);
        NoirBuild.Box("Base", machine, new Vector3(0.05f, BaseTop / 2, 0.005f), new Vector3(0.36f, BaseTop, -2 * MachineFront + 0.01f), m.Black);

        // the horseshoe magnet, open upwards: the north leg on the left (red), the south leg on the right (grey)
        Transform magnet = NoirBuild.Empty("Magnet", machine, Vector3.zero);
        float legTop = AxisHeight + ShoeInner * Mathf.Sin(ShoeHalfAngle * Mathf.Deg2Rad);
        float legX = (LegInner + LegOuter) / 2, legWidth = LegOuter - LegInner;
        NoirBuild.Box("LegNorth", magnet, new Vector3(-legX, (BaseTop + legTop) / 2, 0f), new Vector3(legWidth, legTop - BaseTop, 2 * CoreHalf), m.RedPaint);
        NoirBuild.Box("LegSouth", magnet, new Vector3(legX, (BaseTop + legTop) / 2, 0f), new Vector3(legWidth, legTop - BaseTop, 2 * CoreHalf), m.GreyPaint);
        NoirBuild.Box("YokeNorth", magnet, new Vector3(-LegInner / 2, (BaseTop + YokeTop) / 2, 0f), new Vector3(LegInner, YokeTop - BaseTop, 2 * CoreHalf), m.RedPaint);
        NoirBuild.Box("YokeSouth", magnet, new Vector3(LegInner / 2, (BaseTop + YokeTop) / 2, 0f), new Vector3(LegInner, YokeTop - BaseTop, 2 * CoreHalf), m.GreyPaint);

        // soft-iron pole pieces: curved shoes round the armature (the radial field) or flat poles (the uniform one)
        Transform shoes = NoirBuild.Empty("CurvedShoes", machine, new Vector3(0f, AxisHeight, 0f));
        NoirBuild.AddMesh(NoirBuild.Empty("ShoeNorth", shoes, Vector3.zero),
            b.StoreMesh(ShoeMesh(ShoeInner, 180f - ShoeHalfAngle, 180f + ShoeHalfAngle, -LegInner - 0.001f, -CoreHalf, CoreHalf, 48), "ShoeNorth"), m.Dark);
        NoirBuild.AddMesh(NoirBuild.Empty("ShoeSouth", shoes, Vector3.zero),
            b.StoreMesh(ShoeMesh(ShoeInner, -ShoeHalfAngle, ShoeHalfAngle, LegInner + 0.001f, -CoreHalf, CoreHalf, 48), "ShoeSouth"), m.Dark);
        Transform flat = NoirBuild.Empty("FlatPoles", machine, new Vector3(0f, AxisHeight, 0f));
        float flatHalf = ShoeInner * Mathf.Sin(ShoeHalfAngle * Mathf.Deg2Rad);
        foreach (float s in new[] { -1f, 1f }) {
            NoirBuild.Box(s < 0 ? "PoleNorth" : "PoleSouth", flat, new Vector3(s * (ShoeInner + LegInner + 0.002f) / 2, 0f, 0f),
                new Vector3(LegInner + 0.002f - ShoeInner, 2 * flatHalf, 2 * CoreHalf), m.Dark);
        }
        flat.gameObject.SetActive(false);

        // the bearing pedestals
        foreach (float z in new[] { -BearingZ, BearingZ }) {
            Transform pedestal = NoirBuild.Empty(z < 0 ? "BearingFront" : "BearingBack", machine, Vector3.zero);
            NoirBuild.Box("Foot", pedestal, new Vector3(0f, BaseTop + 0.004f, z), new Vector3(0.06f, 0.008f, 0.022f), m.Iron);
            NoirBuild.Box("Column", pedestal, new Vector3(0f, (BaseTop + AxisHeight) / 2, z), new Vector3(0.026f, AxisHeight - BaseTop, 0.012f), m.Iron);
            b.CylinderZ("Housing", pedestal, 0.034f, z - 0.008f, z + 0.008f, new Vector2(0f, AxisHeight), m.Iron);
        }

        // the rotor: shaft, armature (iron or board) with the coil, commutator or slip rings, flywheel, pulley
        Transform rotor = NoirBuild.Empty("Rotor", machine, new Vector3(0f, AxisHeight, 0f));
        b.CylinderZ("Shaft", rotor, 0.008f, -0.116f, PulleyZ1 + 0.004f, Vector2.zero, m.Steel);
        Transform iron = NoirBuild.Empty("ArmatureIron", rotor, Vector3.zero);
        NoirBuild.Box("Web", iron, Vector3.zero, new Vector3(0.064f, 0.018f, 2 * CoreHalf), m.Dark);
        NoirBuild.AddMesh(NoirBuild.Empty("CapSouth", iron, Vector3.zero), b.StoreMesh(ArcPrism(0.030f, 0.044f, -50f, 50f, -CoreHalf, CoreHalf, 40), "ArmatureCapA"), m.Dark);
        NoirBuild.AddMesh(NoirBuild.Empty("CapNorth", iron, Vector3.zero), b.StoreMesh(ArcPrism(0.030f, 0.044f, 130f, 230f, -CoreHalf, CoreHalf, 40), "ArmatureCapB"), m.Dark);
        Transform board = NoirBuild.Box("CoilBoard", rotor, Vector3.zero, new Vector3(0.005f, 0.024f, 2 * CoreHalf + 0.004f), m.Black);
        board.gameObject.SetActive(false);
        List<Vector3> loop = CoilLoop();
        Transform coil = NoirBuild.AddMesh(NoirBuild.Empty("Coil", rotor, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(loop, CoilBundle, 12), "Coil"), m.Copper);
        Path(coil.gameObject, MotorPath.Kind.Coil, loop, CoilBundle + 0.003f);

        Transform commutator = NoirBuild.Empty("Commutator", rotor, Vector3.zero);
        b.CylinderZ("Hub", commutator, 0.017f, CommutatorZ - 0.012f, CommutatorZ + 0.012f, Vector2.zero, m.Black);
        // the gaps along the armature's x axis: at φ = 0 they face the brushes, as the coil's sides pass the neutral zone
        NoirBuild.AddMesh(NoirBuild.Empty("SegmentUpper", commutator, Vector3.zero),
            b.StoreMesh(ArcPrism(0.0085f, CommutatorRadius, 4f, 176f, CommutatorZ - 0.01f, CommutatorZ + 0.01f, 32), "CommutatorA"), m.Copper);
        NoirBuild.AddMesh(NoirBuild.Empty("SegmentLower", commutator, Vector3.zero),
            b.StoreMesh(ArcPrism(0.0085f, CommutatorRadius, 184f, 356f, CommutatorZ - 0.01f, CommutatorZ + 0.01f, 32), "CommutatorB"), m.Copper);
        Transform slip = NoirBuild.Empty("SlipRings", rotor, Vector3.zero);
        b.CylinderZ("Hub", slip, 0.021f, CommutatorZ - 0.012f, CommutatorZ + 0.012f, Vector2.zero, m.Black);
        foreach ((string name, float z) in new[] { ("RingFront", SlipZ2), ("RingBack", SlipZ1) }) {
            Transform ring = NoirBuild.AddMesh(NoirBuild.Empty(name, slip, Vector3.zero),
                b.StoreMesh(NoirBuild.Tube(0.0105f, CommutatorRadius, z - 0.0035f, z + 0.0035f, 64, true), "SlipRing" + name), m.Copper);
            ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        slip.gameObject.SetActive(false);

        Transform flywheel = NoirBuild.Empty("Flywheel", rotor, Vector3.zero);
        Transform rim = NoirBuild.AddMesh(NoirBuild.Empty("Rim", flywheel, Vector3.zero),
            b.StoreMesh(NoirBuild.Tube(FlywheelRadius - 0.014f, FlywheelRadius, FlywheelZ0, FlywheelZ1, 128, true), "FlywheelRim"), m.Iron);
        rim.localRotation = Quaternion.Euler(90f, 0f, 0f);
        b.CylinderZ("Hub", flywheel, 0.028f, FlywheelZ0 - 0.002f, FlywheelZ1 + 0.002f, Vector2.zero, m.Iron);
        for (int i = 0; i < 5; i++) {
            float a = i * 72f;
            Transform spoke = NoirBuild.Empty($"Spoke{i}", flywheel, Vector3.zero);
            spoke.localRotation = Quaternion.AngleAxis(a, Vector3.forward);
            NoirBuild.Box("Bar", spoke, new Vector3(0.04f, 0f, (FlywheelZ0 + FlywheelZ1) / 2), new Vector3(0.056f, 0.012f, 0.009f), m.Iron);
        }
        b.CylinderZ("Pulley", rotor, 2 * PulleyRadius, PulleyZ0, PulleyZ1, Vector2.zero, m.Dark);

        // brushes with their holders on posts, and the copper leads from the terminal blocks
        Transform terminals = NoirBuild.Empty("Terminals", machine, Vector3.zero);
        foreach (float s in new[] { -1f, 1f }) {
            NoirBuild.Box(s < 0 ? "BlockA" : "BlockB", terminals, new Vector3(s * TerminalX, BaseTop + 0.01f, MachineFront + 0.011f), new Vector3(0.022f, 0.02f, 0.018f), m.Iron);
            b.CylinderZ(s < 0 ? "SocketA" : "SocketB", terminals, 0.009f, MachineFront - 0.004f, MachineFront + 0.002f, new Vector2(s * TerminalX, BaseTop + 0.012f), m.Dark);
        }
        BuildBrushes(b, machine, m, "CommutatorBrushes", CommutatorZ, CommutatorZ);
        GameObject slipBrushes = BuildBrushes(b, machine, m, "SlipRingBrushes", SlipZ2, SlipZ1);
        slipBrushes.SetActive(false);

        // the brake: a band round the flywheel, its lever to the right, the weight on a string (scaled with the load)
        Transform brake = NoirBuild.Empty("Brake", machine, Vector3.zero);
        float zc = (FlywheelZ0 + FlywheelZ1) / 2, leverY = AxisHeight + FlywheelRadius + 0.009f;
        Transform band = NoirBuild.AddMesh(NoirBuild.Empty("Band", brake, new Vector3(0f, AxisHeight, 0f)),
            b.StoreMesh(NoirBuild.Tube(FlywheelRadius + 0.0005f, FlywheelRadius + 0.0035f, FlywheelZ0 + 0.003f, FlywheelZ1 - 0.003f, 128, true), "BrakeBand"), m.Dark);
        band.localRotation = Quaternion.Euler(90f, 0f, 0f);
        NoirBuild.Box("Shoe", brake, new Vector3(0f, AxisHeight + FlywheelRadius + 0.004f, zc), new Vector3(0.036f, 0.008f, 0.02f), m.Iron);
        NoirBuild.Box("Lever", brake, new Vector3((BrakeLever - 0.02f) / 2 + 0.006f, leverY, zc), new Vector3(BrakeLever + 0.032f, 0.007f, 0.012f), m.Iron);
        const float weightTop = 0.095f;
        b.CylinderY("String", brake, 0.0012f, weightTop, leverY, new Vector2(BrakeLever, zc), m.Black);
        Transform weight = NoirBuild.Empty("Weight", brake, new Vector3(BrakeLever, weightTop, zc));
        b.CylinderY("Mass", weight, 0.026f, -0.07f, 0f, m.Steel);
        brake.gameObject.SetActive(false);

        // the drive motor behind on the right, with a fan in front (it shows it turning) and the belt to the pulley
        Transform drive = NoirBuild.Empty("Drive", machine, new Vector3(DriveAxis.x, DriveAxis.y, 0f));
        float bodyBottom = -DriveDiameter / 2;
        NoirBuild.Box("Foot", drive, new Vector3(0f, (BaseTop - DriveAxis.y + bodyBottom) / 2 + 0.003f, 0.046f),
            new Vector3(0.06f, bodyBottom - (BaseTop - DriveAxis.y) + 0.006f, 0.07f), m.Iron);
        b.CylinderZ("Body", drive, DriveDiameter, 0f, 0.092f, Vector2.zero, m.Dark);
        b.CylinderZ("CapFront", drive, DriveDiameter + 0.004f, -0.006f, 0.004f, Vector2.zero, m.Iron);
        b.CylinderZ("CapBack", drive, DriveDiameter + 0.004f, 0.088f, 0.096f, Vector2.zero, m.Iron);
        NoirBuild.Box("TerminalBox", drive, new Vector3(0f, DriveDiameter / 2 + 0.01f, 0.046f), new Vector3(0.03f, 0.02f, 0.03f), m.Black);
        Transform driveRotor = NoirBuild.Empty("DriveRotor", drive, Vector3.zero);
        b.CylinderZ("Shaft", driveRotor, 0.006f, -0.018f, PulleyZ1 + 0.003f, Vector2.zero, m.Steel);
        b.CylinderZ("Pulley", driveRotor, 2 * PulleyRadius / DriveRatio, PulleyZ0, PulleyZ1, Vector2.zero, m.Dark);
        b.CylinderZ("FanHub", driveRotor, 0.014f, -0.018f, -0.01f, Vector2.zero, m.Iron);
        for (int i = 0; i < 3; i++) {
            Transform blade = NoirBuild.Empty($"Blade{i}", driveRotor, Vector3.zero);
            blade.localRotation = Quaternion.AngleAxis(i * 120f, Vector3.forward);
            NoirBuild.Box("Vane", blade, new Vector3(0.017f, 0f, -0.014f), new Vector3(0.022f, 0.009f, 0.002f), m.Iron).localRotation = Quaternion.Euler(25f, 0f, 0f);
        }
        drive.gameObject.SetActive(false);
        Transform belt = NoirBuild.AddMesh(NoirBuild.Empty("Belt", machine, Vector3.zero), b.StoreMesh(NoirBuild.Belt(new Vector2(0f, AxisHeight), PulleyRadius + 0.0015f,
            DriveAxis, PulleyRadius / DriveRatio + 0.0015f, (PulleyZ0 + PulleyZ1) / 2, 0.011f, 0.003f), "Belt"), m.Black);
        belt.gameObject.SetActive(false);

        // the machine's cables to the meter box: A (left) into the motor's sense, B back
        Transform machineCables = NoirBuild.Empty("MachineCables", cables, Vector3.zero);
        var front = Vector3.back;
        Vector3 boxFront = meters.TransformDirection(Vector3.back);
        Vector3 socketA = new Vector3(-TerminalX, BaseTop + 0.012f, MachineFront - 0.004f), socketB = new Vector3(TerminalX, BaseTop + 0.012f, MachineFront - 0.004f);
        Cable(b, machineCables, "CableA", meters.Find("SocketA").position, boxFront, boxFront, socketA, front, front, 0.012f, m.Black, MotorPath.Kind.Machine, false, null);
        Cable(b, machineCables, "CableB", socketB, front, front, meters.Find("SocketB").position, boxFront, boxFront, 0.012f, m.Black, MotorPath.Kind.Machine, false, null);
    }

    // a pair of brushes with holders on posts at the commutator's (or the rings') sides; the copper leads from the
    // terminal blocks to the posts' feet, and the current's paths: A up the left post into the brush, the right one down to B
    private static GameObject BuildBrushes(NoirBuild b, Transform machine, Palette m, string name, float zLeft, float zRight) {
        Transform set = NoirBuild.Empty(name, machine, Vector3.zero);
        foreach ((float s, float z) in new[] { (-1f, zLeft), (1f, zRight) }) {
            string side = s < 0 ? "Left" : "Right";
            NoirBuild.Box("Brush" + side, set, new Vector3(s * (CommutatorRadius + 0.0065f), AxisHeight, z), new Vector3(0.013f, 0.007f, 0.007f), m.Iron);
            NoirBuild.Box("Holder" + side, set, new Vector3(s * (BrushX - 0.002f), AxisHeight, z), new Vector3(0.012f, 0.012f, 0.012f), m.Dark);
            b.CylinderY("Post" + side, set, 0.007f, BaseTop, AxisHeight - 0.006f, new Vector2(s * BrushX, z), m.Dark);
            b.CylinderY("PostFoot" + side, set, 0.016f, BaseTop, BaseTop + 0.004f, new Vector2(s * BrushX, z), m.Iron);
            // the lead along the base, from the terminal block to the post's foot
            var block = new Vector3(s * TerminalX, BaseTop + 0.0015f, MachineFront + 0.02f);
            var foot = new Vector3(s * BrushX, BaseTop + 0.0015f, z - 0.008f);
            List<Vector3> lead = NoirBuild.Bezier(block, block + new Vector3(0f, 0f, 0.012f), foot + new Vector3(0f, 0f, -0.012f), foot, 12);
            Transform wire = NoirBuild.AddMesh(NoirBuild.Empty("Lead" + side, set, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(lead, 0.0012f, 6), name + "Lead" + side), m.Copper);
            var path = new List<Vector3>(lead) { new Vector3(s * BrushX, AxisHeight - 0.006f, z), new Vector3(s * (CommutatorRadius + 0.003f), AxisHeight, z) };
            if (s > 0) path.Reverse();
            Path(wire.gameObject, MotorPath.Kind.Machine, path, 0.004f);
        }
        return set.gameObject;
    }

    // the coil's centre line in the armature's frame: side 1 at +y along +z (the positive current), the end turn behind
    // round the shaft's right, side 2 back along −z at −y, the front end turn round its left
    private static List<Vector3> CoilLoop() {
        var points = new List<Vector3>();
        const int straight = 8, bend = 16;
        for (int i = 0; i <= straight; i++) points.Add(new Vector3(0f, CoilSide, Mathf.Lerp(-CoreHalf, CoreHalf, (float)i / straight)));
        for (int i = 1; i <= bend; i++) {
            float t = Mathf.PI * i / bend;
            points.Add(new Vector3(0.02f * Mathf.Sin(t), CoilSide * Mathf.Cos(t), CoreHalf + 0.010f * Mathf.Sin(t)));
        }
        for (int i = 1; i <= straight; i++) points.Add(new Vector3(0f, -CoilSide, Mathf.Lerp(CoreHalf, -CoreHalf, (float)i / straight)));
        for (int i = 1; i <= bend; i++) {
            float t = Mathf.PI * i / bend;
            points.Add(new Vector3(-0.02f * Mathf.Sin(t), -CoilSide * Mathf.Cos(t), -CoreHalf - 0.010f * Mathf.Sin(t)));
        }
        return points;
    }


    // ---- the swing ----

    private static void BuildSwing(NoirBuild b, Transform lab, MotorController controller, Palette m, Transform meters, Transform cables) {
        Transform swing = NoirBuild.Empty("Swing", lab, Vector3.zero);
        float lead = (float)new SwingParameters().LeadLength;
        NoirBuild.Box("Base", swing, new Vector3(0.025f, BaseTop / 2, 0f), new Vector3(0.27f, BaseTop, -2 * SwingFront), m.Black);

        // the horseshoe magnet on its side, opening towards −x: soft-iron pole plates 10 cm deep, the upper leg set back
        // (so the swing can go in), the lower leg lying on a block
        Transform magnet = NoirBuild.Empty("Magnet", swing, Vector3.zero);
        NoirBuild.Box("PlateUpper", magnet, new Vector3(0f, GapY + 0.023f, 0f), new Vector3(0.10f, 0.014f, 0.05f), m.Dark);
        NoirBuild.Box("PlateLower", magnet, new Vector3(0f, GapY - 0.023f, 0f), new Vector3(0.10f, 0.014f, 0.05f), m.Dark);
        NoirBuild.Box("LegUpper", magnet, new Vector3(0.082f, GapY + 0.043f, 0f), new Vector3(0.084f, 0.026f, 0.05f), m.RedPaint);
        NoirBuild.Box("LegLower", magnet, new Vector3(0.037f, GapY - 0.043f, 0f), new Vector3(0.174f, 0.026f, 0.05f), m.GreyPaint);
        NoirBuild.Box("YokeUpper", magnet, new Vector3(0.111f, GapY + 0.015f, 0f), new Vector3(0.026f, 0.030f, 0.05f), m.RedPaint);
        NoirBuild.Box("YokeLower", magnet, new Vector3(0.111f, GapY - 0.015f, 0f), new Vector3(0.026f, 0.030f, 0.05f), m.GreyPaint);
        NoirBuild.Box("Block", magnet, new Vector3(0.037f, (BaseTop + GapY - 0.056f) / 2, 0f), new Vector3(0.16f, GapY - 0.056f - BaseTop, 0.04f), m.Iron);

        // two metal posts (they carry the current) joined by an insulating bar; short arms to the clamps of the leads
        foreach (float s in new[] { -1f, 1f }) {
            string side = s < 0 ? "Front" : "Back";
            b.CylinderY("PostFoot" + side, swing, 0.03f, BaseTop, BaseTop + 0.006f, new Vector2(0f, s * PostZ), m.Iron);
            b.CylinderY("Post" + side, swing, 0.011f, BaseTop, PivotY + 0.018f, new Vector2(0f, s * PostZ), m.Dark);
            b.CylinderZ("Arm" + side, swing, 0.006f, Mathf.Min(s * LeadZ, s * PostZ), Mathf.Max(s * LeadZ, s * PostZ), new Vector2(0f, PivotY + 0.004f), m.Dark);
            b.CylinderY("Clamp" + side, swing, 0.009f, PivotY - 0.003f, PivotY + 0.008f, new Vector2(0f, s * LeadZ), m.Dark);
        }
        b.CylinderZ("Crossbar", swing, 0.012f, -PostZ - 0.01f, PostZ + 0.01f, new Vector2(0f, PivotY + 0.024f), m.Black);

        // the pendulum: two copper leads and the rod, turning about z at the pivot
        Transform pendulum = NoirBuild.Empty("Pendulum", swing, new Vector3(0f, PivotY, 0f));
        foreach (float s in new[] { -1f, 1f }) b.CylinderY(s < 0 ? "LeadFront" : "LeadBack", pendulum, 0.0016f, -lead, 0f, new Vector2(0f, s * LeadZ), m.Copper);
        b.CylinderZ("Rod", pendulum, 0.004f, -RodHalf, RodHalf, new Vector2(0f, -lead), m.Copper);
        Transform pendulumPath = NoirBuild.Empty("CurrentPath", pendulum, Vector3.zero);
        Path(pendulumPath.gameObject, MotorPath.Kind.Swing, new List<Vector3> {
            new Vector3(0f, 0f, -LeadZ), new Vector3(0f, -lead, -LeadZ), new Vector3(0f, -lead, LeadZ), new Vector3(0f, 0f, LeadZ) }, 0.004f);

        // terminal blocks at the base's front, copper leads to the posts' feet (the back one round the magnet's left)
        float blockZ = SwingFront + 0.011f;
        var blockA = new Vector3(-0.06f, BaseTop, blockZ);
        var blockB = new Vector3(-0.09f, BaseTop, blockZ);
        foreach ((string name, Vector3 at) in new[] { ("A", blockA), ("B", blockB) }) {
            NoirBuild.Box("Block" + name, swing, at + new Vector3(0f, 0.01f, 0f), new Vector3(0.02f, 0.02f, 0.018f), m.Iron);
            b.CylinderZ("Socket" + name, swing, 0.009f, SwingFront - 0.004f, SwingFront + 0.002f, new Vector2(at.x, BaseTop + 0.012f), m.Dark);
        }
        float y = BaseTop + 0.0015f;
        List<Vector3> leadA = NoirBuild.Bezier(new Vector3(blockA.x, y, blockZ + 0.009f), new Vector3(blockA.x, y, blockZ + 0.03f),
            new Vector3(-0.02f, y, -PostZ - 0.01f), new Vector3(-0.008f, y, -PostZ), 12);
        List<Vector3> leadB = NoirBuild.Join(
            NoirBuild.Bezier(new Vector3(-0.008f, y, PostZ), new Vector3(-0.05f, y, PostZ), new Vector3(-0.08f, y, PostZ - 0.01f), new Vector3(-0.08f, y, PostZ - 0.05f), 10),
            NoirBuild.Bezier(new Vector3(-0.08f, y, PostZ - 0.05f), new Vector3(-0.08f, y, 0f), new Vector3(blockB.x, y, blockZ + 0.05f), new Vector3(blockB.x, y, blockZ + 0.009f), 16));
        Transform wireA = NoirBuild.AddMesh(NoirBuild.Empty("LeadA", swing, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(leadA, 0.0012f, 6), "SwingLeadA"), m.Copper);
        Transform wireB = NoirBuild.AddMesh(NoirBuild.Empty("LeadB", swing, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(leadB, 0.0012f, 6), "SwingLeadB"), m.Copper);
        Path(wireA.gameObject, MotorPath.Kind.Swing, leadA, 0.004f);
        Path(wireB.gameObject, MotorPath.Kind.Swing, leadB, 0.004f);
        // the current up the front post and along its arm, back the same way at the back
        Path(NoirBuild.Empty("PostPathFront", swing, Vector3.zero).gameObject, MotorPath.Kind.Swing, new List<Vector3> {
            new Vector3(0f, BaseTop + 0.006f, -PostZ), new Vector3(0f, PivotY + 0.004f, -PostZ), new Vector3(0f, PivotY + 0.004f, -LeadZ), new Vector3(0f, PivotY, -LeadZ) }, 0.007f);
        Path(NoirBuild.Empty("PostPathBack", swing, Vector3.zero).gameObject, MotorPath.Kind.Swing, new List<Vector3> {
            new Vector3(0f, PivotY, LeadZ), new Vector3(0f, PivotY + 0.004f, LeadZ), new Vector3(0f, PivotY + 0.004f, PostZ), new Vector3(0f, BaseTop + 0.006f, PostZ) }, 0.007f);
        swing.gameObject.SetActive(false);

        Transform swingCables = NoirBuild.Empty("SwingCables", cables, Vector3.zero);
        var front = Vector3.back;
        Vector3 boxFront = meters.TransformDirection(Vector3.back);
        var socketA = new Vector3(blockA.x, BaseTop + 0.012f, SwingFront - 0.004f);
        var socketB = new Vector3(blockB.x, BaseTop + 0.012f, SwingFront - 0.004f);
        Cable(b, swingCables, "CableA", meters.Find("SocketA").position, boxFront, boxFront, socketA, front, front, 0.015f, m.Black, MotorPath.Kind.Swing, false, null);
        Cable(b, swingCables, "CableB", socketB, front, front, meters.Find("SocketB").position, boxFront, boxFront, 0.03f, m.Black, MotorPath.Kind.Swing, false, null);
        swingCables.gameObject.SetActive(false);
    }


    // ---- the instruments ----

    // the twin meter box in front on the right: the ammeter (I) and the voltmeter (U), both with the zero in the middle;
    // sockets below: the lamp's (left), the apparatus' (middle), the source's (right); the scope's outputs on its left side
    private static Transform BuildMeters(NoirBuild b, Transform lab, MotorController controller, Palette m) {
        Material faceMaterial = b.Unlit("MotorDialFace", new Color(0.012f, 0.012f, 0.013f), false);
        Material tickMaterial = b.Unlit("MotorDialTicks", new Color(0.55f, 0.56f, 0.58f), true);
        Material needleMaterial = b.Unlit("MotorNeedle", new Color(0.72f, 0.72f, 0.72f), true);
        Material text = TMP_Settings.defaultFontAsset.material;

        Transform root = NoirBuild.Empty("Meters", lab, MeterPosition);
        root.rotation = FacingCamera(MeterPosition);
        float centreY = Feet + MeterHeight / 2, front = -MeterDepth / 2;
        NoirBuild.Box("Case", root, new Vector3(0f, centreY, 0f), new Vector3(MeterWidth, MeterHeight, MeterDepth), m.Black);
        NoirBuild.Box("Front", root, new Vector3(0f, centreY, front - 0.001f), new Vector3(MeterWidth - 0.006f, MeterHeight - 0.006f, 0.002f), m.Dark);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", root, 0.014f, 0f, Feet, new Vector2(x * (MeterWidth / 2 - 0.02f), z * (MeterDepth / 2 - 0.015f)), m.Black);
        }

        Mesh ticks = b.StoreMesh(MeterTicks(), "MeterTicks");
        foreach ((string name, MotorMeter.Quantity quantity, string symbol, float x) in new[] {
                     ("DialCurrent", MotorMeter.Quantity.Current, "I", -0.058f), ("DialVoltage", MotorMeter.Quantity.Voltage, "U", 0.058f) }) {
            Transform dial = NoirBuild.Empty(name, root, new Vector3(x, Feet + 0.073f, front - 0.0025f));
            NoirBuild.Box("Face", dial, new Vector3(0f, 0f, 0.00025f), new Vector3(FaceWidth, FaceHeight, 0.0005f), faceMaterial)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            NoirBuild.Box("FrameTop", dial, new Vector3(0f, FaceHeight / 2 + 0.0015f, -0.001f), new Vector3(FaceWidth + 0.006f, 0.003f, 0.004f), m.Dark);
            NoirBuild.Box("FrameBottom", dial, new Vector3(0f, -FaceHeight / 2 - 0.0015f, -0.001f), new Vector3(FaceWidth + 0.006f, 0.003f, 0.004f), m.Dark);
            NoirBuild.Box("FrameLeft", dial, new Vector3(-FaceWidth / 2 - 0.0015f, 0f, -0.001f), new Vector3(0.003f, FaceHeight, 0.004f), m.Dark);
            NoirBuild.Box("FrameRight", dial, new Vector3(FaceWidth / 2 + 0.0015f, 0f, -0.001f), new Vector3(0.003f, FaceHeight, 0.004f), m.Dark);
            Transform tickObject = NoirBuild.AddMesh(NoirBuild.Empty("Ticks", dial, new Vector3(0f, NeedlePivot, -0.0003f)), ticks, tickMaterial);
            tickObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var numbers = new List<Object>();
            for (int i = 0; i < 5; i++) {
                float a = (i - 2) * 25f * Mathf.Deg2Rad;
                Transform holder = NoirBuild.Empty($"Number{i}", dial, new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * (ScaleRadius + 0.0075f) + new Vector3(0f, NeedlePivot, -0.0005f));
                TextMeshPro number = NoirEditor.Label(holder, "Number", (i - 2).ToString(), Pale, text);
                number.fontSize = 0.026f;
                number.rectTransform.sizeDelta = new Vector2(0.02f, 0.008f);
                numbers.Add(number);
            }
            Transform unitHolder = NoirBuild.Empty("UnitHolder", dial, new Vector3(0f, NeedlePivot + 0.026f, -0.0005f));
            TextMeshPro unit = NoirEditor.Label(unitHolder, "Unit", "A", new Color(0.8f, 0.82f, 0.84f), text);
            unit.fontSize = 0.034f;
            unit.rectTransform.sizeDelta = new Vector2(0.03f, 0.01f);
            Transform symbolHolder = NoirBuild.Empty("SymbolHolder", dial, new Vector3(-FaceWidth / 2 + 0.008f, -FaceHeight / 2 + 0.007f, -0.0005f));
            TextMeshPro letter = NoirEditor.Label(symbolHolder, "Symbol", $"<i>{symbol}</i>", quantity == MotorMeter.Quantity.Current ? Copper : new Color(0.85f, 0.88f, 0.9f), text);
            letter.fontSize = 0.04f;
            letter.rectTransform.sizeDelta = new Vector2(0.012f, 0.01f);
            Transform needle = NoirBuild.Empty("Needle", dial, new Vector3(0f, NeedlePivot, -0.0012f));
            NoirBuild.Box("Pointer", needle, new Vector3(0f, 0.5f * (ScaleRadius + 0.002f), 0f), new Vector3(0.0009f, ScaleRadius + 0.002f, 0.0004f), needleMaterial)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            b.CylinderZ("Hub", needle, 0.005f, -0.0018f, 0f, Vector2.zero, m.Dark);
            NoirBuild.Box("PivotCover", dial, new Vector3(0f, NeedlePivot - 0.004f, -0.0015f), new Vector3(0.03f, 0.008f, 0.002f), m.Black);
            var meter = dial.gameObject.AddComponent<MotorMeter>();
            NoirBuild.Set(meter, ("controller", controller), ("needle", needle), ("unitLabel", unit));
            NoirBuild.SetArray(meter, "numbers", numbers.ToArray());
            var so = new SerializedObject(meter);
            so.FindProperty("quantity").enumValueIndex = (int)quantity;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // the sockets, with their names above
        float socketY = Feet + 0.016f;
        foreach ((string name, float x) in new[] { ("SocketLampOne", -0.10f), ("SocketLampTwo", -0.08f), ("SocketA", -0.01f), ("SocketB", 0.01f),
                                                   ("SocketSourcePlus", 0.08f), ("SocketSourceMinus", 0.10f) }) {
            b.CylinderZ(name + "Ring", root, 0.011f, front - 0.005f, front, new Vector2(x, socketY), m.Dark);
            NoirBuild.Empty(name, root, new Vector3(x, socketY, front - 0.005f));
        }
        foreach ((string name, string caption, float x) in new[] { ("CaptionLamp", "LAMPE", -0.09f), ("CaptionDevice", "GERÄT", 0f), ("CaptionSource", "QUELLE", 0.09f) }) {
            Transform holder = NoirBuild.Empty(name + "Holder", root, new Vector3(x, Feet + 0.031f, front - 0.0025f));
            TextMeshPro t = NoirEditor.Label(holder, name, caption, Pale, text);
            t.fontSize = 0.02f;
            t.characterSpacing = 6f;
            t.rectTransform.sizeDelta = new Vector2(0.05f, 0.008f);
        }
        foreach (float z in new[] { -0.015f, 0.015f }) {
            b.CylinderX("ScopeOutput", root, 0.01f, -MeterWidth / 2 - 0.006f, -MeterWidth / 2, new Vector2(Feet + 0.03f, z), m.Dark);
        }

        // the copper bridge across the source's sockets (the swing shorted)
        Vector3 p0 = new Vector3(0.08f, socketY, front - 0.005f), p1 = new Vector3(0.10f, socketY, front - 0.005f);
        List<Vector3> bridgePath = NoirBuild.Bezier(p0, p0 + new Vector3(0f, 0f, -0.016f), p1 + new Vector3(0f, 0f, -0.016f), p1, 16);
        Material copper = AssetDatabase.LoadAssetAtPath<Material>($"{b.MaterialFolder}/MotorCopper.mat");
        Transform bridge = NoirBuild.AddMesh(NoirBuild.Empty("ShortBridge", root, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(bridgePath, 0.0018f, 8), "ShortBridge"), copper);
        bridge.gameObject.SetActive(false);
        return root;
    }

    // the power supply behind on the right: its set value in a window, a knob, the output's lamp, the sockets + and −
    private static Transform BuildSupply(NoirBuild b, Transform lab, MotorController controller, Palette m) {
        Material text = TMP_Settings.defaultFontAsset.material;
        Material window = b.Unlit("MotorWindow", new Color(0.01f, 0.01f, 0.011f), false);
        Material lampOn = b.Unlit("MotorIndicatorOn", new Color(3f, 0.25f, 0.3f), false);
        Material lampOff = b.Unlit("MotorIndicatorOff", new Color(0.09f, 0.015f, 0.018f), false);
        Transform root = NoirBuild.Empty("Supply", lab, SupplyPosition);
        root.rotation = FacingCamera(SupplyPosition);
        float centreY = Feet + SupplyHeight / 2, front = -SupplyDepth / 2;
        NoirBuild.Box("Case", root, new Vector3(0f, centreY, 0f), new Vector3(SupplyWidth, SupplyHeight, SupplyDepth), m.Black);
        NoirBuild.Box("Front", root, new Vector3(0f, centreY, front - 0.001f), new Vector3(SupplyWidth - 0.006f, SupplyHeight - 0.006f, 0.002f), m.Dark);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", root, 0.014f, 0f, Feet, new Vector2(x * (SupplyWidth / 2 - 0.02f), z * (SupplyDepth / 2 - 0.02f)), m.Black);
        }
        NoirBuild.Box("Window", root, new Vector3(-0.03f, Feet + 0.068f, front - 0.0025f), new Vector3(0.08f, 0.026f, 0.001f), window)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform readoutHolder = NoirBuild.Empty("ReadoutHolder", root, new Vector3(-0.03f, Feet + 0.068f, front - 0.0035f));
        TextMeshPro readout = NoirEditor.Label(readoutHolder, "Readout", "12,0 V", new Color(0.85f, 0.86f, 0.88f), text);
        readout.fontSize = 0.07f;
        readout.rectTransform.sizeDelta = new Vector2(0.075f, 0.02f);
        Transform knob = NoirBuild.Empty("Knob", root, new Vector3(0.05f, Feet + 0.068f, 0f));
        b.CylinderZ("Cap", knob, 0.022f, front - 0.016f, front - 0.004f, Vector2.zero, m.Dark);
        b.CylinderZ("Skirt", knob, 0.028f, front - 0.006f, front - 0.002f, Vector2.zero, m.Dark);
        Transform indicator = b.CylinderZ("Indicator", root, 0.007f, front - 0.004f, front - 0.001f, new Vector2(0.05f, Feet + 0.025f), lampOff);
        indicator.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        foreach ((string name, string sign, float x) in new[] { ("SocketPlus", "+", -0.05f), ("SocketMinus", "−", -0.01f) }) {
            b.CylinderZ(name + "Ring", root, 0.011f, front - 0.005f, front, new Vector2(x, Feet + 0.022f), m.Dark);
            NoirBuild.Empty(name, root, new Vector3(x, Feet + 0.022f, front - 0.005f));
            Transform holder = NoirBuild.Empty(name + "SignHolder", root, new Vector3(x + 0.014f, Feet + 0.022f, front - 0.0025f));
            TextMeshPro t = NoirEditor.Label(holder, "Sign", sign, Pale, text);
            t.fontSize = 0.04f;
            t.rectTransform.sizeDelta = new Vector2(0.01f, 0.01f);
        }
        var display = root.gameObject.AddComponent<MotorSupplyDisplay>();
        NoirBuild.Set(display, ("controller", controller), ("readout", readout), ("indicator", indicator.GetComponent<Renderer>()),
            ("indicatorOn", lampOn), ("indicatorOff", lampOff));
        return root;
    }

    // the oscilloscope on the left (the Verbrennungsmotor's, in y–t mode): U white, I copper; its inputs from the meter box
    private static Transform BuildScope(NoirBuild b, Transform lab, MotorController controller, Palette m) {
        Transform scope = NoirBuild.Empty("Scope", lab, ScopePosition);
        scope.rotation = FacingCamera(ScopePosition);
        Material text = TMP_Settings.defaultFontAsset.material;
        NoirBuild.Box("Case", scope, new Vector3(0f, ScopeFeet + ScopeHeight / 2, 0f), new Vector3(ScopeWidth, ScopeHeight, ScopeDepth), m.Black);
        NoirBuild.Box("Front", scope, new Vector3(0f, ScopeFeet + ScopeHeight / 2, -ScopeDepth / 2 - 0.002f),
            new Vector3(ScopeWidth - 0.006f, ScopeHeight - 0.006f, 0.004f), m.Dark);
        NoirBuild.Box("Handle", scope, new Vector3(0f, ScopeFeet + ScopeHeight + 0.006f, 0f), new Vector3(ScopeWidth * 0.6f, 0.006f, 0.02f), m.Black);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", scope, 0.016f, 0f, ScopeFeet, new Vector2(x * (ScopeWidth / 2 - 0.02f), z * (ScopeDepth / 2 - 0.02f)), m.Black);
        }
        NoirBuild.Box("ScreenFrame", scope, ScreenCentre + new Vector3(0f, 0f, 0.001f), new Vector3(ScreenWidth + 0.012f, ScreenHeight + 0.012f, 0.001f), m.Black);
        Transform screen = NoirBuild.Empty("Screen", scope, ScreenCentre);
        NoirBuild.Box("Face", screen, new Vector3(0f, 0f, 0.0003f), new Vector3(ScreenWidth, ScreenHeight, 0.0006f), b.Unlit("MotorScreen", new Color(0.012f, 0.012f, 0.013f), false))
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform grid = NoirBuild.Empty("Graticule", screen, new Vector3(0f, 0f, 0.0005f));
        grid.gameObject.AddComponent<MeshFilter>();
        var gridRenderer = grid.gameObject.AddComponent<MeshRenderer>();
        gridRenderer.sharedMaterial = b.Unlit("MotorGraticule", new Color(0.13f, 0.135f, 0.14f), true);
        gridRenderer.shadowCastingMode = ShadowCastingMode.Off;
        screen.gameObject.AddComponent<MeshFilter>();
        var phosphor = screen.gameObject.AddComponent<MeshRenderer>();
        phosphor.sharedMaterial = b.VertexAdditive("MotorPhosphor", Color.white, null);
        phosphor.shadowCastingMode = ShadowCastingMode.Off;
        phosphor.receiveShadows = false;
        TextMeshPro ScreenText(string name, Vector3 at, TextAlignmentOptions align, Color color) {
            Transform holder = NoirBuild.Empty(name + "Holder", screen, at);
            TextMeshPro t = NoirEditor.Label(holder, name, "", color, text);
            t.fontSize = 0.04f;
            t.characterSpacing = 4f;
            t.alignment = align;
            t.rectTransform.sizeDelta = new Vector2(ScreenWidth * 0.5f, 0.012f);
            return t;
        }
        TextMeshPro voltageLabel = ScreenText("VoltageScale", new Vector3(-ScreenWidth / 4 + 0.004f, ScreenHeight / 2 - 0.007f, -0.001f), TextAlignmentOptions.Left, new Color(0.85f, 0.88f, 0.9f));
        TextMeshPro currentLabel = ScreenText("CurrentScale", new Vector3(ScreenWidth / 4 - 0.004f, ScreenHeight / 2 - 0.007f, -0.001f), TextAlignmentOptions.Right, Copper);
        TextMeshPro timeLabel = ScreenText("TimeScale", new Vector3(ScreenWidth / 4 - 0.004f, -ScreenHeight / 2 + 0.007f, -0.001f), TextAlignmentOptions.Right, Pale);
        var oscilloscope = screen.gameObject.AddComponent<MotorScope>();
        NoirBuild.Set(oscilloscope, ("controller", controller), ("voltageLabel", voltageLabel), ("currentLabel", currentLabel), ("timeLabel", timeLabel),
            ("graticule", grid.GetComponent<MeshFilter>()));
        NoirBuild.SetFloats(oscilloscope, ("width", ScreenWidth), ("height", ScreenHeight));

        Material dark = m.Dark;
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

    // the lamp in front on the left (12 V, 6 W): a clear bulb on a socket, its filament glowing (MotorLamp), a toggle
    // switch on the base (the controller turns its lever), two sockets
    private static (Transform, Transform) BuildLamp(NoirBuild b, Transform lab, MotorController controller, Palette m) {
        Transform root = NoirBuild.Empty("Lamp", lab, LampPosition);
        root.rotation = FacingCamera(LampPosition);
        Material glass = b.Transparent("MotorBulb", new Color(0.55f, 0.58f, 0.6f, 0.06f), 0.95f, true);
        Material filamentMaterial = b.Unlit("MotorFilament", new Color(0.08f, 0.08f, 0.085f), true);
        NoirBuild.Box("Base", root, new Vector3(0f, 0.0125f, 0f), new Vector3(0.11f, 0.025f, 0.07f), m.Black);
        b.CylinderY("Socket", root, 0.028f, 0.025f, 0.058f, m.Dark);
        b.CylinderY("Thread", root, 0.022f, 0.058f, 0.068f, m.Steel);
        Transform bulb = NoirBuild.Primitive(PrimitiveType.Sphere, "Bulb", root, glass);
        bulb.localPosition = new Vector3(0f, 0.092f, 0f);
        bulb.localScale = new Vector3(0.05f, 0.054f, 0.05f);
        bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        foreach (float s in new[] { -1f, 1f }) b.CylinderY("Support", root, 0.0007f, 0.066f, 0.092f, new Vector2(s * 0.006f, 0f), m.Steel);
        Transform filament = b.CylinderX("Filament", root, 0.0018f, -0.0065f, 0.0065f, new Vector2(0.092f, 0f), filamentMaterial);
        filament.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform glow = NoirBuild.Empty("Glow", root, new Vector3(0f, 0.092f, 0f));
        Light light = glow.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 0.6f;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        light.enabled = false;
        // the switch: a plate and a lever on the base's front
        NoirBuild.Box("SwitchPlate", root, new Vector3(0.025f, 0.0125f, -0.0355f), new Vector3(0.016f, 0.016f, 0.002f), m.Dark);
        Transform lever = NoirBuild.Empty("SwitchLever", root, new Vector3(0.025f, 0.0125f, -0.037f));
        NoirBuild.Box("Bat", lever, new Vector3(0f, 0.005f, -0.002f), new Vector3(0.003f, 0.011f, 0.003f), m.Steel);
        foreach ((string name, float x) in new[] { ("SocketOne", -0.04f), ("SocketTwo", -0.018f) }) {
            b.CylinderZ(name + "Ring", root, 0.01f, -0.04f, -0.035f, new Vector2(x, 0.0125f), m.Dark);
            NoirBuild.Empty(name, root, new Vector3(x, 0.0125f, -0.04f));
        }
        var lamp = root.gameObject.AddComponent<MotorLamp>();
        NoirBuild.Set(lamp, ("controller", controller), ("filament", filament.GetComponent<Renderer>()), ("glowLight", light));
        root.gameObject.SetActive(false);
        return (root, lever);
    }

    // sparks thrown off at the brushes, with a short warm flash
    private static void BuildSparks(NoirBuild b, Transform machine, MotorController controller, Transform rotor) {
        Transform sparks = NoirBuild.Empty("Sparks", machine, Vector3.zero);
        var system = sparks.gameObject.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = 0.12f;
        main.startSpeed = 0f;
        main.startSize = 0.002f;
        main.maxParticles = 400;
        main.gravityModifier = 0.4f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.3f), 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var renderer = sparks.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = b.VertexAdditive("MotorSpark", new Color(1.6f, 1.6f, 1.6f), b.DotTexture("MotorDot"));
        Transform flashObject = NoirBuild.Empty("Flash", sparks, new Vector3(0f, AxisHeight, CommutatorZ));
        Light flash = flashObject.gameObject.AddComponent<Light>();
        flash.type = LightType.Point;
        flash.range = 0.15f;
        flash.color = new Color(1f, 0.85f, 0.7f);
        flash.intensity = 0f;
        flash.shadows = LightShadows.None;
        flash.enabled = false;
        var spark = sparks.gameObject.AddComponent<MotorSpark>();
        NoirBuild.Set(spark, ("controller", controller), ("rotor", rotor), ("flash", flash));
        SetVector(spark, "leftContact", new Vector3(-CommutatorRadius, 0f, CommutatorZ));
        SetVector(spark, "rightContact", new Vector3(CommutatorRadius, 0f, CommutatorZ));
    }

    private static void LightAndCamera(Scene scene) {
        Transform target = NoirBuild.NewRoot(scene, "ViewTarget").transform;
        target.position = ViewTarget;
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        var orbit = new SerializedObject(cameraObject.GetComponent<OrbitCamera>());
        orbit.FindProperty("target").objectReferenceValue = target;
        orbit.FindProperty("targetOffset").vector3Value = Vector3.zero;
        orbit.FindProperty("yaw").floatValue = CameraYaw;
        orbit.FindProperty("pitch").floatValue = CameraPitch;
        orbit.FindProperty("distance").floatValue = CameraDistance;
        orbit.FindProperty("minDistance").floatValue = 0.15f;
        orbit.FindProperty("maxDistance").floatValue = 1.8f;
        orbit.FindProperty("minPitch").floatValue = 2f;
        orbit.FindProperty("maxPitch").floatValue = 85f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 10f;

        // the Stirling's soft side spot, wider: it takes in the instruments round the apparatus
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = new Vector3(0f, 0.12f, -0.02f);
        key.type = LightType.Spot;
        key.transform.position = aim + new Vector3(0.3f, 0.45f, -0.1f).normalized * 1.6f;
        key.transform.LookAt(aim);
        key.range = 4f;
        key.spotAngle = 42f;
        key.innerSpotAngle = 18f;
        key.intensity = 9f;                                                     // the Stirling's illuminance at 1.6 m
        key.shadows = LightShadows.Soft;
        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.06f, -1f));
            rimLight.GetComponent<Light>().intensity = 1.6f;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.053f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.55f;

        const float snowScale = 1.2f;
        foreach ((string name, float rate) in new[] { ("Snow", 30f), ("Snow (fast)", 15f) }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow == null) continue;
            snow.gameObject.SetActive(true);
            snow.position = new Vector3(0f, 0.8f * snowScale, 0f);
            snow.localScale = Vector3.one * snowScale;
            var emission = snow.GetComponent<ParticleSystem>().emission;
            emission.rateOverTimeMultiplier = rate;
        }
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform lab = NoirEditor.FindInScene(scene, "Lab");
        MotorController controller = lab != null ? lab.GetComponent<MotorController>() : null;
        if (controller == null) {
            Fail("Run Motor → 1 Build apparatus first (the scene needs the Lab with its controller).");
            return false;
        }
        Transform old = NoirEditor.FindInScene(scene, "Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.NewRoot(scene, "Helpers").transform;
        Transform machine = lab.Find("Machine"), swing = lab.Find("Swing");
        Transform rotor = machine.Find("Rotor"), pendulum = swing.Find("Pendulum");

        // Strom: dots along every conductor (MotorPath), as dense as the ammeter's needle stands
        Transform currentObject = NoirBuild.Empty("Current", helpers, Vector3.zero);
        DrawOnlyParticles(currentObject.gameObject, 4000);
        currentObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = b.VertexAdditive("MotorCurrentDot", new Color(1.6f, 1.6f, 1.6f), b.DotTexture("MotorDot"));
        var dots = currentObject.gameObject.AddComponent<MotorCurrentDots>();
        NoirBuild.Set(dots, ("controller", controller), ("ammeter", lab.Find("Meters/DialCurrent").GetComponent<MotorMeter>()));
        NoirBuild.SetFloats(dots, ("spacing", 0.007f), ("dotSize", 0.0026f));
        NoirBuild.SetArray(dots, "paths", lab.GetComponentsInChildren<MotorPath>(true));
        currentObject.gameObject.SetActive(false);

        // Kräfte and Magnetfeld: the arrows, drawn on top
        Transform forcesObject = NoirBuild.Empty("Forces", helpers, Vector3.zero);
        Material redArrow = LineMaterial(b, "MotorArrowRed", (Color)Red, false, false, true);
        Material fieldArrow = LineMaterial(b, "MotorArrowField", (Color)Yellow * 0.75f, false, false, true);
        VectorArrow3D side1 = Arrow("Side1", forcesObject, redArrow);
        VectorArrow3D side2 = Arrow("Side2", forcesObject, redArrow);
        VectorArrow3D torque = Arrow("Torque", forcesObject, redArrow);
        VectorArrow3D rodForce = Arrow("RodForce", forcesObject, redArrow);
        VectorArrow3D machineField = Arrow("MachineField", forcesObject, fieldArrow);
        VectorArrow3D swingField = Arrow("SwingField", forcesObject, fieldArrow);
        foreach (VectorArrow3D a in new[] { side1, side2, torque, rodForce, machineField, swingField }) a.gameObject.SetActive(false);
        var forces = forcesObject.gameObject.AddComponent<MotorForces>();
        NoirBuild.Set(forces, ("controller", controller), ("rotor", rotor), ("pendulum", pendulum), ("side1", side1), ("side2", side2), ("torque", torque),
            ("rodForce", rodForce), ("machineField", machineField), ("swingField", swingField));
        NoirBuild.SetFloats(forces, ("sideRadius", CoilSide + CoilBundle), ("metresPerNewton", 0.015f), ("metresPerNewtonMetre", 0.15f),
            ("rodMetresPerNewton", 1.2f), ("axisFront", CommutatorZ - 0.02f));
        SetVector(forces, "machineFieldFrom", new Vector3(-0.064f, AxisHeight, -CoreHalf - 0.006f));
        SetVector(forces, "machineFieldTo", new Vector3(0.064f, AxisHeight, -CoreHalf - 0.006f));
        SetVector(forces, "swingFieldTop", new Vector3(-0.034f, GapY + 0.014f, -0.02f));
        SetVector(forces, "swingFieldBottom", new Vector3(-0.034f, GapY - 0.014f, -0.02f));

        Material labelMaterial = NoirEditor.LabelOverlayMaterial(Folder + "/Materials/MotorLabel.mat", Color.clear);
        Transform forceLabels = NoirBuild.Empty("ForceLabels", helpers, Vector3.zero);
        string F = NoirEditor.VectorSymbol("F", 0.78f);
        VectorLabelFor(forceLabels, "LabelSide1", F, Red, labelMaterial, side1, 0.012f);
        VectorLabelFor(forceLabels, "LabelSide2", F, Red, labelMaterial, side2, 0.012f);
        VectorLabelFor(forceLabels, "LabelTorque", NoirEditor.VectorSymbol("D", 0.78f), Red, labelMaterial, torque, 0.014f);
        VectorLabelFor(forceLabels, "LabelRod", F, Red, labelMaterial, rodForce, 0.012f);
        forceLabels.gameObject.SetActive(false);
        Transform fieldLabels = NoirBuild.Empty("FieldLabels", helpers, Vector3.zero);
        string B = NoirEditor.VectorSymbol("B", 0.78f);
        VectorLabelFor(fieldLabels, "LabelMachineField", B, Yellow, labelMaterial, machineField, 0.012f);
        VectorLabelFor(fieldLabels, "LabelSwingField", B, Yellow, labelMaterial, swingField, 0.01f, 0.012f);
        fieldLabels.gameObject.SetActive(false);

        // Magnetfeld: the field lines, faint yellow, on top
        Transform lines = LineObject("FieldLines", helpers, LineMaterial(b, "MotorFieldLine", Color.white, true, true, true));
        var fieldLines = lines.gameObject.AddComponent<MotorFieldLines>();
        NoirBuild.Set(fieldLines, ("controller", controller), ("machineFrame", machine), ("swingFrame", swing));
        NoirBuild.SetFloats(fieldLines, ("machinePlaneZ", -CoreHalf - 0.002f), ("swingGapY", GapY));
        lines.gameObject.SetActive(false);

        var board = helpers.gameObject.AddComponent<MotorHelpers>();
        NoirBuild.Set(board, ("controller", controller), ("current", currentObject.gameObject), ("forces", forces), ("fieldLines", lines.gameObject),
            ("forceLabels", forceLabels.gameObject), ("fieldLabels", fieldLabels.gameObject));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Motor helpers added.");
        return true;
    }

    private static Transform LineObject(string name, Transform parent, Material material) {
        Transform t = NoirBuild.Empty(name, parent, Vector3.zero);
        t.gameObject.AddComponent<MeshFilter>();
        var r = t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return t;
    }

    // Noir/Line (Shared/Shaders/Line.shader): additive or opaque, on top of everything or depth-tested
    private static Material LineMaterial(NoirBuild b, string name, Color color, bool vertexColors, bool additive, bool onTop) {
        Material mat = b.LoadOrCreate(name, "Noir/Line");
        mat.SetColor("_Color", color);
        mat.SetFloat("_VertexColors", vertexColors ? 1f : 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.Zero);
        mat.SetFloat("_ZTest", onTop ? (float)CompareFunction.Always : (float)CompareFunction.LessEqual);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Newtons Eimer's arrow: a smooth cylinder and a cone
    private static VectorArrow3D Arrow(string name, Transform parent, Material material) {
        Transform root = NoirBuild.Empty(name, parent, Vector3.zero);
        Transform shaft = NoirBuild.Primitive(PrimitiveType.Cylinder, "Shaft", root, material);
        shaft.GetComponent<MeshFilter>().sharedMesh = NoirEditor.SmoothCylinder();
        shaft.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var headObject = new GameObject("Head");
        headObject.transform.SetParent(root, false);
        headObject.AddComponent<MeshFilter>();
        var headRenderer = headObject.AddComponent<MeshRenderer>();
        headRenderer.sharedMaterial = material;
        headRenderer.shadowCastingMode = ShadowCastingMode.Off;
        headObject.AddComponent<ConeMesh>();                                    // radius 0.5, height 1, base at y = 0
        var arrow = root.gameObject.AddComponent<VectorArrow3D>();
        NoirBuild.Set(arrow, ("shaft", shaft), ("head", headObject.transform));
        NoirBuild.SetFloats(arrow, ("shaftDiameter", 0.002f), ("headDiameter", 0.0068f), ("headLength", 0.011f));
        return arrow;
    }

    private static void VectorLabelFor(Transform labels, string name, string text, Color color, Material material,
                                       VectorArrow3D arrow, float offset, float sideOffset = 0f) {
        TextMeshPro tmp = NoirEditor.Label(labels, name, text, color, material);
        tmp.fontSize = 0.18f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.UpdateMeshPadding();
        var label = tmp.gameObject.AddComponent<VectorLabel>();
        NoirBuild.Set(label, ("arrow", arrow));
        NoirBuild.SetFloats(label, ("offset", offset), ("sideOffset", sideOffset), ("nearDistance", 0.5f));
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform lab = NoirEditor.FindInScene(scene, "Lab");
        Transform helpers = NoirEditor.FindInScene(scene, "Helpers");
        if (lab == null || helpers == null || helpers.GetComponent<MotorHelpers>() == null) {
            Fail("Run Motor → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        var simTime = NoirBuild.Ensure<SimulationTime>(go);
        var bridge = NoirBuild.Ensure<MotorBridge>(go);
        var views = NoirBuild.Ensure<MotorViews>(go);
        var sound = NoirBuild.Ensure<MotorSound>(go);
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        var controller = lab.GetComponent<MotorController>();

        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("orbitTarget", NoirEditor.FindInScene(scene, "ViewTarget")),
            ("controller", controller), ("screen", lab.Find("Scope/Screen")));
        NoirBuild.Set(sound, ("controller", controller), ("spark", lab.Find("Machine/Sparks").GetComponent<MotorSpark>()));
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<MotorHelpers>()), ("views", views), ("sound", sound),
            ("simTime", simTime));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses MotorBridge.");
        return true;
    }


    // ---- meshes and helpers ----

    // a cable from a to b: out of the plug along aOut, down to the floor a little away (aAway), over the floor (bowed
    // sideways, through `via` if given), up into b; a MotorPath of the given kind with it (points in order a → b)
    private static void Cable(NoirBuild b, Transform parent, string name, Vector3 a, Vector3 aOut, Vector3 aAway, Vector3 bEnd, Vector3 bOut, Vector3 bAway,
                              float bow, Material material, MotorPath.Kind? kind, bool reverse, Vector3? via) {
        const float floor = 0.003f;
        Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;
        Vector3 fa = a + Flat(aAway) * 0.05f, fb = bEnd + Flat(bAway) * 0.05f;
        fa.y = fb.y = floor;
        var parts = new List<List<Vector3>> {
            NoirBuild.Bezier(a, a + aOut * 0.025f, fa + Vector3.up * Mathf.Min(0.035f, a.y), fa, 12),
        };
        var stops = new List<Vector3> { fa };
        if (via.HasValue) stops.Add(new Vector3(via.Value.x, floor, via.Value.z));
        stops.Add(fb);
        for (int i = 0; i + 1 < stops.Count; i++) {
            Vector3 p = stops[i], q = stops[i + 1];
            float length = Vector3.Distance(p, q);
            Vector3 side = Vector3.Cross(Vector3.up, (q - p).normalized) * bow;
            Vector3 startDir = i == 0 ? Flat(aAway) : (stops[i + 1] - stops[i - 1]).normalized;
            Vector3 endDir = i + 2 == stops.Count ? -Flat(bAway) : (stops[i + 2] - stops[i]).normalized;
            parts.Add(NoirBuild.Bezier(p, p + startDir * length / 3 + side, q - endDir * length / 3 + side, q, Mathf.Clamp(Mathf.RoundToInt(length * 120f), 8, 48)));
        }
        parts.Add(NoirBuild.Bezier(fb, fb + Vector3.up * Mathf.Min(0.035f, bEnd.y), bEnd + bOut * 0.025f, bEnd, 12));
        List<Vector3> points = NoirBuild.Join(parts.ToArray());
        Transform cable = NoirBuild.AddMesh(NoirBuild.Empty(name, parent, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(points, 0.0022f, 8), "Cable" + parent.name + name), material);
        if (kind.HasValue) {
            if (reverse) points.Reverse();
            Path(cable.gameObject, kind.Value, points, 0.003f);
        }
    }

    private static void Path(GameObject go, MotorPath.Kind kind, List<Vector3> points, float lift) {
        var path = go.AddComponent<MotorPath>();
        var so = new SerializedObject(path);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        SerializedProperty list = so.FindProperty("points");
        list.arraySize = points.Count;
        for (int i = 0; i < points.Count; i++) list.GetArrayElementAtIndex(i).vector3Value = points[i];
        so.FindProperty("lift").floatValue = lift;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetVector(Object component, string property, Vector3 value) {
        var so = new SerializedObject(component);
        so.FindProperty(property).vector3Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // a quad with per-corner normals, wound so its front faces the corners' mean normal
    private static void Quad(List<Vector3> v, List<Vector3> n, List<int> tri, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                             Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3) {
        int s = v.Count;
        v.AddRange(new[] { p0, p1, p2, p3 });
        n.AddRange(new[] { n0, n1, n2, n3 });
        Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
        if (Vector3.Dot(cross, n0 + n1 + n2 + n3) > 0) tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        else tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
    }

    private static void Quad(List<Vector3> v, List<Vector3> n, List<int> tri, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal) =>
        Quad(v, n, tri, p0, p1, p2, p3, normal, normal, normal, normal);

    private static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<int> tri) {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // an annular sector (deg, from +x towards +y) extruded along z: commutator segments, the armature's pole caps
    private static Mesh ArcPrism(float rInner, float rOuter, float a0, float a1, float z0, float z1, int segments) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        Vector3 At(float deg, float r, float z) => new Vector3(r * Mathf.Cos(deg * Mathf.Deg2Rad), r * Mathf.Sin(deg * Mathf.Deg2Rad), z);
        Vector3 Radial(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0f);
        for (int i = 0; i < segments; i++) {
            float t0 = Mathf.Lerp(a0, a1, (float)i / segments), t1 = Mathf.Lerp(a0, a1, (float)(i + 1) / segments);
            Quad(v, n, tri, At(t0, rInner, z0), At(t0, rOuter, z0), At(t1, rOuter, z0), At(t1, rInner, z0), Vector3.back);
            Quad(v, n, tri, At(t0, rInner, z1), At(t0, rOuter, z1), At(t1, rOuter, z1), At(t1, rInner, z1), Vector3.forward);
            Quad(v, n, tri, At(t0, rOuter, z0), At(t1, rOuter, z0), At(t1, rOuter, z1), At(t0, rOuter, z1), Radial(t0), Radial(t1), Radial(t1), Radial(t0));
            Quad(v, n, tri, At(t0, rInner, z0), At(t1, rInner, z0), At(t1, rInner, z1), At(t0, rInner, z1), -Radial(t0), -Radial(t1), -Radial(t1), -Radial(t0));
        }
        Vector3 end0 = new Vector3(Mathf.Sin(a0 * Mathf.Deg2Rad), -Mathf.Cos(a0 * Mathf.Deg2Rad), 0f);
        Vector3 end1 = new Vector3(-Mathf.Sin(a1 * Mathf.Deg2Rad), Mathf.Cos(a1 * Mathf.Deg2Rad), 0f);
        Quad(v, n, tri, At(a0, rInner, z0), At(a0, rOuter, z0), At(a0, rOuter, z1), At(a0, rInner, z1), end0);
        Quad(v, n, tri, At(a1, rInner, z0), At(a1, rOuter, z0), At(a1, rOuter, z1), At(a1, rInner, z1), end1);
        return Finish("ArcPrism", v, n, tri);
    }

    // a pole shoe: the inner face an arc of radius r about the axis (deg a0 … a1), filled out to the leg at x = xOuter
    private static Mesh ShoeMesh(float r, float a0, float a1, float xOuter, float z0, float z1, int segments) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        Vector3 Arc(float deg, float z) => new Vector3(r * Mathf.Cos(deg * Mathf.Deg2Rad), r * Mathf.Sin(deg * Mathf.Deg2Rad), z);
        Vector3 Out(float deg, float z) => new Vector3(xOuter, r * Mathf.Sin(deg * Mathf.Deg2Rad), z);
        Vector3 Inward(float deg) => -new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0f);
        Vector3 outward = new Vector3(Mathf.Sign(xOuter), 0f, 0f);
        for (int i = 0; i < segments; i++) {
            float t0 = Mathf.Lerp(a0, a1, (float)i / segments), t1 = Mathf.Lerp(a0, a1, (float)(i + 1) / segments);
            Quad(v, n, tri, Arc(t0, z0), Out(t0, z0), Out(t1, z0), Arc(t1, z0), Vector3.back);
            Quad(v, n, tri, Arc(t0, z1), Out(t0, z1), Out(t1, z1), Arc(t1, z1), Vector3.forward);
            Quad(v, n, tri, Arc(t0, z0), Arc(t1, z0), Arc(t1, z1), Arc(t0, z1), Inward(t0), Inward(t1), Inward(t1), Inward(t0));
            Quad(v, n, tri, Out(t0, z0), Out(t1, z0), Out(t1, z1), Out(t0, z1), outward);
        }
        foreach (float a in new[] { a0, a1 }) {
            var up = new Vector3(0f, Mathf.Sign(Mathf.Sin(a * Mathf.Deg2Rad)), 0f);
            Quad(v, n, tri, Arc(a, z0), Out(a, z0), Out(a, z1), Arc(a, z1), up);
        }
        return Finish("Shoe", v, n, tri);
    }

    // the centre-zero meter's scale about the needle's pivot: ±50°, a tick every tenth of the range, longer at the halves
    private static Mesh MeterTicks() {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (int k = -10; k <= 10; k++) {
            bool major = k % 5 == 0;
            float a = 5f * k * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            var across = new Vector3(dir.y, -dir.x, 0f) * ((major ? 0.0009f : 0.0005f) / 2);
            float outer = ScaleRadius, inner = outer - (major ? 0.006f : 0.0035f);
            int i = v.Count;
            v.AddRange(new[] { dir * inner - across, dir * outer - across, dir * outer + across, dir * inner + across });
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        // the arc along the ticks' outer ends
        const int arcSegments = 40;
        for (int s = 0; s < arcSegments; s++) {
            float t0 = Mathf.Lerp(-50f, 50f, (float)s / arcSegments) * Mathf.Deg2Rad, t1 = Mathf.Lerp(-50f, 50f, (float)(s + 1) / arcSegments) * Mathf.Deg2Rad;
            var d0 = new Vector3(Mathf.Sin(t0), Mathf.Cos(t0), 0f);
            var d1 = new Vector3(Mathf.Sin(t1), Mathf.Cos(t1), 0f);
            int i = v.Count;
            v.AddRange(new[] { d0 * (ScaleRadius - 0.0004f), d0 * ScaleRadius, d1 * ScaleRadius, d1 * (ScaleRadius - 0.0004f) });
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        var mesh = new Mesh { name = "MeterTicks" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // a particle system that only draws: a script sets the particles every frame
    private static ParticleSystem DrawOnlyParticles(GameObject go, int max) {
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.startLifetime = 1e6f;
        main.startSpeed = 0f;
        main.startSize = 0.001f;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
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

    // the rotation that turns an instrument's front (−z) to the start view's camera
    private static Quaternion FacingCamera(Vector3 position) {
        Quaternion view = Quaternion.Euler(CameraPitch, CameraYaw, 0f);
        Vector3 camera = ViewTarget + view * new Vector3(0f, 0f, -CameraDistance);
        Vector3 toCamera = camera - position;
        toCamera.y = 0f;
        return Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
    }
}
