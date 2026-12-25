// The real player, as the screens use it. The tests are silent on the computer's speakers.
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Sound.Tests
{
    public sealed class SoundPlayTests
    {
        private GameObject ears;
        private bool music, sounds;
        private static AudioSource[] Voices => GameSound.Player.GetComponents<AudioSource>();
        private static AudioSource[] Playing => Voices.Where(v => v.isPlaying).ToArray();
        private static AudioSource Of(string file) => Playing.FirstOrDefault(v => v.clip != null && v.clip.name == file);

        [SetUp]
        public void SetUp()
        {
            (music, sounds) = (GameSound.MusicOn, GameSound.SoundsOn);
            (GameSound.MusicOn, GameSound.SoundsOn) = (true, true);
            if (Object.FindFirstObjectByType<AudioListener>() == null) ears = new GameObject("Ears", typeof(AudioListener));
            AudioListener.volume = 0;
            Quiet();
        }

        [TearDown]
        public void TearDown()
        {
            if (Time.captureFramerate > 0) { AudioRenderer.Stop(); Time.captureFramerate = 0; GameSound.Player.enabled = true; }
            Quiet();
            AudioListener.volume = 1;
            if (ears != null) Object.Destroy(ears);
            (GameSound.MusicOn, GameSound.SoundsOn) = (music, sounds);
        }

        private static void Quiet()
        {
            GameSound.Player.Silence();
            GameSound.Music(null);
            Pass(2);
        }

        // Many frames of the player in one.
        private static void Pass(float seconds) { for (var t = 0f; t < seconds; t += 0.05f) GameSound.Player.Step(0.05f); }

        [UnityTest]
        public IEnumerator ASoundIsPlayedOnceAndTheSwitchMakesItSilent()
        {
            GameSound.Play(Sfx.Battle, GameSound.Others);
            GameSound.Play(Sfx.Battle);
            yield return null;
            Assert.AreEqual(1, Playing.Length, "the same sound twice at once");
            Assert.AreEqual(0.5f, Of("battle").volume, 0.01f);
            GameSound.SoundsOn = false;
            Assert.IsEmpty(Playing);
            GameSound.Play(Sfx.UiTap);
            GameSound.PlaySpell("tivor");
            GameSound.Loop(Sfx.March);
            Assert.IsEmpty(Playing);
        }

        [UnityTest]
        public IEnumerator OneHeroSpeaksAtATimeAndTheMusicMakesRoom()
        {
            GameSound.Music(Track.Home);
            Pass(2);
            yield return Wait(() => Of("music-home") != null, "the music of the home screen");
            var full = Of("music-home").volume;
            GameSound.Play(Sfx.HeroPick);
            GameSound.PlayHero("korrik");
            GameSound.PlayHero("veyra");
            yield return null;
            Assert.IsNull(Of("korrik-en"), "the next hero cuts the last one short");
            Assert.IsNotNull(Of("veyra-en"));
            Assert.IsNotNull(Of("hero-pick"));
            Pass(1);
            Assert.That(Of("music-home").volume, Is.LessThan(full * 0.5f));
            Pass(6);
            Assert.AreEqual(full, Of("music-home").volume, 0.01f);
            GameSound.PlayHero("somebody-new");
            GameSound.PlayHero("tivor");
            Assert.IsNotNull(Of("tivor-en"));
            GameSound.SoundsOn = false;
            Assert.IsNull(Of("tivor-en"));
            GameSound.PlayHero("mirell");
            Assert.IsNull(Of("mirell-en"));
        }

        [UnityTest]
        public IEnumerator TheMarchGoesOnUntilItIsStopped()
        {
            GameSound.Loop(Sfx.March);
            Pass(1);
            yield return null;
            Assert.IsTrue(Of("march").loop);
            Assert.AreEqual(1, Of("march").volume, 0.01f);
            GameSound.StopLoop();
            Pass(1);
            Assert.IsNull(Of("march"));
        }

        [UnityTest]
        public IEnumerator TheMusicChangesSoftlyAndGoesOnFromWhereItStopped()
        {
            GameSound.Music(Track.Planning);
            Pass(2);
            yield return Wait(() => Of("music-planning") is { time: > 0.5f }, "the planning music");
            var full = Of("music-planning").volume;
            GameSound.Music(Track.Planning);
            GameSound.Music(Track.Battle);
            Pass(0.5f);
            Assert.That(Of("music-planning").volume, Is.InRange(0.01f, full * 0.7f), "one goes away");
            Assert.That(Of("music-battle").volume, Is.InRange(0.01f, full * 0.7f), "while the other comes");
            var stopped = Of("music-planning").time;
            Pass(1);
            Assert.IsNull(Of("music-planning"));
            GameSound.Music(Track.Planning);
            Pass(2);
            yield return Wait(() => Of("music-planning") is { time: > 0 }, "the planning music again");
            Assert.That(Of("music-planning").time, Is.GreaterThanOrEqualTo(stopped - 0.1f), "it goes on, it doesn't begin again");
            Assert.AreEqual(1, Playing.Length);
        }

        [UnityTest]
        public IEnumerator TheMusicSwitchStopsItAndBringsItBack()
        {
            GameSound.MusicOn = false;
            GameSound.Music(Track.Home);
            Pass(2);
            yield return null;
            Assert.IsEmpty(Playing);
            GameSound.MusicOn = true;
            Pass(2);
            yield return Wait(() => Of("music-home") != null, "the music of the home screen");
            GameSound.MusicOn = false;
            Pass(2);
            Assert.IsEmpty(Playing);
        }

        [UnityTest]
        public IEnumerator AGreatMomentLowersTheMusicAndAnEndingPlaysOnce()
        {
            GameSound.Music(Track.Battle);
            Pass(2);
            yield return Wait(() => Of("music-battle") != null, "the battle music");
            var full = Of("music-battle").volume;
            GameSound.Play(Sfx.CapitalFell);
            Pass(0.5f);
            Assert.That(Of("music-battle").volume, Is.LessThan(full * 0.5f));
            Pass(6);
            Assert.AreEqual(full, Of("music-battle").volume, 0.01f);
            GameSound.Music(Track.Victory);
            Pass(2);
            yield return Wait(() => Of("music-victory") != null, "the victory");
            Assert.IsFalse(Of("music-victory").loop);
        }

        private static IEnumerator Wait(System.Func<bool> done, string what)
        {
            for (var end = Time.realtimeSinceStartup + 10; !done();)
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"timed out waiting for {what}");
                yield return null;
            }
        }

        /// <summary>Records a short round, as the players hear it, in unity/Logs/Sound/round.wav. Only when asked:
        ///   Unity.exe -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter Game.Sound.Tests.SoundPlayTests.ARoundByEar</summary>
        [UnityTest, Explicit]
        public IEnumerator ARoundByEar()
        {
            var script = new (float at, System.Action what)[]
            {
                (0, () => GameSound.Music(Track.Question)), (0.5f, () => GameSound.Play(Sfx.QuestionShow)), (3, () => GameSound.Play(Sfx.AnswerLock)),
                (4, () => GameSound.Play(Sfx.TimerTick)), (5, () => GameSound.Play(Sfx.TimerTick)), (6, () => GameSound.Play(Sfx.AnswerRight)),
                (8, () => GameSound.Music(Track.Planning)), (8, () => GameSound.Play(Sfx.PlanningStart)), (11, () => GameSound.Play(Sfx.LandTap)),
                (12, () => GameSound.Play(Sfx.OrderRecruit)), (13.5f, () => GameSound.Play(Sfx.OrderArmy)), (15, () => GameSound.Play(Sfx.OrderBuild)),
                (16.5f, () => GameSound.Play(Sfx.OrderSpell)), (18.5f, () => GameSound.Play(Sfx.UiConfirm)),
                (21, () => GameSound.Play(Sfx.OrdersReveal)), (22, () => GameSound.Music(Track.Battle)), (23, () => GameSound.PlaySpell("tivor")),
                (25, () => GameSound.Loop(Sfx.March)), (28, GameSound.StopLoop), (28, () => GameSound.Play(Sfx.Battle)), (30.8f, () => GameSound.Play(Sfx.BattleWon)),
                (32.5f, () => GameSound.Play(Sfx.LandCaptured)), (34.5f, () => GameSound.Play(Sfx.Battle, GameSound.Others)), (37.5f, () => GameSound.Play(Sfx.CapitalFell)),
                (43, () => GameSound.Play(Sfx.Coins)), (45, () => GameSound.Music(Track.Victory)),
            };
            yield return Record("round.wav", 58, script);
        }

        /// <summary>The same for the heroes: a player taps all six on the room's screen. In unity/Logs/Sound/heroes.wav.</summary>
        [UnityTest, Explicit]
        public IEnumerator TheHeroesByEar()
        {
            var script = new System.Collections.Generic.List<(float at, System.Action what)> { (0, () => GameSound.Music(Track.Home)) };
            foreach (var hero in new[] { "korrik", "draxen", "brakka", "veyra", "tivor", "mirell" })
                script.Add((3 + 5 * (script.Count - 1), () => { GameSound.Play(Sfx.HeroPick); GameSound.PlayHero(hero); }));
            yield return Record("heroes.wav", 34, script.ToArray());
        }

        private static IEnumerator Record(string file, int seconds, (float at, System.Action what)[] script)
        {
            const int rate = 25;
            AudioListener.volume = 1;
            Time.captureFramerate = rate;
            GameSound.Player.enabled = false;                          // its own frames follow the clock on the wall: here each one is 1/25 s
            Assert.IsTrue(AudioRenderer.Start());
            var all = new System.Collections.Generic.List<float>();
            var channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            var next = 0;
            for (var frame = 0; frame < seconds * rate; frame++)
            {
                while (next < script.Length && script[next].at <= (float)frame / rate) script[next++].what();
                GameSound.Player.Step(1f / rate);
                System.Threading.Thread.Sleep(1000 / rate);            // the music is read from its file while it plays
                using (var part = new NativeArray<float>(AudioRenderer.GetSampleCountForCaptureFrame() * channels, Allocator.Temp))
                {
                    Assert.IsTrue(AudioRenderer.Render(part));
                    all.AddRange(part);
                }
                yield return null;
            }
            var folder = Directory.CreateDirectory(Path.Combine(Application.dataPath, "..", "Logs", "Sound")).FullName;
            Save(Path.Combine(folder, file), all.ToArray(), channels, AudioSettings.outputSampleRate);
            Assert.That(all.Max(Mathf.Abs), Is.InRange(0.1f, 1.05f), "silent, or too loud");
        }

        private static void Save(string path, float[] samples, int channels, int rate)
        {
            using var w = new BinaryWriter(File.Create(path));
            w.Write("RIFF".ToCharArray()); w.Write(36 + samples.Length * 2); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(samples.Length * 2);
            foreach (var s in samples) w.Write((short)(Mathf.Clamp(s, -1, 1) * 32767));
        }
    }
}
