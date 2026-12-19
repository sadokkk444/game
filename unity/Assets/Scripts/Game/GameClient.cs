// The game client the screens use (docs/game-client.md, #133): GameClient.Instance. It exists in every scene
// by itself, kept across scenes, so a screen can be played on its own in the editor. It owns the WebSocket
// and the frame loop; the logic is in GameSession.
//
// In the editor it connects to the "Server Url" of Game > Game Client Settings (ws://localhost:8080 by
// default), or plays a recorded match from there instead. Those settings are kept per computer, so changing
// them changes no file in the repo. A build always connects to the online server.
using System;
using System.Collections.Generic;
using Game.Net;
using UnityEngine;

namespace Game.Client
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameClient : MonoBehaviour
    {
        public const string OnlineServerUrl = "wss://game-server-6fdd.onrender.com";
        public const string DefaultLocalServerUrl = "ws://localhost:8080";
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
        private static readonly float[] RetryWaits = { 1f, 2f, 4f, 8f };   // seconds, then 8 s each time

        public static GameClient Instance { get; private set; }

        private GameSession session;
        private WebSocketConnection socket;
        private float retryAt;
        private int failures;
        private string serverUrl;
        private List<RecordedLine> recording;
        private int playbackIndex;
        private float playbackStart;
        private float playbackSpeed = 1f;
        private bool playbackStepByStep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateInstance()
        {
            if (Instance != null) return;
            var holder = new GameObject("GameClient");
            DontDestroyOnLoad(holder);
            holder.AddComponent<GameClient>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            var transport = new Transport(this);
            var settings = GameClientSettings.Load();
            serverUrl = Application.isEditor ? settings.ServerUrl : OnlineServerUrl;
            if (Application.isEditor && settings.Recording != null)
            {
                recording = Recording.Read(settings.Recording.text);
                playbackSpeed = Mathf.Max(0.1f, settings.PlaybackSpeed);
                playbackStepByStep = settings.StepByStep;
                session = new GameSession(transport, new MemorySeatStore(), NowMs, Application.version);
                session.OnPlayback();
                playbackStart = Time.realtimeSinceStartup;
                Debug.Log($"GameClient: playing the recording {settings.Recording.name} ({recording.Count} lines){(playbackStepByStep ? ", step by step: Game > Next Recorded Message" : "")}");
            }
            else
            {
                session = new GameSession(transport, new PlayerPrefsSeatStore(), NowMs, Application.version);
                Connect();
            }
        }

        private void Update()
        {
            if (recording != null) { PlayRecording(); session.Tick(); return; }
            if (socket != null)
            {
                while (socket != null && socket.TryPoll(out var e))
                {
                    try
                    {
                        if (e.Kind == WebSocketConnection.EventKind.Opened) { failures = 0; session.OnOpened(); }
                        else if (e.Kind == WebSocketConnection.EventKind.Message) session.HandleText(e.Text);
                        else { if (failures == 0) Debug.Log($"GameClient: connection to {serverUrl} closed: {e.Text}"); CloseSocket(); }
                    }
                    catch (Exception error)
                    {
                        Debug.LogException(error);   // a screen's handler failed: the next message still comes
                    }
                }
            }
            else if (Time.realtimeSinceStartup >= retryAt) Connect();
            session.Tick();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) session?.CheckConnection();   // the phone may have dropped the socket while the app was away
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            socket?.Dispose();
            socket = null;
            Instance = null;
        }

        // ------------------------------------------------------------ the state, events and methods of GameSession

        public ConnectionState Connection => session.Connection;
        public long ServerNow => session.ServerNow;
        public RulesView Rules => session.Rules;
        public IReadOnlyDictionary<string, Governorate> Lands => session.Lands;
        public RoomView Room => session.Room;
        public string MyId => session.MyId;
        public bool IsHost => session.IsHost;
        public IReadOnlyList<ChatLine> Chat => session.Chat;
        public long QuickChatReadyAt => session.QuickChatReadyAt;
        public Step Step => session.Step;
        public PlayerView View => session.View;
        public QuestionView Question => session.Question;
        public long QuestionEndsAt => session.QuestionEndsAt;
        public QuestionResult LastAnswer => session.LastAnswer;
        public IReadOnlyList<Order> Orders => session.Orders;
        public OrdersChecked Checked => session.Checked;
        public bool Done => session.Done;
        public IReadOnlyCollection<string> DonePlayers => session.DonePlayers;
        public RevealView Reveal => session.Reveal;
        public RoundResultView LastRound => session.LastRound;
        public MatchOverView Result => session.Result;
        /// <summary>True while a recorded match plays instead of the server (editor only).</summary>
        public bool PlayingRecording => recording != null;

        public event Action<ConnectionState> ConnectionChanged { add => session.ConnectionChanged += value; remove => session.ConnectionChanged -= value; }
        public event Action UpdateRequired { add => session.UpdateRequired += value; remove => session.UpdateRequired -= value; }
        public event Action<string> Error { add => session.Error += value; remove => session.Error -= value; }
        public event Action<Step> StepChanged { add => session.StepChanged += value; remove => session.StepChanged -= value; }
        public event Action RoomChanged { add => session.RoomChanged += value; remove => session.RoomChanged -= value; }
        public event Action<ChatLine> QuickChat { add => session.QuickChat += value; remove => session.QuickChat -= value; }
        public event Action<string, bool> PlayerConnection { add => session.PlayerConnection += value; remove => session.PlayerConnection -= value; }
        public event Action ViewChanged { add => session.ViewChanged += value; remove => session.ViewChanged -= value; }
        public event Action QuestionOpened { add => session.QuestionOpened += value; remove => session.QuestionOpened -= value; }
        public event Action QuestionClosed { add => session.QuestionClosed += value; remove => session.QuestionClosed -= value; }
        public event Action PlanningChanged { add => session.PlanningChanged += value; remove => session.PlanningChanged -= value; }
        public event Action DonePlayersChanged { add => session.DonePlayersChanged += value; remove => session.DonePlayersChanged -= value; }
        public event Action<PreviewResult> PreviewChecked { add => session.PreviewChecked += value; remove => session.PreviewChecked -= value; }
        public event Action RevealOpened { add => session.RevealOpened += value; remove => session.RevealOpened -= value; }
        public event Action RoundResolved { add => session.RoundResolved += value; remove => session.RoundResolved -= value; }
        public event Action<IReadOnlyList<MatchEvent>> RoundEnded { add => session.RoundEnded += value; remove => session.RoundEnded -= value; }
        public event Action MatchOver { add => session.MatchOver += value; remove => session.MatchOver -= value; }

        public void CreateRoom(string name, string mode, int seats) => session.CreateRoom(name, mode, seats);
        public void PlayAgainstBots(string name, int seats) => session.PlayAgainstBots(name, seats);
        public void JoinRoom(string code, string name) => session.JoinRoom(code, name);
        public void FindMatch(string name) => session.FindMatch(name);
        public void PickHero(string hero) => session.PickHero(hero);
        public void PickTeam(string team) => session.PickTeam(team);
        public void SetBotLevel(string level) => session.SetBotLevel(level);
        public void StartMatch() => session.StartMatch();
        public void LeaveRoom() => session.LeaveRoom();
        public bool SendQuickChat(string phrase) => session.SendQuickChat(phrase);
        public void Answer(double value) => session.Answer(value);
        public void Pick(string landId) => session.Pick(landId);
        public void ChooseCapital(string landId) => session.ChooseCapital(landId);
        public void AddOrder(Order order) => session.AddOrder(order);
        public void ReplaceOrder(int index, Order order) => session.ReplaceOrder(index, order);
        public void RemoveOrder(int index) => session.RemoveOrder(index);
        public void ClearOrders() => session.ClearOrders();
        public void Preview(Order order) => session.Preview(order);
        public void SetDone(bool done) => session.SetDone(done);
        public void Redirect(int move, string[] path) => session.Redirect(move, path);

        // ------------------------------------------------------------ the socket

        private void Connect()
        {
            socket = new WebSocketConnection(new Uri(serverUrl), ConnectTimeout);
            session.OnConnecting();
        }

        private void CloseSocket()
        {
            socket?.Dispose();
            socket = null;
            retryAt = Time.realtimeSinceStartup + RetryWaits[Math.Min(failures, RetryWaits.Length - 1)];
            failures++;
            session.OnClosed();
        }

        // ------------------------------------------------------------ playing a recording (editor only)

        /// <summary>Step by step: hands the screens the next recorded message (Game > Next Recorded Message).</summary>
        public void NextRecordedMessage()
        {
            if (recording == null) return;
            while (playbackIndex < recording.Count && recording[playbackIndex].In == null) playbackIndex++;
            if (playbackIndex < recording.Count) Play(recording[playbackIndex++]);
        }

        private void PlayRecording()
        {
            if (playbackStepByStep) return;
            var at = (long)((Time.realtimeSinceStartup - playbackStart) * 1000f * playbackSpeed);
            while (playbackIndex < recording.Count && recording[playbackIndex].At <= at) Play(recording[playbackIndex++]);
        }

        private void Play(RecordedLine line)
        {
            if (line.In == null) return;
            try
            {
                var message = Json.ReadServerMessage(line.In);
                if (message != null) session.Handle(message);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        private static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private sealed class Transport : ITransport
        {
            private readonly GameClient client;
            public Transport(GameClient client) { this.client = client; }

            public void Send(string text)
            {
                if (client.recording != null) { Debug.Log($"GameClient (recording, not sent): {text}"); return; }
                client.socket?.Send(text);
            }

            public void Drop()
            {
                if (client.socket == null) return;
                Debug.Log("GameClient: no answer to ping, coming back");
                client.CloseSocket();
            }
        }

        private sealed class PlayerPrefsSeatStore : ISeatStore
        {
            private const string Key = "game.seat";

            public Seat Load()
            {
                var json = PlayerPrefs.GetString(Key, "");
                return json.Length == 0 ? null : Json.Read<Seat>(json);
            }

            public void Save(Seat seat) { PlayerPrefs.SetString(Key, Json.Write(seat)); PlayerPrefs.Save(); }
            public void Clear() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
        }
    }

    /// <summary>The editor's settings for the game client, kept per computer (Game > Game Client Settings).</summary>
    public sealed class GameClientSettings
    {
        public string ServerUrl = GameClient.DefaultLocalServerUrl;
        public TextAsset Recording;
        public float PlaybackSpeed = 1f;
        public bool StepByStep;

        /// <summary>Set by the editor code (Editor/GameClientSettingsWindow.cs); in a build, the defaults.</summary>
        public static Func<GameClientSettings> Loader;

        /// <summary>Tests: SessionState keys (this editor session only) that win over the saved settings: a
        /// recording's asset path, played step by step, or a server address.</summary>
        public const string TestRecordingKey = "Game.Test.Recording";
        public const string TestServerUrlKey = "Game.Test.ServerUrl";

        public static GameClientSettings Load() => Loader?.Invoke() ?? new GameClientSettings();
    }
}
