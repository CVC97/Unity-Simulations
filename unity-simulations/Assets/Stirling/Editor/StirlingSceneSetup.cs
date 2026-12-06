using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// The Stirling engine (the glass hot-air engine of the lecture), noir. StirlingScene.unity started as a file copy of
// GyroscopeScene.unity (2026-11-28: camera with rim light, key light, volume, snow), whose light suits a compact
// vertical apparatus (stirling_plan.md §8); the steps below take out the Kreisel and build the engine and the
// oscilloscope from primitives and generated meshes. They stay rerunnable and overwrite manual changes to what they
// touch, so tune the values here:
//   Stirling → 1 Build engine       removes the Kreisel's objects; floor, engine (frame, glass cylinder with coil,
//                                   displacer and piston, cooling jacket, crank, flywheel, brake, motor and belt),
//                                   oscilloscope with its cables; materials, lights, camera, snow. Run 2 and 3 after it.
//   Stirling → 2 Add helpers        gas motes, energy arrows with labels, switchboard
//   Stirling → 3 Use web bridge     StirlingBridge, SimulationTime, sound and views on the WebBridge object
//   Stirling → Set up everything    all three in order (also StirlingSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up, the crankshaft along z (the flywheel behind the engine at +z), the camera in front (−z), a little
// from the left, where the oscilloscope stands. All heights of the mechanism come from StirlingGeometry (the physics),
// so the parts and the model always agree.
public static class StirlingSceneSetup {
    private const string Folder = "Assets/Stirling";
    private const string ScenePath = "Assets/Stirling/StirlingScene.unity";
    private const string MaterialFolder = "Assets/Stirling/Materials";
    private const string MeshFolder = "Assets/Stirling/Meshes";
    private const string TextureFolder = "Assets/Stirling/Textures";
    private const string SharedMaterialFolder = "Assets/Shared/Materials";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";

    private const float CameraDistance = 1.15f;
    private const float FloorRadius = 1.6f;                                     // ≈ 1.4 camera distances (shared palette)

    // the glass cylinder and what is around it (m); bore and heights from StirlingGeometry
    private const float GlassWall = 0.003f;
    private const float JacketBottom = 0.250f, JacketTop = 0.335f;              // the cooling jacket round the cold end
    private const float JacketInner = 0.044f, JacketWall = 0.003f;
    private const float CapHeight = 0.012f;
    // the coil: a helix just below the head, above the displacer's highest position
    private const float CoilRadius = 0.022f, CoilWire = 0.0016f;
    private const float CoilTurns = 6.5f;
    // crank and flywheel (z positions along the shaft)
    private const float DisplacerCrankZ = 0.012f, PistonCrankZ = -0.016f;
    private const float FrontBearingZ = -0.045f, RearBearingZ = 0.06f;
    private const float FlywheelZ = 0.10f, FlywheelRadius = 0.125f, FlywheelWidth = 0.025f;
    private const int Spokes = 6;
    private const float PulleyZ = 0.135f, PulleyRadius = 0.03f;
    private const float BrakeZ = -0.072f, BrakeDrumRadius = 0.025f, BrakeLever = 0.14f;
    // the motor beside the flywheel, behind on the right; belt in the pulley's plane
    private static readonly Vector2 MotorAxis = new Vector2(0.19f, 0.06f);
    private const float MotorPulleyRadius = 0.012f;
    // the oscilloscope on the left, turned to the camera
    private static readonly Vector3 ScopePosition = new Vector3(-0.38f, 0f, 0.0f);
    private const float ScopeWidth = 0.24f, ScopeHeight = 0.16f, ScopeDepth = 0.20f, ScopeFeet = 0.012f;
    private const float ScreenWidth = 0.13f, ScreenHeight = 0.10f;
    // in front of the bezel (its face at −depth/2 − 0.004), with a black frame between them
    private static readonly Vector3 ScreenCentre = new Vector3(-0.04f, ScopeFeet + 0.085f, -ScopeDepth / 2 - 0.0055f);
    // the start view: engine and oscilloscope together
    private const float CameraYaw = 18f, CameraPitch = 14f;
    // (a little to the right since the thermometers: engine, oscilloscope and thermometers together)
    private static readonly Vector3 ViewTarget = new Vector3(-0.09f, 0.19f, 0.02f);
    // the twin dial thermometer (head, cooling jacket) at the front right, turned to the camera like the oscilloscope
    private static readonly Vector3 ThermometerPosition = new Vector3(0.27f, 0f, -0.12f);
    private const float GaugeWidth = 0.15f, GaugeHeight = 0.085f, GaugeDepth = 0.06f, DialRadius = 0.026f;

    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32 LightGrey = new Color32(220, 223, 230, 255);


    [MenuItem("Stirling/1 Build engine")]
    private static void EngineMenu() => Run(BuildEngine);

    [MenuItem("Stirling/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Stirling/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Stirling/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod StirlingSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        EnsureFolders();
        if (!step(scene)) return false;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    private static void Fail(string message) {
        if (Application.isBatchMode) Debug.LogError("StirlingSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Stirling scene", message, "OK");
    }


    // ---- 1 ----

    private static bool BuildEngine(Scene scene) {
        foreach (string name in new[] { "Gyroscope", "LecturePedestal", "Helpers", "WebBridge", "Floor", "Engine", "Scope",
                                        "ViewTarget", "VectorLabels", "Cables", "Thermometers" }) {
            Transform old = FindInScene(scene, name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        var g = new StirlingGeometry();
        float bore = (float)g.Bore, rIn = bore / 2, rOut = rIn + GlassWall;
        float yc = (float)g.CrankAxisHeight, yHead = (float)g.HeadHeight;
        float glassBottom = (float)g.PistonLowestBottom - 0.005f, glassTop = yHead + 0.002f;

        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        Material steel = shared["LectureSteel"], chrome = shared["LectureChrome"], dark = shared["LectureDarkSteel"],
                 iron = shared["LectureCastIron"], black = shared["LectureBlack"];
        Material glass = Transparent("StirlingGlass", new Color(0.55f, 0.58f, 0.6f, 0.05f), 0.95f, true);
        Material water = Transparent("StirlingWater", new Color(0.035f, 0.04f, 0.045f, 0.6f), 0.9f, true);
        Mesh cylinder = NoirEditor.SmoothCylinder();

        // the floor: the Kreisel's, ending ≈ 1.4 camera distances out (black void beyond)
        Transform floor = Cylinder("Floor", null, 2 * FloorRadius, -0.001f, 0f, shared["LectureFloor"], cylinder);
        SceneManager.MoveGameObjectToScene(floor.gameObject, scene);

        Transform engine = NewRoot(scene, "Engine").transform;

        // ---- frame: a black base plate, two cast-iron columns carrying the cylinder's foot flange, two bearing
        // pedestals for the crankshaft. Large surfaces in the spot are black (shared palette), small ones cast iron.
        Transform frame = Empty("Frame", engine, Vector3.zero);
        Box("Base", frame, new Vector3(0f, 0.01f, -0.025f), new Vector3(0.32f, 0.02f, 0.19f), black);
        float flangeBottom = glassBottom - 0.012f;
        foreach (float x in new[] { -0.065f, 0.065f }) {
            Box(x < 0 ? "ColumnLeft" : "ColumnRight", frame, new Vector3(x, 0.02f + (flangeBottom - 0.02f) / 2, 0f),
                new Vector3(0.018f, flangeBottom - 0.02f, 0.03f), iron);
            Box(x < 0 ? "ArmLeft" : "ArmRight", frame, new Vector3(x * 0.85f, flangeBottom + 0.006f, 0f),
                new Vector3(0.04f, 0.012f, 0.024f), iron);
        }
        Transform flange = Empty("Flange", frame, Vector3.zero);
        AddMesh(flange, StoreMesh(Tube(rIn + 0.0005f, 0.05f, flangeBottom, glassBottom + 0.004f, 96, true), "Flange"), iron);
        foreach ((string name, float z) in new[] { ("BearingFront", FrontBearingZ), ("BearingRear", RearBearingZ) }) {
            Box(name, frame, new Vector3(0f, 0.02f + (yc - 0.02f) / 2, z), new Vector3(0.04f, yc - 0.02f, 0.014f), iron);
            CylinderZ(name + "Boss", frame, 0.028f, z - 0.009f, z + 0.009f, new Vector2(0f, yc), chrome, cylinder);
        }

        // ---- the cylinder: glass from the foot flange to the head, the heater head (cap, terminals) on top
        Transform cylinderGroup = Empty("Cylinder", engine, Vector3.zero);
        AddMesh(Empty("Glass", cylinderGroup, Vector3.zero), StoreMesh(Tube(rIn, rOut, glassBottom, glassTop, 128, true), "GlassTube"), glass);
        Transform head = Empty("Head", cylinderGroup, Vector3.zero);
        Cylinder("Cap", head, 0.074f, glassTop, glassTop + CapHeight, dark, cylinder);
        Cylinder("CapRing", head, 0.077f, glassTop, glassTop + 0.003f, chrome, cylinder);
        var terminals = new List<Vector3>();
        foreach (float x in new[] { -0.015f, 0.015f }) {
            Transform post = Empty(x < 0 ? "TerminalLeft" : "TerminalRight", head, new Vector3(x, 0f, 0f));
            Cylinder("Bush", post, 0.012f, glassTop + CapHeight, glassTop + CapHeight + 0.006f, black, cylinder);
            Cylinder("Post", post, 0.006f, glassTop + CapHeight, glassTop + CapHeight + 0.022f, chrome, cylinder);
            terminals.Add(new Vector3(x, glassTop + CapHeight + 0.02f, 0f));
        }

        // the coil inside the head, glowing (CoilGlow), with a small point light of its own
        Transform coil = Empty("Coil", head, Vector3.zero);
        Material coilMaterial = Unlit("StirlingCoil", new Color(0.16f, 0.16f, 0.17f), false);
        AddMesh(coil, StoreMesh(TubeAlong(CoilPath(yHead), CoilWire / 2, 8), "Coil"), coilMaterial);
        coil.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform glowObject = Empty("CoilLight", head, new Vector3(0f, yHead - 0.006f, 0f));
        Light glow = glowObject.gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 0.12f;                                                    // the head and the displacer's top, not the jacket
        glow.intensity = 0.05f;
        glow.color = new Color(1f, 0.45f, 0.15f);
        glow.shadows = LightShadows.None;
        var coilGlow = coil.gameObject.AddComponent<CoilGlow>();

        // frost on the head (Kältemaschine): a shell just outside the glass round the expansion space, a disc on the cap
        Material frostMaterial = FrostMaterial();
        Transform frost = Empty("Frost", head, Vector3.zero);
        Transform frostShell = Empty("Shell", frost, Vector3.zero);
        AddMesh(frostShell, StoreMesh(Tube(rOut + 0.0003f, rOut + 0.0012f, yHead - 0.045f, glassTop, 96, true), "FrostShell"), frostMaterial);
        Transform frostCap = Cylinder("Cap", frost, 0.0745f, glassTop + CapHeight, glassTop + CapHeight + 0.0008f, frostMaterial, cylinder);
        var frostComponent = head.gameObject.AddComponent<Frost>();

        // the cooling jacket round the cold end: a second glass shell with dark water, rings closing it, two hoses
        Transform jacket = Empty("Jacket", cylinderGroup, Vector3.zero);
        AddMesh(Empty("Glass", jacket, Vector3.zero), StoreMesh(Tube(JacketInner, JacketInner + JacketWall, JacketBottom, JacketTop, 128, true), "JacketTube"), glass);
        AddMesh(Empty("Water", jacket, Vector3.zero), StoreMesh(Tube(rOut + 0.0005f, JacketInner - 0.0003f, JacketBottom + 0.004f, JacketTop - 0.004f, 96, true), "JacketWater"), water);
        AddMesh(Empty("RingBottom", jacket, Vector3.zero), StoreMesh(Tube(rOut, JacketInner + JacketWall + 0.002f, JacketBottom - 0.002f, JacketBottom + 0.004f, 96, true), "JacketRingBottom"), dark);
        AddMesh(Empty("RingTop", jacket, Vector3.zero), StoreMesh(Tube(rOut, JacketInner + JacketWall + 0.002f, JacketTop - 0.004f, JacketTop + 0.002f, 96, true), "JacketRingTop"), dark);
        float hoseOut = JacketInner + JacketWall;
        AddMesh(Empty("HoseIn", jacket, Vector3.zero), StoreMesh(TubeAlong(Bezier(new Vector3(hoseOut * 0.7f, JacketBottom + 0.008f, hoseOut * 0.7f),
            new Vector3(0.08f, JacketBottom + 0.01f, 0.08f), new Vector3(0.14f, 0.02f, 0.25f), new Vector3(0.16f, 0.004f, 0.45f), 40), 0.004f, 10), "HoseIn"), black);
        AddMesh(Empty("HoseOut", jacket, Vector3.zero), StoreMesh(TubeAlong(Bezier(new Vector3(hoseOut * 0.7f, JacketTop - 0.008f, hoseOut * 0.7f),
            new Vector3(0.09f, JacketTop, 0.09f), new Vector3(0.2f, 0.05f, 0.3f), new Vector3(0.22f, 0.004f, 0.5f), 40), 0.004f, 10), "HoseOut"), black);
        // the heater's leads from the terminals, back into the dark
        // the heater's leads: a short rise from the terminals, then back and down into the dark (not a high arc)
        AddMesh(Empty("LeadLeft", head, Vector3.zero), StoreMesh(TubeAlong(Bezier(terminals[0], terminals[0] + new Vector3(-0.005f, 0.025f, 0.04f),
            new Vector3(-0.07f, 0.12f, 0.3f), new Vector3(-0.12f, 0.004f, 0.55f), 48), 0.002f, 8), "LeadLeft"), black);
        AddMesh(Empty("LeadRight", head, Vector3.zero), StoreMesh(TubeAlong(Bezier(terminals[1], terminals[1] + new Vector3(0.005f, 0.025f, 0.04f),
            new Vector3(0.0f, 0.13f, 0.32f), new Vector3(-0.04f, 0.004f, 0.58f), 48), 0.002f, 8), "LeadRight"), black);

        // ---- the moving parts inside: displacer (origin at its bottom face) with rod and crosshead, piston (origin at
        // its top face). The controller sets their heights from the crank angle.
        Transform displacer = Empty("Displacer", engine, new Vector3(0f, (float)g.DisplacerBottomHeight(0), 0f));
        float dl = (float)g.DisplacerLength, dd = (float)(g.Bore - 2 * g.DisplacerGap);
        Cylinder("Body", displacer, dd, 0f, dl, dark, cylinder);
        Cylinder("TopRing", displacer, dd + 0.0004f, dl - 0.004f, dl - 0.001f, chrome, cylinder);
        float rodLength = (float)g.DisplacerRodLength;
        Cylinder("Rod", displacer, 0.006f, -rodLength, 0f, steel, cylinder);
        Box("Crosshead", displacer, new Vector3(0f, -rodLength, 0.004f), new Vector3(0.014f, 0.01f, 0.018f), chrome);
        Transform piston = Empty("Piston", engine, new Vector3(0f, (float)g.PistonTopHeight(0), 0f));
        Cylinder("Body", piston, bore - 0.0005f, -(float)g.PistonHeight, 0f, steel, cylinder);
        Cylinder("Ring", piston, bore - 0.0002f, -0.006f, -0.004f, dark, cylinder);
        Transform displacerRod = Cylinder("DisplacerConrod", engine, 0.007f, 0f, 0.1f, steel, cylinder);
        Transform pistonRod = Cylinder("PistonConrod", engine, 0.007f, 0f, 0.1f, steel, cylinder);

        // ---- the rotating shaft: crankshaft, two crank discs with their pins, flywheel, pulley, brake drum; turns about
        // z through the crank axis (origin there). θ = 0: the displacer's pin at the top.
        Transform shaft = Empty("Shaft", engine, new Vector3(0f, yc, 0f));
        CylinderZ("Crankshaft", shaft, 0.012f, BrakeZ - 0.012f, PulleyZ + 0.012f, Vector2.zero, steel, cylinder);
        CylinderZ("DisplacerCrank", shaft, 0.06f, DisplacerCrankZ + 0.006f, DisplacerCrankZ + 0.014f, Vector2.zero, iron, cylinder);
        CylinderZ("DisplacerPin", shaft, 0.008f, DisplacerCrankZ - 0.006f, DisplacerCrankZ + 0.008f,
                  new Vector2(0f, (float)g.DisplacerCrank), chrome, cylinder);
        // the piston's pin at θ − α (α = 90°: at −x when θ = 0)
        float a = -(float)g.PhaseLead;
        var pistonPin = new Vector2((float)g.PistonCrank * Mathf.Sin(a), (float)g.PistonCrank * Mathf.Cos(a));
        CylinderZ("PistonCrank", shaft, 0.06f, PistonCrankZ - 0.014f, PistonCrankZ - 0.006f, Vector2.zero, iron, cylinder);
        CylinderZ("PistonPin", shaft, 0.008f, PistonCrankZ - 0.008f, PistonCrankZ + 0.006f, pistonPin, chrome, cylinder);
        // flywheel: cast-iron hub, spokes and rim, a chrome face on the rim
        Transform flywheel = Empty("Flywheel", shaft, Vector3.zero);
        CylinderZ("Hub", flywheel, 0.042f, FlywheelZ - 0.016f, FlywheelZ + 0.016f, Vector2.zero, iron, cylinder);
        float rimInner = FlywheelRadius - 0.019f;
        var spokeRenderers = new List<Renderer>();
        for (int i = 0; i < Spokes; i++) {
            float angle = 360f / Spokes * i;
            Transform spoke = Box($"Spoke{i}", flywheel, Vector3.zero, new Vector3(0.012f, rimInner - 0.016f, 0.008f), iron);
            spoke.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
            spoke.localPosition = spoke.localRotation * new Vector3(0f, 0.016f + (rimInner - 0.016f) / 2, 0f) + new Vector3(0f, 0f, FlywheelZ);
            spokeRenderers.Add(spoke.GetComponent<Renderer>());
        }
        Transform rim = Empty("Rim", flywheel, new Vector3(0f, 0f, FlywheelZ));
        rim.localRotation = Quaternion.Euler(90f, 0f, 0f);                       // the tube's y along the shaft
        AddMesh(rim, StoreMesh(Tube(rimInner, FlywheelRadius - 0.002f, -FlywheelWidth / 2, FlywheelWidth / 2, 160, true), "FlywheelRim"), iron);
        Transform rimFace = Empty("RimFace", flywheel, new Vector3(0f, 0f, FlywheelZ));
        rimFace.localRotation = Quaternion.Euler(90f, 0f, 0f);
        AddMesh(rimFace, StoreMesh(Tube(FlywheelRadius - 0.0025f, FlywheelRadius, -FlywheelWidth / 2 + 0.002f, FlywheelWidth / 2 - 0.002f, 160, true), "FlywheelRimFace"), chrome);
        // the blurred disc of high speeds (FlywheelBlur), a little in front of and behind the spokes
        Transform blur = Empty("Blur", flywheel, new Vector3(0f, 0f, FlywheelZ));
        AddMesh(blur, StoreMesh(Annulus(0.018f, rimInner, 0.0045f, 160), "FlywheelBlur"), BlurMaterial());
        blur.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var flywheelBlur = flywheel.gameObject.AddComponent<FlywheelBlur>();
        CylinderZ("Pulley", shaft, 2 * PulleyRadius, PulleyZ - 0.006f, PulleyZ + 0.006f, Vector2.zero, steel, cylinder);
        CylinderZ("PulleyRim", shaft, 2 * PulleyRadius + 0.004f, PulleyZ - 0.007f, PulleyZ - 0.005f, Vector2.zero, steel, cylinder);
        CylinderZ("BrakeDrum", shaft, 2 * BrakeDrumRadius, BrakeZ - 0.008f, BrakeZ + 0.008f, Vector2.zero, steel, cylinder);
        // a mark on the drum's face, so the turning shows even with the brake off
        Box("Mark", shaft, new Vector3(0f, BrakeDrumRadius * 0.6f, BrakeZ - 0.0085f), new Vector3(0.004f, BrakeDrumRadius * 0.7f, 0.001f), chrome);

        // ---- the Prony brake (Mit Last): a band round the drum, a lever, a hanging weight (its mass = the load)
        Transform brake = Empty("Brake", engine, Vector3.zero);
        Transform band = Empty("Band", brake, new Vector3(0f, yc, BrakeZ));
        band.localRotation = Quaternion.Euler(90f, 0f, 0f);
        AddMesh(band, StoreMesh(Tube(BrakeDrumRadius + 0.0005f, BrakeDrumRadius + 0.004f, -0.0065f, 0.0065f, 96, true), "BrakeBand"), dark);
        Box("Lever", brake, new Vector3(BrakeLever / 2 + 0.01f, yc + BrakeDrumRadius + 0.004f, BrakeZ), new Vector3(BrakeLever + 0.03f, 0.007f, 0.009f), steel);
        Box("Clamp", brake, new Vector3(0f, yc + BrakeDrumRadius + 0.002f, BrakeZ), new Vector3(0.02f, 0.01f, 0.016f), iron);
        float hookTop = yc + BrakeDrumRadius + 0.001f, weightTop = yc - 0.03f;
        Cylinder("Hook", brake, 0.002f, weightTop, hookTop, chrome, cylinder).localPosition += new Vector3(BrakeLever, 0f, BrakeZ);
        Transform weight = Empty("Weight", brake, new Vector3(BrakeLever, weightTop, BrakeZ));
        Cylinder("Mass", weight, 0.03f, -0.05f, 0f, iron, cylinder);
        brake.gameObject.SetActive(false);

        // ---- the motor of the driven tabs, behind on the right; the belt only in those tabs
        Transform motor = Empty("Motor", engine, Vector3.zero);
        CylinderZ("Body", motor, 0.07f, PulleyZ + 0.012f, PulleyZ + 0.11f, MotorAxis, dark, cylinder);
        CylinderZ("Bell", motor, 0.06f, PulleyZ + 0.008f, PulleyZ + 0.012f, MotorAxis, iron, cylinder);
        CylinderZ("EndBell", motor, 0.06f, PulleyZ + 0.11f, PulleyZ + 0.118f, MotorAxis, iron, cylinder);
        Box("Foot", motor, new Vector3(MotorAxis.x, (MotorAxis.y - 0.035f) / 2, PulleyZ + 0.06f), new Vector3(0.06f, MotorAxis.y - 0.035f, 0.08f), iron);
        Transform rotor = Empty("Rotor", motor, new Vector3(MotorAxis.x, MotorAxis.y, 0f));
        CylinderZ("Pulley", rotor, 2 * MotorPulleyRadius, PulleyZ - 0.006f, PulleyZ + 0.008f, Vector2.zero, steel, cylinder);
        Box("Mark", rotor, new Vector3(0f, MotorPulleyRadius * 0.5f, PulleyZ - 0.0065f), new Vector3(0.003f, MotorPulleyRadius, 0.001f), chrome);
        Transform belt = Empty("Belt", engine, Vector3.zero);
        AddMesh(belt, StoreMesh(Belt(new Vector2(0f, yc), PulleyRadius + 0.0015f, MotorAxis, MotorPulleyRadius + 0.0015f, PulleyZ, 0.008f, 0.002f), "Belt"), black);
        belt.gameObject.SetActive(false);

        // ---- the controller on the engine
        var controller = engine.gameObject.AddComponent<StirlingController>();
        var c = new SerializedObject(controller);
        c.FindProperty("shaft").objectReferenceValue = shaft;
        c.FindProperty("displacer").objectReferenceValue = displacer;
        c.FindProperty("piston").objectReferenceValue = piston;
        c.FindProperty("displacerConrod").objectReferenceValue = displacerRod;
        c.FindProperty("pistonConrod").objectReferenceValue = pistonRod;
        c.FindProperty("displacerCrankZ").floatValue = DisplacerCrankZ;
        c.FindProperty("pistonCrankZ").floatValue = PistonCrankZ;
        c.FindProperty("motorRotor").objectReferenceValue = rotor;
        c.FindProperty("motorRatio").floatValue = PulleyRadius / MotorPulleyRadius;
        c.FindProperty("belt").objectReferenceValue = belt.gameObject;
        c.FindProperty("brake").objectReferenceValue = brake.gameObject;
        c.FindProperty("brakeWeight").objectReferenceValue = weight;
        c.FindProperty("brakeLever").floatValue = BrakeLever;
        c.ApplyModifiedPropertiesWithoutUndo();
        Set(coilGlow, ("controller", controller), ("coil", coil.GetComponent<Renderer>()), ("glowLight", glow));
        // the coil's brightness (Carlo's screenshots, 2026-11-28: at 3.5 / 8 / 0.35 the whole head glowed orange)
        SetFloats(coilGlow, ("emission", 2f), ("maxEmission", 2.5f), ("lightIntensity", 0.06f));
        Set(frostComponent, ("controller", controller));
        SetArray(new SerializedObject(frostComponent), "shells", new Object[] { frostShell.GetComponent<Renderer>(), frostCap.GetComponent<Renderer>() });
        Set(flywheelBlur, ("controller", controller), ("disc", blur.GetComponent<Renderer>()));
        var fb = new SerializedObject(flywheelBlur);
        SetArray(fb, "spokes", spokeRenderers.ToArray());
        fb.FindProperty("spokeCount").intValue = Spokes;
        fb.ApplyModifiedPropertiesWithoutUndo();

        // ---- the oscilloscope and the measuring lines
        Transform scope = BuildScope(scene, controller, shared, cylinder);
        Transform cables = NewRoot(scene, "Cables").transform;
        // pressure line: a thin steel tube from the cap to a pressure sensor on the floor; the pick-up clamped to the
        // left column, its rod at the piston; black cables from both into the scope's inputs
        Vector3 sensor = new Vector3(-0.17f, 0.016f, -0.03f);
        Box("PressureSensor", cables, sensor, new Vector3(0.03f, 0.032f, 0.022f), dark);
        // (Carlo's screenshots, 2026-11-28: as one long arc it crossed in front of the cylinder and the Q_H arrow)
        float lineY = glassTop + 0.006f;
        var linePath = Bezier(new Vector3(-0.037f, lineY, 0f), new Vector3(-0.075f, lineY, 0f),
                              new Vector3(-0.1f, lineY, 0.02f), new Vector3(-0.1f, lineY - 0.04f, 0.02f), 16);
        linePath.AddRange(Bezier(new Vector3(-0.1f, 0.08f, 0.02f), new Vector3(-0.1f, 0.04f, 0.02f),
                                 new Vector3(-0.17f, 0.065f, -0.03f), sensor + new Vector3(0f, 0.016f, 0f), 24));
        // dark steel: as light steel its bend near the sensor caught the spot as a white streak (Carlo, 2026-11-29)
        AddMesh(Empty("PressureLine", cables, Vector3.zero), StoreMesh(TubeAlong(linePath, 0.0018f, 8), "PressureLine"), dark);
        Vector3 pickup = new Vector3(-0.083f, 0.2f, 0f);
        Box("PickUp", cables, pickup, new Vector3(0.018f, 0.03f, 0.024f), dark);
        Vector3 input1 = scope.TransformPoint(new Vector3(0.07f, ScopeFeet + 0.028f, -ScopeDepth / 2 - 0.012f));
        Vector3 input2 = scope.TransformPoint(new Vector3(0.095f, ScopeFeet + 0.028f, -ScopeDepth / 2 - 0.012f));
        Vector3 outward = scope.TransformDirection(Vector3.back);
        AddMesh(Empty("CablePressure", cables, Vector3.zero), StoreMesh(TubeAlong(Bezier(sensor + new Vector3(-0.015f, 0f, 0f),
            sensor + new Vector3(-0.08f, -0.015f, -0.02f), input1 + outward * 0.08f + Vector3.down * 0.03f, input1, 48), 0.0025f, 8), "CablePressure"), black);
        AddMesh(Empty("CablePickUp", cables, Vector3.zero), StoreMesh(TubeAlong(Bezier(pickup + new Vector3(-0.009f, -0.01f, 0f),
            pickup + new Vector3(-0.05f, -0.12f, -0.03f), input2 + outward * 0.1f + Vector3.down * 0.03f, input2, 48), 0.0025f, 8), "CablePickUp"), black);

        // ---- the twin thermometer with its thermocouple leads from the head and the jacket
        BuildThermometers(scene, controller, shared, cylinder, cables, glassTop);

        // ---- light, camera, snow
        Transform target = NewRoot(scene, "ViewTarget").transform;
        target.position = ViewTarget;
        Transform cameraObject = FindInScene(scene, "Main Camera");
        var orbit = new SerializedObject(cameraObject.GetComponent<OrbitCamera>());
        orbit.FindProperty("target").objectReferenceValue = target;
        orbit.FindProperty("targetOffset").vector3Value = Vector3.zero;
        orbit.FindProperty("yaw").floatValue = CameraYaw;
        orbit.FindProperty("pitch").floatValue = CameraPitch;
        orbit.FindProperty("distance").floatValue = CameraDistance;
        orbit.FindProperty("minDistance").floatValue = 0.2f;                   // the screen's close view is at 0.28 m
        orbit.FindProperty("maxDistance").floatValue = 2.4f;
        orbit.FindProperty("minPitch").floatValue = 2f;
        orbit.FindProperty("maxPitch").floatValue = 80f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 12f;

        // the Kreisel's soft side spot (this is a compact vertical apparatus as well), dimmer: the coil is the star.
        // From the front right, so the glass shows its edges against the dark; its pool ≈ 0.4–0.5 camera distances.
        Light key = FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = new Vector3(-0.02f, 0.22f, 0f);
        key.type = LightType.Spot;
        key.transform.position = aim + new Vector3(0.3f, 0.45f, -0.1f).normalized * 1.4f;
        key.transform.LookAt(aim);
        key.range = 3.5f;
        key.spotAngle = 30f;
        key.innerSpotAngle = 12f;
        key.intensity = 7.5f;                                                   // ≈ 0.6 × the Kreisel's illuminance
        key.shadows = LightShadows.Soft;
        Transform rimLight = FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.06f, -1f));
            rimLight.GetComponent<Light>().intensity = 1.6f;                    // edges on glass and metal
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.06f, 0.06f, 0.063f);           // a little darker than the Kreisel (0.09)
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.55f;                             // the glass shows only what it reflects

        // the shared snow, sparse: half the Kreisel's rate, scaled to this scene (it simulates in local space)
        const float snowScale = 1.6f;
        foreach ((string name, float rate) in new[] { ("Snow", 40f), ("Snow (fast)", 20f) }) {
            Transform snow = FindInScene(scene, name);
            if (snow == null) continue;
            snow.position = new Vector3(-0.1f, 0.8f * snowScale, 0f);
            snow.localScale = Vector3.one * snowScale;
            var system = snow.GetComponent<ParticleSystem>();
            var emission = system.emission;
            emission.rateOverTimeMultiplier = rate;
        }

        Debug.Log("Stirling engine built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }


    // the bench oscilloscope: a black case, a dark-steel front, the screen (Oscilloscope draws on it) with its
    // graticule, knobs, two inputs, the axis letters p and V on the bezel. Turned to face the start view's camera.
    private static Transform BuildScope(Scene scene, StirlingController controller, Dictionary<string, Material> shared, Mesh cylinder) {
        Transform scope = NewRoot(scene, "Scope").transform;
        scope.position = ScopePosition;
        scope.rotation = FacingCamera(ScopePosition);

        Material black = shared["LectureBlack"], dark = shared["LectureDarkSteel"], chrome = shared["LectureChrome"];
        Box("Case", scope, new Vector3(0f, ScopeFeet + ScopeHeight / 2, 0f), new Vector3(ScopeWidth, ScopeHeight, ScopeDepth), black);
        Box("Front", scope, new Vector3(0f, ScopeFeet + ScopeHeight / 2, -ScopeDepth / 2 - 0.002f),
            new Vector3(ScopeWidth - 0.006f, ScopeHeight - 0.006f, 0.004f), dark);
        Box("Handle", scope, new Vector3(0f, ScopeFeet + ScopeHeight + 0.006f, 0f), new Vector3(ScopeWidth * 0.6f, 0.006f, 0.02f), black);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            Cylinder("Foot", scope, 0.016f, 0f, ScopeFeet, black, cylinder).localPosition += new Vector3(x * (ScopeWidth / 2 - 0.02f), 0f, z * (ScopeDepth / 2 - 0.02f));
        }
        // the screen: a recess in near-black, the frame round it
        Box("ScreenFrame", scope, ScreenCentre + new Vector3(0f, 0f, 0.001f), new Vector3(ScreenWidth + 0.012f, ScreenHeight + 0.012f, 0.001f), black);
        Transform screen = Empty("Screen", scope, ScreenCentre);
        Transform face = Box("Face", screen, new Vector3(0f, 0f, 0.0003f), new Vector3(ScreenWidth, ScreenHeight, 0.0006f), Unlit("StirlingScreen", new Color(0.012f, 0.012f, 0.013f), false));
        face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform grid = Empty("Graticule", screen, new Vector3(0f, 0f, 0.0005f));     // behind the trace, on the face
        grid.gameObject.AddComponent<MeshFilter>();
        var gridRenderer = grid.gameObject.AddComponent<MeshRenderer>();
        gridRenderer.sharedMaterial = Unlit("StirlingGraticule", new Color(0.13f, 0.135f, 0.14f), true);
        gridRenderer.shadowCastingMode = ShadowCastingMode.Off;
        screen.gameObject.AddComponent<MeshFilter>();
        var phosphor = screen.gameObject.AddComponent<MeshRenderer>();
        phosphor.sharedMaterial = VertexAdditive("StirlingPhosphor", Color.white, null);
        phosphor.shadowCastingMode = ShadowCastingMode.Off;
        phosphor.receiveShadows = false;
        // the phase of the Vier-Takte tab, at the top of the screen, in the phosphor's grey
        Transform phaseHolder = Empty("PhaseHolder", screen, new Vector3(0f, ScreenHeight / 2 - 0.008f, -0.001f));
        TextMeshPro phase = NoirEditor.Label(phaseHolder, "Phase", "VERDICHTEN", new Color(0.8f, 0.83f, 0.85f), TMP_Settings.defaultFontAsset.material);
        phase.fontSize = 0.055f;
        phase.characterSpacing = 8f;
        phase.rectTransform.sizeDelta = new Vector2(ScreenWidth, 0.012f);
        var oscilloscope = screen.gameObject.AddComponent<Oscilloscope>();
        // the ideal cycle's isotherms named with their temperatures (Oscilloscope places them on the lines)
        TextMeshPro IsothermLabel(string name) {
            TextMeshPro t = NoirEditor.Label(screen, name, "<i>T</i>", new Color(0.72f, 0.74f, 0.76f), TMP_Settings.defaultFontAsset.material);
            t.fontSize = 0.045f;
            t.rectTransform.sizeDelta = new Vector2(0.05f, 0.01f);
            t.enabled = false;
            return t;
        }
        Set(oscilloscope, ("controller", controller), ("phaseLabel", phase), ("graticule", grid.GetComponent<MeshFilter>()),
            ("hotIsothermLabel", IsothermLabel("IsothermHot")), ("coldIsothermLabel", IsothermLabel("IsothermCold")));
        var o = new SerializedObject(oscilloscope);
        o.FindProperty("width").floatValue = ScreenWidth;
        o.FindProperty("height").floatValue = ScreenHeight;
        o.ApplyModifiedPropertiesWithoutUndo();

        // the axis letters on the bezel (static text: a plain holder at the place, the text at its origin)
        Color letter = new Color(0.62f, 0.64f, 0.66f);
        foreach ((string name, string text, Vector3 at) in new[] {
                     ("LetterV", "<i>V</i>", ScreenCentre + new Vector3(0f, -ScreenHeight / 2 - 0.013f, -0.0005f)),
                     ("LetterP", "<i>p</i>", ScreenCentre + new Vector3(-ScreenWidth / 2 - 0.014f, 0f, -0.0005f)) }) {
            Transform holder = Empty(name, scope, at);
            TextMeshPro t = NoirEditor.Label(holder, name, text, letter, TMP_Settings.defaultFontAsset.material);
            t.fontSize = 0.09f;
        }
        // knobs (two rows of three) and the two inputs, chrome
        for (int row = 0; row < 2; row++) {
            for (int col = 0; col < 3; col++) {
                var at = new Vector2(0.055f + 0.025f * col, ScopeFeet + 0.125f - 0.037f * row);
                Transform knob = Empty($"Knob{row}{col}", scope, new Vector3(at.x, at.y, 0f));
                CylinderZ("Cap", knob, 0.014f, -ScopeDepth / 2 - 0.014f, -ScopeDepth / 2 - 0.004f, Vector2.zero, dark, cylinder);   // chrome bloomed (2026-11-29)
                CylinderZ("Skirt", knob, 0.018f, -ScopeDepth / 2 - 0.006f, -ScopeDepth / 2 - 0.004f, Vector2.zero, dark, cylinder);
            }
        }
        foreach (float x in new[] { 0.07f, 0.095f }) {
            CylinderZ("Input", scope, 0.01f, -ScopeDepth / 2 - 0.012f, -ScopeDepth / 2 - 0.004f, new Vector2(x, ScopeFeet + 0.028f), dark, cylinder);
        }
        return scope;
    }


    // the twin dial thermometer (Carlo, 2026-11-28: the two reservoirs' temperatures came too short in the picture):
    // a black case with two dials, Kopf (−50 … 500 °C) and Kühlung (0 … 100 °C), needles and the exact value in each
    // dial's gap; thermocouple leads from a clip on the cap and one on the jacket to two posts on top. An instrument.
    private static void BuildThermometers(Scene scene, StirlingController controller, Dictionary<string, Material> shared,
                                          Mesh cylinder, Transform cables, float glassTop) {
        Transform root = NewRoot(scene, "Thermometers").transform;
        root.position = ThermometerPosition;
        root.rotation = FacingCamera(ThermometerPosition);
        root.localScale = Vector3.one * 1.35f;                                   // the dials were small from the start view
        Material black = shared["LectureBlack"], dark = shared["LectureDarkSteel"], chrome = shared["LectureChrome"];
        Material faceMaterial = Unlit("StirlingScreen", new Color(0.012f, 0.012f, 0.013f), false);
        Material tickMaterial = Unlit("StirlingDialTicks", new Color(0.55f, 0.56f, 0.58f), true);
        Material needleMaterial = Unlit("StirlingNeedle", new Color(0.92f, 0.92f, 0.92f), true);   // just under the bloom
        Material text = TMP_Settings.defaultFontAsset.material;
        float centreY = ScopeFeet + GaugeHeight / 2;
        Box("Case", root, new Vector3(0f, centreY, 0f), new Vector3(GaugeWidth, GaugeHeight, GaugeDepth), black);
        Box("Front", root, new Vector3(0f, centreY, -GaugeDepth / 2 - 0.001f), new Vector3(GaugeWidth - 0.006f, GaugeHeight - 0.006f, 0.002f), dark);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            Cylinder("Foot", root, 0.012f, 0f, ScopeFeet, black, cylinder).localPosition += new Vector3(x * (GaugeWidth / 2 - 0.015f), 0f, z * (GaugeDepth / 2 - 0.012f));
        }
        Mesh bezelMesh = StoreMesh(Tube(DialRadius, DialRadius + 0.003f, -0.004f, 0.0005f, 96, true), "DialBezel");

        var dials = new[] {
            ("Head", "KOPF", Thermometer.Point.Head, -50f, 500f, 100f, 25f, -0.036f),
            ("Cold", "KÜHLUNG", Thermometer.Point.ColdEnd, 0f, 100f, 20f, 5f, 0.036f),
        };
        var sockets = new List<Vector3>();
        foreach ((string name, string title, Thermometer.Point point, float min, float max, float major, float minor, float x) in dials) {
            Transform dial = Empty("Dial" + name, root, new Vector3(x, centreY - 0.005f, -GaugeDepth / 2 - 0.0025f));
            CylinderZ("Face", dial, 2 * DialRadius, 0f, 0.0005f, Vector2.zero, faceMaterial, cylinder);
            Transform bezel = Empty("Bezel", dial, Vector3.zero);
            bezel.localRotation = Quaternion.Euler(90f, 0f, 0f);                // the tube's y along the dial's z
            AddMesh(bezel, bezelMesh, chrome);
            Transform ticks = Empty("Ticks", dial, new Vector3(0f, 0f, -0.0003f));
            AddMesh(ticks, StoreMesh(DialTicks(min, max, major, minor, 270f), "DialTicks" + name), tickMaterial);
            ticks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (float v = Mathf.Ceil(min / major) * major; v <= max + 1e-3f; v += major) {
                float a = Thermometer.NeedleAngle(v, min, max, 270f) * Mathf.Deg2Rad;
                Transform holder = Empty($"Number{v:0}", dial, new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f) * (0.62f * DialRadius) + new Vector3(0f, 0f, -0.0005f));
                TextMeshPro number = NoirEditor.Label(holder, "Number", $"{v:0}", new Color(0.6f, 0.62f, 0.64f), text);
                number.fontSize = 0.028f;
            }
            Transform readoutHolder = Empty("ReadoutHolder", dial, new Vector3(0f, -0.62f * DialRadius, -0.0005f));
            TextMeshPro readout = NoirEditor.Label(readoutHolder, "Readout", "20 °C", new Color(0.85f, 0.86f, 0.88f), text);
            readout.fontSize = 0.045f;
            Transform titleHolder = Empty("TitleHolder", dial, new Vector3(0f, DialRadius + 0.0075f, -0.0005f));
            TextMeshPro caption = NoirEditor.Label(titleHolder, "Title", title, new Color(0.6f, 0.62f, 0.64f), text);
            caption.fontSize = 0.035f;
            caption.characterSpacing = 8f;
            Transform needle = Empty("Needle", dial, new Vector3(0f, 0f, -0.0012f));
            Box("Pointer", needle, new Vector3(0f, 0.35f * DialRadius, 0f), new Vector3(0.0012f, 1.0f * DialRadius, 0.0004f), needleMaterial)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            CylinderZ("Hub", needle, 0.004f, -0.0018f, 0f, Vector2.zero, chrome, cylinder);

            var gauge = dial.gameObject.AddComponent<Thermometer>();
            Set(gauge, ("controller", controller), ("needle", needle), ("readout", readout));
            var so = new SerializedObject(gauge);
            so.FindProperty("point").enumValueIndex = (int)point;
            so.FindProperty("minCelsius").floatValue = min;
            so.FindProperty("maxCelsius").floatValue = max;
            so.ApplyModifiedPropertiesWithoutUndo();

            // a socket on the back, low, for the lead (posts on top made the leads hang through the air)
            CylinderZ("Socket" + name, root, 0.007f, GaugeDepth / 2, GaugeDepth / 2 + 0.006f, new Vector2(x, ScopeFeet + 0.015f), dark, cylinder);
            sockets.Add(root.TransformPoint(new Vector3(x, ScopeFeet + 0.015f, GaugeDepth / 2 + 0.006f)));
        }

        // thermocouple clips on the back right of the cap and the jacket; the leads drop straight down behind the cylinder
        // (out of the energy arrows' way), lie on the base plate and run over the floor to the instrument's back
        // (Carlo's screenshots, 2026-11-29: hung from posts on top, they swung through the air across Q_C)
        Vector3 back = new Vector3(1f, 0f, 1f).normalized, side = new Vector3(-back.z, 0f, back.x);
        float plateTop = 0.021f;
        List<Vector3> Lead(Vector3 clip, float offset, Vector3 socket) {
            Vector3 drop = back * 0.075f + side * offset;                       // the vertical run, beside the column
            Vector3 top = drop + Vector3.up * (clip.y - 0.015f), low = drop + Vector3.up * (plateTop + 0.012f);
            Vector3 edge = new Vector3(0.165f, plateTop + 0.001f, drop.z - 0.01f);
            return Join(Bezier(clip, clip + back * 0.02f, top + Vector3.up * 0.012f, top, 12),
                        Bezier(top, top + Vector3.down * 0.05f, low + Vector3.up * 0.05f, low, 8),
                        Bezier(low, drop + Vector3.up * plateTop, edge - new Vector3(0.05f, 0f, 0f), edge, 16),
                        Bezier(edge, edge + new Vector3(0.03f, -0.015f, 0f), socket + (socket - root.position).normalized * 0.06f + Vector3.down * 0.01f, socket, 24));
        }
        Vector3 headClip = back * 0.039f + Vector3.up * (glassTop + 0.006f);
        Vector3 jacketClip = back * (JacketInner + JacketWall + 0.004f) + Vector3.up * (JacketTop - 0.008f);
        Box("ThermocoupleHead", cables, headClip, new Vector3(0.008f, 0.006f, 0.008f), dark).localRotation = Quaternion.LookRotation(back);
        Box("ThermocoupleJacket", cables, jacketClip, new Vector3(0.008f, 0.008f, 0.006f), dark).localRotation = Quaternion.LookRotation(back);
        AddMesh(Empty("LeadHead", cables, Vector3.zero), StoreMesh(TubeAlong(Lead(headClip + back * 0.004f, -0.004f, sockets[0]), 0.0015f, 6), "ThermocoupleLeadHead"), black);
        AddMesh(Empty("LeadJacket", cables, Vector3.zero), StoreMesh(TubeAlong(Lead(jacketClip + back * 0.004f, 0.004f, sockets[1]), 0.0015f, 6), "ThermocoupleLeadJacket"), black);
    }

    // the dial's scale: a tick every `minor`, longer every `major`, longest at 0 °C (the frost line), flat quads at the
    // needle's angles (Thermometer.NeedleAngle); both faces are drawn by the material
    private static Mesh DialTicks(float min, float max, float major, float minor, float sweep) {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (float t = min; t <= max + 1e-3f; t += minor) {
            bool zero = Mathf.Abs(t) < 1e-3f;
            bool isMajor = zero || Mathf.Abs(Mathf.Repeat(t, major)) < 1e-3f;
            float a = Thermometer.NeedleAngle(t, min, max, sweep) * Mathf.Deg2Rad;
            var dir = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f);
            var across = new Vector3(dir.y, -dir.x, 0f) * ((isMajor ? 0.0009f : 0.0005f) / 2);
            float outer = 0.92f * DialRadius, inner = outer - (zero ? 0.008f : isMajor ? 0.006f : 0.0035f);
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
        Transform engine = FindInScene(scene, "Engine");
        Transform scopeScreen = FindInScene(scene, "Scope/Screen");
        if (engine == null || scopeScreen == null) {
            Fail("Run Stirling → 1 Build engine first (the scene needs Engine and Scope).");
            return false;
        }
        Transform old = engine.Find("Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var controller = engine.GetComponent<StirlingController>();
        var g = new StirlingGeometry();
        float yHead = (float)g.HeadHeight;
        Transform helpers = Empty("Helpers", engine, Vector3.zero);

        // the gas: a particle system that only draws (GasMotes sets the particles), in the engine's local space
        Transform gasObject = Empty("Gas", helpers, Vector3.zero);
        var system = gasObject.gameObject.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.startLifetime = 1e6f;
        main.startSpeed = 0f;
        main.startSize = 0.0026f;
        main.maxParticles = 2000;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var gasRenderer = gasObject.GetComponent<ParticleSystemRenderer>();
        gasRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        gasRenderer.sharedMaterial = VertexAdditive("StirlingMote", Color.white, DotTexture());
        gasRenderer.shadowCastingMode = ShadowCastingMode.Off;
        gasRenderer.receiveShadows = false;
        gasRenderer.maxParticleSize = 0.05f;
        var motes = gasObject.gameObject.AddComponent<GasMotes>();
        Set(motes, ("controller", controller));
        var gm = new SerializedObject(motes);
        gm.FindProperty("count").intValue = 900;                               // faint: 1400 at 0.55 read as a solid white fill
        gm.FindProperty("size").floatValue = 0.0018f;
        gm.FindProperty("brightness").floatValue = 0.1f;
        gm.ApplyModifiedPropertiesWithoutUndo();

        // the energy flow: three flat arrows; anchors at the head, the jacket and the piston (into the gas positive)
        Transform energy = Empty("Energy", helpers, Vector3.zero);
        Transform labels = Empty("Labels", helpers, Vector3.zero);
        Material labelMaterial = NoirEditor.LabelOverlayMaterial(MaterialFolder + "/StirlingLabel.mat", Color.clear);
        var flow = energy.gameObject.AddComponent<EnergyFlow>();
        var f = new SerializedObject(flow);
        f.FindProperty("controller").objectReferenceValue = controller;
        f.FindProperty("length").floatValue = 0.07f;                           // smaller: they competed with the engine
        f.FindProperty("metresPerWatt").floatValue = 1.5e-4f;
        f.FindProperty("minWidth").floatValue = 0.0012f;
        f.FindProperty("labelGap").floatValue = 0.012f;
        void FlowArrow(string key, string name, Vector3 anchor, Vector3 outward, Color color, float intensity, string symbol) {
            Transform arrow = Empty(name, energy, Vector3.zero);
            arrow.gameObject.AddComponent<MeshFilter>();
            var r = arrow.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = VertexAdditive("StirlingFlow" + name, color * intensity, null);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Transform at = Empty(name + "Anchor", energy, anchor);
            TextMeshPro label = NoirEditor.Label(labels, "Label" + name, symbol, color, labelMaterial);
            label.fontSize = 0.2f;                                            // was 0.35: as large as the cylinder
            label.fontStyle = FontStyles.Bold;
            label.UpdateMeshPadding();
            SerializedProperty p = f.FindProperty(key);
            p.FindPropertyRelative("mesh").objectReferenceValue = arrow.GetComponent<MeshFilter>();
            p.FindPropertyRelative("anchor").objectReferenceValue = at;
            p.FindPropertyRelative("outward").vector3Value = outward;
            p.FindPropertyRelative("label").objectReferenceValue = label;
        }
        // warm for the heat at the head (the coil's hue, "warm = hot"), light grey at the cold end, white for the work
        // all three on the right, away from the oscilloscope and the pressure line (which leaves the cap to the left)
        FlowArrow("hot", "Hot", new Vector3(0.036f, yHead - 0.01f, 0f), new Vector3(1f, 0.6f, 0f), new Color(1f, 0.5f, 0.2f), 0.4f, "<i>Q</i><sub>H</sub>");
        FlowArrow("cold", "Cold", new Vector3(JacketInner + JacketWall + 0.002f, (JacketBottom + JacketTop) / 2, 0f), new Vector3(1f, 0.2f, 0f), LightGrey, 0.3f, "<i>Q</i><sub>C</sub>");
        FlowArrow("work", "Work", new Vector3(0.032f, (float)g.PistonTopHeight(0) - 0.02f, -0.03f), new Vector3(0.75f, -0.65f, 0f), White, 0.45f, "<i>W</i>");
        f.ApplyModifiedPropertiesWithoutUndo();

        var board = helpers.gameObject.AddComponent<StirlingHelpers>();
        Set(board, ("controller", controller), ("gas", motes), ("scope", scopeScreen.GetComponent<Oscilloscope>()),
            ("energy", energy.gameObject), ("labels", labels.gameObject));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Stirling helpers added.");
        return true;
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform engine = FindInScene(scene, "Engine");
        Transform helpers = engine != null ? engine.Find("Helpers") : null;
        Transform screen = FindInScene(scene, "Scope/Screen");
        if (helpers == null || screen == null) {
            Fail("Run Stirling → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        // (no ?? here: a missing component is Unity's fake null in the editor)
        var simTime = Ensure<SimulationTime>(go);
        var bridge = Ensure<StirlingBridge>(go);
        var sound = Ensure<StirlingSound>(go);
        var views = Ensure<StirlingViews>(go);
        var controller = engine.GetComponent<StirlingController>();
        Transform cameraObject = FindInScene(scene, "Main Camera");

        Set(sound, ("controller", controller));
        Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("orbitTarget", FindInScene(scene, "ViewTarget")), ("screen", screen));
        Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<StirlingHelpers>()),
            ("scope", screen.GetComponent<Oscilloscope>()), ("sound", sound), ("views", views), ("simTime", simTime));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses StirlingBridge.");
        return true;
    }


    // ---- parts ----

    private static GameObject NewRoot(Scene scene, string name) {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    private static Transform Empty(string name, Transform parent, Vector3 localPosition) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go.transform;
    }

    private static Transform Primitive(PrimitiveType type, string name, Transform parent, Material material) {
        GameObject go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());                   // no physics engine involved
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go.transform;
    }

    // smooth cylinder along local y from y0 to y1 (the mesh spans −1 … 1, so scale.y is half the length)
    private static Transform Cylinder(string name, Transform parent, float diameter, float y0, float y1, Material material, Mesh mesh) {
        Transform t = Primitive(PrimitiveType.Cylinder, name, parent, material);
        t.GetComponent<MeshFilter>().sharedMesh = mesh;
        t.localPosition = new Vector3(0f, (y0 + y1) / 2, 0f);
        t.localScale = new Vector3(diameter, (y1 - y0) / 2, diameter);
        return t;
    }

    // smooth cylinder along local z from z0 to z1, its axis through (x, y)
    private static Transform CylinderZ(string name, Transform parent, float diameter, float z0, float z1, Vector2 axis, Material material, Mesh mesh) {
        Transform t = Primitive(PrimitiveType.Cylinder, name, parent, material);
        t.GetComponent<MeshFilter>().sharedMesh = mesh;
        t.localRotation = Quaternion.Euler(90f, 0f, 0f);                       // y → z
        t.localPosition = new Vector3(axis.x, axis.y, (z0 + z1) / 2);
        t.localScale = new Vector3(diameter, (z1 - z0) / 2, diameter);
        return t;
    }

    private static Transform Box(string name, Transform parent, Vector3 centre, Vector3 size, Material material) {
        Transform t = Primitive(PrimitiveType.Cube, name, parent, material);
        t.localPosition = centre;
        t.localScale = size;
        return t;
    }

    private static void AddMesh(Transform t, Mesh mesh, Material material) {
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static T Ensure<T>(GameObject go) where T : Component {
        T c = go.GetComponent<T>();
        if (c == null) c = go.AddComponent<T>();
        return c;
    }

    private static void Set(Object component, params (string name, Object value)[] references) {
        var so = new SerializedObject(component);
        foreach ((string name, Object value) in references) so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetFloats(Object component, params (string name, float value)[] values) {
        var so = new SerializedObject(component);
        foreach ((string name, float value) in values) so.FindProperty(name).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(SerializedObject so, string property, Object[] items) {
        SerializedProperty p = so.FindProperty(property);
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }


    // ---- meshes ----

    // a tube along y: outer wall (normals out), inner wall (normals in), and flat annular ends if `ends`
    private static Mesh Tube(float rInner, float rOuter, float y0, float y1, int segments, bool ends) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        void Wall(float r, bool outward) {
            int start = v.Count;
            for (int i = 0; i <= segments; i++) {
                float a = 2 * Mathf.PI * i / segments;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(radial * r + Vector3.up * y0);
                v.Add(radial * r + Vector3.up * y1);
                n.Add(outward ? radial : -radial);
                n.Add(outward ? radial : -radial);
                uv.Add(new Vector2((float)i / segments, 0f));
                uv.Add(new Vector2((float)i / segments, 1f));
            }
            for (int i = 0; i < segments; i++) {
                int b = start + 2 * i;
                if (outward) tri.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                else tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
        }
        void End(float y, bool up) {
            int start = v.Count;
            for (int i = 0; i <= segments; i++) {
                float a = 2 * Mathf.PI * i / segments;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(radial * rInner + Vector3.up * y);
                v.Add(radial * rOuter + Vector3.up * y);
                n.Add(up ? Vector3.up : Vector3.down);
                n.Add(up ? Vector3.up : Vector3.down);
                uv.Add(new Vector2((float)i / segments, 0f));
                uv.Add(new Vector2((float)i / segments, 1f));
            }
            for (int i = 0; i < segments; i++) {
                int b = start + 2 * i;                                          // inner_i, outer_i, inner_i+1, outer_i+1
                if (up) tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
                else tri.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
        }
        Wall(rOuter, true);
        Wall(rInner, false);
        if (ends) {
            End(y1, true);
            End(y0, false);
        }
        var mesh = new Mesh { name = "Tube" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // a flat ring in the x-y plane, both faces (one set facing −z, one +z, `thickness` apart); UV u from inner (0) to
    // outer (1), for the blur texture
    private static Mesh Annulus(float rInner, float rOuter, float thickness, int segments) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        foreach (float side in new[] { -1f, 1f }) {
            int start = v.Count;
            for (int i = 0; i <= segments; i++) {
                float a = 2 * Mathf.PI * i / segments;
                var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v.Add(radial * rInner + Vector3.forward * side * thickness / 2);
                v.Add(radial * rOuter + Vector3.forward * side * thickness / 2);
                n.Add(Vector3.forward * side);
                n.Add(Vector3.forward * side);
                uv.Add(new Vector2(0f, (float)i / segments));
                uv.Add(new Vector2(1f, (float)i / segments));
            }
            for (int i = 0; i < segments; i++) {
                int b = start + 2 * i;
                if (side < 0) tri.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                else tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
        }
        var mesh = new Mesh { name = "Annulus" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // a round tube along a path (wire, cable, hose), rotation-minimising frames
    private static Mesh TubeAlong(List<Vector3> path, float radius, int sides) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        Vector3 tangent = (path[1] - path[0]).normalized;
        Vector3 normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        for (int k = 0; k < path.Count; k++) {
            Vector3 next = k < path.Count - 1 ? path[k + 1] - path[k] : path[k] - path[k - 1];
            Vector3 t = k == 0 ? next.normalized : (next.normalized + (path[k] - path[k - 1]).normalized).normalized;
            normal = Vector3.ProjectOnPlane(normal, t).normalized;              // carry the frame along
            Vector3 binormal = Vector3.Cross(t, normal);
            for (int s = 0; s <= sides; s++) {
                float a = 2 * Mathf.PI * s / sides;
                Vector3 radial = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                v.Add(path[k] + radial * radius);
                n.Add(radial);
            }
        }
        int ring = sides + 1;
        for (int k = 0; k < path.Count - 1; k++) {
            for (int s = 0; s < sides; s++) {
                int a = k * ring + s, b = a + ring;
                tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        }
        // caps: a centre point at each end
        foreach ((int k, bool start) in new[] { (0, true), (path.Count - 1, false) }) {
            int centre = v.Count;
            Vector3 t = start ? (path[0] - path[1]).normalized : (path[k] - path[k - 1]).normalized;
            v.Add(path[k]);
            n.Add(t);
            for (int s = 0; s < sides; s++) {
                int a = k * ring + s;
                if (start) tri.AddRange(new[] { centre, a + 1, a });
                else tri.AddRange(new[] { centre, a, a + 1 });
            }
        }
        var mesh = new Mesh { name = "TubeAlong" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // the coil's wire: a lead down from the cap, the helix, a lead back up (both leads at the terminals' x)
    private static List<Vector3> CoilPath(float yHead) {
        var path = new List<Vector3>();
        float top = yHead - 0.0015f, bottom = yHead - 0.0105f;
        path.Add(new Vector3(-0.015f, yHead + 0.003f, 0f));
        path.Add(new Vector3(-0.015f, top + 0.0005f, 0f));
        int steps = Mathf.RoundToInt(CoilTurns * 48);
        for (int i = 0; i <= steps; i++) {
            float s = (float)i / steps;
            float a = Mathf.PI + 2 * Mathf.PI * CoilTurns * s;                  // starts at −x, ends at +x
            path.Add(new Vector3(CoilRadius * Mathf.Cos(a), Mathf.Lerp(top, bottom, s), CoilRadius * Mathf.Sin(a)));
        }
        path.Add(new Vector3(0.015f, bottom + 0.002f, 0f));
        path.Add(new Vector3(0.015f, yHead + 0.003f, 0f));
        return path;
    }

    // pieces of a path joined, without the repeated point where one ends and the next begins
    private static List<Vector3> Join(params List<Vector3>[] parts) {
        var path = new List<Vector3>();
        foreach (List<Vector3> part in parts) {
            foreach (Vector3 p in part) {
                if (path.Count == 0 || (p - path[path.Count - 1]).sqrMagnitude > 1e-10f) path.Add(p);
            }
        }
        return path;
    }

    private static List<Vector3> Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int n) {
        var points = new List<Vector3>(n + 1);
        for (int i = 0; i <= n; i++) {
            float t = (float)i / n, u = 1 - t;
            points.Add(u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3);
        }
        return points;
    }

    // the flat belt round both pulleys: the convex hull of the two circles, extruded along z (width) with a thickness
    private static Mesh Belt(Vector2 c1, float r1, Vector2 c2, float r2, float z, float width, float thickness) {
        var points = new List<Vector2>();
        for (int i = 0; i < 180; i++) {
            float a = 2 * Mathf.PI * i / 180;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            points.Add(c1 + d * r1);
            points.Add(c2 + d * r2);
        }
        List<Vector2> hull = ConvexHull(points);
        var path = new List<Vector3>();
        foreach (Vector2 p in hull) path.Add(new Vector3(p.x, p.y, z));
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        int count = path.Count;
        Vector2 centre = 0.5f * (c1 + c2);
        for (int i = 0; i < count; i++) {
            Vector3 p = path[i];
            Vector3 next = path[(i + 1) % count], prev = path[(i + count - 1) % count];
            Vector3 along = (next - prev).normalized;
            Vector3 outward = Vector3.Cross(along, Vector3.forward).normalized;
            if (Vector3.Dot(outward, p - new Vector3(centre.x, centre.y, z)) < 0) outward = -outward;
            foreach ((Vector3 offset, Vector3 normal) in new[] {
                         (outward * thickness / 2 + Vector3.back * width / 2, outward), (outward * thickness / 2 + Vector3.forward * width / 2, outward),
                         (-outward * thickness / 2 + Vector3.forward * width / 2, -outward), (-outward * thickness / 2 + Vector3.back * width / 2, -outward) }) {
                v.Add(p + offset);
                n.Add(normal);
            }
        }
        for (int i = 0; i < count; i++) {
            int a = 4 * i, b = 4 * ((i + 1) % count);
            for (int s = 0; s < 4; s++) {
                int s1 = (s + 1) % 4;
                tri.AddRange(new[] { a + s, b + s, b + s1, a + s, b + s1, a + s1 });
                tri.AddRange(new[] { a + s, b + s1, b + s, a + s, a + s1, b + s1 });   // both faces: no winding to get wrong
            }
        }
        var mesh = new Mesh { name = "Belt" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Andrew's monotone chain, counter-clockwise
    private static List<Vector2> ConvexHull(List<Vector2> points) {
        points.Sort((p, q) => p.x != q.x ? p.x.CompareTo(q.x) : p.y.CompareTo(q.y));
        float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        var hull = new List<Vector2>();
        for (int pass = 0; pass < 2; pass++) {
            int start = hull.Count;
            for (int k = 0; k < points.Count; k++) {
                Vector2 p = pass == 0 ? points[k] : points[points.Count - 1 - k];
                while (hull.Count >= start + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
        }
        return hull;
    }

    // a generated mesh as an asset (the scene refers to it); an existing asset is overwritten in place, so references stay
    private static Mesh StoreMesh(Mesh built, string name) {
        string path = $"{MeshFolder}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) {
            built.name = name;
            AssetDatabase.CreateAsset(built, path);
            return built;
        }
        existing.Clear();
        existing.indexFormat = built.vertexCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        existing.SetVertices(built.vertices);
        existing.SetNormals(built.normals);
        if (built.uv.Length > 0) existing.SetUVs(0, built.uv);
        existing.SetTriangles(built.triangles, 0);
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(built);
        return existing;
    }


    // ---- materials and textures (the shared metals come from NoirEditor.LectureMaterials) ----

    private static Material LoadOrCreate(string name, string shader) {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) {
            mat = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find(shader);
        return mat;
    }

    // URP/Unlit opaque (× nothing: below 1 stays under the bloom); `bothFaces` for flat marks seen from either side
    private static Material Unlit(string name, Color color, bool bothFaces) {
        Material mat = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Cull", bothFaces ? (float)CullMode.Off : (float)CullMode.Back);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Glass and water: URP/Lit, transparent with the specular kept at full strength (premultiplied: the faint base
    // colour is scaled by alpha, highlights and reflections are not). So the glass is nearly invisible face-on and
    // shows as sharp highlights of the spot and the coil and a Fresnel rim from the studio reflections at its edges:
    // no refraction, a thin dark glass (stirling_plan.md §4.2, the scene's highest risk: prototype and tune on
    // screenshots).
    private static Material Transparent(string name, Color color, float smoothness, bool keepSpecular) {
        Material mat = LoadOrCreate(name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);                                             // Alpha; see NoirBuild.Transparent
        mat.SetFloat("_BlendModePreserveSpecular", keepSpecular ? 1f : 0f);
        mat.SetFloat("_SrcBlend", keepSpecular ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_AlphaClip", 0f);
        mat.SetFloat("_Cull", (float)CullMode.Back);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (keepSpecular) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON"); else mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.SetColor("_EmissionColor", Color.black);
        mat.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // additive with vertex colours (the phosphor, the motes, the energy arrows): a copy of the Kreisel's trail material
    // (URP Particles/Unlit, which takes the vertex colour), set to additive, both faces, no depth write
    private static Material VertexAdditive(string name, Color color, Texture2D texture) {
        string path = $"{MaterialFolder}/{name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null) {
            AssetDatabase.CopyAsset($"{SharedMaterialFolder}/TrailWhite.mat", path);
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);                                             // additive
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.SetTexture("_BaseMap", texture);
        Color c = color;
        c.a = 1f;
        mat.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // the blurred flywheel: URP/Lit, alpha-blended, cast iron's colour, lit like the spokes; alpha from the radial
    // texture (the share of the circle the smeared spokes cover) × FlywheelBlur's amount
    private static Material BlurMaterial() {
        Material mat = Transparent("StirlingFlywheelBlur", new Color32(105, 107, 113, 255), 0.45f, false);
        mat.SetFloat("_Metallic", 0.55f);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.SetTexture("_BaseMap", BlurTexture());
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // frost: URP/Lit, alpha-clipped against a noise texture; Frost lowers the cutoff as it grows
    private static Material FrostMaterial() {
        Material mat = LoadOrCreate("StirlingFrost", "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", new Color(0.9f, 0.92f, 0.94f, 1f));
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.25f);
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_AlphaClip", 1f);
        mat.SetFloat("_Cutoff", 1f);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        mat.renderQueue = (int)RenderQueue.AlphaTest;
        mat.SetTexture("_BaseMap", FrostTexture());
        mat.SetTextureScale("_BaseMap", new Vector2(3f, 1f));
        mat.SetFloat("_Cull", (float)CullMode.Back);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D StoreTexture(string name, int w, int h, System.Func<int, int, Color> pixel, TextureWrapMode wrap) {
        string path = $"{TextureFolder}/{name}.asset";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        bool isNew = tex == null || tex.width != w || tex.height != h;
        if (isNew) {
            if (tex != null) AssetDatabase.DeleteAsset(path);
            tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name };
        }
        tex.wrapMode = wrap;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, pixel(x, y));
        tex.Apply(true);
        if (isNew) AssetDatabase.CreateAsset(tex, path);
        else EditorUtility.SetDirty(tex);
        return tex;
    }

    // a soft round dot for the motes
    private static Texture2D DotTexture() => StoreTexture("MoteDot", 32, 32, (x, y) => {
        float dx = (x + 0.5f) / 16f - 1f, dy = (y + 0.5f) / 16f - 1f;
        float a = Mathf.Exp(-4f * (dx * dx + dy * dy)) * Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
        return new Color(1f, 1f, 1f, a);
    }, TextureWrapMode.Clamp);

    // the smeared spokes' cover along the radius (u: rim-inner 0 → 1): spokes × width / circumference
    private static Texture2D BlurTexture() => StoreTexture("FlywheelBlur", 256, 4, (x, y) => {
        float r = Mathf.Lerp(0.018f, FlywheelRadius - 0.019f, x / 255f);
        float cover = Spokes * 0.012f / (2 * Mathf.PI * r);
        return new Color(1f, 1f, 1f, Mathf.Clamp01(cover));
    }, TextureWrapMode.Clamp);

    // frost: fractal value noise in alpha (the crystals grow from its peaks), white
    private static Texture2D FrostTexture() {
        var random = new System.Random(11);
        const int size = 256;
        var grids = new List<float[,]>();
        foreach (int cells in new[] { 8, 16, 32, 64, 128 }) {
            var grid = new float[cells + 1, cells + 1];
            for (int i = 0; i <= cells; i++) for (int j = 0; j <= cells; j++) grid[i, j] = (float)random.NextDouble();
            for (int i = 0; i <= cells; i++) { grid[i, cells] = grid[i, 0]; grid[cells, i] = grid[0, i]; }     // tiles
            grids.Add(grid);
        }
        return StoreTexture("FrostNoise", size, size, (x, y) => {
            float value = 0f, amplitude = 0.5f, total = 0f;
            foreach (float[,] grid in grids) {
                int cells = grid.GetLength(0) - 1;
                float gx = (float)x / size * cells, gy = (float)y / size * cells;
                int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
                float fx = Mathf.SmoothStep(0f, 1f, gx - ix), fy = Mathf.SmoothStep(0f, 1f, gy - iy);
                float v = Mathf.Lerp(Mathf.Lerp(grid[ix, iy], grid[ix + 1, iy], fx), Mathf.Lerp(grid[ix, iy + 1], grid[ix + 1, iy + 1], fx), fy);
                value += amplitude * v;
                total += amplitude;
                amplitude *= 0.55f;
            }
            float a = Mathf.Clamp01((value / total - 0.2f) / 0.6f);
            return new Color(1f, 1f, 1f, a);
        }, TextureWrapMode.Repeat);
    }


    // ---- assets and lookup ----

    private static void EnsureFolders() {
        foreach (string sub in new[] { "Materials", "Meshes", "Textures" }) {
            if (!AssetDatabase.IsValidFolder($"{Folder}/{sub}")) AssetDatabase.CreateFolder(Folder, sub);
        }
    }

    private static Transform FindInScene(Scene scene, string path) => NoirEditor.FindInScene(scene, path);
}
