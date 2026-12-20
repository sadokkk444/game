// Game > Map (#138): brings Yusf's 3D map (art/map/fantasy/3d) into the project and makes the Map scene, as
// his test script did (art/map/fantasy/3d/unity-test/Editor/MapUrp.cs, as of #139). In batch mode:
//   Unity.exe -batchmode -quit -projectPath unity -executeMethod Game.Map.EditorTools.MapSetup.Run
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Map.EditorTools
{
    public static class MapSetup
    {
        public const string Folder = "Assets/Map";
        public const string ScenePath = Folder + "/Map.unity";
        public const string Glb = Folder + "/Data/lands.glb";
        private const string Ground = Folder + "/Data/ground.jpg";
        private const string GroundNormal = Folder + "/Data/ground-normal.jpg";
        private const string GroundKinds = Folder + "/Data/ground-kinds.jpg";
        private const string Materials = Folder + "/Materials";
        private static readonly string[] DataFiles = { "lands.glb", "ground.jpg", "ground-normal.jpg", "ground-kinds.jpg", "props.json", "river.json" };

        /// <summary>The scene again, from the map's files in Assets/Map/Data and their import settings.</summary>
        [MenuItem("Game/Map/Set Up Map Scene")]
        public static void Run()
        {
            ImportSettings();
            BuildScene();
            Debug.Log("Map: Assets/Map/Map.unity is ready.");
        }

        /// <summary>After Yusf rebuilds the map (art/map/fantasy/3d/build-lands.py): its files again, the scene unchanged.</summary>
        [MenuItem("Game/Map/Copy Map Files From art")]
        public static void CopyFromArt()
        {
            var art = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "art", "map", "fantasy", "3d"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Map", "Data"));
            foreach (var name in DataFiles)
                File.Copy(Path.Combine(art, name), Path.Combine(Application.dataPath, "Map", "Data", name), true);
            AssetDatabase.Refresh();
            ImportSettings();
        }

        /// <summary>The ground's three pictures at their real size (3840 x 2160): Unity's defaults would squeeze them
        /// to 2048. The normal map and the kinds hold numbers, not colours, so no sRGB.</summary>
        private static void ImportSettings()
        {
            foreach (var (path, colour) in new[] { (Ground, true), (GroundNormal, false), (GroundKinds, false) })
            {
                var texture = (TextureImporter)AssetImporter.GetAtPath(path);
                texture.sRGBTexture = colour;
                texture.maxTextureSize = 4096;
                texture.npotScale = TextureImporterNPOTScale.None;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 8;
                if (!colour) texture.textureCompression = TextureImporterCompression.CompressedHQ;
                texture.SaveAndReimport();
            }
            AssetDatabase.ImportAsset(Glb, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>See the sun in BuildScene.</summary>
        public const float SunIntensity = 2.6f;

        public static void BuildScene()
        {
            made.Clear();
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Map", "Materials"));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // The 30 lands, turned so north is +Z and east is +X (glTFast brings the map in with north at -Z).
            var map = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
            map.name = "Map";
            map.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            UseMapMaterials(map);

            // A warm sun, fairly low, from the west-south-west, so the faces the camera sees are lit.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.80f);
            // SunIntensity here looks like Yusf's 1.42: his test project is in gamma colour space, this one is linear,
            // where the same light adds up darker. Checked against his renders (art/map/fantasy/3d/unity-test), patch by patch.
            sun.intensity = SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.transform.rotation = Quaternion.Euler(40f, 68f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.50f, 0.64f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.36f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.17f, 0.14f);
            RenderSettings.skybox = null;

            // The sea: its shallows and foam come from MapDressing at load.
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Water";
            Object.DestroyImmediate(water.GetComponent<Collider>());
            water.transform.position = new Vector3(0f, MapDressing.SeaLevel, 0f);
            water.transform.localScale = new Vector3(20f, 1f, 20f);
            var waterRenderer = water.GetComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = MapMaterial("Water");
            waterRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Yusf's colour grade, off: it never runs in his test project (its renderer, made in code, has no
            // post-processing data, and his renders have no vignette), so the map he shows has none. Turn the Post
            // object on to try it.
            var volume = new GameObject("Post").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Grade();
            volume.gameObject.SetActive(false);

            // The game camera: elevated, from the south, north at the top.
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.20f, 0.36f);
            cam.orthographic = true;
            cam.orthographicSize = 6.0f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            var camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var look = new Vector3(1.3f, 0.3f, 0.35f);
            cam.transform.rotation = Quaternion.Euler(54f, 0f, 0f);
            cam.transform.position = look - cam.transform.forward * 40f;

            // The trees, rocks, river and foam, built at load.
            var dressing = new GameObject("Dressing").AddComponent<MapDressing>();
            var so = new SerializedObject(dressing);
            so.FindProperty("lands").objectReferenceValue = map.transform;
            so.FindProperty("props").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Data/props.json");
            so.FindProperty("river").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Data/river.json");
            so.FindProperty("propsMaterial").objectReferenceValue = MapMaterial("Props");
            so.FindProperty("riverMaterial").objectReferenceValue = MapMaterial("River");
            so.FindProperty("water").objectReferenceValue = waterRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();
            dressing.Build();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The lands' tops get Yusf's Map/Ground shader with the ground's three pictures, and their cliffs
        /// his Map/Cliff shader.</summary>
        private static void UseMapMaterials(GameObject map)
        {
            var ground = MapMaterial("Ground");
            ground.SetTexture("_Ground", AssetDatabase.LoadAssetAtPath<Texture2D>(Ground));
            ground.SetTexture("_Relief", AssetDatabase.LoadAssetAtPath<Texture2D>(GroundNormal));
            ground.SetTexture("_Kinds", AssetDatabase.LoadAssetAtPath<Texture2D>(GroundKinds));
            EditorUtility.SetDirty(ground);
            var cliff = MapMaterial("Cliff");
            foreach (var r in map.GetComponentsInChildren<Renderer>())
            {
                var materials = r.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    if (materials[i].name.StartsWith("cliff")) materials[i] = cliff;
                    else if (materials[i].name.StartsWith("ground")) materials[i] = ground;
                }
                r.sharedMaterials = materials;
            }
        }

        /// <summary>One of the map's materials (Assets/Map/Materials), set back to its Map/... shader's own values
        /// each time, as Yusf's script makes them new: a value kept from an older shader would win over the new one.</summary>
        private static Material MapMaterial(string name)
        {
            var path = $"{Materials}/{name}.mat";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{Folder}/Shaders/{name}.shader") ?? throw new System.InvalidOperationException($"Map/{name} shader missing");
            var fresh = new Material(shader) { name = name };
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            if (!made.Add(name)) return material;   // already set back during this build
            EditorUtility.CopySerialized(fresh, material);
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static readonly System.Collections.Generic.HashSet<string> made = new();

        private static VolumeProfile Grade()
        {
            const string path = Folder + "/Grade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null)
            {
                // Yusf's values as of #139.
                if (profile.TryGet<ColorAdjustments>(out var adjust))
                {
                    adjust.saturation.Override(7f);
                    adjust.contrast.Override(8f);
                    adjust.postExposure.Override(0f);
                    EditorUtility.SetDirty(adjust);
                }
                return profile;
            }
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.1f);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.saturation.Override(7f);
            colour.contrast.Override(8f);
            colour.postExposure.Override(0f);
            profile.Add<Vignette>(true).intensity.Override(0.22f);
            AssetDatabase.CreateAsset(profile, path);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            return profile;
        }
    }
}
