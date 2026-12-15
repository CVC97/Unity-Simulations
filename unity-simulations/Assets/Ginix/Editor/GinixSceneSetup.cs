using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// GINIX-Experiment (ginix_plan.md): the holographic imaging endstation in the dark hutch — the KB mirrors' vacuum tank
// with its focus, the waveguide's slide above the focus, the lattice's and the object's stages on two rails beside the
// beam, the flight tube to the detector 5.23 m downstream, and a desk with three monitors (the two planes' pictures and
// the parameter screen). GinixScene.unity started as a file copy of DipoleScene.unity (camera with rim light, key light,
// volume, snow); the steps below take out the Dipol and build the endstation from primitives and generated meshes
// (NoirBuild). They stay rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   Ginix → 1 Build apparatus     removes the Dipol's objects; the Lab (GinixController, GinixApparatus) with floor, tank,
//                                 waveguide, rails, stages, tube, detector; the desk with the monitors; the Bench of the
//                                 tab "Vom Schatten zum Hologramm" (GinixBench), 9 m upstream; light and camera
//   Ginix → 2 Add helpers         the beam cone, the carpet's sheet in the beam, the planes' labels; the switchboard
//   Ginix → 3 Use web bridge      GinixBridge and the views on the WebBridge object
//   Ginix → Set up everything     all three in order (also GinixSceneSetup.SetUpFromCommandLine in batch mode)
// Axes (GinixLayout): y up, the beam along +x at 1.4 m, the focus at x = 0, so x is the distance from the source; the
// camera looks from the front (−z) and upstream. Sizes are estimates ("Maße geschätzt").
public static class GinixSceneSetup {
    private const string Folder = "Assets/Ginix";
    private const string ScenePath = "Assets/Ginix/GinixScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";
    private const string TigerPath = "Assets/Ginix/Textures/tiger1024.bytes";

    private const float Y = GinixLayout.BeamY;

    // the desk with the monitors, in the foreground right of the start view; its front faces the camera
    // (placed with a projection of the start view: the three screens between the middle and the right edge, below the
    // beam's line, facing the camera)
    private static readonly Vector3 DeskCentre = new Vector3(0.9f, 0f, -0.8f);
    private const float DeskYaw = 49f;                                          // degrees about y: the screens face the start view
    private const float DeskTop = 0.74f;
    private const float ScreenWidth = 0.48f, ScreenHeight = 0.30f;              // 16:10, a 22-inch monitor
    private const float ImageSide = 0.27f;                                      // the square picture on the screen
    // the start view (GinixViews' overview): from the front, upstream and above, the stages in the left third
    private const float CameraYaw = 38f, CameraPitch = 17f, CameraDistance = 2.1f;
    private static readonly Vector3 CameraOffset = new Vector3(0.9f, -0.25f, -0.3f);

    private static readonly Color Pale = new Color(0.62f, 0.64f, 0.66f);

    // the bench ("Vom Schatten zum Hologramm"): far enough from the endstation that the two lights don't meet; the beam
    // along +x at BenchBeam above its origin
    private static readonly Vector3 BenchOrigin = new Vector3(-9f, 0f, 0f);
    private const float BenchTop = 0.9f, BenchBeam = 1.08f;


    [MenuItem("Ginix/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("Ginix/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Ginix/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Ginix/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod GinixSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        if (Application.isBatchMode) Debug.LogError("GinixSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Ginix scene", message, "OK");
    }


    // the shared metals plus this scene's: silicon (dark, a faint sheen), the mesh in the chip's window and the object's
    // picture (transparent, their alpha from textures made at run time), the membrane, the screens, the print
    private class Palette {
        public Material Steel, Chrome, Dark, Iron, Black, Floor, Silicon, Mesh, Membrane, Picture, ScreenBlack, Screen, Print, Kapton;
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

    private static Material ScreenMaterial(NoirBuild b) {
        Material mat = b.LoadOrCreate("GinixScreenImage", "Noir/GinixScreen");
        mat.SetFloat("_Brightness", 0.8f);
        mat.SetFloat("_Black", 0.012f);
        mat.SetFloat("_Gamma", 1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }


    // ---- 1 ----

    private static bool BuildApparatus(Scene scene) {
        var keep = new HashSet<string> { "Main Camera", "KeyLight", "Global Volume", "Snow", "Snow (fast)" };
        foreach (GameObject root in scene.GetRootGameObjects()) {
            if (!keep.Contains(root.name)) Object.DestroyImmediate(root);
        }

        var b = new NoirBuild(Folder);
        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        var m = new Palette {
            Steel = shared["LectureSteel"], Chrome = shared["LectureChrome"], Dark = shared["LectureDarkSteel"],
            Iron = shared["LectureCastIron"], Black = shared["LectureBlack"], Floor = shared["LectureFloor"],
            Silicon = Lit(b, "GinixSilicon", new Color32(46, 47, 51, 255), 0.35f, 0.78f),
            Mesh = b.Transparent("GinixMesh", new Color(0.36f, 0.37f, 0.4f, 1f), 0.7f, false),
            Membrane = b.Transparent("GinixMembrane", new Color(0.6f, 0.61f, 0.64f, 0.1f), 0.85f, true),
            Picture = b.Transparent("GinixPicture", new Color(0.5f, 0.51f, 0.53f, 1f), 0.6f, false),
            ScreenBlack = b.Unlit("GinixScreenBlack", new Color(0.006f, 0.006f, 0.007f), false),
            Screen = ScreenMaterial(b),
            Print = b.Unlit("GinixPrint", new Color(0.42f, 0.43f, 0.45f), true),
            Kapton = Lit(b, "GinixKapton", new Color32(38, 34, 30, 255), 0f, 0.6f),
        };
        foreach (Material t in new[] { m.Mesh, m.Picture }) {
            t.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(t);
        }

        Transform lab = NoirBuild.NewRoot(scene, "Lab").transform;
        NoirBuild.Box("Floor", lab, new Vector3(2.1f, -0.01f, -0.4f), new Vector3(8.8f, 0.02f, 4.4f), m.Floor);
        var controller = lab.gameObject.AddComponent<GinixController>();
        var apparatus = lab.gameObject.AddComponent<GinixApparatus>();

        BuildTank(b, lab, m);
        Transform waveguide = BuildWaveguide(b, lab, m);
        BuildRails(b, lab, m);
        (Transform latticeCarriage, Transform latticeSlider, Renderer meshWindow) = BuildLatticeStage(b, lab, m);
        (Transform objectCarriage, Transform objectSlider, Transform pictureHolder, Renderer picture, Transform membrane) = BuildObjectStage(b, lab, m);
        (Transform tube, Transform startFlange, Transform endFlange, Transform[] supports) = BuildTube(b, lab, m);
        Transform detector = BuildDetector(b, lab, m);
        (GinixMonitors monitors, GinixParameterScreen parameters, Transform middle) = BuildDesk(b, lab, controller, m);
        Renderer benchPicture = BuildBench(b, scene, controller, m);

        NoirBuild.Set(controller, ("monitors", monitors), ("parameterScreen", parameters),
            ("tigerBytes", AssetDatabase.LoadAssetAtPath<TextAsset>(TigerPath)));
        NoirBuild.Set(apparatus, ("controller", controller), ("latticeCarriage", latticeCarriage), ("latticeSlider", latticeSlider),
            ("objectCarriage", objectCarriage), ("objectSlider", objectSlider), ("waveguideSlide", waveguide),
            ("tube", tube), ("tubeStartFlange", startFlange), ("tubeEndFlange", endFlange), ("detector", detector),
            ("meshWindow", meshWindow), ("pictureHolder", pictureHolder), ("picture", picture), ("membraneWindow", membrane),
            ("benchPicture", benchPicture));
        NoirBuild.SetArray(apparatus, "tubeSupports", supports);

        LightAndCamera(scene);
        Snow(scene);

        Selection.activeGameObject = lab.gameObject;
        Debug.Log("Ginix apparatus built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }


    // ---- the KB mirrors' vacuum tank: a steel cylinder with its flanges, a snout narrowing to the exit window at the
    // focus, the beam pipe coming in from the dark upstream; no mirror inside is visible ----

    private static void BuildTank(NoirBuild b, Transform lab, Palette m) {
        Transform tank = NoirBuild.Empty("Tank", lab, Vector3.zero);
        float x0 = GinixLayout.TankStart, x1 = GinixLayout.TankEnd, r = GinixLayout.TankRadius;
        // a large surface: black, so the key light's pool on the stages doesn't turn it into a bright drum (2026-12-11)
        b.CylinderX("Body", tank, 2 * r, x0, x1, new Vector2(Y, 0f), m.Black);
        foreach (float x in new[] { x0, x1 }) {
            b.CylinderX("Flange", tank, 2 * r + 0.05f, x - 0.018f, x + 0.018f, new Vector2(Y, 0f), m.Black);
        }
        // a port on top and one at the back (pumps and feedthroughs, closed with blank flanges)
        b.CylinderY("TopPort", tank, 0.11f, Y + r - 0.02f, Y + r + 0.09f, new Vector2(-0.62f, 0f), m.Dark);
        b.CylinderY("TopBlank", tank, 0.15f, Y + r + 0.09f, Y + r + 0.11f, new Vector2(-0.62f, 0f), m.Iron);
        b.CylinderZ("BackPort", tank, 0.09f, r - 0.02f, r + 0.08f, new Vector2(-0.35f, Y), m.Dark);
        b.CylinderZ("BackBlank", tank, 0.13f, r + 0.08f, r + 0.1f, new Vector2(-0.35f, Y), m.Iron);
        // the snout: a frustum to the exit window just upstream of the focus
        Transform snout = NoirBuild.AddMesh(NoirBuild.Empty("Snout", tank, new Vector3(0f, Y, 0f)),
            b.StoreMesh(Frustum(x1, 0.08f, GinixLayout.SnoutEnd - 0.004f, GinixLayout.SnoutRadius, 48), "Snout"), m.Dark);
        b.CylinderX("ExitFlange", tank, 2 * GinixLayout.SnoutRadius + 0.012f, GinixLayout.SnoutEnd - 0.006f, GinixLayout.SnoutEnd, new Vector2(Y, 0f), m.Steel);
        b.CylinderX("ExitWindow", tank, 0.012f, GinixLayout.SnoutEnd, GinixLayout.SnoutEnd + 0.0004f, new Vector2(Y, 0f), m.Kapton);
        // the beam pipe from upstream
        b.CylinderX("BeamPipe", tank, 0.06f, -4.2f, x0 - 0.018f, new Vector2(Y, 0f), m.Steel);
        b.CylinderX("PipeFlange", tank, 0.11f, -2.2f, -2.18f, new Vector2(Y, 0f), m.Iron);
        // two cradles on legs
        foreach (float x in new[] { -0.88f, -0.32f }) {
            NoirBuild.Box("Cradle", tank, new Vector3(x, Y - r - 0.03f, 0f), new Vector3(0.08f, 0.06f, 2 * r * 0.9f), m.Iron);
            NoirBuild.Box("Leg", tank, new Vector3(x, (Y - r - 0.06f) / 2, 0f), new Vector3(0.07f, Y - r - 0.06f, 0.07f), m.Iron);
            NoirBuild.Box("Foot", tank, new Vector3(x, 0.01f, 0f), new Vector3(0.22f, 0.02f, 0.5f), m.Iron);
        }
    }


    // ---- the waveguide: a small chip on a vertical slide above the focus, held by a bracket from the snout ----

    private static Transform BuildWaveguide(NoirBuild b, Transform lab, Palette m) {
        Transform root = NoirBuild.Empty("Waveguide", lab, Vector3.zero);
        // the bracket: from the snout's top, forward over the focus
        NoirBuild.Box("Bracket", root, new Vector3(-0.03f, Y + 0.062f, 0f), new Vector3(0.05f, 0.008f, 0.03f), m.Iron);
        NoirBuild.Box("Upright", root, new Vector3(-0.05f, Y + 0.04f, 0f), new Vector3(0.008f, 0.05f, 0.02f), m.Iron);
        NoirBuild.Box("SlideBody", root, new Vector3(0f, Y + 0.045f, 0f), new Vector3(0.016f, 0.026f, 0.02f), m.Dark);
        // the moving part: a rod down to the chip holder and the chip itself (1 × 3 × 4 mm), in the beam when driven in
        Transform slide = NoirBuild.Empty("Slide", root, Vector3.zero);
        b.CylinderY("Rod", slide, 0.004f, Y + 0.006f, Y + 0.034f, m.Steel);
        NoirBuild.Box("Holder", slide, new Vector3(0f, Y + 0.004f, 0f), new Vector3(0.003f, 0.004f, 0.006f), m.Steel);
        NoirBuild.Box("Chip", slide, new Vector3(0f, Y, 0f), new Vector3(0.001f, 0.004f, 0.004f), m.Silicon);
        return slide;
    }


    // ---- the rails: two dark steel bars beside the beam, from the focus to 4.7 m, on posts ----

    private static void BuildRails(NoirBuild b, Transform lab, Palette m) {
        Transform rails = NoirBuild.Empty("Rails", lab, Vector3.zero);
        float length = GinixLayout.RailEnd - GinixLayout.RailStart, mid = (GinixLayout.RailEnd + GinixLayout.RailStart) / 2;
        foreach (float z in new[] { GinixLayout.LatticeRailZ, GinixLayout.ObjectRailZ }) {
            NoirBuild.Box("Rail", rails, new Vector3(mid, GinixLayout.RailTop - 0.015f, z), new Vector3(length, 0.03f, 0.03f), m.Dark);
            for (float x = GinixLayout.RailStart + 0.25f; x < GinixLayout.RailEnd; x += 1.15f) {
                b.CylinderY("Post", rails, 0.04f, 0.015f, GinixLayout.RailTop - 0.03f, new Vector2(x, z), m.Iron);
                b.CylinderY("Base", rails, 0.12f, 0f, 0.015f, new Vector2(x, z), m.Iron);
            }
        }
    }


    // ---- the lattice's stage on the back rail: a carriage, a post, an arm reaching to the beam, the silicon chip with
    // the mesh in its window (the chip faces the source) ----

    private static (Transform, Transform, Renderer) BuildLatticeStage(NoirBuild b, Transform lab, Palette m) {
        Transform carriage = Carriage(b, lab, "LatticeStage", GinixLayout.LatticeRailZ, m);
        Transform slider = NoirBuild.Empty("Slider", carriage, Vector3.zero);
        float side = Mathf.Sign(GinixLayout.LatticeRailZ);
        NoirBuild.Box("Arm", slider, new Vector3(0f, Y, side * (0.004f + 0.11f)), new Vector3(0.002f, 0.003f, 0.22f), m.Steel);
        // the chip: 6 × 6 mm, 0.5 mm thick, a window of 1.2 mm in its middle
        const float chip = 0.006f, window = 0.0012f, thick = 0.0005f;
        Transform frame = NoirBuild.Empty("Chip", slider, new Vector3(0f, Y, 0f));
        FrameAround(frame, chip, window, thick, m.Silicon);
        Transform holder = NoirBuild.Empty("WindowHolder", frame, Vector3.zero);
        holder.localScale = new Vector3(1f, window, window);
        Transform quad = NoirBuild.Primitive(PrimitiveType.Quad, "Mesh", holder, m.Mesh);
        quad.localRotation = Quaternion.Euler(0f, 90f, 0f);                     // faces −x: the source and the camera's side
        quad.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return (carriage, slider, quad.GetComponent<Renderer>());
    }


    // ---- the object's stage on the front rail: the same type (the two read as a pair), a pin with a membrane frame;
    // the picture at its real width on the membrane ----

    private static (Transform, Transform, Transform, Renderer, Transform) BuildObjectStage(NoirBuild b, Transform lab, Palette m) {
        Transform carriage = Carriage(b, lab, "ObjectStage", GinixLayout.ObjectRailZ, m);
        Transform slider = NoirBuild.Empty("Slider", carriage, Vector3.zero);
        float side = Mathf.Sign(GinixLayout.ObjectRailZ);
        NoirBuild.Box("Arm", slider, new Vector3(0f, Y - 0.012f, side * (0.004f + 0.11f)), new Vector3(0.002f, 0.003f, 0.22f), m.Steel);
        // the pin up from the arm to the frame's lower edge
        b.CylinderY("Pin", slider, 0.0012f, Y - 0.0125f, Y - 0.0028f, new Vector2(0f, 0f), m.Steel);
        // the frame: 5 × 5 mm silicon, 0.3 mm thick; the membrane in its window (scaled with the picture)
        Transform frame = NoirBuild.Empty("Frame", slider, new Vector3(0f, Y, 0f));
        FrameAround(frame, 0.005f, 0.0028f, 0.0003f, m.Silicon);
        Transform membrane = NoirBuild.Box("Membrane", frame, Vector3.zero, new Vector3(0.00005f, 0.0014f, 0.0014f), m.Membrane);
        membrane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform holder = NoirBuild.Empty("PictureHolder", frame, new Vector3(-0.00004f, 0f, 0f));
        holder.localScale = new Vector3(1f, 0.001f, 0.001f);
        Transform quad = NoirBuild.Primitive(PrimitiveType.Quad, "Picture", holder, m.Picture);
        quad.localRotation = Quaternion.Euler(0f, 90f, 0f);
        quad.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return (carriage, slider, holder, quad.GetComponent<Renderer>(), membrane);
    }

    // the stage's fixed parts: a carriage on its rail, a post up to the beam's height
    private static Transform Carriage(NoirBuild b, Transform lab, string name, float railZ, Palette m) {
        Transform carriage = NoirBuild.Empty(name, lab, Vector3.zero);
        NoirBuild.Box("Carriage", carriage, new Vector3(0f, GinixLayout.RailTop + 0.012f, railZ), new Vector3(0.05f, 0.024f, 0.05f), m.Iron);
        NoirBuild.Box("Motor", carriage, new Vector3(0f, GinixLayout.RailTop + 0.012f, railZ + Mathf.Sign(railZ) * 0.04f), new Vector3(0.03f, 0.03f, 0.03f), m.Black);
        b.CylinderY("Post", carriage, 0.012f, GinixLayout.RailTop + 0.024f, Y + 0.008f, new Vector2(0f, railZ), m.Dark);
        NoirBuild.Box("Clamp", carriage, new Vector3(0f, Y - (name == "ObjectStage" ? 0.012f : 0f), railZ), new Vector3(0.016f, 0.012f, 0.02f), m.Iron);
        return carriage;
    }

    // a square frame (outer × outer, a square hole of `hole`) in the y-z plane, `thickness` along x
    private static void FrameAround(Transform parent, float outer, float hole, float thickness, Material material) {
        float bar = (outer - hole) / 2, offset = (outer + hole) / 4;            // a bar's middle: hole/2 + bar/2
        NoirBuild.Box("Top", parent, new Vector3(0f, offset, 0f), new Vector3(thickness, bar, outer), material);
        NoirBuild.Box("Bottom", parent, new Vector3(0f, -offset, 0f), new Vector3(thickness, bar, outer), material);
        NoirBuild.Box("Left", parent, new Vector3(0f, 0f, -offset), new Vector3(thickness, hole, bar), material);
        NoirBuild.Box("Right", parent, new Vector3(0f, 0f, offset), new Vector3(thickness, hole, bar), material);
    }


    // ---- the flight tube (vacuum, Ø 20 cm) on saddles; its length follows the stages and the detector ----

    private static (Transform, Transform, Transform, Transform[]) BuildTube(NoirBuild b, Transform lab, Palette m) {
        Transform root = NoirBuild.Empty("FlightTube", lab, Vector3.zero);
        Transform tube = b.CylinderX("Tube", root, 2 * GinixLayout.TubeRadius, 1f, 5f, new Vector2(Y, 0f), m.Iron);   // matte: a long line, no glare
        Transform start = NoirBuild.Empty("StartFlange", root, new Vector3(1f, 0f, 0f));
        b.CylinderX("Flange", start, 2 * GinixLayout.TubeRadius + 0.05f, -0.004f, 0.022f, new Vector2(Y, 0f), m.Iron);
        b.CylinderX("Window", start, 0.06f, -0.0055f, -0.004f, new Vector2(Y, 0f), m.Kapton);
        Transform end = NoirBuild.Empty("EndFlange", root, new Vector3(5f, 0f, 0f));
        b.CylinderX("Flange", end, 2 * GinixLayout.TubeRadius + 0.05f, -0.022f, 0.004f, new Vector2(Y, 0f), m.Iron);
        var supports = new Transform[4];
        for (int i = 0; i < supports.Length; i++) {
            Transform s = NoirBuild.Empty("Support", root, new Vector3(1f + i, 0f, 0f));
            float bottom = Y - GinixLayout.TubeRadius;
            NoirBuild.Box("Saddle", s, new Vector3(0f, bottom - 0.02f, 0f), new Vector3(0.06f, 0.04f, 0.16f), m.Iron);
            b.CylinderY("Post", s, 0.05f, 0.015f, bottom - 0.04f, m.Iron);
            b.CylinderY("Base", s, 0.16f, 0f, 0.015f, m.Iron);
            supports[i] = s;
        }
        return (tube, start, end, supports);
    }


    // ---- the detector: a camera housing at the tube's end on a stand, larger than the window it reads ----

    private static Transform BuildDetector(NoirBuild b, Transform lab, Palette m) {
        Transform root = NoirBuild.Empty("Detector", lab, new Vector3((float)GinixSetup.RealDetectorZ, 0f, 0f));
        NoirBuild.Box("Housing", root, new Vector3(0.24f, Y, 0f), new Vector3(0.42f, 0.32f, 0.32f), m.Dark);
        NoirBuild.Box("Front", root, new Vector3(0.018f, Y, 0f), new Vector3(0.036f, 0.36f, 0.36f), m.Iron);
        for (int i = 0; i < 7; i++) {                                           // cooling fins on the back
            NoirBuild.Box("Fin", root, new Vector3(0.47f + 0.012f * i, Y, 0f), new Vector3(0.004f, 0.26f, 0.26f), m.Iron);
        }
        NoirBuild.Box("Stand", root, new Vector3(0.24f, (Y - 0.16f) / 2, 0f), new Vector3(0.12f, Y - 0.16f, 0.12f), m.Iron);
        NoirBuild.Box("StandFoot", root, new Vector3(0.24f, 0.01f, 0f), new Vector3(0.5f, 0.02f, 0.5f), m.Iron);
        // cables from its back down to the floor and away
        var path = NoirBuild.Join(
            NoirBuild.Bezier(new Vector3(0.56f, Y - 0.06f, 0.06f), new Vector3(0.7f, Y - 0.06f, 0.06f), new Vector3(0.66f, 0.03f, 0.1f), new Vector3(0.9f, 0.012f, 0.1f), 16),
            new List<Vector3> { new Vector3(1.6f, 0.012f, 0.1f) });
        NoirBuild.AddMesh(NoirBuild.Empty("Cable", root, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(path, 0.006f, 10), "DetectorCable"), m.Black);
        return root;
    }


    // ---- the desk: a black table with three monitors — the object plane, the detector, the parameter screen ----

    private static (GinixMonitors, GinixParameterScreen, Transform) BuildDesk(NoirBuild b, Transform lab, GinixController controller, Palette m) {
        Transform desk = NoirBuild.Empty("Desk", lab, DeskCentre);
        desk.localRotation = Quaternion.Euler(0f, DeskYaw, 0f);
        const float width = 1.7f, depth = 0.7f;
        NoirBuild.Box("Top", desk, new Vector3(0f, DeskTop - 0.015f, 0f), new Vector3(width, 0.03f, depth), m.Black);
        foreach (float x in new[] { -1f, 1f }) {
            foreach (float z in new[] { -1f, 1f }) {
                NoirBuild.Box("Leg", desk, new Vector3(x * (width / 2 - 0.05f), (DeskTop - 0.03f) / 2, z * (depth / 2 - 0.05f)),
                    new Vector3(0.04f, DeskTop - 0.03f, 0.04f), m.Iron);
            }
        }
        var monitors = desk.gameObject.AddComponent<GinixMonitors>();
        var parameters = desk.gameObject.AddComponent<GinixParameterScreen>();
        Material text = TMP_Settings.defaultFontAsset.material;

        // three monitors in a shallow arc, each turned towards the middle
        float spacing = ScreenWidth + 0.05f;
        Transform[] screens = new Transform[3];
        for (int i = 0; i < 3; i++) {
            float x = (i - 1) * spacing * 0.99f;
            float turn = (i - 1) * 14f;
            Transform mon = NoirBuild.Empty(i == 0 ? "ObjectMonitor" : i == 1 ? "DetectorMonitor" : "ParameterMonitor", desk,
                new Vector3(x, DeskTop, 0.12f - Mathf.Abs(i - 1) * 0.07f));        // an arc, open towards the viewer
            mon.localRotation = Quaternion.Euler(0f, turn, 0f);
            // stand: a foot plate and a neck
            NoirBuild.Box("Foot", mon, new Vector3(0f, 0.006f, 0.04f), new Vector3(0.2f, 0.012f, 0.15f), m.Black);
            NoirBuild.Box("Neck", mon, new Vector3(0f, 0.15f, 0.065f), new Vector3(0.045f, 0.28f, 0.022f), m.Black);
            // the bezel and the screen (faces −z, towards the viewer)
            float centre = 0.16f + ScreenHeight / 2 + 0.03f;
            NoirBuild.Box("Bezel", mon, new Vector3(0f, centre, 0.035f), new Vector3(ScreenWidth + 0.02f, ScreenHeight + 0.02f, 0.03f), m.Black);
            Transform screen = NoirBuild.Empty("Screen", mon, new Vector3(0f, centre, 0.0195f));
            Transform back = NoirBuild.Primitive(PrimitiveType.Quad, "Black", screen, m.ScreenBlack);
            back.localScale = new Vector3(ScreenWidth, ScreenHeight, 1f);
            back.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            screens[i] = screen;
        }

        // the two picture monitors: the square picture on the left, the captions in the panel on its right
        Renderer[] images = new Renderer[2];
        TextMeshPro[] captions = new TextMeshPro[2], scales = new TextMeshPro[2];
        float imageX = -ScreenWidth / 2 + 0.015f + ImageSide / 2;
        for (int i = 0; i < 2; i++) {
            Transform image = NoirBuild.Primitive(PrimitiveType.Quad, "Picture", screens[i], m.Screen);
            image.localPosition = new Vector3(imageX, 0f, -0.0005f);
            image.localScale = new Vector3(ImageSide, ImageSide, 1f);
            image.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            images[i] = image.GetComponent<Renderer>();
            float panel = ScreenWidth / 2 - (imageX + ImageSide / 2) - 0.03f;   // the caption panel's width
            Transform holder = NoirBuild.Empty("CaptionHolder", screens[i], new Vector3(imageX + ImageSide / 2 + 0.018f + panel / 2, 0f, -0.001f));
            TextMeshPro caption = NoirEditor.Label(holder, "Caption", "", Pale, text);
            caption.fontSize = 0.115f;
            caption.alignment = TextAlignmentOptions.TopLeft;
            caption.rectTransform.sizeDelta = new Vector2(panel, ScreenHeight - 0.03f);
            caption.lineSpacing = 6f;
            captions[i] = caption;
            // the scale bar's label, above the bar in the picture's bottom left (GinixMonitors draws the bar at 40/1024)
            Transform scaleHolder = NoirBuild.Empty("ScaleHolder", screens[i],
                new Vector3(imageX - ImageSide / 2 + ImageSide * 0.039f + 0.03f, -ImageSide / 2 + ImageSide * 0.075f, -0.001f));
            TextMeshPro scale = NoirEditor.Label(scaleHolder, "Scale", "", new Color(0.8f, 0.81f, 0.83f), text);
            scale.fontSize = 0.1f;
            scale.alignment = TextAlignmentOptions.BottomLeft;
            scale.rectTransform.sizeDelta = new Vector2(0.06f, 0.02f);
            scales[i] = scale;
        }

        // the parameter screen: two columns of monospaced text
        TextMeshPro[] columns = new TextMeshPro[2];
        for (int c = 0; c < 2; c++) {
            Transform holder = NoirBuild.Empty(c == 0 ? "LeftHolder" : "RightHolder", screens[2],
                new Vector3(c == 0 ? -ScreenWidth / 4 + 0.008f : ScreenWidth / 4 - 0.004f, 0f, -0.001f));
            TextMeshPro t = NoirEditor.Label(holder, c == 0 ? "Left" : "Right", "", Pale, text);
            t.fontSize = 0.062f;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.rectTransform.sizeDelta = new Vector2(ScreenWidth / 2 - 0.02f, ScreenHeight - 0.024f);
            t.lineSpacing = 2f;
            columns[c] = t;
        }

        NoirBuild.Set(monitors, ("controller", controller), ("objectImage", images[0]), ("detectorImage", images[1]),
            ("objectText", captions[0]), ("detectorText", captions[1]), ("objectScale", scales[0]), ("detectorScale", scales[1]));
        NoirBuild.Set(parameters, ("controller", controller), ("left", columns[0]), ("right", columns[1]));

        // cables from the monitors over the floor towards the stages
        var path = NoirBuild.Join(
            NoirBuild.Bezier(new Vector3(0f, DeskTop + 0.01f, 0.32f), new Vector3(0f, DeskTop + 0.01f, 0.5f), new Vector3(0f, 0.1f, 0.42f), new Vector3(0.05f, 0.01f, 0.6f), 12),
            new List<Vector3> { new Vector3(0.3f, 0.01f, 1.2f) });
        NoirBuild.AddMesh(NoirBuild.Empty("Cable", desk, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(path, 0.005f, 10), "DeskCable"), m.Black);
        return (monitors, parameters, screens[1]);
    }


    // ---- the bench: a black table, the beam from the dark, the tiger on a holder, a detector on a rail whose face shows
    // the picture, a monitor with the picture and its profile ----

    // Snow (Carlo, 2026-12-15: "everywhere", on trial; it was off as in the Dipol: X-rays light no dust). The two
    // systems the scene inherited fill a volume around the endstation and the desk; copies of them ("… (bench)",
    // rebuilt on every run: not in the keep set) fill one over the bench. As in the Foucault: the emitter a sphere
    // scaled to an ellipsoid (the flakes born everywhere in it, not only at a disk on top), the systems in local
    // space at the Kreisel's scale 1.6 (its flake size), about 1 flake/s per m³ (2 on the bench, seen from closer),
    // and their own copy of the flake glowing faintly, so flakes outside the narrow spots still show dimly.
    private static void Snow(Scene scene) {
        const float scale = 1.6f;
        string path = Folder + "/Materials/GinixSnowflake.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null) AssetDatabase.CopyAsset("Assets/Shared/Materials/Snowflake.mat", path);
        var flake = AssetDatabase.LoadAssetAtPath<Material>(path);
        flake.SetColor("_EmissionColor", new Color(0.1f, 0.1f, 0.1f, 1f));
        flake.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(flake);

        void Place(Transform snow, Vector3 centre, Vector3 halfSize, float rate) {
            snow.gameObject.SetActive(true);
            snow.position = centre;
            snow.rotation = Quaternion.identity;
            snow.localScale = Vector3.one * scale;
            var system = snow.GetComponent<ParticleSystem>();
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1f;
            shape.scale = halfSize / scale;
            var main = system.main;
            main.maxParticles = 5000;
            var emission = system.emission;
            emission.rateOverTimeMultiplier = rate;
            snow.GetComponent<ParticleSystemRenderer>().sharedMaterial = flake;
        }

        // endstation and desk: x −1.4 … 6.6 along the beam, up to 3 m, z −2 … 1.2 (≈ 40 m³)
        Vector3 station = new Vector3(2.6f, 1.5f, -0.4f), stationHalf = new Vector3(4f, 1.5f, 1.6f);
        // the bench: its table and the space above it (≈ 6 m³)
        Vector3 bench = BenchOrigin + new Vector3(0.7f, 1.3f, -0.2f), benchHalf = new Vector3(1.4f, 1f, 1f);
        foreach ((string name, float share) in new[] { ("Snow", 2f / 3), ("Snow (fast)", 1f / 3) }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow == null) continue;
            GameObject copy = Object.Instantiate(snow.gameObject);
            copy.name = name == "Snow" ? "Snow (bench)" : "Snow (bench, fast)";
            SceneManager.MoveGameObjectToScene(copy, scene);
            Place(snow, station, stationHalf, 40f * share);
            Place(copy.transform, bench, benchHalf, 12f * share);
        }
    }

    private static Renderer BuildBench(NoirBuild b, Scene scene, GinixController controller, Palette m) {
        Transform bench = NoirBuild.NewRoot(scene, "Bench").transform;
        bench.position = BenchOrigin;
        float y = BenchBeam;
        NoirBuild.Box("Floor", bench, new Vector3(0.6f, -0.01f, -0.4f), new Vector3(4.4f, 0.02f, 3.6f), m.Floor);
        // the table
        NoirBuild.Box("Top", bench, new Vector3(0.6f, BenchTop - 0.02f, 0f), new Vector3(1.9f, 0.04f, 0.6f), m.Black);
        foreach (float x in new[] { -0.28f, 1.48f }) foreach (float z in new[] { -0.24f, 0.24f }) {
            NoirBuild.Box("Leg", bench, new Vector3(x, (BenchTop - 0.04f) / 2, z), new Vector3(0.05f, BenchTop - 0.04f, 0.05f), m.Iron);
        }
        // the beam from the dark: a pipe and a small housing with its exit
        b.CylinderX("BeamPipe", bench, 0.05f, -3.5f, -0.22f, new Vector2(y, 0f), m.Steel);
        NoirBuild.Box("Housing", bench, new Vector3(-0.15f, y, 0f), new Vector3(0.14f, 0.13f, 0.13f), m.Dark);
        b.CylinderY("HousingPost", bench, 0.03f, BenchTop, y - 0.065f, new Vector2(-0.15f, 0f), m.Iron);
        b.CylinderX("Exit", bench, 0.05f, -0.08f, -0.076f, new Vector2(y, 0f), m.Kapton);
        // the tiger: a glass plate in a frame on a post (4 cm wide: an artificial object, not to scale)
        Transform holder = NoirBuild.Empty("ObjectHolder", bench, new Vector3(0.08f, 0f, 0f));
        b.CylinderY("Post", holder, 0.014f, BenchTop, y - 0.035f, m.Dark);
        NoirBuild.Box("Base", holder, new Vector3(0f, BenchTop + 0.006f, 0f), new Vector3(0.06f, 0.012f, 0.06f), m.Iron);
        Transform frame = NoirBuild.Empty("Frame", holder, new Vector3(0f, y, 0f));
        FrameAround(frame, 0.066f, 0.052f, 0.004f, m.Iron);
        Transform pane = NoirBuild.Box("Pane", frame, Vector3.zero, new Vector3(0.001f, 0.052f, 0.052f), m.Membrane);
        pane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Material pictureMaterial = b.Transparent("GinixBenchPicture", new Color(0.13f, 0.13f, 0.14f, 1f), 0.6f, false);
        pictureMaterial.SetFloat("_Cull", (float)CullMode.Off);
        EditorUtility.SetDirty(pictureMaterial);
        Transform pictureHolder = NoirBuild.Empty("PictureHolder", frame, new Vector3(-0.0006f, 0f, 0f));
        pictureHolder.localScale = new Vector3(1f, 0.04f, 0.04f);
        Transform picture = NoirBuild.Primitive(PrimitiveType.Quad, "Picture", pictureHolder, pictureMaterial);
        picture.localRotation = Quaternion.Euler(0f, 90f, 0f);
        picture.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        // the rail and the detector on its carriage; its face (12 cm) looks upstream at the tiger
        NoirBuild.Box("Rail", bench, new Vector3(0.78f, BenchTop + 0.01f, 0f), new Vector3(1.36f, 0.02f, 0.05f), m.Dark);
        Transform carriage = NoirBuild.Empty("Detector", bench, new Vector3(0.115f, 0f, 0f));
        NoirBuild.Box("Slide", carriage, new Vector3(0.05f, BenchTop + 0.03f, 0f), new Vector3(0.09f, 0.02f, 0.08f), m.Iron);
        b.CylinderY("Post", carriage, 0.02f, BenchTop + 0.04f, y - 0.08f, new Vector2(0.05f, 0f), m.Dark);
        NoirBuild.Box("Housing", carriage, new Vector3(0.05f, y, 0f), new Vector3(0.09f, 0.16f, 0.16f), m.Dark);
        Transform face = NoirBuild.Primitive(PrimitiveType.Quad, "Face", carriage, ScreenMaterial(b));
        face.localPosition = new Vector3(0.0045f, y, 0f);
        face.localRotation = Quaternion.Euler(0f, 90f, 0f);                     // visible side towards −x: the tiger
        face.localScale = new Vector3(0.12f, 0.12f, 1f);
        face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var cable = NoirBuild.Join(NoirBuild.Bezier(new Vector3(0.1f, y - 0.05f, 0.05f), new Vector3(0.2f, y - 0.05f, 0.05f),
            new Vector3(0.18f, BenchTop + 0.05f, 0.12f), new Vector3(0.3f, BenchTop + 0.003f, 0.2f), 12));
        NoirBuild.AddMesh(NoirBuild.Empty("Cable", carriage, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(cable, 0.004f, 8), "BenchCable"), m.Black);

        // the monitor at the table's far end, in front, turned to the bench's view
        Transform mon = NoirBuild.Empty("Monitor", bench, new Vector3(1.0f, BenchTop, -0.5f));
        mon.localRotation = Quaternion.Euler(0f, 30f, 0f);                      // its screen towards the bench's start view
        NoirBuild.Box("Foot", mon, new Vector3(0f, 0.006f, 0.04f), new Vector3(0.2f, 0.012f, 0.15f), m.Black);
        NoirBuild.Box("Neck", mon, new Vector3(0f, 0.15f, 0.065f), new Vector3(0.045f, 0.28f, 0.022f), m.Black);
        float centre = 0.16f + ScreenHeight / 2 + 0.03f;
        NoirBuild.Box("Bezel", mon, new Vector3(0f, centre, 0.035f), new Vector3(ScreenWidth + 0.02f, ScreenHeight + 0.02f, 0.03f), m.Black);
        Transform screen = NoirBuild.Empty("Screen", mon, new Vector3(0f, centre, 0.0195f));
        Transform back = NoirBuild.Primitive(PrimitiveType.Quad, "Black", screen, m.ScreenBlack);
        back.localScale = new Vector3(ScreenWidth, ScreenHeight, 1f);
        back.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        float imageX = -ScreenWidth / 2 + 0.015f + ImageSide / 2;
        Transform image = NoirBuild.Primitive(PrimitiveType.Quad, "Picture", screen, ScreenMaterial(b));
        image.localPosition = new Vector3(imageX, 0f, -0.0005f);
        image.localScale = new Vector3(ImageSide, ImageSide, 1f);
        image.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        float panel = ScreenWidth / 2 - (imageX + ImageSide / 2) - 0.03f;
        float panelX = imageX + ImageSide / 2 + 0.018f + panel / 2;
        Transform plot = NoirBuild.Primitive(PrimitiveType.Quad, "Profile", screen, ScreenMaterial(b));   // the profile under the captions
        plot.localPosition = new Vector3(panelX, -ScreenHeight / 2 + 0.015f + 0.035f, -0.0005f);
        plot.localScale = new Vector3(panel, 0.07f, 1f);
        plot.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform captionHolder = NoirBuild.Empty("CaptionHolder", screen, new Vector3(panelX, 0.03f, -0.001f));
        TextMeshPro caption = NoirEditor.Label(captionHolder, "Caption", "", Pale, TMP_Settings.defaultFontAsset.material);
        caption.fontSize = 0.105f;
        caption.alignment = TextAlignmentOptions.TopLeft;
        caption.rectTransform.sizeDelta = new Vector2(panel, ScreenHeight - 0.09f);
        caption.lineSpacing = 4f;

        var view = bench.gameObject.AddComponent<GinixBench>();
        NoirBuild.Set(view, ("controller", controller), ("detectorCarriage", carriage), ("detectorFace", face.GetComponent<Renderer>()),
            ("monitorImage", image.GetComponent<Renderer>()), ("plot", plot.GetComponent<Renderer>()), ("caption", caption),
            ("picture", picture.GetComponent<Renderer>()));

        // its light: a spot from above on the tiger and the rail, a soft one on the monitor
        SpotLight(scene, "BenchLight", BenchOrigin + new Vector3(0.45f, BenchTop, 0f), new Vector3(0.1f, 1f, -0.35f), 1.7f, 46f, 5f);
        SpotLight(scene, "BenchMonitorLight", BenchOrigin + new Vector3(1.0f, BenchTop + 0.2f, -0.5f), new Vector3(-0.5f, 1f, -0.5f), 1.4f, 60f, 1.4f);
        return picture.GetComponent<Renderer>();
    }


    private static void LightAndCamera(Scene scene) {
        Transform target = NoirBuild.NewRoot(scene, "ViewTarget").transform;
        target.position = GinixLayout.OnBeam(0);
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        var orbit = new SerializedObject(cameraObject.GetComponent<OrbitCamera>());
        orbit.FindProperty("target").objectReferenceValue = target;
        orbit.FindProperty("targetOffset").vector3Value = CameraOffset;
        orbit.FindProperty("yaw").floatValue = CameraYaw;
        orbit.FindProperty("pitch").floatValue = CameraPitch;
        orbit.FindProperty("distance").floatValue = CameraDistance;
        orbit.FindProperty("minDistance").floatValue = 0.004f;
        orbit.FindProperty("maxDistance").floatValue = 14f;                   // the whole hutch from afar (Carlo, 2026-12-11)
        orbit.FindProperty("minPitch").floatValue = -8f;
        orbit.FindProperty("maxPitch").floatValue = 85f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 40f;
        cam.fieldOfView = 45f;

        // a hard spot from above on the stages: the pool where everything happens; from a little downstream, so the
        // tank's end face (facing downstream, upstream of the pool) stays out of it
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = new Vector3(0.09f, GinixLayout.RailTop, 0f);
        key.type = LightType.Spot;
        key.transform.position = aim + new Vector3(0.05f, 1f, -0.3f).normalized * 1.6f;
        key.transform.LookAt(aim);
        key.range = 6f;
        key.spotAngle = 22f;                                                    // the pool ends before the tank's end and the tube's start
        key.innerSpotAngle = 12f;
        key.intensity = 6f;
        key.shadows = LightShadows.Soft;

        // a weaker one on the detector, a soft one on the desk so the monitors' frames read
        SpotLight(scene, "DetectorLight", new Vector3((float)GinixSetup.RealDetectorZ + 0.25f, Y, 0f), new Vector3(-0.3f, 1f, -0.5f), 2.2f, 40f, 4f);
        SpotLight(scene, "DeskLight", DeskCentre + new Vector3(0f, DeskTop + 0.2f, 0f), new Vector3(-0.6f, 1f, -0.4f), 1.8f, 70f, 2.2f);

        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.05f, -1f));
            rimLight.GetComponent<Light>().intensity = 1.1f;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.035f, 0.035f, 0.038f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.55f;
    }

    private static void SpotLight(Scene scene, string name, Vector3 aim, Vector3 from, float distance, float angle, float intensity) {
        Transform old = NoirEditor.FindInScene(scene, name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var go = NoirBuild.NewRoot(scene, name);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        go.transform.position = aim + from.normalized * distance;
        go.transform.LookAt(aim);
        l.range = distance * 3f;
        l.spotAngle = angle;
        l.innerSpotAngle = angle * 0.6f;
        l.intensity = intensity;
        l.shadows = LightShadows.Soft;
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform lab = NoirEditor.FindInScene(scene, "Lab");
        GinixController controller = lab != null ? lab.GetComponent<GinixController>() : null;
        if (controller == null) {
            Fail("Run Ginix → 1 Build apparatus first (the scene needs the Lab with its controller).");
            return false;
        }
        Transform old = NoirEditor.FindInScene(scene, "Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.NewRoot(scene, "Helpers").transform;
        GinixApparatus apparatus = lab.GetComponent<GinixApparatus>();

        // the Strahlkegel: a square pyramid from the focus to the window's edges, faint (LightShaft)
        Material coneMaterial = b.LoadOrCreate("GinixCone", "Noir/LightShaft");
        coneMaterial.SetColor("_Color", new Color(0.85f, 0.87f, 0.9f));
        coneMaterial.SetFloat("_Intensity", 0.05f);
        coneMaterial.SetFloat("_EdgePower", 1.2f);
        coneMaterial.SetFloat("_FadePower", 0f);
        EditorUtility.SetDirty(coneMaterial);
        Transform cone = NoirBuild.AddMesh(NoirBuild.Empty("Cone", helpers, GinixLayout.OnBeam(0)), b.StoreMesh(Pyramid(), "Cone"), coneMaterial);
        cone.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        cone.gameObject.SetActive(false);
        NoirBuild.Set(apparatus, ("cone", cone));

        // the carpet in the beam, with its stretch caption
        Material sheetMaterial = b.LoadOrCreate("GinixSheet", "Noir/GinixSheet");
        sheetMaterial.SetColor("_Color", new Color(0.9f, 0.92f, 0.95f));
        sheetMaterial.SetFloat("_Intensity", 0.55f);
        sheetMaterial.SetFloat("_EndFade", 0.03f);
        sheetMaterial.SetFloat("_EdgeOn", 0.6f);
        EditorUtility.SetDirty(sheetMaterial);
        Transform sheetObject = NoirBuild.Empty("CarpetSheet", helpers, Vector3.zero);
        sheetObject.gameObject.AddComponent<MeshFilter>();
        var sheetRenderer = sheetObject.gameObject.AddComponent<MeshRenderer>();
        sheetRenderer.sharedMaterial = sheetMaterial;
        sheetRenderer.shadowCastingMode = ShadowCastingMode.Off;
        var sheet = sheetObject.gameObject.AddComponent<GinixCarpetSheet>();
        Material labelMaterial = NoirEditor.LabelOverlayMaterial(Folder + "/Materials/GinixLabel.mat", new Color(0f, 0f, 0f, 0.8f));
        Transform captionHolder = NoirBuild.Empty("CaptionHolder", sheetObject, Vector3.zero);
        TextMeshPro caption = NoirEditor.Label(captionHolder, "Caption", "", Pale, labelMaterial);
        caption.fontSize = 0.25f;
        caption.rectTransform.sizeDelta = new Vector2(0.5f, 0.05f);
        NoirBuild.Set(sheet, ("controller", controller), ("caption", caption), ("captionHolder", captionHolder));
        sheetObject.gameObject.SetActive(false);

        // the planes' labels: holders the script places and turns to the camera
        Transform labelRoot = NoirBuild.Empty("Labels", helpers, Vector3.zero);
        var labels = labelRoot.gameObject.AddComponent<GinixLabels>();
        Transform Label(string name, string text) {
            Transform holder = NoirBuild.Empty(name, labelRoot, Vector3.zero);
            TextMeshPro t = NoirEditor.Label(holder, "Text", text, Pale, labelMaterial);
            t.fontSize = 1f;
            t.rectTransform.sizeDelta = new Vector2(8f, 1.2f);
            return holder;
        }
        Transform camera = NoirEditor.FindInScene(scene, "Main Camera");
        NoirBuild.Set(labels, ("controller", controller), ("apparatus", apparatus), ("cam", camera.GetComponent<Camera>()),
            ("focus", Label("Focus", "Fokus")), ("lattice", Label("Lattice", "Gitter")), ("objectPlane", Label("ObjectPlane", "Objekt")),
            ("detector", Label("Detector", "Detektor")));
        labelRoot.gameObject.SetActive(false);

        // the bench's beam: a plane wave, a faint column 4 cm across (the same chip as the cone)
        Transform beam = b.CylinderX("BenchBeam", helpers, 0.05f, -0.08f, 1.5f, new Vector2(BenchBeam, 0f), coneMaterial);
        beam.localPosition += BenchOrigin;
        beam.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        beam.gameObject.SetActive(false);

        var board = helpers.gameObject.AddComponent<GinixHelpers>();
        NoirBuild.Set(board, ("controller", controller), ("cone", cone.gameObject), ("sheet", sheet), ("labels", labels),
            ("benchBeam", beam.gameObject));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Ginix helpers added.");
        return true;
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform lab = NoirEditor.FindInScene(scene, "Lab");
        Transform helpers = NoirEditor.FindInScene(scene, "Helpers");
        if (lab == null || helpers == null || helpers.GetComponent<GinixHelpers>() == null) {
            Fail("Run Ginix → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        var bridge = NoirBuild.Ensure<GinixBridge>(go);
        // the views' poses are tuned in GinixViews' defaults: re-added on every run, so a changed default arrives
        GinixViews oldViews = go.GetComponent<GinixViews>();
        if (oldViews != null) Object.DestroyImmediate(oldViews);
        var views = go.AddComponent<GinixViews>();
        var controller = lab.GetComponent<GinixController>();
        var apparatus = lab.GetComponent<GinixApparatus>();
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        Transform target = NoirEditor.FindInScene(scene, "ViewTarget");
        Transform middle = NoirEditor.FindInScene(scene, "Lab/Desk/DetectorMonitor/Screen");
        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("cam", cameraObject.GetComponent<Camera>()),
            ("orbitTarget", target), ("controller", controller), ("apparatus", apparatus), ("monitors", middle));
        NoirBuild.SetArray(views, "screens", new Object[] {
            NoirEditor.FindInScene(scene, "Lab/Desk/ObjectMonitor/Screen"), middle, NoirEditor.FindInScene(scene, "Lab/Desk/ParameterMonitor/Screen") });
        Transform bench = NoirEditor.FindInScene(scene, "Bench");
        NoirBuild.Set(views, ("benchDetector", bench.Find("Detector/Face")), ("benchMonitor", bench.Find("Monitor/Screen")));
        var vso = new SerializedObject(views);
        vso.FindProperty("benchCentre").vector3Value = BenchOrigin + new Vector3(0.6f, BenchBeam - 0.12f, -0.25f);
        vso.ApplyModifiedPropertiesWithoutUndo();
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<GinixHelpers>()), ("views", views),
            ("apparatus", apparatus), ("bench", bench.GetComponent<GinixBench>()));
        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses GinixBridge.");
        return true;
    }


    // ---- meshes ----

    // a frustum along x from (x0, r0) to (x1, r1), open ends, outward normals
    private static Mesh Frustum(float x0, float r0, float x1, float r1, int segments) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        float slope = (r0 - r1) / (x1 - x0);
        for (int i = 0; i <= segments; i++) {
            float a = 2 * Mathf.PI * i / segments;
            var radial = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            Vector3 normal = (radial + Vector3.right * slope).normalized;
            v.Add(new Vector3(x0, 0f, 0f) + radial * r0);
            v.Add(new Vector3(x1, 0f, 0f) + radial * r1);
            n.Add(normal);
            n.Add(normal);
        }
        for (int i = 0; i < segments; i++) {
            int k = 2 * i;
            tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
        }
        var mesh = new Mesh { name = "Frustum" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        // the winding: make the faces point out
        Vector3[] vs = mesh.vertices;
        Vector3 cross = Vector3.Cross(vs[2] - vs[0], vs[1] - vs[0]);
        if (Vector3.Dot(cross, n[0]) < 0) {
            tri.Clear();
            for (int i = 0; i < segments; i++) {
                int k = 2 * i;
                tri.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            mesh.SetTriangles(tri, 0);
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    // the cone's square pyramid: apex at the origin, base at x = 1 with corners (1, ±1, ±1); scaled by the apparatus to
    // (z_D, half the window, half the window). UV v from 0 at the apex to 1 at the base (LightShaft)
    private static Mesh Pyramid() {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        Vector3[] corners = { new Vector3(1, -1, -1), new Vector3(1, 1, -1), new Vector3(1, 1, 1), new Vector3(1, -1, 1) };
        for (int f = 0; f < 4; f++) {
            Vector3 a = corners[f], c = corners[(f + 1) % 4];
            Vector3 normal = Vector3.Cross(a, c).normalized;
            if (Vector3.Dot(normal, (a + c) / 2 - Vector3.right) < 0) normal = -normal;
            int i = v.Count;
            v.AddRange(new[] { Vector3.zero, a, c });
            n.AddRange(new[] { normal, normal, normal });
            uv.AddRange(new[] { new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
            tri.AddRange(new[] { i, i + 1, i + 2 });
        }
        var mesh = new Mesh { name = "Pyramid" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
