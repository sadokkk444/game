// Game > Sound > Collect Sounds: puts every file of Assets/Art/Sound into Resources/Sounds.asset, in the order of Sfx and Track, and the
// heroes' voices of its folder Heroes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Game.Sound.Tests")]

namespace Game.Sound.EditorTools
{
    public static class SoundCollector
    {
        internal const string From = "Assets/Art/Sound/", Heroes = From + "Heroes/", To = "Assets/UI/Sound/Resources/" + SoundSet.Name + ".asset";

        [MenuItem("Game/Sound/Collect Sounds")]
        public static void Collect()
        {
            var set = AssetDatabase.LoadAssetAtPath<SoundSet>(To);
            if (set == null) AssetDatabase.CreateAsset(set = ScriptableObject.CreateInstance<SoundSet>(), To);
            set.sounds = Names<Sfx>().Select(s => Clip(SoundFiles.Of(s))).ToArray();
            set.music = Names<Track>().Select(t => Clip(SoundFiles.Of(t))).ToArray();
            set.heroes = HeroFiles().Select(f => Clip("Heroes/" + f)).ToArray();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log($"Sound: {set.sounds.Count(c => c != null)} sounds and {set.music.Count(c => c != null)} music tracks and {set.heroes.Count(c => c != null)} voices in {To}.");
        }

        internal static IEnumerable<string> HeroFiles() =>
            Directory.GetFiles(Heroes, "*.ogg").Select(Path.GetFileNameWithoutExtension).OrderBy(f => f, StringComparer.Ordinal);

        internal static IEnumerable<T> Names<T>() where T : Enum => Enum.GetValues(typeof(T)).Cast<T>();

        private static AudioClip Clip(string file)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(From + file + ".ogg");
            if (clip == null) Debug.LogError($"Sound: {From}{file}.ogg is missing.");
            return clip;
        }
    }
}
