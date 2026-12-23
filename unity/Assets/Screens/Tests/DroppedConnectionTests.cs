// Yusf's review of #137, played on the screens with the recorded match: a tap just before the connection drops
// is not lost, nothing can be tapped while offline, and only the players tied for first place answer the
// tie-break. No graphics and no server needed, so these run with every play mode test:
//   Unity.exe -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter Game.Screens.Tests.DroppedConnectionScreens
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Client;
using Game.Net;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.Screens.Tests
{
    public sealed class DroppedConnectionScreens
    {
        private const string Sent = "GameClient (recording, not sent): ";
        private readonly List<string> sent = new();
        private readonly List<string> errors = new();

        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator AnAnswerJustBeforeADropIsNotLost()
        {
            Application.logMessageReceived += OnLog;
            try
            {
                var client = Kit.FreshClient();
                yield return Kit.LoadBoot();
                Assert.IsTrue(client.PlayingRecording, "the test recording is not playing");
                var session = Kit.Session(client);
                var lines = Recording.Read(File.ReadAllText(Path.Combine(Kit.Project, Kit.RecordingPath)));

                // The first choice question of the split.
                for (var i = 0; i < 200 && !(client.Question?.Kind == "choice"); i++) client.NextRecordedMessage();
                Assert.AreEqual("choice", client.Question?.Kind, "no choice question in the recording");
                var question = client.Question.Id;
                var questionLine = Received(lines, "question", m => (string)m["question"]?["id"] == question);
                yield return null;

                var screen = Kit.Screen("question");
                var status = screen.Q<Label>("status");
                Kit.Click(screen.Query<Button>(className: "choice").First());
                yield return null;
                Assert.AreEqual(1, sent.Count(m => m.Contains("\"type\":\"answer\"")), "the answer was not sent");
                Assert.AreEqual(Texts.Get("answerSent"), status.text);

                // The connection drops: nothing can be tapped, and what is tapped is not marked as sent.
                session.OnClosed();
                yield return null;
                Assert.AreEqual(ConnectionState.Reconnecting, client.Connection);
                Assert.IsFalse(screen.Q("choices").enabledInHierarchy, "the choices stay on while offline");

                // Back: hello, the server's welcome, the seat again (the session sends 'reconnect'), then what is
                // open now. The same question comes back, and the answer goes again in case it never arrived.
                session.OnOpened();
                session.HandleText(Received(lines, "welcome"));
                Assert.IsTrue(sent.Any(m => m.Contains("\"type\":\"reconnect\"")), "no reconnect sent");
                session.HandleText(Received(lines, "joined"));
                Assert.AreEqual(ConnectionState.Online, client.Connection);
                session.HandleText(questionLine);
                yield return null;
                Assert.AreEqual(question, client.Question?.Id);
                Assert.AreEqual(2, sent.Count(m => m.Contains("\"type\":\"answer\"")), "the answer was not sent again after reconnecting");

                // It had arrived the first time: the server says so, and the screen shows the answer as sent, with
                // no error and the choices still off.
                session.HandleText(Message(client, "{\"type\":\"error\",\"code\":\"already-answered\"}"));
                yield return null;
                Assert.AreEqual(Texts.Get("answerSent"), status.text);
                Assert.IsFalse(screen.Q("choices").enabledInHierarchy);
                Assert.IsFalse(Kit.Screen("toasts").Children().Any(t => t.ClassListContains("toast--error")), "an error toast was shown");
                CollectionAssert.IsEmpty(errors, "errors were logged");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                Kit.FreshClient();   // the next test starts the recording from the top
            }
        }

        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator OnlyTheTiedPlayersAnswerTheTieBreak()
        {
            Application.logMessageReceived += OnLog;
            try
            {
                var client = Kit.FreshClient();
                yield return Kit.LoadBoot();
                var session = Kit.Session(client);
                var lines = Recording.Read(File.ReadAllText(Path.Combine(Kit.Project, Kit.RecordingPath)));
                for (var i = 0; i < 200 && client.View == null; i++) client.NextRecordedMessage();
                Assert.AreEqual("p1", client.MyId);
                var viewLine = Received(lines, "view");

                // The match ends with p2 and p3 tied for first place: p1 (this phone) only watches.
                session.Handle(TieView(viewLine, client, ("p2", 6, 30), ("p3", 6, 30), ("p1", 6, 12), ("p4", 2, 40)));
                session.HandleText(Message(client, "{\"type\":\"question\",\"question\":{\"id\":\"tie-1\",\"theme\":\"history\",\"kind\":\"number\",\"text\":{\"ar\":\"س\",\"en\":\"Q\"}},\"phase\":\"split\",\"endsAt\":" + (client.ServerNow + 15000) + "}"));
                yield return null;
                Assert.AreEqual(Step.RoundQuestion, client.Step);
                var screen = Kit.Screen("question");
                Assert.IsFalse(screen.Q("number").enabledInHierarchy, "a player who isn't tied can answer the tie-break");
                Assert.AreEqual(Texts.Get("tieWatching"), screen.Q<Label>("status").text);

                // Tied with p2 this time: p1 answers.
                session.Handle(TieView(viewLine, client, ("p1", 6, 30), ("p2", 6, 30), ("p3", 5, 30), ("p4", 2, 40)));
                yield return null;
                Assert.IsTrue(screen.Q("number").enabledInHierarchy, "a tied player can't answer the tie-break");
                Assert.AreEqual("", screen.Q<Label>("status").text);
                CollectionAssert.IsEmpty(errors, "errors were logged");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                Kit.FreshClient();
            }
        }

        /// <summary>The first message of this type the phone received in the recording, as the server sent it.</summary>
        private static string Received(List<RecordedLine> lines, string type, System.Func<JObject, bool> match = null) =>
            lines.First(l => l.In != null && (string)l.In["type"] == type && (match == null || match(l.In))).In.ToString(Newtonsoft.Json.Formatting.None);

        /// <summary>A recorded view, at the end of the match ('finished'), with this ranking.</summary>
        private static ServerMessage TieView(string viewLine, GameClient client, params (string player, int governorates, int points)[] ranking)
        {
            var json = JObject.Parse(viewLine);
            json["now"] = client.ServerNow;
            json["view"]["state"]["phase"] = "finished";
            json["view"]["ranking"] = new JArray(ranking.Select(r => new JObject { ["player"] = r.player, ["governorates"] = r.governorates, ["controlPoints"] = r.points }));
            return Json.ReadServerMessage(json);
        }

        private static string Message(GameClient client, string body) => "{\"now\":" + client.ServerNow + "," + body.Substring(1);

        private void OnLog(string message, string stack, LogType type)
        {
            if (message.StartsWith(Sent)) sent.Add(message.Substring(Sent.Length));
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
        }
    }
}
