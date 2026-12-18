// The phone's messages (docs/data-format.md, "Phone → server"), ready for Json.Write (#133).
// Only the game client builds them: screens call GameClient's methods instead.
using System;
using System.Collections.Generic;

namespace Game.Net
{
    public static class ClientMessages
    {
        /// <summary>The version of the messages this app speaks (data-format.md, PROTOCOL).</summary>
        public const int Protocol = 2;

        public static object Hello(string version) => new { type = "hello", protocol = Protocol, client = "unity", version };
        public static object Ping() => new { type = "ping" };
        public static object Reconnect(string code, string playerId, string token) => new { type = "reconnect", code, playerId, token };

        public static object CreateRoom(string name, string mode, int seats) => new { type = "create-room", name, mode, seats };
        public static object JoinRoom(string code, string name) => new { type = "join-room", code, name };
        public static object FindMatch(string name) => new { type = "find-match", name };
        public static object PickHero(string hero) => new { type = "pick-hero", hero };
        public static object PickTeam(string team) => new { type = "pick-team", team };
        public static object SetBotLevel(string level) => new { type = "set-bot-level", level };
        public static object StartMatch() => new { type = "start-match" };
        public static object LeaveRoom() => new { type = "leave-room" };
        public static object QuickChat(string phrase) => new { type = "quick-chat", phrase };

        /// <summary>A whole number is written without ".0", as the browser page writes it.</summary>
        public static object Answer(string questionId, double value) =>
            new { type = "answer", questionId, value = Math.Floor(value) == value && Math.Abs(value) < 1e15 ? (object)(long)value : value };
        public static object Pick(string at) => new { type = "pick", at };
        public static object Capital(string at) => new { type = "capital", at };
        public static object Orders(int round, IReadOnlyList<Order> orders) => new { type = "orders", round, orders };
        public static object Ready(int round, bool ready) => new { type = "ready", round, ready };
        public static object Preview(int round, int id, Order order) => new { type = "preview", round, id, order };
        public static object Redirect(Redirect redirect) => new { type = "redirect", redirect };
    }
}
