using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// Galton-Brett (galton_plan.md): a board standing upright on a stand, steel balls through a field of pins into bins,
// noir. GaltonScene.unity started as a file copy of StirlingScene.unity (camera with rim light, key light, volume,
// snow); the steps below take out the Stirling-Motor and build the board from primitives and generated meshes
// (NoirBuild). They stay rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   Galton → 1 Build apparatus    removes the Stirling's objects; the floor, the stand with its column and bearing, the
//                                 Board (turning about its axle): frame, black back panel, glass, the floor slide under
//                                 the bins, the bead rail, the gate, the scales on the glass; the pins, dividers, guide
//                                 walls and hopper (rebuilt for every run by GaltonBoardView); the balls' renderer; light,
//                                 camera, snow (off)
//   Galton → 2 Add helpers        the curve and statistics on the glass, the red ball's path, Pascal's numbers and the
//                                 counts; the switchboard
//   Galton → 3 Use web bridge     GaltonBridge, SimulationTime, the views and the sound on the WebBridge object
//   Galton → Set up everything    all three in order (also GaltonSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up; the board in the x-y plane, facing the camera at −z; its axle at AxleHeight. The board's own
// coordinates (GaltonGeometry) are the Board object's local x and y.
public static class GaltonSceneSetup {
    private const string Folder = "Assets/Galton";
    private const string ScenePath = "Assets/Galton/GaltonScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";
    private const string MarkerPath = "Assets/Shared/Materials/Marker.mat";

    private const float AxleHeight = 0.64f;
    private const float CameraDistance = 1.25f, CameraYaw = -9f, CameraPitch = 5f;
    private const float FloorRadius = 1.75f;                                    // ≈ 1.4 camera distances (shared palette)
    private const float FrameWidth = 0.022f, FrameDepth = 0.012f;              // the frame's profile; ±FrameDepth in z
    private const float Gap = 0.0022f;                                          // the balls' room: back panel and glass at ±Gap
    private const float GlassThickness = 0.002f;
    private const float OnGlass = -Gap - GlassThickness - 0.0004f;             // scales and numbers, on the glass's front

    private static readonly Color32 Red = new Color32(224, 25, 47, 255);


    [MenuItem("Galton/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("Galton/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Galton/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Galton/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod GaltonSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        if (Application.isBatchMode) Debug.LogError("GaltonSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Galton scene", message, "OK");
    }


    // ---- 1 ----

    private static bool BuildApparatus(Scene scene) {
        var keep = new HashSet<string> { "Main Camera", "KeyLight", "Global Volume", "Snow", "Snow (fast)" };
        foreach (GameObject root in scene.GetRootGameObjects()) {
            if (!keep.Contains(root.name)) Object.DestroyImmediate(root);
        }

        var b = new NoirBuild(Folder);
        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        Material steel = shared["LectureSteel"], dark = shared["LectureDarkSteel"], iron = shared["LectureCastIron"], black = shared["LectureBlack"];
        Material glass = b.Transparent("GaltonGlass", new Color(0.55f, 0.58f, 0.6f, 0.05f), 0.95f, true);
        // no environment reflections: the studio cubemap mirrored in the pane veiled the black panel in grey (first
        // headless screenshots, 2026-12-05); only the light's highlights stay
        glass.SetFloat("_EnvironmentReflections", 0f);
        glass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(glass);
        Material scale = b.Unlit("GaltonScale", new Color(0.30f, 0.30f, 0.31f), true);

        Transform room = NoirBuild.NewRoot(scene, "Room").transform;
        b.CylinderY("Floor", room, 2 * FloorRadius, -0.001f, 0f, shared["LectureFloor"]);

        // ---- the stand: a black foot plate, a column behind the board up to the bearing of the axle
        Transform stand = NoirBuild.Empty("Stand", room, Vector3.zero);
        NoirBuild.Box("Foot", stand, new Vector3(0f, 0.01f, 0.09f), new Vector3(0.46f, 0.02f, 0.26f), black);
        b.CylinderY("Column", stand, 0.045f, 0.02f, AxleHeight + 0.03f, new Vector2(0f, 0.09f), dark);
        b.CylinderY("ColumnFoot", stand, 0.09f, 0.02f, 0.03f, new Vector2(0f, 0.09f), iron);
        b.CylinderZ("Bearing", stand, 0.06f, 0.06f, 0.09f, new Vector2(0f, AxleHeight), iron);
        b.CylinderZ("Axle", stand, 0.022f, FrameDepth, 0.07f, new Vector2(0f, AxleHeight), dark);

        // ---- the board, turning about its axle
        Transform boardObject = NoirBuild.NewRoot(scene, "Board").transform;
        boardObject.position = new Vector3(0f, AxleHeight, 0f);
        float w = (float)GaltonGeometry.PanelWidth, h = (float)GaltonGeometry.PanelHeight;
        // the frame: four cast-iron bars round the panel (dark steel mirrored the studio as two white columns)
        Transform frame = NoirBuild.Empty("Frame", boardObject, Vector3.zero);
        NoirBuild.Box("Top", frame, new Vector3(0f, h / 2 + FrameWidth / 2, 0f), new Vector3(w + 2 * FrameWidth, FrameWidth, 2 * FrameDepth), iron);
        NoirBuild.Box("Bottom", frame, new Vector3(0f, -h / 2 - FrameWidth / 2, 0f), new Vector3(w + 2 * FrameWidth, FrameWidth, 2 * FrameDepth), iron);
        NoirBuild.Box("Left", frame, new Vector3(-w / 2 - FrameWidth / 2, 0f, 0f), new Vector3(FrameWidth, h, 2 * FrameDepth), iron);
        NoirBuild.Box("Right", frame, new Vector3(w / 2 + FrameWidth / 2, 0f, 0f), new Vector3(FrameWidth, h, 2 * FrameDepth), iron);
        b.CylinderZ("Hub", frame, 0.05f, Gap + 0.006f, FrameDepth, Vector2.zero, iron);           // the axle's flange on the back
        NoirBuild.Box("BackPanel", boardObject, new Vector3(0f, 0f, Gap + 0.003f), new Vector3(w, h, 0.006f), black);
        Transform glassPane = NoirBuild.Box("Glass", boardObject, new Vector3(0f, 0f, -Gap - GlassThickness / 2), new Vector3(w, h, GlassThickness), glass);
        glassPane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // the floor slide under the bins (in the sample tab it opens and the sample drops into the drawer behind it)
        NoirBuild.Box("Slide", boardObject, new Vector3(0f, (float)(GaltonGeometry.SlideBottom + GaltonGeometry.SlideHeight / 2), 0f),
            new Vector3(w, (float)GaltonGeometry.SlideHeight, 2 * Gap), dark);
        // the bead rail (sample tab): a ledge the beads stand on
        Transform rail = NoirBuild.Empty("Rail", boardObject, Vector3.zero);
        NoirBuild.Box("Ledge", rail, new Vector3(0f, (float)GaltonGeometry.RailY - 0.002f, 0f), new Vector3(w - 0.04f, 0.004f, 2 * Gap), steel);
        // its magnified scale on the glass (built by GaltonBoardView about n p) and the numbers
        Transform railTicks = NoirBuild.Empty("RailTicks", rail, new Vector3(0f, 0f, OnGlass));
        railTicks.gameObject.AddComponent<MeshFilter>();
        var railTicksRenderer = railTicks.gameObject.AddComponent<MeshRenderer>();
        railTicksRenderer.sharedMaterial = scale;
        railTicksRenderer.shadowCastingMode = ShadowCastingMode.Off;
        var railHolders = new Object[13];
        for (int i = 0; i < railHolders.Length; i++) {
            Transform holder = NoirBuild.Empty($"RailNumber{i}", rail, new Vector3(0f, 0f, OnGlass));
            TextMeshPro number = NoirEditor.Label(holder, "Number", "8", new Color(0.5f, 0.51f, 0.53f), TMP_Settings.defaultFontAsset.material);
            number.fontSize = 0.032f;
            railHolders[i] = holder;
        }

        // the scale on the glass beside the bins: counts, a tick every 50 balls, numbered every 100
        Transform scales = NoirBuild.Empty("Scales", boardObject, Vector3.zero);
        Transform ticks = NoirBuild.AddMesh(NoirBuild.Empty("CountScale", scales, Vector3.zero), b.StoreMesh(CountScale(), "CountScale"), scale);
        ticks.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Material text = TMP_Settings.defaultFontAsset.material;
        for (int c = 100; c <= 400; c += 100) {
            Transform holder = NoirBuild.Empty($"Count{c}", scales, new Vector3(-0.2305f, (float)GaltonGeometry.PileTop(c), OnGlass));
            TextMeshPro number = NoirEditor.Label(holder, "Number", c.ToString(), new Color(0.42f, 0.43f, 0.45f), text);
            number.fontSize = 0.032f;
        }
        // the bin numbers k on the glass over the slide (placed by GaltonBoardView for the run's rows)
        Transform binNumbers = NoirBuild.Empty("BinNumbers", boardObject, Vector3.zero);
        var binHolders = new Object[GaltonGeometry.MaxRows + 1];
        for (int k = 0; k <= GaltonGeometry.MaxRows; k++) {
            Transform holder = NoirBuild.Empty($"Bin{k}", binNumbers, new Vector3(0f, 0f, OnGlass));
            TextMeshPro number = NoirEditor.Label(holder, "Number", k.ToString(), new Color(0.5f, 0.51f, 0.53f), text);
            number.fontSize = 0.04f;
            binHolders[k] = holder;
        }

        // the parts rebuilt per run: pins, dividers with guide walls and funnel, the gate
        Transform field = NoirBuild.Empty("Field", boardObject, Vector3.zero);
        Transform pins = NoirBuild.Empty("Pins", field, Vector3.zero);
        pins.gameObject.AddComponent<MeshFilter>();
        pins.gameObject.AddComponent<MeshRenderer>().sharedMaterial = dark;
        Transform walls = NoirBuild.Empty("Walls", field, Vector3.zero);
        walls.gameObject.AddComponent<MeshFilter>();
        // dark steel: in steel the dividers read as white lines and the funnel's neck bloomed into a star
        walls.gameObject.AddComponent<MeshRenderer>().sharedMaterial = dark;
        Transform gate = NoirBuild.Box("Gate", field, Vector3.zero, Vector3.one * 0.001f, dark);

        var controller = boardObject.gameObject.AddComponent<GaltonController>();
        var view = boardObject.gameObject.AddComponent<GaltonBoardView>();
        NoirBuild.Set(view, ("controller", controller), ("pins", pins.GetComponent<MeshFilter>()), ("walls", walls.GetComponent<MeshFilter>()),
            ("gate", gate), ("rail", rail.gameObject), ("railTicks", railTicks.GetComponent<MeshFilter>()));
        NoirBuild.SetArray(view, "binNumbers", binHolders);
        NoirBuild.SetArray(view, "railNumbers", railHolders);
        NoirBuild.SetFloats(view, ("depth", 2 * Gap));
        NoirBuild.Set(controller, ("boardView", view));

        // the balls: one sphere mesh, instanced
        var balls = boardObject.gameObject.AddComponent<GaltonBalls>();
        NoirBuild.Set(balls, ("controller", controller), ("sphere", b.StoreMesh(Icosphere(1), "Ball")),
            ("steel", BallMaterial(b, "GaltonBall", new Color32(200, 202, 207, 255), 0.85f, 0.62f)),
            ("deep", BallMaterial(b, "GaltonBallDeep", new Color32(92, 93, 98, 255), 0.85f, 0.5f)),
            ("red", AssetDatabase.LoadAssetAtPath<Material>(MarkerPath)),
            ("bead", BallMaterial(b, "GaltonBead", new Color32(125, 128, 135, 255), 0.75f, 0.55f)));

        // ---- light, camera, snow
        LightAndCamera(scene, boardObject);

        Selection.activeGameObject = boardObject.gameObject;
        Debug.Log("Galton apparatus built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }

    // URP/Lit for instanced balls: steel, not chrome (galton_plan.md §4.1: thousands of chrome glints bloom into a mush)
    private static Material BallMaterial(NoirBuild b, string name, Color color, float metallic, float smoothness) {
        Material mat = b.LoadOrCreate(name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetColor("_EmissionColor", Color.black);
        mat.DisableKeyword("_EMISSION");
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void LightAndCamera(Scene scene, Transform board) {
        Transform target = NoirBuild.NewRoot(scene, "ViewTarget").transform;
        target.position = board.position;
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        var orbit = new SerializedObject(cameraObject.GetComponent<OrbitCamera>());
        orbit.FindProperty("target").objectReferenceValue = target;
        orbit.FindProperty("targetOffset").vector3Value = new Vector3(0f, 0.02f, 0f);
        orbit.FindProperty("yaw").floatValue = CameraYaw;
        orbit.FindProperty("pitch").floatValue = CameraPitch;
        orbit.FindProperty("distance").floatValue = CameraDistance;
        orbit.FindProperty("minDistance").floatValue = 0.1f;
        orbit.FindProperty("maxDistance").floatValue = 2.6f;
        orbit.FindProperty("minPitch").floatValue = -4f;
        orbit.FindProperty("maxPitch").floatValue = 70f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 20f;

        // one spot from the upper left, raking across the board at about 12° to its plane: the balls catch highlights on
        // their flanks (not head-on, galton_plan.md §4.7), the back panel stays black. From the front left (first
        // screenshots) its mirror image in the glass sat in the picture's top left and bloomed; this low, it falls far
        // outside the picture
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = board.position + new Vector3(0f, 0.05f, 0f);
        key.type = LightType.Spot;
        key.transform.SetParent(null, true);
        key.transform.position = aim + new Vector3(-0.82f, 0.55f, -0.2f).normalized * 2.3f;
        key.transform.LookAt(aim);
        key.range = 6f;
        key.spotAngle = 44f;
        key.innerSpotAngle = 22f;
        key.intensity = 22f;                                                    // a little above the Stirling's illuminance at 2.3 m: the pour should glitter
        key.shadows = LightShadows.Soft;
        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.06f, -1f));
            rimLight.GetComponent<Light>().intensity = 1.2f;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.053f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.55f;

        // no snow: the balls are this scene's particles, and snow would pass behind the glass
        foreach (string name in new[] { "Snow", "Snow (fast)" }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow != null) snow.gameObject.SetActive(false);
        }
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform board = NoirEditor.FindInScene(scene, "Board");
        GaltonController controller = board != null ? board.GetComponent<GaltonController>() : null;
        if (controller == null) {
            Fail("Run Galton → 1 Build apparatus first (the scene needs the Board with its controller).");
            return false;
        }
        Transform old = board.Find("Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.Empty("Helpers", board, Vector3.zero);
        Material text = TMP_Settings.defaultFontAsset.material;

        // the curve, the scatter, mean and σ on the glass
        Transform guidesObject = LineObject("Guides", helpers, LineMaterial(b, "GaltonGuide", new Color(1.3f, 1.3f, 1.3f)));
        var guides = guidesObject.gameObject.AddComponent<GaltonGuides>();
        NoirBuild.Set(guides, ("controller", controller));
        NoirBuild.SetFloats(guides, ("z", OnGlass - 0.0003f));

        // the red ball's path, the pins it touched, its decisions
        Transform pathObject = LineObject("Path", helpers, LineMaterial(b, "GaltonPath", new Color(1.6f, 1.6f, 1.6f)));
        Transform pathHolder = NoirBuild.Empty("PathText", pathObject, Vector3.zero);
        TextMeshPro pathText = NoirEditor.Label(pathHolder, "Text", "", new Color32(240, 96, 108, 255), text);
        pathText.fontSize = 0.05f;
        pathText.alignment = TextAlignmentOptions.Left;
        pathText.rectTransform.sizeDelta = new Vector2(0.2f, 0.02f);
        var path = pathObject.gameObject.AddComponent<GaltonPathView>();
        NoirBuild.Set(path, ("controller", controller), ("textHolder", pathHolder), ("text", pathText));
        NoirBuild.SetFloats(path, ("z", OnGlass - 0.0005f));

        // Pascal's numbers (rows 0 … 12) and the counts above the piles
        Transform numbersObject = NoirBuild.Empty("Numbers", helpers, Vector3.zero);
        var pascal = new List<Object>();
        for (int row = 0; row <= 12; row++) {
            for (int j = 0; j <= row; j++) {
                Transform holder = NoirBuild.Empty($"Pascal{row}_{j}", numbersObject, Vector3.zero);
                TextMeshPro number = NoirEditor.Label(holder, "Number", "1", Color.white, text);
                number.fontSize = 0.038f;                                       // 0.028 was hard to read even close up
                holder.gameObject.SetActive(false);
                pascal.Add(holder);
            }
        }
        // the counts: a black halo (TMP underlay) behind the digits parts them from the glints of the balls under them
        Material countText = CountTextMaterial();
        var counts = new List<Object>();
        for (int k = 0; k <= GaltonGeometry.MaxRows; k++) {
            Transform holder = NoirBuild.Empty($"Count{k}", numbersObject, Vector3.zero);
            TextMeshPro number = NoirEditor.Label(holder, "Number", "0", Color.white, countText);
            number.fontSize = 0.05f;                                            // 0.032 was unreadable over the piles (Carlo, 2026-12-06)
            holder.gameObject.SetActive(false);
            counts.Add(holder);
        }
        var numbers = numbersObject.gameObject.AddComponent<GaltonNumbers>();
        NoirBuild.Set(numbers, ("controller", controller));
        NoirBuild.SetArray(numbers, "pascalHolders", pascal.ToArray());
        NoirBuild.SetArray(numbers, "countHolders", counts.ToArray());
        NoirBuild.SetFloats(numbers, ("z", OnGlass - 0.0003f));

        var switchboard = helpers.gameObject.AddComponent<GaltonHelpers>();
        NoirBuild.Set(switchboard, ("controller", controller), ("guides", guides), ("path", path), ("numbers", numbers));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Galton helpers added.");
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

    // Noir/Line (Shared/Shaders/Line.shader): additive, vertex colours, depth-tested (the lines lie on the glass)
    private static Material LineMaterial(NoirBuild b, string name, Color color) {
        Material mat = b.LoadOrCreate(name, "Noir/Line");
        mat.SetColor("_Color", color);
        mat.SetFloat("_VertexColors", 1f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // the font's own material with a black underlay (a soft halo), depth-tested like the other numbers on the glass
    private static Material CountTextMaterial() {
        const string path = Folder + "/Materials/GaltonCountText.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) {
            mat = new Material(TMP_Settings.defaultFontAsset.material);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.92f));
        mat.SetFloat("_UnderlayOffsetX", 0f);
        mat.SetFloat("_UnderlayOffsetY", 0f);
        mat.SetFloat("_UnderlayDilate", 0.8f);
        mat.SetFloat("_UnderlaySoftness", 0.3f);
        mat.SetFloat("_FaceDilate", 0.1f);                                      // slightly stronger strokes
        EditorUtility.SetDirty(mat);
        return mat;
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform board = NoirEditor.FindInScene(scene, "Board");
        GaltonHelpers helpers = board != null ? board.GetComponentInChildren<GaltonHelpers>(true) : null;
        if (helpers == null) {
            Fail("Run Galton → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        foreach (MonoBehaviour other in go.GetComponents<MonoBehaviour>()) {
            if (!(other is GaltonBridge) && !(other is GaltonViews) && !(other is GaltonSound)) Object.DestroyImmediate(other);
        }
        foreach (AudioSource source in go.GetComponents<AudioSource>()) Object.DestroyImmediate(source);
        // SimulationTime on an object of its own: SendMessage calls a method on every component of the WebBridge, and
        // SimulationTime.SetTimeScale would also set Unity's time scale to the page's Tempo, which is the controller's
        // own (the Tempo came out squared: 0.1 ran at 0.01; headless check, 2026-12-05). Since 2026-12-06 its methods are
        // named SetUnityTimeScale / SetUnityPaused, so it could stay on the WebBridge; the own object is kept.
        Transform timeObject = NoirEditor.FindInScene(scene, "SimulationTime");
        if (timeObject == null) timeObject = NoirBuild.NewRoot(scene, "SimulationTime").transform;
        var simTime = NoirBuild.Ensure<SimulationTime>(timeObject.gameObject);
        var bridge = NoirBuild.Ensure<GaltonBridge>(go);
        var views = NoirBuild.Ensure<GaltonViews>(go);
        var sound = NoirBuild.Ensure<GaltonSound>(go);
        var controller = board.GetComponent<GaltonController>();
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");

        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("cam", cameraObject.GetComponent<Camera>()), ("controller", controller));
        NoirBuild.Set(sound, ("controller", controller));
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers), ("path", board.GetComponentInChildren<GaltonPathView>(true)),
            ("views", views), ("sound", sound), ("simTime", simTime));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses GaltonBridge.");
        return true;
    }


    // ---- meshes ----

    // the count scale left of the bins: a tick every 50 balls (from the packing), longer every 100
    private static Mesh CountScale() {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        for (int c = 50; c <= 400; c += 50) {
            float y = (float)GaltonGeometry.PileTop(c), half = c % 100 == 0 ? 0.0005f : 0.0003f;
            float x0 = -0.258f, x1 = c % 100 == 0 ? -0.246f : -0.252f;
            int i = v.Count;
            v.AddRange(new[] { new Vector3(x0, y - half, OnGlass), new Vector3(x1, y - half, OnGlass), new Vector3(x1, y + half, OnGlass), new Vector3(x0, y + half, OnGlass) });
            for (int k = 0; k < 4; k++) n.Add(Vector3.back);
            tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
        // the base line along the slide's top
        int s = v.Count;
        float yb = (float)GaltonGeometry.BinFloor;
        v.AddRange(new[] { new Vector3(-0.258f, yb - 0.0003f, OnGlass), new Vector3(-0.246f, yb - 0.0003f, OnGlass), new Vector3(-0.246f, yb + 0.0003f, OnGlass), new Vector3(-0.258f, yb + 0.0003f, OnGlass) });
        for (int k = 0; k < 4; k++) n.Add(Vector3.back);
        tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        var mesh = new Mesh { name = "CountScale" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // a sphere of radius 0.5 from an icosahedron, subdivided (1: 80 triangles), smooth normals
    private static Mesh Icosphere(int subdivisions) {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3> {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        var faces = new List<int> {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        for (int s = 0; s < subdivisions; s++) {
            var cache = new Dictionary<long, int>();
            int Middle(int a, int c) {
                long key = a < c ? ((long)a << 32) | (uint)c : ((long)c << 32) | (uint)a;
                if (cache.TryGetValue(key, out int m)) return m;
                v.Add(((v[a] + v[c]) / 2).normalized);
                cache[key] = v.Count - 1;
                return v.Count - 1;
            }
            var next = new List<int>();
            for (int f = 0; f < faces.Count; f += 3) {
                int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            faces = next;
        }
        var normals = new List<Vector3>(v);
        var vertices = new List<Vector3>();
        foreach (Vector3 p in v) vertices.Add(p * 0.5f);
        // the faces wind so that Cross(b − a, c − a) points outwards: Unity's front side (as NoirBuild.Tube's walls)
        var mesh = new Mesh { name = "Ball" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
