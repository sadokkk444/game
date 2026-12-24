// What the battle close-up shows (#106): two sides and how it ends. The screens fill it from a Battle of the round's results.
using System;
using UnityEngine;

namespace Game.Battle
{
    [Serializable]
    public struct BattleSide
    {
        public Color Colour;
        public int Infantry, Archers, Cavalry;     // units in the fight
        [Range(0, 1)] public float Lost;           // the part of them that falls

        public readonly int Units => Infantry + Archers + Cavalry;
    }

    [Serializable]
    public struct BattlePlay
    {
        public BattleSide Near;                    // the side the camera stands behind: the player's own, or else the attacker
        public BattleSide Far;
        public bool NearWins;
        public int Seed;                           // the same seed always gives the same fight

        public static BattlePlay Example => new()
        {
            Near = new BattleSide { Colour = new Color32(0x1f, 0x6f, 0xe5, 255), Infantry = 4, Archers = 2, Cavalry = 2, Lost = .35f },
            Far = new BattleSide { Colour = new Color32(0xd8, 0x23, 0x2f, 255), Infantry = 4, Archers = 1, Cavalry = 1, Lost = .75f },
            NearWins = true, Seed = 5,
        };
    }
}
