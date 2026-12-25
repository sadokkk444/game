// Where each picture is in soldiers.png (written by art/battle/soldiers.py with it).
using System;
using System.Linq;
using UnityEngine;

namespace Game.Battle
{
    public enum Pose { Run, Step, Hit, Down, Aim, Shot }

    public sealed class Sheet
    {
        [Serializable] private class Part { public string name; public float x, y, w, h, metres, wide, stands; }
        [Serializable] private class File { public Part[] parts; }

        private readonly Part[] parts;
        private readonly int[,,] men = new int[3, 2, 6];        // [Kind; goes right and seen from behind, goes left and seen from the front; Pose]
        public readonly int Banner, Arrow, Shadow;
        public readonly int[] Dust;

        public Sheet(string json)
        {
            parts = JsonUtility.FromJson<File>(json).parts;
            string[] kinds = { "infantry", "archer", "cavalry" }, ways = { "far", "near" }, poses = { "run", "step", "hit", "down", "aim", "shot" };
            for (var k = 0; k < 3; k++)
                for (var w = 0; w < 2; w++)
                    for (var p = 0; p < 6; p++)
                        men[k, w, p] = p < 2 || p < 4 == (k != (int)Kind.Archer) ? Find($"{kinds[k]}-{ways[w]}-{poses[p]}") : -1;
            (Banner, Arrow, Shadow) = (Find("banner"), Find("arrow"), Find("shadow"));
            Dust = new[] { Find("dust-0"), Find("dust-1"), Find("dust-2") };
        }

        private int Find(string name)
        {
            var i = Array.FindIndex(parts, p => p.name == name);
            return i >= 0 ? i : throw new ArgumentException($"soldiers.json has no {name}: {string.Join(", ", parts.Select(p => p.name))}");
        }

        public int Man(Kind kind, bool right, Pose pose) => men[(int)kind, right ? 0 : 1, (int)pose];
        public float Metres(int part) => parts[part].metres;
        public float WidthPerHeight(int part) => parts[part].wide / parts[part].metres;
        /// <summary>Where the feet are, from the left (0) to the right (1) of the picture.</summary>
        public float Stands(int part) => parts[part].stands;
        public Rect Place(int part) => new(parts[part].x, parts[part].y, parts[part].w, parts[part].h);
    }
}
