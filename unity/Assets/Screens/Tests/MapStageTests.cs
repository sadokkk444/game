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
