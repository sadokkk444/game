// The 3D map as the game's screens use it: they say who owns what and which lands may be chosen, ask which land is under a finger,
// and say which part of the screen their panels leave free. It knows nothing of the rules or of the server.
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

        [SerializeField] private Camera view;
        [SerializeField] private MapDressing dressing;
        [SerializeField] private Transform lands;

        private readonly Dictionary<string, Vector3> middles = new();
        private readonly Dictionary<string, int> owners = new();
        private HashSet<string> open;
        private string chosen;
        private Rect island;                       // on the camera's own axes: right and up
        private Rect free = new(0, 0, 1, 1);
        private float framedAspect;

        /// <summary>The map of the loaded Map scene, or null.</summary>
        public static MapView Instance { get; private set; }
        public Camera Camera => view;
        public IEnumerable<string> Lands => middles.Keys;

        private void Awake()
        {
            foreach (var t in lands.GetComponentsInChildren<Transform>())
                if (t.name.EndsWith(Label)) middles[t.name.Substring(0, t.name.Length - Label.Length)] = t.position;
            Vector3 right = view.transform.right, up = view.transform.up;
            var corners = lands.GetComponentsInChildren<Renderer>().SelectMany(r => Corners(r.bounds)).Select(p => new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up))).ToList();
            island = Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }

        private const string Label = "-label";

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (view.enabled && !Mathf.Approximately(view.aspect, framedAspect)) Frame(free);
            dressing.Marks?.Step(Time.unscaledDeltaTime);
        }

        // ------------------------------------------------------------ what to show

        /// <summary>Draws the map, or stops drawing it: a screen that covers it all should not cost its frames.</summary>
        public void Show(bool shown) => view.enabled = shown;

        /// <summary>The land's owner: a player's index in the match, or -1 for nobody.</summary>
        public void Own(string land, int player)
        {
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
                dressing.Marks?.Look(land, isOpen, land == chosen, open != null && !isOpen && land != chosen);
            }
        }

        // ------------------------------------------------------------ the screen and the map

        /// <summary>Moves and zooms the camera so that the whole island is inside a part of the screen (0 to 1, from the bottom left):
        /// the part that the screen's panels leave free.</summary>
        public void Frame(Rect part)
        {
            free = part;
            framedAspect = view.aspect;
            // One map unit is as big across as it is up: the tighter of the two decides.
            var size = Mathf.Max(island.height / part.height, island.width / (part.width * view.aspect)) / 2;
            view.orthographic = true;
            view.orthographicSize = size;
            // In the middle of the screen, like the clouds around it, and only as far off it as the panels ask.
            float across = island.width / (4 * size * view.aspect), high = island.height / (4 * size);
            float x = Mathf.Clamp(0.5f, part.xMin + across, part.xMax - across), y = Mathf.Clamp(0.5f, part.yMin + high, part.yMax - high);
            var middle = island.center - 2 * size * new Vector2((x - 0.5f) * view.aspect, y - 0.5f);
            var t = view.transform;
            // The camera's place on its own axes; "forward", so that the ground at the middle is always as far away.
            var ground = Mathf.Abs(t.forward.y) < 1e-3f ? 0 : -(middle.y * t.up.y) / t.forward.y;
            t.position = t.right * middle.x + t.up * middle.y + t.forward * (ground - Away);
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
