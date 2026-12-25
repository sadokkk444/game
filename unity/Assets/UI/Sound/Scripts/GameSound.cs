// The game's sounds and music, for every screen (#106): GameSound.Play(Sfx.UiTap), GameSound.Music(Track.Planning). It works from any scene,
// and nothing has to be put in one. Which sound plays when: art/sound/README.md.
using System;
using UnityEngine;

namespace Game.Sound
{
    public static class GameSound
    {
        /// <summary>The volume for what happens to other players: their battles are half as loud as your own.</summary>
        public const float Others = 0.5f;

        private const string MusicKey = "sound.music", SoundsKey = "sound.effects";

        private static SoundPlayer player;
        private static bool? musicOn, soundsOn;
        private static bool leaving;                          // the app closes: nothing new is made

        // In the editor nothing is kept from the last time Play was pressed.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            (player, musicOn, soundsOn, leaving) = (null, null, null, false);
            Application.quitting -= Leave;
            Application.quitting += Leave;
        }

        private static void Leave() => leaving = true;

        // The files are read while the app starts, so that the first tap is heard at once.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load() => _ = Player;

        internal static SoundPlayer Player
        {
            get
            {
                if (player == null && Application.isPlaying && !leaving) player = SoundPlayer.Make();
                return player;
            }
        }

        /// <summary>Plays a sound once. It may stay silent: at most four sounds play together, and the same one at most once every 0.1 s.
        /// <paramref name="volume"/>: 1, or <see cref="Others"/> for another player's battle.</summary>
        public static void Play(Sfx sound, float volume = 1) => Player?.Play(sound, volume);

        /// <summary>The sound of a hero's spell, by the hero's id in the data format. A hero without one is silent.</summary>
        public static void PlaySpell(string hero, float volume = 1)
        {
            if (SpellOf(hero) is { } sound) Play(sound, volume);
        }

        internal static Sfx? SpellOf(string hero) => hero switch
        {
            "veyra" => Sfx.SpellVeyra,
            "korrik" => Sfx.SpellKorrik,
            "draxen" => Sfx.SpellDraxen,
            "brakka" => Sfx.SpellBrakka,
            "tivor" => Sfx.SpellTivor,
            "mirell" => Sfx.SpellMirell,
            _ => null,
        };

        /// <summary>A hero says their line, by the hero's id: when a player picks one. One hero speaks at a time: the next one cuts the
        /// last one short. <paramref name="language"/>: "en" or "ar"; a line that doesn't exist in Arabic yet is said in English.</summary>
        public static void PlayHero(string hero, string language = "en") => Player?.Speak(hero, language);

        /// <summary>Repeats a sound until <see cref="StopLoop"/>: Sfx.March, while armies walk.</summary>
        public static void Loop(Sfx sound, float volume = 1) => Player?.Loop(sound, volume);
        public static void StopLoop() => Player?.StopLoop();

        /// <summary>The music from now on, or null for silence. It changes softly, and each track goes on from where it stopped. Asking
        /// again for the same one changes nothing. Victory and Defeat play once, then it is silent.</summary>
        public static void Music(Track? track) => Player?.Music(track);

        /// <summary>The two switches of the settings, kept on the phone.</summary>
        public static bool MusicOn
        {
            get => musicOn ??= Saved(MusicKey);
            set => musicOn = Save(MusicKey, value);
        }

        public static bool SoundsOn
        {
            get => soundsOn ??= Saved(SoundsKey);
            set
            {
                soundsOn = Save(SoundsKey, value);
                if (!value) Player?.Silence();
            }
        }

        private static bool Saved(string key) => PlayerPrefs.GetInt(key, 1) != 0;

        private static bool Save(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            PlayerPrefs.Save();
            return on;
        }
    }
}
