using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


// The pieces a scene setup builds an apparatus from: parts from primitives and the smooth cylinder, generated meshes
// (tubes, tubes along a path, rings, belts, extruded outlines for gears and cams, helices), and the materials the
// Stirling-Motor tuned (glass, unlit, additive with vertex colours, the blurred flywheel). Taken from
// StirlingSceneSetup when the Verbrennungsmotor needed them too (2026-11-29; the Stirling's setup keeps its own copy).
// One instance per simulation: generated assets go into its folder (<folder>/Meshes, Materials, Textures).
public class NoirBuild {
    public readonly string Folder;
    public string MaterialFolder => Folder + "/Materials";
    public string MeshFolder => Folder + "/Meshes";
    public string TextureFolder => Folder + "/Textures";
    public readonly Mesh Cylinder;                                              // the shared smooth cylinder (radius 0.5, y −1 … 1)

    public NoirBuild(string folder) {
        Folder = folder;
        foreach (string sub in new[] { "Materials", "Meshes", "Textures" }) {
            if (!AssetDatabase.IsValidFolder($"{Folder}/{sub}")) AssetDatabase.CreateFolder(Folder, sub);
        }
        Cylinder = NoirEditor.SmoothCylinder();
    }


    // ---- parts ----

    public static GameObject NewRoot(Scene scene, string name) {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    public static Transform Empty(string name, Transform parent, Vector3 localPosition) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go.transform;
    }

    public static Transform Primitive(PrimitiveType type, string name, Transform parent, Material material) {
        GameObject go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());                   // no physics engine involved
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go.transform;
    }

    // smooth cylinder along local y from y0 to y1, its axis through (x, z) = (0, 0) of the parent
    public Transform CylinderY(string name, Transform parent, float diameter, float y0, float y1, Material material) {
        Transform t = Primitive(PrimitiveType.Cylinder, name, parent, material);
        t.GetComponent<MeshFilter>().sharedMesh = Cylinder;
        t.localPosition = new Vector3(0f, (y0 + y1) / 2, 0f);
        t.localScale = new Vector3(diameter, (y1 - y0) / 2, diameter);
        return t;
    }

    // smooth cylinder along y at (x, z)
    public Transform CylinderY(string name, Transform parent, float diameter, float y0, float y1, Vector2 xz, Material material) {
        Transform t = CylinderY(name, parent, diameter, y0, y1, material);
        t.localPosition += new Vector3(xz.x, 0f, xz.y);
        return t;
    }

    // smooth cylinder along local z from z0 to z1, its axis through (x, y)
    public Transform CylinderZ(string name, Transform parent, float diameter, float z0, float z1, Vector2 axis, Material material) {
        Transform t = Primitive(PrimitiveType.Cylinder, name, parent, material);
        t.GetComponent<MeshFilter>().sharedMesh = Cylinder;
        t.localRotation = Quaternion.Euler(90f, 0f, 0f);
        t.localPosition = new Vector3(axis.x, axis.y, (z0 + z1) / 2);
        t.localScale = new Vector3(diameter, (z1 - z0) / 2, diameter);
        return t;
    }

    // smooth cylinder along local x from x0 to x1, its axis through (y, z)
    public Transform CylinderX(string name, Transform parent, float diameter, float x0, float x1, Vector2 yz, Material material) {
        Transform t = Primitive(PrimitiveType.Cylinder, name, parent, material);
        t.GetComponent<MeshFilter>().sharedMesh = Cylinder;
        t.localRotation = Quaternion.Euler(0f, 0f, 90f);
        t.localPosition = new Vector3((x0 + x1) / 2, yz.x, yz.y);
        t.localScale = new Vector3(diameter, (x1 - x0) / 2, diameter);
        return t;
    }

    public static Transform Box(string name, Transform parent, Vector3 centre, Vector3 size, Material material) {
        Transform t = Primitive(PrimitiveType.Cube, name, parent, material);
        t.localPosition = centre;
        t.localScale = size;
        return t;
    }

    public static Transform AddMesh(Transform t, Mesh mesh, Material material) {
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        return t;
    }

    public static T Ensure<T>(GameObject go) where T : Component {
        T c = go.GetComponent<T>();
        if (c == null) c = go.AddComponent<T>();
        return c;
    }

    public static void Set(Object component, params (string name, Object value)[] references) {
        var so = new SerializedObject(component);
        foreach ((string name, Object value) in references) {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { Debug.LogError($"NoirBuild: no field {name} on {component.GetType().Name}"); continue; }
            p.objectReferenceValue = value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetFloats(Object component, params (string name, float value)[] values) {
        var so = new SerializedObject(component);
        foreach ((string name, float value) in values) {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { Debug.LogError($"NoirBuild: no field {name} on {component.GetType().Name}"); continue; }
            p.floatValue = value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetArray(Object component, string property, Object[] items) {
        var so = new SerializedObject(component);
        SerializedProperty p = so.FindProperty(property);
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }


    // ---- meshes ----

    // a tube along y: outer wall (normals out), inner wall (normals in), and flat annular ends if `ends`; `sweep` < 2π
    // gives a part of it, from the +x axis towards +z (the open sides are not closed)
    public static Mesh Tube(float rInner, float rOuter, float y0, float y1, int segments, bool ends, float sweep = 2 * Mathf.PI) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        void Wall(float r, bool outward) {
            int start = v.Count;
            for (int i = 0; i <= segments; i++) {
                float a = sweep * i / segments;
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
                float a = sweep * i / segments;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(radial * rInner + Vector3.up * y);
                v.Add(radial * rOuter + Vector3.up * y);
                n.Add(up ? Vector3.up : Vector3.down);
                n.Add(up ? Vector3.up : Vector3.down);
                uv.Add(new Vector2((float)i / segments, 0f));
                uv.Add(new Vector2((float)i / segments, 1f));
            }
            for (int i = 0; i < segments; i++) {
                int b = start + 2 * i;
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
        return Finish("Tube", v, n, uv, tri);
    }

    // a flat ring in the x-y plane, both faces `thickness` apart; UV u from inner (0) to outer (1)
    public static Mesh Annulus(float rInner, float rOuter, float thickness, int segments) {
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
        return Finish("Annulus", v, n, uv, tri);
    }

    // a closed outline in the x-y plane (star-shaped about the origin: gears, cams), extruded along z from z0 to z1
    public static Mesh Prism(List<Vector2> outline, float z0, float z1) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        int count = outline.Count;
        // the faces: fans from the centre
        foreach ((float z, bool front) in new[] { (z0, true), (z1, false) }) {
            int centre = v.Count;
            v.Add(new Vector3(0f, 0f, z));
            n.Add(front ? Vector3.back : Vector3.forward);
            for (int i = 0; i < count; i++) {
                v.Add(new Vector3(outline[i].x, outline[i].y, z));
                n.Add(front ? Vector3.back : Vector3.forward);
            }
            for (int i = 0; i < count; i++) {
                int a = centre + 1 + i, b = centre + 1 + (i + 1) % count;
                if (front) tri.AddRange(new[] { centre, b, a }); else tri.AddRange(new[] { centre, a, b });
            }
        }
        // the side: a quad per edge with its own normal (sharp tooth flanks)
        for (int i = 0; i < count; i++) {
            Vector2 p = outline[i], q = outline[(i + 1) % count];
            Vector2 e = q - p;
            var normal = new Vector3(e.y, -e.x, 0f).normalized;
            if (Vector2.Dot(new Vector2(normal.x, normal.y), (p + q) / 2) < 0) normal = -normal;
            int s = v.Count;
            v.AddRange(new[] { new Vector3(p.x, p.y, z0), new Vector3(q.x, q.y, z0), new Vector3(q.x, q.y, z1), new Vector3(p.x, p.y, z1) });
            for (int k = 0; k < 4; k++) n.Add(normal);
            // wind outwards: in Unity Cross(p1 − p0, p2 − p0) points out of the visible side (as in Tube's walls)
            Vector3 cross = Vector3.Cross(v[s + 1] - v[s], v[s + 2] - v[s]);
            if (Vector3.Dot(cross, normal) > 0) tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            else tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        }
        return Finish("Prism", v, n, null, tri);
    }

    // a spur gear's outline: `teeth` trapezoid teeth on a pitch radius
    public static List<Vector2> GearOutline(int teeth, float pitchRadius, float phaseDeg = 0f) {
        float module = 2 * pitchRadius / teeth;
        float rOut = pitchRadius + module, rRoot = pitchRadius - 1.25f * module;
        var points = new List<Vector2>();
        float pitch = 2 * Mathf.PI / teeth, phase = phaseDeg * Mathf.Deg2Rad;
        for (int i = 0; i < teeth; i++) {
            float a = phase + i * pitch;
            foreach ((float share, float r) in new[] { (0f, rRoot), (0.2f, rRoot), (0.32f, rOut), (0.58f, rOut), (0.7f, rRoot) }) {
                float b = a + share * pitch;
                points.Add(new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r);
            }
        }
        return points;
    }

    // a round tube along a path (wire, cable, hose), rotation-minimising frames
    public static Mesh TubeAlong(List<Vector3> path, float radius, int sides) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        Vector3 tangent = (path[1] - path[0]).normalized;
        Vector3 normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        for (int k = 0; k < path.Count; k++) {
            Vector3 next = k < path.Count - 1 ? path[k + 1] - path[k] : path[k] - path[k - 1];
            Vector3 t = k == 0 ? next.normalized : (next.normalized + (path[k] - path[k - 1]).normalized).normalized;
            normal = Vector3.ProjectOnPlane(normal, t).normalized;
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
        return Finish("TubeAlong", v, n, null, tri);
    }

    // a helix along y from 0 to 1 (a spring: scaled in y at run time)
    public static List<Vector3> Helix(float radius, float turns, int perTurn) {
        var path = new List<Vector3>();
        int steps = Mathf.RoundToInt(turns * perTurn);
        for (int i = 0; i <= steps; i++) {
            float s = (float)i / steps, a = 2 * Mathf.PI * turns * s;
            path.Add(new Vector3(radius * Mathf.Cos(a), s, radius * Mathf.Sin(a)));
        }
        return path;
    }

    public static List<Vector3> Join(params List<Vector3>[] parts) {
        var path = new List<Vector3>();
        foreach (List<Vector3> part in parts) {
            foreach (Vector3 p in part) {
                if (path.Count == 0 || (p - path[path.Count - 1]).sqrMagnitude > 1e-10f) path.Add(p);
            }
        }
        return path;
    }

    public static List<Vector3> Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int n) {
        var points = new List<Vector3>(n + 1);
        for (int i = 0; i <= n; i++) {
            float t = (float)i / n, u = 1 - t;
            points.Add(u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3);
        }
        return points;
    }

    // a flat belt round two pulleys in the plane z: the convex hull of the two circles, extruded
    public static Mesh Belt(Vector2 c1, float r1, Vector2 c2, float r2, float z, float width, float thickness) {
        var points = new List<Vector2>();
        for (int i = 0; i < 180; i++) {
            float a = 2 * Mathf.PI * i / 180;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            points.Add(c1 + d * r1);
            points.Add(c2 + d * r2);
        }
        List<Vector2> hull = ConvexHull(points);
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var tri = new List<int>();
        int count = hull.Count;
        Vector2 centre = 0.5f * (c1 + c2);
        for (int i = 0; i < count; i++) {
            var p = new Vector3(hull[i].x, hull[i].y, z);
            Vector3 next = new Vector3(hull[(i + 1) % count].x, hull[(i + 1) % count].y, z);
            Vector3 prev = new Vector3(hull[(i + count - 1) % count].x, hull[(i + count - 1) % count].y, z);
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
                tri.AddRange(new[] { a + s, b + s1, b + s, a + s, a + s1, b + s1 });
            }
        }
        return Finish("Belt", v, n, null, tri);
    }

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

    private static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri) {
        var mesh = new Mesh { name = name };
        if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        if (uv != null) mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // a generated mesh as an asset (the scene refers to it); an existing asset is overwritten in place, so references stay
    public Mesh StoreMesh(Mesh built, string name) {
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

    public Material LoadOrCreate(string name, string shader) {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) {
            mat = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find(shader);
        return mat;
    }

    // URP/Unlit opaque; `bothFaces` for flat marks seen from either side
    public Material Unlit(string name, Color color, bool bothFaces) {
        Material mat = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Cull", bothFaces ? (float)CullMode.Off : (float)CullMode.Back);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // glass and water (the Stirling-Motor's): URP/Lit, transparent, premultiplied so that the specular and the
    // reflections keep their strength while the faint base colour is scaled by alpha
    public Material Transparent(string name, Color color, float smoothness, bool keepSpecular) {
        Material mat = LoadOrCreate(name, "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Surface", 1f);
        // _Blend stays Alpha (0) also with keepSpecular: preserved specular is Alpha plus _BlendModePreserveSpecular, and
        // URP's material validation (whenever the editor revalidates the asset) turns _ALPHAPREMULTIPLY_ON off for
        // Premultiply (1) while keeping Src = One, so the glass's grey was added unweighted: a bright veil over the Galton
        // board (2026-12-06)
        mat.SetFloat("_Blend", 0f);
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

    // alpha-blended with vertex colours (Newtons Eimer's flakes and dye, which must darken a light liquid as well as
    // lighten it): as VertexAdditive, but over the scene by the vertex colour's alpha (URP's Alpha mode, no
    // premultiply keyword for the validation to strip)
    public Material VertexAlpha(string name, Color color, Texture2D texture) {
        Material mat = VertexAdditive(name, color, texture);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // additive with vertex colours (phosphor, motes, flames, arrows): a copy of the Kreisel's trail material (URP
    // Particles/Unlit), additive, both faces, no depth write; `color` may be HDR (above 1: it blooms)
    public Material VertexAdditive(string name, Color color, Texture2D texture) {
        string path = $"{MaterialFolder}/{name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null) {
            AssetDatabase.CopyAsset($"{NoirEditor.SharedMaterialFolder}/TrailWhite.mat", path);
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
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

    // the blurred flywheel: URP/Lit, alpha-blended, cast iron's colour; alpha from the radial cover texture
    public Material BlurMaterial(string name, Texture2D cover) {
        Material mat = Transparent(name, new Color32(105, 107, 113, 255), 0.45f, false);
        mat.SetFloat("_Metallic", 0.55f);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.SetTexture("_BaseMap", cover);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public Texture2D StoreTexture(string name, int w, int h, System.Func<int, int, Color> pixel, TextureWrapMode wrap) {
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

    // a soft round dot (motes, flames)
    public Texture2D DotTexture(string name) => StoreTexture(name, 32, 32, (x, y) => {
        float dx = (x + 0.5f) / 16f - 1f, dy = (y + 0.5f) / 16f - 1f;
        float a = Mathf.Exp(-4f * (dx * dx + dy * dy)) * Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
        return new Color(1f, 1f, 1f, a);
    }, TextureWrapMode.Clamp);

    // the smeared spokes' cover along the radius (u: inner 0 → outer 1): spokes × width / circumference
    public Texture2D SpokeCoverTexture(string name, int spokes, float spokeWidth, float rInner, float rOuter) =>
        StoreTexture(name, 256, 4, (x, y) => {
            float r = Mathf.Lerp(rInner, rOuter, x / 255f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(spokes * spokeWidth / (2 * Mathf.PI * r)));
        }, TextureWrapMode.Clamp);
}
