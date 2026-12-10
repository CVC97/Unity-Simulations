using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// Kugelstoßpendel (cradle_plan.md): a lecture-size Newton's cradle on the bench, five chrome balls on bifilar wires in
// a frame with seven places, scale arcs behind the outer balls, the bench oscilloscope beside it, noir.
// CradleScene.unity started as a file copy of StirlingScene.unity (camera with rim light, key light, volume, snow); the
// steps below take out the Stirling-Motor and build the cradle from primitives and generated meshes (NoirBuild). They
// stay rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   Cradle → 1 Build apparatus     removes the Stirling's objects; the floor, the Cradle (CradleController): base plate,
//                                  uprights and top bars, seven hooks each with its ball, eyelet and two wires, the
//                                  scale arcs; the oscilloscope; light, camera, snow
//   Cradle → 2 Add helpers         the momentum and force arrows with their labels, the energy bars; the switchboard
//   Cradle → 3 Use web bridge      CradleBridge, the views and the sound on the WebBridge object, SimulationTime
//   Cradle → Set up everything     all three in order (also CradleSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up; the row along x, the balls swinging in the x-y plane (z = 0), the top bars at z = ±BarZ; the camera
// in front (−z), a little to the right and above; the oscilloscope on the right.
public static class CradleSceneSetup {
    private const string Folder = "Assets/Cradle";
    private const string ScenePath = "Assets/Cradle/CradleScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";

    private const float CameraDistance = 0.88f, CameraYaw = -15f, CameraPitch = 11f, CameraFov = 45f;
    private static readonly Vector3 ViewTarget = new Vector3(0.12f, 0.27f, 0f);
    private const float FloorRadius = 1.4f;                                     // ≈ 1.4 camera distances (shared palette)

    // the frame (m); the physics' numbers are CradleGeometry's (R 20 mm, L 40 cm)
    private const float BaseTop = 0.03f, BaseWidth = 0.62f, BaseDepth = 0.40f;
    private const float PivotY = 0.53f;                                         // the top bars' axis: the pivot line
    private const float BarZ = 0.15f, PostX = 0.27f;
    private const float PostDiameter = 0.013f, BarDiameter = 0.01f;
    private const float WireDiameter = 0.0006f;
    private const float ArcZ = 0.032f, ArcInner = 0.426f, ArcOuter = 0.462f, ArcMaxDeg = 52f;

    private static readonly Vector3 ScopePosition = new Vector3(0.56f, 0f, 0.06f);
    private const float ScopeWidth = 0.24f, ScopeHeight = 0.16f, ScopeDepth = 0.20f, ScopeFeet = 0.012f;
    private const float ScreenWidth = 0.13f, ScreenHeight = 0.10f;
    private static readonly Vector3 ScreenCentre = new Vector3(-0.04f, ScopeFeet + 0.085f, -ScopeDepth / 2 - 0.0055f);

    private static readonly Color32 Red = new Color32(224, 25, 47, 255);       // the collection's vector red
    private static readonly Color Pale = new Color(0.62f, 0.64f, 0.66f);


    [MenuItem("Cradle/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("Cradle/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Cradle/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Cradle/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod CradleSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        if (Application.isBatchMode) Debug.LogError("CradleSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Cradle scene", message, "OK");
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
        var keep = new HashSet<string> { "Main Camera", "KeyLight", "Global Volume", "Snow", "Snow (fast)" };
        foreach (GameObject root in scene.GetRootGameObjects()) {
            if (!keep.Contains(root.name)) Object.DestroyImmediate(root);
        }

        var b = new NoirBuild(Folder);
        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        Material dark = shared["LectureDarkSteel"];
        Material iron = shared["LectureCastIron"], black = shared["LectureBlack"];
        // the other balls, all grey (the palette rule): aluminium light and matte, carbide dark and hard, lead dull
        Material aluminium = Lit(b, "CradleAluminium", new Color32(196, 198, 203, 255), 0.75f, 0.42f);
        Material carbide = Lit(b, "CradleCarbide", new Color32(92, 94, 100, 255), 0.85f, 0.75f);
        Material lead = Lit(b, "CradleLead", new Color32(78, 79, 84, 255), 0.35f, 0.22f);
        // the balls' chrome: the shared one's colour, smoother, so the spot's highlight is a small sharp point (with the
        // shared 0.85 it was a blown white disc with a halo on every ball in the pool, headless screenshots 2026-12-10)
        Material ballChrome = Lit(b, "CradleChrome", new Color32(235, 236, 240, 255), 0.95f, 0.93f);

        Transform room = NoirBuild.NewRoot(scene, "Room").transform;
        b.CylinderY("Floor", room, 2 * FloorRadius, -0.001f, 0f, shared["LectureFloor"]);

        Transform cradle = NoirBuild.NewRoot(scene, "Cradle").transform;
        var controller = cradle.gameObject.AddComponent<CradleController>();

        // ---- the frame: a black base plate on four feet (a large surface in the spot stays black, palette rule), two
        // inverted-U ends of tube, the top bars along the row; dark steel (in the plan's LectureSteel the top bar under the
        // spot bloomed into a white streak, headless screenshots 2026-12-10)
        Transform frame = NoirBuild.Empty("Frame", cradle, Vector3.zero);
        NoirBuild.Box("Base", frame, new Vector3(0f, (BaseTop + 0.006f) / 2, 0f), new Vector3(BaseWidth, BaseTop - 0.006f, BaseDepth), black);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Foot", frame, 0.035f, 0f, 0.006f, new Vector2(x * (BaseWidth / 2 - 0.04f), z * (BaseDepth / 2 - 0.04f)), iron);
        }
        float top = PivotY + 0.018f;
        foreach (float x in new[] { -PostX, PostX }) {
            foreach (float z in new[] { -BarZ, BarZ }) {
                b.CylinderY("Post", frame, PostDiameter, BaseTop, top, new Vector2(x, z), dark);
                b.CylinderY("PostFoot", frame, 0.03f, BaseTop, BaseTop + 0.008f, new Vector2(x, z), iron);
            }
            b.CylinderZ("Cross", frame, PostDiameter, -BarZ - PostDiameter / 2, BarZ + PostDiameter / 2, new Vector2(x, top), dark);
        }
        foreach (float z in new[] { -BarZ, BarZ }) {
            b.CylinderX("Bar", frame, BarDiameter, -PostX, PostX, new Vector2(PivotY, z), dark);
            // the bars hang from the crosspieces on short studs
            foreach (float x in new[] { -PostX + 0.012f, PostX - 0.012f }) b.CylinderY("Stud", frame, 0.006f, PivotY, top, new Vector2(x, z), dark);
        }

        // ---- the hooks: each a pivot turned about z by θ, with its ball, an eyelet on top and the bifilar V of two wires
        // from the clamps on the bars; the controller places and turns them
        Mesh sphere = b.StoreMesh(Icosphere(4), "Ball");
        float l = (float)CradleGeometry.Length, r = (float)CradleGeometry.Radius;
        var pivots = new Object[CradleGeometry.Places];
        var balls = new Object[CradleGeometry.Places];
        for (int i = 0; i < CradleGeometry.Places; i++) {
            Transform hook = NoirBuild.Empty($"Hook{i + 1}", cradle, new Vector3((i - 3) * 2 * r, PivotY, 0f));
            Transform ball = NoirBuild.AddMesh(NoirBuild.Empty("Ball", hook, new Vector3(0f, -l, 0f)), sphere, ballChrome);
            ball.localScale = Vector3.one * 2 * r;
            b.CylinderY("Eyelet", hook, 0.0055f, -l + r - 0.002f, -l + r + 0.004f, dark);
            Vector3 eye = new Vector3(0f, -l + r + 0.003f, 0f);
            foreach (float z in new[] { -BarZ, BarZ }) {
                Transform wire = Wire(b, hook, "Wire", new Vector3(0f, 0f, z), eye, dark);
                wire.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                b.CylinderZ("Clamp", hook, 0.008f, z - 0.006f, z + 0.006f, Vector2.zero, dark);
            }
            pivots[i] = hook;
            balls[i] = ball.GetComponent<MeshRenderer>();
        }

        // ---- the scale arcs behind the outer balls: a black band beyond the ball's bottom, a tick every 5°, numbers
        // every 10°, centred on the outer hooks (the controller moves them with the row); each on a post on the base
        Material tickMaterial = b.Unlit("CradleScale", new Color(0.36f, 0.365f, 0.375f), true);
        Mesh ticks = b.StoreMesh(ArcTicks(), "ArcTicks");
        Mesh plate = b.StoreMesh(ArcPlate(), "ArcPlate");
        Transform[] arcs = new Transform[2];
        for (int side = 0; side < 2; side++) {
            float sign = side == 0 ? -1f : 1f;
            Transform arc = NoirBuild.Empty(side == 0 ? "ArcLeft" : "ArcRight", cradle, new Vector3(sign * 3 * 2 * r, PivotY, ArcZ));
            arc.localScale = new Vector3(sign < 0 ? 1f : -1f, 1f, 1f);       // built for the left (towards −x), mirrored
            NoirBuild.AddMesh(NoirBuild.Empty("Plate", arc, new Vector3(0f, 0f, 0.002f)), plate, black);
            Transform tickObject = NoirBuild.AddMesh(NoirBuild.Empty("Ticks", arc, Vector3.zero), ticks, tickMaterial);
            tickObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            float postAngle = 24f * Mathf.Deg2Rad;
            float px = -ArcOuter * Mathf.Sin(postAngle), py = -ArcOuter * Mathf.Cos(postAngle) + 0.004f;
            b.CylinderY("Post", arc, 0.006f, BaseTop - PivotY, py, new Vector2(px, 0.004f), dark);
            for (int deg = 10; deg <= 40; deg += 10) {
                float a = deg * Mathf.Deg2Rad, rr = ArcOuter - 0.011f;
                Transform holder = NoirBuild.Empty($"Number{deg}", arc, new Vector3(-rr * Mathf.Sin(a), -rr * Mathf.Cos(a), -0.0008f));
                holder.localScale = new Vector3(sign < 0 ? 1f : -1f, 1f, 1f);   // the digits not mirrored
                TextMeshPro number = NoirEditor.Label(holder, "Number", deg.ToString(), new Color(0.46f, 0.47f, 0.49f), TMP_Settings.defaultFontAsset.material);
                number.fontSize = 0.06f;
                number.rectTransform.sizeDelta = new Vector2(0.03f, 0.012f);
            }
            arcs[side] = arc;
        }

        Transform scope = BuildScope(b, room, controller, black, dark);

        NoirBuild.Set(controller, ("steel", ballChrome), ("aluminium", aluminium), ("carbide", carbide), ("lead", lead),
            ("leftArc", arcs[0]), ("rightArc", arcs[1]));
        NoirBuild.SetArray(controller, "pivots", pivots);
        NoirBuild.SetArray(controller, "balls", balls);
        NoirBuild.SetFloats(controller, ("pivotHeight", PivotY));
        var snow = new List<Object>();
        foreach (string name in new[] { "Snow", "Snow (fast)" }) {
            Transform t = NoirEditor.FindInScene(scene, name);
            if (t != null) snow.Add(t.GetComponent<ParticleSystem>());
        }
        NoirBuild.SetArray(controller, "snow", snow.ToArray());

        LightAndCamera(scene);

        Selection.activeGameObject = cradle.gameObject;
        Debug.Log("Cradle apparatus built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }

    // a wire from a to b (a thin smooth cylinder, local to the parent)
    private static Transform Wire(NoirBuild b, Transform parent, string name, Vector3 a, Vector3 c, Material material) {
        Transform t = NoirBuild.Primitive(PrimitiveType.Cylinder, name, parent, material);
        t.GetComponent<MeshFilter>().sharedMesh = b.Cylinder;
        t.localPosition = 0.5f * (a + c);
        t.localRotation = Quaternion.FromToRotation(Vector3.up, (c - a).normalized);
        t.localScale = new Vector3(WireDiameter, 0.5f * Vector3.Distance(a, c), WireDiameter);
        return t;
    }

    // the oscilloscope on the right (the Verbrennungsmotor's, as on the Elektromotor's page): a storage scope of the
    // contact forces
    private static Transform BuildScope(NoirBuild b, Transform room, CradleController controller, Material black, Material dark) {
        Transform scope = NoirBuild.Empty("Scope", room, ScopePosition);
        scope.rotation = FacingCamera(ScopePosition);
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
        NoirBuild.Box("Face", screen, new Vector3(0f, 0f, 0.0003f), new Vector3(ScreenWidth, ScreenHeight, 0.0006f), b.Unlit("CradleScreen", new Color(0.012f, 0.012f, 0.013f), false))
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Transform grid = NoirBuild.Empty("Graticule", screen, new Vector3(0f, 0f, 0.0005f));
        grid.gameObject.AddComponent<MeshFilter>();
        var gridRenderer = grid.gameObject.AddComponent<MeshRenderer>();
        gridRenderer.sharedMaterial = b.Unlit("CradleGraticule", new Color(0.13f, 0.135f, 0.14f), true);
        gridRenderer.shadowCastingMode = ShadowCastingMode.Off;
        screen.gameObject.AddComponent<MeshFilter>();
        var phosphor = screen.gameObject.AddComponent<MeshRenderer>();
        phosphor.sharedMaterial = b.VertexAdditive("CradlePhosphor", Color.white, null);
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
        TextMeshPro forceLabel = ScreenText("ForceScale", new Vector3(ScreenWidth / 4 - 0.004f, ScreenHeight / 2 - 0.007f, -0.001f), TextAlignmentOptions.Right, new Color(0.85f, 0.88f, 0.9f));
        TextMeshPro timeLabel = ScreenText("TimeScale", new Vector3(ScreenWidth / 4 - 0.004f, -ScreenHeight / 2 + 0.007f, -0.001f), TextAlignmentOptions.Right, Pale);
        var lanes = new Object[6];
        for (int k = 0; k < lanes.Length; k++) {
            TextMeshPro lane = ScreenText($"Lane{k + 1}", Vector3.zero, TextAlignmentOptions.Left, Pale);
            lane.rectTransform.sizeDelta = new Vector2(0.02f, 0.01f);
            lane.characterSpacing = 0f;
            lanes[k] = lane;
        }
        var oscilloscope = screen.gameObject.AddComponent<CradleScope>();
        NoirBuild.Set(oscilloscope, ("controller", controller), ("forceLabel", forceLabel), ("timeLabel", timeLabel),
            ("graticule", grid.GetComponent<MeshFilter>()));
        NoirBuild.SetArray(oscilloscope, "laneLabels", lanes);
        NoirBuild.SetFloats(oscilloscope, ("width", ScreenWidth), ("height", ScreenHeight));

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
        orbit.FindProperty("minDistance").floatValue = 0.08f;
        orbit.FindProperty("maxDistance").floatValue = 2.2f;
        orbit.FindProperty("minPitch").floatValue = 2f;
        orbit.FindProperty("maxPitch").floatValue = 85f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.005f;
        cam.farClipPlane = 10f;
        cam.fieldOfView = CameraFov;

        // one spot from above, slightly in front, its pool just covering the base plate (plan §4.2): the balls catch a
        // small highlight on their upper front, the rim light below the horizon so no upward face mirrors it
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        Vector3 aim = new Vector3(0.04f, 0.16f, 0f);
        key.type = LightType.Spot;
        key.transform.SetParent(null, true);
        key.transform.position = aim + new Vector3(0.12f, 1f, -0.42f).normalized * 1.7f;
        key.transform.LookAt(aim);
        key.range = 4f;
        key.spotAngle = 44f;
        key.innerSpotAngle = 20f;
        key.intensity = 5f;                                                     // 9 blew the balls' highlights out
        key.shadows = LightShadows.Soft;
        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.06f, -1f));
            rimLight.GetComponent<Light>().intensity = 0.8f;                    // 1.4: a warm star at every contact (two chrome spheres mirror it)
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.053f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.55f;

        // snow through the spot; it stops in the air in the Zeitlupe (the controller sets its pace)
        const float snowScale = 1.4f;
        foreach ((string name, float rate) in new[] { ("Snow", 30f), ("Snow (fast)", 15f) }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow == null) continue;
            snow.gameObject.SetActive(true);
            snow.position = new Vector3(0.05f, 0.8f * snowScale, 0f);
            snow.localScale = Vector3.one * snowScale;
            var emission = snow.GetComponent<ParticleSystem>().emission;
            emission.rateOverTimeMultiplier = rate;
        }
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
        Transform cradle = NoirEditor.FindInScene(scene, "Cradle");
        CradleController controller = cradle != null ? cradle.GetComponent<CradleController>() : null;
        if (controller == null) {
            Fail("Run Cradle → 1 Build apparatus first (the scene needs the Cradle with its controller).");
            return false;
        }
        Transform old = NoirEditor.FindInScene(scene, "Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        old = cradle.Find("EnergyBars");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.NewRoot(scene, "Helpers").transform;

        // Impuls (white) and Kraft (red), drawn on top
        Material white = LineMaterial(b, "CradleArrowWhite", new Color(1.15f, 1.15f, 1.15f), false, false, true);
        Material red = LineMaterial(b, "CradleArrowRed", (Color)Red, false, false, true);
        Transform arrowsObject = NoirBuild.Empty("Arrows", helpers, Vector3.zero);
        var momentum = new VectorArrow3D[CradleGeometry.Places];
        for (int i = 0; i < momentum.Length; i++) momentum[i] = Arrow($"Momentum{i + 1}", arrowsObject, white);
        var left = new VectorArrow3D[CradleGeometry.Places - 1];
        var right = new VectorArrow3D[CradleGeometry.Places - 1];
        for (int k = 0; k < left.Length; k++) {
            left[k] = Arrow($"Force{k + 1}{k + 2}On{k + 1}", arrowsObject, red, true);
            right[k] = Arrow($"Force{k + 1}{k + 2}On{k + 2}", arrowsObject, red, true);
        }
        foreach (VectorArrow3D a in momentum) a.gameObject.SetActive(false);
        foreach (VectorArrow3D a in left) a.gameObject.SetActive(false);
        foreach (VectorArrow3D a in right) a.gameObject.SetActive(false);
        var arrows = arrowsObject.gameObject.AddComponent<CradleArrows>();
        NoirBuild.Set(arrows, ("controller", controller));
        NoirBuild.SetArray(arrows, "momentum", momentum);
        NoirBuild.SetArray(arrows, "forceLeft", left);
        NoirBuild.SetArray(arrows, "forceRight", right);

        Material labelMaterial = NoirEditor.LabelOverlayMaterial(Folder + "/Materials/CradleLabel.mat", Color.clear);
        Transform momentumLabels = NoirBuild.Empty("MomentumLabels", helpers, Vector3.zero);
        string p = NoirEditor.VectorSymbol("p", 0.62f);
        for (int i = 0; i < momentum.Length; i++) VectorLabelFor(momentumLabels, $"LabelMomentum{i + 1}", p, Color.white, labelMaterial, momentum[i], 0.012f);
        Transform forceLabels = NoirBuild.Empty("ForceLabels", helpers, Vector3.zero);
        string f = NoirEditor.VectorSymbol("F", 0.78f);
        for (int k = 0; k < right.Length; k++) VectorLabelFor(forceLabels, $"LabelForce{k + 1}{k + 2}", f, Red, labelMaterial, right[k], 0.012f);
        momentumLabels.gameObject.SetActive(false);
        forceLabels.gameObject.SetActive(false);

        // Energie: the bars in the row's plane, a child of the Cradle (its coordinates)
        Transform barsObject = NoirBuild.Empty("EnergyBars", cradle, Vector3.zero);
        barsObject.gameObject.AddComponent<MeshFilter>();
        var barsRenderer = barsObject.gameObject.AddComponent<MeshRenderer>();
        barsRenderer.sharedMaterial = LineMaterial(b, "CradleBars", Color.white, true, false, true);
        barsRenderer.shadowCastingMode = ShadowCastingMode.Off;
        barsRenderer.receiveShadows = false;
        var bars = barsObject.gameObject.AddComponent<CradleEnergyBars>();
        NoirBuild.Set(bars, ("controller", controller));
        NoirBuild.SetFloats(bars, ("baseHeight", BaseTop + 0.004f));

        var board = helpers.gameObject.AddComponent<CradleHelpers>();
        NoirBuild.Set(board, ("arrows", arrows), ("bars", bars), ("momentumLabels", momentumLabels.gameObject), ("forceLabels", forceLabels.gameObject));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Cradle helpers added.");
        return true;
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
    private static VectorArrow3D Arrow(string name, Transform parent, Material material, bool small = false) {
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
        if (small) NoirBuild.SetFloats(arrow, ("shaftDiameter", 0.0016f), ("headDiameter", 0.0052f), ("headLength", 0.007f));
        else NoirBuild.SetFloats(arrow, ("shaftDiameter", 0.002f), ("headDiameter", 0.0068f), ("headLength", 0.011f));
        return arrow;
    }

    private static void VectorLabelFor(Transform labels, string name, string text, Color color, Material material, VectorArrow3D arrow, float offset) {
        TextMeshPro tmp = NoirEditor.Label(labels, name, text, color, material);
        tmp.fontSize = 0.18f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.UpdateMeshPadding();
        var label = tmp.gameObject.AddComponent<VectorLabel>();
        NoirBuild.Set(label, ("arrow", arrow));
        NoirBuild.SetFloats(label, ("offset", offset), ("nearDistance", 0.5f));
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform cradle = NoirEditor.FindInScene(scene, "Cradle");
        Transform helpers = NoirEditor.FindInScene(scene, "Helpers");
        if (cradle == null || helpers == null || helpers.GetComponent<CradleHelpers>() == null) {
            Fail("Run Cradle → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        foreach (MonoBehaviour other in go.GetComponents<MonoBehaviour>()) {
            if (!(other is CradleBridge) && !(other is CradleViews) && !(other is CradleSound)) Object.DestroyImmediate(other);
        }
        foreach (AudioSource source in go.GetComponents<AudioSource>()) Object.DestroyImmediate(source);
        // SimulationTime on an object of its own, as on the Galton-Brett (SendMessage reaches every component of the
        // WebBridge; its methods are named so that no command reaches them anyway, design notes §10)
        Transform timeObject = NoirEditor.FindInScene(scene, "SimulationTime");
        if (timeObject == null) timeObject = NoirBuild.NewRoot(scene, "SimulationTime").transform;
        var simTime = NoirBuild.Ensure<SimulationTime>(timeObject.gameObject);
        var bridge = NoirBuild.Ensure<CradleBridge>(go);
        var views = NoirBuild.Ensure<CradleViews>(go);
        var sound = NoirBuild.Ensure<CradleSound>(go);
        var controller = cradle.GetComponent<CradleController>();
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");

        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("cam", cameraObject.GetComponent<Camera>()),
            ("orbitTarget", NoirEditor.FindInScene(scene, "ViewTarget")), ("controller", controller), ("screen", NoirEditor.FindInScene(scene, "Room/Scope/Screen")));
        NoirBuild.Set(sound, ("controller", controller));
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<CradleHelpers>()), ("views", views), ("sound", sound),
            ("simTime", simTime));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses CradleBridge.");
        return true;
    }


    // ---- meshes ----

    // the left scale arc's band (centred on the hook's pivot, the swing angle from straight down towards −x), both faces
    private static Mesh ArcPlate() {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        const int segments = 48;
        foreach (float side in new[] { -1f, 1f }) {
            int start = v.Count;
            for (int i = 0; i <= segments; i++) {
                float a = Mathf.Lerp(-3f, ArcMaxDeg, (float)i / segments) * Mathf.Deg2Rad;
                var dir = new Vector3(-Mathf.Sin(a), -Mathf.Cos(a), 0f);
                v.Add(dir * ArcInner + Vector3.forward * side * 0.0015f);
                v.Add(dir * ArcOuter + Vector3.forward * side * 0.0015f);
                n.Add(Vector3.forward * side);
                n.Add(Vector3.forward * side);
            }
            for (int i = 0; i < segments; i++) {
                int q = start + 2 * i;
                // the front (−z, towards the camera) wound to face it: the first try showed the back face, lit warm by
                // the rim light from behind (a brown band, headless screenshots 2026-12-10)
                if (side < 0) tri.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 });
                else tri.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 });
            }
        }
        var mesh = new Mesh { name = "ArcPlate" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // a tick every 5° from 0 to 50°, longer every 10°, from the band's inner edge outwards; in front of the plate
    private static Mesh ArcTicks() {
        var v = new List<Vector3>();
        var tri = new List<int>();
        for (int deg = 0; deg <= 50; deg += 5) {
            bool major = deg % 10 == 0;
            float a = deg * Mathf.Deg2Rad;
            var dir = new Vector3(-Mathf.Sin(a), -Mathf.Cos(a), 0f);
            var across = new Vector3(dir.y, -dir.x, 0f) * ((major ? 0.0013f : 0.0008f) / 2);
            float inner = ArcInner + 0.001f, outer = inner + (major ? 0.014f : 0.008f);
            int i = v.Count;
            v.AddRange(new[] { dir * inner - across, dir * outer - across, dir * outer + across, dir * inner + across });
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        for (int k = 0; k < v.Count; k++) v[k] += new Vector3(0f, 0f, -0.0002f);
        var mesh = new Mesh { name = "ArcTicks" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // a sphere of radius 0.5 from an icosahedron, subdivided (4: 5120 triangles, smooth enough for chrome), smooth normals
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
        var mesh = new Mesh { name = "Ball" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
