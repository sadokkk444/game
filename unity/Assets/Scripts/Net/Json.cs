// Reading and writing the messages (#133), as docs/data-format.md says in "Reading the JSON in C#":
// camelCase names, unions told apart by "type", missing fields left at their default, unknown fields and
// message types ignored. Newtonsoft JSON, because Unity's JsonUtility reads neither unions nor dictionaries.
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using Newtonsoft.Json.Utilities;

namespace Game.Net
{
    public static class Json
    {
        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            // Dictionary keys are ids ("eagles-nest", "p1", "3"): never renamed.
            ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false } },
            NullValueHandling = NullValueHandling.Ignore,      // an optional field is left out, never null
            MissingMemberHandling = MissingMemberHandling.Ignore,
            FloatParseHandling = FloatParseHandling.Double,
            Converters = { new OrderConverter() },
        };

        private static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

        private static readonly Dictionary<string, Type> ServerTypes = new Dictionary<string, Type>
        {
            ["joined"] = typeof(JoinedMessage),
            ["room"] = typeof(RoomMessage),
            ["player-joined"] = typeof(PlayerJoinedMessage),
            ["player-left"] = typeof(PlayerLeftMessage),
            ["player-connection"] = typeof(PlayerConnectionMessage),
            ["quick-chat"] = typeof(QuickChatMessage),
            ["match-started"] = typeof(MatchStartedMessage),
            ["question"] = typeof(QuestionMessage),
            ["question-result"] = typeof(QuestionResultMessage),
            ["view"] = typeof(ViewMessage),
            ["orders-checked"] = typeof(OrdersCheckedMessage),
            ["preview-checked"] = typeof(PreviewCheckedMessage),
            ["ready-players"] = typeof(ReadyPlayersMessage),
            ["reveal"] = typeof(RevealMessage),
            ["round-result"] = typeof(RoundResultMessage),
            ["round-end"] = typeof(RoundEndMessage),
            ["match-over"] = typeof(MatchOverMessage),
            ["error"] = typeof(ErrorMessage),
            ["welcome"] = typeof(WelcomeMessage),
            ["pong"] = typeof(PongMessage),
        };

        static Json()
        {
            // IL2CPP compiles ahead of time: generic types over value types that only reflection creates must be named once.
            AotHelper.EnsureDictionary<string, double>();
            AotHelper.EnsureList<double>();
        }

        /// <summary>A server message from its JSON text; null for a message type this app doesn't know.</summary>
        public static ServerMessage ReadServerMessage(string text) => ReadServerMessage(JObject.Parse(text));

        public static ServerMessage ReadServerMessage(JObject json)
        {
            var type = (string)json["type"];
            if (type == null || !ServerTypes.TryGetValue(type, out var messageType)) return null;
            return (ServerMessage)json.ToObject(messageType, Serializer);
        }

        public static string Write(object message) => JsonConvert.SerializeObject(message, Settings);

        public static T Read<T>(string text) => JsonConvert.DeserializeObject<T>(text, Settings);

        public static T Read<T>(JToken json) => json.ToObject<T>(Serializer);
    }

    /// <summary>
    /// Reads an Order by its "type". A "move" with a "size" is another player's move as this player sees it (SeenMove);
    /// without one it is the player's own MoveOrder. Writing needs nothing special: each order writes its own Type.
    /// </summary>
    public sealed class OrderConverter : JsonConverter
    {
        private static readonly Dictionary<string, Type> Types = new Dictionary<string, Type>
        {
            ["recruit"] = typeof(RecruitOrder),
            ["build"] = typeof(BuildOrder),
            ["phantom"] = typeof(PhantomOrder),
            ["spell"] = typeof(SpellOrder),
            ["pact-offer"] = typeof(PactOfferOrder),
            ["pact-accept"] = typeof(PactAcceptOrder),
            ["capital"] = typeof(CapitalOrder),
            ["bonus"] = typeof(BonusOrder),
            ["gift"] = typeof(GiftOrder),
            ["rebel-recruit"] = typeof(RebelRecruitOrder),
        };

        public override bool CanConvert(Type objectType) => objectType == typeof(Order);

        public override bool CanWrite => false;

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;
            var json = JObject.Load(reader);
            var type = (string)json["type"];
            Order order;
            if (type == "move") order = json["size"] != null ? new SeenMove() : (Order)new MoveOrder();
            else if (type != null && Types.TryGetValue(type, out var orderType)) order = (Order)Activator.CreateInstance(orderType);
            else return new UnknownOrder(type);
            using (var fields = json.CreateReader()) serializer.Populate(fields, order);
            return order;
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) =>
            throw new NotSupportedException();
    }
}
