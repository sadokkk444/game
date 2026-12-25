// Game > Map (#138): brings Yusf's 3D map (art/map/fantasy/3d) into the project and makes the Map scene, as
// his test script did (art/map/fantasy/3d/unity-test/Editor/MapUrp.cs, as of #139). In batch mode:
//   Unity.exe -batchmode -quit -projectPath unity -executeMethod Game.Map.EditorTools.MapSetup.Run
using System.IO;
using System.Linq;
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
        private const string Noise = Folder + "/Data/noise.png", Biomes = Folder + "/Data/biomes.png";
        private const string TownsPicture = Folder + "/Data/towns.png", OwnerParts = Folder + "/Data/towns-owner.png";
        private const string Trees = Folder + "/Data/trees.png", Waves = Folder + "/Data/waves.png", Peaks = Folder + "/Data/peaks.png";
        private const string Materials = Folder + "/Materials";
        private static readonly string[] DataFiles = { "lands.glb", "ground.jpg", "ground-normal.jpg", "ground-kinds.jpg", "props.json", "river.json" };

        /// <summary>The scene again, from the map's files in Assets/Map/Data and their import settings.</summary>
        [MenuItem("Game/Map/Set Up Map Scene")]
        public static void Run()
        {
            MapBake.Run();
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

        /// <summary>The map's pictures. In the editor the ones that hold numbers, not colours, stay uncompressed; on a phone all
        /// of them but the small noise are ASTC.</summary>
        public static readonly string[] Pictures = { Ground, GroundNormal, GroundKinds, MapBake.Shade, MapBake.Borders, Noise, Biomes, Trees, Waves, Peaks, TownsPicture, OwnerParts };

        private static void ImportSettings()
        {
            Picture(Ground, true, TextureWrapMode.Clamp, 8, TextureImporterFormat.ASTC_6x6);
            Picture(GroundNormal, false, TextureWrapMode.Clamp, 4, TextureImporterFormat.ASTC_5x5);
            Picture(GroundKinds, false, TextureWrapMode.Clamp, 4, TextureImporterFormat.ASTC_6x6);
            Picture(MapBake.Shade, false, TextureWrapMode.Clamp, 4, TextureImporterFormat.ASTC_5x5);
            Picture(MapBake.Borders, false, TextureWrapMode.Clamp, 1, TextureImporterFormat.ASTC_5x5, true);
            Picture(Noise, false, TextureWrapMode.Repeat, 1, TextureImporterFormat.RGBA32);
            Picture(Biomes, false, TextureWrapMode.Clamp, 1, TextureImporterFormat.ASTC_6x6);
            Picture(Trees, true, TextureWrapMode.Clamp, 1, TextureImporterFormat.ASTC_5x5, true);
            Picture(Waves, false, TextureWrapMode.Repeat, 4, TextureImporterFormat.ASTC_5x5, true);
            Picture(Peaks, true, TextureWrapMode.Clamp, 1, TextureImporterFormat.ASTC_6x6);
            Picture(TownsPicture, true, TextureWrapMode.Clamp, 1, TextureImporterFormat.ASTC_5x5, true);
            Picture(OwnerParts, false, TextureWrapMode.Clamp, 1, TextureImporterFormat.ASTC_6x6, true);
            AssetDatabase.ImportAsset(Glb, ImportAssetOptions.ForceUpdate);
        }

        private static void Picture(string path, bool colour, TextureWrapMode wrap, int aniso, TextureImporterFormat onPhone, bool whole = false)
        {
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is not TextureImporter texture) { Debug.LogWarning($"Map: {path} is missing"); return; }
            texture.sRGBTexture = colour;
            texture.maxTextureSize = 4096;
            // 4096 x 2048 for the 3840 x 2160 pictures: on Android, Unity leaves a picture with mipmaps uncompressed, and says
            // nothing, when its sides are not powers of two. The shaders read them by share of the map, so the shape doesn't matter.
            texture.npotScale = TextureImporterNPOTScale.ToNearest;
            texture.wrapMode = wrap;
            texture.anisoLevel = aniso;
            texture.mipmapEnabled = true;
            texture.ignoreMipmapLimit = whole;   // small enough to keep at full size on the light level
            // Preserve the world-space normal and snow masks on steep, magnified faces.
            texture.textureCompression = colour ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            texture.filterMode = aniso > 1 ? FilterMode.Trilinear : FilterMode.Bilinear;
            texture.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096, format = onPhone, compressionQuality = 50,
            });
            texture.SaveAndReimport();
        }

        /// <summary>See the sun in BuildScene.</summary>
        public const float SunIntensity = 3.15f;
        /// <summary>Where the sun stands. The light on the ground is baked with it (MapBake): bake again when it changes.</summary>
        public static readonly Vector3 SunTurn = MapDressing.Sun;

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
            sun.color = new Color(1f, 0.914f, 0.76f);
            // Low, warm raking light separates the tree crowns and the ridges from the valleys.
            sun.intensity = SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.transform.rotation = Quaternion.Euler(SunTurn);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.58f, 0.79f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.38f, 0.51f);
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

            // Keep the sunlit edges soft without washing out the snow.
            var volume = new GameObject("Post").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Grade();

            // The game camera: elevated, from the south, north at the top.
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.20f, 0.36f);
            cam.orthographic = true;
            cam.orthographicSize = 6.0f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 28f;
            var camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var look = new Vector3(1.3f, 0.3f, 0.35f);
            cam.transform.rotation = Quaternion.Euler(51f, 0f, 0f);
            cam.transform.position = look - cam.transform.forward * 14f;

            // The trees, rocks, river and foam, read from the baked file at load.
            var dressing = new GameObject("Dressing").AddComponent<MapDressing>();
            var so = new SerializedObject(dressing);
            so.FindProperty("lands").objectReferenceValue = map.transform;
            so.FindProperty("baked").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(MapBake.File);
            so.FindProperty("shade").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(MapBake.Shade);
            so.FindProperty("noise").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Noise);
            so.FindProperty("biomes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Biomes);
            so.FindProperty("waves").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Waves);
            var trees = MapMaterial("Trees");
            trees.SetTexture("_Trees", AssetDatabase.LoadAssetAtPath<Texture2D>(Trees));
            EditorUtility.SetDirty(trees);
            so.FindProperty("treesMaterial").objectReferenceValue = trees;
            so.FindProperty("riverMaterial").objectReferenceValue = MapMaterial("River");
            var marks = MapMaterial("Marks");
            marks.SetTexture("_Borders", AssetDatabase.LoadAssetAtPath<Texture2D>(MapBake.Borders));
            EditorUtility.SetDirty(marks);
            so.FindProperty("marksMaterial").objectReferenceValue = marks;
            var towns = MapMaterial("Towns");
            towns.SetTexture("_Towns", AssetDatabase.LoadAssetAtPath<Texture2D>(TownsPicture));
            towns.SetTexture("_OwnerParts", AssetDatabase.LoadAssetAtPath<Texture2D>(OwnerParts));
            EditorUtility.SetDirty(towns);
            so.FindProperty("townsMaterial").objectReferenceValue = towns;
            var snowy = Snowy();
            so.FindProperty("snowy").arraySize = snowy.Length;
            for (var i = 0; i < snowy.Length; i++) so.FindProperty("snowy").GetArrayElementAtIndex(i).stringValue = snowy[i];
            so.FindProperty("water").objectReferenceValue = waterRenderer;
            so.FindProperty("view").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();
            dressing.Build();

            // What the screens of a match talk to.
            var mapView = new SerializedObject(new GameObject("View").AddComponent<MapView>());
            mapView.FindProperty("view").objectReferenceValue = cam;
            mapView.FindProperty("smallView").objectReferenceValue = SmallCamera(cam);
            mapView.FindProperty("smallMaterial").objectReferenceValue = MapMaterial("Small");
            mapView.FindProperty("dressing").objectReferenceValue = dressing;
            mapView.FindProperty("lands").objectReferenceValue = map.transform;
            mapView.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Takes the pictures of the small map (Scripts/SmallMap.cs), one at a time: it draws nothing by itself.</summary>
        private static Camera SmallCamera(Camera like)
        {
            var cam = new GameObject("Small map camera").AddComponent<Camera>();
            cam.CopyFrom(like);
            cam.enabled = false;
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            return cam;
        }

        /// <summary>The lands' tops get Yusf's Map/Ground shader with the ground's three pictures, and their cliffs
        /// his Map/Cliff shader.</summary>
        private static void UseMapMaterials(GameObject map)
        {
            var ground = MapMaterial("Ground");
            ground.SetTexture("_Ground", AssetDatabase.LoadAssetAtPath<Texture2D>(Ground));
            ground.SetTexture("_Relief", AssetDatabase.LoadAssetAtPath<Texture2D>(GroundNormal));
            ground.SetTexture("_Kinds", AssetDatabase.LoadAssetAtPath<Texture2D>(GroundKinds));
            ground.SetTexture("_Peaks", AssetDatabase.LoadAssetAtPath<Texture2D>(Peaks));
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

        /// <summary>The lands that are mostly snow on ground-kinds.jpg.</summary>
        private static string[] Snowy()
        {
            var grid = MapFile.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(MapBake.File).bytes).Grid;
            var kinds = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
            kinds.LoadImage(File.ReadAllBytes(GroundKinds));
            var seen = new System.Collections.Generic.Dictionary<string, (float snow, int points)>();
            for (var z = -6.7f; z < 6.7f; z += 0.05f)
            for (var x = -11.9f; x < 11.9f; x += 0.05f)
            {
                var land = grid.LandAt(x, z);
                if (land == null) continue;
                var (snow, points) = seen.TryGetValue(land, out var before) ? before : default;
                seen[land] = (snow + kinds.GetPixelBilinear(x / 24f + 0.5f, z / 13.5f + 0.5f).b, points + 1);
            }
            Object.DestroyImmediate(kinds);
            return seen.Where(l => l.Value.snow > 0.5f * l.Value.points).Select(l => l.Key).OrderBy(l => l, System.StringComparer.Ordinal).ToArray();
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
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            T Effect<T>() where T : VolumeComponent
            {
                if (profile.TryGet<T>(out var existing)) return existing;
                var component = profile.Add<T>(true);
                AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
                return component;
            }

            Effect<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var bloom = Effect<Bloom>();
            bloom.active = true;
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(0.075f);
            bloom.scatter.Override(0.52f);
            bloom.highQualityFiltering.Override(false);
            var colour = Effect<ColorAdjustments>();
            colour.saturation.Override(4f);
            colour.contrast.Override(8f);
            colour.postExposure.Override(0.16f);
            Effect<Vignette>().intensity.Override(0.20f);
            foreach (var component in profile.components) EditorUtility.SetDirty(component);
            return profile;
        }
    }
}
