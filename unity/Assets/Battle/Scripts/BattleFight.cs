// Who stands where at each moment of the close-up. Everything follows from the seed and the time, with nothing remembered from
// one frame to the next: any moment can be drawn on its own, for the pictures, the tests and Skip.
using System.Collections.Generic;
using UnityEngine;

namespace Game.Battle
{
    public enum Kind { Infantry, Archer, Cavalry }

    /// <summary>One picture to draw: which part of the sheet, where, how big, and how it leans.</summary>
    public struct Figure
    {
        public int Part;
        public Vector3 At;           // the feet, or the middle for dust and arrows
        public float Size, Lean;     // metres high; degrees, to the right
        public float Alpha, Bright;
        public bool Flip, Flat;      // Flat: lies on the ground (a shadow)
        public bool Down;            // a fallen soldier
        public Vector3 Along;        // an arrow's direction, or zero
        public int Side;             // whose colour: 0 near, 1 far, -1 none
    }

    public sealed class BattleFight
    {
        public const float Seconds = 6f, Meet = 2.2f, Turn = 4.1f;     // the whole scene; the lines meet; one side gives way

        private const int Volleys = 4;
        private const float VolleyEvery = .85f;
        private const int FiguresPerUnit = 8, MostFigures = 72;
        private static readonly Vector3 Middle = new(2.4f, 0, 25f);
        private static readonly Vector3 Ahead = new Vector3(.80f, 0, .60f);          // from the near side to the far side
        private static readonly Vector3 Along = new(.60f, 0, -.80f);                 // the line the two sides meet on

        private struct Man
        {
            public Kind Kind; public int Side;
            public Vector3 Start, Front;
            public float Phase, Arrive, Falls, Size, Shoots;
            public bool Banner;
        }

        private readonly List<Man> men = new();
        private readonly List<(Vector3 At, float Born, float Size, Vector3 Drift, int Part)> dust = new();
        private readonly List<(Vector3 From, Vector3 To, float Shot, float Flight)> arrows = new();
        private readonly Sheet sheet;
        private readonly bool nearWins;

        public int Men => men.Count;

        public BattleFight(BattlePlay play, Sheet sheet)
        {
            this.sheet = sheet;
            nearWins = play.NearWins;
            var random = new System.Random(play.Seed);
            float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (var side = 0; side < 2; side++)
            {
                var army = side == 0 ? play.Near : play.Far;
                var forward = side == 0 ? Ahead : -Ahead;
                var scale = Mathf.Min(FiguresPerUnit, MostFigures / (float)Mathf.Max(1, army.Units));
                int foot = Mathf.RoundToInt(army.Infantry * scale), bows = Mathf.RoundToInt(army.Archers * scale), horses = Mathf.RoundToInt(army.Cavalry * scale * .5f);
                var perRow = Mathf.Max(5, Mathf.CeilToInt(foot / 4f));
                for (var i = 0; i < foot + bows + horses; i++)
                {
                    var man = new Man { Side = side, Phase = R(0, 6.28f), Size = R(.95f, 1.06f), Falls = float.MaxValue };
                    if (i < foot)
                    {
                        int row = i / perRow, inRow = Mathf.Min(perRow, foot - row * perRow);
                        var across = (i % perRow - (inRow - 1) / 2f) * 1.3f + R(-.42f, .42f) + (row % 2) * .65f;
                        man.Kind = Kind.Infantry;
                        man.Front = Middle + Along * across - forward * (.7f + row * 1.35f + R(-.45f, .45f));
                        man.Start = man.Front - forward * (7.2f + R(-.7f, .7f));
                        man.Arrive = Meet + row * .12f + R(-.1f, .25f);
                        man.Banner = (row == 1 && i % perRow == perRow / 2) || (row == 2 && i % perRow == 1) || (row == 3 && side == 1 && i % perRow == perRow - 2);
                    }
                    else if (i < foot + bows)
                    {
                        var k = i - foot;
                        man.Kind = Kind.Archer;
                        man.Front = man.Start = Middle + Along * ((k - (bows - 1) / 2f) * 1.6f + (side == 0 ? 1.5f : -1.5f)) - forward * (9.6f + (k % 2) * 1.4f + R(-.3f, .3f));
                        man.Arrive = 0;
                        man.Shoots = .35f + R(0, .35f);
                    }
                    else
                    {
                        var k = i - foot - bows;
                        man.Kind = Kind.Cavalry;
                        var wing = (side == 0 ? -1 : 1) * (perRow * .55f + 1.2f + (k % 2) * 1.7f);
                        man.Front = Middle + Along * wing - forward * (-1.2f + (k / 2) * 2.1f + R(-.4f, .4f));
                        man.Start = man.Front - forward * (13f + R(-1, 1)) - Along * wing * .25f;
                        man.Arrive = Meet - .35f + (k / 2) * .2f + R(-.1f, .1f);
                    }
                    var archer = man.Kind == Kind.Archer;
                    if (!archer && !man.Banner && random.NextDouble() < army.Lost * (foot + bows + horses) / Mathf.Max(1f, foot + horses)) man.Falls = R(Meet + .25f, Turn + .3f);
                    men.Add(man);
                    if (archer)
                        for (var volley = 0; volley < Volleys; volley++)
                        {
                            var hit = Middle + Along * R(-6, 6) + forward * R(1.5f, 6f);
                            arrows.Add((man.Start + new Vector3(side == 0 ? .6f : -.8f, 1.8f, 0), hit, man.Shoots + volley * VolleyEvery, 1.1f + R(-.1f, .15f)));
                        }
                    if (man.Kind == Kind.Cavalry)
                        for (var p = 0; p < 14; p++)
                        {
                            var t = man.Arrive * p / 14f;
                            dust.Add((Walk(man, t) + new Vector3(R(-.4f, .4f), R(.2f, .5f), R(-.2f, .3f)), t, R(1.8f, 3.4f), -forward * .5f + Vector3.up * R(.2f, .5f), random.Next(3)));
                        }
                }
            }
            for (var p = 0; p < 90; p++)
                dust.Add((Middle + Along * R(-11, 11) + Ahead * R(-1.8f, 1.8f) + Vector3.up * R(.1f, .6f), R(Meet - .5f, Turn + .8f), R(2f, 4.6f), new Vector3(R(-.5f, .3f), R(.2f, .7f), 0), random.Next(3)));
        }

        private static Vector3 Walk(in Man man, float t)
        {
            if (man.Arrive <= 0) return man.Start;
            var k = Mathf.Clamp01(t / man.Arrive);
            return Vector3.LerpUnclamped(man.Start, man.Front, man.Kind == Kind.Cavalry ? k * (.65f + .35f * k) : k);
        }

        /// <summary>Everything to draw at a moment, in no order. <paramref name="eye"/> is the camera's place.</summary>
        public void At(float t, Vector3 eye, List<Figure> into)
        {
            into.Clear();
            foreach (var man in men) Draw(man, t, eye, into);
            foreach (var (from, to, shot, flight) in arrows)
            {
                var k = (t - shot) / flight;
                if (k is < 0 or > 1.12f) continue;
                Vector3 Path(float q) => Vector3.Lerp(from, to, q) + Vector3.up * (4 * 4.2f * q * (1 - q));
                var q = Mathf.Min(k, 1);
                into.Add(new Figure { Part = sheet.Arrow, At = Path(q), Along = (Path(q + .02f) - Path(q - .02f)).normalized, Size = 1.05f, Alpha = 1, Bright = 1, Side = -1 });
            }
            foreach (var (at, born, size, drift, part) in dust)
            {
                var age = (t - born) / 1.9f;
                if (age is < 0 or > 1) continue;
                into.Add(new Figure { Part = sheet.Dust[part], At = at + drift * (age * 1.9f) + Vector3.up * (size * .3f), Size = size * (.6f + .9f * Mathf.Sqrt(age)), Lean = (part - 1) * 40 * age,
                    Alpha = Mathf.Min(1, age * 7) * (1 - age) * 1.05f, Bright = 1, Side = -1 });
            }
        }

        private void Draw(in Man man, float t, Vector3 eye, List<Figure> into)
        {
            var forward = man.Side == 0 ? Ahead : -Ahead;
            var won = (man.Side == 0) == nearWins;
            var at = Walk(man, t);
            var walking = t < man.Arrive;
            var heading = forward;
            float lean = 0, alpha = 1, up = 0, bright = 1;
            var falling = t - man.Falls;
            var foot = man.Kind != Kind.Cavalry;
            var pose = Mathf.Sin(t * 9 + man.Phase) > 0 ? Pose.Run : Pose.Step;  // two steps, one after the other
            if (falling > 0 && foot)                                            // leans over, then lies where he fell
            {
                var k = Mathf.Clamp01(falling / .28f);
                pose = k < 1 ? Pose.Hit : Pose.Down;
                lean = k < 1 ? (man.Side == 0 ? 38 : 30) * k * k : 0;
                at += Vector3.right * (.35f * k);
                up = k < 1 ? 0 : -.22f;
            }
            else if (falling > 0)                                               // falls over, then fades into the dust
            {
                var k = Mathf.Clamp01(falling / .45f);
                lean = (man.Side == 0 ? -1 : 1) * 84 * k * k;
                at -= forward * (.7f * k);
                alpha = 1 - Mathf.Clamp01((falling - .9f) / .7f);
                bright = 1 - .25f * k;
                if (alpha <= 0) return;
            }
            else if (walking)
            {
                var step = t * (man.Kind == Kind.Cavalry ? 15 : 9) + man.Phase;
                if (foot) (up, lean) = (Mathf.Abs(Mathf.Sin(step)) * .06f, Mathf.Sin(step) * 1.5f);
                else (up, lean) = (Mathf.Abs(Mathf.Sin(step)) * (man.Kind == Kind.Cavalry ? .2f : .07f), Mathf.Sin(step) * (man.Kind == Kind.Cavalry ? 5 : 2.5f) + (man.Side == 0 ? 4 : -4));
            }
            else if (man.Kind == Kind.Archer)                                   // aims, shoots, takes the next arrow
            {
                var since = t - man.Shoots;
                var last = since > (Volleys - 1) * VolleyEvery;
                pose = since >= 0 && (last || since % VolleyEvery < .38f) ? Pose.Shot : Pose.Aim;
                lean = (man.Side == 0 ? 0 : 7) + (pose == Pose.Shot ? 0 : Mathf.Sin(t * 5 + man.Phase) * .7f);
            }
            else if (t < Turn)                                                                        // the fight: short pushes forward
            {
                var beat = Mathf.Sin((t - man.Arrive) * 7.5f + man.Phase);
                at += forward * (Mathf.Max(0, beat) * .55f - .15f);
                lean = (man.Side == 0 ? 1 : -1) * beat * (foot ? 3 : 8);
                pose = beat > .1f ? Pose.Hit : Pose.Step;
            }
            var after = t - Turn - Mathf.Abs(Mathf.Sin(man.Phase)) * .35f;
            if (falling <= 0 && after > 0)
            {
                var step = t * 10 + man.Phase;
                if (won && man.Kind == Kind.Archer) after = 1.6f;                // the archers stay where they are
                else if (won) at += forward * (Mathf.Min(after, 1.6f) * 1.3f);
                if (!won) { at -= forward * (after * after * 1.1f + after * 1.6f); heading = -forward; pose = Mathf.Sin(step) > 0 ? Pose.Run : Pose.Step; }
                if (!won || after < 1.6f) { up = Mathf.Abs(Mathf.Sin(step)) * .1f; lean = Mathf.Sin(step) * 3; }
                else up = Mathf.Abs(Mathf.Sin(t * 6 + man.Phase)) * .16f;       // the winners cheer
                if (won && after >= 1.6f && man.Kind == Kind.Infantry) pose = Pose.Step;
            }
            // which of the three pictures: how the man is turned, seen from the camera
            var look = at - eye; look.y = 0;
            var turn = Vector3.SignedAngle(look, heading, Vector3.up);          // 0 = we see his back, 90 = he looks right
            var side = Mathf.Abs(turn);
            var view = side < 48 ? 2 : side > 128 ? 0 : 1;
            var right = turn > 0;
            var part = foot ? sheet.Foot(man.Kind, heading.x > 0, pose) : sheet.Cavalry[view];
            var flip = !foot && sheet.CavalryLooksRight[view] != right;
            var shadow = man.Kind == Kind.Cavalry ? 4.2f : 2.6f;
            into.Add(new Figure { Part = sheet.Shadow, At = at + new Vector3(-.25f, .02f, -.05f), Size = shadow, Alpha = alpha * .95f, Bright = 1, Flat = true, Side = -1 });
            into.Add(new Figure { Part = part, At = at + Vector3.up * up, Size = sheet.Metres(part) * man.Size, Lean = lean, Alpha = alpha, Bright = bright, Flip = flip, Down = falling > 0, Side = man.Side });
            if (man.Banner)
                into.Add(new Figure { Part = sheet.Banner, At = at + new Vector3(.35f, up, .05f), Size = sheet.Metres(sheet.Banner) * (.82f + .1f * Mathf.Sin(man.Phase)), Lean = lean * .5f + Mathf.Sin(t * 2.4f + man.Phase) * 3, Alpha = alpha, Bright = bright, Flip = man.Side == 0, Side = man.Side });
        }
    }
}
