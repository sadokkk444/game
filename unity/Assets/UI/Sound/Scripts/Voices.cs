// Which sounds may play together (art/sound/README.md, "Rules"): at most four, and the same one at most once every 0.1 s, so that ten
// battles don't become noise. When all are busy, the one nearest to its end makes room, but a great moment never makes room for a
// smaller sound. Only numbers: SoundPlayer has the real voices, and the tests play with these.
using System;

namespace Game.Sound
{
    internal sealed class Voices
    {
        public const int Many = 4;
        public const float Again = 0.1f;             // seconds

        private readonly (float ends, bool great)[] voices = new (float, bool)[Many];
        private readonly float[] last = new float[Enum.GetValues(typeof(Sfx)).Length];

        public Voices() => Forget();

        /// <summary>The moments that must be heard whatever else happens.</summary>
        public static bool IsGreat(Sfx sound) => sound is Sfx.CapitalFell or Sfx.GreatWar;

        /// <summary>The voice for a sound that starts now, or -1 when it must not play. <paramref name="free"/>: how many voices there are
        /// for it now.</summary>
        public int Take(Sfx sound, float now, float length, int free = Many)
        {
            if (now - last[(int)sound] < Again) return -1;
            int busy = 0, first = -1, soonest = -1;
            for (var i = 0; i < Many; i++)
            {
                if (voices[i].ends <= now) { if (first < 0) first = i; continue; }
                busy++;
                if (voices[i].great && !IsGreat(sound)) continue;
                if (soonest < 0 || voices[i].ends < voices[soonest].ends) soonest = i;
            }
            var voice = busy < free ? first : soonest;
            if (voice < 0) return -1;
            voices[voice] = (now + length, IsGreat(sound));
            last[(int)sound] = now;
            return voice;
        }

        public int Busy(float now)
        {
            var many = 0;
            foreach (var voice in voices) if (voice.ends > now) many++;
            return many;
        }

        /// <summary>Everything is silent.</summary>
        public void Forget()
        {
            Array.Fill(voices, (float.MinValue, false));
            Array.Fill(last, float.MinValue);
        }
    }
}
