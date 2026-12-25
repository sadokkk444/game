// The map worked out ahead (#138): everything that used to be computed each time the map loaded (4 seconds on a PC) and
// now is read from Data/map.bytes. Game > Map > Bake makes that file in the editor (Editor/MapBake.cs) from lands.glb, props.json
// and river.json; a test checks that it is not older than they are.
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Map
{
    public sealed class MapFile
    {
        private const int Version = 3;

        /// <summary>A land seen from far away: the same outline to the last point, far fewer triangles inside.</summary>
        public sealed class FarLand
        {
            public string Id;
            public Vector3[] Corners;       // in the land's own space, as in lands.glb
            public Vector3[] Normals;
            public Vector2[] Uv;            // the cliffs' blocks
            public ushort[][] Triangles;    // one list per material, in the order of the land's own materials
        }

        public string Source;               // fingerprint of the files it was made from
        public LandGrid Grid;
        public int CoastWidth, CoastDepth;
        public ushort[] Coast;              // distance to the shore, half floats
        public Vector3[] RiverCorners;
        public Vector2[] RiverUv;
        public PropSprite[] Sprites;        // the pictures of the trees and stones
        public Prop[] Props;                // from north to south
        public int TreesAndRocks, Boulders; // how many of the props are the spots of props.json, and stones at the cliffs
        public FarLand[] Lands;
        public TownPicture[] Towns;         // the pictures of the towns, the armies and the heroes
        public LandTowns[] Sites;           // where they stand on each land
        public (byte one, byte other)[] Borders;   // which two lands meet at each border (as numbered in Grid); number 0 is no border
        public const int FrontsWidth = 1024, FrontsDepth = 576;
        public byte[] Fronts;               // over the map, for each point: the numbers of the nearest border and of the next one
        public SeenLands Seen;

        /// <summary>The place for a town on a land, and the place for a capital, which is bigger.</summary>
        public sealed class LandTowns
        {
            public string Land;
            public TownSite Town, Capital;
        }

        public byte[] Write()
        {
            using var memory = new MemoryStream();
            using (var packed = new DeflateStream(memory, System.IO.Compression.CompressionLevel.Optimal, true))
            using (var w = new BinaryWriter(packed))
            {
                w.Write(Version);
                w.Write(Source);
                Grid.Write(w);
                w.Write(CoastWidth); w.Write(CoastDepth); Write(w, Coast);
                w.Write(RiverCorners.Length);
                for (var i = 0; i < RiverCorners.Length; i++) { Write(w, RiverCorners[i]); w.Write(RiverUv[i].x); w.Write(RiverUv[i].y); }
                w.Write(Sprites.Length);
                foreach (var s in Sprites)
                {
                    w.Write(s.Kind); w.Write(s.Sways);
                    foreach (var number in new[] { s.Uv.x, s.Uv.y, s.Uv.width, s.Uv.height, s.Low.x, s.Low.y, s.Size.x, s.Size.y }) w.Write(number);
                }
                w.Write(Props.Length); w.Write(TreesAndRocks); w.Write(Boulders);
                foreach (var p in Props)
                {
                    w.Write(p.Sprite); Write(w, p.At); w.Write(p.Wide); w.Write(p.Tall);
                    w.Write(p.Tint.r); w.Write(p.Tint.g); w.Write(p.Tint.b);
                }
                w.Write(Lands.Length);
                foreach (var land in Lands)
                {
                    w.Write(land.Id);
                    w.Write(land.Corners.Length);
                    for (var i = 0; i < land.Corners.Length; i++)
                    {
                        Write(w, land.Corners[i]); w.Write(Pack(land.Normals[i])); w.Write(land.Uv[i].x); w.Write(land.Uv[i].y);
                    }
                    w.Write(land.Triangles.Length);
                    foreach (var part in land.Triangles) Write(w, part);
                }
                w.Write(Towns.Length);
                foreach (var t in Towns)
                {
                    w.Write(t.Kind); Write(w, t.Uv); Write(w, t.Box); w.Write(t.Half.x); w.Write(t.Half.y);
                }
                w.Write(Sites.Length);
                foreach (var site in Sites) { w.Write(site.Land); Write(w, site.Town); Write(w, site.Capital); }
                w.Write(Borders.Length);
                foreach (var (one, other) in Borders) { w.Write(one); w.Write(other); }
                w.Write(Fronts);
                Seen.Write(w);
            }
            return memory.ToArray();
        }

        public static MapFile Read(byte[] bytes)
        {
            // Unpack it all first: many small reads through the unpacker are slow on a phone.
            using var whole = new MemoryStream(bytes.Length * 5);
            using (var packed = new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress)) packed.CopyTo(whole, 1 << 16);
            whole.Position = 0;
            using var r = new BinaryReader(whole);
            var version = r.ReadInt32();
            if (version != Version) throw new InvalidDataException($"Map: map.bytes is version {version}, the game reads {Version}: run Game > Map > Bake");
            var file = new MapFile { Source = r.ReadString(), Grid = LandGrid.Read(r) };
            file.CoastWidth = r.ReadInt32(); file.CoastDepth = r.ReadInt32(); file.Coast = ReadShorts(r);
            file.RiverCorners = new Vector3[r.ReadInt32()];
            file.RiverUv = new Vector2[file.RiverCorners.Length];
            for (var i = 0; i < file.RiverCorners.Length; i++) { file.RiverCorners[i] = ReadPoint(r); file.RiverUv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
            file.Sprites = new PropSprite[r.ReadInt32()];
            for (var i = 0; i < file.Sprites.Length; i++)
                file.Sprites[i] = new PropSprite
                {
                    Kind = r.ReadString(), Sways = r.ReadBoolean(), Uv = new Rect(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                    Low = new Vector2(r.ReadSingle(), r.ReadSingle()), Size = new Vector2(r.ReadSingle(), r.ReadSingle()),
                };
            file.Props = new Prop[r.ReadInt32()];
            file.TreesAndRocks = r.ReadInt32(); file.Boulders = r.ReadInt32();
            for (var i = 0; i < file.Props.Length; i++)
                file.Props[i] = new Prop { Sprite = r.ReadByte(), At = ReadPoint(r), Wide = r.ReadSingle(), Tall = r.ReadSingle(), Tint = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255) };
            file.Lands = new FarLand[r.ReadInt32()];
            for (var l = 0; l < file.Lands.Length; l++)
            {
                var land = file.Lands[l] = new FarLand { Id = r.ReadString() };
                var count = r.ReadInt32();
                (land.Corners, land.Normals, land.Uv) = (new Vector3[count], new Vector3[count], new Vector2[count]);
                for (var i = 0; i < count; i++)
                {
                    land.Corners[i] = ReadPoint(r);
                    var n = r.ReadUInt32();
                    land.Normals[i] = new Vector3((sbyte)(n & 255), (sbyte)(n >> 8 & 255), (sbyte)(n >> 16 & 255)) / 127f;
                    land.Uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                land.Triangles = new ushort[r.ReadInt32()][];
                for (var i = 0; i < land.Triangles.Length; i++) land.Triangles[i] = ReadShorts(r);
            }
            file.Towns = new TownPicture[r.ReadInt32()];
            for (var i = 0; i < file.Towns.Length; i++) file.Towns[i] = new TownPicture { Kind = r.ReadString(), Uv = ReadRect(r), Box = ReadRect(r), Half = new Vector2(r.ReadSingle(), r.ReadSingle()) };
            file.Sites = new LandTowns[r.ReadInt32()];
            for (var i = 0; i < file.Sites.Length; i++) file.Sites[i] = new LandTowns { Land = r.ReadString(), Town = ReadSite(r), Capital = ReadSite(r) };
            file.Borders = new (byte, byte)[r.ReadInt32()];
            for (var i = 0; i < file.Borders.Length; i++) file.Borders[i] = (r.ReadByte(), r.ReadByte());
            file.Fronts = r.ReadBytes(FrontsWidth * FrontsDepth * 2);
            file.Seen = SeenLands.Read(r, file.Grid.Lands);
            return file;
        }

        public static Mesh ToMesh(FarLand land)
        {
            var mesh = new Mesh { name = land.Id + " (far)", indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(land.Corners);
            mesh.SetNormals(land.Normals);
            mesh.SetUVs(0, land.Uv);
            mesh.subMeshCount = land.Triangles.Length;
            for (var i = 0; i < land.Triangles.Length; i++) mesh.SetIndices(land.Triangles[i], MeshTopology.Triangles, i, false);
            mesh.RecalculateBounds();
            if (Application.isPlaying) mesh.UploadMeshData(true);
            return mesh;
        }

        private static uint Pack(Vector3 normal)   // four signed bytes
        {
            static uint B(float f) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1, 1) * 127);
            return B(normal.x) | B(normal.y) << 8 | B(normal.z) << 16;
        }

        private static void Write(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        private static Vector3 ReadPoint(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static void Write(BinaryWriter w, Rect a) { w.Write(a.x); w.Write(a.y); w.Write(a.width); w.Write(a.height); }
        private static Rect ReadRect(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static void Write(BinaryWriter w, TownSite s) { w.Write(s.Kind); w.Write(s.At.x); w.Write(s.At.y); w.Write(s.Half.x); w.Write(s.Half.y); w.Write(s.Gate); }
        private static TownSite ReadSite(BinaryReader r) => new() { Kind = r.ReadString(), At = new Vector2(r.ReadSingle(), r.ReadSingle()), Half = new Vector2(r.ReadSingle(), r.ReadSingle()), Gate = r.ReadSingle() };

        internal static void Write(BinaryWriter w, ushort[] numbers)
        {
            w.Write(numbers.Length);
            var bytes = new byte[numbers.Length * 2];
            System.Buffer.BlockCopy(numbers, 0, bytes, 0, bytes.Length);
            w.Write(bytes);
        }

        internal static ushort[] ReadShorts(BinaryReader r)
        {
            var numbers = new ushort[r.ReadInt32()];
            System.Buffer.BlockCopy(r.ReadBytes(numbers.Length * 2), 0, numbers, 0, numbers.Length * 2);
            return numbers;
        }
    }
}
