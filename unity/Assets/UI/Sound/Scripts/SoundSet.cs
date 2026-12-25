// All the sound files in one asset (Resources/Sounds.asset), in the order of Sfx and Track, so that the app can find them by name. The
// heroes' voices are found by the name of their file: korrik-en.
// Game > Sound > Collect Sounds fills it; a test fails when it is out of date.
using UnityEngine;

namespace Game.Sound
{
    public sealed class SoundSet : ScriptableObject
    {
        internal const string Name = "Sounds";

        [SerializeField] internal AudioClip[] sounds = new AudioClip[0];
        [SerializeField] internal AudioClip[] music = new AudioClip[0];
        [SerializeField] internal AudioClip[] heroes = new AudioClip[0];

        public AudioClip Of(Sfx sound) => (int)sound < sounds.Length ? sounds[(int)sound] : null;
        public AudioClip Of(Track track) => (int)track < music.Length ? music[(int)track] : null;

        /// <summary>A hero's line, in English when it doesn't exist in that language yet.</summary>
        public AudioClip Hero(string hero, string language) => Voice($"{hero}-{language}") ?? Voice($"{hero}-en");

        private AudioClip Voice(string file)
        {
            foreach (var clip in heroes) if (clip != null && clip.name == file) return clip;
            return null;
        }
    }
}
