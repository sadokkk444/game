// Game > Map > Take Pictures (#138): the Map scene seen as in Yusf's renders (art/map/fantasy/3d/unity-test),
// saved in unity/Logs/Map/ (git ignores it). In batch mode, with graphics:
//   Unity.exe -batchmode -quit -projectPath unity -executeMethod Game.Map.EditorTools.MapShots.Run
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Map.EditorTools
{
    public static class MapShots
    {
        [MenuItem("Game/Map/Take Pictures")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(MapSetup.ScenePath, OpenSceneMode.Single);
            var dressing = Object.FindAnyObjectByType<MapDressing>();
            if (dressing != null && !dressing.Built) dressing.Build();
            if (dressing != null)
                Debug.Log($"Map: {dressing.PropCount} trees and rocks, {dressing.BoulderCount} boulders, built in {dressing.BuildSeconds:0.00} s");

            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Map"));
            Directory.CreateDirectory(folder);
            var cam = Camera.main;
            var map = GameObject.Find("Map").transform;
            var (pos, rot) = (cam.transform.position, cam.transform.rotation);

            long triangles = 0;
            // Ordinary scene searches skip the DontSave dressing meshes.
            foreach (var root in cam.gameObject.scene.GetRootGameObjects())
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null) continue;
                for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            }
            Debug.Log($"Map: {triangles} scene triangles before culling, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            Shoot(cam, Path.Combine(folder, "map.png"));
            cam.orthographic = false;
            cam.fieldOfView = 35f;
            Close(cam, map, "icewall", new Vector3(0.6f, 2.6f, -4.2f), new Vector3(0f, 0f, -0.4f), Path.Combine(folder, "close-icewall.png"));
            Close(cam, map, "pearlport", new Vector3(-1.5f, 2.2f, -3.2f), new Vector3(0.8f, 0f, 0f), Path.Combine(folder, "coast-pearlport.png"));
            Close(cam, map, "midvale", new Vector3(-0.4f, 1.9f, -2.4f), new Vector3(0f, 0f, 0.2f), Path.Combine(folder, "vale-midvale.png"));
            Close(cam, map, "mirage", new Vector3(0.9f, 0.9f, -3.0f), new Vector3(0.3f, -0.05f, -0.9f), Path.Combine(folder, "cliffs-mirage.png"));
            cam.transform.position = new Vector3(-6.25f, 2.65f, -1.95f);
            cam.transform.LookAt(new Vector3(-6.95f, 0.36f, 1.6f));
            Shoot(cam, Path.Combine(folder, "forest.png"));
            cam.transform.position = new Vector3(2.79f, 1.85f, -8.59f);
            cam.transform.LookAt(new Vector3(1.35f, 0.31f, -5.24f));
            Shoot(cam, Path.Combine(folder, "sails.png"));
            cam.orthographic = true;
            cam.transform.SetPositionAndRotation(pos, rot);
            Debug.Log("Map: pictures saved in " + folder);
        }

        private static void Close(Camera cam, Transform map, string land, Vector3 from, Vector3 lookOffset, string path)
        {
            var label = Find(map, land + "-label").position;
            cam.transform.position = label + from;
            cam.transform.LookAt(label + lookOffset);
            Shoot(cam, path);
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

        private static void Shoot(Camera cam, string path)
        {
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            img.Apply();
            File.WriteAllBytes(path, img.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(img);
        }
    }
}
