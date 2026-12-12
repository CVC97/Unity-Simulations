using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;


// Seifenhaut und Newtonsche Ringe (thin_films_plan.md): one station on a bench in front of a light box that stands
// behind and above the camera; a stand with a vertical rod holds the object of the tab: the wire ring over a trough of
// soap solution (it dips the ring for a new film), the Newton glass in its frame with three screws, or two slides with
// a hair between them on a black holder. The films are drawn by Noir/ThinFilm; the monitor for the helpers stands on
// the bench at the right. Noir.
// ThinFilmScene.unity started as a file copy of CloudChamberScene.unity (camera with rim light, key light, volume,
// snow); the steps below take out the Nebelkammer and build the station from primitives and generated meshes
// (NoirBuild). They stay rerunnable and overwrite manual changes to what they touch, so tune the values here:
//   ThinFilm → 1 Build apparatus     removes the other scene's objects; the room (floor, bench, stand, light box,
//                                    monitor), the Station (ThinFilmController) with its three kits; light, camera
//   ThinFilm → 2 Add helpers         the rulers, the switchboard
//   ThinFilm → 3 Use web bridge      ThinFilmBridge and the views on the WebBridge object, SimulationTime on its own
//   ThinFilm → Set up everything     all three in order (also ThinFilmSceneSetup.SetUpFromCommandLine in batch mode)
// Axes: Unity y up, the bench's top at y = 0, the camera in front (−z). Each object's frame: x right, y up, its face
// towards the camera (−z), tilted back by Tilt so it mirrors the light box over its whole face.
public static class ThinFilmSceneSetup {
    private const string Folder = "Assets/ThinFilm";
    private const string ScenePath = "Assets/ThinFilm/ThinFilmScene.unity";
    private const string ReflectionCubemapPath = "Assets/Shared/Textures/studio_reflection.hdr";

    private static readonly Vector3 Centre = new Vector3(0f, 0.20f, 0f);       // the object's centre
    private const float Tilt = 10f;                                             // degrees, the top away from the camera
    private const float CameraDistance = 0.36f, CameraYaw = 0f, CameraPitch = 8f, CameraFov = 45f;
    private const float BoxDistance = 1.0f;                                     // m from the object to the light box
    private static readonly Vector2 BoxHalf = new Vector2(0.5f, 0.4f);
    private const float RodX = -0.13f;
    private const float FloorY = -0.76f;
    private const float LiquidY = 0.10f;                                        // the trough's soap solution
    private static readonly Vector3 MonitorAt = new Vector3(0.27f, 0f, 0.07f);
    private const float MonitorYaw = -28f;
    private static readonly Vector2 MonitorScreen = new Vector2(0.24f, 0.09375f);   // 1024 × 400 px

    private static readonly Color32 Red = new Color32(224, 25, 47, 255);       // the collection's marker red


    [MenuItem("ThinFilm/1 Build apparatus")]
    private static void ApparatusMenu() => Run(BuildApparatus);

    [MenuItem("ThinFilm/2 Add helpers")]
    private static void HelpersMenu() => Run(AddHelpers);

    [MenuItem("ThinFilm/3 Use web bridge")]
    private static void BridgeMenu() => Run(UseWebBridge);

    [MenuItem("ThinFilm/Set up everything")]
    private static void SetUpMenu() => SetUpEverything();


    // Unity -batchmode -nographics -projectPath unity-simulations -executeMethod ThinFilmSceneSetup.SetUpFromCommandLine -logFile setup.log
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
        if (Application.isBatchMode) Debug.LogError("ThinFilmSceneSetup: " + message);
        else EditorUtility.DisplayDialog("Thin film scene", message, "OK");
    }

    private static Material Blackened(NoirBuild b) => Lit(b, "ThinFilmBlackened", new Color32(46, 46, 48, 255), 0.6f, 0.32f);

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

    private static void NoShadows(Transform t) {
        foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true)) {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    // the direction from the object's centre to the light box: the camera's start direction mirrored in the tilted face
    private static Vector3 BoxDirection() {
        Vector3 toCamera = Quaternion.Euler(CameraPitch, CameraYaw, 0f) * Vector3.back;
        Vector3 normal = Quaternion.Euler(Tilt, 0f, 0f) * Vector3.back;
        return (2 * Vector3.Dot(normal, toCamera) * normal - toCamera).normalized;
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
        // the films: Noir/ThinFilm, one material, the state per renderer (ThinFilmController's property blocks)
        Material film = b.LoadOrCreate("ThinFilm", "Noir/ThinFilm");
        film.renderQueue = (int)RenderQueue.Transparent + 20;
        EditorUtility.SetDirty(film);
        // the soap solution in the trough: dark, smooth (it mirrors the lamp faintly)
        Material liquid = Lit(b, "ThinFilmLiquid", new Color32(16, 16, 17, 255), 0f, 0.86f);
        // the glass's edges (the faces' reflections are the film shader's)
        Material glassEdge = Lit(b, "ThinFilmGlassEdge", new Color32(70, 74, 72, 255), 0f, 0.8f);
        Material paperMat = Lit(b, "ThinFilmPaper", new Color32(150, 151, 153, 255), 0f, 0.1f);
        Material hairMat = Lit(b, "ThinFilmHair", new Color32(22, 20, 19, 255), 0f, 0.4f);
        Material marker = LineMaterial(b, "ThinFilmMarker", (Color)Red * 1.1f, false, false, true);
        // blackened steel for the small parts facing the light box (screw heads, clips): any shiny face turned to the
        // camera mirrors the box behind it, a white blob in the bloom
        Material blackened = Blackened(b);

        Transform room = NoirBuild.NewRoot(scene, "Room").transform;
        b.CylinderY("Floor", room, 3.2f, FloorY - 0.001f, FloorY, shared["LectureFloor"]);
        // the bench: a black top on cast-iron legs
        NoirBuild.Box("BenchTop", room, new Vector3(0.05f, -0.015f, 0.1f), new Vector3(0.9f, 0.03f, 0.6f), black);
        foreach (float x in new[] { -0.35f, 0.45f }) foreach (float z in new[] { -0.15f, 0.35f }) {
            b.CylinderY("Leg", room, 0.04f, FloorY, -0.03f, new Vector2(x, z), iron);
        }

        // ---- the stand: a cast-iron foot and a steel rod at the left
        Transform stand = NoirBuild.Empty("Stand", room, Vector3.zero);
        NoirBuild.Box("Foot", stand, new Vector3(RodX - 0.01f, 0.006f, 0.0f), new Vector3(0.14f, 0.012f, 0.16f), iron);
        b.CylinderY("Rod", stand, 0.012f, 0.012f, 0.36f, new Vector2(RodX, 0f), dark);
        b.CylinderY("Cap", stand, 0.014f, 0.36f, 0.365f, new Vector2(RodX, 0f), dark);

        // ---- the light box behind and above the camera, its diffuser facing the object
        Vector3 boxDir = BoxDirection();
        Transform box = NoirBuild.Empty("LightBox", room, Centre + BoxDistance * boxDir);
        box.rotation = Quaternion.LookRotation(boxDir, Vector3.up);
        NoirBuild.Box("Housing", box, new Vector3(0f, 0f, 0.13f), new Vector3(2 * BoxHalf.x + 0.08f, 2 * BoxHalf.y + 0.08f, 0.25f), black);
        Material screen = b.Unlit("ThinFilmBoxScreen", new Color(4f, 4f, 4f), false);
        Transform diffuser = NoirBuild.Primitive(PrimitiveType.Quad, "Diffuser", box, screen);
        diffuser.localPosition = new Vector3(0f, 0f, -0.002f);
        diffuser.localScale = new Vector3(2 * BoxHalf.x, 2 * BoxHalf.y, 1f);
        NoShadows(box);
        // its stand down to the floor
        b.CylinderY("BoxStand", room, 0.03f, FloorY, box.position.y - BoxHalf.y, new Vector2(box.position.x, box.position.z + 0.12f), iron);

        // ---- the station: the controller and the three kits
        Transform station = NoirBuild.NewRoot(scene, "Station").transform;
        var controller = station.gameObject.AddComponent<ThinFilmController>();
        (Transform soapKit, Renderer soapFilm, Transform ringSlide, Transform needle) = BuildSoapKit(b, station, film, liquid, dark, steel, iron);
        (Transform newtonKit, Renderer newtonFilm, Transform[] screws) = BuildNewtonKit(b, station, film, glassEdge, dark, steel, iron);
        (Transform wedgeKit, Renderer wedgeFilm, GameObject hair, GameObject paper) = BuildWedgeKit(b, station, film, glassEdge, paperMat, hairMat, black, dark, steel, iron);

        // the measured point: a small red ring, on top
        Transform markerObject = NoirBuild.AddMesh(NoirBuild.Empty("Marker", station, Vector3.zero),
                                                   b.StoreMesh(NoirBuild.Annulus(0.0011f, 0.0016f, 0f, 48), "MarkerRing"), marker);
        NoShadows(markerObject);
        markerObject.gameObject.SetActive(false);

        // ---- the monitor on the bench at the right
        (ThinFilmMonitor monitor, Transform monitorScreen) = BuildMonitor(b, room, controller, black, dark, iron);

        Light key = LightAndCamera(scene, box);

        NoirBuild.Set(controller, ("soapFilm", soapFilm), ("newtonFilm", newtonFilm), ("wedgeFilm", wedgeFilm),
                      ("soapKit", soapKit.gameObject), ("newtonKit", newtonKit.gameObject), ("wedgeKit", wedgeKit.gameObject),
                      ("ringSlide", ringSlide), ("needle", needle), ("hair", hair), ("paper", paper),
                      ("boxScreen", diffuser), ("boxScreenRenderer", diffuser.GetComponent<MeshRenderer>()),
                      ("keyLight", key), ("marker", markerObject));
        NoirBuild.SetArray(controller, "screwHeads", screws);
        var so = new SerializedObject(controller);
        so.FindProperty("boxHalfSize").vector2Value = BoxHalf;
        so.FindProperty("dipDepth").floatValue = 0.135f;
        so.FindProperty("boxRadiance").floatValue = 3f;
        so.FindProperty("keyIntensity").floatValue = 0.55f;
        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = station.gameObject;
        Debug.Log("Thin film station built. Run 2 Add helpers and 3 Use web bridge next.");
        return true;
    }

    // the object's frame at the centre, tilted back
    private static Transform ObjectFrame(Transform parent, string name) {
        Transform t = NoirBuild.Empty(name, parent, Centre);
        t.localRotation = Quaternion.Euler(Tilt, 0f, 0f);
        return t;
    }

    // a flat disc in the frame's x-y plane, its face towards −z (the film)
    private static Mesh Disc(float radius, int segments) {
        var v = new List<Vector3> { Vector3.zero };
        var n = new List<Vector3> { Vector3.back };
        var tri = new List<int>();
        for (int i = 0; i <= segments; i++) {
            float a = 2 * Mathf.PI * i / segments;
            v.Add(new Vector3(radius * Mathf.Cos(a), radius * Mathf.Sin(a), 0f));
            n.Add(Vector3.back);
        }
        for (int i = 1; i <= segments; i++) tri.AddRange(new[] { 0, i + 1, i });
        var mesh = new Mesh { name = "Disc" };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh Rectangle(float halfX, float halfY) {
        var mesh = new Mesh { name = "Rectangle" };
        mesh.SetVertices(new List<Vector3> { new Vector3(-halfX, -halfY, 0), new Vector3(halfX, -halfY, 0), new Vector3(halfX, halfY, 0), new Vector3(-halfX, halfY, 0) });
        mesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Renderer FilmObject(NoirBuild b, Transform parent, Mesh mesh, string meshName, Material film) {
        Transform t = NoirBuild.AddMesh(NoirBuild.Empty("Film", parent, Vector3.zero), b.StoreMesh(mesh, meshName), film);
        NoShadows(t);
        return t.GetComponent<MeshRenderer>();
    }

    // a clamp on the rod at the object's height and an arm to the object's left edge (x = reach in the frame)
    private static void Clamp(NoirBuild b, Transform parent, float reach, Material dark, Material steel) {
        NoirBuild.Box("Clamp", parent, new Vector3(RodX, Centre.y, 0f), new Vector3(0.026f, 0.03f, 0.026f), NoirEditor.LectureMaterials()["LectureCastIron"]);
        b.CylinderX("Arm", parent, 0.008f, RodX, reach, new Vector2(Centre.y, 0f), dark);
        b.CylinderZ("Knob", parent, 0.012f, -0.03f, -0.013f, new Vector2(RodX, Centre.y), dark);
    }

    private static (Transform, Renderer, Transform, Transform) BuildSoapKit(NoirBuild b, Transform station, Material film, Material liquid,
                                                                          Material dark, Material steel, Material iron) {
        Transform kit = NoirBuild.Empty("SoapKit", station, Vector3.zero);
        float R = (float)Drainage.Radius;

        // the trough of soap solution under the ring: 15 × 6 cm, 11 cm deep, the liquid 1 cm under its rim
        Transform trough = NoirBuild.Empty("Trough", kit, new Vector3(0f, 0f, 0.0f));
        const float tw = 0.15f, td = 0.06f, th = 0.11f, wall = 0.003f;
        // black: a large surface in the light (the shared palette); a dark-steel rim
        Material black = NoirEditor.LectureMaterials()["LectureBlack"];
        NoirBuild.Box("Bottom", trough, new Vector3(0f, wall / 2, 0f), new Vector3(tw, wall, td), black);
        foreach (float s in new[] { -1f, 1f }) {
            NoirBuild.Box("WallX", trough, new Vector3(s * (tw - wall) / 2, th / 2, 0f), new Vector3(wall, th, td), black);
            NoirBuild.Box("WallZ", trough, new Vector3(0f, th / 2, s * (td - wall) / 2), new Vector3(tw, th, wall), black);
            NoirBuild.Box("RimX", trough, new Vector3(s * (tw - wall) / 2, th + 0.001f, 0f), new Vector3(wall + 0.001f, 0.002f, td + 0.001f), dark);
            NoirBuild.Box("RimZ", trough, new Vector3(0f, th + 0.001f, s * (td - wall) / 2), new Vector3(tw + 0.001f, 0.002f, wall + 0.001f), dark);
        }
        NoirBuild.Box("Liquid", trough, new Vector3(0f, LiquidY - 0.002f, 0f), new Vector3(tw - 2 * wall, 0.004f, td - 2 * wall), liquid);

        // the slide on the rod, carrying the ring (it moves down to dip the ring)
        Transform slide = NoirBuild.Empty("RingSlide", kit, Vector3.zero);
        NoirBuild.Box("Slide", slide, new Vector3(RodX, Centre.y, 0f), new Vector3(0.026f, 0.034f, 0.026f), dark);
        b.CylinderZ("Knob", slide, 0.012f, -0.03f, -0.013f, new Vector2(RodX, Centre.y), dark);
        b.CylinderX("Arm", slide, 0.006f, RodX, -R - 0.03f, new Vector2(Centre.y, 0f), dark);
        Transform frame = ObjectFrame(slide, "Ring");
        // the wire ring (Ø 1.5 mm) and its handle to the arm
        var circle = new List<Vector3>();
        for (int i = 0; i <= 96; i++) {
            float a = 2 * Mathf.PI * i / 96;
            circle.Add(new Vector3((R + 0.00075f) * Mathf.Cos(a), (R + 0.00075f) * Mathf.Sin(a), 0f));
        }
        NoirBuild.AddMesh(NoirBuild.Empty("Wire", frame, Vector3.zero), b.StoreMesh(NoirBuild.TubeAlong(circle, 0.00075f, 10), "RingWire"), dark);
        b.CylinderX("Handle", frame, 0.0018f, -R - 0.031f, -R - 0.0006f, new Vector2(0f, 0f), dark);
        Renderer soapFilm = FilmObject(b, frame, Disc(R, 192), "SoapDisc", film);

        // the needle (Anstechen): its tip at its own origin, pointing −x; it slides along the frame's x
        Transform needle = NoirBuild.Empty("Needle", frame, new Vector3(0.075f, 0f, 0f));
        b.CylinderX("Shaft", needle, 0.0006f, 0f, 0.05f, Vector2.zero, steel);
        b.CylinderX("Grip", needle, 0.005f, 0.05f, 0.08f, Vector2.zero, dark);
        NoShadows(needle);

        return (kit, soapFilm, slide, needle);
    }

    private static (Transform, Renderer, Transform[]) BuildNewtonKit(NoirBuild b, Transform station, Material film, Material glassEdge,
                                                                    Material dark, Material steel, Material iron) {
        Transform kit = NoirBuild.Empty("NewtonKit", station, Vector3.zero);
        Clamp(b, kit, -0.036f, dark, steel);
        Transform frame = ObjectFrame(kit, "NewtonGlass");
        float rg = (float)NewtonGlass.GlassRadius;
        // the frame: a ring round the glasses, front and back retaining rings
        Transform ring = NoirBuild.AddMesh(NoirBuild.Empty("Frame", frame, Vector3.zero),
                                           b.StoreMesh(NoirBuild.Tube(rg + 0.0005f, 0.0378f, -0.006f, 0.006f, 128, false), "NewtonFrame"), dark);
        ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
        foreach (float z in new[] { -0.0072f, 0.0072f }) {
            Transform lip = NoirBuild.AddMesh(NoirBuild.Empty("Lip", frame, new Vector3(0f, 0f, z)),
                                              b.StoreMesh(NoirBuild.Annulus(rg - 0.0015f, 0.038f, 0.0014f, 128), "NewtonLip"), dark);
        }
        // the glasses' edge, seen inside the frame's lip
        Transform edge = NoirBuild.AddMesh(NoirBuild.Empty("GlassEdge", frame, Vector3.zero),
                                           b.StoreMesh(NoirBuild.Tube(rg - 0.0002f, rg + 0.0004f, -0.006f, 0.006f, 128, false), "NewtonGlassEdge"), glassEdge);
        edge.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Renderer gap = FilmObject(b, frame, Disc(rg - 0.0014f, 192), "NewtonDisc", film);
        // three screws on the front lip at 120°, A at the top; each head turns about the frame's z
        var heads = new Transform[3];
        for (int i = 0; i < 3; i++) {
            (double sx, double sy) = NewtonGlass.ScrewPosition(i);
            Transform pivot = NoirBuild.Empty($"Screw{(char)('A' + i)}", frame, new Vector3((float)sx, (float)sy, -0.0079f));
            b.CylinderZ("Head", pivot, 0.0055f, -0.0028f, 0f, Vector2.zero, Blackened(b));
            NoirBuild.Box("Slot", pivot, new Vector3(0f, 0f, -0.0029f), new Vector3(0.0048f, 0.0008f, 0.0004f), iron);
            heads[i] = pivot;
        }
        NoirBuild.Box("Tab", frame, new Vector3(-0.042f, 0f, 0f), new Vector3(0.012f, 0.012f, 0.01f), Blackened(b));
        kit.gameObject.SetActive(false);
        return (kit, gap, heads);
    }

    private static (Transform, Renderer, GameObject, GameObject) BuildWedgeKit(NoirBuild b, Transform station, Material film, Material glassEdge,
                                                                              Material paperMat, Material hairMat, Material black, Material dark,
                                                                              Material steel, Material iron) {
        Transform kit = NoirBuild.Empty("WedgeKit", station, Vector3.zero);
        float L = (float)Wedge.SlideLength, W = (float)Wedge.SlideWidth;
        Clamp(b, kit, -0.052f, dark, steel);
        Transform frame = ObjectFrame(kit, "Wedge");
        // the black holder behind the slides
        NoirBuild.Box("Holder", frame, new Vector3(0f, 0f, 0.0042f), new Vector3(0.1f, 0.042f, 0.004f), black);
        // the slides' edges (1 mm glass, the faces' reflections are the film shader's)
        foreach (float z in new[] { -0.0011f, 0.0011f }) {
            foreach (float s in new[] { -1f, 1f }) {
                NoirBuild.Box("EdgeLong", frame, new Vector3(0f, s * (W / 2 + 0.0002f), z), new Vector3(L, 0.0004f, 0.001f), glassEdge);
                NoirBuild.Box("EdgeShort", frame, new Vector3(s * (L / 2 + 0.0002f), 0f, z), new Vector3(0.0004f, W, 0.001f), glassEdge);
            }
        }
        Renderer gap = FilmObject(b, frame, Rectangle(L / 2, W / 2), "WedgeRectangle", film);
        // four small clips on the long edges near the ends (clear of the touching edge, where the colours are)
        foreach (float s in new[] { -1f, 1f }) foreach (float e in new[] { -1f, 1f }) {
            Transform clip = NoirBuild.Empty("Clip", frame, new Vector3(s * 0.031f, e * (W / 2 + 0.0008f), 0f));
            NoirBuild.Box("Front", clip, new Vector3(0f, -e * 0.0012f, -0.0024f), new Vector3(0.005f, 0.0036f, 0.0006f), Blackened(b));
            NoirBuild.Box("Bend", clip, new Vector3(0f, e * 0.0006f, 0.0021f), new Vector3(0.005f, 0.0006f, 0.0094f), Blackened(b));
        }
        // the spacer at L from the touching edge: a hair (drawn 0.15 mm thick, so it shows) or a strip of paper
        float x = -L / 2 + (float)Wedge.SpacerAt;
        Transform hair = b.CylinderY("Hair", frame, 0.00015f, -W / 2 - 0.004f, W / 2 + 0.006f, new Vector2(x, 0f), hairMat);
        Transform paper = NoirBuild.Box("Paper", frame, new Vector3(x + 0.001f, 0f, 0f), new Vector3(0.007f, W + 0.008f, 0.0001f), paperMat);
        NoShadows(hair);
        paper.gameObject.SetActive(false);
        kit.gameObject.SetActive(false);
        return (kit, gap, hair.gameObject, paper.gameObject);
    }

    private static (ThinFilmMonitor, Transform) BuildMonitor(NoirBuild b, Transform room, ThinFilmController controller, Material black, Material dark, Material iron) {
        Transform mon = NoirBuild.Empty("Monitor", room, MonitorAt);
        mon.localRotation = Quaternion.Euler(0f, MonitorYaw, 0f);
        Transform body = NoirBuild.Empty("Body", mon, Vector3.zero);
        NoirBuild.Box("Foot", body, new Vector3(0f, 0.005f, 0.02f), new Vector3(0.1f, 0.01f, 0.07f), iron);
        NoirBuild.Box("Neck", body, new Vector3(0f, 0.06f, 0.035f), new Vector3(0.025f, 0.11f, 0.012f), dark);
        float centre = 0.165f;
        NoirBuild.Box("Bezel", body, new Vector3(0f, centre, 0.012f), new Vector3(MonitorScreen.x + 0.014f, MonitorScreen.y + 0.014f, 0.018f), black);
        Transform screenRoot = NoirBuild.Empty("Screen", body, new Vector3(0f, centre, 0.0025f));
        Material screenMat = b.LoadOrCreate("ThinFilmMonitorScreen", "Universal Render Pipeline/Unlit");
        screenMat.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f));
        EditorUtility.SetDirty(screenMat);
        Transform picture = NoirBuild.Primitive(PrimitiveType.Quad, "Picture", screenRoot, screenMat);
        picture.localScale = new Vector3(MonitorScreen.x, MonitorScreen.y, 1f);
        Transform labelRoot = NoirBuild.Empty("Labels", screenRoot, Vector3.zero);
        Material text = TMP_Settings.defaultFontAsset.material;
        var pool = new Object[28];
        for (int i = 0; i < pool.Length; i++) {
            TextMeshPro t = NoirEditor.Label(labelRoot, $"Label{i + 1}", "", new Color(0.6f, 0.61f, 0.63f), text);
            t.fontSize = 0.04f;
            t.rectTransform.sizeDelta = new Vector2(0.1f, 0.02f);
            t.gameObject.SetActive(false);
            pool[i] = t;
        }
        NoShadows(mon);
        var monitor = mon.gameObject.AddComponent<ThinFilmMonitor>();
        NoirBuild.Set(monitor, ("controller", controller), ("picture", picture.GetComponent<MeshRenderer>()), ("labelRoot", labelRoot),
                      ("body", body.gameObject));
        NoirBuild.SetArray(monitor, "labels", pool);
        var so = new SerializedObject(monitor);
        so.FindProperty("screenSize").vector2Value = MonitorScreen;
        so.ApplyModifiedPropertiesWithoutUndo();
        body.gameObject.SetActive(false);
        return (monitor, screenRoot);
    }

    private static Light LightAndCamera(Scene scene, Transform box) {
        Transform target = NoirBuild.NewRoot(scene, "ViewTarget").transform;
        target.position = Centre;
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");
        var orbit = new SerializedObject(cameraObject.GetComponent<OrbitCamera>());
        orbit.FindProperty("target").objectReferenceValue = target;
        orbit.FindProperty("targetOffset").vector3Value = new Vector3(0.02f, -0.01f, 0f);
        orbit.FindProperty("yaw").floatValue = CameraYaw;
        orbit.FindProperty("pitch").floatValue = CameraPitch;
        orbit.FindProperty("distance").floatValue = CameraDistance;
        orbit.FindProperty("minDistance").floatValue = 0.04f;
        orbit.FindProperty("maxDistance").floatValue = 1.6f;
        orbit.FindProperty("minPitch").floatValue = -25f;
        orbit.FindProperty("maxPitch").floatValue = 70f;
        orbit.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = cameraObject.GetComponent<Camera>();
        cam.nearClipPlane = 0.005f;
        cam.farClipPlane = 12f;
        cam.fieldOfView = CameraFov;

        // the light box is the key light: a broad soft spot from its place onto the stand and the frames (the films'
        // colours come from their own shader, not from this light); the controller tints it with the lamp
        Light key = NoirEditor.FindInScene(scene, "KeyLight").GetComponent<Light>();
        key.type = LightType.Spot;
        key.transform.SetParent(null, true);
        key.transform.position = box.position - 0.05f * box.forward;
        key.transform.rotation = Quaternion.LookRotation((Centre - key.transform.position).normalized, Vector3.up);
        key.range = 3f;
        key.spotAngle = 70f;
        key.innerSpotAngle = 30f;
        key.intensity = 0.55f;
        key.color = Color.white;
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.7f;
        key.GetUniversalAdditionalLightData().renderingLayers = 1u;
        Transform rimLight = NoirEditor.FindInScene(scene, "Main Camera/RimLight");
        if (rimLight != null) {
            rimLight.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.05f, -1f));
            Light rim = rimLight.GetComponent<Light>();
            rim.intensity = 0.8f;
            rim.GetUniversalAdditionalLightData().renderingLayers = 0xFFFFFFFFu;
        }
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.02f, 0.02f, 0.022f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
        RenderSettings.reflectionIntensity = 0.45f;

        // no snow: dust in the light would read as droplets on the film (plan §4.8)
        foreach (string name in new[] { "Snow", "Snow (fast)" }) {
            Transform snow = NoirEditor.FindInScene(scene, name);
            if (snow != null) snow.gameObject.SetActive(false);
        }
        return key;
    }


    // ---- 2 ----

    private static bool AddHelpers(Scene scene) {
        Transform station = NoirEditor.FindInScene(scene, "Station");
        ThinFilmController controller = station != null ? station.GetComponent<ThinFilmController>() : null;
        Transform monitorObject = NoirEditor.FindInScene(scene, "Room/Monitor");
        if (controller == null || monitorObject == null) {
            Fail("Run ThinFilm → 1 Build apparatus first (the scene needs the Station with its controller and the monitor).");
            return false;
        }
        Transform old = NoirEditor.FindInScene(scene, "Helpers");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var b = new NoirBuild(Folder);
        Transform helpers = NoirBuild.NewRoot(scene, "Helpers").transform;
        Material lines = LineMaterial(b, "ThinFilmRuler", Color.white, true, true, false);
        Material text = TMP_Settings.defaultFontAsset.material;

        // Maßstab on the Newton glass: a scale through the centre, ± 30 mm
        Transform newtonRuler = ObjectFrame(helpers, "NewtonRuler");
        Mesh newtonMesh = StoreLines(b, RulerMesh(-0.03f, 0.03f, 0f, true), "NewtonRuler");
        Transform nl = NoirBuild.AddMesh(NoirBuild.Empty("Lines", newtonRuler, new Vector3(0f, 0f, -0.0003f)), newtonMesh, lines);
        NoShadows(nl);
        for (int mm = -30; mm <= 30; mm += 10) {
            if (mm == 0) continue;
            Transform holder = NoirBuild.Empty($"N{mm}", newtonRuler, new Vector3(mm * 0.001f, -0.0042f, -0.0003f));
            TextMeshPro t = NoirEditor.Label(holder, "Text", Mathf.Abs(mm).ToString(), new Color(0.55f, 0.56f, 0.58f), text);
            t.fontSize = 0.022f;
            t.rectTransform.sizeDelta = new Vector2(0.008f, 0.004f);
        }
        Transform unitN = NoirBuild.Empty("Unit", newtonRuler, new Vector3(0.0345f, 0.0032f, -0.0003f));
        TextMeshPro un = NoirEditor.Label(unitN, "Text", "mm", new Color(0.55f, 0.56f, 0.58f), text);
        un.fontSize = 0.022f;
        un.rectTransform.sizeDelta = new Vector2(0.01f, 0.004f);
        newtonRuler.gameObject.SetActive(false);

        // Maßstab on the wedge: millimetres along the lower edge, from the touching edge
        Transform wedgeRuler = ObjectFrame(helpers, "WedgeRuler");
        float L = (float)Wedge.SlideLength, W = (float)Wedge.SlideWidth;
        Mesh wedgeMesh = StoreLines(b, RulerMesh(-L / 2, -L / 2 + 0.075f, -W / 2 - 0.0012f, false), "WedgeRuler");
        Transform wl = NoirBuild.AddMesh(NoirBuild.Empty("Lines", wedgeRuler, new Vector3(0f, 0f, -0.0026f)), wedgeMesh, lines);
        NoShadows(wl);
        for (int mm = 0; mm <= 70; mm += 10) {
            Transform holder = NoirBuild.Empty($"W{mm}", wedgeRuler, new Vector3(-L / 2 + mm * 0.001f, -W / 2 - 0.0055f, -0.0026f));
            TextMeshPro t = NoirEditor.Label(holder, "Text", mm.ToString(), new Color(0.55f, 0.56f, 0.58f), text);
            t.fontSize = 0.016f;
            t.rectTransform.sizeDelta = new Vector2(0.008f, 0.004f);
        }
        Transform unitW = NoirBuild.Empty("Unit", wedgeRuler, new Vector3(-L / 2 + 0.077f, -W / 2 - 0.0055f, -0.0026f));
        TextMeshPro uw = NoirEditor.Label(unitW, "Text", "mm", new Color(0.55f, 0.56f, 0.58f), text);
        uw.fontSize = 0.016f;
        uw.rectTransform.sizeDelta = new Vector2(0.01f, 0.004f);
        wedgeRuler.gameObject.SetActive(false);

        var board = helpers.gameObject.AddComponent<ThinFilmHelpers>();
        NoirBuild.Set(board, ("controller", controller), ("monitor", monitorObject.GetComponent<ThinFilmMonitor>()),
                      ("newtonRuler", newtonRuler.gameObject), ("wedgeRuler", wedgeRuler.gameObject));

        Selection.activeGameObject = helpers.gameObject;
        Debug.Log("Thin film helpers added.");
        return true;
    }

    // a line mesh as an asset, made anew each run (NoirBuild.StoreMesh copies triangles only: a rerun would leave the
    // lines' indices and colours behind); the helpers referring to it are rebuilt in the same step
    private static Mesh StoreLines(NoirBuild b, Mesh built, string name) {
        string path = $"{b.MeshFolder}/{name}.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        built.name = name;
        AssetDatabase.CreateAsset(built, path);
        return built;
    }

    // a millimetre scale along x from x0 to x1 at height y (MeshTopology.Lines, grey in the vertex colours): a tick
    // every millimetre, longer every 5 and 10; `centred`: the ticks above and below the line, else downwards
    private static Mesh RulerMesh(float x0, float x1, float y, bool centred) {
        var v = new List<Vector3>();
        var c = new List<Color>();
        var idx = new List<int>();
        void Segment(Vector3 a, Vector3 e, float grey) {
            var col = new Color(grey, grey, grey * 1.03f, 1f);
            idx.Add(v.Count); v.Add(a); c.Add(col);
            idx.Add(v.Count); v.Add(e); c.Add(col);
        }
        Segment(new Vector3(x0, y, 0), new Vector3(x1, y, 0), 0.22f);
        int count = Mathf.RoundToInt((x1 - x0) * 1000);
        for (int i = 0; i <= count; i++) {
            float x = x0 + i * 0.001f;
            int mm = Mathf.RoundToInt((x - (centred ? 0f : x0)) * 1000);
            float len = mm % 10 == 0 ? 0.0024f : mm % 5 == 0 ? 0.0016f : 0.001f;
            float grey = mm % 10 == 0 ? 0.3f : 0.18f;
            if (centred) Segment(new Vector3(x, y - len / 2, 0), new Vector3(x, y + len / 2, 0), grey);
            else Segment(new Vector3(x, y, 0), new Vector3(x, y - len, 0), grey);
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
        Transform station = NoirEditor.FindInScene(scene, "Station");
        Transform helpers = NoirEditor.FindInScene(scene, "Helpers");
        if (station == null || helpers == null || helpers.GetComponent<ThinFilmHelpers>() == null) {
            Fail("Run ThinFilm → 2 Add helpers first.");
            return false;
        }
        Transform bridgeObject = NoirEditor.FindInScene(scene, "WebBridge");
        if (bridgeObject == null) bridgeObject = NoirBuild.NewRoot(scene, "WebBridge").transform;
        GameObject go = bridgeObject.gameObject;
        go.SetActive(true);                                                     // SendMessage only finds active objects
        foreach (MonoBehaviour other in go.GetComponents<MonoBehaviour>()) {
            if (!(other is ThinFilmBridge)) Object.DestroyImmediate(other);     // the views are re-added: their poses from the script
        }
        foreach (AudioSource source in go.GetComponents<AudioSource>()) Object.DestroyImmediate(source);
        // SimulationTime on an object of its own (SendMessage reaches every component of the WebBridge, design notes §9)
        Transform timeObject = NoirEditor.FindInScene(scene, "SimulationTime");
        if (timeObject == null) timeObject = NoirBuild.NewRoot(scene, "SimulationTime").transform;
        var simTime = NoirBuild.Ensure<SimulationTime>(timeObject.gameObject);
        var bridge = NoirBuild.Ensure<ThinFilmBridge>(go);
        var views = NoirBuild.Ensure<ThinFilmViews>(go);
        var controller = station.GetComponent<ThinFilmController>();
        Transform cameraObject = NoirEditor.FindInScene(scene, "Main Camera");

        NoirBuild.Set(views, ("orbit", cameraObject.GetComponent<OrbitCamera>()), ("cam", cameraObject.GetComponent<Camera>()),
                      ("orbitTarget", NoirEditor.FindInScene(scene, "ViewTarget")), ("controller", controller),
                      ("monitorScreen", NoirEditor.FindInScene(scene, "Room/Monitor/Body/Screen")));
        var vs = new SerializedObject(views);
        vs.FindProperty("monitorHalf").vector2Value = MonitorScreen / 2 + new Vector2(0.007f, 0.007f);
        vs.ApplyModifiedPropertiesWithoutUndo();
        NoirBuild.Set(bridge, ("controller", controller), ("helpers", helpers.GetComponent<ThinFilmHelpers>()), ("views", views),
                      ("simTime", simTime), ("cam", cameraObject.GetComponent<Camera>()));

        Selection.activeGameObject = go;
        Debug.Log("WebBridge uses ThinFilmBridge.");
        return true;
    }
}
