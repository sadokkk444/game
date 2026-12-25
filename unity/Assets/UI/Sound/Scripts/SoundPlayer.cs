// The voices behind GameSound: four for the sounds, one for a loop, one for the heroes, and two for the music, so that one track goes away softly while the
// next one comes. It makes itself when the app starts and stays when the scene changes.
using System;
using UnityEngine;

namespace Game.Sound
{
    internal sealed class SoundPlayer : MonoBehaviour
    {
        private const float MusicVolume = 0.5f;               // under the sounds: a tap must be heard over the battle music
        private const float Lower = 0.35f;                    // of the music, while a great moment is heard
        private const float LowerSeconds = 0.2f, HigherSeconds = 1.2f, FadeSeconds = 1f, LoopSeconds = 0.25f;
        private const float SwordSeconds = 0.35f;             // hero-pick is heard first, then the hero

        private readonly Voices voices = new();
        private readonly AudioSource[] sounds = new AudioSource[Voices.Many];
        private readonly float[] places = new float[Enum.GetValues(typeof(Track)).Length];   // where each track goes on, in seconds
        private SoundSet set;
        private AudioSource loop, hero;
        private Deck now, before;                             // the music, and the track that goes away
        private Track? wanted;
        private float clock, lowerUntil, lowered = 1, loopVolume;

        private sealed class Deck
        {
            public AudioSource Source;
            public Track? Track;
            public float Volume;                              // 0 to 1, on its way in or out
            public bool Paused;
        }

        public static SoundPlayer Make()
        {
            var home = new GameObject("Sound");
            DontDestroyOnLoad(home);
            return home.AddComponent<SoundPlayer>();
        }

        private void Awake()
        {
            set = Resources.Load<SoundSet>(SoundSet.Name);
            if (set == null) { Debug.LogError("Sound: Sounds.asset is missing. Game > Sound > Collect Sounds makes it."); set = ScriptableObject.CreateInstance<SoundSet>(); }
            for (var i = 0; i < sounds.Length; i++) sounds[i] = Voice(64);
            loop = Voice(64);
            loop.loop = true;
            hero = Voice(32);
            (now, before) = (new Deck { Source = Voice(0) }, new Deck { Source = Voice(0) });
            AudioSettings.OnAudioConfigurationChanged += Restart;
        }

        private void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Restart;

        private AudioSource Voice(int priority)
        {
            var voice = gameObject.AddComponent<AudioSource>();
            (voice.playOnAwake, voice.spatialBlend, voice.priority) = (false, 0, priority);
            return voice;
        }

        private void Update() => Step(Time.unscaledDeltaTime);

        // ------------------------------------------------------------ sounds

        public void Play(Sfx sound, float volume)
        {
            var clip = set.Of(sound);
            if (clip == null || volume <= 0 || !GameSound.SoundsOn) return;
            var i = voices.Take(sound, clock, clip.length, Voices.Many - (loop.isPlaying ? 1 : 0));
            if (i < 0) return;
            (sounds[i].clip, sounds[i].volume) = (clip, Mathf.Clamp01(volume));
            sounds[i].Play();
            if (Voices.IsGreat(sound)) lowerUntil = Mathf.Max(lowerUntil, clock + clip.length * 0.8f);   // the music comes back under its echo
        }

        public void Speak(string who, string language)
        {
            var clip = set.Hero(who, language);
            if (clip == null || !GameSound.SoundsOn) return;
            hero.Stop();
            hero.clip = clip;
            hero.PlayDelayed(SwordSeconds);
            lowerUntil = Mathf.Max(lowerUntil, clock + SwordSeconds + clip.length);
        }

        public void Loop(Sfx sound, float volume)
        {
            var clip = set.Of(sound);
            if (clip == null || !GameSound.SoundsOn) return;
            loopVolume = Mathf.Clamp01(volume);
            if (loop.isPlaying && loop.clip == clip) return;
            (loop.clip, loop.volume) = (clip, 0);
            loop.Play();
        }

        public void StopLoop() => loopVolume = 0;

        /// <summary>Stops every sound at once: they were switched off.</summary>
        public void Silence()
        {
            foreach (var voice in sounds) voice.Stop();
            loop.Stop();
            hero.Stop();
            (loopVolume, lowerUntil) = (0, 0);
            voices.Forget();
        }

        // ------------------------------------------------------------ music

        public void Music(Track? track)
        {
            if (track == wanted) return;
            wanted = track;
            if (before.Track == track && track != null) { (now, before) = (before, now); return; }   // it comes back before it had gone
            End(before);
            (now, before) = (before, now);
            if (track is not { } next || set.Of(next) is not { } clip) return;
            (now.Track, now.Volume, now.Paused) = (next, 0, false);
            (now.Source.clip, now.Source.loop, now.Source.volume) = (clip, !IsEnding(next), 0);
            if (GameSound.MusicOn) Begin(now);
            else now.Paused = true;
        }

        private static bool IsEnding(Track track) => track is Track.Victory or Track.Defeat;

        private void Begin(Deck deck)
        {
            var place = deck.Track is { } track && !IsEnding(track) ? places[(int)track] : 0;
            if (IsEnding(deck.Track.Value)) deck.Volume = 1;     // its first note is part of it
            deck.Source.Play();
            if (place > 0 && place < deck.Source.clip.length - 1) deck.Source.time = place;
        }

        private void End(Deck deck)
        {
            if (deck.Track == null) return;
            deck.Source.Stop();
            deck.Source.clip = null;
            (deck.Track, deck.Volume, deck.Paused) = (null, 0, false);
        }

        private void Keep(Deck deck)
        {
            if (deck.Track is { } track && deck.Source.isPlaying) places[(int)track] = deck.Source.time;
        }

        /// <summary>One more frame.</summary>
        public void Step(float seconds)
        {
            clock += seconds;
            seconds = Mathf.Min(seconds, 0.1f);               // after a slow frame nothing jumps
            var low = clock < lowerUntil;
            lowered = Mathf.MoveTowards(lowered, low ? Lower : 1, seconds / (low ? LowerSeconds : HigherSeconds));
            Fade(now, GameSound.MusicOn ? 1 : 0, seconds);
            Fade(before, 0, seconds);
            if (before.Track != null && before.Volume <= 0) End(before);

            if (!loop.isPlaying) return;
            loop.volume = Mathf.MoveTowards(loop.volume, loopVolume, seconds / LoopSeconds);
            if (loop.volume <= 0 && loopVolume <= 0) loop.Stop();
        }

        private void Fade(Deck deck, float to, float seconds)
        {
            if (deck.Track == null) return;
            if (to > 0 && deck.Paused)
            {
                deck.Paused = false;
                if (!IsEnding(deck.Track.Value)) Begin(deck);  // an ending belongs to its moment: it doesn't come late
            }
            Keep(deck);
            deck.Volume = Mathf.MoveTowards(deck.Volume, to, seconds / FadeSeconds);
            deck.Source.volume = deck.Volume * MusicVolume * lowered;
            if (deck != now || deck.Volume > 0 || to > 0 || deck.Paused) return;
            deck.Source.Stop();                               // switched off: it doesn't use the battery
            deck.Paused = true;
        }

        // Unity stops everything when headphones go in or out: the music starts again.
        private void Restart(bool deviceWasChanged)
        {
            voices.Forget();
            loop.Stop();
            if (now.Track is not { } track || now.Paused || IsEnding(track)) return;
            Begin(now);
        }
    }
}
