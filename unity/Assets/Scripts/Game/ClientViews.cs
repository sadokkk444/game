// The game client's own classes (docs/game-client.md, "Classes that aren't in data-format.md") and its enums (#133).
using System.Collections.Generic;
using Game.Net;

namespace Game.Client
{
    public enum ConnectionState { Offline, Connecting, Online, Reconnecting }

    /// <summary>Which screen to show (docs/game-client.md, "Steps").</summary>
    public enum Step { Home, Room, SplitQuestion, SplitPick, Capital, RoundQuestion, Planning, Reveal, Resolution, RoundEnd, MatchOver }

    /// <summary>A quick chat: who sent it, which phrase ("good-luck", "ready", "lets-go"), and when (server ms).</summary>
    public sealed class ChatLine
    {
        public string From { get; set; }
        public string Phrase { get; set; }
        public long At { get; set; }
    }

    /// <summary>'question-result': the right answer, who answered right, and (split only) who picks, in order.</summary>
    public sealed class QuestionResult
    {
        public string QuestionId { get; set; }
        public double Answer { get; set; }
        public string[] Correct { get; set; }
        public string[] Ranking { get; set; }
    }

    /// <summary>The server's checks for GameClient.Orders: Results[i] and Details[i] are for Orders[i].</summary>
    public sealed class OrdersChecked
    {
        public string[] Results { get; set; }       // null, or an OrderError code
        public List<OrderDetail> Details { get; set; }
        public PlanningOptions Options { get; set; }
        /// <summary>True while the server hasn't answered the latest change yet: this is the answer for the list before it.</summary>
        public bool Stale { get; set; }
    }

    /// <summary>'preview-checked', with the order it checked.</summary>
    public sealed class PreviewResult
    {
        public Order Order { get; set; }
        public string Result { get; set; }          // null, or an OrderError code
        public OrderDetail Detail { get; set; }
    }

    /// <summary>'reveal': everyone's orders as this player sees them; Redirects only for the Draxen player.</summary>
    public sealed class RevealView
    {
        public int Round { get; set; }
        public List<SeenOrders> Orders { get; set; }
        public long EndsAt { get; set; }
        public List<RedirectOption> Redirects { get; set; }
    }

    /// <summary>'match-over'.</summary>
    public sealed class MatchOverView
    {
        public List<Standing> Ranking { get; set; }
        public string Winner { get; set; }
        public bool TieBreak { get; set; }
    }

    /// <summary>What the phone keeps to come back to its seat: the room code, the player id and the secret token.</summary>
    public sealed class Seat
    {
        public string Code { get; set; }
        public string PlayerId { get; set; }
        public string Token { get; set; }
    }

    /// <summary>Where the seat is kept between connections and app restarts (PlayerPrefs in the app, memory in tests).</summary>
    public interface ISeatStore
    {
        Seat Load();
        void Save(Seat seat);
        void Clear();
    }

    public sealed class MemorySeatStore : ISeatStore
    {
        public Seat Seat;
        public Seat Load() => Seat;
        public void Save(Seat seat) => Seat = seat;
        public void Clear() => Seat = null;
    }

    /// <summary>The way out: a socket in the app, a list in tests, nothing when a recording plays.</summary>
    public interface ITransport
    {
        void Send(string text);
        /// <summary>Drops the connection at once, so the client comes back with 'reconnect'.</summary>
        void Drop();
    }
}
