using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Test only: trees and rocks, made in code and placed at the spots in props.json.
public static class MapProps
{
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
            var v = mesh.vertices; var normals = mesh.normals;
            for (int sub = 0; sub < mats.Length && sub < mesh.subMeshCount; sub++)
            {
                if (mats[sub] == null || !mats[sub].name.StartsWith("Cliff")) continue;
                var tri = mesh.GetTriangles(sub);
                for (int k = 0; k < tri.Length; k += 3)
                {
                    Vector3 a = tf.MultiplyPoint3x4(v[tri[k]]), b = tf.MultiplyPoint3x4(v[tri[k + 1]]), c = tf.MultiplyPoint3x4(v[tri[k + 2]]);
                    if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 0.01f || rng.NextDouble() > 0.17) continue;   // the lowest row of the face
                    var side = tf.MultiplyVector(normals[tri[k]]); side.y = 0; side.Normalize();
                    int many = 1 + rng.Next(3);
                    for (int q = 0; q < many; q++)
                    {
                        float s = Mathf.Pow(Rand(rng, 0.45f, 1.15f), 2f) * 1.25f;
                        var at = new Vector3(a.x, 0.07f, a.z) + side * (Rand(rng, 0f, 0.07f) + 0.05f * q) + new Vector3(Rand(rng, -0.04f, 0.04f), 0, Rand(rng, -0.04f, 0.04f));
                        mb.Stone(at, Quaternion.Euler(Rand(rng, -20, 20), Rand(rng, 0, 360), Rand(rng, -20, 20)), new Vector3(0.05f, 0.042f, 0.042f) * s, StoneColour(rng, false) * 0.62f, rng, 0);
                    }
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
        total += Boulders(map, root, mat);
        foreach (var mc in added) Object.DestroyImmediate(mc);
        Debug.Log("MAPPROPS: " + total + " props");
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveOpenScenes();
        MapUrp.Shots();
    }

    // Small props, to the scale of the reference picture: trees about 2 map units across.
    static void Natural(MeshBuilder mb, string kind, Vector3 at, float s, System.Random r)
    {
        float yaw = Rand(r, 0, 360);
        var lean = Quaternion.Euler(Rand(r, -5, 5), yaw, Rand(r, -5, 5));
        var trunk = new Color(0.20f, 0.13f, 0.08f, 0.5f);
        switch (kind)
        {
            case "pine":
            case "snowpine":
                mb.Fir(at, lean, 0.024f * s * Rand(r, 0.85f, 1.15f), 0.078f * s * Rand(r, 0.85f, 1.2f), Vary(Random3(r, new Color(0.13f, 0.27f, 0.065f), new Color(0.20f, 0.34f, 0.075f), new Color(0.09f, 0.215f, 0.070f)), r, 0.15f), trunk, kind == "snowpine" ? 0.55f : 0f, r);
                break;
            case "leafy":
                mb.Broadleaf(at, lean, 0.030f * s, Vary(Random3(r, new Color(0.23f, 0.37f, 0.065f), new Color(0.32f, 0.42f, 0.085f), new Color(0.17f, 0.30f, 0.06f)), r, 0.15f), trunk, r);
                break;
            case "autumn":
                mb.Broadleaf(at, lean, 0.028f * s, Vary(Random3(r, new Color(0.42f, 0.19f, 0.06f), new Color(0.44f, 0.30f, 0.09f), new Color(0.31f, 0.13f, 0.055f)), r, 0.15f), trunk, r);
                break;
            case "bush":
                mb.Clump(at + Vector3.up * 0.004f * s, lean, new Vector3(0.013f, 0.009f, 0.012f) * s, Vary(Random3(r, new Color(0.20f, 0.27f, 0.08f), new Color(0.29f, 0.30f, 0.11f), new Color(0.14f, 0.20f, 0.06f)), r, 0.2f), r);
                break;
            case "crag":
            case "snowcrag":
            case "sandcrag":
            {
                // Two or three slabs broken from one another, leaning the same way.
                int slabs = s > 0.9f ? 3 : 2; var col = StoneColour(r, kind == "sandcrag");
                for (int k = 0; k < slabs; k++)
                {
                    float z = s * (k == 0 ? 1f : Rand(r, 0.45f, 0.8f));
                    var off = k == 0 ? Vector3.zero : Quaternion.Euler(0, Rand(r, 0, 360), 0) * new Vector3(0.036f * s, 0, 0);
                    mb.Stone(at + off + Vector3.up * 0.012f * z, Quaternion.Euler(Rand(r, -14, 14), yaw + Rand(r, -30, 30), Rand(r, -14, 14)),
                             new Vector3(Rand(r, 0.034f, 0.050f), Rand(r, 0.050f, 0.085f), Rand(r, 0.026f, 0.040f)) * z, col * Rand(r, 0.85f, 1.12f), r, kind == "snowcrag" ? 1f : 0f);
                }
                break;
            }
            case "rock":
                mb.Stone(at, Quaternion.Euler(Rand(r, -20, 20), yaw, Rand(r, -20, 20)), new Vector3(0.019f, 0.013f, 0.015f) * s, StoneColour(r, false), r, 0f);
                break;
        }
    }

    static Color StoneColour(System.Random r, bool sandy)
    {
        var c = sandy ? Random3(r, new Color(0.66f, 0.46f, 0.29f), new Color(0.70f, 0.53f, 0.36f), new Color(0.58f, 0.39f, 0.25f))
                      : Random3(r, new Color(0.60f, 0.49f, 0.37f), new Color(0.54f, 0.49f, 0.43f), new Color(0.48f, 0.37f, 0.28f));
        c = Vary(c, r, 0.12f); c.a = 0; return c;
    }

    internal static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

    internal static Color Vary(Color c, System.Random r, float amount)
    {
        float k = 1f + Rand(r, -amount, amount);
        return new Color(c.r * k * (1 + Rand(r, -0.06f, 0.06f)), c.g * k, c.b * k * (1 + Rand(r, -0.06f, 0.06f)), c.a);
    }

    static Color Random3(System.Random r, Color a, Color b, Color c) { int k = r.Next(3); return k == 0 ? a : k == 1 ? b : c; }

    internal class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Color> c = new List<Color>();

        static Color Tone(Color col, float k) => new Color(col.r * k, col.g * k, col.b * k, col.a);

        void Point(Vector3 p, Vector3 normal, Color col) { v.Add(p); n.Add(normal); c.Add(col); }

        // Wound so that the face points the way of "outward", with its own normals.
        void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 na, Vector3 nb, Vector3 nd, Color ca, Color cb, Color cd, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), outward) < 0) { Point(a, na, ca); Point(d, nd, cd); Point(b, nb, cb); }
            else { Point(a, na, ca); Point(b, nb, cb); Point(d, nd, cd); }
        }

        void Trunk(Vector3 at, Quaternion rot, float radius, float height, Color col)
        {
            for (int i = 0; i < 3; i++)
            {
                var d0 = rot * Quaternion.Euler(0, i * 120, 0) * Vector3.forward; var d1 = rot * Quaternion.Euler(0, i * 120 + 120, 0) * Vector3.forward;
                var up = rot * Vector3.up * height;
                Tri(at + d0 * radius, at + up, at + d1 * radius, d0, (d0 + d1).normalized, d1, col, col, col, d0 + d1);
            }
        }

        // A fir: ragged skirts of drooping branches, one above the other, dark inside and lighter at the tips.
        public void Fir(Vector3 at, Quaternion rot, float radius, float height, Color col, Color trunk, float snow, System.Random r)
        {
            at -= Vector3.up * 0.003f; col.a = 1;
            Trunk(at, rot, radius * 0.14f, height * 0.4f, trunk);
            const int tiers = 4, points = 7;
            for (int t = 0; t < tiers; t++)
            {
                float k = t / (float)tiers, wide = radius * Mathf.Pow(1 - k, 0.85f) * Rand(r, 0.85f, 1.12f);
                var top = at + rot * Vector3.up * height * Mathf.Min(1f, 0.40f + k * 0.82f);
                float low = height * (0.13f + k * 0.72f), turn = Rand(r, 0, 360);
                Vector3 Tip(int i, bool outer)
                {
                    var rng = new System.Random(i * 31 + t * 977 + (int)(turn * 100));
                    float reach = outer ? Rand(rng, 0.78f, 1.22f) : Rand(rng, 0.42f, 0.62f);
                    return at + rot * (Quaternion.Euler(0, turn + (i + (outer ? 0 : 0.5f)) * 360f / points, 0) * new Vector3(wide * reach, low + (outer ? -0.035f : 0.02f) * height * Rand(rng, 0.4f, 1.4f), 0));
                }
                float white = snow * (0.6f + 0.4f * k);
                Color tip = Color.Lerp(Tone(col, 1.35f), new Color(0.86f, 0.90f, 0.96f, 1), white), inside = Tone(col, 0.42f), crown = Color.Lerp(Tone(col, 0.95f), new Color(0.86f, 0.90f, 0.96f, 1), white);
                for (int i = 0; i < points; i++)
                {
                    Vector3 a = Tip(i, true), m = Tip(i, false), b = Tip((i + 1) % points, true);
                    var o = (a + b) * 0.5f - (at + rot * Vector3.up * low); var nn = (o.normalized + Vector3.up * 0.55f).normalized;
                    Vector3 na = ((a - top).normalized * 0.4f + nn).normalized, nb = ((b - top).normalized * 0.4f + nn).normalized;
                    Tri(a, top, m, na, nn, nn, tip, crown, inside, nn); Tri(m, top, b, nn, nn, nb, inside, crown, tip, nn);
                }
            }
        }

        // A broad-leaved tree: several uneven clumps of leaves round a trunk, no two alike.
        public void Broadleaf(Vector3 at, Quaternion rot, float size, Color col, Color trunk, System.Random r)
        {
            Trunk(at - Vector3.up * 0.003f, rot, size * 0.13f, size * 1.1f, trunk);
            int clumps = 3 + r.Next(2);
            for (int k = 0; k < clumps; k++)
            {
                float s = size * (k == 0 ? Rand(r, 0.62f, 0.78f) : Rand(r, 0.36f, 0.60f));
                var off = k == 0 ? new Vector3(0, size * 1.10f, 0) : Quaternion.Euler(0, k * 360f / (clumps - 1) + Rand(r, -40, 40), 0) * new Vector3(size * Rand(r, 0.35f, 0.62f), size * Rand(r, 0.70f, 1.35f), 0);
                Clump(at + rot * off, rot, new Vector3(s, s * Rand(r, 0.72f, 0.95f), s * Rand(r, 0.8f, 1.1f)), Tone(col, Rand(r, 0.82f, 1.15f)), r);
            }
        }

        static readonly Vector3[] Ico; static readonly int[] IcoFaces; static readonly Vector3[] Fine; static readonly int[] FineFaces;
        static MeshBuilder()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            Ico = new[] { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
                          new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < Ico.Length; i++) Ico[i].Normalize();
            IcoFaces = new[] { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var pts = new List<Vector3>(Ico); var faces = new List<int>(); var mids = new Dictionary<(int, int), int>();
            int Mid(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (!mids.TryGetValue(key, out int m)) { m = pts.Count; pts.Add((pts[a] + pts[b]).normalized); mids[key] = m; }
                return m;
            }
            for (int i = 0; i < IcoFaces.Length; i += 3)
            {
                int a = IcoFaces[i], b = IcoFaces[i + 1], d = IcoFaces[i + 2], ab = Mid(a, b), bd = Mid(b, d), da = Mid(d, a);
                faces.AddRange(new[] { a, ab, da, b, bd, ab, d, da, bd, ab, bd, da });
            }
            Fine = pts.ToArray(); FineFaces = faces.ToArray();
        }

        // A clump of leaves: uneven, dark underneath; the shader adds the leaves.
        public void Clump(Vector3 at, Quaternion rot, Vector3 size, Color col, System.Random r)
        {
            col.a = 1;
            var p = new Vector3[Ico.Length]; var nn = new Vector3[Ico.Length]; var cc = new Color[Ico.Length];
            for (int i = 0; i < p.Length; i++)
            {
                float k = Rand(r, 0.72f, 1.25f);
                p[i] = at + rot * Vector3.Scale(Ico[i] * k, size);
                nn[i] = rot * Ico[i];
                cc[i] = Tone(col, Mathf.Lerp(0.38f, 1.25f, Mathf.InverseLerp(-0.9f, 0.9f, nn[i].y)) * Mathf.Lerp(0.85f, 1.1f, Mathf.InverseLerp(0.72f, 1.25f, k)));
            }
            for (int i = 0; i < IcoFaces.Length; i += 3)
            {
                int a = IcoFaces[i], b = IcoFaces[i + 1], d = IcoFaces[i + 2];
                Tri(p[a], p[b], p[d], nn[a], nn[b], nn[d], cc[a], cc[b], cc[d], nn[a] + nn[b] + nn[d]);
            }
        }

        // A stone as it breaks: a lump cut by random flat planes, so it has faces, edges and corners, never a ball or a cone.
        public void Stone(Vector3 at, Quaternion rot, Vector3 size, Color col, System.Random r, float snow)
        {
            int cuts = 9 + r.Next(5);
            var dir = new Vector3[cuts]; var far = new float[cuts];
            for (int i = 0; i < cuts; i++)
            {
                float z = Rand(r, -1f, 1f), a = Rand(r, 0, Mathf.PI * 2), q = Mathf.Sqrt(1 - z * z);
                dir[i] = new Vector3(q * Mathf.Cos(a), z, q * Mathf.Sin(a)); far[i] = Rand(r, 0.55f, 0.95f);
            }
            var p = new Vector3[Fine.Length];
            for (int i = 0; i < p.Length; i++)
            {
                float reach = 1.25f;
                for (int k = 0; k < cuts; k++) { float d = Vector3.Dot(Fine[i], dir[k]); if (d > 0.05f) reach = Mathf.Min(reach, far[k] / d); }
                p[i] = at + rot * Vector3.Scale(Fine[i] * reach, size);
            }
            for (int i = 0; i < FineFaces.Length; i += 3)
            {
                Vector3 a = p[FineFaces[i]], b = p[FineFaces[i + 1]], d = p[FineFaces[i + 2]];
                var mid = (a + b + d) / 3f;
                var nn = Vector3.Cross(b - a, d - a); if (nn.sqrMagnitude < 1e-16f) continue;
                nn.Normalize(); if (Vector3.Dot(nn, mid - at) < 0) nn = -nn;
                if (nn.y < -0.55f) continue;                                                  // never seen from above
                float up = Mathf.InverseLerp(-size.y, size.y, mid.y - at.y);
                var k2 = Tone(col, Mathf.Lerp(0.62f, 1.10f, up));
                if (snow > 0 && nn.y > 0.45f) k2 = new Color(0.88f, 0.91f, 0.96f, 0.5f);
                Tri(a, b, d, nn, nn, nn, k2, k2, k2, nn);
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
            Debug.Log("MAPPROPS: " + name + " " + v.Count / 3 + " triangles");
            return m;
        }
    }
}
