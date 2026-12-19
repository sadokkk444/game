// Game > Map (#138): brings Yusf's 3D map (art/map/fantasy/3d) into the project and makes the Map scene, as
// his test script did (art/map/fantasy/3d/unity-test). In batch mode:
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
        private const string Materials = Folder + "/Materials";
        private static readonly string[] DataFiles = { "lands.glb", "ground.jpg", "props.json", "river.json" };

        /// <summary>Everything: the map's files, their import settings, the materials and the scene.</summary>
        [MenuItem("Game/Map/Set Up Map Scene")]
        public static void Run()
        {
            CopyFromArt();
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

            // ground.jpg at its real size (2880 x 1620): Unity's defaults would squeeze it to 2048 x 2048.
            var texture = (TextureImporter)AssetImporter.GetAtPath(Ground);
            texture.maxTextureSize = 4096;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.anisoLevel = 8;
            texture.SaveAndReimport();
            AssetDatabase.ImportAsset(Glb, ImportAssetOptions.ForceUpdate);
        }

        public static void BuildScene()
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Map", "Materials"));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // The 30 lands, turned so north is +Z and east is +X (glTFast brings the map in with north at -Z).
            var map = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Glb));
            map.name = "Map";
            map.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            UseMapMaterials(map);

            // The sun from the north-west, fairly low, warm.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.80f);
            // 2.6 here looks like Yusf's 1.4: his test project was in gamma colour space, this one is linear. His 1.4
            // was 1.4 ^ 2.2 = 2.1 in linear terms, and the rest makes up for sun and sky adding up brighter in gamma.
            // Checked against his renders (art/map/fantasy/3d/unity-test), patch by patch.
            sun.intensity = 2.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(42f, 135f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.70f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.52f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.20f);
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

            // Yusf's colour grade, off: it never ran in his test project (his renders have no vignette), so the map
            // we approved has none. Turn the Post object on to try it.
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
            cam.orthographicSize = 6.3f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            var camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var look = new Vector3(1.3f, 0.3f, 0.35f);
            cam.transform.rotation = Quaternion.Euler(46f, 0f, 0f);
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

        /// <summary>The lands' tops get ground.jpg at full size, and their cliffs Yusf's Map/Cliff shader.</summary>
        private static void UseMapMaterials(GameObject map)
        {
            var full = AssetDatabase.LoadAssetAtPath<Texture2D>(Ground);
            var ground = AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Ground.mat");
            foreach (var r in map.GetComponentsInChildren<Renderer>())
            {
                var materials = r.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    if (materials[i].name.StartsWith("cliff")) { materials[i] = MapMaterial("Cliff"); continue; }
                    if (!materials[i].name.StartsWith("ground")) continue;
                    if (ground == null)
                    {
                        ground = new Material(materials[i]) { name = "Ground" };
                        if (ground.HasProperty("baseColorTexture")) ground.SetTexture("baseColorTexture", full);
                        if (ground.HasProperty("_BaseMap")) ground.SetTexture("_BaseMap", full);
                        ground.mainTexture = full;
                        if (ground.HasProperty("baseColorFactor")) ground.SetColor("baseColorFactor", new Color(0.97f, 0.97f, 0.95f));
                        AssetDatabase.CreateAsset(ground, Materials + "/Ground.mat");
                    }
                    materials[i] = ground;
                }
                r.sharedMaterials = materials;
            }
        }

        /// <summary>One of Yusf's materials (Assets/Map/Materials), made from its Map/... shader if missing.</summary>
        private static Material MapMaterial(string name)
        {
            var path = $"{Materials}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{Folder}/Shaders/{name}.shader") ?? throw new System.InvalidOperationException($"Map/{name} shader missing");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static VolumeProfile Grade()
        {
            const string path = Folder + "/Grade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.1f);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.saturation.Override(22f);
            colour.contrast.Override(20f);
            colour.postExposure.Override(-0.1f);
            profile.Add<Vignette>(true).intensity.Override(0.22f);
            AssetDatabase.CreateAsset(profile, path);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            return profile;
        }
    }
}
