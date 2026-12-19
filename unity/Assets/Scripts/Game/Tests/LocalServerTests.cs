// The game client against the real server over a real WebSocket (#133). Run on demand only: it needs Node,
// and starts `node server/src/main.ts` on a free port by itself. From the repo root:
//   "<Unity 6000.3.30f1>/Editor/Unity.exe" -batchmode -projectPath unity -runTests -testPlatform EditMode
//       -testFilter Game.Client.Tests.LocalServerTests -testResults results.xml
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Game.Net;
using NUnit.Framework;
using UnityEngine;

namespace Game.Client.Tests
{
    [Explicit("starts the local server with Node"), Category("LocalServer")]
    public sealed class LocalServerTests
    {
        private Process server;
        private int port;

        [OneTimeSetUp]
        public void StartServer()
        {
            port = FreePort();
            var repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            var info = new ProcessStartInfo("node", "server/src/main.ts")
            {
                WorkingDirectory = repo,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            info.EnvironmentVariables["PORT"] = port.ToString();
            server = Process.Start(info);
            var ready = new ManualResetEventSlim();
            server.OutputDataReceived += (_, e) => { if (e.Data != null && e.Data.Contains("Game server on")) ready.Set(); };
            server.BeginOutputReadLine();
            server.BeginErrorReadLine();
            Assert.IsTrue(ready.Wait(TimeSpan.FromSeconds(30)), "the local server did not start");
        }

        [OneTimeTearDown]
        public void StopServer()
        {
            if (server != null && !server.HasExited) server.Kill();
            server?.Dispose();
        }

        [Test]
        public void PlaysTheStartOfAMatchAgainstBotsAndComesBackAfterADrop()
        {
            using (var client = new LiveClient($"ws://localhost:{port}"))
            {
                var session = client.Session;
                client.WaitFor(() => session.Connection == ConnectionState.Online, "welcome");
                Assert.AreEqual(30, session.Lands.Count);
                Assert.IsNotNull(session.Rules.Timing);

                session.PlayAgainstBots("Tester", 4);
                client.WaitFor(() => session.Room != null, "the room");
                Assert.AreEqual(Step.Room, session.Step);
                Assert.IsTrue(session.IsHost);
                session.SetBotLevel("easy");
                session.PickHero("tivor");
                client.WaitFor(() => session.Room.BotLevel == "easy" && session.Room.Players[0].Hero == "tivor", "the hero and the bot level");
                Assert.IsTrue(session.SendQuickChat("good-luck"));
                client.WaitFor(() => session.Chat.Count == 1, "the quick chat back");

                session.StartMatch();
                client.WaitFor(() => session.Step == Step.SplitQuestion, "the first split question", 15);
                Assert.AreEqual(4, session.View.State.Players.Count);
                Assert.AreEqual(4, session.Room.Players.Count);
                var question = session.Question;
                session.Answer(0);
                client.WaitFor(() => session.LastAnswer != null && session.LastAnswer.QuestionId == question.Id, "the question's result", 20);
                Assert.Less(Math.Abs(session.ServerNow - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), 1_000, "same computer, same clock");

                // The connection drops: the client comes back to its seat with its token.
                var code = session.Room.Code;
                var me = session.MyId;
                client.Drop();
                Assert.AreEqual(ConnectionState.Reconnecting, session.Connection);
                client.Connect();
                client.WaitFor(() => session.Connection == ConnectionState.Online && session.View != null, "the seat back");
                Assert.AreEqual(code, session.Room.Code);
                Assert.AreEqual(me, session.MyId);
                Assert.AreNotEqual(Step.Home, session.Step);

                session.LeaveRoom();
                Assert.AreEqual(Step.Home, session.Step);
            }
        }

        private static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var free = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return free;
        }

        /// <summary>A GameSession on a real socket, pumped by hand as GameClient does every frame.</summary>
        private sealed class LiveClient : ITransport, IDisposable
        {
            private readonly string url;
            private WebSocketConnection socket;
            public readonly GameSession Session;

            public LiveClient(string url)
            {
                this.url = url;
                Session = new GameSession(this, new MemorySeatStore(), () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), "test");
                Connect();
            }

            public void Connect()
            {
                socket = new WebSocketConnection(new Uri(url), TimeSpan.FromSeconds(10));
                Session.OnConnecting();
            }

            public void Drop()
            {
                socket?.Dispose();
                socket = null;
                Session.OnClosed();
            }

            public void Send(string text) => socket?.Send(text);

            public void WaitFor(Func<bool> done, string what, int seconds = 10)
            {
                var end = DateTime.UtcNow.AddSeconds(seconds);
                while (!done())
                {
                    if (DateTime.UtcNow > end) Assert.Fail($"timed out waiting for {what}");
                    while (socket != null && socket.TryPoll(out var e))
                    {
                        if (e.Kind == WebSocketConnection.EventKind.Opened) Session.OnOpened();
                        else if (e.Kind == WebSocketConnection.EventKind.Message) Session.HandleText(e.Text);
                        else Drop();
                    }
                    Session.Tick();
                    Thread.Sleep(10);
                }
            }

            public void Dispose() => socket?.Dispose();
        }
    }
}
