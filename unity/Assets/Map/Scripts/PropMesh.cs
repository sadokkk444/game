// Yusf's trees and rocks (#106, #138, his #139), moved from his test scripts (art/map/fantasy/3d/unity-test/Editor/
// MapProps.cs): natural shapes made in code, with vertex colours, drawn by the Map/Props shader. Firs with ragged
// skirts of branches, broad-leaved trees of uneven clumps, and stones cut by random flat planes. The vertex colour's
// alpha tells the shader what it is: 1 leaves, 0.5 trunk or snow, 0 rock.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Map
{
    /// <summary>A mesh of separate triangles, each with its own vertices.</summary>
    public sealed partial class PropMesh
    {
        private readonly List<Vector3> v = new();
        private readonly List<Vector3> n = new();
        // The shader needs RGB and a three-state alpha flag. Pack them into four bytes per vertex.
        private readonly List<Color32> c = new();
        private readonly bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

        public int VertexCount => v.Count;

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            var index = new int[v.Count];
            for (var i = 0; i < index.Length; i++) index[i] = i;
            mesh.SetTriangles(index, 0);
            // Render-only generated chunks never need a CPU mesh copy on the phone.
            if (Application.isPlaying) mesh.UploadMeshData(true);
            return mesh;
        }

        // ------------------------------------------------------------ the kinds of props.json

        /// <summary>One tree or rock of a kind of props.json, standing at <paramref name="at"/>. Small, to the scale of
        /// the reference picture: trees about 2 map units across.</summary>
        public void Natural(string kind, Vector3 at, float s, System.Random r)
        {
            var yaw = Rand(r, 0, 360);
            var lean = Quaternion.Euler(Rand(r, -5, 5), yaw, Rand(r, -5, 5));
            var trunk = new Color(0.20f, 0.13f, 0.08f, 0.5f);
            switch (kind)
            {
                case "pine":
                case "snowpine":
                    Fir(at, lean, 0.035f * s * Rand(r, 0.85f, 1.15f), 0.113f * s * Rand(r, 0.85f, 1.2f), Vary(Random3(r, new Color(0.10f, 0.285f, 0.135f), new Color(0.195f, 0.355f, 0.102f), new Color(0.075f, 0.22f, 0.128f)), r, 0.15f), trunk, kind == "snowpine" ? 0.55f : 0f, r);
                    break;
                case "leafy":
                    Broadleaf(at, lean, 0.044f * s, Vary(Random3(r, new Color(0.23f, 0.37f, 0.065f), new Color(0.32f, 0.42f, 0.085f), new Color(0.17f, 0.30f, 0.06f)), r, 0.15f), trunk, r);
                    break;
                case "autumn":
                    Broadleaf(at, lean, 0.040f * s, Vary(Random3(r, new Color(0.66f, 0.285f, 0.046f), new Color(0.62f, 0.414f, 0.045f), new Color(0.47f, 0.137f, 0.039f)), r, 0.15f), trunk, r);
                    break;
                case "bush":
                    Clump(at + Vector3.up * 0.004f * s, lean, new Vector3(0.018f, 0.014f, 0.017f) * s, Vary(Random3(r, new Color(0.20f, 0.27f, 0.08f), new Color(0.29f, 0.30f, 0.11f), new Color(0.14f, 0.20f, 0.06f)), r, 0.2f), r);
                    break;
                case "crag":
                case "snowcrag":
                case "sandcrag":
                {
                    // Two or three slabs broken from one another, leaning the same way.
                    var slabs = s > 0.9f ? 3 : 2;
                    var col = StoneColour(r, kind == "sandcrag");
                    for (var k = 0; k < slabs; k++)
                    {
                        var z = s * (k == 0 ? 1f : Rand(r, 0.45f, 0.8f));
                        var off = k == 0 ? Vector3.zero : Quaternion.Euler(0, Rand(r, 0, 360), 0) * new Vector3(0.036f * s, 0, 0);
                        Stone(at + off + Vector3.up * 0.012f * z, Quaternion.Euler(Rand(r, -14, 14), yaw + Rand(r, -30, 30), Rand(r, -14, 14)),
                              new Vector3(Rand(r, 0.034f, 0.050f), Rand(r, 0.062f, 0.107f), Rand(r, 0.026f, 0.040f)) * z, col * Rand(r, 0.85f, 1.12f), r, kind == "snowcrag" ? 1f : 0f);
                    }
                    break;
                }
                case "rock":
                    Stone(at, Quaternion.Euler(Rand(r, -20, 20), yaw, Rand(r, -20, 20)), new Vector3(0.019f, 0.013f, 0.015f) * s, StoneColour(r, false), r, 0f);
                    break;
            }
        }

        public static Color StoneColour(System.Random r, bool sandy)
        {
            var c = sandy ? Random3(r, new Color(0.66f, 0.46f, 0.29f), new Color(0.70f, 0.53f, 0.36f), new Color(0.58f, 0.39f, 0.25f))
                          : Random3(r, new Color(0.60f, 0.49f, 0.37f), new Color(0.54f, 0.49f, 0.43f), new Color(0.48f, 0.37f, 0.28f));
            c = Vary(c, r, 0.12f);
            c.a = 0;
            return c;
        }

        public static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        private static Color Vary(Color c, System.Random r, float amount)
        {
            var k = 1f + Rand(r, -amount, amount);
            return new Color(c.r * k * (1 + Rand(r, -0.06f, 0.06f)), c.g * k, c.b * k * (1 + Rand(r, -0.06f, 0.06f)), c.a);
        }

        private static Color Random3(System.Random r, Color a, Color b, Color c)
        {
            var k = r.Next(3);
            return k == 0 ? a : k == 1 ? b : c;
        }

        private static Color Tone(Color col, float k) => new(col.r * k, col.g * k, col.b * k, col.a);

        // ------------------------------------------------------------ triangles

        // The colours here are picked as on screen (sRGB). Unity turns colour properties into linear values for a
        // linear project but leaves vertex colours as they are, so this does it (the alpha is a flag, kept as is):
        // without it the trees and rocks come out lighter and greyer than Yusf chose.
        private void Point(Vector3 p, Vector3 normal, Color col)
        {
            if (linear) col = col.linear;
            v.Add(p);
            n.Add(normal);
            c.Add(col);
        }

        // Wound so that the face points the way of "outward", with its own normals.
        private void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 na, Vector3 nb, Vector3 nd, Color ca, Color cb, Color cd, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), outward) < 0) { Point(a, na, ca); Point(d, nd, cd); Point(b, nb, cb); }
            else { Point(a, na, ca); Point(b, nb, cb); Point(d, nd, cd); }
        }

        private void Trunk(Vector3 at, Quaternion rot, float radius, float height, Color col)
        {
            for (var i = 0; i < 3; i++)
            {
                var d0 = rot * Quaternion.Euler(0, i * 120, 0) * Vector3.forward;
                var d1 = rot * Quaternion.Euler(0, i * 120 + 120, 0) * Vector3.forward;
                var up = rot * Vector3.up * height;
                Tri(at + d0 * radius, at + up, at + d1 * radius, d0, (d0 + d1).normalized, d1, col, col, col, d0 + d1);
            }
        }

        // ------------------------------------------------------------ shapes

        // Each branch used to construct a seeded Random three times for the same
        // two values. Cache the finite seed range once, preserving the exact silhouettes.
        private static readonly Vector2[] BranchSamples = MakeBranchSamples();

        private static Vector2[] MakeBranchSamples()
        {
            // Seeds combine a yaw in hundredths of a degree, a tier and a point.
            var samples = new Vector2[36001 + 3 * 977 + 6 * 31];
            for (int i = 0; i < samples.Length; i++)
            {
                var rng = new System.Random(i);
                samples[i] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            }
            return samples;
        }

        /// <summary>A fir: ragged skirts of drooping branches, one above the other, dark inside and lighter at the tips.</summary>
        public void Fir(Vector3 at, Quaternion rot, float radius, float height, Color col, Color trunk, float snow, System.Random r)
        {
            at -= Vector3.up * 0.003f;
            col.a = 1;
            Trunk(at, rot, radius * 0.14f, height * 0.4f, trunk);
            const int tiers = 4, points = 7;
            var snowColour = new Color(0.86f, 0.90f, 0.96f, 1);
            for (var t = 0; t < tiers; t++)
            {
                float k = t / (float)tiers, wide = radius * Mathf.Pow(1 - k, 0.85f) * Rand(r, 0.85f, 1.12f);
                var top = at + rot * Vector3.up * height * Mathf.Min(1f, 0.40f + k * 0.82f);
                float low = height * (0.13f + k * 0.72f), turn = Rand(r, 0, 360);
                Vector3 Tip(int i, bool outer)
                {
                    var sample = BranchSamples[i * 31 + t * 977 + (int)(turn * 100)];
                    var reach = outer ? Mathf.Lerp(0.78f, 1.22f, sample.x) : Mathf.Lerp(0.42f, 0.62f, sample.x);
                    return at + rot * (Quaternion.Euler(0, turn + (i + (outer ? 0 : 0.5f)) * 360f / points, 0) * new Vector3(wide * reach, low + (outer ? -0.035f : 0.02f) * height * Mathf.Lerp(0.4f, 1.4f, sample.y), 0));
                }
                var white = snow * (0.6f + 0.4f * k);
                Color tip = Color.Lerp(Tone(col, 1.02f + 0.68f * k), snowColour, white), inside = Tone(col, 0.56f + 0.36f * k), crown = Color.Lerp(Tone(col, 0.81f + 0.9f * k), snowColour, white);
                for (var i = 0; i < points; i++)
                {
                    Vector3 a = Tip(i, true), m = Tip(i, false), b = Tip((i + 1) % points, true);
                    var o = (a + b) * 0.5f - (at + rot * Vector3.up * low);
                    var nn = (o.normalized + Vector3.up * 0.86f).normalized;
                    Vector3 na = ((a - top).normalized * 0.4f + nn).normalized, nb = ((b - top).normalized * 0.4f + nn).normalized;
                    Tri(a, top, m, na, nn, nn, tip, crown, inside, nn);
                    Tri(m, top, b, nn, nn, nb, inside, crown, tip, nn);
                }
            }
        }

        /// <summary>A broad-leaved tree: several uneven clumps of leaves round a trunk, no two alike.</summary>
        public void Broadleaf(Vector3 at, Quaternion rot, float size, Color col, Color trunk, System.Random r)
        {
            Trunk(at - Vector3.up * 0.003f, rot, size * 0.13f, size * 1.1f, trunk);
            var clumps = 3 + r.Next(2);
            for (var k = 0; k < clumps; k++)
            {
                var s = size * (k == 0 ? Rand(r, 0.62f, 0.78f) : Rand(r, 0.36f, 0.60f));
                var off = k == 0 ? new Vector3(0, size * 1.10f, 0)
                    : Quaternion.Euler(0, k * 360f / (clumps - 1) + Rand(r, -40, 40), 0) * new Vector3(size * Rand(r, 0.35f, 0.62f), size * Rand(r, 0.70f, 1.35f), 0);
                Clump(at + rot * off, rot, new Vector3(s, s * Rand(r, 0.72f, 0.95f), s * Rand(r, 0.8f, 1.1f)), Tone(col, Rand(r, 0.82f, 1.15f)), r);
            }
        }

        // Fan-shaped blades with dark roots. The wind is pinned at the base by the alpha flag.
        public void Tuft(Vector3 at, float size, System.Random rng)
        {
            var tip = Color.Lerp(new Color(0.33f, 0.49f, 0.074f), new Color(0.74f, 0.67f, 0.18f), (float)rng.NextDouble());
            var root = new Color(0.13f, 0.19f, 0.045f, 0.5f);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 2.4f + Rand(rng, -0.26f, 0.26f);
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var basePoint = at + (direction * 0.21f - Vector3.up * 0.19f) * size;
                var edge = Vector3.Cross(Vector3.up, direction) * (size * 0.155f);
                var end = at + (Vector3.up * Rand(rng, 0.45f, 1.25f) + direction * Rand(rng, 0.28f, 0.86f)) * size;
                var normal = (Vector3.up - direction * 0.74f).normalized;
                Tri(basePoint - edge, end, basePoint + edge, normal, Vector3.up, normal, root, tip, root, normal);
            }
        }

        private static readonly Vector3[] Ico;
        private static readonly int[] IcoFaces;
        private static readonly Vector3[] Fine;
        private static readonly int[] FineFaces;

        static PropMesh()
        {
            var t = (1f + Mathf.Sqrt(5f)) / 2f;
            Ico = new[] { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
                          new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (var i = 0; i < Ico.Length; i++) Ico[i].Normalize();
            IcoFaces = new[] { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var pts = new List<Vector3>(Ico);
            var faces = new List<int>();
            var mids = new Dictionary<(int, int), int>();
            int Mid(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (!mids.TryGetValue(key, out var m)) { m = pts.Count; pts.Add((pts[a] + pts[b]).normalized); mids[key] = m; }
                return m;
            }
            for (var i = 0; i < IcoFaces.Length; i += 3)
            {
                int a = IcoFaces[i], b = IcoFaces[i + 1], d = IcoFaces[i + 2], ab = Mid(a, b), bd = Mid(b, d), da = Mid(d, a);
                faces.AddRange(new[] { a, ab, da, b, bd, ab, d, da, bd, ab, bd, da });
            }
            Fine = pts.ToArray();
            FineFaces = faces.ToArray();
        }

        /// <summary>A clump of leaves: uneven, dark underneath; the shader adds the leaves.</summary>
        public void Clump(Vector3 at, Quaternion rot, Vector3 size, Color col, System.Random r)
        {
            col.a = 1;
            var p = new Vector3[Ico.Length];
            var nn = new Vector3[Ico.Length];
            var cc = new Color[Ico.Length];
            for (var i = 0; i < p.Length; i++)
            {
                var k = Rand(r, 0.72f, 1.25f);
                p[i] = at + rot * Vector3.Scale(Ico[i] * k, size);
                nn[i] = rot * Ico[i];
                cc[i] = Tone(col, Mathf.Lerp(0.38f, 1.25f, Mathf.InverseLerp(-0.9f, 0.9f, nn[i].y)) * Mathf.Lerp(0.85f, 1.1f, Mathf.InverseLerp(0.72f, 1.25f, k)));
            }
            for (var i = 0; i < IcoFaces.Length; i += 3)
            {
                int a = IcoFaces[i], b = IcoFaces[i + 1], d = IcoFaces[i + 2];
                Tri(p[a], p[b], p[d], nn[a], nn[b], nn[d], cc[a], cc[b], cc[d], nn[a] + nn[b] + nn[d]);
            }
        }

        /// <summary>A stone as it breaks: a lump cut by random flat planes, so it has faces, edges and corners,
        /// never a ball or a cone.</summary>
        public void Stone(Vector3 at, Quaternion rot, Vector3 size, Color col, System.Random r, float snow)
        {
            var cuts = 9 + r.Next(5);
            var dir = new Vector3[cuts];
            var far = new float[cuts];
            for (var i = 0; i < cuts; i++)
            {
                float z = Rand(r, -1f, 1f), a = Rand(r, 0, Mathf.PI * 2), q = Mathf.Sqrt(1 - z * z);
                dir[i] = new Vector3(q * Mathf.Cos(a), z, q * Mathf.Sin(a));
                far[i] = Rand(r, 0.55f, 0.95f);
            }
            var p = new Vector3[Fine.Length];
            for (var i = 0; i < p.Length; i++)
            {
                var reach = 1.25f;
                for (var k = 0; k < cuts; k++) { var d = Vector3.Dot(Fine[i], dir[k]); if (d > 0.05f) reach = Mathf.Min(reach, far[k] / d); }
                p[i] = at + rot * Vector3.Scale(Fine[i] * reach, size);
            }
            for (var i = 0; i < FineFaces.Length; i += 3)
            {
                Vector3 a = p[FineFaces[i]], b = p[FineFaces[i + 1]], d = p[FineFaces[i + 2]];
                var mid = (a + b + d) / 3f;
                var nn = Vector3.Cross(b - a, d - a);
                if (nn.sqrMagnitude < 1e-16f) continue;
                nn.Normalize();
                if (Vector3.Dot(nn, mid - at) < 0) nn = -nn;
                if (nn.y < -0.55f) continue;   // never seen from above
                var up = Mathf.InverseLerp(-size.y, size.y, mid.y - at.y);
                var k2 = Tone(col, Mathf.Lerp(0.51f, 1.18f, up));
                if (snow > 0 && nn.y > 0.45f) k2 = new Color(0.88f, 0.91f, 0.96f, 0.5f);
                Tri(a, b, d, nn, nn, nn, k2, k2, k2, nn);
            }
        }
    }
}
