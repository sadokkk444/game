using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Battle.Tests
{
    public class BattleTests
    {
        private static Sheet Sheet => new(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Battle/Data/soldiers.json").text);

        private static List<Figure> At(BattleFight fight, float t)
        {
            var list = new List<Figure>();
            fight.At(t, BattleStage.CameraAt(t, 16 / 9f).Place, list);
            return list;
        }

        [Test]
        public void TheCameraNeverSeesPastThePainting([Values(1.6f, 16 / 9f, 20 / 9f, 22 / 9f)] float aspect)
        {
            var painted = BattleStage.PaintedFrom();
            for (var t = 0f; t <= BattleFight.Seconds; t += .1f)
            {
                var (place, turn, fov) = BattleStage.CameraAt(t, aspect);
                foreach (var corner in new[] { new Vector2(-1, -1), new(1, -1), new(-1, 1), new(1, 1) })
                {
                    var up = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
                    var ray = turn * new Vector3(corner.x * up * aspect, corner.y * up, 1);
                    var far = ray.y < 0 ? Mathf.Min(-place.y / ray.y, (46 - place.z) / ray.z) : (46 - place.z) / ray.z;
                    var p = painted * new Vector4(place.x + ray.x * far, place.y + ray.y * far, place.z + ray.z * far, 1);
                    Assert.That(p.w, Is.GreaterThan(0));
                    Assert.That(Mathf.Abs(p.x / p.w), Is.LessThanOrEqualTo(1), $"left or right at {t:0.0} s, corner {corner}");
                    Assert.That(Mathf.Abs(p.y / p.w), Is.LessThanOrEqualTo(1), $"top or bottom at {t:0.0} s, corner {corner}");
                }
            }
        }

        [Test]
        public void TheSameSeedGivesTheSameFight()
        {
            var a = At(new BattleFight(BattlePlay.Example, Sheet), 3.3f);
            var b = At(new BattleFight(BattlePlay.Example, Sheet), 3.3f);
            Assert.That(a, Is.EqualTo(b));
        }

        [Test]
        public void TheLosersGoAndTheWinnersStay([Values(true, false)] bool nearWins)
        {
            var play = BattlePlay.Example;
            play.NearWins = nearWins;
            (play.Near.Lost, play.Far.Lost) = nearWins ? (.2f, .9f) : (.9f, .2f);
            var fight = new BattleFight(play, Sheet);
            int Standing(float t, int side) => At(fight, t).Count(f => f.Side == side && Mathf.Abs(f.Lean) < 30);
            int winner = nearWins ? 0 : 1;
            Assert.That(Standing(BattleFight.Seconds, winner), Is.GreaterThan(Standing(0, winner) / 2));
            Assert.That(Standing(BattleFight.Seconds, 1 - winner), Is.LessThan(Standing(0, 1 - winner) / 2));
        }

        [Test]
        public void SmallAndHugeArmiesFit()
        {
            foreach (var units in new[] { 0, 1, 3, 200 })
            {
                var play = BattlePlay.Example;
                (play.Far.Infantry, play.Far.Archers, play.Far.Cavalry) = (units, units / 3, units / 3);
                var fight = new BattleFight(play, Sheet);
                Assert.That(fight.Men, Is.LessThan(160));
                for (var t = 0f; t <= BattleFight.Seconds; t += .25f)
                    foreach (var f in At(fight, t)) Assert.That(float.IsFinite(f.At.x + f.At.y + f.At.z + f.Size + f.Lean + f.Alpha), $"{units} units at {t}");
            }
        }
    }
}
