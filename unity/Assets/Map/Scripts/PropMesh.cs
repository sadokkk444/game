// Yusf's low-poly trees and rocks (#106, #138), moved from his test scripts (art/map/fantasy/3d/unity-test):
// flat-shaded shapes with vertex colours, drawn by the Map/Props shader. Each kind in props.json has its shape.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Map
{
    /// <summary>A flat-shaded mesh: every triangle has its own three vertices.</summary>
    public sealed class PropMesh
    {
        private readonly List<Vector3> v = new();
        private readonly List<Vector3> n = new();
        private readonly List<Color> c = new();
        private Vector3 centre;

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
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>One tree or rock of a kind of props.json, standing at <paramref name="at"/>.</summary>
        public void Natural(string kind, Vector3 at, float s, System.Random r)
        {
            var rot = Quaternion.Euler(0, Rand(r, 0, 360), 0);
            var trunk = new Color(0.36f, 0.25f, 0.16f);
            switch (kind)
            {
                case "pine":
                case "snowpine":
                {
                    var green = Vary(Random3(r, new Color(0.13f, 0.32f, 0.16f), new Color(0.17f, 0.38f, 0.18f), new Color(0.11f, 0.27f, 0.15f)), r, 0.1f);
                    var snowy = kind == "snowpine";
                    Cone(at - Vector3.up * 0.004f, rot, 0.026f * s, 0.05f * s, 6, green);
                    Cone(at + Vector3.up * 0.026f * s, rot, 0.019f * s, 0.045f * s, 6, snowy ? new Color(0.90f, 0.93f, 0.97f) : green * 1.12f);
                    break;
                }
                case "leafy":
                case "autumn":
                {
                    var leaf = kind == "autumn"
                        ? Vary(Random3(r, new Color(0.86f, 0.46f, 0.14f), new Color(0.80f, 0.60f, 0.18f), new Color(0.70f, 0.30f, 0.12f)), r, 0.1f)
                        : Vary(Random3(r, new Color(0.30f, 0.52f, 0.17f), new Color(0.38f, 0.58f, 0.19f), new Color(0.24f, 0.44f, 0.15f)), r, 0.12f);
                    Prism(at, rot, 0.006f * s, 0.025f * s, 4, trunk);
                    Blob(at + Vector3.up * 0.04f * s, rot, new Vector3(0.03f, 0.028f, 0.03f) * s, leaf, r, 0.2f);
                    break;
                }
                case "bush":
                    Blob(at + Vector3.up * 0.006f * s, rot, new Vector3(0.018f, 0.012f, 0.018f) * s, Vary(new Color(0.30f, 0.46f, 0.18f), r, 0.15f), r, 0.25f);
                    break;
                case "crag":
                case "snowcrag":
                case "sandcrag":
                    Peak(at - Vector3.up * 0.015f * s, Rand(r, 0, 360), Rand(r, 0.035f, 0.06f) * s, Rand(r, 0.07f, 0.14f) * s, r,
                         kind == "snowcrag" ? 0.5f : 2f, kind == "sandcrag");
                    break;
                case "rock":
                    Blob(at, rot, new Vector3(0.022f, 0.016f, 0.019f) * s, Vary(new Color(0.55f, 0.47f, 0.38f), r, 0.12f), r, 0.35f);
                    break;
            }
        }

        // Winding and normal always face away from the shape's centre. The colours here are picked as on screen
        // (sRGB); Unity turns colour properties into linear values for a linear project but leaves vertex colours
        // as they are, so this does it: without it the trees and rocks come out lighter and greyer than chosen.
        private void Tri(Vector3 a, Vector3 b, Vector3 d, Color col)
        {
            var nn = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(nn, (a + b + d) / 3f - centre) < 0) { (b, d) = (d, b); nn = -nn; }
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) col = col.linear;
            v.Add(a); v.Add(b); v.Add(d);
            n.Add(nn); n.Add(nn); n.Add(nn);
            c.Add(col); c.Add(col); c.Add(col);
        }

        public void Prism(Vector3 at, Quaternion rot, float radius, float height, int sides, Color col)
        {
            centre = at + Vector3.up * height * 0.5f;
            for (var i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = at + rot * new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius);
                var p1 = at + rot * new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius);
                Tri(p0, p0 + Vector3.up * height, p1, col);
                Tri(p1, p0 + Vector3.up * height, p1 + Vector3.up * height, col);
            }
        }

        public void Cone(Vector3 at, Quaternion rot, float radius, float height, int sides, Color col)
        {
            var top = at + Vector3.up * height;
            centre = at + Vector3.up * height * 0.3f;
            for (var i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = at + rot * new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius);
                var p1 = at + rot * new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius);
                Tri(p0, top, p1, col);
                Tri(p1, at, p0, col * 0.6f);
            }
        }

        /// <summary>A lumpy ball: an icosahedron with its points pushed in and out.</summary>
        public void Blob(Vector3 at, Quaternion rot, Vector3 size, Color col, System.Random r, float lump)
        {
            centre = at;
            var t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new List<Vector3>
            {
                new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
                new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
                new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
            };
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (var i = 0; i < p.Count; i++)
            {
                var q = p[i].normalized * (1f + ((float)r.NextDouble() - 0.5f) * 2f * lump);
                p[i] = at + rot * Vector3.Scale(q, size);
            }
            for (var i = 0; i < f.Length; i += 3)
            {
                // Faces lower down are a little darker, like a painted shadow.
                var yMid = (p[f[i]].y + p[f[i + 1]].y + p[f[i + 2]].y) / 3f - at.y;
                var k = Mathf.Lerp(0.8f, 1.08f, Mathf.InverseLerp(-size.y, size.y, yMid));
                Tri(p[f[i]], p[f[i + 2]], p[f[i + 1]], col * k);
            }
        }

        /// <summary>A jagged rocky peak: a ring at the base, a narrower ring halfway, a tip. Faces above
        /// <paramref name="snowFrac"/> of the height are snow.</summary>
        public void Peak(Vector3 at, float yaw, float radius, float height, System.Random r, float snowFrac, bool sandy = false)
        {
            var count = 7 + r.Next(3);
            var rot = Quaternion.Euler(0, yaw, 0);
            var b0 = new Vector3[count];
            var b1 = new Vector3[count];
            for (var i = 0; i < count; i++)
            {
                var a = i * Mathf.PI * 2 / count + Rand(r, -0.2f, 0.2f);
                float k0 = Rand(r, 0.75f, 1.15f), k1 = Rand(r, 0.35f, 0.6f);
                b0[i] = at + rot * new Vector3(Mathf.Cos(a) * radius * k0, -0.06f, Mathf.Sin(a) * radius * k0);
                b1[i] = at + rot * new Vector3(Mathf.Cos(a + 0.2f) * radius * k1, height * Rand(r, 0.4f, 0.6f), Mathf.Sin(a + 0.2f) * radius * k1);
            }
            var tip = at + rot * new Vector3(Rand(r, -0.15f, 0.15f) * radius, height, Rand(r, -0.15f, 0.15f) * radius);
            centre = at + Vector3.up * height * 0.3f;
            var rock = sandy ? new Color(0.72f, 0.52f, 0.34f) : new Color(0.50f, 0.41f, 0.31f);
            var grey = sandy ? new Color(0.80f, 0.62f, 0.42f) : new Color(0.46f, 0.45f, 0.43f);
            var snow = new Color(0.91f, 0.93f, 0.97f);
            Color Face(Vector3 p, Vector3 q, Vector3 s)
            {
                var y = ((p.y + q.y + s.y) / 3f - at.y) / height;
                var baseCol = Color.Lerp(rock, grey, Rand(r, 0f, 1f)) * Rand(r, 0.85f, 1.1f);
                return y > snowFrac ? snow * Rand(r, 0.93f, 1.02f) : baseCol;
            }
            for (var i = 0; i < count; i++)
            {
                var j = (i + 1) % count;
                Tri(b0[i], b1[i], b0[j], Face(b0[i], b1[i], b0[j]));
                Tri(b0[j], b1[i], b1[j], Face(b0[j], b1[i], b1[j]));
                Tri(b1[i], tip, b1[j], Face(b1[i], tip, b1[j]));
            }
        }

        public static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        private static Color Vary(Color col, System.Random r, float amount)
        {
            var k = 1f + Rand(r, -amount, amount);
            return new Color(col.r * k * (1 + Rand(r, -0.04f, 0.04f)), col.g * k, col.b * k * (1 + Rand(r, -0.04f, 0.04f)));
        }

        private static Color Random3(System.Random r, Color a, Color b, Color d)
        {
            var k = r.Next(3);
            return k == 0 ? a : k == 1 ? b : d;
        }
    }
}
