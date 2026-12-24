// Game > Set Up Screens (#136): makes the screens' panel and puts them in the Boot scene. Run once; running it
// again changes nothing that is already right. In batch mode:
//   Unity.exe -batchmode -quit -projectPath unity -executeMethod Game.Screens.EditorTools.ScreensSetup.Run
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Screens.EditorTools
{
    public static class ScreensSetup
    {
        private const string Folder = "Assets/Screens";
        private const string PanelPath = Folder + "/Screens.asset";
        private const string TextSettingsPath = Folder + "/ScreensText.asset";
        private const string ThemePath = Folder + "/Screens.tss";
        private const string LayoutPath = Folder + "/Screens.uxml";
        private const string ScenePath = Folder + "/Boot.unity";
        private const string MapScenePath = "Assets/Map/Map.unity";
        private const string LatinFontPath = Folder + "/Fonts/NotoSans-Regular.ttf";
        private const string ArabicFontPath = Folder + "/Fonts/NotoSansArabic-Regular.ttf";

        [MenuItem("Game/Set Up Screens")]
        public static void Run()
        {
            EnableAdvancedText();
            var panel = Panel();
            Scene(panel);
            AssetDatabase.SaveAssets();
            Debug.Log("Screens set up: advanced text on, Screens.asset, and the Screens object in Boot.unity.");
        }

        /// <summary>Project Settings > UI Toolkit > Enable Advanced Text: Arabic letters joined, right to left.</summary>
        private static void EnableAdvancedText()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.UIElements.UIToolkitProjectSettings", false))
                .FirstOrDefault(t => t != null) ?? throw new InvalidOperationException("UIToolkitProjectSettings not found in this Unity version");
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            type.GetProperty("enableAdvancedText", any).SetValue(null, true);
            var instance = type.GetProperty("instance", any).GetValue(null);
            type.GetMethod("Save", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)?.Invoke(instance, null);
        }

        private static PanelSettings Panel()
        {
            var text = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(TextSettingsPath);
            if (text == null)
            {
                text = ScriptableObject.CreateInstance<PanelTextSettings>();
                AssetDatabase.CreateAsset(text, TextSettingsPath);
            }

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath) ?? throw new InvalidOperationException($"{ThemePath} is missing");
            panel.textSettings = text;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);   // landscape phones: the height decides the size
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 1f;
            panel.clearColor = true;
            panel.colorClearValue = new Color(0.965f, 0.953f, 0.925f);
            // The ICU data the advanced text needs at runtime: Unity assigns it once advanced text is on.
            typeof(PanelSettings).GetMethod("AssignICUData", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(panel, null);
            var icu = typeof(PanelSettings).GetField("m_ICUDataAsset", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(panel);
            if (icu == null) Debug.LogWarning("Screens: the panel has no ICU data: Arabic will not be joined in a build.");
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static void Scene(PanelSettings panel)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var controller = UnityEngine.Object.FindAnyObjectByType<ScreensController>();
            if (controller == null)
            {
                var holder = new GameObject("Screens");
                controller = holder.AddComponent<ScreensController>();
            }
            var so = new SerializedObject(controller);
            so.FindProperty("panelSettings").objectReferenceValue = panel;
            so.FindProperty("layout").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LayoutPath) ?? throw new InvalidOperationException($"{LayoutPath} is missing");
            so.FindProperty("latinFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(LatinFontPath);
            so.FindProperty("arabicFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(ArabicFontPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            // The 3D map has its own sun and camera (Assets/Map/Map.unity, loaded next to this scene). Here nothing is 3D: the
            // camera only clears the screen.
            var light = GameObject.Find("Directional Light");
            if (light != null) UnityEngine.Object.DestroyImmediate(light);
            var camera = Camera.main;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.cullingMask = 0;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { ScenePath, MapScenePath }.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
        }
    }
}
