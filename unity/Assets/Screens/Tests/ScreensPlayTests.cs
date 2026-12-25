// The screens in play mode (#136). Both tests run only when asked (they need graphics, and the second Node):
//   Unity.exe -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter Game.Screens.Tests.RecordedMatchScreens
//   Unity.exe -batchmode -projectPath unity -runTests -testPlatform PlayMode -testFilter Game.Screens.Tests.LocalMatchScreens
// The first plays the recorded match through the screens and saves a picture of each screen, in Arabic and
// English, in unity/Logs/Screens/. The second plays the start of a match against bots on the real local server
// by pressing the screens' own buttons, up to the second round's question.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using Game.Client;
using Game.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Game.Screens.Tests
{
    internal static class Kit
    {
        public static readonly string Project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        public static readonly string ShotsFolder = Path.Combine(Project, "Logs", "Screens");
        public const string RecordingPath = "Assets/Scripts/Game/Recordings/vs-bots-draxen.txt";

        /// <summary>A new GameClient in place of the one kept across scenes: a recording plays from the top again.</summary>
        public static GameClient FreshClient()
        {
            if (GameClient.Instance != null) Object.DestroyImmediate(GameClient.Instance.gameObject);
            var holder = new GameObject("GameClient");
            Object.DontDestroyOnLoad(holder);
            return holder.AddComponent<GameClient>();
        }

        /// <summary>The client's session, to drop and restore the connection as GameClient's socket would.</summary>
        public static GameSession Session(GameClient client) =>
            (GameSession)typeof(GameClient).GetField("session", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(client);

        public static IEnumerator LoadBoot()
        {
            SceneManager.LoadScene("Boot");
            yield return null;
            yield return null;
            Assert.IsNotNull(GameClient.Instance, "GameClient");
            Assert.IsNotNull(ScreensController.Instance, "ScreensController in Boot.unity");
        }

        public static void Click(Button button)
        {
            Assert.IsTrue(button.enabledInHierarchy, $"the button '{button.text}' is disabled");
            using var e = NavigationSubmitEvent.GetPooled();
            e.target = button;
            button.SendEvent(e);
        }

        /// <summary>Loads the 3D map now, as entering a room does, and waits for it.</summary>
        public static IEnumerator MapReady()
        {
            ScreensController.Instance.Map.Load();
            var end = Time.realtimeSinceStartup + 30;
            while (MapView.Instance == null && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsNotNull(MapView.Instance, "the Map scene did not load");
            yield return null;
        }

        /// <summary>A finger on the middle of a land, through the panel like a real one.</summary>
        public static void TapLand(string land)
        {
            var touch = Screen("pick").Q("touch");
            var place = MapStage.FromMap(touch, MapView.Instance.PointOf(land));
            using var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = place, button = 0, clickCount = 1 });
            down.target = touch;
            touch.SendEvent(down);
        }

        /// <summary>A finger on the panel, numbered from 0, at a place in the panel's units.</summary>
        public static void Finger(VisualElement on, TouchPhase phase, Vector2 place, int finger = 0)
        {
            var touch = new Touch { fingerId = finger, phase = phase, position = place, tapCount = 1 };
            using EventBase e = phase switch
            {
                TouchPhase.Began => PointerDownEvent.GetPooled(touch),
                TouchPhase.Moved => PointerMoveEvent.GetPooled(touch),
                _ => PointerUpEvent.GetPooled(touch),
            };
            e.target = on;
            on.SendEvent(e);
        }

        /// <summary>A short touch at a place on the panel.</summary>
        public static void Tap(VisualElement on, Vector2 place)
        {
            Finger(on, TouchPhase.Began, place);
            Finger(on, TouchPhase.Ended, place);
        }

        /// <summary>Taps a town on the planning screen's small map.</summary>
        public static void TapTown(string land)
        {
            var picture = Screen("planning").Q(className: "small-map-picture");
            var share = MapView.Instance.Small.PointOf(land);
            Tap(picture, picture.LocalToWorld(new Vector2(share.x * picture.layout.width, (1 - share.y) * picture.layout.height)));
        }

        /// <summary>Lets the map's camera arrive, without waiting for it: many of its frames in one.</summary>
        public static IEnumerator MapRests()
        {
            yield return null;
            for (var i = 0; i < 480 && MapView.Instance.Moving; i++) MapView.Instance.Step(1f / 60);
            Assert.IsFalse(MapView.Instance.Moving, "the map never comes to rest");
            yield return null;
            yield return null;
        }

        public static VisualElement Screen(string name) => ScreensController.Instance.Root.Q(name);

        /// <summary>Does something at the start of the next frame, before the screens have their turn: there a real match hands over the
        /// server's messages. A screen that opens then is not laid out yet in its first frame.</summary>
        public static IEnumerator AtFrameStart(Action act)
        {
            var start = Object.FindFirstObjectByType<FrameStart>();
            if (start == null) start = new GameObject("FrameStart").AddComponent<FrameStart>();
            var done = false;
            start.Next = () => { act(); done = true; };
            yield return null;
            Assert.IsTrue(done, "it did not run");
        }

        /// <summary>Whether the player sees it: it and all it lies in are shown, and it has a size.</summary>
        public static bool IsSeen(VisualElement part)
        {
            if (part == null || part.resolvedStyle.visibility != Visibility.Visible || !(part.worldBound.width > 0) || !(part.worldBound.height > 0)) return false;
            for (var e = part; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        public static void SaveShot(RenderTexture texture, string name)
        {
            Directory.CreateDirectory(ShotsFolder);
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var picture = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(ShotsFolder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }
    }

    /// <summary>Plays the recorded match against bots instead of a server (GameClientSettings.TestRecordingKey).</summary>
    public sealed class RecordingSetup : IPrebuildSetup, IPostBuildCleanup
    {
        public void Setup()
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.SetString(GameClientSettings.TestRecordingKey, Kit.RecordingPath);
#endif
        }

        public void Cleanup()
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.EraseString(GameClientSettings.TestRecordingKey);
#endif
        }
    }

    [Explicit, Category("Screenshots")]
    public sealed class RecordedMatchScreens
    {
        private RenderTexture texture;
        private RenderTexture mapTexture;
        private int shots;
        private readonly List<string> errors = new();

        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator EveryScreenOfARecordedMatch()
        {
            var lang = Texts.Lang;
            Application.logMessageReceived += OnLog;
            try
            {
                var client = Kit.FreshClient();
                yield return Kit.LoadBoot();
                Assert.IsTrue(client.PlayingRecording, "the test recording is not playing");
                if (Directory.Exists(Kit.ShotsFolder)) foreach (var old in Directory.GetFiles(Kit.ShotsFolder, "*.png")) File.Delete(old);
                texture = new RenderTexture(1600, 720, 24, RenderTextureFormat.ARGB32);
                ScreensController.Instance.RenderTo(texture);
                yield return Kit.MapReady();
                mapTexture = new RenderTexture(1600, 720, 24, RenderTextureFormat.ARGB32);
                MapView.Instance.Camera.targetTexture = mapTexture;

                yield return Shot("home");
                var seen = new HashSet<string>();
                var planned = false;
                for (var i = 0; i < 5000 && client.Result == null; i++)
                {
                    client.NextRecordedMessage();
                    var moment = client.Step.ToString();
                    if (client.Question != null) moment += "-" + client.Question.Kind;
                    if (client.Step == Step.SplitPick && client.View?.Pickable?.Length > 0) moment += "-my-turn";
                    if (client.Step == Step.Planning && client.Checked?.Options != null) moment += "-options";
                    if (client.Step == Step.Resolution && client.LastRound?.Battles?.Count > 0) moment += "-battles";
                    if (seen.Add(moment))
                    {
                        yield return Shot(moment);
                        if (moment == "SplitPick-my-turn") yield return TapALand(client, moment);
                        if (moment == "Capital") yield return TapALand(client, moment);
                    }
                    if (moment == "Planning-options" && !planned)
                    {
                        planned = true;
                        yield return PlanByHand(client);
                    }
                }
                Assert.IsNotNull(client.Result, "the recording did not reach the end of the match");
                Assert.AreEqual(Step.MatchOver, client.Step);
                foreach (var step in new[] { "Room", "SplitQuestion-choice", "SplitPick-my-turn", "Capital", "RoundQuestion-number", "Planning-options", "Reveal", "Resolution-battles", "MatchOver" })
                    CollectionAssert.Contains(seen, step);
                CollectionAssert.IsEmpty(errors, "errors were logged while the screens played the match");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                Texts.Set(lang);
                if (ScreensController.Instance != null) ScreensController.Instance.RenderTo(null);
                if (texture != null) texture.Release();
                if (mapTexture != null) mapTexture.Release();
            }
        }

        /// <summary>Taps a land that may be picked: its name shows, and the button to confirm it.</summary>
        private IEnumerator TapALand(GameClient client, string moment)
        {
            var pick = Kit.Screen("pick");
            Assert.IsNotEmpty(client.View.Pickable, moment);
            Assert.IsTrue(pick.Q<Button>("choose").ClassListContains("hidden"), "nothing is chosen yet");
            Kit.TapLand(client.View.Pickable[0]);
            yield return null;
            Assert.AreEqual(client.View.Pickable[0], MapView.Instance.Chosen);
            Assert.AreEqual(Words.Land(client.View.Pickable[0]), pick.Q<Label>("landName").text);
            Assert.IsFalse(pick.Q<Button>("choose").ClassListContains("hidden"), "no button to confirm the land");
            yield return Shot(moment + "-tapped");
        }

        /// <summary>Goes to a governorate with an army on the small map, opens its moves and sends the army with the screen's own buttons
        /// (the recording is not told: what the phone sends is only logged).</summary>
        private IEnumerator PlanByHand(GameClient client)
        {
            var planning = Kit.Screen("planning");
            var small = MapView.Instance.Small;
            Assert.IsNotNull(small.Picture, "no small map");
            Assert.That(Colours((RenderTexture)small.Picture), Is.GreaterThan(200), "the small map is empty");
            Button Moves() => planning.Query<Button>(className: "btn-small").ToList().FirstOrDefault(b => b.text == Texts.Get("moves"));
            foreach (var land in small.Lands.ToList())
            {
                if (Moves() != null) break;
                Kit.TapTown(land);
                yield return Kit.MapRests();
                Assert.AreEqual(land, MapView.Instance.Current);
            }
            var moves = Moves();
            Assert.IsNotNull(moves, "no governorate has a Moves button");
            Kit.Click(moves);
            yield return null;
            yield return Shot("Planning-targets");
            var target = planning.Query<Button>(className: "btn-small").ToList().FirstOrDefault(b => b.enabledInHierarchy && b.parent.ClassListContains("targets"));
            Assert.IsNotNull(target, "no target to move to");
            Kit.Click(target);
            yield return null;
            Assert.AreEqual(1, client.Orders.Count, "the move order was not added");
            Assert.IsInstanceOf<Game.Net.MoveOrder>(client.Orders[0]);
            yield return Shot("Planning-my-orders");
        }

        private IEnumerator Shot(string moment)
        {
            shots++;
            // The map draws into its own picture, which lies behind the screens as it does on a phone.
            var onMap = MapView.Instance != null && MapView.Instance.Camera.enabled;
            ScreensController.Instance.Root.style.backgroundImage = onMap ? Background.FromRenderTexture(mapTexture) : new StyleBackground(StyleKeyword.None);
            if (onMap)
            {
                yield return Kit.MapRests();
                yield return new WaitForSecondsRealtime(0.8f);   // the colours come in slowly
            }
            foreach (var lang in new[] { Lang.Ar, Lang.En })
            {
                Texts.Set(lang);
                yield return null;
                yield return null;
                Kit.SaveShot(texture, $"{shots:00}-{moment}-{(lang == Lang.Ar ? "ar" : "en")}");
            }
        }

        /// <summary>How many different colours a picture has.</summary>
        private static int Colours(RenderTexture picture)
        {
            var before = RenderTexture.active;
            RenderTexture.active = picture;
            var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            RenderTexture.active = before;
            var many = new HashSet<Color32>(copy.GetPixels32()).Count;
            Object.Destroy(copy);
            return many;
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
        }
    }

    /// <summary>Starts `node server/src/main.ts` on a free port and points the game client at it.</summary>
    public sealed class LocalServerSetup : IPrebuildSetup, IPostBuildCleanup
    {
        private const string PidKey = "Game.Test.ServerPid";

        public void Setup()
        {
#if UNITY_EDITOR
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            var info = new ProcessStartInfo("node", "server/src/main.ts")
            {
                WorkingDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..")),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            info.EnvironmentVariables["PORT"] = port.ToString();
            var server = Process.Start(info);
            var ready = new ManualResetEventSlim();
            server.OutputDataReceived += (_, e) => { if (e.Data != null && e.Data.Contains("Game server on")) ready.Set(); };
            server.BeginOutputReadLine();
            server.BeginErrorReadLine();
            if (!ready.Wait(TimeSpan.FromSeconds(30))) Debug.LogError("the local server did not start");
            UnityEditor.SessionState.SetInt(PidKey, server.Id);
            UnityEditor.SessionState.SetString(GameClientSettings.TestServerUrlKey, $"ws://localhost:{port}");
#endif
        }

        public void Cleanup()
        {
#if UNITY_EDITOR
            var pid = UnityEditor.SessionState.GetInt(PidKey, 0);
            if (pid != 0)
            {
                try { Process.GetProcessById(pid).Kill(); } catch (ArgumentException) { }   // already gone
            }
            UnityEditor.SessionState.EraseInt(PidKey);
            UnityEditor.SessionState.EraseString(GameClientSettings.TestServerUrlKey);
#endif
        }
    }

    [Explicit, Category("LocalServer")]
    public sealed class LocalMatchScreens
    {
        [UnityTest, Timeout(6 * 60 * 1000), PrebuildSetup(typeof(LocalServerSetup)), PostBuildCleanup(typeof(LocalServerSetup))]
        public IEnumerator AMatchAgainstBotsThroughTheScreens()
        {
            var errors = new List<string>();
            void OnLog(string message, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message);
            }
            Application.logMessageReceived += OnLog;
            try
            {
                yield return Kit.LoadBoot();
                var client = GameClient.Instance;
                yield return Until(() => client.Connection == ConnectionState.Online, "online", 20);

                var home = Kit.Screen("home");
                home.Q<TextField>("name").value = "Tester";
                Kit.Click(home.Q<Button>("vsBots"));
                yield return Until(() => client.Step == Step.Room, "the room");
                Assert.IsTrue(ScreensController.Instance.AgainstBots);

                var room = Kit.Screen("room");
                Kit.Click(room.Query<Button>(className: "hero-card").First());
                yield return Until(() => client.Room.Players.Any(p => p.Id == client.MyId && p.Hero != null), "the hero");
                Kit.Click(room.Q<Button>("start"));

                var seenSteps = new HashSet<Step>();
                var deadline = Time.realtimeSinceStartup + 240;
                var recruited = false;
                var picked = 0;
                while (Time.realtimeSinceStartup < deadline)
                {
                    seenSteps.Add(client.Step);
                    if (client.Step == Step.RoundQuestion && client.View?.State?.Round >= 2) break;
                    var question = Kit.Screen("question");
                    if ((client.Step == Step.SplitQuestion || client.Step == Step.RoundQuestion) && client.Question != null)
                    {
                        var choice = question.Query<Button>(className: "choice").ToList().FirstOrDefault(b => b.enabledInHierarchy);
                        var one = question.Query<Button>(className: "key").ToList().FirstOrDefault(b => b.text == "1" && b.enabledInHierarchy);
                        if (choice != null) Kit.Click(choice);
                        else if (one != null) { Kit.Click(one); yield return null; Kit.Click(question.Q<Button>("submit")); }
                    }
                    else if (client.Step == Step.SplitPick || client.Step == Step.Capital)
                    {
                        var choose = Kit.Screen("pick").Q<Button>("choose");
                        if (MapView.Instance != null && client.View?.Pickable?.Length > 0) Kit.TapLand(client.View.Pickable[0]);
                        yield return null;
                        if (choose.enabledInHierarchy && !choose.ClassListContains("hidden"))
                        {
                            Kit.Click(choose);
                            picked++;
                            Assert.IsTrue(!choose.enabledSelf || choose.ClassListContains("hidden"), "a second press would pick twice");
                        }
                    }
                    else if (client.Step == Step.Planning && !client.Done)
                    {
                        var planning = Kit.Screen("planning");
                        var recruit = planning.Query<Button>(className: "btn-small").ToList().FirstOrDefault(b => b.text.StartsWith("+") && b.enabledInHierarchy);
                        if (!recruited && recruit != null)
                        {
                            Kit.Click(recruit);
                            recruited = true;
                            yield return Until(() => client.Orders.Count == 1 && client.Checked != null && !client.Checked.Stale, "the recruit order checked");
                            Assert.IsNull(client.Checked.Results[0], "the server refused the recruit order");
                        }
                        Kit.Click(planning.Q<Button>("done"));
                        yield return Until(() => client.Done || client.Step != Step.Planning, "I'm done");
                    }
                    yield return new WaitForSecondsRealtime(0.3f);
                }

                foreach (var step in new[] { Step.SplitQuestion, Step.SplitPick, Step.Capital, Step.RoundQuestion, Step.Planning, Step.Resolution })
                    CollectionAssert.Contains(seenSteps, step, $"the match never showed {step}");
                Assert.IsTrue(recruited, "no recruit button was pressed");
                Assert.That(picked, Is.GreaterThanOrEqualTo(2), "the lands and the capital are chosen by tapping the map");
                Assert.That(client.View.State.Round, Is.GreaterThanOrEqualTo(2), "the second round never came");
                CollectionAssert.IsEmpty(errors, "errors were logged during the match");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                GameClient.Instance?.LeaveRoom();
            }
        }

        private static IEnumerator Until(Func<bool> done, string what, float seconds = 15)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"timed out waiting for {what}");
                yield return null;
            }
        }
    }
}
