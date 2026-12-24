// Game > Battle: makes the scene of the battle close-up, and takes pictures of it.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Battle.EditorTools
{
    public static class BattleSetup
    {
        private const string Folder = "Assets/Battle/", Scene = Folder + "Battle.unity";

        [MenuItem("Game/Battle/Set Up Battle Scene")]
        public static void SetUp()
        {
            Import("Data/battlefield.jpg", false, 2048);
            Import("Data/soldiers.png", true, 1024);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Battle");
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            (camera.nearClipPlane, camera.farClipPlane, camera.clearFlags, camera.backgroundColor) = (.5f, 300, CameraClearFlags.SolidColor, new Color(.6f, .7f, .8f));
            var data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false; data.renderShadows = false;
            var field = Part(root, "Battlefield", "Field", "battlefield.jpg", out var fieldMaterial);
            var figures = Part(root, "Soldiers", "Figures", "soldiers.png", out var figuresMaterial);
            var stage = new SerializedObject(root.AddComponent<BattleStage>());
            void Set(string name, Object value) => stage.FindProperty(name).objectReferenceValue = value;
            Set("view", camera); Set("field", field); Set("figures", figures); Set("fieldMaterial", fieldMaterial); Set("figuresMaterial", figuresMaterial);
            Set("sheetFile", AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "Data/soldiers.json"));
            stage.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, Scene);
            AssetDatabase.SaveAssets();
        }

        private static void Import(string file, bool seeThrough, int size)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + file);
            (importer.alphaIsTransparency, importer.wrapMode, importer.mipmapEnabled, importer.maxTextureSize, importer.anisoLevel) = (seeThrough, TextureWrapMode.Clamp, true, size, seeThrough ? 1 : 4);
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = size, format = seeThrough ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6 });
            importer.SaveAndReimport();
        }

        private static MeshFilter Part(GameObject root, string name, string shader, string picture, out Material material)
        {
            var path = $"{Folder}Materials/{name}.mat";
            Directory.CreateDirectory(Folder + "Materials");
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Game/Battle/" + shader)), path);
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Data/" + picture);
            EditorUtility.SetDirty(material);
            var part = new GameObject(name);
            part.transform.SetParent(root.transform);
            var renderer = part.AddComponent<MeshRenderer>();
            (renderer.sharedMaterial, renderer.shadowCastingMode, renderer.receiveShadows) = (material, ShadowCastingMode.Off, false);
            return part.AddComponent<MeshFilter>();
        }

        /// <summary>Six moments at 1280 x 720 in Logs/Battle, and with -film every 1/15 second at 854 x 480.</summary>
        [MenuItem("Game/Battle/Take Pictures")]
        public static void Pictures()
        {
            EditorSceneManager.OpenScene(Scene);
            var stage = Object.FindFirstObjectByType<BattleStage>();
            Directory.CreateDirectory("Logs/Battle");
            stage.Show(BattlePlay.Example);
            foreach (var t in new[] { 0f, 1.1f, 2.1f, 3f, 4f, 5.6f }) Shot(stage, t, 1280, 720, $"Logs/Battle/at-{t:0.0}.png");
            Shot(stage, 3, 1600, 720, "Logs/Battle/long-phone.png");
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-film") < 0) return;
            Directory.CreateDirectory("Logs/Battle/film");
            for (var i = 0; i < BattleFight.Seconds * 15; i++) Shot(stage, i / 15f, 854, 480, $"Logs/Battle/film/{i:000}.jpg");
        }

        public static void SetUpAndPictures()
        {
            AssetDatabase.Refresh();
            SetUp();
            Pictures();
            EditorApplication.Exit(0);
        }

        private static void Shot(BattleStage stage, float t, int width, int height, string file)
        {
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var camera = stage.View;
            camera.targetTexture = target;
            camera.aspect = width / (float)height;
            stage.Pose(t);
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            File.WriteAllBytes(file, file.EndsWith(".jpg") ? picture.EncodeToJPG(88) : picture.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(picture);
        }
    }
}
