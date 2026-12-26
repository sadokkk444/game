// What the player hears on the screens (#106): the whole recorded match, a few messages by hand, and the two switches. The computer stays
// silent meanwhile. No graphics and no server needed, so these run with every play mode test:
//   Unity.exe -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter Game.Screens.Tests.SoundsOnScreens
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Client;
using Game.Net;
using Game.Sound;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.Screens.Tests
{
    public sealed class SoundsOnScreens
    {
        private const float Mine = 1, Theirs = GameSound.Others;

        private readonly List<(string name, float volume)> heard = new();
        private readonly List<string> music = new(), errors = new();
        private readonly Dictionary<string, int> counted = new();
        private GameClient client;
        private bool musicOn, soundsOn;
        private Lang language;

        private string[] Names => heard.Select(h => h.name).ToArray();
        private int Count(string name) => heard.Count(h => h.name == name);

        [SetUp]
        public void SetUp()
        {
            (musicOn, soundsOn, language) = (GameSound.MusicOn, GameSound.SoundsOn, Texts.Lang);
            (GameSound.MusicOn, GameSound.SoundsOn) = (true, true);
            Forget();
            errors.Clear();
            ScreenSounds.Heard += Hear;
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            ScreenSounds.Heard -= Hear;
            Application.logMessageReceived -= OnLog;
            (GameSound.MusicOn, GameSound.SoundsOn) = (musicOn, soundsOn);
            Texts.Set(language);
        }

        private void Hear(string name, float volume)
        {
            if (name.StartsWith("Music")) music.Add(name);
            else heard.Add((name, volume));
        }

        private void Forget() { heard.Clear(); music.Clear(); }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
        }

        // The recording from the top. Nothing waits in the line: each time the sounds look at the clock, a long time has passed.
        private IEnumerator Begin()
        {
            client = Kit.FreshClient();
            yield return Kit.LoadBoot();
            Assert.IsTrue(client.PlayingRecording, "the test recording is not playing");
            Assert.AreEqual(0, AudioListener.volume, "the computer would play it aloud");
            var time = 0f;
            ScreensController.Instance.Sounds.Clock = () => time += 100;
            yield return null;
        }

        private IEnumerator Until(Func<bool> there)
        {
            for (var i = 0; i < 5000 && !there(); i++) client.NextRecordedMessage();
            Assert.IsTrue(there(), "the recording never comes there");
            yield return null;
            Forget();
        }

        private void Get(string body) => Kit.Session(client).HandleText("{\"now\":" + client.ServerNow + "," + body + "}");

        private void Ask(string id, long milliseconds) =>
            Get($"\"type\":\"question\",\"question\":{{\"id\":\"{id}\",\"theme\":\"history\",\"kind\":\"true-false\",\"text\":{{\"ar\":\"س\",\"en\":\"Q\"}}}},\"phase\":\"split\",\"endsAt\":{client.ServerNow + milliseconds}");

        private void Close(string id, params string[] right) =>
            Get($"\"type\":\"question-result\",\"questionId\":\"{id}\",\"answer\":1,\"correct\":{new JArray(right)},\"ranking\":{new JArray(right)}");

        [UnityTest, Timeout(4 * 60 * 1000), PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator AWholeMatchIsHeard()
        {
            yield return Begin();
            counted.Clear();
            var received = Recording.Read(File.ReadAllText(Path.Combine(Kit.Project, Kit.RecordingPath))).Where(l => l.In != null).Select(l => Json.ReadServerMessage(l.In)).ToList();
            var (me, before) = (received.OfType<JoinedMessage>().Single().PlayerId, "");
            CollectionAssert.AreEqual(new[] { "MusicHome" }, music.Distinct());

            // What the match itself says must be heard.
            var expected = new Dictionary<string, int> { ["MatchStart"] = 1, ["CapitalReveal"] = 1, ["GreatWar"] = 1, ["HeroPick"] = 1 };
            void Expect(string name, bool really = true) { if (really) expected[name] = expected.GetValueOrDefault(name) + 1; }
            var (owned, turn, planned, secrets) = (new HashSet<string>(), false, 0, 0);
            var steps = new Dictionary<Step, string>();
            foreach (var message in received)
            {
                heard.Clear();
                client.NextRecordedMessage();
                yield return null;
                if (music.Count > 0) steps[client.Step] = music[^1];
                switch (message)
                {
                    case QuestionMessage: Expect("QuestionShow"); break;
                    case QuestionResultMessage result: Expect("AnswerRight", result.Correct.Contains(me)); break;
                    case RoundResultMessage: Expect("OrdersReveal"); break;
                    case RoundEndMessage: Expect("Coins"); break;
                    case QuickChatMessage: Expect("Chat"); break;
                }
                var state = client.View?.State;
                if (state != null && (state.Phase == "split" || before == "split"))
                {
                    var now = state.Governorates.Where(g => g.Value.Owner != null).ToDictionary(g => g.Key, g => g.Value.Owner);
                    var taken = now.Where(g => owned.Add(g.Key)).ToList();
                    Expect("LandTaken", taken.Count > 0);
                    if (taken.Count > 0) CollectionAssert.Contains(heard, ("LandTaken", taken.Any(g => g.Value == me) ? Mine : Theirs));
                }
                var myTurn = state?.Phase is "split" or "capital" && client.View.Pickable?.Length > 0;
                Expect("YourTurn", myTurn && !turn);
                if (message is ViewMessage && state?.Phase == "planning" && state.Round > planned) { planned = state.Round; Expect("PlanningStart"); }
                (turn, before) = (myTurn, state?.Phase);

                // The others' orders are secret until the results: only the clock, and the drum when the orders are shown.
                if (client.Step is Step.Planning or Step.Reveal)
                    foreach (var name in Names.Except(new[] { "PlanningStart", "AnswerRight", "TimerTick", "GreatWar", "OrdersReveal" })) { secrets++; Debug.Log($"{name} in {client.Step}"); }
                foreach (var name in Names) counted[name] = counted.GetValueOrDefault(name) + 1;
            }

            Assert.AreEqual(Step.MatchOver, client.Step);
            Assert.AreEqual(0, secrets, "sounds that give a secret away");
            foreach (var (name, many) in expected.Where(e => e.Key != "Coins")) Assert.AreEqual(many, counted.GetValueOrDefault(name), name);
            Assert.That(counted["Coins"], Is.GreaterThanOrEqualTo(expected["Coins"]), "the income of each round, and the spoils");
            foreach (var name in new[] { "Battle", "BattleWon", "BattleLost", "LandCaptured", "CapitalFell", "RegionDone", "HeroWounded", "Rebel", "SpellVeyra", "SpellDraxen" }) Assert.That(counted.GetValueOrDefault(name), Is.GreaterThan(0), name);
            foreach (var name in new[] { "AnswerWrong", "TimeUp", "UiError", "UiNotice", "RoomJoin" }) Assert.AreEqual(0, counted.GetValueOrDefault(name), name);

            foreach (var (step, track) in new[] { (Step.Room, "MusicHome"), (Step.SplitQuestion, "MusicQuestion"), (Step.SplitPick, "MusicPlanning"), (Step.Capital, "MusicPlanning"), (Step.RoundQuestion, "MusicQuestion"), (Step.MatchOver, client.Result.Winner == me ? "MusicVictory" : "MusicDefeat") })
                Assert.AreEqual(track, steps[step], step.ToString());
            CollectionAssert.IsSubsetOf(new[] { "MusicBattle", "MusicGreatWar" }, music);
            Assert.That(music.LastIndexOf("MusicBattle"), Is.LessThan(music.IndexOf("MusicGreatWar")), "the Great War's music stays in place of the others");
            Assert.That(music.LastIndexOf("MusicPlanning"), Is.LessThan(music.IndexOf("MusicGreatWar")));
            CollectionAssert.IsEmpty(errors, "errors were logged");
            Kit.FreshClient();
        }

        [Test]
        public void ARoundIsHeardOnceInOrderAndOnesOwnPartIsLouder()
        {
            Battle Fight(string a, string b, string winner) => new() { Kind = "assault", At = "x", Sides = new List<BattleSide> { new() { Player = a }, new() { Player = b } }, Winner = winner };
            var round = new RoundResultView
            {
                Round = 3,
                Battles = new List<Battle> { Fight("p2", "p3", "p3"), Fight("p1", null, "p1"), Fight("p4", "p1", "p4"), Fight("p2", "p4", "p4") },
                Events = new List<MatchEvent>
                {
                    new() { Type = "spell", Player = "p2", Hero = "tivor" }, new() { Type = "spell", Player = "p1", Hero = "draxen" }, new() { Type = "spell", Player = "p3", Hero = "somebody-new" },
                    new() { Type = "captured", At = "x", By = "p2", From = "p3" }, new() { Type = "captured", At = "y", By = "p4", From = "p1" }, new() { Type = "captured", At = "z", By = "p2", From = null },
                    new() { Type = "spoils", Player = "p3", Attack = 2 }, new() { Type = "region-completed", By = "p2" }, new() { Type = "became-rebel", Player = "p3" },
                    new() { Type = "capital-fell", By = "p4", Owner = "p3" }, new() { Type = "hero-wounded", Player = "p4" }, new() { Type = "traitor", Player = "p2" }, new() { Type = "pact-signed", A = "p1", B = "p4" },
                    new() { Type = "upkeep-removed", Player = "p1" }, new() { Type = "something-new", Player = "p1" },
                },
            };
            CollectionAssert.AreEqual(new[]
            {
                (Sfx.SpellTivor, Theirs), (Sfx.SpellDraxen, Mine), (Sfx.Battle, Mine), (Sfx.BattleWon, Mine), (Sfx.BattleLost, Mine), (Sfx.LandCaptured, Mine), (Sfx.CapitalFell, Mine),
                (Sfx.RegionDone, Theirs), (Sfx.HeroWounded, Theirs), (Sfx.Traitor, Mine), (Sfx.PactSigned, Mine), (Sfx.Rebel, Mine),
            }, ScreenSounds.SoundsOf(round, "p1"), "the others' spoils are not heard");
            CollectionAssert.AreEqual(new[] { (Sfx.Battle, Theirs) }, ScreenSounds.SoundsOf(new RoundResultView { Battles = new List<Battle> { Fight("p2", "p3", "p3") } }, "p1"));
            CollectionAssert.IsEmpty(ScreenSounds.SoundsOf(new RoundResultView(), "p1"));
        }

        /// <summary>With the real clock: the horns of planning wait for the bells of the right answer.</summary>
        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator WhatComesTogetherIsHeardOneAfterAnother()
        {
            yield return Begin();
            yield return Until(() => client.Step == Step.RoundQuestion && client.Question != null);
            var time = 1e7f;                        // later than all that was said
            var sounds = ScreensController.Instance.Sounds;
            sounds.Clock = () => time;
            for (var i = 0; i < 40 && client.Step != Step.Planning; i++) client.NextRecordedMessage();
            Assert.AreEqual(Step.Planning, client.Step);
            CollectionAssert.AreEqual(new[] { "AnswerRight" }, Names);
            yield return null;
            CollectionAssert.DoesNotContain(Names, "PlanningStart");
            time += 1000;
            yield return null;
            CollectionAssert.Contains(Names, "PlanningStart");
            Kit.FreshClient();
        }

        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator AnAnswerIsRightOrWrongAndWithoutOneTheTimeIsUp()
        {
            yield return Begin();
            yield return Until(() => client.Question?.Kind == "choice");
            Kit.Click(Kit.Screen("question").Query<Button>(className: "choice").First());
            CollectionAssert.AreEqual(new[] { "AnswerLock" }, Names);
            Forget();
            Close(client.Question.Id, "p2");
            CollectionAssert.AreEqual(new[] { "AnswerWrong" }, Names);

            // No answer: the last seconds tick, then the time is up, once.
            Forget();
            Ask("late", 1300);
            var ends = client.QuestionEndsAt;
            CollectionAssert.AreEqual(new[] { "QuestionShow" }, Names);
            while (client.ServerNow < ends + 100) yield return null;
            CollectionAssert.AreEqual(new[] { "QuestionShow", "TimerTick", "TimerTick", "TimeUp" }, Names);
            Close("late");
            Assert.AreEqual(1, Count("TimeUp"));
            Assert.AreEqual(0, Count("AnswerWrong"), "they sent nothing");

            // It is closed at the very moment it ends, before a frame saw it: the time is up too.
            Forget();
            Ask("later", 0);
            Close("later");
            CollectionAssert.AreEqual(new[] { "QuestionShow", "TimeUp" }, Names);

            // Everyone has answered early, but this player was away: nothing.
            Forget();
            Ask("early", 9000);
            Close("early", "p2");
            CollectionAssert.AreEqual(new[] { "QuestionShow" }, Names);
            CollectionAssert.IsEmpty(errors, "errors were logged");
            Kit.FreshClient();
        }

        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator EveryButtonIsHeardAndEachOrderHasItsSound()
        {
            yield return Begin();
            var home = Kit.Screen("home");
            Forget();
            Kit.Click(home.Q("seats").Query<Button>().First());
            CollectionAssert.AreEqual(new[] { "UiTap" }, Names);
            home.Q<TextField>("name").value = "";
            Forget();
            home.Q<Button>("vsBots").SetEnabled(true);
            Kit.Click(home.Q<Button>("vsBots"));
            CollectionAssert.AreEqual(new[] { "UiTap", "UiError" }, Names, "no name: the message is heard too");

            // The room: the hero is heard when the server says they are the player's.
            yield return Until(() => client.Room != null);
            var room = Kit.Screen("room");
            Kit.Click(room.Query<Button>(className: "hero-card").First());
            CollectionAssert.AreEqual(new[] { "UiTap" }, Names);
            while (Count("HeroPick") == 0 && client.View == null) client.NextRecordedMessage();
            Assert.AreEqual(1, Count("HeroPick"));
            Forget();
            string Room(params string[] players) => $"\"type\":\"room\",\"room\":{{\"code\":\"{client.Room.Code}\",\"mode\":\"solo\",\"seats\":4,\"host\":\"p1\",\"matchmaking\":false,\"botLevel\":\"normal\",\"started\":false,\"players\":[{string.Join(",", players)}]}}";
            var (first, friend, bot) = ("{\"id\":\"p1\",\"name\":\"Player\",\"bot\":false,\"connected\":true,\"hero\":\"draxen\"}", "{\"id\":\"p2\",\"name\":\"Friend\",\"bot\":false,\"connected\":true}", "{\"id\":\"p3\",\"name\":\"Bot 1\",\"bot\":true,\"connected\":true}");
            Get(Room(first, bot));
            CollectionAssert.IsEmpty(Names, "a bot has no door");
            Get(Room(first, friend, bot));
            CollectionAssert.AreEqual(new[] { "RoomJoin" }, Names);
            Get("\"type\":\"player-connection\",\"playerId\":\"p2\",\"connected\":false");
            CollectionAssert.AreEqual(new[] { "RoomJoin", "UiNotice" }, Names);
            Forget();
            room.Q<Button>("start").SetEnabled(true);
            Kit.Click(room.Q<Button>("start"));
            CollectionAssert.AreEqual(new[] { "UiConfirm" }, Names);

            // The split: a land, then the button.
            yield return Kit.MapReady();
            yield return Until(() => client.Step == Step.SplitPick && client.View?.Pickable?.Length > 0);
            for (var i = 0; i < 3; i++) yield return null;
            Kit.TapLand(client.View.Pickable[0]);
            yield return null;
            Kit.Click(Kit.Screen("pick").Q<Button>("choose"));
            CollectionAssert.AreEqual(new[] { "LandTap", "UiConfirm" }, Names);

            // Planning.
            yield return Until(() => client.Step == Step.Planning && client.Checked?.Options != null);
            for (var i = 0; i < 4; i++) yield return null;
            var planning = Kit.Screen("planning");
            var options = JObject.Parse(File.ReadLines(Path.Combine(Kit.Project, Kit.RecordingPath)).First(l => l.Contains("\"orders-checked\"")))["in"]["options"];
            void Check(params string[] results) => Get($"\"type\":\"orders-checked\",\"round\":{client.View.State.Round},\"results\":{new JArray(results.Select(r => r == null ? JValue.CreateNull() : (JToken)r))},\"details\":{new JArray(results.Select(_ => JValue.CreateNull()))},\"options\":{options}");
            Button Named(string text) => planning.Query<Button>(className: "btn-small").ToList().FirstOrDefault(b => b.text == text);
            Kit.TapTown(client.View.State.Players.First(p => p.Id == client.MyId).Capital);
            CollectionAssert.AreEqual(new[] { "LandTap" }, Names);
            Forget();
            Kit.Click(Named(Texts.Get("recruitUnit", ("unit", Texts.Unit("infantry")))));
            CollectionAssert.AreEqual(new[] { "OrderRecruit" }, Names);
            Check("not-enough-attack");
            CollectionAssert.AreEqual(new[] { "OrderRecruit", "UiError" }, Names, "the server refuses it");
            Kit.Click(Named(Texts.Get("recruitUnit", ("unit", Texts.Unit("infantry")))));
            Check("not-enough-attack", null);
            CollectionAssert.AreEqual(new[] { "OrderRecruit", "UiError", "OrderRecruit" }, Names, "only the first one is refused: that was heard");
            Forget();
            Kit.Click(Named("×"));
            Check((string)null);
            CollectionAssert.AreEqual(new[] { "UiBack" }, Names);
            Forget();
            Kit.Click(planning.Q<Button>("done"));
            Kit.Click(planning.Q<Button>("done"));
            CollectionAssert.AreEqual(new[] { "UiConfirm", "UiBack" }, Names, "I'm done, then change my orders");
            CollectionAssert.IsEmpty(errors, "errors were logged");
            Kit.FreshClient();
        }

        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator ALostConnectionIsHeardOnceAndNothingIsHeardTwiceAfterIt()
        {
            yield return Begin();
            yield return Until(() => client.Question?.Kind == "choice");
            var lines = Recording.Read(File.ReadAllText(Path.Combine(Kit.Project, Kit.RecordingPath)));
            string Received(string type, Func<JObject, bool> match = null) => lines.First(l => l.In != null && (string)l.In["type"] == type && (match == null || match(l.In))).In.ToString(Newtonsoft.Json.Formatting.None);
            var (session, open) = (Kit.Session(client), client.Question.Id);
            session.OnClosed();
            session.OnConnecting();
            yield return null;
            CollectionAssert.AreEqual(new[] { "UiNotice" }, Names);
            session.OnOpened();
            session.HandleText(Received("welcome"));
            session.HandleText(Received("joined"));
            session.HandleText(Received("room"));
            session.HandleText(Received("question", m => (string)m["question"]?["id"] == open));
            yield return null;
            Assert.AreEqual(open, client.Question?.Id);
            CollectionAssert.AreEqual(new[] { "UiNotice", "UiNotice" }, Names, "lost, and back: the question was heard before");
            CollectionAssert.IsEmpty(errors, "errors were logged");
            Kit.FreshClient();
        }

        /// <summary>On every screen, phone or tablet, in both languages: the two switches are there, nothing lies over them, and they work.</summary>
        [UnityTest, Timeout(4 * 60 * 1000), PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator TheTwoSwitchesAreOnEveryScreen()
        {
            var sizes = new[] { new Vector2Int(1600, 720), new Vector2Int(1280, 720), new Vector2Int(1024, 768) }.Select(s => new RenderTexture(s.x, s.y, 24)).ToList();
            try
            {
                yield return Begin();
                yield return Kit.MapReady();
                var screens = ScreensController.Instance;
                var seen = new HashSet<string>();
                for (var i = 0; i < 5000 && client.Result == null; i++)
                {
                    if (i > 0) client.NextRecordedMessage();
                    if (!seen.Add(screens.Current.GetType().Name + (screens.Current is ResultsScreen ? client.Step : ""))) continue;
                    var root = screens.Current.Root;
                    foreach (var size in sizes)
                    foreach (var lang in new[] { Lang.Ar, Lang.En })
                    {
                        Texts.Set(lang);
                        screens.RenderTo(size);
                        for (var f = 0; f < 4; f++) yield return null;
                        var where = $"{screens.Current.GetType().Name}, {size.width} x {size.height}, {lang}";
                        var switches = root.Query<SoundSwitch>().ToList();
                        CollectionAssert.AreEqual(new[] { true, false }, switches.Select(s => s.Music), where);
                        foreach (var one in switches)
                        {
                            Assert.IsTrue(Kit.IsSeen(one), where);
                            Assert.IsTrue(screens.Root.worldBound.Contains(one.worldBound.min) && screens.Root.worldBound.Contains(one.worldBound.max), $"{where}: off the screen");
                            Assert.AreEqual(one, one.panel.Pick(one.worldBound.center), $"{where}: something lies over it");
                            foreach (var text in root.Query<TextElement>().ToList().Where(t => t is not SoundSwitch && !string.IsNullOrEmpty(t.text) && Kit.IsSeen(t)))
                                Assert.IsFalse(Written(text).Overlaps(one.worldBound), $"{where}: it lies over \"{text.text}\"");
                        }
                    }

                    // Off and on again, from this screen, and all the others know it.
                    foreach (var one in root.Query<SoundSwitch>().ToList())
                    foreach (var on in new[] { false, true })
                    {
                        Kit.Click(one);
                        Assert.AreEqual(one.Music ? on : true, GameSound.MusicOn);
                        Assert.AreEqual(one.Music ? true : on, GameSound.SoundsOn);
                        Assert.IsTrue(screens.Root.Query<SoundSwitch>().ToList().Where(s => s.Music == one.Music).All(s => s.On == on));
                        var said = Kit.Screen("toasts").Children().OfType<Label>().Select(l => l.text).ToList();
                        Assert.AreEqual(1, said.Count(t => new[] { "musicOn", "musicOff", "soundsOn", "soundsOff" }.Any(k => Texts.Get(k) == t)), "one message at a time");
                        CollectionAssert.Contains(said, Texts.Get((one.Music ? "music" : "sounds") + (on ? "On" : "Off")));
                    }
                }
                CollectionAssert.AreEquivalent(new[] { "HomeScreen", "RoomScreen", "QuestionScreen", "PickScreen", "PlanningScreen", "ResultsScreenReveal", "ResultsScreenResolution", "ResultsScreenRoundEnd", "MatchOverScreen" }, seen);
                CollectionAssert.IsEmpty(errors, "errors were logged");
            }
            finally
            {
                if (ScreensController.Instance != null) ScreensController.Instance.RenderTo(null);
                foreach (var size in sizes) size.Release();
                Kit.FreshClient();
            }
        }

        // Where the words of a label are: its box may be much wider.
        private static Rect Written(TextElement text)
        {
            var box = text.worldBound;
            if (text is Button) return box;
            var wide = Mathf.Min(box.width, text.MeasureTextSize(text.text, text.contentRect.width, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined).x);
            Assert.That(wide, Is.GreaterThan(0), $"\"{text.text}\" was not measured");
            var align = text.resolvedStyle.unityTextAlign.ToString();
            return new Rect(align.EndsWith("Left") ? box.xMin : align.EndsWith("Right") ? box.xMax - wide : box.center.x - wide / 2, box.yMin, wide, box.height);
        }
    }

    /// <summary>The tests are silent on the computer's speakers.</summary>
    [SetUpFixture]
    public sealed class Silence
    {
        [OneTimeSetUp]
        public void SetUp() => AudioListener.volume = 0;

        [OneTimeTearDown]
        public void TearDown() => AudioListener.volume = 1;
    }
}
