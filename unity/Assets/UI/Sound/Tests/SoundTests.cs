// The names, the files and the rules of the sounds (art/sound/README.md).
using System.IO;
using System.Linq;
using Game.Sound.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Sound.Tests
{
    public sealed class SoundTests
    {
        [Test]
        public void EveryNameHasItsFileAndEveryFileItsName()
        {
            var names = SoundCollector.Names<Sfx>().Select(SoundFiles.Of).Concat(SoundCollector.Names<Track>().Select(SoundFiles.Of));
            var files = Directory.GetFiles(SoundCollector.From, "*.ogg").Select(Path.GetFileNameWithoutExtension);
            CollectionAssert.AreEquivalent(files, names);
        }

        [Test]
        public void TheAppFindsEverySound()
        {
            var set = Resources.Load<SoundSet>(SoundSet.Name);
            Assert.IsNotNull(set, "Game > Sound > Collect Sounds");
            foreach (var sound in SoundCollector.Names<Sfx>()) Assert.AreEqual(SoundFiles.Of(sound), set.Of(sound)?.name, "out of date: Game > Sound > Collect Sounds");
            foreach (var track in SoundCollector.Names<Track>()) Assert.AreEqual(SoundFiles.Of(track), set.Of(track)?.name, "out of date: Game > Sound > Collect Sounds");
        }

        [Test]
        public void SoundsStartAtOnceAndMusicIsReadFromTheFile()
        {
            var set = Resources.Load<SoundSet>(SoundSet.Name);
            foreach (var clip in set.sounds) Assert.IsTrue(clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.preloadAudioData && clip.channels == 1, clip.name);
            foreach (var clip in set.music) Assert.IsTrue(clip.loadType == AudioClipLoadType.Streaming, clip.name);
        }

        [Test]
        public void EveryHeroHasTheSoundOfTheirSpell()
        {
            var spells = new[] { "veyra", "korrik", "draxen", "brakka", "tivor", "mirell" }.Select(GameSound.SpellOf).ToList();
            CollectionAssert.AreEquivalent(SoundCollector.Names<Sfx>().Where(s => s.ToString().StartsWith("Spell")).Cast<Sfx?>(), spells);
            Assert.IsNull(GameSound.SpellOf("somebody-new"));
            Assert.IsNull(GameSound.SpellOf(null));
        }

        [Test]
        public void EveryHeroHasALineAndArabicFallsBackToEnglish()
        {
            var set = Resources.Load<SoundSet>(SoundSet.Name);
            CollectionAssert.AreEqual(SoundCollector.HeroFiles(), set.heroes.Select(c => c != null ? c.name : null), "out of date: Game > Sound > Collect Sounds");
            foreach (var hero in new[] { "veyra", "korrik", "draxen", "brakka", "tivor", "mirell" })
            {
                var line = set.Hero(hero, "en");
                Assert.AreEqual(hero + "-en", line?.name);
                Assert.That(line.length, Is.InRange(1, 4), hero);
                Assert.IsTrue(line.loadType == AudioClipLoadType.DecompressOnLoad && line.preloadAudioData && line.channels == 1, hero);
                Assert.IsNotNull(set.Hero(hero, "ar"), hero);
            }
            Assert.IsNull(set.Hero("somebody-new", "en"));
            Assert.IsNull(set.Hero(null, "en"));
        }

        [Test]
        public void TheSameSoundWaitsATenthOfASecond()
        {
            var voices = new Voices();
            Assert.AreNotEqual(-1, voices.Take(Sfx.Battle, 5, 2));
            Assert.AreEqual(-1, voices.Take(Sfx.Battle, 5.05f, 2));
            Assert.AreNotEqual(-1, voices.Take(Sfx.UiTap, 5.05f, 0.1f), "another sound doesn't wait");
            Assert.AreNotEqual(-1, voices.Take(Sfx.Battle, 5.11f, 2));
        }

        [Test]
        public void TenBattlesAreNeverMoreThanFourSounds()
        {
            var voices = new Voices();
            for (var i = 0; i < 10; i++)
            {
                Assert.AreNotEqual(-1, voices.Take(Sfx.Battle, i * 0.2f, 2.7f), "the newest one is heard");
                Assert.That(voices.Busy(i * 0.2f), Is.LessThanOrEqualTo(Voices.Many));
            }
            Assert.AreEqual(0, voices.Busy(20));
        }

        [Test]
        public void TheOneNearestToItsEndMakesRoomButNeverAGreatMoment()
        {
            var voices = new Voices();
            var great = voices.Take(Sfx.CapitalFell, 0, 1);               // it would end first
            var battle = voices.Take(Sfx.Battle, 0, 3);
            voices.Take(Sfx.RegionDone, 0, 5);
            voices.Take(Sfx.Rebel, 0, 4);
            Assert.AreEqual(battle, voices.Take(Sfx.Coins, 0.5f, 1));
            Assert.AreEqual(great, voices.Take(Sfx.Chat, 1.2f, 1), "its voice is free after its end");

            voices.Forget();
            for (var i = 0; i < Voices.Many; i++) voices.Take(Sfx.CapitalFell, i, 10);
            Assert.AreEqual(-1, voices.Take(Sfx.UiTap, 5, 0.1f));
            Assert.AreEqual(0, voices.Take(Sfx.GreatWar, 5, 4), "a great moment only gives way to another");
        }

        [Test]
        public void ALoopTakesTheRoomOfOneSound()
        {
            var voices = new Voices();
            foreach (var sound in new[] { Sfx.Battle, Sfx.Coins, Sfx.Rebel, Sfx.Traitor }) voices.Take(sound, 0, 2, Voices.Many - 1);
            Assert.AreEqual(Voices.Many - 1, voices.Busy(0));
        }
    }
}
