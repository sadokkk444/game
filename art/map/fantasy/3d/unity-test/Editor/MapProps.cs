using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Test only: low-poly trees and rocks, made in code and scattered on each land by its terrain.
// One mesh per land ("<id>-props"), so a land's props can later be hidden or tinted together.
public static class MapProps
{
    static readonly Dictionary<string, string> Terrain = new Dictionary<string, string>
    {
        {"goldfield","plains"},{"sunscar","desert"},{"ironcrag","mountains"},{"stormpeak","mountains"},{"ravenwood","forest"},
        {"amberbay","coast"},{"midvale","plains"},{"baywatch","coast"},{"pearlport","coast"},{"frosthold","snow"},
        {"icewall","snow"},{"mirefen","swamp"},{"highmeadow","plains"},{"wheatmoor","plains"},{"riverford","plains"},
        {"elderwood","forest"},{"whitefang","snow"},{"saltmere","coast"},{"shadowcrest","mountains"},{"eagles-nest","mountains"},
        {"mossglen","forest"},{"mirage","desert"},{"greystone","mountains"},{"oakhaven","forest"},{"wolfden","forest"},
        {"dustgate","desert"},{"blackmarsh","swamp"},{"redsand","desert"},{"northharbour","coast"},{"gullcliff","coast"},
    };

    enum Kind { Leafy, Pine, SnowPine, Rock, SnowRock, Sandstone, SwampTree, Bush, Peak, SnowPeak, Outcrop, DesertOutcrop, Autumn }

    // How many of each kind per land, by terrain.
    static (Kind kind, int count, float maxSlope, float clump)[] Recipe(string terrain)
    {
        switch (terrain)
        {
            case "forest":    return new[] { (Kind.Pine, 230, 0.7f, 0f), (Kind.Leafy, 45, 0.75f, 0f), (Kind.Autumn, 30, 0.75f, 0.12f), (Kind.Bush, 30, 0.75f, 0f) };
            case "plains":    return new[] { (Kind.Pine, 12, 0.85f, 0.2f), (Kind.Leafy, 12, 0.85f, 0.2f), (Kind.Autumn, 4, 0.85f, 0.15f), (Kind.Outcrop, 5, 0.6f, 0f), (Kind.Bush, 10, 0.85f, 0.15f) };
            case "coast":     return new[] { (Kind.Pine, 8, 0.85f, 0.2f), (Kind.Leafy, 8, 0.85f, 0.2f), (Kind.Outcrop, 4, 0.6f, 0f), (Kind.Bush, 8, 0.85f, 0f) };
            case "mountains": return new[] { (Kind.Peak, 6, 2f, 0f), (Kind.Rock, 40, 0.3f, 0f), (Kind.Pine, 45, 0.6f, 0.25f) };
            case "snow":      return new[] { (Kind.SnowPeak, 6, 2f, 0f), (Kind.SnowRock, 30, 0.3f, 0f), (Kind.SnowPine, 35, 0.55f, 0.25f) };
            case "swamp":     return new[] { (Kind.SwampTree, 60, 0.85f, 0.18f), (Kind.Bush, 30, 0.85f, 0f) };
            case "desert":    return new[] { (Kind.DesertOutcrop, 7, 0.6f, 0f), (Kind.Sandstone, 14, 0.5f, 0.2f) };
        }
        return new (Kind, int, float, float)[0];
    }

    public static void Build()
    {
        var map = GameObject.Find("Map");
        var old = GameObject.Find("Props");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("Props");

        var shader = Shader.Find("Map/Props");
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Map/Props.mat");
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, "Assets/Map/Props.mat"); }

        // Colliders on the land, only while placing.
        var added = new List<MeshCollider>();
        foreach (var mf in map.GetComponentsInChildren<MeshFilter>())
        {
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            added.Add(mc);
        }
        Physics.SyncTransforms();

        int total = 0, landIndex = 0;
        foreach (Transform land in map.GetComponentsInChildren<Transform>())
        {
            if (!Terrain.TryGetValue(land.name, out var terrain)) continue;
            var rng = new System.Random(31 + landIndex++);
            var b = new Bounds(land.position, Vector3.zero);
            bool first = true;
            foreach (var r in land.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }

            var mb = new MeshBuilder();
            var label = land.Find(land.name + "-label");
            var keepOut = new List<(Vector3 at, float r)>();
            if (label != null) keepOut.Add((label.position, 0.22f)); // room for the banner and the army
            total += AddVillages(mb, land, terrain, b, rng, keepOut);
            foreach (var (kind, count, maxSlope, clump) in Recipe(terrain))
            {
                int placed = 0, tries = 0;
                Vector3 centre = Vector3.zero; int left = 0;
                while (placed < count && tries++ < count * 40)
                {
                    Vector3 p;
                    if (clump > 0 && left > 0)
                    {
                        p = centre + new Vector3(Rand(rng, -clump, clump), 0, Rand(rng, -clump, clump));
                        left--;
                    }
                    else
                    {
                        p = new Vector3(Rand(rng, b.min.x, b.max.x), 0, Rand(rng, b.min.z, b.max.z));
                        if (clump > 0) { centre = p; left = 2 + rng.Next(4); }
                    }
                    if (!OnLand(land, p, kind == Kind.Peak || kind == Kind.SnowPeak ? 0.26f : 0.09f, out var hit)) continue;
                    if (1f - hit.normal.y > maxSlope * 0.5f) continue;
                    if (hit.point.y < 0.12f) continue;
                    if (Blocked(keepOut, hit.point, 0.03f)) continue;
                    AddProp(mb, kind, hit.point, rng);
                    placed++;
                }
                total += placed;
            }

            var go = new GameObject(land.name + "-props");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(land.name + "-props");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        total += Boulders(map, root, mat);
        foreach (var mc in added) Object.DestroyImmediate(mc);
        Debug.Log("MAPPROPS: " + total + " props");
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveOpenScenes();
        MapUrp.Shots();
    }

    // The point and four points around it must all be on this land, so props stay off borders and the coast.
    // Boulders at the foot of the cliffs, half in the water.
    static int Boulders(GameObject map, GameObject root, Material mat)
    {
        var rng = new System.Random(77);
        var mb = new MeshBuilder();
        int n = 0;
        foreach (var r in map.GetComponentsInChildren<MeshRenderer>())
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var mats = r.sharedMaterials;
            var tf = r.transform.localToWorldMatrix;
            var v = mesh.vertices;
            for (int sub = 0; sub < mats.Length && sub < mesh.subMeshCount; sub++)
            {
                if (mats[sub] == null || !mats[sub].name.StartsWith("Cliff")) continue;
                var tri = mesh.GetTriangles(sub);
                for (int k = 0; k < tri.Length; k += 3)
                {
                    if (rng.NextDouble() > 0.2) continue;
                    Vector3 a = tf.MultiplyPoint3x4(v[tri[k]]), b = tf.MultiplyPoint3x4(v[tri[k + 1]]), c = tf.MultiplyPoint3x4(v[tri[k + 2]]);
                    var nn = Vector3.Cross(b - a, c - a); nn.y = 0;
                    if (nn.sqrMagnitude < 1e-10f) continue;
                    nn.Normalize();
                    var mid = (a + b + c) / 3f;
                    // Unity flips glTF winding, so test which side is the sea: it is lower.
                    var at = new Vector3(mid.x, 0.07f, mid.z);
                    var outA = at + nn * 0.05f; var outB = at - nn * 0.05f;
                    var side = Physics.Raycast(outA + Vector3.up * 5, Vector3.down, 10f) ? -nn : nn;
                    at += side * Rand(rng, 0.005f, 0.05f);
                    float s = Rand(rng, 0.6f, 1.5f);
                    var col = Color.Lerp(new Color(0.42f, 0.41f, 0.39f), new Color(0.55f, 0.48f, 0.40f), (float)rng.NextDouble()) * Rand(rng, 0.8f, 1.05f);
                    mb.Blob(at, Quaternion.Euler(0, Rand(rng, 0, 360), 0), new Vector3(0.045f, 0.04f, 0.035f) * s, col, rng, 0.35f);
                    n++;
                }
            }
        }
        var go = new GameObject("Boulders");
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("Boulders");
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        return n;
    }

    // The natural map: trees and rocks at the spots art/map/fantasy/3d/props.json gives (map units),
    // dropped onto the ground; nothing in the river. No villages: the reference picture has none.
    public static void BuildFromJson()
    {
        var map = GameObject.Find("Map");
        var old = GameObject.Find("Props");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("Props");
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Map/Props.mat");
        if (mat == null) { mat = new Material(Shader.Find("Map/Props")); AssetDatabase.CreateAsset(mat, "Assets/Map/Props.mat"); }

        var added = new List<MeshCollider>();
        foreach (var mf in map.GetComponentsInChildren<MeshFilter>())
        {
            var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
        }
        Physics.SyncTransforms();

        var json = System.IO.File.ReadAllText("Assets/Map/props.json");
        // Chunks on a 4 x 3 grid, so the camera can skip the ones it doesn't see.
        var chunks = new Dictionary<int, MeshBuilder>();
        var rng = new System.Random(5);
        int total = 0;
        foreach (System.Text.RegularExpressions.Match km in System.Text.RegularExpressions.Regex.Matches(json, "\"(\\w+)\":\\[(\\[[^\"]*?\\])\\]"))
        {
            string kind = km.Groups[1].Value;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(km.Groups[2].Value, @"\[(-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\]"))
            {
                float mx = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                float my = float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                float s = float.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                var p = new Vector3((mx - 480f) / 40f, 10f, -(my - 270f) / 40f);
                if (!Physics.Raycast(p, Vector3.down, out var hit, 20f) || !hit.transform.IsChildOf(map.transform)) continue;
                int key = Mathf.Clamp((int)(mx / 240f), 0, 3) + 4 * Mathf.Clamp((int)(my / 180f), 0, 2);
                if (!chunks.TryGetValue(key, out var mb)) chunks[key] = mb = new MeshBuilder();
                Natural(mb, kind, hit.point, s, rng);
                total++;
            }
        }
        foreach (var kv in chunks)
        {
            var go = new GameObject("props-" + kv.Key);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = kv.Value.ToMesh("props-" + kv.Key);
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On;
        }
        total += CliffRocks(map, root, mat);
        total += Boulders(map, root, mat);
        foreach (var mc in added) Object.DestroyImmediate(mc);
        Debug.Log("MAPPROPS: " + total + " props");
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveOpenScenes();
        MapUrp.Shots();
    }

    // Blocks of tan rock standing along the cliffs, from the sea to the edge of the land, as in the reference.
    static int CliffRocks(GameObject map, GameObject root, Material mat)
    {
        var rng = new System.Random(41);
        var mb = new MeshBuilder();
        int n = 0;
        foreach (var r in map.GetComponentsInChildren<MeshRenderer>())
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var mats = r.sharedMaterials; var tf = r.transform.localToWorldMatrix; var v = mesh.vertices;
            for (int sub = 0; sub < mats.Length && sub < mesh.subMeshCount; sub++)
            {
                if (mats[sub] == null || !mats[sub].name.StartsWith("Cliff")) continue;
                var tri = mesh.GetTriangles(sub);
                for (int k = 0; k + 5 < tri.Length; k += 6)            // one wall piece: two triangles
                {
                    if (rng.NextDouble() > 0.5) continue;
                    Vector3 mid = Vector3.zero; float top = 0;
                    for (int q = 0; q < 6; q++) { var w = tf.MultiplyPoint3x4(v[tri[k + q]]); mid += w / 6f; top = Mathf.Max(top, w.y); }
                    if (top < 0.2f) continue;                          // the river's mouth
                    var at = new Vector3(mid.x, 0f, mid.z);
                    float h = top * Rand(rng, 0.82f, 0.98f);
                    var col = Color.Lerp(new Color(0.98f, 0.80f, 0.58f), new Color(0.80f, 0.65f, 0.48f), (float)rng.NextDouble()) * Rand(rng, 0.85f, 1.08f);
                    mb.Column(at, Rand(rng, 0, 360), Rand(rng, 0.05f, 0.095f), h, rng, col);
                    n++;
                }
            }
        }
        var go = new GameObject("CliffRocks");
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("CliffRocks");
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return n;
    }

    // Small props, to the scale of the reference picture: trees about 2 map units across.
    static void Natural(MeshBuilder mb, string kind, Vector3 at, float s, System.Random r)
    {
        var rot = Quaternion.Euler(0, Rand(r, 0, 360), 0);
        var trunk = new Color(0.36f, 0.25f, 0.16f);
        switch (kind)
        {
            case "pine":
            case "snowpine":
            {
                var green = Vary(Random3(r, new Color(0.13f, 0.32f, 0.16f), new Color(0.17f, 0.38f, 0.18f), new Color(0.11f, 0.27f, 0.15f)), r, 0.1f);
                bool sn = kind == "snowpine";
                mb.Cone(at - Vector3.up * 0.004f, rot, 0.026f * s, 0.05f * s, 6, green);
                mb.Cone(at + Vector3.up * 0.026f * s, rot, 0.019f * s, 0.045f * s, 6, sn ? new Color(0.90f, 0.93f, 0.97f) : green * 1.12f);
                break;
            }
            case "leafy":
            case "autumn":
            {
                var leaf = kind == "autumn"
                    ? Vary(Random3(r, new Color(0.86f, 0.46f, 0.14f), new Color(0.80f, 0.60f, 0.18f), new Color(0.70f, 0.30f, 0.12f)), r, 0.1f)
                    : Vary(Random3(r, new Color(0.30f, 0.52f, 0.17f), new Color(0.38f, 0.58f, 0.19f), new Color(0.24f, 0.44f, 0.15f)), r, 0.12f);
                mb.Prism(at, rot, 0.006f * s, 0.025f * s, 4, trunk);
                mb.Blob(at + Vector3.up * 0.04f * s, rot, new Vector3(0.03f, 0.028f, 0.03f) * s, leaf, r, 0.2f);
                break;
            }
            case "bush":
                mb.Blob(at + Vector3.up * 0.006f * s, rot, new Vector3(0.018f, 0.012f, 0.018f) * s, Vary(new Color(0.30f, 0.46f, 0.18f), r, 0.15f), r, 0.25f);
                break;
            case "crag":
            case "snowcrag":
            case "sandcrag":
                mb.Peak(at - Vector3.up * 0.015f * s, Rand(r, 0, 360), Rand(r, 0.05f, 0.085f) * s, Rand(r, 0.065f, 0.125f) * s, r,
                        kind == "snowcrag" ? 0.5f : 2f, kind == "sandcrag");
                break;
            case "rock":
                mb.Blob(at, rot, new Vector3(0.022f, 0.016f, 0.019f) * s, Vary(new Color(0.55f, 0.47f, 0.38f), r, 0.12f), r, 0.35f);
                break;
        }
    }

    internal static bool OnLand(Transform land, Vector3 p, float margin, out RaycastHit hit)
    {
        hit = default;
        Vector3[] offs = { Vector3.zero, new Vector3(margin, 0, 0), new Vector3(-margin, 0, 0), new Vector3(0, 0, margin), new Vector3(0, 0, -margin) };
        foreach (var o in offs)
        {
            if (!Physics.Raycast(p + o + Vector3.up * 10f, Vector3.down, out var h, 20f)) return false;
            if (!h.transform.IsChildOf(land)) return false;
            if (o == Vector3.zero) hit = h;
        }
        return true;
    }

    static bool Blocked(List<(Vector3 at, float r)> keepOut, Vector3 p, float pad)
    {
        foreach (var (at, r) in keepOut)
        {
            float dx = p.x - at.x, dz = p.z - at.z;
            if (dx * dx + dz * dz < (r + pad) * (r + pad)) return true;
        }
        return false;
    }

    // Villages: a few clusters of houses on flat ground, styled by terrain.
    static int AddVillages(MeshBuilder mb, Transform land, string terrain, Bounds b, System.Random rng, List<(Vector3 at, float r)> keepOut)
    {
        int villages;
        switch (terrain)
        {
            case "plains": villages = 3; break;
            case "coast": villages = 2; break;
            case "forest": case "desert": case "snow": case "swamp": villages = 1; break;
            case "mountains": villages = 1; break;
            default: villages = 0; break;
        }
        int houses = 0;
        for (int v = 0; v < villages; v++)
        {
            for (int tries = 0; tries < 300; tries++)
            {
                var c = new Vector3(Rand(rng, b.min.x, b.max.x), 0, Rand(rng, b.min.z, b.max.z));
                if (!OnLand(land, c, 0.2f, out var ch) || ch.normal.y < 0.93f || ch.point.y < 0.12f) continue;
                if (Blocked(keepOut, ch.point, 0.2f)) continue;
                int want = terrain == "plains" || terrain == "coast" ? 6 + rng.Next(5) : 3 + rng.Next(3);
                var placedHere = new List<(Vector3, float)>();
                for (int k = 0, tryH = 0; k < want && tryH < want * 30; tryH++)
                {
                    float ang = Rand(rng, 0, Mathf.PI * 2), rad = Rand(rng, 0, 0.24f);
                    var p = ch.point + new Vector3(Mathf.Cos(ang) * rad, 0, Mathf.Sin(ang) * rad);
                    if (!OnLand(land, p, 0.05f, out var hh) || hh.normal.y < 0.9f) continue;
                    if (Blocked(placedHere, hh.point, 0.06f) || Blocked(keepOut, hh.point, 0.02f)) continue;
                    // Houses face roughly the same way, as along a street.
                    float yaw = (v * 37 + Rand(rng, -12, 12)) + (rng.Next(2) * 90);
                    House(mb, hh.point, Quaternion.Euler(0, yaw, 0), terrain, rng);
                    placedHere.Add((hh.point, 0.05f));
                    k++; houses++;
                }
                foreach (var h in placedHere) keepOut.Add(h);
                keepOut.Add((ch.point, 0.06f));
                break;
            }
        }
        return houses;
    }

    static void House(MeshBuilder mb, Vector3 at, Quaternion rot, string terrain, System.Random r)
    {
        float s = Rand(r, 0.85f, 1.25f);
        s *= 1.7f;
        float w = 0.045f * s, d = 0.032f * s, h = 0.028f * s;
        Color wall, roof;
        bool flat = terrain == "desert";
        switch (terrain)
        {
            case "desert": wall = new Color(0.86f, 0.74f, 0.55f); roof = wall * 0.9f; break;
            case "snow": wall = new Color(0.55f, 0.40f, 0.28f); roof = new Color(0.93f, 0.95f, 0.98f); break;
            case "swamp": wall = new Color(0.45f, 0.36f, 0.25f); roof = new Color(0.52f, 0.50f, 0.30f); break;
            case "forest": case "mountains": wall = new Color(0.62f, 0.48f, 0.34f); roof = new Color(0.36f, 0.30f, 0.26f); break;
            default:
                wall = new Color(0.93f, 0.89f, 0.80f);
                roof = r.Next(3) == 0 ? new Color(0.48f, 0.36f, 0.30f) : new Color(0.74f, 0.33f, 0.22f);
                break;
        }
        wall = Vary(wall, r, 0.06f); roof = Vary(roof, r, 0.08f);
        mb.Box(at - Vector3.up * 0.02f, rot, new Vector3(w, h + 0.02f, d), wall);
        if (flat) mb.Box(at + Vector3.up * h, rot, new Vector3(w * 1.05f, 0.006f, d * 1.05f), roof);
        else mb.Gable(at + Vector3.up * h, rot, w * 1.12f, d * 1.25f, 0.026f * s, roof, wall);
    }

    internal static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

    internal static Color Vary(Color c, System.Random r, float amount)
    {
        float k = 1f + Rand(r, -amount, amount);
        return new Color(c.r * k * (1 + Rand(r, -0.04f, 0.04f)), c.g * k, c.b * k * (1 + Rand(r, -0.04f, 0.04f)));
    }

    static void AddProp(MeshBuilder mb, Kind kind, Vector3 at, System.Random r)
    {
        float yaw = Rand(r, 0, 360);
        var rot = Quaternion.Euler(0, yaw, 0);
        var trunk = new Color(0.40f, 0.27f, 0.17f);
        switch (kind)
        {
            case Kind.Leafy:
            {
                float s = Rand(r, 0.8f, 1.25f);
                var leaf = Vary(Random3(r, new Color(0.30f, 0.55f, 0.18f), new Color(0.42f, 0.62f, 0.20f), new Color(0.24f, 0.46f, 0.16f)), r, 0.12f);
                mb.Prism(at, rot, 0.014f * s, 0.07f * s, 5, trunk);
                mb.Blob(at + Vector3.up * 0.10f * s, rot, new Vector3(0.075f, 0.065f, 0.075f) * s, leaf, r, 0.18f);
                mb.Blob(at + rot * new Vector3(0.03f, 0.13f, 0.01f) * s, rot, new Vector3(0.05f, 0.045f, 0.05f) * s, Vary(leaf, r, 0.08f) * 1.08f, r, 0.2f);
                break;
            }
            case Kind.Autumn:
            {
                float s = Rand(r, 0.85f, 1.2f);
                var leaf = Vary(Random3(r, new Color(0.86f, 0.46f, 0.14f), new Color(0.82f, 0.62f, 0.18f), new Color(0.72f, 0.30f, 0.12f)), r, 0.1f);
                mb.Prism(at, rot, 0.014f * s, 0.07f * s, 5, trunk);
                mb.Blob(at + Vector3.up * 0.10f * s, rot, new Vector3(0.07f, 0.065f, 0.07f) * s, leaf, r, 0.18f);
                break;
            }
            case Kind.Peak:
            case Kind.SnowPeak:
            {
                bool snowy = kind == Kind.SnowPeak;
                float s = Rand(r, 0.8f, 1.2f);
                // A main peak and two smaller ones beside it, like a short ridge.
                mb.Peak(at, Rand(r, 0, 360), 0.30f * s, 0.55f * s, r, snowy ? 0.42f : 0.72f);
                for (int k = 0; k < 2; k++)
                {
                    var off = Quaternion.Euler(0, Rand(r, 0, 360), 0) * new Vector3(0.24f * s, 0, 0);
                    mb.Peak(at + off - Vector3.up * 0.03f, Rand(r, 0, 360), 0.18f * s, Rand(0.28f, 0.38f, r) * s, r, snowy ? 0.45f : 0.8f);
                }
                break;
            }
            case Kind.Outcrop:
            case Kind.DesertOutcrop:
            {
                int n = 3 + r.Next(3);
                for (int k = 0; k < n; k++)
                {
                    var off = Quaternion.Euler(0, Rand(r, 0, 360), 0) * new Vector3(Rand(r, 0, 0.07f), 0, 0);
                    float s = Rand(r, 0.6f, 1.2f);
                    mb.Peak(at + off - Vector3.up * 0.01f, Rand(r, 0, 360), 0.05f * s, 0.12f * s, r, 2f, kind == Kind.DesertOutcrop);
                }
                break;
            }
            case Kind.Bush:
            {
                float s = Rand(r, 0.7f, 1.1f);
                mb.Blob(at + Vector3.up * 0.02f * s, rot, new Vector3(0.045f, 0.03f, 0.045f) * s, Vary(new Color(0.33f, 0.52f, 0.20f), r, 0.15f), r, 0.2f);
                break;
            }
            case Kind.Pine:
            case Kind.SnowPine:
            {
                float s = Rand(r, 0.8f, 1.3f);
                var green = Vary(new Color(0.15f, 0.36f, 0.20f), r, 0.12f);
                mb.Prism(at, rot, 0.012f * s, 0.05f * s, 5, trunk);
                for (int k = 0; k < 3; k++)
                {
                    float y = (0.04f + k * 0.055f) * s, rad = (0.07f - k * 0.017f) * s;
                    var c = kind == Kind.SnowPine && k == 2 ? new Color(0.92f, 0.94f, 0.97f) : (kind == Kind.SnowPine ? Color.Lerp(green, Color.white, 0.25f) : green * (1 + k * 0.06f));
                    mb.Cone(at + Vector3.up * y, rot, rad, 0.09f * s, 7, c);
                }
                break;
            }
            case Kind.Rock:
            case Kind.SnowRock:
            case Kind.Sandstone:
            {
                float s = Rand(r, 0.6f, 1.6f);
                var c = kind == Kind.Sandstone ? new Color(0.72f, 0.55f, 0.38f) : (kind == Kind.SnowRock ? new Color(0.70f, 0.72f, 0.76f) : new Color(0.48f, 0.46f, 0.44f));
                mb.Blob(at, rot, new Vector3(0.05f, 0.035f, 0.04f) * s, Vary(c, r, 0.12f), r, 0.35f);
                break;
            }
            case Kind.SwampTree:
            {
                float s = Rand(r, 0.7f, 1.1f);
                mb.Prism(at, rot, 0.012f * s, 0.08f * s, 5, new Color(0.30f, 0.24f, 0.18f));
                mb.Blob(at + Vector3.up * 0.10f * s, rot, new Vector3(0.07f, 0.04f, 0.07f) * s, Vary(new Color(0.30f, 0.38f, 0.20f), r, 0.12f), r, 0.25f);
                break;
            }
        }
    }

    static float Rand(float a, float b, System.Random r) => Rand(r, a, b);

    static Color Random3(System.Random r, Color a, Color b, Color c) { int k = r.Next(3); return k == 0 ? a : k == 1 ? b : c; }

    // Flat-shaded mesh: every triangle has its own three vertices.
    internal class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Color> c = new List<Color>();

        Vector3 centre;

        // Winding and normal always face away from the shape's centre.
        void Tri(Vector3 a, Vector3 b, Vector3 d, Color col)
        {
            var nn = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(nn, (a + b + d) / 3f - centre) < 0) { var s = b; b = d; d = s; nn = -nn; }
            v.Add(a); v.Add(b); v.Add(d);
            n.Add(nn); n.Add(nn); n.Add(nn);
            c.Add(col); c.Add(col); c.Add(col);
        }

        public void Prism(Vector3 at, Quaternion rot, float radius, float height, int sides, Color col)
        {
            centre = at + Vector3.up * height * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = at + rot * new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius);
                var p1 = at + rot * new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius);
                Tri(p0, p0 + Vector3.up * height, p1, col);
                Tri(p1, p0 + Vector3.up * height, p1 + Vector3.up * height, col);
            }
        }

        // A box standing on "at" (its bottom centre).
        public void Box(Vector3 at, Quaternion rot, Vector3 size, Color col)
        {
            centre = at + Vector3.up * size.y * 0.5f;
            Vector3 P(float x, float y, float z) => at + rot * new Vector3(x * size.x * 0.5f, y * size.y, z * size.z * 0.5f);
            Vector3 a = P(-1, 0, -1), b = P(1, 0, -1), c = P(1, 0, 1), d = P(-1, 0, 1);
            Vector3 e = P(-1, 1, -1), f = P(1, 1, -1), g = P(1, 1, 1), h = P(-1, 1, 1);
            Tri(e, f, g, col); Tri(e, g, h, col);                                   // top
            Tri(a, b, f, col * 0.92f); Tri(a, f, e, col * 0.92f);                   // sides
            Tri(b, c, g, col); Tri(b, g, f, col);
            Tri(c, d, h, col * 0.92f); Tri(c, h, g, col * 0.92f);
            Tri(d, a, e, col); Tri(d, e, h, col);
        }

        // A gable roof: two slopes along the length, two triangle ends in the wall colour.
        public void Gable(Vector3 at, Quaternion rot, float length, float depth, float height, Color roof, Color wall)
        {
            centre = at;
            Vector3 P(float x, float y, float z) => at + rot * new Vector3(x * length * 0.5f, y * height, z * depth * 0.5f);
            Vector3 a = P(-1, 0, -1), b = P(1, 0, -1), c = P(1, 0, 1), d = P(-1, 0, 1), r0 = P(-1, 1, 0), r1 = P(1, 1, 0);
            Tri(a, b, r1, roof); Tri(a, r1, r0, roof);
            Tri(c, d, r0, roof * 0.85f); Tri(c, r0, r1, roof * 0.85f);
            centre = at + Vector3.up * height * 0.3f;
            Tri(d, a, r0, wall); Tri(b, c, r1, wall);
        }

        // A jagged rocky peak: a ring at the base, a narrower ring halfway, a tip. Faces above
        // snowFrac of the height are snow.
        public void Peak(Vector3 at, float yaw, float radius, float height, System.Random r, float snowFrac, bool sandy = false)
        {
            int n = 7 + r.Next(3);
            var rot = Quaternion.Euler(0, yaw, 0);
            var b0 = new Vector3[n]; var b1 = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n + Rand(r, -0.2f, 0.2f);
                float k0 = Rand(r, 0.75f, 1.15f), k1 = Rand(r, 0.35f, 0.6f);
                b0[i] = at + rot * new Vector3(Mathf.Cos(a) * radius * k0, -0.06f, Mathf.Sin(a) * radius * k0);
                b1[i] = at + rot * new Vector3(Mathf.Cos(a + 0.2f) * radius * k1, height * Rand(r, 0.4f, 0.6f), Mathf.Sin(a + 0.2f) * radius * k1);
            }
            var tip = at + rot * new Vector3(Rand(r, -0.15f, 0.15f) * radius, height, Rand(r, -0.15f, 0.15f) * radius);
            centre = at + Vector3.up * height * 0.3f;
            Color rock = sandy ? new Color(0.72f, 0.52f, 0.34f) : new Color(0.50f, 0.41f, 0.31f);
            Color grey = sandy ? new Color(0.80f, 0.62f, 0.42f) : new Color(0.46f, 0.45f, 0.43f);
            Color snow = new Color(0.91f, 0.93f, 0.97f);
            Color Face(Vector3 p, Vector3 q, Vector3 s)
            {
                float y = ((p.y + q.y + s.y) / 3f - at.y) / height;
                var baseCol = Color.Lerp(rock, grey, Rand(r, 0f, 1f)) * Rand(r, 0.85f, 1.1f);
                return y > snowFrac ? snow * Rand(r, 0.93f, 1.02f) : baseCol;
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Tri(b0[i], b1[i], b0[j], Face(b0[i], b1[i], b0[j]));
                Tri(b0[j], b1[i], b1[j], Face(b0[j], b1[i], b1[j]));
                Tri(b1[i], tip, b1[j], Face(b1[i], tip, b1[j]));
            }
        }

        // A rough block of rock: wide at the foot, stepped in above, with a flat, tilted top. Darker and wet at the bottom.
        public void Column(Vector3 at, float yaw, float radius, float height, System.Random r, Color col)
        {
            int n = 5 + r.Next(3);
            float[] ys = { 0f, height * Rand(r, 0.35f, 0.6f), height };
            float[] rs = { 1.1f, 1.0f, 0.82f };
            var ring = new Vector3[3, n];
            for (int i = 0; i < n; i++)
            {
                float a = yaw * Mathf.Deg2Rad + (i + Rand(r, -0.25f, 0.25f)) * Mathf.PI * 2 / n, k = Rand(r, 0.8f, 1.15f);
                for (int l = 0; l < 3; l++)
                    ring[l, i] = at + new Vector3(Mathf.Cos(a) * radius * k * rs[l], ys[l] - (l == 2 ? Rand(r, 0f, 0.025f) : 0f), Mathf.Sin(a) * radius * k * rs[l]);
            }
            var tip = at + Vector3.up * (height + 0.004f);
            centre = at + Vector3.up * height * 0.5f;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; float f = Rand(r, 0.86f, 1.1f);
                Tri(ring[0, i], ring[1, i], ring[0, j], col * 0.62f * f); Tri(ring[0, j], ring[1, i], ring[1, j], col * 0.70f * f);
                Tri(ring[1, i], ring[2, i], ring[1, j], col * 0.95f * f); Tri(ring[1, j], ring[2, i], ring[2, j], col * f);
                Tri(ring[2, i], tip, ring[2, j], col * 0.66f);          // the sun hits the tops straight on
            }
        }

        public void Cone(Vector3 at, Quaternion rot, float radius, float height, int sides, Color col)
        {
            var top = at + Vector3.up * height;
            centre = at + Vector3.up * height * 0.3f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = at + rot * new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius);
                var p1 = at + rot * new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius);
                Tri(p0, top, p1, col);
                Tri(p1, at, p0, col * 0.6f);
            }
        }

        // A lumpy ball: an icosahedron with its points pushed in and out.
        public void Blob(Vector3 at, Quaternion rot, Vector3 size, Color col, System.Random r, float lump)
        {
            centre = at;
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new List<Vector3> {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[i].normalized * (1f + ((float)r.NextDouble() - 0.5f) * 2f * lump);
                p[i] = at + rot * Vector3.Scale(q, size);
            }
            for (int i = 0; i < f.Length; i += 3)
            {
                // Faces lower down are a little darker, like a painted shadow.
                float yMid = (p[f[i]].y + p[f[i + 1]].y + p[f[i + 2]].y) / 3f - at.y;
                float k = Mathf.Lerp(0.8f, 1.08f, Mathf.InverseLerp(-size.y, size.y, yMid));
                Tri(p[f[i]], p[f[i + 2]], p[f[i + 1]], col * k);
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c);
            var idx = new int[v.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
