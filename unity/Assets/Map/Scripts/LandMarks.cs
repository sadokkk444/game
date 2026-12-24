// The match, drawn on the lands: who owns each one, which ones may be chosen now, and the chosen one (Shaders/Marks.shader). Each
// land has its own material, so that a change touches one land only. MapDressing makes it when the map loads; MapView says what
// to show.
using System.Collections.Generic;
using UnityEngine;

namespace Game.Map
{
    public sealed class LandMarks
    {
        private const float OwnerSeconds = 0.6f, LookSeconds = 0.18f;   // how long a change takes
        private static readonly int OwnerId = Shader.PropertyToID("_Owner"), LookId = Shader.PropertyToID("_Look");

        private sealed class Mark
        {
            public Material Material;
            public Color Owner, OwnerNow;
            public Vector3 Look, LookNow;   // open to choose, chosen, in the background
        }

        private readonly Dictionary<string, Mark> marks = new();

        internal void Add(string land, Material material) => marks[land] = new Mark { Material = material };

        /// <summary>The land's owner in their colour, or nobody (null).</summary>
        public void Own(string land, Color? colour)
        {
            if (!marks.TryGetValue(land, out var mark)) return;
            // A land that loses its owner fades out in the old colour, and a new owner's colour comes in from nothing.
            var next = colour ?? new Color(mark.Owner.r, mark.Owner.g, mark.Owner.b, 0);
            if (colour != null) next.a = 1;
            if (mark.OwnerNow.a == 0) mark.OwnerNow = new Color(next.r, next.g, next.b, 0);
            mark.Owner = next;
        }

        /// <summary>How the land looks: open to choose, chosen, or in the background while others may be chosen.</summary>
        public void Look(string land, bool open, bool chosen, bool background)
        {
            if (marks.TryGetValue(land, out var mark)) mark.Look = new Vector3(open ? 1 : 0, chosen ? 1 : 0, background ? 1 : 0);
        }

        /// <summary>Moves what is seen towards what was asked, a little each frame.</summary>
        public void Step(float seconds)
        {
            foreach (var mark in marks.Values)
            {
                if (mark.OwnerNow == mark.Owner && mark.LookNow == mark.Look) continue;
                mark.OwnerNow = Vector4.MoveTowards(mark.OwnerNow, mark.Owner, seconds / OwnerSeconds);
                mark.LookNow = Vector3.MoveTowards(mark.LookNow, mark.Look, seconds / LookSeconds);
                mark.Material.SetColor(OwnerId, mark.OwnerNow);
                mark.Material.SetVector(LookId, mark.LookNow);
            }
        }
    }
}
