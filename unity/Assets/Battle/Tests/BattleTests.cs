using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Battle.Tests
{
    public class BattleTests
    {
        private static Sheet Sheet => new(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Battle/Data/soldiers.json").text);

        private static List<Figure> At(BattleFight fight, float t)
        {
            var list = new List<Figure>();
            fight.At(t, list);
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
                    var far = ray.y < 0 ? Mathf.Min(-place.y / ray.y, (BattleStage.WallAt - place.z) / ray.z) : (BattleStage.WallAt - place.z) / ray.z;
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
            int Standing(float t, int side) => At(fight, t).Count(f => f.Side == side && !f.Down);
            int winner = nearWins ? 0 : 1;
            Assert.That(Standing(BattleFight.Seconds, winner), Is.GreaterThan(Standing(0, winner) / 2));
            Assert.That(Standing(BattleFight.Seconds, 1 - winner), Is.LessThan(Standing(0, 1 - winner) / 2));
        }

        [Test]
        public void TheBarEndsWithTheWinner([Values(true, false)] bool nearWins)
        {
            var play = BattlePlay.Example;
            play.NearWins = nearWins;
            Assert.That(BattleHud.Left(play, true, 0), Is.EqualTo(8));
            Assert.That(BattleHud.Left(play, false, 0), Is.EqualTo(6));
            Assert.That(BattleHud.Left(play, nearWins, BattleFight.Seconds), Is.GreaterThan(0));
            Assert.That(BattleHud.Left(play, !nearWins, BattleFight.Seconds), Is.Zero);
        }

        [Test]
        public void TheSoundsFollowTheBattle()
        {
            var play = BattlePlay.Example;
            Assert.That(BattleStage.Cues(play).Select(c => c.Name), Is.EqualTo(new[] { "march", "battle", "battle-won" }));
            Assert.That(BattleStage.Cues(play).Select(c => c.At), Is.Ordered);
            play.NearWins = false;
            Assert.That(BattleStage.Cues(play).Last().Name, Is.EqualTo("battle-lost"));
            play.Mine = false;                              // somebody else's battle is neither won nor lost
            Assert.That(BattleStage.Cues(play).Select(c => c.Name), Is.EqualTo(new[] { "march", "battle" }));
        }

        [Test]
        public void AFingerOnSkipEndsTheScene([Values(true, false)] bool arabic)
        {
            EditorSceneManager.OpenScene("Assets/Battle/Battle.unity");
            var stage = Object.FindFirstObjectByType<BattleStage>();
            var play = BattlePlay.Example;
            play.Arabic = arabic;
            var ended = 0;
            stage.Done += () => ended++;
            stage.Show(play);
            var texture = new RenderTexture(1280, 720, 24);
            stage.Hud.RenderTo(texture);                    // gives the panel a size
            var update = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility")
                .GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                .First(m => m.Name == "UpdatePanels" && m.GetParameters().Length == 0);
            for (var i = 0; i < 3; i++) update.Invoke(null, null);

            var skip = stage.Hud.Root.Q("skip");
            Assert.That(skip.worldBound.height, Is.GreaterThanOrEqualTo(48), "big enough for a finger");
            var place = skip.worldBound.center;
            var touched = skip.panel.Pick(place);
            Assert.That(touched, Is.EqualTo(skip), "something lies over Skip");
            Send<PointerDownEvent>(touched, EventType.MouseDown, place);
            Assert.That(stage.Playing);
            Send<PointerUpEvent>(touched, EventType.MouseUp, place);
            Assert.That(stage.Playing, Is.False);
            Assert.That(ended, Is.EqualTo(1));
            Object.DestroyImmediate(texture);
        }

        private static void Send<T>(VisualElement to, EventType type, Vector2 place) where T : PointerEventBase<T>, new()
        {
            using var e = PointerEventBase<T>.GetPooled(new Event { type = type, mousePosition = place, button = 0, clickCount = 1 });
            e.target = to;
            to.SendEvent(e);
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
