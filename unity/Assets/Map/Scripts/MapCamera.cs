// How the map's camera moves over a player's own lands (#148): it comes down on the capital from a middle distance, follows the finger,
// zooms around two fingers, glides a little when it is let go, flies to a land that is tapped, and never leaves the player's lands.
// Only numbers, on the camera's own axes (SeenLands): MapView moves the real camera, and the tests play with this one.
using System.Collections.Generic;
using UnityEngine;

namespace Game.Map
{
    public sealed class MapCamera
    {
        /// <summary>The nearest and the furthest view, in map units from the bottom to the top of the free part of the screen.</summary>
        public const float Lowest = 1.02f, Highest = 2.2f;
        /// <summary>The furthest view shows at least this many map units from side to side, however narrow the free part is: a town with its army
        /// fits in.</summary>
        public const float Widest = 2.6f;
        private const float Beyond = 1.25f;                         // how much higher a flight may rise
        private const float Glide = 0.24f, Rested = 0.06f;          // seconds: how fast a glide dies away; a finger that rested this long throws nothing
        private const float Follow = 0.045f;                        // seconds over which the finger's speed is measured
        private const float Slide = 0.45f;                          // the longest glide, in widths of the screen
        private const float Still = 0.02f;                          // map units a second: the end of a glide

        private readonly SeenLands seen;
        private readonly int[] nearest = new int[SeenLands.Width * SeenLands.Height];   // the player's nearest cell to each one; -1 when they have none
        private readonly bool[] mine;
        private bool any;

        private Rect free = new(0, 0, 1, 1);
        private float aspect = 16f / 9f;
        private Vector2 speed, moved;                               // map units a second; map units since the last frame
        private float sinceMove;
        private bool gliding, held;
        private (Vector2 at, float high) from, to;
        private float flown = -1, flight, lift;                     // seconds; below 0: not flying

        public MapCamera(SeenLands seen)
        {
            this.seen = seen;
            mine = new bool[seen.Many];
            System.Array.Fill(nearest, -1);
        }

        /// <summary>What is seen in the middle of the free part of the screen.</summary>
        public Vector2 At { get; private set; }
        /// <summary>How many map units the whole screen is high.</summary>
        public float High { get; private set; } = Highest;
        /// <summary>The land it looks at: the one it flies to, or the one in the middle since it came to rest.</summary>
        public string Land { get; private set; }
        public bool Flying => flown >= 0;
        public bool Moving => Flying || gliding;
        /// <summary>Still high on the way down from the whole island: the towns' names would cover each other.</summary>
        public bool FarAway => High > 1.4f * Furthest;
        /// <summary>What is seen in the middle of the whole screen.</summary>
        public Vector2 Middle => At - Off * High;
        /// <summary>All that is seen.</summary>
        public Rect View => new(Middle - new Vector2(aspect, 1) * High / 2, new Vector2(aspect, 1) * High);

        private Vector2 Off => new((free.center.x - 0.5f) * aspect, free.center.y - 0.5f);   // from the middle of the screen to that of its free part, in heights
        private float Nearest => Lowest / free.height;
        private float Furthest => Mathf.Max(Highest / free.height, Widest / (free.width * aspect));

        /// <summary>The player's lands: the middle of the picture stays over them.</summary>
        public void Own(ICollection<string> lands)
        {
            System.Array.Clear(mine, 0, mine.Length);
            foreach (var land in lands) if (seen.NumberOf(land) is > 0 and var number) mine[number] = true;
            FindNearest();
            if (Land != null && !lands.Contains(Land)) Land = null;
        }

        /// <summary>The screen, width over height, and the part of it (0 to 1, from the bottom left) that the panels leave free. What is
        /// seen doesn't jump when the panels change.</summary>
        public void Screen(float widthOverHeight, Rect part)
        {
            var middle = Middle;
            (aspect, free) = (widthOverHeight, part);
            At = middle + Off * High;
        }

        /// <summary>The place and the height to see a box of the map in the free part of the screen.</summary>
        public (Vector2 at, float high) Around(Rect box) =>
            (box.center, Mathf.Clamp(Mathf.Max(box.height / free.height, box.width / (free.width * aspect)), Nearest, Furthest));

        /// <summary>Looks at a place at once, from any height: a flight may start from the whole island.</summary>
        public void Look(string land, Vector2 middle, float high) => (Land, High, At, flown, gliding) = (land, high, middle + Off * high, -1, false);

        /// <summary>Goes to a place: over far ways it rises first, to show the way.</summary>
        public void Fly(string land, (Vector2 at, float high) place)
        {
            (from, to, Land, gliding) = ((At, High), place, land, false);
            var way = (to.at - from.at).magnitude;
            var down = Mathf.Abs(Mathf.Log(to.high / from.high, 2));   // how many times half as high, or twice
            (flown, flight, lift) = (0, 0.65f + Mathf.Min(0.85f, way * 0.23f) + 0.5f * Mathf.Max(0, down - 1), Mathf.Min(1.1f, way * 0.24f));
        }

        /// <summary>A finger comes down: the map stops under it. Only a flight that is still higher than the player may look from, such as the
        /// one down from the whole island, goes on to its end.</summary>
        public void Grab()
        {
            (gliding, held, speed, moved, sinceMove) = (false, true, Vector2.zero, Vector2.zero, 0);
            if (!TooHigh) flown = -1;
        }

        private bool TooHigh => Flying && High > Furthest;

        /// <summary>The map follows a finger; the way in heights of the screen, right and up.</summary>
        public void Drag(Vector2 way)
        {
            if (Flying) return;
            var move = -way * High;
            moved += move;
            At += move;
            Hold();
        }

        /// <summary>Nearer (below 1) or further (above 1), around a point of the screen (0 to 1, from the bottom left), which stays under the
        /// fingers.</summary>
        public void Zoom(float times, Vector2 point)
        {
            if (TooHigh) return;
            (flown, gliding) = (-1, false);
            var high = Mathf.Clamp(High * times, Nearest, Furthest);
            At += new Vector2((point.x - free.center.x) * aspect, point.y - free.center.y) * (High - high);
            High = high;
            Hold();
        }

        /// <summary>The finger is lifted: the map glides on, unless the finger had rested.</summary>
        public void Release()
        {
            held = false;
            if (Flying) return;
            speed = Vector2.ClampMagnitude(speed, High * aspect * Slide / Glide);
            gliding = sinceMove <= Rested && speed.magnitude > Still;
            if (!gliding) Settle();
        }

        /// <summary>One more frame.</summary>
        public void Step(float seconds)
        {
            if (held)
            {
                sinceMove = moved == Vector2.zero ? sinceMove + seconds : 0;
                if (seconds > 0) speed = Vector2.Lerp(moved / seconds, speed, Mathf.Exp(-seconds / Follow));
                moved = Vector2.zero;
            }
            if (Flying)
            {
                flown += seconds;
                float t = Mathf.Clamp01(flown / flight), e = t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(2 - 2 * t, 3) / 2;
                // The height changes by the same share in each moment, and the place that is nearer to the ground moves on the screen as evenly.
                var high = from.high * Mathf.Pow(to.high / from.high, e);
                At = to.high < from.high ? to.at - (to.at - from.at) * ((1 - e) * high / from.high) : from.at + (to.at - from.at) * (e * high / to.high);
                High = Mathf.Min(high + lift * Mathf.Sin(Mathf.PI * t), Mathf.Max(from.high, to.high, Furthest) * Beyond);
                if (t >= 1) flown = -1;
            }
            else if (gliding)
            {
                seconds = Mathf.Min(seconds, 0.04f);
                At += speed * seconds;
                speed *= Mathf.Exp(-seconds / Glide);
                Hold();
                if (speed.magnitude > Still) return;
                gliding = false;
                Settle();
            }
        }

        // Where it comes to rest, the land in the middle is the one it looks at.
        private void Settle()
        {
            var number = seen.Number(At);
            if (number > 0 && mine[number]) Land = seen.At(At);
        }

        // Never further than the furthest view, and never away from the player's own lands.
        private void Hold()
        {
            High = Mathf.Clamp(High, Nearest, Furthest);
            if (!any) return;
            int x = Mathf.Clamp(Mathf.FloorToInt((At.x - SeenLands.Area.xMin) / SeenLands.Cell), 0, SeenLands.Width - 1), y = Mathf.Clamp(Mathf.FloorToInt((At.y - SeenLands.Area.yMin) / SeenLands.Cell), 0, SeenLands.Height - 1);
            var cell = y * SeenLands.Width + x;
            if (nearest[cell] != cell) At = SeenLands.Middle(nearest[cell]);
        }

        // For each cell the nearest one of the player's: it spreads from neighbour to neighbour, twice each way.
        private void FindNearest()
        {
            int w = SeenLands.Width, h = SeenLands.Height;
            any = false;
            for (var i = 0; i < nearest.Length; i++) any |= (nearest[i] = mine[seen[i]] ? i : -1) >= 0;
            if (!any) return;
            int Square(int x, int y, int cell)
            {
                if (cell < 0) return int.MaxValue;
                int dx = x - cell % w, dy = y - cell / w;
                return dx * dx + dy * dy;
            }
            void Ask(int x, int y, int nx, int ny)
            {
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) return;
                int i = y * w + x, other = nearest[ny * w + nx];
                if (other != nearest[i] && Square(x, y, other) < Square(x, y, nearest[i])) nearest[i] = other;
            }
            for (var turn = 0; turn < 2; turn++)
            {
                for (var y = 0; y < h; y++)
                {
                    for (var x = 0; x < w; x++) { Ask(x, y, x - 1, y); Ask(x, y, x, y - 1); Ask(x, y, x - 1, y - 1); Ask(x, y, x + 1, y - 1); }
                    for (var x = w - 1; x >= 0; x--) Ask(x, y, x + 1, y);
                }
                for (var y = h - 1; y >= 0; y--)
                {
                    for (var x = w - 1; x >= 0; x--) { Ask(x, y, x + 1, y); Ask(x, y, x, y + 1); Ask(x, y, x + 1, y + 1); Ask(x, y, x - 1, y + 1); }
                    for (var x = 0; x < w; x++) Ask(x, y, x - 1, y);
                }
            }
        }
    }
}
