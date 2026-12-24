// Where each picture is in soldiers.png (written by art/battle/soldiers.py with it).
using System;
using System.Linq;
using UnityEngine;

namespace Game.Battle
{
    public sealed class Sheet
    {
        [Serializable] private class Part { public string name; public float x, y, w, h, metres, wide; }
        [Serializable] private class File { public Part[] parts; }

        private readonly Part[] parts;
        public readonly int[,] Men = new int[3, 3];             // [kind, view]: front, side, back
        public readonly bool[,] LooksRight = { { true, true, true }, { true, true, true }, { false, false, true } };
        public readonly int Banner, Arrow, Shadow;
        public readonly int[] Dust;

        public Sheet(string json)
        {
            parts = JsonUtility.FromJson<File>(json).parts;
            string[] kinds = { "infantry", "archer", "cavalry" }, views = { "front", "side", "back" };
            for (var k = 0; k < 3; k++) for (var v = 0; v < 3; v++) Men[k, v] = Find($"{kinds[k]}-{views[v]}");
            (Banner, Arrow, Shadow) = (Find("banner"), Find("arrow"), Find("shadow"));
            Dust = new[] { Find("dust-0"), Find("dust-1"), Find("dust-2") };
        }

        private int Find(string name)
        {
            var i = Array.FindIndex(parts, p => p.name == name);
            return i >= 0 ? i : throw new ArgumentException($"soldiers.json has no {name}: {string.Join(", ", parts.Select(p => p.name))}");
        }

        public float Metres(int part) => parts[part].metres;
        public float WidthPerHeight(int part) => parts[part].wide / parts[part].metres;
        public Rect Place(int part) => new(parts[part].x, parts[part].y, parts[part].w, parts[part].h);
    }
}
