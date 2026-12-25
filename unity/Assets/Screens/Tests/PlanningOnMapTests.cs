// Planning on the 3D map (#148), played on the screens with the recorded match: the camera comes down on the player's capital, a tap on the
// small map goes to that town, fingers move and zoom the map, and nothing stands on a land the player doesn't see. No graphics and no server
// needed, so it runs with every play mode test:
//   Unity.exe -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter Game.Screens.Tests.PlanningOnMapTests
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Client;
using Game.Map;
using Game.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.Screens.Tests
{
    public sealed class PlanningOnMapTests
    {
        private readonly List<string> errors = new();
        private GameClient client;
        private VisualElement planning, touch;

        private static MapView Map => MapView.Instance;
        private MatchStateView State => client.View.State;
        private List<string> Mine => State.Governorates.Where(g => g.Value.Owner == client.MyId).Select(g => g.Key).ToList();
        private string InPanel => planning.Q("lands").Q<Label>(className: "map-land").text;

        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator ThePlayerLooksOnlyOverTheirOwnLandsAndGoesFromTownToTown()
        {
            Application.logMessageReceived += OnLog;
            var (screen, picture) = (new RenderTexture(1600, 720, 24), new RenderTexture(1600, 720, 24));
            try
            {
                client = Kit.FreshClient();
                yield return Kit.LoadBoot();
                Assert.IsTrue(client.PlayingRecording, "the test recording is not playing");
                ScreensController.Instance.RenderTo(screen);
                yield return Kit.MapReady();
                Map.Camera.targetTexture = picture;
                planning = Kit.Screen("planning");
                touch = planning.Q("touch");
                yield return NextPlanning();

                // Down on the capital, and the panel is for it.
                var capital = State.Players.First(p => p.Id == client.MyId).Capital;
                Assert.IsNotNull(capital);
                Assert.AreEqual(capital, Map.Current);
                yield return Kit.MapRests();
                Assert.AreEqual(Words.Land(capital), InPanel);
                var free = MapStage.ToMap(touch, planning.Q("free").worldBound);
                foreach (var place in new[] { Map.NameOf(capital), Map.NumberOf(capital) }) Assert.IsTrue(free.Contains(place), $"{place} is under a panel: the map is free in {free}");

                // Towns and armies stand where the server gives the exact army, and nowhere else.
                var dressing = Object.FindFirstObjectByType<MapDressing>();
                foreach (var (land, now) in State.Governorates)
                    Assert.AreEqual(now.Owner != null && now.Units != null, dressing.LifeOf(land) != null, $"a town on {land}");
                CollectionAssert.IsSubsetOf(Mine, State.Governorates.Keys.Where(land => dressing.LifeOf(land) != null));
                Assert.AreEqual(Mine.Count, planning.Query(className: "town-dot").ToList().Count(d => !d.ClassListContains("hidden")), "the towns on the small map");

                // From town to town on the small map.
                foreach (var land in Mine)
                {
                    Kit.TapTown(land);
                    Assert.AreEqual(land, Map.Current);
                    yield return Kit.MapRests();
                    Assert.AreEqual(Words.Land(land), InPanel);
                    Assert.IsTrue(free.Contains(Map.NumberOf(land)), $"the army of {land} is under a panel");
                    var signs = planning.Q("signs").Children().ToList();   // a name, its number, the next name...
                    for (var i = 0; i < signs.Count; i += 2)
                        if (signs[i].resolvedStyle.visibility == Visibility.Visible && signs[i + 1].resolvedStyle.visibility == Visibility.Visible)
                            Assert.IsFalse(signs[i].worldBound.Overlaps(signs[i + 1].worldBound), $"a name over its army's number, looking at {land}");
                }
                Assert.IsTrue(planning.Q("hint").ClassListContains("hidden"), "the hint goes with the first touch");

                // A finger moves the map with it, and never off the player's lands.
                var (middle, before) = (free.center, Map.Camera.transform.position);
                Finger(TouchPhase.Began, middle);
                for (var i = 1; i <= 6; i++) { Finger(TouchPhase.Moved, middle + new Vector2(0.02f, 0) * i); yield return null; }
                Assert.That(Map.Camera.transform.position.x, Is.LessThan(before.x - 0.05f), "the map goes right with the finger, so the camera goes left");
                Finger(TouchPhase.Ended, middle + new Vector2(0.12f, 0));
                yield return Kit.MapRests();
                foreach (var way in new[] { new Vector2(0.3f, 0), new Vector2(0, 0.3f), new Vector2(-0.3f, 0), new Vector2(0, -0.3f) })
                {
                    for (var k = 0; k < 4; k++)
                    {
                        Finger(TouchPhase.Began, middle - way / 2);
                        for (var i = 1; i <= 6; i++) { Finger(TouchPhase.Moved, middle - way / 2 + way * i / 6); yield return null; }
                        Finger(TouchPhase.Ended, middle + way / 2);
                    }
                    yield return Kit.MapRests();
                    CollectionAssert.Contains(Mine, Map.LandAt(free.center), $"the middle after dragging {way}");
                }
                CollectionAssert.Contains(Mine, Map.Current);

                // Two fingers bring it nearer and further.
                float Pinch(float from, float to)
                {
                    for (var f = 0; f < 2; f++) Finger(TouchPhase.Began, middle + new Vector2(f == 0 ? -from : from, 0), f);
                    for (var i = 1; i <= 5; i++)
                    for (var f = 0; f < 2; f++) Finger(TouchPhase.Moved, middle + new Vector2(f == 0 ? -1 : 1, 0) * Mathf.Lerp(from, to, i / 5f), f);
                    for (var f = 0; f < 2; f++) Finger(TouchPhase.Ended, middle + new Vector2(f == 0 ? -to : to, 0), f);
                    Map.Step(0);
                    return Map.Camera.orthographicSize;
                }
                float far = Pinch(0.15f, 0.05f), near = Pinch(0.05f, 0.1f);
                Assert.AreEqual(2, far / near, 0.12f, "fingers twice as far apart show half as much");
                yield return Kit.MapRests();

                // A tap on another's land says what is known of it, and the camera stays.
                var other = false;
                foreach (var land in Mine)
                {
                    Kit.TapTown(land);
                    Pinch(0.15f, 0.05f);
                    yield return Kit.MapRests();
                    for (var i = 0; i < 400 && !other; i++)
                    {
                        var point = free.min + Vector2.Scale(free.size, new Vector2((i % 20 + 0.5f) / 20, (i / 20 + 0.5f) / 20));
                        var there = Map.LandAt(point);
                        if (there == null || Mine.Contains(there)) continue;
                        var stays = Map.Current;
                        Tap(point);
                        yield return null;
                        Assert.AreEqual(Words.Land(there), InPanel);
                        Assert.AreEqual(there, Map.Chosen, "it has an outline");
                        Assert.IsEmpty(planning.Q("lands").Query<Button>().ToList(), "nothing can be ordered there");
                        Assert.AreEqual(stays, Map.Current);
                        Assert.IsFalse(Map.Moving);
                        other = true;
                    }
                    if (other) break;
                }
                Assert.IsTrue(other, "no other land in view from any town");
                Kit.TapTown(capital);
                yield return Kit.MapRests();
                Assert.AreEqual(Words.Land(capital), InPanel);
                Assert.IsNull(Map.Chosen);

                // The next round it is still over the land it looked at.
                var last = Mine.Last();
                Kit.TapTown(last);
                yield return Kit.MapRests();
                var view = Map.Camera.transform.position;
                while (client.Step == Step.Planning) client.NextRecordedMessage();
                yield return null;
                Assert.IsFalse(Map.Camera.enabled, "the results cover the map: it must not be drawn");
                yield return NextPlanning();
                if (Mine.Contains(last))
                {
                    Assert.AreEqual(last, Map.Current);
                    Assert.IsFalse(Map.Moving);
                    Assert.That((Map.Camera.transform.position - view).magnitude, Is.LessThan(0.01f), "the camera stays where it was");
                }
                CollectionAssert.IsEmpty(errors, "errors were logged");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                if (Map != null) Map.Camera.targetTexture = null;
                if (ScreensController.Instance != null) ScreensController.Instance.RenderTo(null);
                screen.Release();
                picture.Release();
                Kit.FreshClient();   // the next test starts the recording from the top
            }
        }

        private IEnumerator NextPlanning()
        {
            for (var i = 0; i < 5000 && !(client.Step == Step.Planning && client.Checked?.Options != null); i++) client.NextRecordedMessage();
            Assert.AreEqual(Step.Planning, client.Step);
            for (var i = 0; i < 4; i++) yield return null;   // the panels are laid out, then the map knows its free part
        }

        // A finger at a point of the screen (0 to 1, from the bottom left).
        private void Finger(TouchPhase phase, Vector2 point, int finger = 0) => Kit.Finger(touch, phase, MapStage.FromMap(touch, point), finger);
        private void Tap(Vector2 point) => Kit.Tap(touch, MapStage.FromMap(touch, point));

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
        }
    }

    /// <summary>Pictures of planning on phones and tablets, at both levels of the map, in unity/Logs/Screens/. Only when asked, with graphics:
    ///   Unity.exe -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter Game.Screens.Tests.PlanningPictures</summary>
    [Explicit, Category("Screenshots")]
    public sealed class PlanningPictures
    {
        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator OnPhonesAndTablets()
        {
            var (level, language) = (MapQuality.Now, Texts.Lang);
            var client = Kit.FreshClient();
            yield return Kit.LoadBoot();
            Assert.IsTrue(client.PlayingRecording, "the test recording is not playing");
            var screens = ScreensController.Instance;
            yield return Kit.MapReady();
            var planned = 0;                                       // the third round: some armies have grown and moved
            for (var i = 0; i < 5000 && planned < 3; i++)
            {
                var before = client.Step;
                client.NextRecordedMessage();
                if (client.Step == Step.Planning && before != Step.Planning) planned++;
            }
            for (var i = 0; i < 200 && client.Checked?.Options == null; i++) client.NextRecordedMessage();
            Assert.AreEqual(Step.Planning, client.Step);
            try
            {
                foreach (var (wide, high, use, lang) in new[]
                {
                    (1600, 720, MapQuality.Level.Light, Lang.Ar), (2400, 1080, MapQuality.Level.High, Lang.Ar), (1280, 720, MapQuality.Level.Light, Lang.En), (1024, 768, MapQuality.Level.High, Lang.Ar),
                })
                {
                    var (screen, picture) = (new RenderTexture(wide, high, 24), new RenderTexture(wide, high, 24));
                    MapQuality.Use(use, MapView.Instance.Camera);
                    Texts.Set(lang);
                    screens.RenderTo(screen);
                    MapView.Instance.Camera.targetTexture = picture;
                    screens.Root.style.backgroundImage = Background.FromRenderTexture(picture);
                    for (var i = 0; i < 4; i++) yield return null;
                    foreach (var land in MapView.Instance.Small.Lands.OrderByDescending(l => client.View.State.Governorates[l].Units.Total).Take(2).ToList())
                    {
                        Kit.TapTown(land);
                        yield return Kit.MapRests();
                        yield return new WaitForSecondsRealtime(0.5f);
                        Kit.SaveShot(screen, $"planning-{wide}x{high}-{use}-{land}");
                    }
                    screens.RenderTo(null);
                    MapView.Instance.Camera.targetTexture = null;
                    screen.Release();
                    picture.Release();
                }
            }
            finally
            {
                MapQuality.Use(level, MapView.Instance.Camera);
                Texts.Set(language);
                Kit.FreshClient();
            }
        }
    }
}
