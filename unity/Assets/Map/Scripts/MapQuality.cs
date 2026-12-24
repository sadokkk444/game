// How rich the map is drawn (#138): "light" for weak phones, "high" for the others. The game picks one from the phone itself,
// and steps down by itself when the map runs slowly. The light level turns on the shaders' _MAP_LIGHT keyword: the shadows and
// the light on the ground come from Data/shade.png, nothing is drawn after the picture, and 30 frames a second are enough.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Map
{
    public static class MapQuality
    {
        public enum Level { Light, High }

        public readonly struct Settings
        {
            public readonly float NearLandPixels, NearPropPixels;   // pixels one map unit must take for the close-up shapes
            public readonly bool Shadows;
            public readonly int Frames;
            public Settings(float nearLand, float nearProp, bool shadows, int frames) => (NearLandPixels, NearPropPixels, Shadows, Frames) = (nearLand, nearProp, shadows, frames);
        }

        private static readonly Settings Light = new(300, 330, false, 30), High = new(150, 170, true, 60);
        private const string SavedKey = "map.quality";
        private const string Keyword = "_MAP_LIGHT";

        public static Level Now { get; private set; } = Level.High;
        public static Settings Current => Now == Level.Light ? Light : High;
        public static float RenderScale => GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp ? urp.renderScale : 1;
        public static event Action Changed;

        /// <summary>The level for this phone: the one chosen before, or else a guess from its memory and its graphics.</summary>
        public static Level Suggested()
        {
            var saved = PlayerPrefs.GetInt(SavedKey, -1);
            if (saved >= 0) return (Level)saved;
            if (!Application.isMobilePlatform) return Level.High;
            var weak = SystemInfo.systemMemorySize < 4500 || SystemInfo.processorCount < 8 || SystemInfo.graphicsShaderLevel < 45;
            return weak ? Level.Light : Level.High;
        }

        /// <summary>Keeps the level for the next times, on this phone.</summary>
        public static void Remember(Level level)
        {
            PlayerPrefs.SetInt(SavedKey, (int)level);
            PlayerPrefs.Save();
        }

        // The project's quality levels: Android starts on "Mobile light", so that a weak phone never loads the big pictures
        // and then loads them again at half their size; a stronger phone steps up. "Mobile light" has no HDR, no shadows and half-size pictures (Assets/Settings/MobileLight_RPAsset).
        private static void Pipeline(Level level)
        {
            var name = level == Level.Light ? "Mobile light" : "Mobile";
            var index = Array.IndexOf(QualitySettings.names, name);
            if (index < 0) Debug.LogWarning($"Map: the project has no quality level called {name}");
            else if (QualitySettings.GetQualityLevel() != index) QualitySettings.SetQualityLevel(index, true);
        }

        /// <summary>Draws the map at a level from now on. <paramref name="camera"/> is the map's own camera.</summary>
        public static void Use(Level level, Camera camera)
        {
            Now = level;
            Pipeline(level);
            var light = level == Level.Light;
            if (light) Shader.EnableKeyword(Keyword); else Shader.DisableKeyword(Keyword);
            var data = camera == null ? null : camera.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = !light;
                data.antialiasing = light ? AntialiasingMode.None : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.renderShadows = !light;
            }
            if (Application.isPlaying) Application.targetFrameRate = Current.Frames;
            Changed?.Invoke();
        }
    }

    /// <summary>Counts how fast the map is drawn, to notice a phone that is too weak for the high level.</summary>
    public sealed class SlowFrames
    {
        public const float Settle = 3f, Window = 5f, Fewest = 26f;   // seconds left out at the start, seconds counted, frames a second
        private const float Pause = 0.5f;                            // a longer frame is the phone doing something else (a call, another app)
        private float settled, counted;
        private int frames;

        /// <summary>One more frame; true when the last whole window was too slow.</summary>
        public bool Add(float seconds)
        {
            if (seconds > Pause) return false;
            if (settled < Settle) { settled += seconds; return false; }
            counted += seconds;
            frames++;
            if (counted < Window) return false;
            var slow = frames / counted < Fewest;
            (counted, frames) = (0, 0);
            return slow;
        }
    }
}
