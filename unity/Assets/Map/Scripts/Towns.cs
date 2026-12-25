// The towns, the armies and the heroes that stand on the lands once they are shared out. Each is one picture of a detailed 3D model,
// painted once from the game camera's angle, like the trees (art/map/fantasy/3d/towns). Where they stand was found ahead
// (Editor/MapBake.cs): dry, level ground on the land itself. The trees there make room only while the town is shown, so the split
// and the lands of the other players keep all their trees.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Map
{
    /// <summary>One picture in Data/towns.png, in metres from the foot, as the game camera sees it.</summary>
    public struct TownPicture
    {
        public string Kind;
        public Rect Uv, Box;
        public Vector2 Half;                 // half the ground a town covers, west to east and south to north; an army and a hero have none
    }

    /// <summary>The place of a town on a land, and which way from it its army stands.</summary>
    public struct TownSite
    {
        public string Kind;                  // which town: Data/towns.json
        public Vector2 At;                   // world x and z
        public Vector2 Half;                 // half the ground it covers, in map units
        public float Gate;                   // to the army, in radians: 0 is east, -pi/2 south
    }

    /// <summary>What a land shows once the lands are shared out.</summary>
    public readonly struct LandLife : IEquatable<LandLife>
    {
        public readonly Color Colour;        // its owner's
        public readonly bool Capital;
        public readonly int Army;            // 0 none, 1 small, 2 medium, 3 large
        public readonly string Hero;         // who stands before the army, or null

        public LandLife(Color colour, bool capital, int army, string hero = null) => (Colour, Capital, Army, Hero) = (colour, capital, Mathf.Clamp(army, 0, 3), hero);
        public bool Equals(LandLife o) => Colour == o.Colour && Capital == o.Capital && Army == o.Army && Hero == o.Hero;
        public override bool Equals(object o) => o is LandLife other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Colour, Capital, Army, Hero);
    }

    public static class Towns
    {
        public const float Metre = 0.08f / 1.9f;                    // a man is 1.9 metres high, and half a pine
        public const float Walls = 0.88f;                           // the ground of a town without the fields around it
        public static readonly string[] Armies = { "few", "some", "many" };
        /// <summary>Half the ground an army takes, small, medium and large.</summary>
        public static readonly Vector2[] Room = { new Vector2(4.8f, 4.2f) * Metre, new Vector2(7.8f, 5.6f) * Metre, new Vector2(11f, 7f) * Metre };
        private const float Roofs = 0.21f, Towers = 0.32f, Banners = 0.13f;   // how high they reach on the screen

        /// <summary>Where the middle of an army (1 small, 2 medium, 3 large) stands: just outside the town, on the side of its gate.</summary>
        public static Vector2 Army(in TownSite site, int army)
        {
            var all = site.Half * Walls + Room[Mathf.Clamp(army, 1, 3) - 1];
            float c = Mathf.Cos(site.Gate), s = Mathf.Sin(site.Gate);
            return site.At + new Vector2(c, s) * (1.02f / Mathf.Sqrt(c * c / (all.x * all.x) + s * s / (all.y * all.y)));
        }

        /// <summary>Where the hero stands: before the front row.</summary>
        public static Vector2 Hero(in TownSite site, int army) => Army(site, army) - new Vector2(1.5f * Metre, army == 0 ? 0 : Room[army - 1].y + 0.6f * Metre);

        /// <summary>How far inside the ground cleared for a town and its army a point is, in map units; outside it is below 0. The edge is
        /// uneven, as the edge of a wood is.</summary>
        public static float Inside(in TownSite site, float x, float z)
        {
            var army = Army(site, 3);
            return Mathf.Max(Inside(site.At, site.Half * 0.95f, x, z), Inside(army + new Vector2(1f, -1.6f) * Metre, Room[2] * 1.22f, x, z));
        }

        private static float Inside(Vector2 middle, Vector2 half, float x, float z)
        {
            float ox = x - middle.x, oz = z - middle.y + 0.03f, dx = ox / half.x, dz = oz / half.y, far = Mathf.Sqrt(dx * dx + dz * dz);
            if (far < 0.4f) return 0.5f * Mathf.Min(half.x, half.y);
            if (far > 3f) return -1;
            var a = Mathf.Atan2(dz, dx);
            var edge = Mathf.Sqrt(1 + 0.16f * Mathf.Sin(3 * a + 9 * middle.x) + 0.12f * Mathf.Sin(7 * a + 9 * middle.y));
            return (edge - far) / far * Mathf.Sqrt(ox * ox + oz * oz);
        }

        /// <summary>What must be in the picture to see a town and its largest army whole, on the camera's axes. <paramref name="on"/>: a place
        /// on the ground; an army may stand much lower than its town.</summary>
        public static Rect Seen(in TownSite site, bool capital, Func<Vector2, Vector3> on)
        {
            var (town, men) = (SeenLands.Flat(on(site.At)), SeenLands.Flat(on(Army(site, 3))));
            float deep = SeenLands.Up.z;
            var box = Rect.MinMaxRect(town.x - site.Half.x, town.y - site.Half.y * deep, town.x + site.Half.x, town.y + site.Half.y * deep + (capital ? Towers : Roofs));
            return Rect.MinMaxRect(Mathf.Min(box.xMin, men.x - Room[2].x), Mathf.Min(box.yMin, men.y - (Room[2].y + 1.2f * Metre) * deep),
                Mathf.Max(box.xMax, men.x + Room[2].x), Mathf.Max(box.yMax, men.y + Room[2].y * deep + Banners));
        }

        /// <summary>How much of the largest army is seen before the houses of its own town (0 to 1): where the ground rises steeply beside the
        /// town, the army looks as if it stood on the roofs.</summary>
        public static float OnRoofs(in TownSite site, Func<Vector2, Vector3> on)
        {
            Vector2 town = SeenLands.Flat(on(site.At)), men = Army(site, 3);
            var many = 0;
            for (var k = 0; k < Points; k++)
            {
                var off = SeenLands.Flat(on(Point(k, men, Room[2]))) - town;
                if (new Vector2(off.x / site.Half.x, off.y / (site.Half.y * SeenLands.Up.z)).magnitude < Walls) many++;
            }
            return (float)many / Points;
        }

        /// <summary>How much of a town, or of its largest army, stands behind a hill (0 to 1). Their pictures are drawn over everything, so
        /// there they would hang over the top of it.</summary>
        public static float Behind(in TownSite site, Func<Vector2, Vector3> on)
        {
            const float step = 0.04f, furthest = 3f, above = 0.02f;   // towards the camera; no hill reaches further
            var most = 0;
            foreach (var (middle, half) in new[] { (site.At, site.Half * Walls), (Army(site, 3), Room[2]) })
            {
                var many = 0;
                for (var k = 0; k < Points; k++)
                {
                    var foot = on(Point(k, middle, half));
                    for (var far = step; far < furthest; far += step)
                    {
                        var p = foot - SeenLands.Forward * far;
                        if (on(new Vector2(p.x, p.z)).y < p.y + above) continue;
                        many++;
                        break;
                    }
                }
                most = Mathf.Max(most, many);
            }
            return (float)most / Points;
        }

        // Points spread over an oval of ground.
        private const int Points = 24;
        private static Vector2 Point(int k, Vector2 middle, Vector2 half) => middle + new Vector2(Mathf.Cos(k * Mathf.PI / 4) * half.x, Mathf.Sin(k * Mathf.PI / 4) * half.y) * (0.35f + 0.3f * (k / 8));

        /// <summary>Where a town's name goes, on the camera's axes: under the town, and beside an army that stands there.</summary>
        public static Vector2 Sign(in TownSite site, int army, Func<Vector2, Vector3> on)
        {
            const float half = 0.24f, line = 0.05f;             // of a long name, on the usual view
            var at = SeenLands.Flat(on(site.At)) - new Vector2(0, site.Half.y * SeenLands.Up.z + line);
            if (army == 0) return at;
            var men = SeenLands.Flat(on(Army(site, army)));
            var room = Room[army - 1];
            if (Mathf.Abs(men.x - at.x) > room.x + half || men.y + room.y * SeenLands.Up.z + Banners < at.y - line) return at;
            return new Vector2(men.x + (Mathf.Cos(site.Gate) > 0.05f ? -1 : 1) * (room.x + half), at.y);
        }

        /// <summary>Where the number of an army goes, on the camera's axes: on the ground before it.</summary>
        public static Vector2 Number(in TownSite site, int army, Func<Vector2, Vector3> on) =>
            SeenLands.Flat(on(Army(site, army))) - new Vector2(0, (Room[Mathf.Clamp(army, 1, 3) - 1].y + 1.6f * Metre) * SeenLands.Up.z);
    }

    /// <summary>The ground cleared for the towns that are shown, as a small picture over the whole map (_MapClear). Red: 0.5 on the edge
    /// of the clearing, more inside, for the trees. Green: the same, and where the shade of those trees used to fall, for the ground.</summary>
    public sealed class Clearings
    {
        public const int Width = 480, Depth = 270;                  // 0.05 map units each
        private const float Cell = 24f / Width, Slope = 2f;         // a quarter of a unit outside the edge it is 0
        private const float Shade = 0.18f;                          // the longest shadow of a tree
        private readonly byte[] pixels = new byte[Width * Depth * 2];

        public byte[] Draw(IEnumerable<TownSite> sites, Vector2 toSun)
        {
            Array.Clear(pixels, 0, pixels.Length);
            toSun = toSun.normalized;
            foreach (var site in sites)
            {
                var army = Towns.Army(site, 3);
                const float round = 0.62f;                          // around the middles of the army and the town: their room, its uneven edge and the shade
                var low = Vector2.Min(site.At - site.Half, army - Towns.Room[2]) - Vector2.one * round;
                var high = Vector2.Max(site.At + site.Half, army + Towns.Room[2]) + Vector2.one * round;
                int x0 = Mathf.Max(0, (int)((low.x + 12f) / Cell)), x1 = Mathf.Min(Width - 1, (int)((high.x + 12f) / Cell));
                int y0 = Mathf.Max(0, (int)((low.y + 6.75f) / Cell)), y1 = Mathf.Min(Depth - 1, (int)((high.y + 6.75f) / Cell));
                for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    float px = (x + 0.5f) * Cell - 12f, pz = (y + 0.5f) * Cell - 6.75f, here = Towns.Inside(site, px, pz), near = here;
                    for (var k = 1; k <= 3; k++) near = Mathf.Max(near, Towns.Inside(site, px + toSun.x * Shade * k / 3, pz + toSun.y * Shade * k / 3));
                    var i = (y * Width + x) * 2;
                    pixels[i] = Math.Max(pixels[i], Share(here));
                    pixels[i + 1] = Math.Max(pixels[i + 1], Share(near));
                }
            }
            return pixels;
        }

        private static byte Share(float inside) => (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(0.5f + inside * Slope));
    }

    /// <summary>Draws all the towns, armies and heroes as one mesh, from north to south: the nearer covers the one behind it.</summary>
    public sealed class TownField
    {
        private readonly Dictionary<string, TownPicture> pictures;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly List<(TownPicture picture, Vector3 foot, float size, Color colour)> standing = new();
        private readonly List<Vector3> feet = new(), corners = new();
        private readonly List<Vector2> uv = new();
        private readonly List<Color> colours = new();
        private readonly List<int> triangles = new();

        internal TownField(TownPicture[] pictures, Mesh mesh, MeshRenderer renderer)
        {
            this.pictures = pictures.ToDictionary(p => p.Kind);
            (this.mesh, this.renderer) = (mesh, renderer);
            mesh.MarkDynamic();
            renderer.enabled = false;
        }

        public bool Has(string kind) => kind != null && pictures.ContainsKey(kind);
        public int Count => standing.Count;

        internal void Clear() => standing.Clear();

        internal void Put(string kind, Vector3 foot, Color colour, float size = 1) => standing.Add((pictures[kind], foot, size, colour.linear));

        internal void Build()
        {
            foreach (var list in new System.Collections.IList[] { feet, corners, uv, colours, triangles }) list.Clear();
            foreach (var (picture, foot, size, colour) in standing.OrderByDescending(s => s.foot.z))
            {
                var first = feet.Count;
                var soldiers = Array.IndexOf(Towns.Armies, picture.Kind) >= 0 ? 1 : 0;   // from far away a whole company takes its owner's colour
                for (var k = 0; k < 4; k++)
                {
                    float right = k & 1, up = k >> 1;
                    feet.Add(foot);
                    colours.Add(colour);
                    uv.Add(picture.Uv.min + Vector2.Scale(picture.Uv.size, new Vector2(right, up)));
                    var corner = (picture.Box.min + Vector2.Scale(picture.Box.size, new Vector2(right, up))) * (Towns.Metre * size);
                    corners.Add(new Vector3(corner.x, corner.y, soldiers));
                }
                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
            mesh.Clear();
            mesh.SetVertices(feet);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, corners);
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(30, 6, 20));
            renderer.enabled = feet.Count > 0;
        }
    }
}
