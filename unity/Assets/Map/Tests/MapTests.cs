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
        public void TheLandMeshesCanBeReadWhenTheMapLoads()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MapSetup.Glb);
            var meshes = model.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).ToList();
            Assert.That(meshes.Count, Is.GreaterThanOrEqualTo(30));
            foreach (var mesh in meshes) Assert.IsTrue(mesh.isReadable, $"{mesh.name} is not readable");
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
