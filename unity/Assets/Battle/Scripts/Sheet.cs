// Where each picture is in soldiers.png (written by art/battle/soldiers.py with it).
using System;
using System.Linq;
using UnityEngine;

namespace Game.Battle
{
    public enum Pose { Run, Step, Hit, Down }

    public sealed class Sheet
    {
        [Serializable] private class Part { public string name; public float x, y, w, h, metres, wide, stands; }
        [Serializable] private class File { public Part[] parts; }

        private readonly Part[] parts;
        public readonly int[,] Men = new int[3, 3];             // [kind, view]: front, side, back; archers and cavalry only
        public readonly int[,] Infantry = new int[2, 4];        // [0 goes right, seen from behind; 1 goes left, seen from the front, Pose]
        public readonly bool[,] LooksRight = { { true, true, true }, { true, true, true }, { false, false, true } };
        public readonly int Banner, Arrow, Shadow;
        public readonly int[] Dust;

        public Sheet(string json)
        {
            parts = JsonUtility.FromJson<File>(json).parts;
            string[] kinds = { "infantry", "archer", "cavalry" }, views = { "front", "side", "back" };
            for (var k = 1; k < 3; k++) for (var v = 0; v < 3; v++) Men[k, v] = Find($"{kinds[k]}-{views[v]}");
            string[] ways = { "far", "near" }, poses = { "run", "step", "hit", "down" };
            for (var w = 0; w < 2; w++) for (var p = 0; p < 4; p++) Infantry[w, p] = Find($"infantry-{ways[w]}-{poses[p]}");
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
        /// <summary>Where the feet are, from the left (0) to the right (1) of the picture.</summary>
        public float Stands(int part) => parts[part].stands;
        public Rect Place(int part) => new(parts[part].x, parts[part].y, parts[part].w, parts[part].h);
    }
}
