// Reading and writing the messages against a whole recorded match (#133).
using System.Collections.Generic;
using System.Linq;
using Game.Net;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    public sealed class MessageTests
    {
        [Test]
        public void EveryRecordedMessageIsRead()
        {
            var types = new Dictionary<string, int>();
            foreach (var json in TestKit.Received)
            {
                var type = (string)json["type"];
                var message = Json.ReadServerMessage(json);
                Assert.IsNotNull(message, $"'{type}' was not read");
                Assert.AreEqual(type, message.Type);
                Assert.Greater(message.Now, 0, type);
                types[type] = types.TryGetValue(type, out var n) ? n + 1 : 1;
            }
            foreach (var type in new[] { "welcome", "joined", "room", "quick-chat", "match-started", "question", "question-result", "view",
                                         "orders-checked", "preview-checked", "ready-players", "reveal", "round-result", "round-end", "match-over" })
                Assert.IsTrue(types.ContainsKey(type), $"the recording has no '{type}'");
        }

        [Test]
        public void TheMapRulesAndViewsComeThrough()
        {
            var messages = TestKit.Received.Select(Json.ReadServerMessage).ToList();
            var welcome = messages.OfType<WelcomeMessage>().Single();
            Assert.AreEqual(2, welcome.Protocol);
            Assert.AreEqual(30, welcome.Governorates.Count);
            Assert.IsTrue(welcome.Governorates.All(g => g.Name.Ar.Length > 0 && g.Name.En.Length > 0 && g.Neighbours.Length > 0));
            Assert.AreEqual(0.7, welcome.Rules.Battle.FortBonus[2], 1e-9);
            Assert.AreEqual(1.5, welcome.Rules.Battle.BaseStrength.Archer, 1e-9);
            Assert.AreEqual(4, welcome.Rules.Economy.RegionBonus["5"], 1e-9);
            Assert.AreEqual(3, welcome.Rules.Economy.UnitCost.Cavalry);
            Assert.AreEqual(40_000, welcome.Rules.Timing.PlanningMs);

            var view = messages.OfType<MatchStartedMessage>().Single().View;
            Assert.AreEqual(30, view.State.Governorates.Count);
            Assert.AreEqual(4, view.State.Players.Count);
            Assert.IsTrue(view.State.Players.All(p => !string.IsNullOrEmpty(p.Hero)));
            Assert.Greater(view.State.PhaseEndsAt, 0);

            // The fog of war: lands with exact units, and lands with only an army's size.
            var later = messages.OfType<ViewMessage>().First(v => v.View.State.Phase == "planning").View;   // the first round: the player still has lands
            Assert.IsTrue(later.State.Governorates.Values.Any(g => g.Units != null));
            Assert.IsTrue(later.State.Governorates.Values.Any(g => g.Units == null && g.Size != null));

            var options = messages.OfType<OrdersCheckedMessage>().First(c => c.Options.Governorates.Count > 0).Options;
            var land = options.Governorates.Values.First();
            Assert.IsNotNull(land.Build.Fort);
            Assert.IsNotNull(land.Targets);
            Assert.IsNotNull(land.Free);

            var over = messages.OfType<MatchOverMessage>().Single();
            Assert.AreEqual(4, over.Ranking.Count);
            Assert.AreEqual(over.Ranking[0].Player, over.Winner);
        }

        [Test]
        public void OrdersAreReadByTheirTypeAndOthersMovesAsSeenMoves()
        {
            var messages = TestKit.Received.Select(Json.ReadServerMessage).ToList();
            var all = new List<Order>();
            foreach (var m in messages)
            {
                if (m is RevealMessage r) all.AddRange(r.Orders.SelectMany(o => o.Orders));
                if (m is RoundResultMessage rr) all.AddRange(rr.Result.RevealedOrders.SelectMany(o => o.Orders));
            }
            Assert.IsNotEmpty(all);
            Assert.IsFalse(all.OfType<UnknownOrder>().Any(), "an order type was not known");
            Assert.IsFalse(all.OfType<MoveOrder>().Any(), "another player's move must be a SeenMove");
            var seen = all.OfType<SeenMove>().ToList();
            Assert.IsNotEmpty(seen);
            Assert.IsTrue(seen.All(s => s.Path.Length >= 2 && new[] { "small", "medium", "large" }.Contains(s.Size)));
            Assert.IsTrue(all.OfType<RecruitOrder>().Any() || all.OfType<SpellOrder>().Any());

            var battles = messages.OfType<RoundResultMessage>().SelectMany(r => r.Result.Battles).ToList();
            Assert.IsNotEmpty(battles);
            Assert.IsTrue(battles.All(b => b.Sides.Count >= 2 && b.Losses != null));
            Assert.IsTrue(battles.All(b => b.Sides.All(s => s.Units != null)), "a side of a battle without its units");
            Assert.IsTrue(battles.Any(b => b.Sides.Any(s => s.Units.Archer > 0 || s.Units.Cavalry > 0)));
            foreach (var battle in battles)
                foreach (var loser in battle.Sides.Where(s => s.Player != null && s.Player != battle.Winner))
                    Assert.AreEqual(loser.Units.Total, battle.Losses[loser.Player].Total, "the loser loses every unit it came with");
            var events = messages.OfType<RoundResultMessage>().SelectMany(r => r.Result.Events).ToList();
            Assert.IsTrue(events.Any(e => e.Type == "captured" && e.At != null && e.By != null));
            Assert.IsTrue(events.Any(e => e.Type == "capital-fell" && e.Taken != null));
        }

        [Test]
        public void WhatThePhoneSentIsWrittenTheSameWay()
        {
            var checkedTypes = new HashSet<string>();
            foreach (var line in TestKit.Recorded.Where(l => l.Out != null))
            {
                var sent = line.Out;
                var type = (string)sent["type"];
                var written = Rewrite(sent);
                Assert.IsNotNull(written, $"no C# message for '{type}'");
                var actual = JObject.Parse(Json.Write(written));
                Assert.IsTrue(JToken.DeepEquals(sent, actual), $"'{type}' differs:\n recorded {sent.ToString(Newtonsoft.Json.Formatting.None)}\n written  {actual.ToString(Newtonsoft.Json.Formatting.None)}");
                checkedTypes.Add(type);
            }
            CollectionAssert.IsSupersetOf(checkedTypes, new[] { "hello", "create-room", "pick-hero", "set-bot-level", "quick-chat", "start-match",
                                                                "answer", "pick", "capital", "preview", "orders", "ready", "redirect" });
        }

        [Test]
        public void OptionalOrderFieldsAreLeftOut()
        {
            var move = Json.Write(new MoveOrder { Path = new[] { "a", "b" }, Units = new Units(2, 0, 1) });
            Assert.AreEqual("{\"type\":\"move\",\"path\":[\"a\",\"b\"],\"units\":{\"infantry\":2,\"archer\":0,\"cavalry\":1}}", move);
            var tivor = Json.Write(new SpellOrder { Hero = "tivor", Move = 0 });
            Assert.AreEqual("{\"type\":\"spell\",\"hero\":\"tivor\",\"move\":0}", tivor);
            var gift = Json.Write(new GiftOrder { To = "p2", Attack = 3 });
            Assert.AreEqual("{\"type\":\"gift\",\"to\":\"p2\",\"attack\":3}", gift);
            var answer = JObject.Parse(Json.Write(ClientMessages.Answer("spo-0012", 42.195)));
            Assert.AreEqual(42.195, (double)answer["value"], 1e-9);
        }

        [Test]
        public void AnUnknownMessageTypeIsIgnored()
        {
            Assert.IsNull(Json.ReadServerMessage("{\"type\":\"something-new\",\"now\":1}"));
            var room = (RoomMessage)Json.ReadServerMessage("{\"type\":\"room\",\"now\":1,\"newField\":5,\"room\":{\"code\":\"K7P2\",\"mode\":\"solo\",\"seats\":4,\"host\":\"p1\",\"matchmaking\":false,\"botLevel\":\"normal\",\"players\":[],\"started\":false}}");
            Assert.AreEqual("K7P2", room.Room.Code);
            Assert.AreEqual(0, room.Room.StartsAt);
        }

        private static object Rewrite(JObject sent)
        {
            switch ((string)sent["type"])
            {
                case "hello": return ClientMessages.Hello((string)sent["version"]);
                case "create-room": return ClientMessages.CreateRoom((string)sent["name"], (string)sent["mode"], (int)sent["seats"]);
                case "pick-hero": return ClientMessages.PickHero((string)sent["hero"]);
                case "set-bot-level": return ClientMessages.SetBotLevel((string)sent["level"]);
                case "quick-chat": return ClientMessages.QuickChat((string)sent["phrase"]);
                case "start-match": return ClientMessages.StartMatch();
                case "answer": return ClientMessages.Answer((string)sent["questionId"], (double)sent["value"]);
                case "pick": return ClientMessages.Pick((string)sent["at"]);
                case "capital": return ClientMessages.Capital((string)sent["at"]);
                case "orders": return ClientMessages.Orders((int)sent["round"], Json.Read<List<Order>>(sent["orders"]));
                case "ready": return ClientMessages.Ready((int)sent["round"], (bool)sent["ready"]);
                case "preview": return ClientMessages.Preview((int)sent["round"], (int)sent["id"], Json.Read<Order>(sent["order"]));
                case "redirect": return ClientMessages.Redirect(Json.Read<Redirect>(sent["redirect"]));
                default: return null;
            }
        }
    }
}
