// The 3D map in the project (#138): every land of the game's map data is in Yusf's model, and the Map scene
// dresses itself (trees, rocks, river, foam) with the land under each land's label being that land.
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Map.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Map.Tests
{
    public sealed class MapTests
    {
        private static string[] LandIds()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data", "fantasy", "governorates.json"));
            return Regex.Matches(File.ReadAllText(path), "\"id\":\\s*\"([a-z-]+)\"").Select(m => m.Groups[1].Value).ToArray();
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform child in t)
            {
                var found = Find(child, name);
                if (found != null) return found;
            }
            return null;
        }

        [Test]
        public void EveryLandOfTheMapDataIsInTheModelWithItsLabel()
        {
            var ids = LandIds();
            Assert.AreEqual(30, ids.Length);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MapSetup.Glb);
            Assert.IsNotNull(model, MapSetup.Glb);
            foreach (var id in ids)
            {
                Assert.IsNotNull(Find(model.transform, id), $"the land {id} is not in lands.glb");
                Assert.IsNotNull(Find(model.transform, id + "-label"), $"{id} has no label point");
            }
        }

        [Test]
        public void TheBakedMapIsNotOlderThanTheFilesItWasMadeFrom()
        {
            var file = MapFile.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(MapBake.File).bytes);
            Assert.AreEqual(MapBake.Source(), file.Source, "lands.glb, props.json or river.json changed: run Game > Map > Bake");
        }

        [Test]
        public void TheFarLandsKeepTheirOutlinesAndAreLight()
        {
            var file = MapFile.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(MapBake.File).bytes);
            CollectionAssert.AreEquivalent(LandIds(), file.Lands.Select(l => l.Id));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MapSetup.Glb);
            var triangles = 0;
            foreach (var land in file.Lands)
            {
                var near = model.GetComponentsInChildren<MeshFilter>().First(f => f.name == land.Id).sharedMesh;
                var (p, far) = (near.vertices, new System.Collections.Generic.HashSet<Vector3>(land.Corners));
                for (var part = 0; part < near.subMeshCount; part++)
                {
                    triangles += land.Triangles[part].Length / 3;
                    foreach (var corner in Edge(near.GetTriangles(part)))
                        Assert.IsTrue(far.Contains(p[corner]), $"{land.Id} lost a point of its outline: a crack would open");
                }
            }
            Assert.That(triangles, Is.LessThan(60000), "the lands seen from far away");
        }

        // The corners on an edge that only one triangle has.
        private static System.Collections.Generic.IEnumerable<int> Edge(int[] triangles)
        {
            var edges = new System.Collections.Generic.Dictionary<(int, int), int>();
            for (var i = 0; i < triangles.Length; i++)
            {
                int a = triangles[i], b = triangles[i % 3 == 2 ? i - 2 : i + 1];
                var key = a < b ? (a, b) : (b, a);
                edges[key] = edges.TryGetValue(key, out var many) ? many + 1 : 1;
            }
            return edges.Where(e => e.Value == 1).SelectMany(e => new[] { e.Key.Item1, e.Key.Item2 }).Distinct();
        }

        [Test]
        public void NoLandHasLittleHolesOfSea()
        {
            var grid = MapFile.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(MapBake.File).bytes).Grid;
            var holes = 0;
            for (var z = 1; z < grid.Depth - 1; z++)
            for (var x = 1; x < grid.Width - 1; x++)
            {
                bool Land(int dx, int dz) => grid.Sample(LandGrid.Area.xMin + (x + dx + 0.5f) * LandGrid.Cell, LandGrid.Area.yMin + (z + dz + 0.5f) * LandGrid.Cell, out _, out _);
                if (!Land(0, 0) && Land(1, 0) && Land(-1, 0) && Land(0, 1) && Land(0, -1)) holes++;
            }
            Assert.AreEqual(0, holes, "cells of sea with land on all four sides");
        }

        [Test]
        public void TheBordersAreWhereTheLandsMeet()
        {
            var grid = MapFile.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(MapBake.File).bytes).Grid;
            var borders = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
            borders.LoadImage(File.ReadAllBytes(MapBake.Borders));
            Color At(float x, float z) => borders.GetPixelBilinear(x / 24f + 0.5f, z / 13.5f + 0.5f) * MapBake.BorderMax;   // red: to a border, green: to a coast
            int between = 0, coast = 0;
            float off = 0;
            for (var z = -5f; z < 5f; z += 0.37f)                      // lines from west to east
            for (var x = -10f; x < 11f; x += LandGrid.Cell)
            {
                string here = grid.LandAt(x, z), next = grid.LandAt(x + LandGrid.Cell, z);
                if (here == next) continue;
                if (here != null && next != null) {
                    if (At(x, z).g < 0.2f) continue;                   // at the coast the cliff of one land leans over the other
                    between++;
                    off += At(x, z).r;
                    Assert.That(At(x, z).r, Is.LessThan(0.05f), $"between {here} and {next}");
                }
                else { coast++; Assert.That(At(x, z).g, Is.LessThan(0.25f), $"the coast of {here ?? next}"); }   // the cliff leans out to sea
            }
            Assert.That(between, Is.GreaterThan(80));
            Assert.That(coast, Is.GreaterThan(40));
            Assert.That(off / between, Is.LessThan(0.02f), "how far the lines are from the borders, on average: under one cell of the grid");
            Object.DestroyImmediate(borders);
        }

        [Test]
        public void TheLandsUnderSnowAreMarkedForTheOwnersColours()
        {
            var data = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data", "fantasy", "governorates.json")));
            var snowy = Regex.Matches(data, "\"id\":\\s*\"([a-z-]+)\"(?:(?!\"id\":)[\\s\\S])*?\"terrain\":\\s*\"snow\"").Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(3, snowy.Length, "the snow lands of the map data");
            var scene = EditorSceneManager.OpenScene(MapSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                var dressing = scene.GetRootGameObjects().Select(o => o.GetComponentInChildren<MapDressing>()).First(d => d != null);
                CollectionAssert.AreEquivalent(snowy, dressing.Snowy);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ThePicturesCanBeCompressedOnAPhone()
        {
            foreach (var path in MapSetup.Pictures)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.IsTrue(Mathf.IsPowerOfTwo(texture.width) && Mathf.IsPowerOfTwo(texture.height),
                    $"{path} is {texture.width} x {texture.height}: Android leaves it uncompressed unless both are powers of two");
                var phone = ((TextureImporter)AssetImporter.GetAtPath(path)).GetPlatformTextureSettings("Android");
                Assert.IsTrue(phone.overridden && (texture.width <= 256 || phone.format.ToString().StartsWith("ASTC")), $"{path} has no ASTC format for Android");
            }
        }

        [Test]
        public void ASlowPhoneIsNoticedAndAFastOneIsNot()
        {
            // Seconds until the map says it is too slow, or -1 after a minute.
            static float Noticed(System.Func<int, float> frame)
            {
                var slow = new SlowFrames();
                var time = 0f;
                for (var i = 0; time < 60f; i++)
                {
                    time += frame(i);
                    if (slow.Add(frame(i))) return time;
                }
                return -1;
            }
            Assert.That(Noticed(_ => 1f / 20f), Is.InRange(SlowFrames.Settle, SlowFrames.Settle + SlowFrames.Window + 0.5f), "20 frames a second");
            Assert.AreEqual(-1, Noticed(_ => 1f / 30f), "30 frames a second");
            Assert.AreEqual(-1, Noticed(i => i < 20 ? 0.12f : 1f / 60f), "slow only while the map loads");
            Assert.AreEqual(-1, Noticed(i => i % 100 == 99 ? 3f : 1f / 60f), "the app is left and opened again");
        }

        [Test]
        public void BothLevelsAreInTheProjectAndTheLightOneTurnsItsShadersOn()
        {
            var before = QualitySettings.GetQualityLevel();
            try
            {
                MapQuality.Use(MapQuality.Level.Light, null);
                Assert.AreEqual("Mobile light", QualitySettings.names[QualitySettings.GetQualityLevel()]);
                Assert.IsTrue(Shader.IsKeywordEnabled("_MAP_LIGHT"));
                Assert.IsFalse(MapQuality.Current.Shadows);
                MapQuality.Use(MapQuality.Level.High, null);
                Assert.AreEqual("Mobile", QualitySettings.names[QualitySettings.GetQualityLevel()]);
                Assert.IsFalse(Shader.IsKeywordEnabled("_MAP_LIGHT"));
            }
            finally
            {
                QualitySettings.SetQualityLevel(before, true);
            }
        }

        [Test]
        public void AndroidStartsOnTheLightLevel()
        {
            var settings = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ProjectSettings", "QualitySettings.asset")));
            var first = Regex.Match(settings, @"m_PerPlatformDefaultQuality:[\s\S]*?\bAndroid: (\d+)");
            Assert.IsTrue(first.Success, "Android has a first quality level");
            Assert.AreEqual("Mobile light", QualitySettings.names[int.Parse(first.Groups[1].Value)]);
        }

        [Test]
        public void TheMapSceneDressesItselfAndKnowsWhichLandIsWhere()
        {
            var scene = EditorSceneManager.OpenScene(MapSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                var dressing = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<MapDressing>()).First(d => d != null);
                if (!dressing.Built) dressing.Build();
                Assert.That(dressing.PropCount, Is.GreaterThan(12000), "trees and rocks");   // about 13,300 spots in props.json (#139)
                Assert.That(dressing.BoulderCount, Is.GreaterThan(100), "boulders at the cliffs");
                Assert.IsNotNull(Find(dressing.transform, "River"), "the river");
                CollectionAssert.AreEquivalent(LandIds(), dressing.Grid.Lands.Skip(1), "the grid's lands");

                var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
                foreach (var id in LandIds())
                {
                    var label = Find(map, id + "-label").position;
                    Assert.AreEqual(id, dressing.Grid.LandAt(label.x, label.z), $"the ground under {id}'s label");
                }
                Assert.IsNull(dressing.Grid.LandAt(0f, -7.2f), "the sea south of the map");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
