// The 3D map as the game's screens use it: they say who owns what and which lands may be chosen, ask which land is under a finger,
// and say which part of the screen their panels leave free. It knows nothing of the rules or of the server.
//
// While the lands are shared out it shows the whole island (Frame), each land in its owner's colour. Afterwards (Settled) the ground is
// natural, towns and armies stand on it (Stand), and the camera stays over the player's own lands (Stay): the finger moves it, and a small
// map (Small) shows them all (#148).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Map
{
    public sealed class MapView : MonoBehaviour
    {
        /// <summary>The players' colours by their index in the match (docs/data-format.md): the same as .player-0 to .player-5 in the
        /// screens' style sheet, and a test checks it.</summary>
        public static readonly Color[] PlayerColours = { Hex(0xd8232f), Hex(0x1f6fe5), Hex(0xf5b81c), Hex(0x12a150), Hex(0x8f3fd1), Hex(0xff5fae) };

        private const float Away = 14f;            // from the camera to the middle of what it looks at
        private const float Finger = 0.32f;        // how far from a land's coast a tap still counts, in map units

        [SerializeField] private Camera view, smallView;
        [SerializeField] private Material smallMaterial;
        [SerializeField] private MapDressing dressing;
        [SerializeField] private Transform lands;

        private readonly Dictionary<string, Vector3> middles = new();
        private readonly Dictionary<string, int> owners = new();
        private HashSet<string> open;
        private string chosen;
        private Rect island;                       // on the camera's own axes: right and up
        private Rect free = new(0, 0, 1, 1);
        private float framedAspect;
        private (Vector2 middle, float high) seen;   // what the camera sees now, on its own axes
        private MapCamera over;                     // over the player's own lands
        private bool staying;                       // it moves the camera; false while the whole island is framed
        private string current;
        private Func<Vector2, Vector3> ground;      // the place on the ground, with its height

        /// <summary>The map of the loaded Map scene, or null.</summary>
        public static MapView Instance { get; private set; }
        public Camera Camera => view;
        public IEnumerable<string> Lands => middles.Keys;
        /// <summary>The small map of the player's own lands; null until the camera stays over them.</summary>
        public SmallMap Small { get; private set; }

        private void Awake()
        {
            foreach (var t in lands.GetComponentsInChildren<Transform>())
                if (t.name.EndsWith(Label)) middles[t.name.Substring(0, t.name.Length - Label.Length)] = t.position;
            Vector3 right = view.transform.right, up = view.transform.up;
            var corners = lands.GetComponentsInChildren<Renderer>().SelectMany(r => Corners(r.bounds)).Select(p => new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up))).ToList();
            island = Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
            ground = at => dressing.On(at);
        }

        private const string Label = "-label";

        private void OnEnable()
        {
            Instance = this;
            MapQuality.Changed += NewLevel;
        }

        private void NewLevel() => Small?.Old();   // the ground looks a little different

        private void OnDisable()
        {
            MapQuality.Changed -= NewLevel;
            if (Instance == this) Instance = null;
            Small?.Free();
            Small = null;
            over = null;
            staying = false;
        }

        private void Update() => Step(Time.unscaledDeltaTime);

        /// <summary>One more frame.</summary>
        public void Step(float seconds)
        {
            if (view.enabled)
            {
                if (!staying) { if (!Mathf.Approximately(view.aspect, framedAspect)) Frame(free); }
                else
                {
                    if (!Mathf.Approximately(view.aspect, framedAspect)) over.Screen(framedAspect = view.aspect, free);
                    over.Step(Mathf.Min(seconds, LongestFrame));    // a slow frame doesn't make a flight jump
                    See(over.Middle, over.High);
                }
            }
            dressing.Marks?.Step(seconds);
            if (dressing.ShowLives()) Small?.Old();
            if (current != Current)
            {
                current = Current;
                Small?.Light(current);
                CurrentChanged?.Invoke();
            }
            // The picture of the small map is taken when the lands have their new look.
            if (staying && view.enabled && dressing.Marks is { Resting: true, SettledNow: 1 }) Small?.Step();
        }

        private const float LongestFrame = 0.05f;

        // ------------------------------------------------------------ what to show

        /// <summary>Draws the map, or stops drawing it: a screen that covers it all should not cost its frames.</summary>
        public void Show(bool shown) => view.enabled = shown;

        /// <summary>The land's owner: a player's index in the match, or -1 for nobody.</summary>
        public void Own(string land, int player)
        {
            if (OwnerOf(land) != player) Small?.Old();
            owners[land] = player;
            dressing.Marks?.Own(land, player < 0 ? null : PlayerColours[player % PlayerColours.Length]);
        }

        public int OwnerOf(string land) => owners.TryGetValue(land, out var player) ? player : -1;

        /// <summary>The lands that may be chosen now: they glow, and the others step back. Null or none: nothing to choose.</summary>
        public void Open(IEnumerable<string> choices)
        {
            open = choices == null ? null : new HashSet<string>(choices);
            if (open?.Count == 0) open = null;
            Look();
        }

        /// <summary>The chosen land, with a bright outline; null for none.</summary>
        public string Chosen
        {
            get => chosen;
            set { chosen = value; Look(); }
        }

        private void Look()
        {
            foreach (var land in middles.Keys)
            {
                var isOpen = open != null && open.Contains(land);
                var back = open != null ? !isOpen && land != chosen : Settled && dressing.LifeOf(land) == null;
                dressing.Marks?.Look(land, isOpen, land == chosen, back);
            }
        }

        // ------------------------------------------------------------ after the split

        /// <summary>The lands as they look once they are shared out: natural ground with the towns and the armies on it, a player's colour only
        /// around all their lands, and the lands where nothing stands a little darker. False while they are shared out.</summary>
        public bool Settled
        {
            get => dressing.Marks is { Settled: true };
            set
            {
                if (dressing.Marks == null || Settled == value) return;
                dressing.Marks.Settled = value;
                if (!value) foreach (var land in middles.Keys) dressing.Live(land, null);
                Look();
            }
        }

        /// <summary>What stands on a land from now on; null for nothing.</summary>
        public void Stand(string land, LandLife? life)
        {
            var before = dressing.LifeOf(land);
            dressing.Live(land, life);
            if (before == null != (life == null)) Look();
        }

        /// <summary>Keeps the camera over a player's lands from now on. The first time it comes down to <paramref name="home"/>, and again when
        /// the land it looked at is lost; otherwise it stays where it is. <paramref name="part"/>: what the panels leave free of the screen
        /// (0 to 1, from the bottom left). A player with no land left sees the whole island.</summary>
        public void Stay(ICollection<string> mine, string home, Rect part)
        {
            if (mine.Count == 0 || dressing.Seen == null) { Frame(part); return; }
            over ??= new MapCamera(dressing.Seen);
            Small ??= new SmallMap(dressing.Seen, smallMaterial, smallView);
            var first = !staying;
            if (first && !Mathf.Approximately(view.aspect, framedAspect)) Frame(part);   // a player who comes back in the middle of a match hasn't seen the island yet
            if (first || part != free || !Mathf.Approximately(view.aspect, framedAspect)) over.Screen(framedAspect = view.aspect, free = part);
            if (first || !mine.SequenceEqual(kept)) over.Own(kept = mine.ToArray());
            Small.Show(mine.ToDictionary(land => land, land => SeenLands.Flat(ground(Site(land).At))), PlayerColours[Mathf.Max(0, OwnerOf(mine.First())) % PlayerColours.Length]);
            staying = true;
            if (first) over.Look(null, seen.middle, seen.high);
            if (over.Land == null) FlyTo(home != null && mine.Contains(home) ? home : mine.OrderBy(land => (SeenLands.Flat(middles[land]) - over.At).sqrMagnitude).First());
        }

        private string[] kept = new string[0];

        /// <summary>The land the camera looks at while it stays over the player's lands; null while the whole island is shown.</summary>
        public string Current => staying ? over.Land : null;
        public event Action CurrentChanged;

        /// <summary>Goes down to a land, the player's own or, for a battle, any other. Before the camera stays over a player's lands, it does
        /// nothing.</summary>
        public void FlyTo(string land)
        {
            if (staying && middles.ContainsKey(land)) over.Fly(land, over.Around(Around(land)));
        }

        public bool Moving => staying && over.Moving;
        /// <summary>Still high on the way down from the whole island: the towns' names would cover each other.</summary>
        public bool FarAway => staying && over.FarAway;

        /// <summary>A finger comes down on the map, and stops it.</summary>
        public void Grab() { if (staying) over.Grab(); }
        /// <summary>The finger moved: the way in heights of the screen, right and up.</summary>
        public void Drag(Vector2 way) { if (staying) over.Drag(way); }
        /// <summary>The finger was lifted after moving the map.</summary>
        public void Release() { if (staying) over.Release(); }
        /// <summary>Nearer (below 1) or further (above 1), around a point of the screen (0 to 1, from the bottom left).</summary>
        public void Zoom(float times, Vector2 point) { if (staying) over.Zoom(times, point); }

        /// <summary>The part of the small map that the camera sees.</summary>
        public Rect SeenOnSmall => staying ? Small.Share(over.View) : default;

        /// <summary>Where the name of a land's town goes on the screen (0 to 1, from the bottom left), and the number of its army.</summary>
        public Vector2 NameOf(string land) => OnScreen(Towns.Sign(Site(land), dressing.LifeOf(land)?.Army ?? 0, ground));
        public Vector2 NumberOf(string land) => OnScreen(Towns.Number(Site(land), dressing.LifeOf(land)?.Army ?? 0, ground));

        private TownSite Site(string land) => dressing.SiteOf(land, dressing.LifeOf(land)?.Capital == true);
        private Rect Around(string land)
        {
            var box = Towns.Seen(Site(land), dressing.LifeOf(land)?.Capital == true, ground);
            return new Rect(box.x, box.y - Air / 2, box.width, box.height + Air);
        }
        private const float Air = 0.12f;           // map units left free around a town when the camera comes down to it

        private Vector2 OnScreen(Vector2 at) => new((at.x - seen.middle.x) / (seen.high * view.aspect) + 0.5f, (at.y - seen.middle.y) / seen.high + 0.5f);

        /// <summary>Where the camera stands to have a point of its own axes in the middle.</summary>
        public static Vector3 Place(Vector2 middle) =>
            SeenLands.Right * middle.x + SeenLands.Up * middle.y + SeenLands.Forward * (-middle.y * SeenLands.Up.y / SeenLands.Forward.y - Away);   // the ground in the middle is always as far away

        private void See(Vector2 middle, float high)
        {
            seen = (middle, high);
            view.orthographic = true;
            view.orthographicSize = high / 2;
            view.transform.position = Place(middle);
        }

        // ------------------------------------------------------------ the screen and the map

        /// <summary>Moves and zooms the camera so that the whole island is inside a part of the screen (0 to 1, from the bottom left):
        /// the part that the screen's panels leave free.</summary>
        public void Frame(Rect part)
        {
            staying = false;
            free = part;
            framedAspect = view.aspect;
            // One map unit is as big across as it is up: the tighter of the two decides.
            var size = Mathf.Max(island.height / part.height, island.width / (part.width * view.aspect)) / 2;
            // In the middle of the screen, like the clouds around it, and only as far off it as the panels ask.
            float across = island.width / (4 * size * view.aspect), high = island.height / (4 * size);
            float x = Mathf.Clamp(0.5f, part.xMin + across, part.xMax - across), y = Mathf.Clamp(0.5f, part.yMin + high, part.yMax - high);
            See(island.center - 2 * size * new Vector2((x - 0.5f) * view.aspect, y - 0.5f), 2 * size);
        }

        /// <summary>The land at a point of the screen (0 to 1, from the bottom left), or null at sea. A finger is wide: a tap just off a
        /// coast counts for the land there.</summary>
        public string LandAt(Vector2 point)
        {
            if (dressing.Grid == null) return null;
            var ray = view.ViewportPointToRay(point);
            var land = dressing.Grid.LandUnder(ray);
            for (var ring = 1; ring <= 2 && land == null; ring++)
            for (var k = 0; k < 8 && land == null; k++)
            {
                var side = Quaternion.AngleAxis(45 * k, ray.direction) * view.transform.up * (Finger * ring / 2);
                land = dressing.Grid.LandUnder(new Ray(ray.origin + side, ray.direction));
            }
            return land;
        }

        /// <summary>Where the middle of a land is on the screen (0 to 1, from the bottom left).</summary>
        public Vector2 PointOf(string land) => middles.TryGetValue(land, out var middle) ? view.WorldToViewportPoint(middle) : new Vector2(0.5f, 0.5f);

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (var i = 0; i < 8; i++) yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1));
        }

        private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
