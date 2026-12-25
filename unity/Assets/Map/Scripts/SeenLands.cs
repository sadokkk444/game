// Which land the game camera sees where. The camera never turns, so a place on the map always falls on the same point of the
// camera's own two axes, right and up, however far it moves or zooms. The table was worked out ahead (Editor/MapBake.cs). With it the
// camera stays over a player's own lands (MapCamera), and the small map cuts them out (SmallMap).
using System.IO;
using UnityEngine;

namespace Game.Map
{
    public sealed class SeenLands
    {
        public const float Turn = 51f;                              // how far down the camera looks, in degrees
        public static readonly Vector3 Right = Vector3.right, Up = Quaternion.Euler(Turn, 0, 0) * Vector3.up, Forward = Quaternion.Euler(Turn, 0, 0) * Vector3.forward;

        public const float Cell = 0.05f;                            // map units
        public static readonly Rect Area = new(-12.5f, -5.9f, 25f, 13.2f);   // on the camera's axes
        public static readonly int Width = Mathf.RoundToInt(Area.width / Cell), Height = Mathf.RoundToInt(Area.height / Cell);

        private readonly string[] lands;                            // as in LandGrid: 0 is the sea
        private readonly byte[] cells;                              // from the lower left

        public SeenLands(string[] lands, byte[] cells) => (this.lands, this.cells) = (lands, cells);

        /// <summary>A point of the world on the camera's axes.</summary>
        public static Vector2 Flat(Vector3 p) => new(p.x, Vector3.Dot(p, Up));

        /// <summary>The land seen at a point of the camera's axes, or null.</summary>
        public string At(Vector2 p) => lands[Number(p)];

        internal int Number(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - Area.xMin) / Cell), y = Mathf.FloorToInt((p.y - Area.yMin) / Cell);
            return x < 0 || y < 0 || x >= Width || y >= Height ? 0 : cells[y * Width + x];
        }

        internal int NumberOf(string land) => land == null ? 0 : System.Array.IndexOf(lands, land);
        internal int Many => lands.Length;
        internal byte this[int cell] => cells[cell];
        public static Vector2 Middle(int cell) => new(Area.xMin + (cell % Width + 0.5f) * Cell, Area.yMin + (cell / Width + 0.5f) * Cell);

        internal void Write(BinaryWriter w) => w.Write(cells);
        internal static SeenLands Read(BinaryReader r, string[] lands) => new(lands, r.ReadBytes(Width * Height));
    }
}
