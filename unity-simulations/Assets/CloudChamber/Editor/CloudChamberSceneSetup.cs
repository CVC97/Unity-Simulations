using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;


// Nebelkammer (cloud_chamber_plan.md): a large continuous diffusion chamber on a bench, its black plate 45 × 45 cm under
// a glass hood, the felt trough along the top, the clearing wires over the plate's edge and their supply, an LED strip
// along the left wall shining across the plate, the source holder through the right wall, the gas mantle's dish; noir.
// CloudChamberScene.unity started as a file copy of CradleScene.unity (camera with rim light, key light, volume, snow);
// the steps below take out the Kugelstoßpendel and build the chamber from primitives and generated meshes (NoirBuild).
// They stay rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   Cloud → 1 Build apparatus     removes the cradle's objects; the floor and bench, the Chamber (CloudController,
//                                 CloudApparatus): housing, plate, hood, trough, wires, strip, holder, mantle, magnet;
//                                 the droplets and the exposure; the supply; light, camera; the snow off
//   Cloud → 2 Add helpers         the ruler, the labels, the paths and the fitted circle, the field symbols; the switchboard
//   Cloud → 3 Use web bridge      CloudBridge and the views on the WebBridge object, SimulationTime on its own
//   Cloud → Set up everything     all three in order (also CloudChamberSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up, the plate's top at y = 0, its centre at the origin; the camera in front (−z). The physics' frame is
// right-handed with z towards the viewer: Unity = (x, y, −z) (CloudController.ToWorld).
public static class CloudChamberSceneSetup {
    private const string Folder = "Assets/CloudChamber";
    private const string ScenePath = "Assets/CloudChamber/CloudChamberScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";

    private const float CameraDistance = 0.95f, CameraYaw = 0f, CameraPitch = 50f, CameraFov = 45f;
    private static readonly Vector3 ViewTarget = new Vector3(0f, 0.01f, 0.01f);

    private const float Half = (float)CloudGeometry.PlateHalf;                 // 0.225
    private const float Hood = (float)CloudGeometry.HoodHeight;                 // 0.20
    private const float Glass = 0.004f;
    // rendering layers (ProjectSettings/TagManager): the hood's glass is on its own layer, which the key light leaves out:
    // a point-like light mirrored in the smooth glass bloomed into a ball, where the real strip would show a thin line
    private const uint SceneLayers = 1u;                                        // Default
    private const uint GlassLayer = 1u << 1;                                    // "Light Layer 1"
    private const float PlateThickness = 0.006f, HousingHalf = 0.265f, HousingBottom = -0.17f;
    private const float BenchTop = HousingBottom, FloorY = -0.93f;
    private const float StripY = 0.019f;
    private static readonly Vector3 Source = new Vector3((float)CloudGeometry.SourcePosition.X, (float)CloudGeometry.SourcePosition.Y, -(float)CloudGeometry.SourcePosition.Z);
    private static readonly Vector3 Mantle = new Vector3((float)CloudGeometry.MantlePosition.X, 0f, -(float)CloudGeometry.MantlePosition.Z);
    private static readonly Vector3 SupplyPosition = new Vector3(0.43f, BenchTop, -0.06f);

    private static readonly Color32 Red = new Color32(224, 25, 47, 255);       // the collection's marker red


    [MenuItem("Cloud/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("Cloud/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("Cloud/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("Cloud/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod CloudChamberSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        if (Application.isBatchMode) Debug.LogError("CloudChamberSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Cloud chamber scene", message, "OK");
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


    // ---- 1 ----

    private static bool BuildApparatus(Scene scene) {
        var keep = new HashSet<string> { "Main Camera", "KeyLight", "Global Volume", "Snow", "Snow (fast)" };
        foreach (GameObject root in scene.GetRootGameObjects()) {
            if (!keep.Contains(root.name)) Object.DestroyImmediate(root);
        }

        var b = new NoirBuild(Folder);
        Dictionary<string, Material> shared = NoirEditor.LectureMaterials();
        Material dark = shared["LectureDarkSteel"], iron = shared["LectureCastIron"], black = shared["LectureBlack"], steel = shared["LectureSteel"];
        // the hood's glass: no environment reflections (the Galton-Brett's lesson), only the highlights and the edges
        Material glass = b.Transparent("CloudGlass", new Color(0.55f, 0.58f, 0.6f, 0.04f), 0.95f, true);
        glass.SetFloat("_EnvironmentReflections", 0f);
        glass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(glass);
        Material felt = Lit(b, "CloudFelt", new Color32(70, 71, 74, 255), 0f, 0.05f);
        Material paper = Lit(b, "CloudPaper", new Color32(150, 151, 153, 255), 0f, 0.12f);
        Material aluminium = Lit(b, "CloudAluminium", new Color32(176, 178, 183, 255), 0.75f, 0.45f);
        Material mantleCloth = Lit(b, "CloudMantle", new Color32(132, 133, 136, 255), 0f, 0.08f);
        // the LED strip glows (a real light source; the bloom gives it a soft line)
        Material led = b.Unlit("CloudLed", new Color(1.3f, 1.27f, 1.21f), false);

        Transform room = NoirBuild.NewRoot(scene, "Room").transform;
        b.CylinderY("Floor", room, 2.8f, FloorY - 0.001f, FloorY, shared["LectureFloor"]);
        // the bench: a black top on cast-iron legs
        NoirBuild.Box("BenchTop", room, new Vector3(0.05f, BenchTop - 0.015f, 0.05f), new Vector3(1.2f, 0.03f, 0.72f), black);
        foreach (float x in new[] { -0.5f, 0.6f }) foreach (float z in new[] { -0.26f, 0.36f }) {
            b.CylinderY("Leg", room, 0.04f, FloorY, BenchTop - 0.03f, new Vector2(x, z), iron);
        }

        Transform chamber = NoirBuild.NewRoot(scene, "Chamber").transform;
        var controller = chamber.gameObject.AddComponent<CloudController>();
        var apparatus = chamber.gameObject.AddComponent<CloudApparatus>();

        // ---- the cooling housing (black, a large surface), the plate flush in its top, two fan grilles in front
        Transform housing = NoirBuild.Empty("Housing", chamber, Vector3.zero);
        NoirBuild.Box("Body", housing, new Vector3(0f, (HousingBottom - PlateThickness) / 2, 0f),
                      new Vector3(2 * HousingHalf, -HousingBottom - PlateThickness, 2 * HousingHalf), black);
        NoirBuild.Box("Plate", chamber, new Vector3(0f, -PlateThickness / 2, 0f), new Vector3(2 * Half, PlateThickness, 2 * Half), black);
        Mesh ring = b.StoreMesh(NoirBuild.Annulus(0.9f, 1f, 0.003f, 64), "GrilleRing");
        foreach (float x in new[] { -0.13f, 0.13f }) {
            Transform grille = NoirBuild.Empty("Grille", housing, new Vector3(x, (HousingBottom - PlateThickness) / 2, -HousingHalf - 0.0015f));
            foreach (float r in new[] { 0.055f, 0.042f, 0.029f, 0.016f }) {
                Transform t = NoirBuild.AddMesh(NoirBuild.Empty("Ring", grille, Vector3.zero), ring, dark);
                t.localScale = new Vector3(r, r, 1f);
            }
            NoirBuild.Box("Bar", grille, Vector3.zero, new Vector3(0.11f, 0.003f, 0.003f), dark);
            NoirBuild.Box("Bar", grille, Vector3.zero, new Vector3(0.003f, 0.11f, 0.003f), dark);
        }

        // ---- the hood: glass walls and top, dark edges, the port for the holder in the right wall
        Transform hood = NoirBuild.Empty("Hood", chamber, Vector3.zero);
        var panes = new List<Transform>();
        foreach (float s in new[] { -1f, 1f }) {
            panes.Add(NoirBuild.Box("WallX", hood, new Vector3(s * (Half + Glass / 2), Hood / 2, 0f), new Vector3(Glass, Hood, 2 * Half + 2 * Glass), glass));
            panes.Add(NoirBuild.Box("WallZ", hood, new Vector3(0f, Hood / 2, s * (Half + Glass / 2)), new Vector3(2 * Half, Hood, Glass), glass));
        }
        panes.Add(NoirBuild.Box("Top", hood, new Vector3(0f, Hood + Glass / 2, 0f), new Vector3(2 * Half + 2 * Glass, Glass, 2 * Half + 2 * Glass), glass));
        foreach (Transform pane in panes) {
            var paneRenderer = pane.GetComponent<MeshRenderer>();
            paneRenderer.shadowCastingMode = ShadowCastingMode.Off;
            paneRenderer.renderingLayerMask = GlassLayer;                       // lit by the rim light only
        }
        const float edge = 0.007f, outer = Half + Glass;
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            NoirBuild.Box("Edge", hood, new Vector3(x * outer, Hood / 2, z * outer), new Vector3(edge, Hood + Glass, edge), dark);
        }
        foreach (float s in new[] { -1f, 1f }) {
            NoirBuild.Box("EdgeTop", hood, new Vector3(s * outer, Hood + Glass, 0f), new Vector3(edge, edge, 2 * outer), dark);
            NoirBuild.Box("EdgeTop", hood, new Vector3(0f, Hood + Glass, s * outer), new Vector3(2 * outer, edge, edge), dark);
            NoirBuild.Box("EdgeFoot", hood, new Vector3(s * outer, 0.003f, 0f), new Vector3(edge, 0.006f, 2 * outer), dark);
            NoirBuild.Box("EdgeFoot", hood, new Vector3(0f, 0.003f, s * outer), new Vector3(2 * outer, 0.006f, edge), dark);
        }
        Transform port = NoirBuild.AddMesh(NoirBuild.Empty("Port", hood, new Vector3(Half + Glass + 0.0015f, Source.y + 0.002f, Source.z)), ring, dark);
        port.localRotation = Quaternion.Euler(0f, 90f, 0f);
        port.localScale = new Vector3(0.011f, 0.011f, 1f);

        // ---- the trough with its felt along the top of the walls (the alcohol's supply)
        Transform trough = NoirBuild.Empty("Trough", chamber, Vector3.zero);
        foreach (float s in new[] { -1f, 1f }) {
            NoirBuild.Box("Felt", trough, new Vector3(s * (Half - 0.0025f), 0.178f, 0f), new Vector3(0.003f, 0.026f, 2 * Half - 0.01f), felt);
            NoirBuild.Box("Felt", trough, new Vector3(0f, 0.178f, s * (Half - 0.0025f)), new Vector3(2 * Half - 0.01f, 0.026f, 0.003f), felt);
            NoirBuild.Box("Channel", trough, new Vector3(s * (Half - 0.008f), 0.195f, 0f), new Vector3(0.016f, 0.01f, 2 * Half), dark);
            NoirBuild.Box("Channel", trough, new Vector3(0f, 0.195f, s * (Half - 0.008f)), new Vector3(2 * Half, 0.01f, 0.016f), dark);
        }

        // ---- the clearing field: two thin wires along each edge of the plate, on small posts in the corners
        Transform grid = NoirBuild.Empty("ClearingGrid", chamber, Vector3.zero);
        foreach (float inset in new[] { 0.010f, 0.016f }) {
            float a = Half - inset, y = 0.012f;
            foreach (float s in new[] { -1f, 1f }) {
                b.CylinderX("Wire", grid, 0.0005f, -a, a, new Vector2(y, s * a), dark).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                b.CylinderZ("Wire", grid, 0.0005f, -a, a, new Vector2(s * a, y), dark).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) {
            b.CylinderY("Post", grid, 0.005f, 0f, 0.014f, new Vector2(x * (Half - 0.013f), z * (Half - 0.013f)), iron);
        }

        // ---- the LED strip along the left wall, just above the plate, shining across it (+x)
        Transform strip = NoirBuild.Empty("Strip", chamber, Vector3.zero);
        NoirBuild.Box("Rail", strip, new Vector3(-Half + 0.004f, StripY, 0f), new Vector3(0.008f, 0.016f, 2 * Half - 0.03f), dark);
        NoirBuild.Box("Light", strip, new Vector3(-Half + 0.0085f, StripY, 0f), new Vector3(0.001f, 0.004f, 2 * Half - 0.05f), led)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // ---- the source holder: a rod through the port, the capsule on its tip facing −x, the absorber sheets bent round
        // it (half a cylinder); the whole holder slides out along +x (CloudApparatus)
        Transform holder = NoirBuild.Empty("Holder", chamber, Vector3.zero);
        b.CylinderX("Rod", holder, 0.005f, Source.x + 0.008f, 0.43f, new Vector2(Source.y, Source.z), steel);
        b.CylinderX("Capsule", holder, 0.009f, Source.x, Source.x + 0.008f, new Vector2(Source.y, Source.z), steel);
        b.CylinderX("Face", holder, 0.006f, Source.x - 0.0004f, Source.x, new Vector2(Source.y, Source.z), black);
        b.CylinderX("Knob", holder, 0.022f, 0.43f, 0.46f, new Vector2(Source.y, Source.z), black);
        float shell = (float)CloudGeometry.AbsorberRadius;
        Transform paperSheet = Sheet(b, holder, "Paper", shell, shell + 0.0003f, paper);
        Transform aluminiumSheet = Sheet(b, holder, "Aluminium", shell, shell + 0.001f, aluminium);
        // its clip on the capsule
        foreach (Transform sheet in new[] { paperSheet, aluminiumSheet }) {
            NoirBuild.Box("Clip", sheet, new Vector3(Source.x + 0.004f, 0.0145f, Source.z), new Vector3(0.006f, 0.002f, 2 * shell), dark);
        }

        // ---- the gas mantle in its dish at the back left (Thoron)
        Transform mantle = NoirBuild.Empty("Mantle", chamber, Mantle);
        b.CylinderY("Dish", mantle, 0.06f, 0f, 0.008f, dark);
        b.CylinderY("Inside", mantle, 0.054f, 0.0081f, 0.0082f, black);
        Transform cloth = NoirBuild.Primitive(PrimitiveType.Sphere, "Cloth", mantle, mantleCloth);
        cloth.localPosition = new Vector3(0f, 0.017f, 0f);
        cloth.localScale = new Vector3(0.034f, 0.026f, 0.03f);

        // ---- the magnet under the plate, below the source (inside the housing)
        float magnetTop = -(float)CloudGeometry.MagnetDepth, magnetHeight = (float)CloudGeometry.MagnetHeight, magnetHalf = (float)CloudGeometry.MagnetHalf;
        Transform magnet = NoirBuild.Box("Magnet", chamber, new Vector3(Source.x, magnetTop - magnetHeight / 2, Source.z),
                                         new Vector3(2 * magnetHalf, magnetHeight, 2 * magnetHalf), dark);

        // ---- the droplets and the long exposure
        Transform dropletObject = NoirBuild.Empty("Droplets", chamber, Vector3.zero);
        dropletObject.gameObject.AddComponent<MeshFilter>();
        var dropletRenderer = dropletObject.gameObject.AddComponent<MeshRenderer>();
        Material dropletMaterial = b.LoadOrCreate("CloudDroplets", "Noir/CloudDroplet");
        dropletMaterial.SetFloat("_StripX", -Half + 0.0085f);
        dropletMaterial.SetVector("_LightDir", new Vector4(1f, 0f, 0f, 0f));
        EditorUtility.SetDirty(dropletMaterial);
        dropletRenderer.sharedMaterial = dropletMaterial;
        dropletRenderer.shadowCastingMode = ShadowCastingMode.Off;
        dropletRenderer.receiveShadows = false;
        var droplets = dropletObject.gameObject.AddComponent<CloudDropletRenderer>();

        Transform exposureObject = NoirBuild.Empty("Exposure", chamber, Vector3.zero);
        Transform photo = NoirBuild.Primitive(PrimitiveType.Quad, "Photo", exposureObject, b.LoadOrCreate("CloudPhoto", "Noir/CloudPhoto"));
        photo.localPosition = new Vector3(0f, 0.0005f, 0f);
        photo.localRotation = Quaternion.Euler(90f, 0f, 0f);
        photo.localScale = new Vector3(2 * Half, 2 * Half, 1f);
        photo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var exposure = exposureObject.gameObject.AddComponent<CloudExposure>();
        NoirBuild.Set(exposure, ("stampMaterial", b.LoadOrCreate("CloudStamp", "Noir/CloudStamp")), ("photo", photo.GetComponent<MeshRenderer>()));

        NoirBuild.Set(apparatus, ("holder", holder), ("paper", paperSheet.gameObject), ("aluminium", aluminiumSheet.gameObject),
                      ("mantle", mantle.gameObject), ("magnet", magnet.gameObject));
        NoirBuild.Set(controller, ("droplets", droplets), ("exposure", exposure), ("apparatus", apparatus));

        BuildSupply(b, room, black, dark);
        LightAndCamera(scene);

        Selection.activeGameObject = chamber.gameObject;
        Debug.Log("Cloud chamber apparatus built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }

    // an absorber sheet: half a cylinder about the vertical through the source, open towards the rod (+x)
    private static Transform Sheet(NoirBuild b, Transform holder, string name, float rInner, float rOuter, Material material) {
        Transform sheet = NoirBuild.Empty(name, holder, Vector3.zero);
        Mesh mesh = b.StoreMesh(NoirBuild.Tube(rInner, rOuter, 0f, 0.015f, 40, true, Mathf.PI), name + "Sheet");
        Transform shellObject = NoirBuild.AddMesh(NoirBuild.Empty("Sheet", sheet, new Vector3(Source.x, 0.0003f, Source.z)), mesh, material);
        // the tube sweeps from +x towards +z; turned by −90° about y it runs from +z through −x to −z
        shellObject.localRotation = Quaternion.Euler(0f, -90f, 0f);
        return sheet;
    }

    // the clearing field's supply on the bench: a box with a small display and a cable to the housing
    private static void BuildSupply(NoirBuild b, Transform room, Material black, Material dark) {
        Transform supply = NoirBuild.Empty("Supply", room, SupplyPosition);
        supply.localRotation = Quaternion.Euler(0f, -18f, 0f);
        NoirBuild.Box("Case", supply, new Vector3(0f, 0.045f, 0f), new Vector3(0.15f, 0.09f, 0.13f), black);
        NoirBuild.Box("Front", supply, new Vector3(0f, 0.045f, -0.066f), new Vector3(0.144f, 0.084f, 0.003f), dark);
        NoirBuild.Box("Screen", supply, new Vector3(-0.025f, 0.058f, -0.0685f), new Vector3(0.06f, 0.022f, 0.002f), b.Unlit("CloudScreen", new Color(0.012f, 0.012f, 0.013f), false));
        Transform holderText = NoirBuild.Empty("ReadingHolder", supply, new Vector3(-0.025f, 0.058f, -0.0697f));
        TextMeshPro reading = NoirEditor.Label(holderText, "Reading", "2,5 kV", new Color(0.7f, 0.72f, 0.74f), TMP_Settings.defaultFontAsset.material);
        reading.fontSize = 0.075f;
        reading.rectTransform.sizeDelta = new Vector2(0.056f, 0.02f);
        foreach (float x in new[] { 0.03f, 0.055f }) b.CylinderZ("Knob", supply, 0.014f, -0.08f, -0.0675f, new Vector2(x, 0.055f), dark);
        b.CylinderZ("Switch", supply, 0.008f, -0.076f, -0.0675f, new Vector2(0.045f, 0.022f), dark);
        var path = NoirBuild.Join(
            NoirBuild.Bezier(SupplyPosition + new Vector3(-0.03f, 0.01f, 0.05f), SupplyPosition + new Vector3(-0.08f, 0.005f, 0.16f),
                             new Vector3(HousingHalf + 0.05f, BenchTop + 0.005f, 0.2f), new Vector3(HousingHalf, -0.05f, 0.18f), 24));
        Mesh cable = b.StoreMesh(NoirBuild.TubeAlong(path, 0.003f, 8), "SupplyCable");
        NoirBuild.AddMesh(NoirBuild.Empty("Cable", room, Vector3.zero), cable, black);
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
        orbit.FindProperty("minDistance").floatValue = 0.1f;
        orbit.FindProperty("maxDistance").floatValue = 2.4f;
        orbit.FindProperty("minPitch").floatValue = 4f;
        orbit.FindProperty("maxPitch").floatValue = 89f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 10f;
        cam.fieldOfView = CameraFov;

        // the LED strip's light: a spot grazing across the plate (≈ 5° down), the light of the scene; the rest only the rim
        // light below the horizon and a very low ambient. The strip is a line 40 cm long; a spot in its place, 2 cm behind
        // the wall, lit what was close to it a hundred times brighter than the plate's middle (1/d²): a white ball on the
        // strip. So the spot stands 30 cm back, where the plate's near and far edges differ by a factor of 15, not 3000.
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        key.type = LightType.Spot;
        key.transform.SetParent(null, true);
        key.transform.position = new Vector3(-Half - 0.30f, 0.05f, 0f);
        key.transform.rotation = Quaternion.LookRotation(new Vector3(1f, -0.09f, 0f));
        key.range = 1.6f;
        key.spotAngle = 80f;
        key.innerSpotAngle = 60f;
        key.intensity = 3.5f;                                                   // the plate's middle ⅔ of the first setting
        key.color = new Color(1f, 0.985f, 0.96f);
        key.shadows = LightShadows.None;
        key.GetUniversalAdditionalLightData().renderingLayers = SceneLayers;     // not the glass
        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.06f, -1f));
            Light rim = rimLight.GetComponent<Light>();
            rim.intensity = 0.7f;
            rim.GetUniversalAdditionalLightData().renderingLayers = SceneLayers | GlassLayer;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.025f, 0.025f, 0.027f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.45f;

        // no snow: the drizzle in the chamber replaces it (plan §4.7)
        foreach (string name in new[] { "Snow", "Snow (fast)" }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow != null) snow.gameObject.SetActive(false);
        }
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform chamber = NoirEditor.FindInScene(scene, "Chamber");
        CloudController controller = chamber != null ? chamber.GetComponent<CloudController>() : null;
        if (controller == null) {
            Fail("Run Cloud → 1 Build apparatus first (the scene needs the Chamber with its controller).");
            return false;
        }
        Transform old = NoirEditor.FindInScene(scene, "Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.NewRoot(scene, "Helpers").transform;
        Camera cam = NoirEditor.FindInScene(scene, "Main Camera").GetComponent<Camera>();

        // Maßstab: a centimetre grid on the plate (faint, stronger every 5 cm), numbers every 5 cm from the front left
        // corner along the front and the left edge
        Transform ruler = NoirBuild.Empty("Ruler", helpers, Vector3.zero);
        Mesh grid = b.StoreMesh(RulerMesh(), "Ruler");
        Transform lines = NoirBuild.AddMesh(NoirBuild.Empty("Lines", ruler, new Vector3(0f, 0.0004f, 0f)), grid,
                                            LineMaterial(b, "CloudRuler", new Color(1f, 1f, 1f), true, true, false));
        lines.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Material text = TMP_Settings.defaultFontAsset.material;
        for (int cm = 0; cm <= 45; cm += 5) {
            float u = -Half + cm * 0.01f;
            foreach ((string name, Vector3 at) in new[] { ($"X{cm}", new Vector3(u, 0.0006f, -Half + 0.009f)), ($"Z{cm}", new Vector3(-Half + 0.009f, 0.0006f, u)) }) {
                if (cm == 0 && name.StartsWith("Z")) continue;
                Transform holder = NoirBuild.Empty(name + "Holder", ruler, at);
                holder.localRotation = Quaternion.Euler(90f, 0f, 0f);
                TextMeshPro number = NoirEditor.Label(holder, name, cm.ToString(), new Color(0.42f, 0.43f, 0.45f), text);
                number.fontSize = 0.045f;
                number.rectTransform.sizeDelta = new Vector2(0.02f, 0.008f);
            }
        }
        ruler.gameObject.SetActive(false);

        // Teilchen: a pool of small labels
        Transform labelsObject = NoirBuild.Empty("Labels", helpers, Vector3.zero);
        var pool = new Object[16];
        for (int i = 0; i < pool.Length; i++) {
            TextMeshPro label = NoirEditor.Label(labelsObject, $"Label{i + 1}", "α", new Color(0.62f, 0.63f, 0.65f), text);
            label.fontSize = 0.075f;
            label.rectTransform.sizeDelta = new Vector2(0.03f, 0.012f);
            label.gameObject.SetActive(false);
            pool[i] = label;
        }
        var labels = labelsObject.gameObject.AddComponent<CloudLabels>();
        NoirBuild.Set(labels, ("controller", controller), ("cam", cam));
        NoirBuild.SetArray(labels, "pool", pool);

        // Bahn, and the measurement's fitted circle (red)
        Transform pathsObject = NoirBuild.Empty("Paths", helpers, Vector3.zero);
        MeshFilter pathsFilter = LineObject(pathsObject, "Lines", LineMaterial(b, "CloudPath", Color.white, true, true, false));
        MeshFilter circleFilter = LineObject(pathsObject, "Circle", LineMaterial(b, "CloudCircle", (Color)Red * 1.2f, false, true, true));
        var paths = pathsObject.gameObject.AddComponent<CloudPaths>();
        NoirBuild.Set(paths, ("controller", controller), ("pathsMesh", pathsFilter), ("circleMesh", circleFilter));

        // Feld: ⊙ / ⊗ on the plate, the faint yellow of the collection's B (the Dipol)
        Transform fieldObject = NoirBuild.Empty("FieldSymbols", helpers, Vector3.zero);
        MeshFilter fieldFilter = LineObject(fieldObject, "Symbols", LineMaterial(b, "CloudField", new Color(0.62f, 0.52f, 0.16f), false, true, false));
        var symbols = fieldObject.gameObject.AddComponent<CloudFieldSymbols>();
        NoirBuild.Set(symbols, ("controller", controller), ("meshFilter", fieldFilter));

        var board = helpers.gameObject.AddComponent<CloudHelpers>();
        NoirBuild.Set(board, ("labels", labels), ("ruler", ruler.gameObject), ("paths", paths), ("fieldSymbols", symbols));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Cloud chamber helpers added.");
        return true;
    }

    private static MeshFilter LineObject(Transform parent, string name, Material material) {
        Transform t = NoirBuild.Empty(name, parent, Vector3.zero);
        var filter = t.gameObject.AddComponent<MeshFilter>();
        var renderer = t.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return filter;
    }

    // the grid's lines (MeshTopology.Lines, grey in the vertex colours: 1 cm faint, 5 cm stronger)
    private static Mesh RulerMesh() {
        var v = new List<Vector3>();
        var c = new List<Color>();
        var idx = new List<int>();
        for (int cm = 0; cm <= 45; cm++) {
            float u = -Half + cm * 0.01f;
            float grey = cm % 5 == 0 ? 0.16f : 0.065f;
            var col = new Color(grey, grey, grey * 1.03f, 1f);
            foreach ((Vector3 a, Vector3 e) in new[] { (new Vector3(u, 0, -Half), new Vector3(u, 0, Half)), (new Vector3(-Half, 0, u), new Vector3(Half, 0, u)) }) {
                idx.Add(v.Count); v.Add(a); c.Add(col);
                idx.Add(v.Count); v.Add(e); c.Add(col);
            }
        }
        var mesh = new Mesh { name = "Ruler" };
        mesh.SetVertices(v);
        mesh.SetColors(c);
        mesh.SetIndices(idx, MeshTopology.Lines, 0);
        mesh.RecalculateBounds();
        return mesh;
    }


    // ---- 3 ----

    private static bool UseWebBridge(Scene scene) {
        Transform chamber = NoirEditor.FindInScene(scene, "Chamber");
        Transform helpers = NoirEditor.FindInScene(scene, "Helpers");
        if (chamber == null || helpers == null || helpers.GetComponent<CloudHelpers>() == null) {
            Fail("Run Cloud → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        foreach (MonoBehaviour other in go.GetComponents<MonoBehaviour>()) {
            if (!(other is CloudBridge)) Object.DestroyImmediate(other);        // the views are re-added: their poses from the script
        }
        foreach (AudioSource source in go.GetComponents<AudioSource>()) Object.DestroyImmediate(source);
        // SimulationTime on an object of its own (SendMessage reaches every component of the WebBridge, design notes §9)
        Transform timeObject = NoirEditor.FindInScene(scene, "SimulationTime");
        if (timeObject == null) timeObject = NoirBuild.NewRoot(scene, "SimulationTime").transform;
        var simTime = NoirBuild.Ensure<SimulationTime>(timeObject.gameObject);
        var bridge = NoirBuild.Ensure<CloudBridge>(go);
        var views = NoirBuild.Ensure<CloudViews>(go);
        var controller = chamber.GetComponent<CloudController>();
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");

        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("orbitTarget", NoirEditor.FindInScene(scene, "ViewTarget")),
                      ("controller", controller));
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<CloudHelpers>()), ("views", views),
                      ("simTime", simTime), ("cam", cameraObject.GetComponent<Camera>()));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses CloudBridge.");
        return true;
    }
}
