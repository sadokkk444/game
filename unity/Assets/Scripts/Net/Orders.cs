// The orders of docs/data-format.md ("Orders"), one class per type (#133). Json.cs reads and writes them by
// their "type". An optional field is left out of the JSON when it is null (or false for WithHero, 0 for a gift).
using Newtonsoft.Json;

namespace Game.Net
{
    public abstract class Order
    {
        [JsonProperty(Order = -2)]
        public abstract string Type { get; }
    }

    public sealed class RecruitOrder : Order
    {
        public override string Type => "recruit";
        public string At { get; set; }
        public string Unit { get; set; }            // "infantry", "archer" or "cavalry"
        public int Count { get; set; }
    }

    public sealed class MoveOrder : Order
    {
        public override string Type => "move";
        public string[] Path { get; set; }          // Path[0] is the start
        public Units Units { get; set; }
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool WithHero { get; set; }
    }

    public sealed class BuildOrder : Order
    {
        public override string Type => "build";
        public string At { get; set; }
        public string Building { get; set; }        // "fort", "depot" or "watchtower"
    }

    public sealed class PhantomOrder : Order
    {
        public override string Type => "phantom";
        public string From { get; set; }
        public string To { get; set; }
    }

    public sealed class SpellOrder : Order
    {
        public override string Type => "spell";
        public string Hero { get; set; }
        public string Target { get; set; }          // Korrik's land, or Brakka's (where she stands)
        public string[] Targets { get; set; }       // Veyra's 2 enemy lands
        public int? Move { get; set; }              // Tivor: the index of his attack in the order list
    }

    public sealed class PactOfferOrder : Order
    {
        public override string Type => "pact-offer";
        public string To { get; set; }
        public Payment Payment { get; set; }
    }

    /// <summary>A pact's payment: a missing or 0 amount is left out.</summary>
    public sealed class Payment
    {
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public int Attack { get; set; }
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public int Defence { get; set; }
    }

    public sealed class PactAcceptOrder : Order
    {
        public override string Type => "pact-accept";
        public string From { get; set; }
    }

    public sealed class CapitalOrder : Order
    {
        public override string Type => "capital";
        public string At { get; set; }
    }

    public sealed class BonusOrder : Order
    {
        public override string Type => "bonus";
        public string To { get; set; }              // "attack" or "defence"
    }

    public sealed class GiftOrder : Order
    {
        public override string Type => "gift";
        public string To { get; set; }
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public int Attack { get; set; }
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public int Defence { get; set; }
    }

    public sealed class RebelRecruitOrder : Order
    {
        public override string Type => "rebel-recruit";
        public string At { get; set; }
        public Units Units { get; set; }
    }

    /// <summary>
    /// Another player's move as this player sees it (data-format.md, SeenMove): a phantom army looks like a large real one
    /// unless the move is visible. Only in reveals and results, never sent.
    /// </summary>
    public sealed class SeenMove : Order
    {
        public override string Type => "move";
        public string[] Path { get; set; }
        public string Size { get; set; }            // "small", "medium" or "large"
        public Units Units { get; set; }            // visible moves only
        public bool WithHero { get; set; }          // visible moves only
        public bool Phantom { get; set; }           // visible moves only
    }

    /// <summary>An order of a type this app doesn't know yet: kept, so the list's indices stay right.</summary>
    public sealed class UnknownOrder : Order
    {
        private readonly string type;
        public UnknownOrder(string type) { this.type = type; }
        public override string Type => type;
    }
}
