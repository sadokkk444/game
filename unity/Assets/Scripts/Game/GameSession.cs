// The game client's logic (#133): the state, the steps, the events and the methods of docs/game-client.md,
// with no Unity and no socket, so tests drive it with recorded messages and a fake clock. GameClient (the
// MonoBehaviour the screens use) owns the socket and the frame loop, and passes everything through to this.
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Net;

namespace Game.Client
{
    public sealed class GameSession
    {
        /// <summary>Starting values (docs/game-client.md and data-format.md, "Planning help" and "Ping").</summary>
        public static class Timing
        {
            public const long QuickChatGapMs = 2_200;   // the server allows one every 2 s
            public const long PreviewWaitMs = 150;      // after the player stops changing the order
            public const int PreviewsPerSecond = 10;    // the server answers at most 10 a second
            public const long PingAfterMs = 10_000;     // with no message for this long, send 'ping'
            public const long PongWithinMs = 5_000;     // with no answer by then, the connection is dropped
            public const int ChatKept = 20;
        }

        private readonly ITransport transport;
        private readonly ISeatStore seats;
        private readonly Func<long> localNow;
        private readonly string version;

        private Seat seat;
        private long offset;
        private bool offsetSet;
        private bool open;
        private long lastReceivedAt;
        private long pingSentAt;
        private long chatReadyAt;                   // local ms
        private string questionPhase;
        private int planningRound;
        private int pendingOrders;
        private List<Order> orders = new List<Order>();
        private readonly HashSet<string> donePlayers = new HashSet<string>();
        private readonly List<ChatLine> chat = new List<ChatLine>();
        private readonly Dictionary<string, Governorate> lands = new Dictionary<string, Governorate>();
        private Order previewWaiting;
        private long previewChangedAt;
        private Order previewSent;
        private int previewId;
        private readonly Queue<long> previewTimes = new Queue<long>();

        public GameSession(ITransport transport, ISeatStore seats, Func<long> localNow, string version)
        {
            this.transport = transport;
            this.seats = seats;
            this.localNow = localNow;
            this.version = version;
            seat = seats.Load();
        }

        // ------------------------------------------------------------ the state (docs/game-client.md, "The state")

        public ConnectionState Connection { get; private set; } = ConnectionState.Offline;
        public long ServerNow => localNow() + offset;
        public RulesView Rules { get; private set; }
        public IReadOnlyDictionary<string, Governorate> Lands => lands;

        public RoomView Room { get; private set; }
        public string MyId { get; private set; }
        public bool IsHost => Room != null && !Room.Matchmaking && Room.Host == MyId;
        public IReadOnlyList<ChatLine> Chat => chat;
        public long QuickChatReadyAt => chatReadyAt == 0 ? 0 : chatReadyAt + offset;
        /// <summary>A seat is saved: the client comes back to it after a dropped connection or an app restart.</summary>
        public bool HasSeat => seat != null;

        public Step Step { get; private set; } = Step.Home;
        public PlayerView View { get; private set; }
        public QuestionView Question { get; private set; }
        public long QuestionEndsAt { get; private set; }
        public QuestionResult LastAnswer { get; private set; }

        public IReadOnlyList<Order> Orders => orders;
        public OrdersChecked Checked { get; private set; }
        public bool Done { get; private set; }
        public IReadOnlyCollection<string> DonePlayers => donePlayers;

        public RevealView Reveal { get; private set; }
        public RoundResultView LastRound { get; private set; }
        public MatchOverView Result { get; private set; }

        // ------------------------------------------------------------ the events (docs/game-client.md, "Events")

        public event Action<ConnectionState> ConnectionChanged;
        public event Action UpdateRequired;
        public event Action<string> Error;
        public event Action<Step> StepChanged;
        public event Action RoomChanged;
        public event Action<ChatLine> QuickChat;
        public event Action<string, bool> PlayerConnection;
        public event Action ViewChanged;
        public event Action QuestionOpened;
        public event Action QuestionClosed;
        public event Action PlanningChanged;
        public event Action DonePlayersChanged;
        public event Action<PreviewResult> PreviewChecked;
        public event Action RevealOpened;
        public event Action RoundResolved;
        public event Action<IReadOnlyList<MatchEvent>> RoundEnded;
        public event Action MatchOver;

        // ------------------------------------------------------------ the connection (called by GameClient)

        /// <summary>A new socket is being opened.</summary>
        public void OnConnecting() => SetConnection(HasSeat ? ConnectionState.Reconnecting : ConnectionState.Connecting);

        /// <summary>The socket is open: say hello first, as on every new connection.</summary>
        public void OnOpened()
        {
            open = true;
            offsetSet = false;
            pendingOrders = 0;
            lastReceivedAt = localNow();
            pingSentAt = 0;
            SendNow(ClientMessages.Hello(version));
        }

        /// <summary>The socket closed or was dropped. GameClient opens a new one after a short wait.</summary>
        public void OnClosed()
        {
            open = false;
            pendingOrders = 0;
            SetConnection(HasSeat ? ConnectionState.Reconnecting : ConnectionState.Offline);
        }

        /// <summary>A recording plays: no socket, every message comes from the file.</summary>
        public void OnPlayback() => SetConnection(ConnectionState.Online);

        /// <summary>Checks the connection now (the app came back to the front): a ping, and a drop if no answer comes.</summary>
        public void CheckConnection()
        {
            if (open && pingSentAt == 0) SendPing(localNow());
        }

        /// <summary>Every frame: the ping, and a preview whose wait is over.</summary>
        public void Tick()
        {
            var now = localNow();
            if (open)
            {
                if (pingSentAt != 0 && now - pingSentAt >= Timing.PongWithinMs)
                {
                    pingSentAt = 0;
                    transport.Drop();
                    return;
                }
                if (pingSentAt == 0 && now - lastReceivedAt >= Timing.PingAfterMs) SendPing(now);
            }
            FlushPreview(now);
        }

        /// <summary>One message from the server, as text.</summary>
        public void HandleText(string text)
        {
            var message = Json.ReadServerMessage(text);
            if (message != null) Handle(message);
            else Received(null);
        }

        public void Handle(ServerMessage message)
        {
            Received(message);
            switch (message)
            {
                case WelcomeMessage welcome:
                    Rules = welcome.Rules;
                    lands.Clear();
                    foreach (var land in welcome.Governorates ?? new List<Governorate>()) lands[land.Id] = land;
                    if (seat != null) SendNow(ClientMessages.Reconnect(seat.Code, seat.PlayerId, seat.Token));
                    else SetConnection(ConnectionState.Online);
                    break;
                case JoinedMessage joined:
                    OnJoined(joined);
                    break;
                case RoomMessage room:
                    Room = room.Room;
                    RoomChanged?.Invoke();
                    break;
                case PlayerConnectionMessage connection:
                    var player = Room?.Players?.FirstOrDefault(p => p.Id == connection.PlayerId);
                    if (player != null) player.Connected = connection.Connected;
                    PlayerConnection?.Invoke(connection.PlayerId, connection.Connected);
                    break;
                case QuickChatMessage quick:
                    var line = new ChatLine { From = quick.From, Phrase = quick.Phrase, At = quick.Now };
                    chat.Insert(0, line);
                    if (chat.Count > Timing.ChatKept) chat.RemoveAt(chat.Count - 1);
                    QuickChat?.Invoke(line);
                    break;
                case MatchStartedMessage started:
                    Result = null;
                    LastRound = null;
                    SetView(started.View);
                    break;
                case QuestionMessage question:
                    Question = question.Question;
                    QuestionEndsAt = question.EndsAt;
                    questionPhase = question.Phase;
                    QuestionOpened?.Invoke();
                    break;
                case QuestionResultMessage result:
                    LastAnswer = new QuestionResult { QuestionId = result.QuestionId, Answer = result.Answer, Correct = result.Correct, Ranking = result.Ranking };
                    Question = null;
                    QuestionClosed?.Invoke();
                    break;
                case ViewMessage view:
                    SetView(view.View);
                    break;
                case OrdersCheckedMessage checkedOrders:
                    OnOrdersChecked(checkedOrders);
                    break;
                case PreviewCheckedMessage preview:
                    if (preview.Id == previewId && preview.Round == planningRound && previewSent != null)
                        PreviewChecked?.Invoke(new PreviewResult { Order = previewSent, Result = preview.Result, Detail = preview.Detail });
                    break;
                case ReadyPlayersMessage ready:
                    if (ready.Round == planningRound)
                    {
                        donePlayers.Clear();
                        donePlayers.UnionWith(ready.Players ?? Array.Empty<string>());
                        var done = MyId != null && donePlayers.Contains(MyId);
                        DonePlayersChanged?.Invoke();
                        if (done != Done) { Done = done; PlanningChanged?.Invoke(); }
                    }
                    break;
                case RevealMessage reveal:
                    Reveal = new RevealView { Round = reveal.Round, Orders = reveal.Orders, EndsAt = reveal.EndsAt, Redirects = reveal.Redirects };
                    RevealOpened?.Invoke();
                    break;
                case RoundResultMessage round:
                    Reveal = null;
                    LastRound = round.Result;
                    SetView(round.Result.View);
                    RoundResolved?.Invoke();
                    break;
                case RoundEndMessage end:
                    SetView(end.View);
                    RoundEnded?.Invoke(end.Events ?? new List<MatchEvent>());
                    break;
                case MatchOverMessage over:
                    Question = null;
                    Result = new MatchOverView { Ranking = over.Ranking, Winner = over.Winner, TieBreak = over.TieBreak };
                    MatchOver?.Invoke();
                    break;
                case ErrorMessage error:
                    OnError(error.Code);
                    break;
            }
            UpdateStep();
        }

        // ------------------------------------------------------------ the methods (docs/game-client.md, "Methods")

        public void CreateRoom(string name, string mode, int seatCount) => Send(ClientMessages.CreateRoom(name, mode, seatCount));
        public void PlayAgainstBots(string name, int seatCount) => CreateRoom(name, "solo", seatCount);
        public void JoinRoom(string code, string name) => Send(ClientMessages.JoinRoom((code ?? "").Trim().ToUpperInvariant(), name));
        public void FindMatch(string name) => Send(ClientMessages.FindMatch(name));
        public void PickHero(string hero) => Send(ClientMessages.PickHero(hero));
        public void PickTeam(string team) => Send(ClientMessages.PickTeam(team));
        public void SetBotLevel(string level) => Send(ClientMessages.SetBotLevel(level));
        public void StartMatch() => Send(ClientMessages.StartMatch());

        public void LeaveRoom()
        {
            Send(ClientMessages.LeaveRoom());
            seat = null;
            seats.Clear();
            ResetRoom();
            RoomChanged?.Invoke();
            UpdateStep();
        }

        /// <summary>Sends a quick chat; false (nothing sent) within 2.2 s of the last one, or outside a room.</summary>
        public bool SendQuickChat(string phrase)
        {
            var now = localNow();
            if (Room == null || Connection != ConnectionState.Online || now < chatReadyAt) return false;
            Send(ClientMessages.QuickChat(phrase));
            chatReadyAt = now + Timing.QuickChatGapMs;
            return true;
        }

        /// <summary>'choice': the option index; 'number': the number (it may have decimals); 'true-false': 1 or 0.</summary>
        public void Answer(double value)
        {
            if (Question != null) Send(ClientMessages.Answer(Question.Id, value));
        }

        public void Pick(string landId) => Send(ClientMessages.Pick(landId));
        public void ChooseCapital(string landId) => Send(ClientMessages.Capital(landId));

        public void AddOrder(Order order)
        {
            if (!InPlanning) return;
            orders.Add(order);
            SendOrders();
        }

        public void ReplaceOrder(int index, Order order)
        {
            if (!InPlanning || index < 0 || index >= orders.Count) return;
            orders[index] = order;
            SendOrders();
        }

        /// <summary>Removes an order. Tivor's spell keeps pointing at the same attack, and goes with it if that attack is removed.</summary>
        public void RemoveOrder(int index)
        {
            if (!InPlanning || index < 0 || index >= orders.Count) return;
            orders.RemoveAt(index);
            for (var i = orders.Count - 1; i >= 0; i--)
            {
                if (!(orders[i] is SpellOrder spell) || !spell.Move.HasValue) continue;
                if (spell.Move.Value == index) orders.RemoveAt(i);
                else if (spell.Move.Value > index) spell.Move = spell.Move.Value - 1;
            }
            SendOrders();
        }

        public void ClearOrders()
        {
            if (!InPlanning) return;
            orders.Clear();
            SendOrders();
        }

        /// <summary>Checks one more order without adding it. Sent once the player has stopped changing it for 150 ms; the answer comes as PreviewChecked.</summary>
        public void Preview(Order order)
        {
            if (!InPlanning) return;
            previewWaiting = order;
            previewChangedAt = localNow();
        }

        /// <summary>"I'm Done", or not any more. Every change to the orders was already sent, so the server has them before this.</summary>
        public void SetDone(bool done)
        {
            if (!InPlanning) return;
            Send(ClientMessages.Ready(planningRound, done));
            if (Done != done) { Done = done; PlanningChanged?.Invoke(); }
        }

        /// <summary>The Draxen player's change of order at the reveal: one of Reveal.Redirects.</summary>
        public void Redirect(int move, string[] path)
        {
            if (Reveal == null || MyId == null) return;
            Send(ClientMessages.Redirect(new Redirect { PlayerId = MyId, Round = Reveal.Round, Move = move, Path = path }));
        }

        // ------------------------------------------------------------ inside

        private bool InPlanning => View?.State?.Phase == "planning" && View.State.Round == planningRound && Connection == ConnectionState.Online;

        private void Received(ServerMessage message)
        {
            var now = localNow();
            lastReceivedAt = now;
            pingSentAt = 0;
            if (message == null) return;
            // The message left the server before it arrived, so this never runs ahead of the server's clock;
            // the largest value is the one that travelled fastest.
            var estimate = message.Now - now;
            if (!offsetSet || estimate > offset) { offset = estimate; offsetSet = true; }
        }

        private void OnJoined(JoinedMessage joined)
        {
            var sameSeat = seat != null && seat.Code == joined.Code && seat.PlayerId == joined.PlayerId;
            if (!sameSeat) ResetRoom();
            else
            {
                // Back after a dropped connection: the server sends again what is open now.
                Question = null;
                Reveal = null;
            }
            MyId = joined.PlayerId;
            seat = new Seat { Code = joined.Code, PlayerId = joined.PlayerId, Token = joined.Token };
            seats.Save(seat);
            SetConnection(ConnectionState.Online);
        }

        private void OnError(string code)
        {
            if (code == "old-app") UpdateRequired?.Invoke();
            else if (code == "bad-token")
            {
                // The seat is gone (freed, or the server restarted): back to the home screen.
                seat = null;
                seats.Clear();
                ResetRoom();
                RoomChanged?.Invoke();
                if (open) SetConnection(ConnectionState.Online);
            }
            Error?.Invoke(code);
        }

        private void SetView(PlayerView view)
        {
            if (view == null) return;
            View = view;
            var phase = view.State?.Phase;
            if (phase == "planning" && view.State.Round != planningRound) StartPlanning(view.State.Round);
            if (Question != null && phase != "split" && phase != "question" && phase != "finished") Question = null;
            ViewChanged?.Invoke();
        }

        private void StartPlanning(int round)
        {
            planningRound = round;
            orders = new List<Order>();
            Checked = null;
            pendingOrders = 0;
            Done = false;
            donePlayers.Clear();
            previewWaiting = null;
            previewSent = null;
        }

        private void OnOrdersChecked(OrdersCheckedMessage message)
        {
            if (message.Round != planningRound) return;
            if (pendingOrders > 0) pendingOrders--;
            else
            {
                // Not an answer to this phone's change: planning just started, or the phone came back. The list is the server's.
                var mine = View?.MyOrders;
                orders = mine != null && mine.Round == message.Round && mine.Orders != null ? mine.Orders.ToList() : new List<Order>();
            }
            Checked = new OrdersChecked { Results = message.Results, Details = message.Details, Options = message.Options, Stale = pendingOrders > 0 };
            PlanningChanged?.Invoke();
        }

        private void SendOrders()
        {
            pendingOrders++;
            Send(ClientMessages.Orders(planningRound, orders));
            if (Checked != null) Checked.Stale = true;
            Done = false;                           // the server takes "I'm Done" back when the orders change
            PlanningChanged?.Invoke();
        }

        private void FlushPreview(long now)
        {
            if (previewWaiting == null || now - previewChangedAt < Timing.PreviewWaitMs) return;
            if (!InPlanning) { previewWaiting = null; return; }
            while (previewTimes.Count > 0 && now - previewTimes.Peek() >= 1_000) previewTimes.Dequeue();
            if (previewTimes.Count >= Timing.PreviewsPerSecond) return;
            previewTimes.Enqueue(now);
            previewId++;
            previewSent = previewWaiting;
            previewWaiting = null;
            Send(ClientMessages.Preview(planningRound, previewId, previewSent));
        }

        private void SendPing(long now)
        {
            pingSentAt = now;
            SendNow(ClientMessages.Ping());
        }

        private void ResetRoom()
        {
            Room = null;
            MyId = null;
            View = null;
            Question = null;
            LastAnswer = null;
            orders = new List<Order>();
            Checked = null;
            Done = false;
            donePlayers.Clear();
            Reveal = null;
            LastRound = null;
            Result = null;
            chat.Clear();
            planningRound = 0;
            pendingOrders = 0;
        }

        private void Send(object message)
        {
            if (Connection == ConnectionState.Online) SendNow(message);
        }

        private void SendNow(object message) => transport.Send(Json.Write(message));

        private void SetConnection(ConnectionState state)
        {
            if (state == Connection) return;
            Connection = state;
            ConnectionChanged?.Invoke(state);
        }

        private void UpdateStep()
        {
            var step = CurrentStep();
            if (step == Step) return;
            Step = step;
            StepChanged?.Invoke(step);
        }

        private Step CurrentStep()
        {
            if (Room == null) return Step.Home;
            if (Result != null) return Step.MatchOver;
            if (View == null) return Step.Room;
            var phase = View.State?.Phase;
            if (Question != null) return questionPhase == "split" && phase == "split" ? Step.SplitQuestion : Step.RoundQuestion;
            switch (phase)
            {
                case "split": return Step.SplitPick;
                case "capital": return Step.Capital;
                case "question": return Step.RoundQuestion;
                case "planning": return Step.Planning;
                case "reveal": return Step.Reveal;
                case "resolution": return Step.Resolution;
                case "round-end": return Step.RoundEnd;
                case "finished": return Step.RoundEnd;   // a tie-break question may still come before 'match-over'
                default: return Step.Room;
            }
        }
    }
}
