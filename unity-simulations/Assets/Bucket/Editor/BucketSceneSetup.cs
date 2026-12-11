using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// Newtons Eimer (bucket_plan.md): a glass of pearl-grey liquid on a turntable, driven by a belt from a motor, noir.
// BucketScene.unity started as a file copy of StirlingScene.unity (camera with rim light, key light, volume, snow); the
// steps below take out the Stirling-Motor and build the bucket from primitives and generated meshes (NoirBuild). They
// stay rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   Bucket → 1 Build apparatus    removes the Stirling's objects; the Room with floor, base, bearing column, turntable
//                                 with glass (graduation rings, red rest mark), motor with belt, tachometer with its
//                                 cable, the float, the liquid (surface and side), the liquid mirror's lamp, stand and
//                                 screen; light (reparented under the Room: it turns with the lab), camera, snow (off).
//   Bucket → 2 Add helpers        the flakes and dye (under the Room), the ideal paraboloid, the velocity profile, the
//                                 forces with labels, the mirror's rays and spot; the switchboard
//   Bucket → 3 Use web bridge     BucketBridge, SimulationTime and the views on the WebBridge object
//   Bucket → Set up everything    all three in order (also BucketSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up, the bucket's axis the world's y axis; the camera in front (−z), a little from the left. The motor
// stands behind on the right, the tachometer in front on the right, the mirror's stand behind on the left.
// The Room is the root of everything turning in the bucket's frame (BucketController sits on it); the helpers at the
// world's origin are drawn in the plane facing the camera and stay out of it.
public static class BucketSceneSetup {
    private const string Folder = "Assets/Bucket";
    private const string ScenePath = "Assets/Bucket/BucketScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";
    private const string MarkerPath = "Assets/Shared/Materials/Marker.mat";

    private const float CameraDistance = 0.68f;                                 // the 60° view of the Stirling's camera
    private const float FloorRadius = 1.0f;                                     // ≈ 1.4 camera distances (shared palette)
    private const float CameraYaw = -8f, CameraPitch = 20f;                   // low: the surface's profile through the glass
    private static readonly Vector3 ViewTarget = new Vector3(0.03f, 0.25f, 0f);

    // the bucket (m); radius and fill from BucketParameters
    private const float GlassWall = 0.004f, GlassFloor = 0.008f;
    private const float GlassBottom = 0.150f, GlassTop = 0.430f;
    private const float LiquidBottom = GlassBottom + GlassFloor;                // 0.158
    // base, bearing, turntable
    private const float BaseTop = 0.02f;
    private const float ColumnTop = 0.105f;
    private const float PulleyBottom = 0.112f, PulleyTop = 0.124f, PulleyDiameter = 0.11f;
    private const float DiscBottom = 0.128f, DiscDiameter = 0.30f;
    private const float BeltY = 0.118f;
    // the motor, behind on the right; pulley ratio 0.11 / 0.05 = 2.2 (the controller's motorRatio)
    private static readonly Vector2 MotorAxis = new Vector2(0.22f, 0.12f);
    private const float MotorDiameter = 0.09f, MotorPulleyDiameter = 0.05f;
    // the tachometer's box, in front on the right
    private static readonly Vector3 ControlPosition = new Vector3(0.40f, 0f, -0.12f);
    private const float BoxWidth = 0.12f, BoxHeight = 0.11f, BoxDepth = 0.08f, Feet = 0.01f, DialRadius = 0.032f;
    // the liquid mirror: lamp over the axis, a stand behind on the left with an arm carrying the screen
    private static readonly Vector2 StandAt = new Vector2(-0.26f, 0.15f);
    private const float LampBottom = 1.21f, LampTop = 1.30f, LampDiameter = 0.23f;
    private const float ArmHeight = 0.56f;
    private const float ScreenRadius = 0.012f;

    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32 Red = new Color32(224, 25, 47, 255);       // the collection's vector red
    private static readonly Color32 Grey = new Color32(150, 152, 158, 255);


    [MenuItem("Bucket/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("Bucket/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Bucket/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Bucket/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod BucketSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        if (Application.isBatchMode) Debug.LogError("BucketSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Bucket scene", message, "OK");
    }


    // ---- 1 ----

    private static bool BuildApparatus(Scene scene) {
        // the key light lives under the Room (it turns with the lab): take it out before the Room goes
        Transform keyObject = NoirEditor.FindInScene(scene, "Room/KeyLight");
        if (keyObject != null) {
            keyObject.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(keyObject.gameObject, scene);
        }
        // everything but camera, light, volume and snow (the Stirling's objects on the first run, the Room after)
        var keep = new HashSet<string> { "Main Camera", "KeyLight", "Global Volume", "Snow", "Snow (fast)" };
        foreach (GameObject root in scene.GetRootGameObjects()) {
            if (!keep.Contains(root.name)) Object.DestroyImmediate(root);
        }

        var b = new NoirBuild(Folder);
        var p = new BucketParameters();
        float radius = (float)p.Radius, outer = radius + GlassWall;
        float restLevel = LiquidBottom + (float)p.FillDepth;

        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        Material steel = shared["LectureSteel"], dark = shared["LectureDarkSteel"], iron = shared["LectureCastIron"],
                 black = shared["LectureBlack"];
        Material marker = AssetDatabase.LoadAssetAtPath<Material>(MarkerPath);
        Material glass = b.Transparent("BucketGlass", new Color(0.55f, 0.58f, 0.6f, 0.05f), 0.95f, true);
        // no environment reflections, only the lights' highlights (the Galton-Brett's glass): the studio cubemap in the
        // curved glass made it a milky grey shell that hid the ink, from above a white inner wall (Carlo, 2026-12-06)
        glass.SetFloat("_EnvironmentReflections", 0f);
        glass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(glass);
        Material liquidMaterial = Liquid(b);
        // faint, and only the front halves (seen through the glass, the back halves doubled the rings into a cage)
        Material graduation = b.Unlit("BucketGraduation", new Color(0.11f, 0.11f, 0.115f), false);   // Carlo's screenshots, 2026-12-05: still a cage at 0.2
        // the cut (Schnitt): the glass's cut edges a little lighter than the scale; the liquid's section unlit, a
        // grey a little darker than the lit surface, so the profile's edge reads against it (until 2026-12-11 a dark
        // grey 0.045 for the black ink)
        Material cutEdge = b.Unlit("BucketCutEdge", new Color(0.2f, 0.2f, 0.205f), true);
        Material section = b.Unlit("BucketSection", new Color(0.3f, 0.3f, 0.305f), true);

        Transform room = NoirBuild.NewRoot(scene, "Room").transform;
        b.CylinderY("Floor", room, 2 * FloorRadius, -0.001f, 0f, shared["LectureFloor"]);

        // ---- the stand: a black base plate under turntable and motor, the bearing column with its flange
        Transform stand = NoirBuild.Empty("Stand", room, Vector3.zero);
        NoirBuild.Box("Base", stand, new Vector3(0.06f, BaseTop / 2, 0.01f), new Vector3(0.48f, BaseTop, 0.38f), black);
        b.CylinderY("Flange", stand, 0.11f, BaseTop, BaseTop + 0.008f, iron);
        b.CylinderY("Column", stand, 0.07f, BaseTop, ColumnTop, iron);

        // ---- the turntable (turns with the bucket): hub, pulley, the cast-iron disc with six bolts, three clamps, the
        // glass with its floor, the etched rings every centimetre from the liquid's bottom (all round: they look the
        // same at any angle) and the red rest mark
        Transform turntable = NoirBuild.Empty("Turntable", room, Vector3.zero);
        b.CylinderY("Hub", turntable, 0.05f, ColumnTop, DiscBottom, dark);
        b.CylinderY("Pulley", turntable, PulleyDiameter, PulleyBottom, PulleyTop, dark);
        // black: in cast iron its top glowed white in the spot (Carlo's screenshots, 2026-12-05; the palette's rule for
        // large faces in the light); the dark-steel bolts show it turning
        b.CylinderY("Disc", turntable, DiscDiameter, DiscBottom, GlassBottom, black);
        for (int i = 0; i < 6; i++) {
            float a = i * Mathf.PI / 3;
            b.CylinderY($"Bolt{i}", turntable, 0.010f, GlassBottom, GlassBottom + 0.004f, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.13f, dark);
        }
        for (int i = 0; i < 3; i++) {
            float a = 90f + i * 120f;
            Transform clamp = NoirBuild.Empty($"Clamp{i}", turntable, Vector3.zero);
            clamp.localRotation = Quaternion.AngleAxis(a, Vector3.up);
            NoirBuild.Box("Block", clamp, new Vector3(outer + 0.006f, GlassBottom + 0.007f, 0f), new Vector3(0.012f, 0.014f, 0.02f), iron);
        }
        NoirBuild.AddMesh(NoirBuild.Empty("Glass", turntable, Vector3.zero),
            b.StoreMesh(NoirBuild.Tube(radius, outer, GlassBottom, GlassTop, 128, true), "GlassTube"), glass);
        b.CylinderY("GlassFloor", turntable, 2 * outer, GlassBottom, LiquidBottom, glass);
        NoirBuild.AddMesh(NoirBuild.Empty("Graduation", turntable, Vector3.zero),
            b.StoreMesh(GraduationMesh(outer + 0.0002f, LiquidBottom, GlassTop - 0.006f, 2 * Mathf.PI, true), "Graduation"), graduation)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        NoirBuild.AddMesh(NoirBuild.Empty("RestMark", turntable, Vector3.zero),
            b.StoreMesh(NoirBuild.Tube(outer + 0.0003f, outer + 0.0006f, restLevel - 0.0007f, restLevel + 0.0007f, 128, true), "RestMark"), marker)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // ---- the cut glass (the helper Schnitt, BucketCut): the halves with z ≥ 0 of glass, floor, scale and rest mark,
        // and the cut edges; BucketCut turns them to face the camera (they are axisymmetric) and hides the whole ones
        Transform glassCut = NoirBuild.Empty("GlassCut", room, Vector3.zero);
        NoirBuild.AddMesh(NoirBuild.Empty("Glass", glassCut, Vector3.zero),
            b.StoreMesh(NoirBuild.Tube(radius, outer, GlassBottom, GlassTop, 64, true, Mathf.PI), "GlassTubeHalf"), glass)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        NoirBuild.AddMesh(NoirBuild.Empty("GlassFloor", glassCut, Vector3.zero),
            b.StoreMesh(NoirBuild.Tube(0f, outer, GlassBottom, LiquidBottom, 64, true, Mathf.PI), "GlassFloorHalf"), glass)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        NoirBuild.AddMesh(NoirBuild.Empty("Graduation", glassCut, Vector3.zero),
            b.StoreMesh(GraduationMesh(outer + 0.0002f, LiquidBottom, GlassTop - 0.006f, Mathf.PI, false), "GraduationHalf"), graduation)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        NoirBuild.AddMesh(NoirBuild.Empty("RestMark", glassCut, Vector3.zero),
            b.StoreMesh(NoirBuild.Tube(outer + 0.0003f, outer + 0.0006f, restLevel - 0.0007f, restLevel + 0.0007f, 64, true, Mathf.PI), "RestMarkHalf"), marker)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        NoirBuild.AddMesh(NoirBuild.Empty("Edges", glassCut, Vector3.zero),
            b.StoreMesh(CutEdgesMesh(radius, outer, GlassBottom, LiquidBottom, GlassTop), "GlassCutEdges"), cutEdge)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        glassCut.gameObject.SetActive(false);

        // ---- the motor, standing behind on the right, its pulley level with the turntable's, a flat belt round both
        Transform motor = NoirBuild.Empty("Motor", room, new Vector3(MotorAxis.x, 0f, MotorAxis.y));
        b.CylinderY("Foot", motor, MotorDiameter + 0.02f, BaseTop, BaseTop + 0.008f, iron);
        b.CylinderY("CapBottom", motor, MotorDiameter + 0.004f, BaseTop + 0.008f, 0.032f, iron);
        b.CylinderY("Body", motor, MotorDiameter, 0.032f, 0.094f, dark);
        for (int i = 0; i < 12; i++) {                                          // cooling ribs
            float a = i * Mathf.PI / 6;
            Transform rib = NoirBuild.Box($"Rib{i}", motor, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (MotorDiameter / 2) + Vector3.up * 0.063f,
                new Vector3(0.004f, 0.056f, 0.003f), dark);
            rib.localRotation = Quaternion.AngleAxis(-a * Mathf.Rad2Deg, Vector3.up);
        }
        b.CylinderY("CapTop", motor, MotorDiameter + 0.004f, 0.094f, 0.102f, black);           // its top faces the spot
        b.CylinderY("Shaft", motor, 0.010f, 0.102f, 0.128f, dark);
        NoirBuild.Box("TerminalBox", motor, new Vector3(MotorDiameter / 2 + 0.012f, 0.06f, 0f), new Vector3(0.024f, 0.032f, 0.032f), black);
        Transform rotor = NoirBuild.Empty("Rotor", motor, Vector3.zero);
        b.CylinderY("Pulley", rotor, MotorPulleyDiameter, 0.110f, 0.126f, black);              // dark steel bloomed white
        NoirBuild.Box("Key", rotor, new Vector3(0.014f, 0.1275f, 0f), new Vector3(0.012f, 0.003f, 0.004f), dark);
        // NoirBuild.Belt lies in a local x-y plane at z; turned by 90° about x, local (x, y, z) becomes (x, −z, y)
        Transform belt = NoirBuild.AddMesh(NoirBuild.Empty("Belt", room, Vector3.zero),
            b.StoreMesh(NoirBuild.Belt(Vector2.zero, PulleyDiameter / 2 + 0.0015f, MotorAxis, MotorPulleyDiameter / 2 + 0.0015f, -BeltY, 0.009f, 0.003f), "Belt"), black);
        belt.localRotation = Quaternion.Euler(90f, 0f, 0f);

        // ---- the float at the centre: a light disc with a black pointer and a red tip (its turning shows the liquid's
        // rate at the axis); origin at its bottom, set by the controller onto the surface
        Transform floatBody = NoirBuild.Empty("Float", room, new Vector3(0f, restLevel, 0f));
        float floatDiameter = 2 * (float)p.FloatRadius;
        b.CylinderY("Disc", floatBody, floatDiameter, 0f, 0.006f, steel);
        NoirBuild.Box("Pointer", floatBody, new Vector3(floatDiameter * 0.22f, 0.0066f, 0f), new Vector3(floatDiameter * 0.44f, 0.0012f, 0.002f), black);
        NoirBuild.Box("Tip", floatBody, new Vector3(floatDiameter * 0.47f, 0.0066f, 0f), new Vector3(floatDiameter * 0.06f, 0.0013f, 0.0024f), marker);

        // ---- the liquid: the surface (rebuilt by BucketSurface) and its side behind the glass
        Transform surface = NoirBuild.Empty("Surface", room, new Vector3(0f, LiquidBottom, 0f));
        surface.gameObject.AddComponent<MeshFilter>();
        var surfaceRenderer = surface.gameObject.AddComponent<MeshRenderer>();
        surfaceRenderer.sharedMaterial = liquidMaterial;
        surfaceRenderer.shadowCastingMode = ShadowCastingMode.Off;
        Mesh sideWhole = b.StoreMesh(NoirBuild.Tube(radius - 0.0006f, radius - 0.0002f, 0f, 1f, 128, false), "LiquidSide");
        Mesh sideHalf = b.StoreMesh(NoirBuild.Tube(radius - 0.0006f, radius - 0.0002f, 0f, 1f, 64, false, Mathf.PI), "LiquidSideHalf");
        Transform side = NoirBuild.AddMesh(NoirBuild.Empty("Side", surface, Vector3.zero), sideWhole, liquidMaterial);
        side.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        // the section face of the cut (BucketSurface builds its mesh)
        Transform sectionObject = NoirBuild.Empty("Section", surface, Vector3.zero);
        var sectionFilter = sectionObject.gameObject.AddComponent<MeshFilter>();
        var sectionRenderer = sectionObject.gameObject.AddComponent<MeshRenderer>();
        sectionRenderer.sharedMaterial = section;
        sectionRenderer.shadowCastingMode = ShadowCastingMode.Off;
        var liquid = surface.gameObject.AddComponent<BucketSurface>();

        // ---- the liquid mirror (switched by the controller): lamp, stand, arms, screen
        (GameObject kit, Transform screen, Transform screenHolder, Transform spot) = BuildMirrorKit(b, room, shared);

        // ---- the controller on the Room
        var controller = room.gameObject.AddComponent<BucketController>();
        NoirBuild.Set(controller, ("turntable", turntable), ("motorRotor", rotor), ("floatBody", floatBody), ("mirrorKit", kit),
            ("screen", screen), ("screenHolder", screenHolder));
        NoirBuild.SetFloats(controller, ("motorRatio", PulleyDiameter / MotorPulleyDiameter), ("liquidBottom", LiquidBottom),
            ("armHeight", ArmHeight), ("screenRadius", ScreenRadius), ("floatDraft", 0.002f), ("maxDegreesPerFrame", 24f));
        NoirBuild.Set(liquid, ("controller", controller), ("side", side), ("section", sectionFilter), ("sideWhole", sideWhole), ("sideHalf", sideHalf));
        var cut = room.gameObject.AddComponent<BucketCut>();
        NoirBuild.Set(cut, ("cutRoot", glassCut), ("surface", liquid));
        NoirBuild.SetArray(cut, "whole", new Object[] { turntable.Find("Glass").gameObject, turntable.Find("GlassFloor").gameObject,
            turntable.Find("Graduation").gameObject, turntable.Find("RestMark").gameObject });

        // ---- the tachometer and the motor's cable to it
        BuildControl(b, room, controller, shared);
        Transform cables = NoirBuild.Empty("Cables", room, Vector3.zero);
        Vector3 terminal = new Vector3(MotorAxis.x + MotorDiameter / 2 + 0.024f, 0.055f, MotorAxis.y);
        Quaternion facing = FacingCamera(ControlPosition);
        Vector3 socket = ControlPosition + facing * new Vector3(0f, Feet + 0.02f, BoxDepth / 2 + 0.006f);
        Vector3 back = facing * Vector3.forward;
        Vector3 floorAt = new Vector3(terminal.x + 0.03f, 0.003f, terminal.z - 0.04f);
        NoirBuild.AddMesh(NoirBuild.Empty("CableMotor", cables, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(NoirBuild.Join(
            NoirBuild.Bezier(terminal, terminal + new Vector3(0.02f, 0f, 0f), floorAt + Vector3.up * 0.04f, floorAt, 16),
            NoirBuild.Bezier(floorAt, floorAt + new Vector3(0.02f, 0f, -0.06f), socket + back * 0.08f + Vector3.down * (socket.y - 0.003f), socket + back * 0.03f + Vector3.down * 0.01f, 24),
            NoirBuild.Bezier(socket + back * 0.03f + Vector3.down * 0.01f, socket + back * 0.015f, socket + back * 0.005f, socket, 6)),
            0.0025f, 8), "CableMotor"), black);

        // ---- light, camera, snow
        LightAndCamera(scene, room, controller);

        Selection.activeGameObject = room.gameObject;
        Debug.Log("Bucket apparatus built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }

    // the liquid: a pearl grey, as a real rheoscopic liquid (water with mica platelets) looks (Carlo, 2026-12-11; the
    // asset keeps its old name). Until then black ink, glossy (0.85): it showed only highlights, so the paraboloid
    // looked flat. Lit and nearly matte now, the surface darkens as it tilts away from the key light and so shows the
    // curve; a neutral grey low enough that the spot (≈ 2.9 × albedo on the flat surface) stays below the bloom's
    // threshold, and a soft sheen on top (0.35: at 0.55 the key light's highlight was a white blob from above)
    private static Material Liquid(NoirBuild b) {
        Material mat = b.LoadOrCreate("BucketInk", "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", new Color(0.26f, 0.26f, 0.265f));
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.35f);
        mat.SetColor("_EmissionColor", Color.black);
        mat.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // the lamp over the axis (a collimator: a wide housing, its lens, a spot straight down, the beam made visible), a
    // stand behind on the left with the lamp's arm on top and the screen's arm at ArmHeight, the screen on a rod down to
    // it (the controller sets the rod's length), the lamp's cable along the arm and the stand to the floor
    private static (GameObject kit, Transform screen, Transform holder, Transform spot) BuildMirrorKit(NoirBuild b, Transform room,
                                                                                                        Dictionary<string, Material> shared) {
        Material dark = shared["LectureDarkSteel"], iron = shared["LectureCastIron"], black = shared["LectureBlack"];
        Transform kit = NoirBuild.Empty("MirrorKit", room, Vector3.zero);

        Transform lamp = NoirBuild.Empty("Lamp", kit, Vector3.zero);
        b.CylinderY("Housing", lamp, LampDiameter, LampBottom + 0.006f, LampTop, black);
        b.CylinderY("Rim", lamp, LampDiameter + 0.006f, LampBottom, LampBottom + 0.008f, dark);
        b.CylinderY("Lens", lamp, LampDiameter - 0.02f, LampBottom - 0.001f, LampBottom, b.Unlit("BucketLampLens", new Color(2f, 2f, 2f), true))
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        b.CylinderY("Hub", lamp, 0.024f, LampTop, LampTop + 0.02f, iron);
        Transform lightObject = NoirBuild.Empty("LampLight", lamp, new Vector3(0f, LampBottom - 0.005f, 0f));
        lightObject.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Light lampLight = lightObject.gameObject.AddComponent<Light>();
        lampLight.type = LightType.Spot;
        lampLight.spotAngle = 16f;
        lampLight.innerSpotAngle = 10f;
        lampLight.range = 2.5f;
        lampLight.intensity = 2f;                                               // 4 for the black ink; on the grey liquid that would bloom
        lampLight.shadows = LightShadows.Soft;
        // the beam: an open cylinder from the lens to the glass's rim, faint (dust in the light)
        Transform beam = NoirBuild.Empty("Beam", lamp, new Vector3(0f, LampBottom, 0f));
        beam.localScale = new Vector3((float)new BucketParameters().Radius, LampBottom - GlassTop, (float)new BucketParameters().Radius);
        beam.gameObject.AddComponent<MeshFilter>().sharedMesh = b.StoreMesh(BeamMesh(), "LampBeam");
        var beamRenderer = beam.gameObject.AddComponent<MeshRenderer>();
        Material shaft = b.LoadOrCreate("BucketBeam", "Noir/LightShaft");
        shaft.SetColor("_Color", Color.white);
        shaft.SetFloat("_Intensity", 0.012f);
        shaft.SetFloat("_EdgePower", 1.5f);
        shaft.SetFloat("_FadePower", 0.5f);
        shaft.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(shaft);
        beamRenderer.sharedMaterial = shaft;
        beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
        beamRenderer.receiveShadows = false;

        // the stand on the floor behind on the left
        Transform standObject = NoirBuild.Empty("ScreenStand", kit, Vector3.zero);
        b.CylinderY("Foot", standObject, 0.12f, 0f, 0.015f, StandAt, black);
        b.CylinderY("Rod", standObject, 0.016f, 0.015f, LampTop + 0.03f, StandAt, dark);
        var standTop = new Vector3(StandAt.x, LampTop + 0.012f, StandAt.y);
        var standArm = new Vector3(StandAt.x, ArmHeight, StandAt.y);
        b.CylinderY("ClampTop", standObject, 0.028f, standTop.y - 0.012f, standTop.y + 0.012f, StandAt, iron);
        b.CylinderY("ClampArm", standObject, 0.028f, ArmHeight - 0.012f, ArmHeight + 0.012f, StandAt, iron);
        NoirBuild.AddMesh(NoirBuild.Empty("LampArm", standObject, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(
            new List<Vector3> { standTop, new Vector3(0f, standTop.y, 0f) }, 0.005f, 12), "LampArm"), dark);
        NoirBuild.AddMesh(NoirBuild.Empty("ScreenArm", standObject, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(
            new List<Vector3> { standArm, new Vector3(0f, ArmHeight, 0f) }, 0.004f, 12), "ScreenArm"), dark);
        b.CylinderY("ArmEnd", standObject, 0.012f, ArmHeight - 0.007f, ArmHeight + 0.007f, iron);

        // the screen: an unscaled holder (moved in y by the controller) with the frosted disc and the spot on top
        Transform holder = b.CylinderY("ScreenRod", kit, 0.003f, 0.30f, ArmHeight, dark);
        Transform screen = NoirBuild.Empty("Screen", kit, new Vector3(0f, LiquidBottom + 0.30f, 0f));
        Material frosted = b.LoadOrCreate("BucketScreen", "Universal Render Pipeline/Lit");
        frosted.SetColor("_BaseColor", new Color(0.42f, 0.42f, 0.43f));
        frosted.SetFloat("_Metallic", 0f);
        frosted.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(frosted);
        b.CylinderY("Disc", screen, 2 * ScreenRadius, -0.001f, 0.001f, frosted);
        b.CylinderY("Frame", screen, 0.004f, 0.001f, 0.004f, dark);
        Transform spot = NoirBuild.Empty("Spot", screen, new Vector3(0f, 0.0012f, 0f));
        spot.gameObject.AddComponent<MeshFilter>();
        var spotRenderer = spot.gameObject.AddComponent<MeshRenderer>();
        spotRenderer.sharedMaterial = LineMaterial(b, "BucketSpot", new Color(3f, 3f, 3f), true, true, false);
        spotRenderer.shadowCastingMode = ShadowCastingMode.Off;
        spotRenderer.receiveShadows = false;

        // the lamp's cable: along the top arm, down the stand (on its back), over the floor out of the picture
        Vector3 off = new Vector3(0f, 0f, 0.012f);
        var top = new Vector3(StandAt.x, standTop.y + 0.008f, StandAt.y) + off;
        var low = new Vector3(StandAt.x, 0.03f, StandAt.y) + off;
        var floor = new Vector3(StandAt.x - 0.06f, 0.003f, StandAt.y + 0.09f);
        var lampAt = new Vector3(0f, LampTop + 0.012f, 0.012f);
        NoirBuild.AddMesh(NoirBuild.Empty("CableLamp", kit, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(NoirBuild.Join(
            NoirBuild.Bezier(lampAt, Vector3.Lerp(lampAt, top, 0.33f), Vector3.Lerp(lampAt, top, 0.66f), top, 12),
            NoirBuild.Bezier(top, top + Vector3.down * 0.3f, low + Vector3.up * 0.3f, low, 16),
            NoirBuild.Bezier(low, low + Vector3.down * 0.025f, floor + new Vector3(0.03f, 0f, -0.04f), floor, 12),
            NoirBuild.Bezier(floor, floor + new Vector3(-0.1f, 0f, 0.1f), new Vector3(-0.6f, 0.003f, 0.5f), new Vector3(-0.8f, 0.003f, 0.6f), 16)),
            0.0022f, 8), "CableLamp"), black);

        kit.gameObject.SetActive(false);                                        // the controller switches it with the mirror
        return (kit.gameObject, screen, holder, spot);
    }

    // the tachometer on its box in front on the right, turned to the start view: a black case, a dark-steel front,
    // the dial 0 … 200 U/min (BucketDial), its title; the motor's cable goes in at the back
    private static void BuildControl(NoirBuild b, Transform room, BucketController controller, Dictionary<string, Material> shared) {
        Material black = shared["LectureBlack"], dark = shared["LectureDarkSteel"];
        Material faceMaterial = b.Unlit("BucketDialFace", new Color(0.012f, 0.012f, 0.013f), false);
        Material tickMaterial = b.Unlit("BucketDialTicks", new Color(0.55f, 0.56f, 0.58f), true);
        Material needleMaterial = b.Unlit("BucketNeedle", new Color(0.92f, 0.92f, 0.92f), true);
        Material text = TMP_Settings.defaultFontAsset.material;

        Transform root = NoirBuild.Empty("Tachometer", room, ControlPosition);
        root.rotation = FacingCamera(ControlPosition);
        float centreY = Feet + BoxHeight / 2;
        NoirBuild.Box("Case", root, new Vector3(0f, centreY, 0f), new Vector3(BoxWidth, BoxHeight, BoxDepth), black);
        NoirBuild.Box("Front", root, new Vector3(0f, centreY, -BoxDepth / 2 - 0.001f), new Vector3(BoxWidth - 0.006f, BoxHeight - 0.006f, 0.002f), dark);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", root, 0.012f, 0f, Feet, new Vector2(x * (BoxWidth / 2 - 0.015f), z * (BoxDepth / 2 - 0.012f)), black);
        }
        b.CylinderZ("Socket", root, 0.008f, BoxDepth / 2, BoxDepth / 2 + 0.006f, new Vector2(0f, Feet + 0.02f), dark);

        Transform dial = NoirBuild.Empty("Dial", root, new Vector3(0f, centreY + 0.004f, -BoxDepth / 2 - 0.0025f));
        b.CylinderZ("Face", dial, 2 * DialRadius, 0f, 0.0005f, Vector2.zero, faceMaterial);
        Transform bezel = NoirBuild.Empty("Bezel", dial, Vector3.zero);
        bezel.localRotation = Quaternion.Euler(90f, 0f, 0f);
        NoirBuild.AddMesh(bezel, b.StoreMesh(NoirBuild.Tube(DialRadius, DialRadius + 0.003f, -0.004f, 0.0005f, 96, true), "DialBezel"), dark);
        const float min = 0f, max = 200f, major = 50f, minor = 10f;
        Transform ticks = NoirBuild.Empty("Ticks", dial, new Vector3(0f, 0f, -0.0003f));
        NoirBuild.AddMesh(ticks, b.StoreMesh(DialTicks(min, max, major, minor, 270f), "DialTicks"), tickMaterial);
        ticks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        for (float v = min; v <= max + 1e-3f; v += major) {
            float a = BucketDial.NeedleAngle(v, min, max, 270f) * Mathf.Deg2Rad;
            Transform holder = NoirBuild.Empty($"Number{v:0}", dial, new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f) * (0.62f * DialRadius) + new Vector3(0f, 0f, -0.0005f));
            TextMeshPro number = NoirEditor.Label(holder, "Number", $"{v:0}", new Color(0.6f, 0.62f, 0.64f), text);
            number.fontSize = 0.03f;
        }
        Transform readoutHolder = NoirBuild.Empty("ReadoutHolder", dial, new Vector3(0f, -0.62f * DialRadius, -0.0005f));
        TextMeshPro readout = NoirEditor.Label(readoutHolder, "Readout", "0 U/min", new Color(0.85f, 0.86f, 0.88f), text);
        readout.fontSize = 0.045f;
        Transform titleHolder = NoirBuild.Empty("TitleHolder", dial, new Vector3(0f, DialRadius + 0.0085f, -0.0005f));
        TextMeshPro caption = NoirEditor.Label(titleHolder, "Title", "DREHZAHL", new Color(0.6f, 0.62f, 0.64f), text);
        caption.fontSize = 0.035f;
        caption.characterSpacing = 8f;
        Transform needle = NoirBuild.Empty("Needle", dial, new Vector3(0f, 0f, -0.0012f));
        NoirBuild.Box("Pointer", needle, new Vector3(0f, 0.35f * DialRadius, 0f), new Vector3(0.0012f, 1.0f * DialRadius, 0.0004f), needleMaterial)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        b.CylinderZ("Hub", needle, 0.004f, -0.0018f, 0f, Vector2.zero, dark);
        var gauge = dial.gameObject.AddComponent<BucketDial>();
        NoirBuild.Set(gauge, ("controller", controller), ("needle", needle), ("readout", readout));
    }

    private static void LightAndCamera(Scene scene, Transform room, BucketController controller) {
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
        orbit.FindProperty("maxDistance").floatValue = 1.6f;
        orbit.FindProperty("minPitch").floatValue = 2f;
        orbit.FindProperty("maxPitch").floatValue = 88f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 10f;

        // the Stirling's soft side spot on the compact apparatus; under the Room, so in the bucket's frame it turns
        // with the lab (the controller dims it in the mirror tab, where the lamp above lights the liquid)
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = new Vector3(0f, 0.25f, 0f);
        key.type = LightType.Spot;
        key.transform.position = aim + new Vector3(0.3f, 0.45f, -0.1f).normalized * 1.6f;
        key.transform.LookAt(aim);
        key.range = 4f;
        key.spotAngle = 30f;
        key.innerSpotAngle = 12f;
        key.intensity = 9f;                                                     // the Stirling's illuminance at 1.6 m
        key.shadows = LightShadows.Soft;
        key.transform.SetParent(room, true);
        NoirBuild.Set(controller, ("keyLight", key));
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

        // no snow: the flakes in the liquid are the particles here, and snow over the liquid read as a second flow
        foreach (string name in new[] { "Snow", "Snow (fast)" }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow != null) snow.gameObject.SetActive(false);
        }
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform room = NoirEditor.FindInScene(scene, "Room");
        BucketController controller = room != null ? room.GetComponent<BucketController>() : null;
        Transform spot = room != null ? room.Find("MirrorKit/Screen/Spot") : null;
        if (controller == null || spot == null) {
            Fail("Run Bucket → 1 Build apparatus first (the scene needs the Room with its controller and the mirror's screen).");
            return false;
        }
        foreach (Transform old in new[] { room.Find("Flow"), NoirEditor.FindInScene(scene, "Helpers") }) {
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.NewRoot(scene, "Helpers").transform;

        // the flakes and the dye: particles that only draw, under the Room (they turn with the liquid in its frame)
        Transform flowObject = NoirBuild.Empty("Flow", room, Vector3.zero);
        DrawOnlyParticles(flowObject.gameObject, 7200);
        // alpha-blended (additive until 2026-12-11, glints on the black ink): white platelets lighten the grey liquid,
        // black ones and the dye darken it
        flowObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = b.VertexAlpha("BucketFlake", Color.white, b.DotTexture("FlakeDot"));
        var flow = flowObject.gameObject.AddComponent<BucketFlow>();
        BucketCut cut = room.GetComponent<BucketCut>();
        NoirBuild.Set(flow, ("controller", controller), ("cut", cut));
        // first screenshots (headless, 2026-12-05): 1.1 mm flakes at 0.07 were single dim pixels, no front to see
        // close up (Carlo, 2026-12-05) 1.6 mm read as square confetti: finer and more of them, a sheen rather than dots
        var flowSettings = new SerializedObject(flow);
        flowSettings.FindProperty("flakes").intValue = 7000;
        flowSettings.ApplyModifiedPropertiesWithoutUndo();
        // on the grey liquid (2026-12-11): a speckle of 0.12 at rest blurred the still centre into the front, 1.1 mm flakes
        // were single pixels from above
        NoirBuild.SetFloats(flow, ("flakeSize", 0.0013f), ("dyeSize", 0.0022f), ("baseTone", 0.05f), ("glintTone", 1f),
            ("dyeTone", 0.8f));
        flowObject.gameObject.SetActive(false);

        // the ideal paraboloid with the rest level and the actual profile, drawn on top
        Transform guides = LineObject("Guides", helpers, LineMaterial(b, "BucketGuide", Color.white, true, true, true));
        NoirBuild.Set(guides.gameObject.AddComponent<BucketGuides>(), ("controller", controller));
        guides.gameObject.SetActive(false);

        // the velocity profile on the surface
        Transform velocity = LineObject("Velocity", helpers, LineMaterial(b, "BucketProfile", Color.white, true, true, false));
        NoirBuild.Set(velocity.gameObject.AddComponent<BucketVelocity>(), ("controller", controller));
        velocity.gameObject.SetActive(false);

        // the forces on a parcel, drawn on top, with their symbols
        Transform forcesObject = NoirBuild.Empty("Forces", helpers, Vector3.zero);
        Material greyArrow = LineMaterial(b, "BucketArrowGrey", new Color(0.55f, 0.56f, 0.58f), false, false, true);
        Material whiteArrow = LineMaterial(b, "BucketArrowWhite", Color.white, false, false, true);
        Material redArrow = LineMaterial(b, "BucketArrowRed", (Color)Red, false, false, true);
        VectorArrow3D gravity = Arrow("Gravity", forcesObject, greyArrow);
        VectorArrow3D pressure = Arrow("Pressure", forcesObject, whiteArrow);
        VectorArrow3D centripetal = Arrow("Centripetal", forcesObject, redArrow);
        VectorArrow3D centrifugal = Arrow("Centrifugal", forcesObject, redArrow);
        VectorArrow3D coriolis = Arrow("Coriolis", forcesObject, redArrow);
        Transform parcel = NoirBuild.Primitive(PrimitiveType.Sphere, "Parcel", forcesObject, whiteArrow);
        parcel.localScale = Vector3.one * 0.006f;
        parcel.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var forces = forcesObject.gameObject.AddComponent<BucketForces>();
        NoirBuild.Set(forces, ("controller", controller), ("gravity", gravity), ("pressure", pressure), ("centripetal", centripetal),
            ("centrifugal", centrifugal), ("coriolis", coriolis), ("parcel", parcel));
        forcesObject.gameObject.SetActive(false);

        Transform labels = NoirBuild.Empty("Labels", helpers, Vector3.zero);
        Material labelMaterial = NoirEditor.LabelOverlayMaterial(Folder + "/Materials/BucketLabel.mat", Color.clear);
        string F = NoirEditor.VectorSymbol("F", 0.78f);
        VectorLabelFor(labels, "LabelGravity", NoirEditor.VectorSymbol("G", 0.78f), Grey, labelMaterial, gravity, 0.012f);
        VectorLabelFor(labels, "LabelPressure", F + "<sub>D</sub>", White, labelMaterial, pressure, 0.012f);
        VectorLabelFor(labels, "LabelCentripetal", F + "<sub>zp</sub>", Red, labelMaterial, centripetal, 0.014f);
        VectorLabelFor(labels, "LabelCentrifugal", F + "<sub>zf</sub>", Red, labelMaterial, centrifugal, 0.014f);
        VectorLabelFor(labels, "LabelCoriolis", F + "<sub>C</sub>", Red, labelMaterial, coriolis, 0.014f, 0.012f);
        labels.gameObject.SetActive(false);

        // the mirror: its rays (a helper) at the world's origin, the spot on the screen (the experiment)
        Transform mirrorObject = NoirBuild.Empty("Mirror", helpers, Vector3.zero);
        Transform rays = LineObject("Rays", mirrorObject, LineMaterial(b, "BucketRay", new Color(1.2f, 1.2f, 1.2f), true, true, false));
        var mirror = mirrorObject.gameObject.AddComponent<BucketMirror>();
        NoirBuild.Set(mirror, ("controller", controller), ("spot", spot.GetComponent<MeshFilter>()), ("rays", rays.GetComponent<MeshFilter>()));
        NoirBuild.SetFloats(mirror, ("lampHeight", LampBottom));

        var board = helpers.gameObject.AddComponent<BucketHelpers>();
        NoirBuild.Set(board, ("flow", flow), ("ideal", guides.gameObject), ("forces", forcesObject.gameObject), ("profile", velocity.gameObject),
            ("mirror", mirror), ("labels", labels.gameObject), ("cut", cut));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Bucket helpers added.");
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

    // the Foucault-Pendel's arrow: a smooth cylinder and a cone, sized for this compact scene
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
        NoirBuild.SetFloats(arrow, ("shaftDiameter", 0.0016f), ("headDiameter", 0.0055f), ("headLength", 0.009f));
        return arrow;
    }

    private static void VectorLabelFor(Transform labels, string name, string text, Color color, Material material,
                                       VectorArrow3D arrow, float offset, float sideOffset = 0f) {
        TextMeshPro tmp = NoirEditor.Label(labels, name, text, color, material);
        tmp.fontSize = 0.16f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.UpdateMeshPadding();
        var label = tmp.gameObject.AddComponent<VectorLabel>();
        NoirBuild.Set(label, ("arrow", arrow));
        NoirBuild.SetFloats(label, ("offset", offset), ("sideOffset", sideOffset), ("nearDistance", 0.5f));
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform room = NoirEditor.FindInScene(scene, "Room");
        Transform helpers = NoirEditor.FindInScene(scene, "Helpers");
        if (room == null || helpers == null || helpers.GetComponent<BucketHelpers>() == null) {
            Fail("Run Bucket → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        var simTime = NoirBuild.Ensure<SimulationTime>(go);
        var bridge = NoirBuild.Ensure<BucketBridge>(go);
        var views = NoirBuild.Ensure<BucketViews>(go);
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");

        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()));
        NoirBuild.Set(bridge, ("controller", room.GetComponent<BucketController>()), ("helpers", helpers.GetComponent<BucketHelpers>()),
            ("mirror", helpers.Find("Mirror").GetComponent<BucketMirror>()), ("views", views), ("simTime", simTime));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses BucketBridge.");
        return true;
    }


    // ---- meshes and helpers ----

    // the scale etched on the glass (Carlo, 2026-12-06: the rings every centimetre all round made a cage, the glass
    // read as a grey shell): a ring every five centimetres from y0 (the liquid's bottom), and with `scale` a strip of
    // short centimetre ticks on one side (it turns with the glass); flat bands on the cylinder at radius r, normals
    // outwards, between the angles 0 and `sweep` (the cut's half: π, without the strip: it would stand still)
    private static Mesh GraduationMesh(float r, float y0, float yMax, float sweep, bool scale) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        void Band(float y, float half, float from, float to) {
            from = Mathf.Max(from, 0f);
            to = Mathf.Min(to, sweep);
            if (to <= from) return;
            int segments = Mathf.Max(2, Mathf.CeilToInt(128 * (to - from) / (2 * Mathf.PI)));
            int start = v.Count;
            for (int j = 0; j <= segments; j++) {
                float a = from + (to - from) * j / segments;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * r + Vector3.up * (y - half));
                v.Add(d * r + Vector3.up * (y + half));
                n.Add(d);
                n.Add(d);
            }
            for (int j = 0; j < segments; j++) {
                int i = start + 2 * j;
                tri.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 });
            }
        }
        const float strip = 1.5f * Mathf.PI;                                    // the strip's azimuth: in front at the start
        for (int k = 0; y0 + 0.01f * k <= yMax; k++) {
            float y = y0 + 0.01f * k;
            if (k % 5 == 0) Band(y, 0.0004f, 0f, 2 * Mathf.PI);
            if (scale) {
                float length = k % 5 == 0 ? 0.014f : 0.007f;                    // m along the glass
                Band(y, k % 5 == 0 ? 0.0004f : 0.00025f, strip - length / (2 * r), strip + length / (2 * r));
            }
        }
        var mesh = new Mesh { name = "Graduation" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // the cut glass's edges (Schnitt): the wall's two strips and the floor's, in the cut plane z = 0 (just in front of
    // it), facing the camera (−z)
    private static Mesh CutEdgesMesh(float radius, float outer, float bottom, float floorTop, float top) {
        var v = new List<Vector3>();
        var tri = new List<int>();
        void Rect(float x0, float x1, float y0, float y1) {
            int i = v.Count;
            const float z = -0.0003f;
            v.AddRange(new[] { new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z) });
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        Rect(-outer, -radius, floorTop, top);
        Rect(radius, outer, floorTop, top);
        Rect(-outer, outer, bottom, floorTop);
        var mesh = new Mesh { name = "GlassCutEdges" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // an open cylinder, radius 1, from y 0 (the lamp, v = 0) down to y −1 (v = 1), for Noir/LightShaft
    private static Mesh BeamMesh() {
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        const int segments = 64;
        for (int i = 0; i <= segments; i++) {
            float a = 2 * Mathf.PI * i / segments, u = (float)i / segments;
            v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
            uv.Add(new Vector2(u, 0f));
            v.Add(new Vector3(Mathf.Cos(a), -1f, Mathf.Sin(a)));
            uv.Add(new Vector2(u, 1f));
        }
        for (int i = 0; i < segments; i++) {
            int k = 2 * i;
            tri.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
        }
        var mesh = new Mesh { name = "LampBeam" };
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // the dial's scale: a tick every `minor`, longer every `major`
    private static Mesh DialTicks(float min, float max, float major, float minor, float sweep) {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (float t = min; t <= max + 1e-3f; t += minor) {
            bool isMajor = Mathf.Abs(Mathf.Repeat(t - min, major)) < 1e-3f;
            float a = BucketDial.NeedleAngle(t, min, max, sweep) * Mathf.Deg2Rad;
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
        main.startSize = 0.001f;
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

    // the rotation that turns an instrument's front (−z) to the start view's camera
    private static Quaternion FacingCamera(Vector3 position) {
        Quaternion view = Quaternion.Euler(CameraPitch, CameraYaw, 0f);
        Vector3 camera = ViewTarget + view * new Vector3(0f, 0f, -CameraDistance);
        Vector3 toCamera = camera - position;
        toCamera.y = 0f;
        return Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
    }
}
