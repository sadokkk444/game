// Helpers for the game client's tests (#133): a fake transport and clock, and the recorded match.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Net;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Game.Client.Tests
{
    public sealed class FakeTransport : ITransport
    {
        public readonly List<JObject> Sent = new List<JObject>();
        public int Drops;

        public void Send(string text) => Sent.Add(JObject.Parse(text));
        public void Drop() => Drops++;

        public JObject Last => Sent.LastOrDefault();
        public IEnumerable<JObject> OfType(string type) => Sent.Where(m => (string)m["type"] == type);
    }

    public sealed class FakeClock
    {
        public long Now = 1_800_000_000_000;
        public long Read() => Now;
    }

    public static class TestKit
    {
        public static string RecordingPath => Path.Combine(Application.dataPath, "Scripts/Game/Recordings/vs-bots-draxen.txt");

        private static List<RecordedLine> recorded;
        public static List<RecordedLine> Recorded => recorded ?? (recorded = Recording.Read(File.ReadAllText(RecordingPath)));

        public static IEnumerable<JObject> Received => Recorded.Where(l => l.In != null).Select(l => l.In);

        /// <summary>A session that has said hello, with every recorded message handed to it until `until` is true after one.</summary>
        public static GameSession Session(FakeTransport transport, FakeClock clock, ISeatStore seats = null, System.Func<GameSession, ServerMessage, bool> until = null)
        {
            var session = new GameSession(transport, seats ?? new MemorySeatStore(), clock.Read, "test");
            session.OnConnecting();
            session.OnOpened();
            if (until == null) return session;
            foreach (var json in Received)
            {
                var message = Json.ReadServerMessage(json);
                clock.Now = message.Now;
                session.Handle(message);
                if (until(session, message)) break;
            }
            return session;
        }

        /// <summary>The first planning of the recording where the player has an army that may attack: options ready, no order yet.</summary>
        public static GameSession InPlanning(FakeTransport transport, FakeClock clock) =>
            Session(transport, clock, until: (s, m) => m is OrdersCheckedMessage c && c.Results.Length == 0
                && c.Options.Governorates.Values.Any(g => g.Targets.Any(t => t.Attack && t.Error == null)));

        public static ServerMessage Message(string json) => Json.ReadServerMessage(json);

        public static ServerMessage OrdersChecked(int round, int count, long now) => Message(
            $"{{\"type\":\"orders-checked\",\"now\":{now},\"round\":{round},\"results\":[{string.Join(",", Enumerable.Repeat("null", count))}]," +
            $"\"details\":[{string.Join(",", Enumerable.Repeat("{\"cost\":{\"attack\":1,\"defence\":0}}", count))}]," +
            "\"options\":{\"left\":{\"attack\":0,\"defence\":0},\"governorates\":{},\"spell\":{\"error\":null},\"capital\":[],\"pactOffer\":[],\"pactAccept\":[],\"gift\":[],\"rebelArmy\":[]}}");
    }
}
