using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// Hertzscher Dipol und Lecher-Leitung (dipole_plan.md): a decimetre-wave kit at 434 MHz on a long black bench — the
// transmitter with a λ/2 dipole (or a short Hertzian one) on its mast, a receiving dipole with a lamp, turnable about
// the line of sight, a reflector plate, and the Lecher line with its short bar, its sliding lamp and a ruler — plus the
// field drawn by Noir/DipoleField on a vertical plane through the bench's line of sight and on the transmitter's
// equatorial plane. DipoleScene.unity started as a file copy of StirlingScene.unity (camera with rim light, key light,
// volume, snow); the steps below take out the Stirling-Motor and build the kit from primitives and generated meshes
// (NoirBuild). They stay rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   Dipole → 1 Build apparatus     removes the Stirling's objects; the Lab (DipoleController) with the floor, the bench,
//                                  the transmitter, receiver, reflector and Lecher line (the controller shows what the
//                                  tab needs); light and camera
//   Dipole → 2 Add helpers         the field's two surfaces, the radiation pattern, the Lecher line's curves; the switchboard
//   Dipole → 3 Use web bridge      DipoleBridge, SimulationTime and the views on the WebBridge object
//   Dipole → Set up everything     all three in order (also DipoleSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up; the bench along x, its front towards −z (the camera); the transmitter at TransmitterX, the line of
// sight along +x: receiver, plate and Lecher line lie to its right. The field plane is the x-y plane through z = 0.
public static class DipoleSceneSetup {
    private const string Folder = "Assets/Dipole";
    private const string ScenePath = "Assets/Dipole/DipoleScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";

    private const float CameraDistance = 2.4f, CameraYaw = 0f, CameraPitch = 6f;
    private static readonly Vector3 StartOffset = new Vector3(0.45f, 0.2f, 0f);  // from the view target (the feed point)
    private const float FloorRadius = 3.6f;                                     // ≈ 1.5 camera distances (shared palette)

    // the bench
    private const float BenchTop = 0.78f, BenchLength = 5.0f, BenchDepth = 0.9f, BenchThickness = 0.04f;

    // the transmitter (estimated): its box, the dipole's feed point
    private const float TransmitterX = -0.6f;
    private const float BoxWidth = 0.24f, BoxHeight = 0.14f, BoxDepth = 0.18f;
    private const float DipoleY = 1.14f;                                        // the feed point, world
    private const float Lambda = 0.69077f;                                      // c / 434 MHz
    private const float HalfLength = Lambda / 4;                                // each rod of the λ/2 dipole

    // the Lecher line: wires 4 cm apart at LecherY, from the coupling loop's short (s = 0) to 4½ half-waves
    private const float LecherY = BenchTop + 0.12f;
    private const float LecherStartX = TransmitterX + BoxWidth / 2 + 0.013f;
    private const float LecherLength = 4.5f * Lambda / 2;
    private const float WireZ = 0.02f;
    private const float RulerZ = -0.075f;

    private static readonly Color Pale = new Color(0.62f, 0.64f, 0.66f);
    private static readonly Color Copper = new Color(1f, 0.55f, 0.3f);         // the current's hue (Elektromotor)
    private static readonly Color32 Yellow = new Color32(245, 209, 10, 255);   // the page's --yellow (B)


    [MenuItem("Dipole/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("Dipole/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Dipole/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Dipole/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod DipoleSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        if (Application.isBatchMode) Debug.LogError("DipoleSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Dipole scene", message, "OK");
    }


    // the shared metals plus this scene's few: the plate (a large surface: dark, little gloss), the bulbs' glass, the
    // filaments (coloured by DipoleLamp), the pilot lamp (coloured by the controller), the scales' print
    private class Palette {
        public Material Steel, Chrome, Dark, Iron, Black, Floor, Plate, Glass, Filament, Pilot, Print, Marker;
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
        // everything but camera, light and volume (the Stirling's objects on the first run, the Lab after); the snow
        // stays off: the field's glow is this scene's light in the dark
        var keep = new HashSet<string> { "Main Camera", "KeyLight", "Global Volume", "Snow", "Snow (fast)" };
        foreach (GameObject root in scene.GetRootGameObjects()) {
            if (!keep.Contains(root.name)) Object.DestroyImmediate(root);
        }
        foreach (string name in new[] { "Snow", "Snow (fast)" }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow != null) snow.gameObject.SetActive(false);
        }

        var b = new NoirBuild(Folder);
        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        var m = new Palette {
            Steel = shared["LectureSteel"], Chrome = shared["LectureChrome"], Dark = shared["LectureDarkSteel"],
            Iron = shared["LectureCastIron"], Black = shared["LectureBlack"], Floor = shared["LectureFloor"],
            Plate = Lit(b, "DipolePlate", new Color32(52, 53, 57, 255), 0.55f, 0.32f),
            Glass = b.Transparent("DipoleBulb", new Color(0.55f, 0.58f, 0.6f, 0.06f), 0.95f, true),
            Filament = b.Unlit("DipoleFilament", new Color(0.08f, 0.08f, 0.085f), true),
            Pilot = b.Unlit("DipolePilot", new Color(0.09f, 0.015f, 0.018f), false),
            Print = b.Unlit("DipolePrint", new Color(0.55f, 0.56f, 0.58f), true),
            Marker = AssetDatabase.LoadAssetAtPath<Material>($"{NoirEditor.SharedMaterialFolder}/Marker.mat"),
        };

        Transform lab = NoirBuild.NewRoot(scene, "Lab").transform;
        b.CylinderY("Floor", lab, 2 * FloorRadius, -0.001f, 0f, m.Floor);
        var controller = lab.gameObject.AddComponent<DipoleController>();

        BuildBench(lab, m);
        (GameObject halfWave, GameObject hertz, GameObject loop, Renderer pilot) = BuildTransmitter(b, lab, m);
        (Transform receiver, Transform rotor) = BuildReceiver(b, lab, controller, m);
        Transform reflector = BuildReflector(lab, m);
        (GameObject lecher, Transform bar, Transform lamp) = BuildLecher(b, lab, controller, m);

        NoirBuild.Set(controller, ("halfWaveAntenna", halfWave), ("hertzAntenna", hertz), ("couplingLoop", loop),
            ("receiverRoot", receiver), ("receiverRotor", rotor), ("reflectorRoot", reflector), ("lecher", lecher),
            ("barRoot", bar), ("voltageLampRoot", lamp), ("pilotLamp", pilot));
        SetVector(controller, "transmitterCentre", new Vector3(TransmitterX, DipoleY, 0f));
        NoirBuild.SetFloats(controller, ("lecherStartX", LecherStartX));

        LightAndCamera(scene);

        Selection.activeGameObject = lab.gameObject;
        Debug.Log("Dipole apparatus built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }


    // ---- the bench: a long black top on cast-iron legs ----

    private static void BuildBench(Transform lab, Palette m) {
        Transform bench = NoirBuild.Empty("Bench", lab, Vector3.zero);
        NoirBuild.Box("Top", bench, new Vector3(0f, BenchTop - BenchThickness / 2, 0f), new Vector3(BenchLength, BenchThickness, BenchDepth), m.Black);
        float legHeight = BenchTop - BenchThickness;
        foreach (float x in new[] { -1f, 1f }) {
            foreach (float z in new[] { -1f, 1f }) {
                NoirBuild.Box("Leg", bench, new Vector3(x * (BenchLength / 2 - 0.08f), legHeight / 2, z * (BenchDepth / 2 - 0.06f)),
                    new Vector3(0.06f, legHeight, 0.06f), m.Iron);
            }
            NoirBuild.Box("Rail", bench, new Vector3(x * (BenchLength / 2 - 0.08f), 0.12f, 0f), new Vector3(0.04f, 0.04f, BenchDepth - 0.12f), m.Iron);
        }
        NoirBuild.Box("Stretcher", bench, new Vector3(0f, 0.12f, 0f), new Vector3(BenchLength - 0.16f, 0.04f, 0.04f), m.Iron);
    }


    // ---- the transmitter: a box with a dial and a pilot lamp, the dipole on a mast; the Lecher line's socket ----

    private static (GameObject, GameObject, GameObject, Renderer) BuildTransmitter(NoirBuild b, Transform lab, Palette m) {
        Transform root = NoirBuild.Empty("Transmitter", lab, new Vector3(TransmitterX, BenchTop, 0f));
        float feet = 0.008f, front = -BoxDepth / 2;
        NoirBuild.Box("Case", root, new Vector3(0f, feet + (BoxHeight - feet) / 2, 0f), new Vector3(BoxWidth, BoxHeight - feet, BoxDepth), m.Black);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", root, 0.014f, 0f, feet, new Vector2(x * (BoxWidth / 2 - 0.02f), z * (BoxDepth / 2 - 0.02f)), m.Black);
        }
        NoirBuild.Box("Panel", root, new Vector3(0f, feet + (BoxHeight - feet) / 2, front - 0.001f),
            new Vector3(BoxWidth - 0.012f, BoxHeight - feet - 0.012f, 0.002f), m.Dark);
        // the tuning dial, its index, the pilot lamp, the frequency
        Transform dial = b.CylinderZ("Dial", root, 0.036f, front - 0.016f, front - 0.002f, new Vector2(-0.05f, 0.072f), m.Black);
        NoirBuild.Box("Index", root, new Vector3(-0.05f, 0.082f, front - 0.0165f), new Vector3(0.0016f, 0.012f, 0.001f), m.Print)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform pilot = NoirBuild.Primitive(PrimitiveType.Sphere, "Pilot", root, m.Pilot);
        pilot.localPosition = new Vector3(0.075f, 0.1f, front - 0.003f);
        pilot.localScale = Vector3.one * 0.009f;
        pilot.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform captionHolder = NoirBuild.Empty("CaptionHolder", root, new Vector3(0.045f, 0.045f, front - 0.0025f));
        TextMeshPro caption = NoirEditor.Label(captionHolder, "Caption", "434 MHz", Pale, TMP_Settings.defaultFontAsset.material);
        caption.fontSize = 0.2f;
        caption.rectTransform.sizeDelta = new Vector2(0.1f, 0.02f);

        // the mast behind the dipole, an arm forward to the feed block; the dipole hangs in front of the mast
        float feedY = DipoleY - BenchTop;
        b.CylinderY("Mast", root, 0.018f, BoxHeight, feedY + 0.01f, new Vector2(0f, 0.065f), m.Black);
        NoirBuild.Box("Arm", root, new Vector3(0f, feedY, 0.033f), new Vector3(0.016f, 0.016f, 0.064f), m.Black);
        NoirBuild.Box("FeedBlock", root, new Vector3(0f, feedY, 0f), new Vector3(0.022f, 0.032f, 0.022f), m.Black);

        // the λ/2 dipole: two chrome rods of λ/4 (the model's h; the real one is shortened to resonance)
        Transform halfWave = NoirBuild.Empty("HalfWave", root, Vector3.zero);
        b.CylinderY("RodUpper", halfWave, 0.006f, feedY + 0.016f, feedY + HalfLength, m.Chrome);
        b.CylinderY("RodLower", halfWave, 0.006f, feedY - HalfLength, feedY - 0.016f, m.Chrome);
        // the short (Hertzian) dipole: rods with balls on their ends, as Hertz's oscillator: the balls' capacity makes the
        // current along the rods uniform
        Transform hertz = NoirBuild.Empty("Hertz", root, Vector3.zero);
        b.CylinderY("RodUpper", hertz, 0.005f, feedY + 0.016f, feedY + 0.046f, m.Chrome);
        b.CylinderY("RodLower", hertz, 0.005f, feedY - 0.046f, feedY - 0.016f, m.Chrome);
        foreach (float s in new[] { -1f, 1f }) {
            Transform ball = NoirBuild.Primitive(PrimitiveType.Sphere, s > 0 ? "BallUpper" : "BallLower", hertz, m.Steel);
            ball.localPosition = new Vector3(0f, feedY + s * 0.058f, 0f);
            ball.localScale = Vector3.one * 0.026f;
        }
        hertz.gameObject.SetActive(false);

        // the Lecher line's socket on the right side with the coupling loop's short (s = 0)
        Transform loop = NoirBuild.Empty("CouplingLoop", root, Vector3.zero);
        NoirBuild.Box("Socket", loop, new Vector3(BoxWidth / 2 + 0.005f, LecherY - BenchTop, 0f), new Vector3(0.01f, 0.03f, 0.07f), m.Black);
        b.CylinderZ("Short", loop, 0.0024f, -WireZ - 0.0012f, WireZ + 0.0012f, new Vector2(LecherStartX - TransmitterX, LecherY - BenchTop), m.Steel);
        loop.gameObject.SetActive(false);

        return (halfWave.gameObject, hertz.gameObject, loop.gameObject, pilot.GetComponent<Renderer>());
    }


    // ---- the receiver: a λ/2 dipole with a lamp at its feed, turnable about the line of sight on a stand ----

    private static (Transform, Transform) BuildReceiver(NoirBuild b, Transform lab, DipoleController controller, Palette m) {
        Transform root = NoirBuild.Empty("Receiver", lab, new Vector3(TransmitterX + 0.8f, BenchTop, 0f));
        float feedY = DipoleY - BenchTop, standX = 0.12f;
        b.CylinderY("Base", root, 0.11f, 0f, 0.014f, new Vector2(standX, 0f), m.Iron);
        b.CylinderY("Rod", root, 0.012f, 0.014f, feedY + 0.012f, new Vector2(standX, 0f), m.Dark);
        NoirBuild.Box("Bearing", root, new Vector3(standX, feedY, 0f), new Vector3(0.03f, 0.03f, 0.03f), m.Iron);
        // the angle scale: a dark disc facing the transmitter, a tick every 15°
        b.CylinderX("Disc", root, 0.074f, 0.088f, 0.091f, new Vector2(feedY, 0f), m.Black);
        Transform ticks = NoirBuild.AddMesh(NoirBuild.Empty("Ticks", root, new Vector3(0.0875f, feedY, 0f)), b.StoreMesh(AngleTicks(), "AngleTicks"), m.Print);
        ticks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        Transform rotor = NoirBuild.Empty("Rotor", root, new Vector3(0f, feedY, 0f));
        NoirBuild.Box("Hub", rotor, Vector3.zero, new Vector3(0.02f, 0.026f, 0.026f), m.Black);
        b.CylinderX("Axle", rotor, 0.008f, 0.01f, standX - 0.015f, Vector2.zero, m.Black);
        b.CylinderY("RodUpper", rotor, 0.005f, 0.014f, HalfLength, m.Chrome);
        b.CylinderY("RodLower", rotor, 0.005f, -HalfLength, -0.014f, m.Chrome);
        // the red pointer on the axle, in front of the scale
        Transform pointer = NoirBuild.Box("Pointer", rotor, new Vector3(0.086f, 0.026f, 0f), new Vector3(0.0015f, 0.018f, 0.0022f), m.Marker);
        pointer.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        // the lamp at the feed, on the side towards the transmitter; its filament along the rods
        Bulb(b, rotor, "Lamp", new Vector3(-0.017f, 0f, 0f), 0.013f, m, controller, DipoleLampKind.Receiver, Vector3.up);
        root.gameObject.SetActive(false);
        return (root, rotor);
    }


    // ---- the reflector: a large dark metal plate on two feet, its front face at the root's x ----

    private static Transform BuildReflector(Transform lab, Palette m) {
        Transform root = NoirBuild.Empty("Reflector", lab, new Vector3(TransmitterX + 1.4f, BenchTop, 0f));
        float centreY = DipoleY - BenchTop;
        const float height = 0.70f, width = 0.90f, thickness = 0.003f;
        NoirBuild.Box("Plate", root, new Vector3(thickness / 2, centreY, 0f), new Vector3(thickness, height, width), m.Plate);
        foreach (float z in new[] { -1f, 1f }) {
            NoirBuild.Box("Foot", root, new Vector3(0.002f, 0.01f, z * (width / 2 - 0.05f)), new Vector3(0.16f, 0.02f, 0.045f), m.Iron);
            foreach (float x in new[] { -0.005f, 0.008f }) {
                NoirBuild.Box("Clamp", root, new Vector3(x, 0.036f, z * (width / 2 - 0.05f)), new Vector3(0.006f, 0.034f, 0.014f), m.Iron);
            }
        }
        root.gameObject.SetActive(false);
        return root;
    }


    // ---- the Lecher line: two wires from the coupling loop to an end post, a ruler, the bar and the lamp carriage ----

    private static (GameObject, Transform, Transform) BuildLecher(NoirBuild b, Transform lab, DipoleController controller, Palette m) {
        Transform root = NoirBuild.Empty("Lecher", lab, Vector3.zero);
        foreach (float z in new[] { -WireZ, WireZ }) {
            b.CylinderX(z < 0 ? "WireFront" : "WireBack", root, 0.002f, LecherStartX, LecherStartX + LecherLength + 0.006f, new Vector2(LecherY, z), m.Steel);
        }
        // the end post (an insulator: the open end) and a support near the loop
        float endX = LecherStartX + LecherLength + 0.012f;
        b.CylinderY("EndPost", root, 0.016f, BenchTop, LecherY - 0.004f, new Vector2(endX, 0f), m.Black);
        NoirBuild.Box("EndBar", root, new Vector3(endX, LecherY, 0f), new Vector3(0.014f, 0.012f, 0.064f), m.Black);
        b.CylinderY("EndFoot", root, 0.07f, BenchTop, BenchTop + 0.01f, new Vector2(endX, 0f), m.Iron);

        // the ruler on the bench in front of the wires: a black strip, a tick per centimetre, numbers every 10 cm
        Transform ruler = NoirBuild.Empty("Ruler", root, new Vector3(LecherStartX, BenchTop, RulerZ));
        NoirBuild.Box("Strip", ruler, new Vector3(0.8f, 0.0015f, 0f), new Vector3(1.62f, 0.003f, 0.036f), m.Black);
        Transform scale = NoirBuild.AddMesh(NoirBuild.Empty("Scale", ruler, new Vector3(0f, 0.0031f, 0.018f)), b.StoreMesh(RulerTicks(), "RulerTicks"), m.Print);
        scale.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Material text = TMP_Settings.defaultFontAsset.material;
        for (int cm = 0; cm <= 160; cm += 10) {
            Transform holder = NoirBuild.Empty($"Number{cm}", ruler, new Vector3(cm / 100f, 0.0032f, -0.008f));
            holder.localRotation = Quaternion.Euler(90f, 0f, 0f);                // lying flat, readable from the front
            TextMeshPro t = NoirEditor.Label(holder, "Number", cm == 0 ? "0 cm" : cm.ToString(), Pale, text);
            t.fontSize = 0.075f;
            t.rectTransform.sizeDelta = new Vector2(0.05f, 0.012f);
        }

        // the short bar: across both wires, a small lamp in its middle (lights at a current maximum), a handle
        Transform bar = NoirBuild.Empty("Bar", root, new Vector3(LecherStartX + Lambda, LecherY, 0f));
        NoirBuild.Box("Bridge", bar, new Vector3(0f, 0.006f, 0f), new Vector3(0.008f, 0.007f, 2 * WireZ + 0.016f), m.Dark);
        foreach (float z in new[] { -WireZ, WireZ }) {
            NoirBuild.Box("Contact", bar, new Vector3(0f, 0.0015f, z), new Vector3(0.01f, 0.004f, 0.006f), m.Dark);
        }
        b.CylinderY("Handle", bar, 0.008f, 0.0095f, 0.075f, new Vector2(0f, 0.012f), m.Black);
        Bulb(b, bar, "Lamp", new Vector3(0f, 0.018f, -0.01f), 0.012f, m, controller, DipoleLampKind.LecherBar, Vector3.forward);

        // the lamp carriage: an insulating block on two spring contacts, the lamp across the wires, a handle
        Transform carriage = NoirBuild.Empty("VoltageLamp", root, new Vector3(LecherStartX + 0.5f, LecherY, 0f));
        NoirBuild.Box("Block", carriage, new Vector3(0f, 0.024f, 0f), new Vector3(0.016f, 0.01f, 2 * WireZ + 0.024f), m.Black);
        foreach (float z in new[] { -WireZ, WireZ }) {
            b.CylinderY("Spring", carriage, 0.0016f, 0.001f, 0.019f, new Vector2(0f, z), m.Steel);
        }
        b.CylinderY("Handle", carriage, 0.008f, 0.029f, 0.085f, new Vector2(0f, WireZ + 0.008f), m.Black);
        Bulb(b, carriage, "Lamp", new Vector3(0f, 0.037f, -0.004f), 0.013f, m, controller, DipoleLampKind.LecherVoltage, Vector3.forward);

        root.gameObject.SetActive(false);
        return (root.gameObject, bar, carriage);
    }

    // a small bulb: clear glass, a filament (DipoleLamp colours it by its temperature) along `axis`, a faint light
    private static void Bulb(NoirBuild b, Transform parent, string name, Vector3 position, float diameter, Palette m,
                             DipoleController controller, DipoleLampKind kind, Vector3 axis) {
        Transform root = NoirBuild.Empty(name, parent, position);
        Transform glass = NoirBuild.Primitive(PrimitiveType.Sphere, "Glass", root, m.Glass);
        glass.localScale = Vector3.one * diameter;
        glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform filament = b.CylinderY("Filament", root, 0.0012f, -0.25f * diameter, 0.25f * diameter, m.Filament);
        filament.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        filament.localPosition = Vector3.zero;
        filament.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Light light = root.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 0.25f;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        light.enabled = false;
        var lamp = root.gameObject.AddComponent<DipoleLamp>();
        NoirBuild.Set(lamp, ("controller", controller), ("filament", filament.GetComponent<Renderer>()), ("glowLight", light));
        var so = new SerializedObject(lamp);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.ApplyModifiedPropertiesWithoutUndo();
    }


    private static void LightAndCamera(Scene scene) {
        Transform target = NoirBuild.NewRoot(scene, "ViewTarget").transform;
        target.position = new Vector3(TransmitterX, DipoleY, 0f);
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        var orbit = new SerializedObject(cameraObject.GetComponent<OrbitCamera>());
        orbit.FindProperty("target").objectReferenceValue = target;
        orbit.FindProperty("targetOffset").vector3Value = StartOffset;
        orbit.FindProperty("yaw").floatValue = CameraYaw;
        orbit.FindProperty("pitch").floatValue = CameraPitch;
        orbit.FindProperty("distance").floatValue = CameraDistance;
        orbit.FindProperty("minDistance").floatValue = 0.25f;
        orbit.FindProperty("maxDistance").floatValue = 5.5f;
        orbit.FindProperty("minPitch").floatValue = 2f;
        orbit.FindProperty("maxPitch").floatValue = 88f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 40f;

        // a soft spot from the front left above, wide enough for the bench from the transmitter to the plate; the field
        // is self-lit and carries the picture
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = new Vector3(TransmitterX + 0.6f, 0.98f, 0f);
        key.type = LightType.Spot;
        key.transform.position = aim + new Vector3(-0.35f, 0.8f, -0.5f).normalized * 3.4f;
        key.transform.LookAt(aim);
        key.range = 9f;
        key.spotAngle = 64f;
        key.innerSpotAngle = 34f;
        key.intensity = 34f;
        key.shadows = LightShadows.Soft;
        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.06f, -1f));
            rimLight.GetComponent<Light>().intensity = 1.4f;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.04f, 0.04f, 0.043f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.55f;
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform lab = NoirEditor.FindInScene(scene, "Lab");
        DipoleController controller = lab != null ? lab.GetComponent<DipoleController>() : null;
        if (controller == null) {
            Fail("Run Dipole → 1 Build apparatus first (the scene needs the Lab with its controller).");
            return false;
        }
        Transform old = NoirEditor.FindInScene(scene, "Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.NewRoot(scene, "Helpers").transform;

        // the field: the vertical plane through the line of sight (from the bench's top up), the equatorial plane
        Material planeMaterial = FieldMaterial(b, "DipoleFieldPlane", 0f);
        Material discMaterial = FieldMaterial(b, "DipoleFieldDisc", 1f);
        Mesh planeMesh = b.StoreMesh(Rectangle(new Vector3(TransmitterX - 1.7f, BenchTop, 0f), Vector3.right * 4.6f, Vector3.up * (DipoleY + 1.3f - BenchTop)), "FieldPlane");
        Mesh discMesh = b.StoreMesh(Rectangle(new Vector3(TransmitterX - 2.6f, DipoleY, -2.6f), Vector3.right * 5.2f, Vector3.forward * 5.2f), "FieldDisc");
        Renderer plane = Surface("FieldPlane", helpers, planeMesh, planeMaterial);
        Renderer disc = Surface("FieldDisc", helpers, discMesh, discMaterial);
        var field = helpers.gameObject.AddComponent<DipoleFieldView>();
        NoirBuild.Set(field, ("controller", controller), ("plane", plane), ("disc", disc));

        // Abstrahlcharakteristik: the surface (faint, LightShaft) and its outline in the plane
        Material lineMaterial = LineMaterial(b, "DipoleLine");
        Transform pattern = NoirBuild.Empty("Pattern", helpers, Vector3.zero);
        Material patternMaterial = b.LoadOrCreate("DipolePattern", "Noir/LightShaft");
        patternMaterial.SetColor("_Color", new Color(0.85f, 0.87f, 0.9f));
        patternMaterial.SetFloat("_Intensity", 0.035f);
        patternMaterial.SetFloat("_EdgePower", 1.5f);
        patternMaterial.SetFloat("_FadePower", 0f);
        EditorUtility.SetDirty(patternMaterial);
        Renderer patternSurface = Surface("Surface", pattern, null, patternMaterial);
        Renderer patternOutline = Surface("Outline", pattern, null, lineMaterial);
        var patternView = pattern.gameObject.AddComponent<DipolePattern>();
        NoirBuild.Set(patternView, ("controller", controller), ("surface", patternSurface.GetComponent<MeshFilter>()),
            ("outline", patternOutline.GetComponent<MeshFilter>()));
        pattern.gameObject.SetActive(false);

        // Spannung und Strom on the Lecher line, with their symbols at the strip's start
        Renderer curves = Surface("LecherCurves", helpers, null, lineMaterial);
        var lecherView = curves.gameObject.AddComponent<DipoleLecherView>();
        NoirBuild.Set(lecherView, ("controller", controller), ("filter", curves.GetComponent<MeshFilter>()));
        NoirBuild.SetFloats(lecherView, ("wireY", LecherY));
        curves.gameObject.SetActive(false);
        Material labelMaterial = NoirEditor.LabelOverlayMaterial(Folder + "/Materials/DipoleLabel.mat", Color.clear);
        Transform labels = NoirBuild.Empty("LecherLabels", helpers, Vector3.zero);
        foreach ((string name, string symbol, Color color, float dy) in new[] { ("LabelU", "U", new Color(0.94f, 0.95f, 0.96f), 0.025f), ("LabelI", "I", Copper, -0.025f) }) {
            Transform holder = NoirBuild.Empty(name + "Holder", labels, new Vector3(LecherStartX - 0.035f, LecherY + 0.1f + dy, 0f));
            TextMeshPro t = NoirEditor.Label(holder, name, $"<i>{symbol}</i>", color, labelMaterial);
            t.fontSize = 0.2f;
            t.fontStyle = FontStyles.Bold;
            t.rectTransform.sizeDelta = new Vector2(0.04f, 0.03f);
        }
        labels.gameObject.SetActive(false);

        var board = helpers.gameObject.AddComponent<DipoleHelpers>();
        NoirBuild.Set(board, ("controller", controller), ("field", field), ("pattern", pattern.gameObject), ("lecher", lecherView),
            ("lecherLabels", labels.gameObject));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Dipole helpers added.");
        return true;
    }

    // the field's look: white lines and glow, faint yellow B (the Kreisel's L), additive
    private static Material FieldMaterial(NoirBuild b, string name, float mode) {
        Material mat = b.LoadOrCreate(name, "Noir/DipoleField");
        mat.SetFloat("_Mode", mode);
        mat.SetColor("_LineColor", new Color(1.1f, 1.1f, 1.12f));
        mat.SetFloat("_Lines", 1f);
        mat.SetFloat("_LineDensity", 3f);
        mat.SetFloat("_LineWidth", 1.7f);
        mat.SetColor("_GlowColor", new Color(0.9f, 0.92f, 0.95f));
        mat.SetFloat("_Glow", 0.55f);
        mat.SetColor("_BColor", (Color)Yellow * 0.85f);
        mat.SetFloat("_BField", 1f);
        mat.SetFloat("_BCell", 0.1f);
        mat.SetFloat("_Fronts", 0.5f);
        mat.SetFloat("_FadeRadius", 2.6f);
        mat.SetFloat("_EdgeFade", mode < 0.5f ? 0.05f : 0.2f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Noir/Line (Shared/Shaders/Line.shader): additive, vertex colours, depth-tested
    private static Material LineMaterial(NoirBuild b, string name) {
        Material mat = b.LoadOrCreate(name, "Noir/Line");
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_VertexColors", 1f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Renderer Surface(string name, Transform parent, Mesh mesh, Material material) {
        Transform t = NoirBuild.Empty(name, parent, Vector3.zero);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform lab = NoirEditor.FindInScene(scene, "Lab");
        Transform helpers = NoirEditor.FindInScene(scene, "Helpers");
        if (lab == null || helpers == null || helpers.GetComponent<DipoleHelpers>() == null) {
            Fail("Run Dipole → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        var simTime = NoirBuild.Ensure<SimulationTime>(go);
        var bridge = NoirBuild.Ensure<DipoleBridge>(go);
        // the views' poses are tuned in DipoleViews' defaults: re-added on every run, so a changed default arrives (the
        // WebBridge object stays, and serialized values would override the script's)
        DipoleViews oldViews = go.GetComponent<DipoleViews>();
        if (oldViews != null) Object.DestroyImmediate(oldViews);
        var views = go.AddComponent<DipoleViews>();
        var controller = lab.GetComponent<DipoleController>();
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("controller", controller));
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<DipoleHelpers>()), ("views", views),
            ("simTime", simTime));
        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses DipoleBridge.");
        return true;
    }


    // ---- meshes ----

    // a rectangle from `corner` spanning u and v, UV 0 … 1 along each
    private static Mesh Rectangle(Vector3 corner, Vector3 u, Vector3 v) {
        var mesh = new Mesh { name = "Rectangle" };
        mesh.SetVertices(new List<Vector3> { corner, corner + u, corner + u + v, corner + v });
        Vector3 normal = Vector3.Cross(u, v).normalized;
        mesh.SetNormals(new List<Vector3> { normal, normal, normal, normal });
        mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
        mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // the ruler's ticks on its top (y up), x from 0 to 1.6 m, from the back edge (z = 0) towards the front (−z)
    private static Mesh RulerTicks() {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (int cm = 0; cm <= 160; cm++) {
            float x = cm / 100f;
            float length = cm % 10 == 0 ? 0.016f : cm % 5 == 0 ? 0.011f : 0.006f;
            float w = (cm % 10 == 0 ? 0.0011f : 0.0007f) / 2;
            int i = v.Count;
            v.AddRange(new[] { new Vector3(x - w, 0f, 0f), new Vector3(x + w, 0f, 0f), new Vector3(x + w, 0f, -length), new Vector3(x - w, 0f, -length) });
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        var mesh = new Mesh { name = "RulerTicks" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // the angle scale's ticks in the y-z plane (facing −x), every 15°, longer at 0°, 90°, 180°, 270°
    private static Mesh AngleTicks() {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (int k = 0; k < 24; k++) {
            float a = k * 15f * Mathf.Deg2Rad;
            bool major = k % 6 == 0;
            var dir = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            var across = new Vector3(0f, -dir.z, dir.y) * ((major ? 0.0014f : 0.0008f) / 2);
            float outer = 0.034f, inner = major ? 0.022f : 0.028f;
            int i = v.Count;
            v.AddRange(new[] { dir * inner - across, dir * outer - across, dir * outer + across, dir * inner + across });
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        var mesh = new Mesh { name = "AngleTicks" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SetVector(Object component, string property, Vector3 value) {
        var so = new SerializedObject(component);
        so.FindProperty(property).vector3Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
