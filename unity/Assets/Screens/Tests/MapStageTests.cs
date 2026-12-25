// The 3D map under the screens, in play mode: it loads next to the Boot scene, a tap on any land finds that land, and the
// players' colours are the same on the map as in the lists.
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Screens.Tests
{
    public sealed class MapStageTests
    {
        [UnityTest]
        public IEnumerator EveryLandCanBeTappedAndTheIslandFitsBetweenThePanels()
        {
            Kit.FreshClient();
            yield return Kit.LoadBoot();
            yield return Kit.MapReady();
            var map = MapView.Instance;
            Assert.AreEqual(30, map.Lands.Count());
            Assert.AreEqual("Map", SceneManager.GetActiveScene().name, "the sky's light is the active scene's");
            Assert.IsFalse(map.Camera.enabled, "the home screen covers the map: it must not be drawn");
            Assert.AreEqual(1, Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length, "one sun");

            // The whole screen, and what is left between panels on a long phone and on a tablet.
            foreach (var (aspect, free) in new[] { (16f / 9, new Rect(0, 0, 1, 1)), (20f / 9, new Rect(0.02f, 0.2f, 0.8f, 0.7f)), (4f / 3, new Rect(0.02f, 0.2f, 0.75f, 0.7f)) })
            {
                map.Camera.aspect = aspect;
                map.Frame(free);
                foreach (var land in map.Lands)
                {
                    var point = map.PointOf(land);
                    Assert.IsTrue(free.Contains(point), $"{land} is outside the free part at {aspect:0.00}: {point}");
                    Assert.AreEqual(land, map.LandAt(point), $"a tap in the middle of {land} at {aspect:0.00}");
                }
                Assert.IsNull(map.LandAt(new Vector2(free.xMin + 0.01f, free.yMin + 0.01f)), "the sea in the corner");
            }
            map.Camera.ResetAspect();

            map.Own("midvale", 2);
            map.Open(new[] { "goldfield" });
            map.Chosen = "goldfield";
            yield return null;
            Assert.AreEqual(2, map.OwnerOf("midvale"));
            Assert.AreEqual(-1, map.OwnerOf("goldfield"));
        }

        [UnityTest]
        public IEnumerator AfterTheSplitTheCameraStaysOverThePlayersLands()
        {
            Kit.FreshClient();
            yield return Kit.LoadBoot();
            yield return Kit.MapReady();
            var map = MapView.Instance;
            map.Show(true);
            var free = new Rect(0.28f, 0.16f, 0.42f, 0.74f);
            foreach (var (aspect, home, mine) in new[]
            {
                (20f / 9, "ravenwood", new[] { "ravenwood", "sunscar", "ironcrag", "goldfield" }),
                (4f / 3, "icewall", new[] { "icewall", "redsand" }),
            })
            {
                map.Camera.aspect = aspect;
                foreach (var land in map.Lands) map.Own(land, mine.Contains(land) ? 0 : 1);
                map.Settled = true;
                foreach (var land in map.Lands) map.Stand(land, mine.Contains(land) ? new LandLife(MapView.PlayerColours[0], land == home, 3) : null);
                map.Stay(mine, home, free);
                Assert.AreEqual(home, map.Current, "it comes down on the capital");
                CollectionAssert.AreEquivalent(mine, map.Small.Lands);
                foreach (var land in mine.Append(home))
                {
                    Assert.AreEqual(land, map.Small.LandAt(map.Small.PointOf(land), 0.077f), "a tap on a town of the small map");
                    map.FlyTo(land);
                    yield return Kit.MapRests();
                    Assert.AreEqual(land, map.Current);
                    foreach (var (what, place) in new[] { ("name", map.NameOf(land)), ("number", map.NumberOf(land)) })
                        Assert.IsTrue(free.Contains(place), $"the {what} of {land} is at {place} at {aspect:0.00}, not in the free part");
                    Assert.IsTrue(map.SeenOnSmall.Contains(map.Small.PointOf(land)), "the frame on the small map is around the town");
                }

                // A lost land is left; the others stay as they were seen.
                var kept = mine.Where(land => land != home).ToArray();
                map.Stay(kept, null, free);
                CollectionAssert.Contains(kept, map.Current);
                yield return Kit.MapRests();

                // With no land left the player sees the whole island.
                map.Stay(new string[0], null, free);
                Assert.IsNull(map.Current);
                foreach (var land in map.Lands) Assert.IsTrue(free.Contains(map.PointOf(land)), $"{land} is outside the free part");
                map.Settled = false;
            }
            map.Camera.ResetAspect();
        }

        [Test]
        public void ThePlayersHaveTheSameColoursInTheListsAndOnTheMap()
        {
            var style = File.ReadAllText(Path.Combine(Application.dataPath, "Screens", "Screens.uss"));
            for (var i = 0; i < 6; i++)
            {
                var inLists = Regex.Match(style, $@"\.player-{i} {{ background-color: #(\w{{6}}); }}").Groups[1].Value;
                Assert.AreEqual(inLists.ToUpperInvariant(), ColorUtility.ToHtmlStringRGB(MapView.PlayerColours[i]), $"player {i}");
            }
        }
    }
}
