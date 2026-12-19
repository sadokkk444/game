// The server's messages (docs/data-format.md, "Server → phone"), one class per "type" (#133).
// Every one carries Now, the server time in ms. Json.ReadServerMessage turns a text into one of these;
// a type this app doesn't know gives null and is ignored.
using System.Collections.Generic;

namespace Game.Net
{
    public abstract class ServerMessage
    {
        public string Type { get; set; }
        public long Now { get; set; }
    }

    public sealed class JoinedMessage : ServerMessage
    {
        public string Code { get; set; }
        public string PlayerId { get; set; }
        public string Token { get; set; }
    }

    public sealed class RoomMessage : ServerMessage
    {
        public RoomView Room { get; set; }
    }

    public sealed class PlayerJoinedMessage : ServerMessage
    {
        public RoomPlayer Player { get; set; }
    }

    public sealed class PlayerLeftMessage : ServerMessage
    {
        public string PlayerId { get; set; }
    }

    public sealed class PlayerConnectionMessage : ServerMessage
    {
        public string PlayerId { get; set; }
        public bool Connected { get; set; }
    }

    public sealed class QuickChatMessage : ServerMessage
    {
        public string From { get; set; }
        public string Phrase { get; set; }          // "good-luck", "ready" or "lets-go"
    }

    public sealed class MatchStartedMessage : ServerMessage
    {
        public string MatchId { get; set; }
        public PlayerView View { get; set; }
    }

    public sealed class QuestionMessage : ServerMessage
    {
        public QuestionView Question { get; set; }
        public string Phase { get; set; }           // "split" or "round"
        public long EndsAt { get; set; }
    }

    public sealed class QuestionResultMessage : ServerMessage
    {
        public string QuestionId { get; set; }
        public double Answer { get; set; }
        public string[] Correct { get; set; }
        public string[] Ranking { get; set; }
    }

    public sealed class ViewMessage : ServerMessage
    {
        public PlayerView View { get; set; }
    }

    public sealed class OrdersCheckedMessage : ServerMessage
    {
        public int Round { get; set; }
        public string[] Results { get; set; }       // one per order: null, or an OrderError code
        public List<OrderDetail> Details { get; set; }
        public PlanningOptions Options { get; set; }
    }

    public sealed class PreviewCheckedMessage : ServerMessage
    {
        public int Round { get; set; }
        public int Id { get; set; }
        public string Result { get; set; }          // null, or an OrderError code
        public OrderDetail Detail { get; set; }
    }

    public sealed class ReadyPlayersMessage : ServerMessage
    {
        public int Round { get; set; }
        public string[] Players { get; set; }
    }

    public sealed class RevealMessage : ServerMessage
    {
        public int Round { get; set; }
        public List<SeenOrders> Orders { get; set; }
        public long EndsAt { get; set; }
        public List<RedirectOption> Redirects { get; set; }
    }

    public sealed class RoundResultMessage : ServerMessage
    {
        public RoundResultView Result { get; set; }
    }

    public sealed class RoundEndMessage : ServerMessage
    {
        public List<MatchEvent> Events { get; set; }
        public PlayerView View { get; set; }
    }

    public sealed class MatchOverMessage : ServerMessage
    {
        public List<Standing> Ranking { get; set; }
        public string Winner { get; set; }
        public bool TieBreak { get; set; }
    }

    public sealed class ErrorMessage : ServerMessage
    {
        public string Code { get; set; }            // a ServerError code
    }

    public sealed class WelcomeMessage : ServerMessage
    {
        public int Protocol { get; set; }
        public RulesView Rules { get; set; }
        public List<Governorate> Governorates { get; set; }
    }

    public sealed class PongMessage : ServerMessage { }
}
