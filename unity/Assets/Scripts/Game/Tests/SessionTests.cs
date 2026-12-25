// The game client's logic (docs/game-client.md), driven by the recorded match and a fake clock (#133).
using System.Collections.Generic;
using System.Linq;
using Game.Net;
using NUnit.Framework;

namespace Game.Client.Tests
{
    public sealed class SessionTests
    {
        // ------------------------------------------------------------ a whole match

        [Test]
        public void TheStepsFollowAWholeMatch()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = new GameSession(transport, new MemorySeatStore(), clock.Read, "test");
            var steps = new List<Step>();
            session.StepChanged += steps.Add;
            int resolved = 0, ended = 0, reveals = 0, chats = 0, questions = 0;
            session.RoundResolved += () => resolved++;
            session.RoundEnded += _ => ended++;
            session.RevealOpened += () => reveals++;
            session.QuickChat += _ => chats++;
            session.QuestionOpened += () => questions++;
            session.OnConnecting();
            Assert.AreEqual(ConnectionState.Connecting, session.Connection);
            session.OnOpened();
            Assert.AreEqual("hello", (string)transport.Last["type"]);

            foreach (var json in TestKit.Received)
            {
                var message = Json.ReadServerMessage(json);
                clock.Now = message.Now + 40;
                session.Handle(message);
                switch (message)
                {
                    case WelcomeMessage _:
                        Assert.AreEqual(ConnectionState.Online, session.Connection);
                        Assert.AreEqual(30, session.Lands.Count);
                        break;
                    case QuestionMessage q:
                        Assert.AreEqual(q.Phase == "split" ? Step.SplitQuestion : Step.RoundQuestion, session.Step);
                        Assert.AreEqual(q.Question.Id, session.Question.Id);
                        break;
                    case QuestionResultMessage _:
                        Assert.IsNull(session.Question);
                        Assert.IsNotNull(session.LastAnswer);
                        break;
                    case OrdersCheckedMessage c when c.Results.Length == 0:
                        Assert.AreEqual(Step.Planning, session.Step);
                        Assert.IsNotNull(session.Checked.Options);
                        Assert.IsEmpty(session.Orders);
                        break;
                    case RevealMessage _:
                        Assert.IsNotNull(session.Reveal);
                        break;
                    case RoundResultMessage _:
                        Assert.IsNull(session.Reveal);
                        Assert.IsNotNull(session.LastRound);
                        break;
                }
                Assert.AreEqual(message.Now, session.ServerNow, "the server clock follows 'now'");
            }

            Assert.AreEqual(Step.MatchOver, session.Step);
            Assert.AreEqual(steps.First(), Step.Room);
            CollectionAssert.IsSubsetOf(new[] { Step.SplitQuestion, Step.SplitPick, Step.Capital, Step.RoundQuestion, Step.Planning,
                                                Step.Reveal, Step.Resolution, Step.RoundEnd, Step.MatchOver }, steps.Distinct());
            int InTheRecording(string type) => TestKit.Received.Count(m => (string)m["type"] == type);
            Assert.AreEqual(InTheRecording("round-result"), resolved);
            Assert.AreEqual(resolved, ended);
            Assert.Greater(reveals, 0);
            Assert.AreEqual(InTheRecording("reveal"), reveals);
            Assert.AreEqual(2, chats);
            Assert.AreEqual(2, session.Chat.Count);
            Assert.AreEqual("lets-go", session.Chat[0].Phrase, "newest first");
            Assert.AreEqual(InTheRecording("question"), questions);
            Assert.AreEqual(session.Result.Ranking[0].Player, session.Result.Winner);
            Assert.AreEqual(ConnectionState.Online, session.Connection);
        }

        // ------------------------------------------------------------ planning

        [Test]
        public void AChangeSendsTheWholeListAndChecksAreStaleUntilTheServerAnswers()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = TestKit.InPlanning(transport, clock);
            var round = session.View.State.Round;
            var at = session.Checked.Options.Governorates.Keys.First();
            Assert.IsFalse(session.Checked.Stale);

            session.AddOrder(new RecruitOrder { At = at, Unit = "infantry", Count = 1 });
            session.AddOrder(new BuildOrder { At = at, Building = "watchtower" });
            var sent = transport.Last;
            Assert.AreEqual("orders", (string)sent["type"]);
            Assert.AreEqual(round, (int)sent["round"]);
            Assert.AreEqual(2, sent["orders"].Count());
            Assert.AreEqual("watchtower", (string)sent["orders"][1]["building"]);
            Assert.IsTrue(session.Checked.Stale);

            session.Handle(TestKit.OrdersChecked(round, 1, clock.Now));   // the answer to the first change
            Assert.IsTrue(session.Checked.Stale, "the second change is still on its way");
            session.Handle(TestKit.OrdersChecked(round, 2, clock.Now));
            Assert.IsFalse(session.Checked.Stale);
            Assert.AreEqual(2, session.Orders.Count);
            Assert.AreEqual(2, session.Checked.Results.Length);
        }

        [Test]
        public void ImDoneComesAfterTheOrdersAndAChangeTakesItBack()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = TestKit.InPlanning(transport, clock);
            var round = session.View.State.Round;
            var at = session.Checked.Options.Governorates.Keys.First();

            session.AddOrder(new RecruitOrder { At = at, Unit = "infantry", Count = 1 });
            session.SetDone(true);
            var last = transport.Sent.Skip(transport.Sent.Count - 2).ToList();
            Assert.AreEqual("orders", (string)last[0]["type"]);
            Assert.AreEqual("ready", (string)last[1]["type"]);
            Assert.IsTrue((bool)last[1]["ready"]);
            Assert.IsTrue(session.Done);

            session.Handle(TestKit.Message($"{{\"type\":\"ready-players\",\"now\":{clock.Now},\"round\":{round},\"players\":[\"{session.MyId}\",\"p2\"]}}"));
            Assert.IsTrue(session.Done);
            CollectionAssert.Contains(session.DonePlayers, "p2");

            session.RemoveOrder(0);
            Assert.IsFalse(session.Done, "changing the orders takes \"I'm Done\" back, as on the server");
            Assert.AreEqual("orders", (string)transport.Last["type"]);
        }

        [Test]
        public void TivorsSpellKeepsPointingAtItsAttack()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = TestKit.InPlanning(transport, clock);
            var land = session.Checked.Options.Governorates.First(g => g.Value.Targets.Any(t => t.Attack && t.Error == null));
            var path = land.Value.Targets.First(t => t.Attack && t.Error == null).Path;

            session.AddOrder(new RecruitOrder { At = land.Key, Unit = "infantry", Count = 1 });       // 0
            session.AddOrder(new MoveOrder { Path = path, Units = new Units(1, 0, 0) });              // 1
            session.AddOrder(new MoveOrder { Path = path, Units = new Units(1, 0, 0) });              // 2: Tivor's attack
            session.AddOrder(new SpellOrder { Hero = "tivor", Move = 2 });                            // 3

            session.RemoveOrder(0);
            Assert.AreEqual(3, session.Orders.Count);
            Assert.AreEqual(1, ((SpellOrder)session.Orders[2]).Move);
            Assert.AreEqual(1, (int)transport.Last["orders"][2]["move"]);

            session.RemoveOrder(1);   // the attack the spell goes with
            Assert.AreEqual(1, session.Orders.Count);
            Assert.IsFalse(session.Orders.OfType<SpellOrder>().Any());
            Assert.AreEqual(1, transport.Last["orders"].Count());
        }

        [Test]
        public void APreviewWaitsUntilThePlayerStopsAndOldAnswersAreDropped()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = TestKit.InPlanning(transport, clock);
            var round = session.View.State.Round;
            var at = session.Checked.Options.Governorates.Keys.First();
            var results = new List<PreviewResult>();
            session.PreviewChecked += results.Add;
            var two = new RecruitOrder { At = at, Unit = "infantry", Count = 2 };
            var three = new RecruitOrder { At = at, Unit = "infantry", Count = 3 };

            session.Preview(two);
            clock.Now += 100;
            session.Preview(three);
            session.Tick();
            clock.Now += 149;
            session.Tick();
            Assert.IsFalse(transport.OfType("preview").Any(), "the player is still changing it");
            clock.Now += 1;
            session.Tick();
            var preview = transport.OfType("preview").Single();
            Assert.AreEqual(3, (int)preview["order"]["count"]);
            Assert.AreEqual(round, (int)preview["round"]);
            var id = (int)preview["id"];

            session.Handle(TestKit.Message($"{{\"type\":\"preview-checked\",\"now\":{clock.Now},\"round\":{round},\"id\":{id - 1},\"result\":null,\"detail\":{{\"cost\":{{\"attack\":2,\"defence\":0}}}}}}"));
            Assert.IsEmpty(results, "an answer to an older preview");
            session.Handle(TestKit.Message($"{{\"type\":\"preview-checked\",\"now\":{clock.Now},\"round\":{round},\"id\":{id},\"result\":\"not-enough-attack\",\"detail\":{{\"cost\":{{\"attack\":0,\"defence\":0}}}}}}"));
            Assert.AreEqual(1, results.Count);
            Assert.AreSame(three, results[0].Order);
            Assert.AreEqual("not-enough-attack", results[0].Result);
        }

        [Test]
        public void AQuickChatWaitsTwoSecondsAndAFifth()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = TestKit.Session(transport, clock, until: (s, m) => m is RoomMessage);
            var start = clock.Now;
            Assert.IsTrue(session.SendQuickChat("good-luck"));
            Assert.IsFalse(session.SendQuickChat("ready"));
            clock.Now = start + 2_199;
            Assert.IsFalse(session.SendQuickChat("ready"));
            clock.Now = start + 2_200;
            Assert.IsTrue(session.SendQuickChat("ready"));
            Assert.AreEqual(2, transport.OfType("quick-chat").Count());
            Assert.Greater(session.QuickChatReadyAt, session.ServerNow);
        }

        // ------------------------------------------------------------ the connection

        [Test]
        public void APingAfterTenQuietSecondsAndADropFiveSecondsLater()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = TestKit.Session(transport, clock, until: (s, m) => m is RoomMessage);
            clock.Now += 9_999;
            session.Tick();
            Assert.IsFalse(transport.OfType("ping").Any());
            clock.Now += 1;
            session.Tick();
            Assert.AreEqual(1, transport.OfType("ping").Count());
            clock.Now += 4_999;
            session.Tick();
            Assert.AreEqual(0, transport.Drops);
            clock.Now += 1;
            session.Tick();
            Assert.AreEqual(1, transport.Drops);

            transport.Drops = 0;
            session.CheckConnection();
            session.Handle(TestKit.Message($"{{\"type\":\"pong\",\"now\":{clock.Now}}}"));
            clock.Now += 6_000;
            session.Tick();
            Assert.AreEqual(0, transport.Drops, "the pong came");
        }

        [Test]
        public void AfterADropTheClientComesBackToItsSeat()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var seats = new MemorySeatStore();
            var session = TestKit.Session(transport, clock, seats, (s, m) => m is QuestionMessage);
            var seat = seats.Seat;
            Assert.IsNotNull(seat, "the seat is saved from 'joined'");
            Assert.AreEqual(session.MyId, seat.PlayerId);
            var view = session.View;

            session.OnClosed();
            Assert.AreEqual(ConnectionState.Reconnecting, session.Connection);
            session.OnConnecting();
            session.OnOpened();
            Assert.AreEqual("hello", (string)transport.Last["type"]);
            var welcome = TestKit.Received.First(m => (string)m["type"] == "welcome");
            session.Handle(Json.ReadServerMessage(welcome));
            var reconnect = transport.Last;
            Assert.AreEqual("reconnect", (string)reconnect["type"]);
            Assert.AreEqual(seat.Code, (string)reconnect["code"]);
            Assert.AreEqual(seat.Token, (string)reconnect["token"]);
            Assert.AreEqual(ConnectionState.Reconnecting, session.Connection, "until the seat is back");

            session.Handle(TestKit.Message($"{{\"type\":\"joined\",\"now\":{clock.Now},\"code\":\"{seat.Code}\",\"playerId\":\"{seat.PlayerId}\",\"token\":\"{seat.Token}\"}}"));
            Assert.AreEqual(ConnectionState.Online, session.Connection);
            Assert.AreSame(view, session.View, "the match is kept");
            Assert.IsNull(session.Question, "the server sends the open question again");
        }

        [Test]
        public void ASeatThatIsGoneLeadsHome()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var seats = new MemorySeatStore { Seat = new Seat { Code = "K7P2", PlayerId = "p1", Token = "secret" } };
            var session = new GameSession(transport, seats, clock.Read, "test");
            var errors = new List<string>();
            session.Error += errors.Add;
            session.OnConnecting();
            Assert.AreEqual(ConnectionState.Reconnecting, session.Connection, "an app restarted with a saved seat comes back to it");
            session.OnOpened();
            session.Handle(Json.ReadServerMessage(TestKit.Received.First(m => (string)m["type"] == "welcome")));
            Assert.AreEqual("reconnect", (string)transport.Last["type"]);

            session.Handle(TestKit.Message($"{{\"type\":\"error\",\"now\":{clock.Now},\"code\":\"bad-token\"}}"));
            CollectionAssert.AreEqual(new[] { "bad-token" }, errors);
            Assert.IsNull(seats.Seat);
            Assert.IsFalse(session.HasSeat);
            Assert.AreEqual(Step.Home, session.Step);
            Assert.AreEqual(ConnectionState.Online, session.Connection);
        }

        [Test]
        public void AnOldAppIsAskedToUpdate()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var session = TestKit.Session(transport, clock);
            var asked = 0;
            session.UpdateRequired += () => asked++;
            session.Handle(TestKit.Message($"{{\"type\":\"error\",\"now\":{clock.Now},\"code\":\"old-app\"}}"));
            Assert.AreEqual(1, asked);
        }

        [Test]
        public void LeavingTheRoomForgetsTheSeat()
        {
            var transport = new FakeTransport();
            var clock = new FakeClock();
            var seats = new MemorySeatStore();
            var session = TestKit.Session(transport, clock, seats, (s, m) => m is RoomMessage);
            Assert.AreEqual(Step.Room, session.Step);
            session.LeaveRoom();
            Assert.AreEqual("leave-room", (string)transport.Last["type"]);
            Assert.IsNull(seats.Seat);
            Assert.IsNull(session.Room);
            Assert.AreEqual(Step.Home, session.Step);
        }
    }
}
