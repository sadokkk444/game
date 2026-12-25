// Game > Battle: makes the scene of the battle close-up, and takes pictures of it.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Game.Battle.EditorTools
{
    public static class BattleSetup
    {
        private const string Folder = "Assets/Battle/", Scene = Folder + "Battle.unity";

        [MenuItem("Game/Battle/Set Up Battle Scene")]
        public static void SetUp()
        {
            Import("Data/battlefield.jpg", false, 2048);
            Import("Data/soldiers.png", true, 2048);
            foreach (var picture in Directory.GetFiles(Folder + "Hud", "*.png")) ImportHud(picture.Replace('\\', '/'));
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
            Set("hud", Hud(root));
            stage.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, Scene);
            AssetDatabase.SaveAssets();
        }

        private static BattleHud Hud(GameObject root)
        {
            const string at = Folder + "Hud/Battle.asset", fonts = "Assets/Screens/Fonts/";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(at);
            if (panel == null) AssetDatabase.CreateAsset(panel = ScriptableObject.CreateInstance<PanelSettings>(), at);
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Folder + "Hud/Battle.tss");
            (panel.scaleMode, panel.referenceResolution, panel.screenMatchMode, panel.match) = (PanelScaleMode.ScaleWithScreenSize, new Vector2Int(1280, 720), PanelScreenMatchMode.MatchWidthOrHeight, 1);
            panel.sortingOrder = 10;                        // over the screens
            // what the Arabic text needs in a build, as in ScreensSetup
            typeof(PanelSettings).GetMethod("AssignICUData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(panel, null);
            EditorUtility.SetDirty(panel);
            var holder = new GameObject("Interface");
            holder.transform.SetParent(root.transform);
            var hud = holder.AddComponent<BattleHud>();
            var fields = new SerializedObject(hud);
            void Set(string name, Object value) => fields.FindProperty(name).objectReferenceValue = value;
            Set("panelSettings", panel); Set("layout", AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Folder + "Hud/Battle.uxml"));
            Set("latinFont", AssetDatabase.LoadAssetAtPath<Font>(fonts + "NotoSans-Regular.ttf")); Set("arabicFont", AssetDatabase.LoadAssetAtPath<Font>(fonts + "NotoSansArabic-Regular.ttf"));
            fields.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        private static void ImportHud(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            (importer.alphaIsTransparency, importer.wrapMode, importer.mipmapEnabled, importer.npotScale) = (true, TextureWrapMode.Clamp, true, TextureImporterNPOTScale.None);
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_4x4 });
            importer.SaveAndReimport();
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
            var arabic = BattlePlay.Example;
            (arabic.Arabic, arabic.Near.Name, arabic.Far.Name) = (true, "يوسف", "الصادق");
            stage.Show(arabic);
            Shot(stage, 3, 1600, 720, "Logs/Battle/long-phone.png");
            stage.Show(BattlePlay.Example);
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

        /// <summary>Draws the interface over a picture: without a screen nobody else does.</summary>
        private static void AddHud(BattleHud hud, Texture2D picture)
        {
            var target = new RenderTexture(picture.width, picture.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.Create();
            hud.RenderTo(target);
            var panels = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility");
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            for (var i = 0; i < 3; i++)                     // the layout needs a turn before the size is known
                foreach (var step in new[] { "UpdatePanels", "RepaintPanels", "RenderOffscreenPanels" })
                {
                    var method = System.Array.Find(panels.GetMethods(any), m => m.Name == step && m.GetParameters().Length <= 1);
                    if (method == null) { Debug.LogError($"Battle: no {step} in this Unity"); continue; }
                    method.Invoke(null, method.GetParameters().Length == 0 ? null : new object[] { true });
                }
            RenderTexture.active = target;
            var over = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
            over.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            Color[] a = picture.GetPixels(), b = over.GetPixels();
            for (var i = 0; i < a.Length; i++) a[i] = a[i] * (1 - b[i].a) + b[i];       // the panel's colours are already multiplied
            picture.SetPixels(a);
            RenderTexture.active = null;
            hud.RenderTo(null);
            Object.DestroyImmediate(over);
            Object.DestroyImmediate(target);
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
            AddHud(stage.Hud, picture);
            picture.Apply();
            File.WriteAllBytes(file, file.EndsWith(".jpg") ? picture.EncodeToJPG(88) : picture.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(picture);
        }
    }
}
