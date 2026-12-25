// The player's own lands on the map (#148): there is room for every town and army, the borders know their two lands, the table of what is
// seen is right, and the camera follows a finger without ever leaving the player's lands.
using System.Collections.Generic;
using System.Linq;
using Game.Map.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Map.Tests
{
    public sealed class OwnLandsTests
    {
        private static MapFile Baked() => MapFile.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(MapBake.File).bytes);

        [Test]
        public void EveryLandHasRoomForItsTownItsCapitalAndTheLargestArmy()
        {
            var file = Baked();
            var grid = file.Grid;
            CollectionAssert.AreEquivalent(grid.Lands.Skip(1), file.Sites.Select(s => s.Land));
            foreach (var land in file.Sites)
            foreach (var (what, site) in new[] { ("town", land.Town), ("capital", land.Capital) })
            {
                Assert.IsTrue(file.Towns.Any(t => t.Kind == site.Kind), $"{land.Land}: no picture of a {site.Kind}");
                Assert.That(Share(site.At, site.Half * Towns.Walls), Is.GreaterThan(0.75f), $"the {what} of {land.Land} stands on its own dry land");
                Assert.AreEqual(land.Land, grid.LandAt(site.At.x, site.At.y), $"the middle of the {what} of {land.Land}");
                for (var army = 1; army <= 3; army++)
                {
                    var men = Towns.Army(site, army);
                    Assert.AreEqual(land.Land, grid.LandAt(men.x, men.y), $"army {army} of the {what} of {land.Land}");
                    Assert.That(grid.SmoothHeight(men.x, men.y), Is.GreaterThan(MapDressing.SeaLevel), $"army {army} of the {what} of {land.Land} stands in the water");
                }
                var hero = Towns.Hero(site, 3);
                Assert.IsNotNull(grid.LandAt(hero.x, hero.y), $"the hero before the {what} of {land.Land}");

                // How much of an oval of ground is on the land itself, and dry.
                float Share(Vector2 middle, Vector2 half)
                {
                    int all = 0, own = 0;
                    for (var y = -1f; y <= 1f; y += 0.125f)
                    for (var x = -1f; x <= 1f; x += 0.125f)
                    {
                        if (x * x + y * y > 1) continue;
                        all++;
                        float px = middle.x + x * half.x, pz = middle.y + y * half.y;
                        if (grid.LandAt(px, pz) == land.Land && grid.SmoothHeight(px, pz) > MapDressing.SeaLevel) own++;
                    }
                    return (float)own / all;
                }
            }
        }

        [Test]
        public void NoArmyLooksAsIfItStoodOnTheRoofsOrHungOverAHill()
        {
            var file = Baked();
            Vector3 On(Vector2 at) => new(at.x, file.Grid.SmoothHeight(at.x, at.y), at.y);
            var wrong = (from land in file.Sites from site in new[] { ("town", land.Town), ("capital", land.Capital) }
                let roofs = Towns.OnRoofs(site.Item2, On) let behind = Towns.Behind(site.Item2, On)
                where roofs > 0.05f || behind > 0.05f select $"{site.Item1} of {land.Land}: {roofs:0.00} on the roofs, {behind:0.00} behind a hill").ToList();
            CollectionAssert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void EveryBorderKnowsTheTwoLandsThatMeetThere()
        {
            var file = Baked();
            var grid = file.Grid;
            var touching = new Dictionary<(string, string), int>();   // how many cells long
            void Meet(string a, string b)
            {
                if (a == null || b == null || a == b) return;
                var pair = Pair(a, b);
                touching[pair] = touching.TryGetValue(pair, out var many) ? many + 1 : 1;
            }
            for (var z = LandGrid.Area.yMin + LandGrid.Cell / 2; z < LandGrid.Area.yMax - LandGrid.Cell; z += LandGrid.Cell)
            for (var x = LandGrid.Area.xMin + LandGrid.Cell / 2; x < LandGrid.Area.xMax - LandGrid.Cell; x += LandGrid.Cell)
            {
                var here = grid.LandAt(x, z);
                Meet(here, grid.LandAt(x + LandGrid.Cell, z));
                Meet(here, grid.LandAt(x, z + LandGrid.Cell));
            }
            var borders = file.Borders.Skip(1).Select(b => Pair(grid.Lands[b.one], grid.Lands[b.other])).ToList();
            CollectionAssert.AllItemsAreUnique(borders);
            CollectionAssert.IsEmpty(borders.Where(b => !touching.ContainsKey(b)), "borders between lands that don't touch");
            CollectionAssert.IsEmpty(touching.Where(t => t.Value > 12).Select(t => t.Key).Except(borders), "lands that touch without a border");
        }

        private static (string, string) Pair(string a, string b) => string.CompareOrdinal(a, b) < 0 ? (a, b) : (b, a);

        [Test]
        public void TheTableOfWhatIsSeenIsWhatTheCameraSees()
        {
            var file = Baked();
            int asked = 0, same = 0;
            for (var i = 0; i < SeenLands.Width * SeenLands.Height; i += 13)
            {
                var at = SeenLands.Middle(i);
                asked++;
                if (file.Seen.At(at) == file.Grid.LandUnder(new Ray(MapView.Place(at), SeenLands.Forward))) same++;
            }
            Assert.That((float)same / asked, Is.GreaterThan(0.995f), $"{same} of {asked}");
            // A place on the ground is seen where Flat says.
            foreach (var land in file.Sites)
                Assert.AreEqual(land.Land, file.Seen.At(SeenLands.Flat(new Vector3(land.Town.At.x, file.Grid.SmoothHeight(land.Town.At.x, land.Town.At.y), land.Town.At.y))), $"the town of {land.Land}");
        }

        [Test]
        public void FromEveryTownTheCameraSeesItWholeWithItsArmy()
        {
            var file = Baked();
            Vector3 On(Vector2 at) => new(at.x, file.Grid.SmoothHeight(at.x, at.y), at.y);
            foreach (var land in file.Sites)
            foreach (var capital in new[] { false, true })
            {
                var site = capital ? land.Capital : land.Town;
                var box = Towns.Seen(site, capital, On);
                var what = $"{land.Land}, capital: {capital}, at {On(site.At)}, its army at {On(Towns.Army(site, 3))}";
                Assert.That(box.height, Is.LessThan(MapCamera.Highest), what);
                Assert.That(box.width, Is.LessThan(MapCamera.Widest), what);
            }
        }

        // ------------------------------------------------------------ the camera, over three lands made for the test

        private static readonly Rect West = new(-8, -1, 3, 3), Between = new(-5, -2, 8, 4), East = new(3, -2, 3, 3);
        private static readonly Rect Town = new(-7, 0, 1.4f, 0.9f), FarTown = new(4, -1, 1.4f, 0.9f);
        private static readonly Rect Free = new(0.05f, 0.15f, 0.7f, 0.75f);   // left free by the panels
        private const float Wide = 20f / 9, Frame = 1f / 60;

        private static SeenLands Table()
        {
            var cells = new byte[SeenLands.Width * SeenLands.Height];
            for (var i = 0; i < cells.Length; i++)
            {
                var at = SeenLands.Middle(i);
                cells[i] = (byte)(West.Contains(at) ? 1 : Between.Contains(at) ? 2 : East.Contains(at) ? 3 : 0);
            }
            return new SeenLands(new[] { null, "west", "between", "east" }, cells);
        }

        private static MapCamera Camera(out SeenLands seen, params string[] mine)
        {
            var camera = new MapCamera(seen = Table());
            camera.Screen(Wide, Free);
            camera.Own(mine);
            camera.Look(null, Vector2.zero, 13);
            camera.Fly("west", camera.Around(Town));
            Rest(camera);
            return camera;
        }

        /// <returns>The seconds until it stands still.</returns>
        private static float Rest(MapCamera camera)
        {
            var time = 0f;
            for (; camera.Moving && time < 10; time += Frame) camera.Step(Frame);
            Assert.IsFalse(camera.Moving, "it never comes to rest");
            return time;
        }

        // A finger that goes a way on the screen, in its heights, over some frames.
        private static void Finger(MapCamera camera, Vector2 way, int frames, bool rests = false)
        {
            camera.Grab();
            for (var i = 0; i < frames; i++) { camera.Drag(way / frames); camera.Step(Frame); }
            for (var i = 0; rests && i < 12; i++) camera.Step(Frame);
            camera.Release();
        }

        private static Vector2 On(MapCamera camera, Vector2 point) => Rect.NormalizedToPoint(camera.View, point);
        private static Vector2 Place(MapCamera camera, Vector2 at) => new((at.x - camera.View.xMin) / camera.View.width, (at.y - camera.View.yMin) / camera.View.height);
        private static void Same(Vector2 expected, Vector2 actual, string what, float off = 0.002f) => Assert.That((expected - actual).magnitude, Is.LessThan(off), $"{what}: {actual} instead of {expected}");

        [Test]
        public void ItComesDownFromTheWholeIslandToTheTown()
        {
            var camera = new MapCamera(Table());
            camera.Screen(Wide, Free);
            camera.Own(new[] { "west", "east" });
            camera.Look(null, new Vector2(0.3f, -0.2f), 13);
            Same(new Vector2(0.3f, -0.2f), camera.Middle, "the middle of the whole island");
            camera.Fly("west", camera.Around(Town));
            Assert.AreEqual("west", camera.Land, "it looks at the land it flies to");
            Vector2 last = camera.Middle;
            var (high, fastest) = (camera.High, 0f);
            var time = 0f;
            for (; camera.Moving; time += Frame)
            {
                camera.Step(Frame);
                fastest = Mathf.Max(fastest, (camera.Middle - last).magnitude / camera.High);
                (last, high) = (camera.Middle, camera.High);
            }
            Assert.That(time, Is.InRange(0.6f, 3.2f), "seconds");
            Assert.That(fastest, Is.LessThan(0.12f), "heights of the screen in one frame: no jump");
            Assert.That(high * Free.height, Is.InRange(MapCamera.Lowest - 0.001f, MapCamera.Highest + 0.001f));
            foreach (var corner in new[] { Town.min, Town.max }) Assert.IsTrue(Free.Contains(Place(camera, corner)), $"a corner of the town is at {Place(camera, corner)}");
            Same(Free.center, Place(camera, Town.center), "the town is in the middle of what the panels leave free");
        }

        [Test]
        public void AFingerMovesItButNeverOffThePlayersLands()
        {
            var camera = Camera(out var seen, "west", "east");
            foreach (var way in new[] { new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1), new Vector2(1, 0), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, -0.9f) })
            {
                camera.Grab();
                for (var i = 0; i < 90; i++)
                {
                    camera.Drag(way * 0.05f);
                    camera.Step(Frame);
                    CollectionAssert.Contains(new[] { "west", "east" }, seen.At(camera.At), $"a finger going {way}");
                }
                camera.Release();
                for (var i = 0; camera.Moving && i < 600; i++)
                {
                    camera.Step(Frame);
                    CollectionAssert.Contains(new[] { "west", "east" }, seen.At(camera.At), $"gliding after a finger going {way}");
                }
            }
        }

        [Test]
        public void TheMapStaysUnderTheFinger()
        {
            var camera = Camera(out _, "west");
            Vector2 finger = new(0.4f, 0.5f), ground = On(camera, finger), way = new(0.12f, -0.08f);
            camera.Grab();
            camera.Drag(way);
            Same(ground, On(camera, finger + new Vector2(way.x / Wide, way.y)), "the ground under the finger");
        }

        [Test]
        public void AThrownMapGlidesAShortWayAndARestedFingerThrowsNothing()
        {
            var camera = Camera(out _, "west", "between", "east");
            Finger(camera, new Vector2(-0.35f, 0), 8);
            var from = camera.At;
            Assert.IsTrue(camera.Moving, "it glides on");
            Assert.That(Rest(camera), Is.LessThan(2f), "seconds");
            var far = (camera.At.x - from.x) / (camera.High * Wide);
            Assert.That(far, Is.InRange(0.03f, 0.46f), "how far it glided, in widths of the screen");

            Finger(camera, new Vector2(-0.35f, 0), 8, rests: true);
            Assert.IsFalse(camera.Moving, "the finger had rested");
        }

        [Test]
        public void WhereItComesToRestIsTheLandItLooksAt()
        {
            var camera = Camera(out _, "west", "between", "east");
            Assert.AreEqual("west", camera.Land);
            for (var i = 0; i < 8; i++) { Finger(camera, new Vector2(-0.6f, 0), 20, rests: true); }
            Assert.AreEqual("between", camera.Land);
            camera.Own(new[] { "west", "east" });
            Assert.IsNull(camera.Land, "it was lost");
            camera.Fly("east", camera.Around(FarTown));
            for (; camera.Moving; camera.Step(Frame)) Assert.IsFalse(camera.FarAway, "a flight between two towns stays near enough to read their names");
            Assert.AreEqual("east", camera.Land);
        }

        [Test]
        public void TwoFingersZoomAroundThemselvesBetweenTheNearestAndTheFurthest()
        {
            var camera = Camera(out _, "west");
            var point = new Vector2(0.45f, 0.6f);
            foreach (var times in new[] { 1.1f, 0.93f, 1.05f })
            {
                var ground = On(camera, point);
                camera.Zoom(times, point);
                Same(ground, On(camera, point), $"the ground between the fingers, zooming {times}", 0.08f);   // a cell of the table when it is held at the edge
            }
            for (var i = 0; i < 40; i++) camera.Zoom(0.9f, point);
            Assert.AreEqual(MapCamera.Lowest / Free.height, camera.High, 0.001f);
            for (var i = 0; i < 40; i++) camera.Zoom(1.1f, point);
            Assert.AreEqual(MapCamera.Highest / Free.height, camera.High, 0.001f);
        }

        [Test]
        public void OnANarrowScreenItGoesFarEnoughToSeeTheWholeTown()
        {
            var camera = new MapCamera(Table());
            camera.Screen(4f / 3, new Rect(0.26f, 0.16f, 0.44f, 0.75f));
            camera.Own(new[] { "west" });
            var (_, high) = camera.Around(new Rect(-8, -1, MapCamera.Widest, 1));
            Assert.That(high * 4 / 3 * 0.44f, Is.GreaterThan(MapCamera.Widest - 0.001f), "map units from side to side of the free part");
        }

        [Test]
        public void APanelThatChangesDoesNotMoveThePicture()
        {
            var camera = Camera(out _, "west");
            var before = camera.View;
            camera.Screen(Wide, new Rect(0.3f, 0.2f, 0.4f, 0.6f));
            Same(before.min, camera.View.min, "the lower left of the picture");
            Same(before.max, camera.View.max, "the upper right of the picture");
        }

        [Test]
        public void AFingerStopsAFlight()
        {
            var camera = Camera(out _, "west", "between", "east");
            camera.Fly("east", camera.Around(FarTown));
            for (var i = 0; i < 20; i++) camera.Step(Frame);
            Assert.IsTrue(camera.Flying);
            camera.Grab();
            var at = camera.At;
            for (var i = 0; i < 20; i++) camera.Step(Frame);
            Assert.IsFalse(camera.Moving);
            Same(at, camera.At, "where it was stopped");
        }

        [Test]
        public void AFingerDoesNotStopTheWayDownFromTheWholeIsland()
        {
            var camera = new MapCamera(Table());
            camera.Screen(Wide, Free);
            camera.Own(new[] { "west", "between" });
            camera.Look(null, Vector2.zero, 13);
            camera.Fly("west", camera.Around(Town));
            for (var i = 0; i < 10; i++) camera.Step(Frame);
            Assert.That(camera.High, Is.GreaterThan(MapCamera.Highest / Free.height), "still high over the island");
            Assert.IsTrue(camera.FarAway);
            Finger(camera, new Vector2(-0.3f, 0), 10);
            camera.Zoom(1.1f, Free.center);
            Rest(camera);
            Assert.AreEqual("west", camera.Land);
            Same(Town.center, camera.At, "the town it came down to");
            Assert.IsFalse(camera.FarAway);
            Assert.That(camera.High * Free.height, Is.LessThan(MapCamera.Highest + 0.001f));
        }
    }
}
