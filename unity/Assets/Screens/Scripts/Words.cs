// Turns the game's ids and codes into words for the screens (#136): player and land names, units, orders,
// battles and events. Everything here reads GameClient; nothing decides a rule.
using System.Collections.Generic;
using System.Linq;
using Game.Client;
using Game.Net;

namespace Game.Screens
{
    public static class Words
    {
        private static GameClient Client => GameClient.Instance;

        public static string Player(string id)
        {
            if (id == null) return Texts.Get("neutralGarrison");
            var inRoom = Client?.Room?.Players?.FirstOrDefault(p => p.Id == id);
            var name = Client?.View?.State?.Players?.FirstOrDefault(p => p.Id == id)?.Name ?? inRoom?.Name ?? id;
            // The server names its bots "Bot 1", "Bot 2"...: shown in the player's language.
            var bot = System.Text.RegularExpressions.Regex.Match(name, @"^Bot (\d+)$");
            return bot.Success && (inRoom == null || inRoom.Bot) ? Texts.Get("botName", ("n", bot.Groups[1].Value)) : name;
        }

        public static string Players(IEnumerable<string> ids)
        {
            var names = (ids ?? Enumerable.Empty<string>()).Select(id => id == Client?.MyId ? Texts.Get("you") : Player(id)).ToList();
            return names.Count == 0 ? Texts.Get("nobody") : Texts.List(names);
        }

        /// <summary>A player's colour: their index in the match (data-format.md), or in the room before it.</summary>
        public static int Colour(string id)
        {
            var players = Client?.View?.State?.Players;
            if (players != null) return players.FindIndex(p => p.Id == id);
            return Client?.Room?.Players?.FindIndex(p => p.Id == id) ?? -1;
        }

        public static string Land(string id)
        {
            if (id == null) return "";
            return Client?.Lands != null && Client.Lands.TryGetValue(id, out var land) ? Texts.Of(land.Name) : id;
        }

        public static string LandInfo(string id)
        {
            if (Client?.Lands == null || !Client.Lands.TryGetValue(id, out var land)) return "";
            return Texts.Get("landInfo", ("terrain", Texts.Terrain(land.Terrain)), ("value", land.Value), ("region", Texts.Region(land.Region)));
        }

        public static string Units(Units units)
        {
            if (units == null) return "0";
            var parts = new List<string>();
            if (units.Infantry > 0) parts.Add($"{units.Infantry} {Texts.Unit("infantry")}");
            if (units.Archer > 0) parts.Add($"{units.Archer} {Texts.Unit("archer")}");
            if (units.Cavalry > 0) parts.Add($"{units.Cavalry} {Texts.Unit("cavalry")}");
            return parts.Count == 0 ? "0" : Texts.List(parts);
        }

        public static string UnitsByLand(Dictionary<string, Units> byLand)
        {
            var total = new Units();
            foreach (var u in byLand?.Values ?? Enumerable.Empty<Units>())
            {
                total.Infantry += u.Infantry;
                total.Archer += u.Archer;
                total.Cavalry += u.Cavalry;
            }
            return Units(total);
        }

        /// <summary>A question's right answer, as the player saw the question.</summary>
        public static string Answer(QuestionView question, double answer)
        {
            if (question == null) return Texts.Format(answer);
            switch (question.Kind)
            {
                case "choice":
                    var options = Texts.Lang == Lang.Ar ? question.Options?.Ar : question.Options?.En;
                    var index = (int)answer;
                    return options != null && index >= 0 && index < options.Length ? options[index] : Texts.Format(answer);
                case "true-false":
                    return Texts.Get(answer >= 1 ? "true" : "false");
                default:
                    return Texts.Format(answer);
            }
        }

        public static string Order(Order order)
        {
            switch (order)
            {
                case RecruitOrder r:
                    return Texts.Get("orderRecruit", ("units", $"{r.Count} {Texts.Unit(r.Unit)}"), ("at", Land(r.At)));
                case MoveOrder m:
                {
                    var from = m.Path?.FirstOrDefault();
                    var to = m.Path?.LastOrDefault();
                    var units = Units(m.Units) + (m.WithHero ? " · " + Texts.Get("withHero") : "");
                    var owner = Client?.View?.State?.Governorates != null && to != null && Client.View.State.Governorates.TryGetValue(to, out var land) ? land.Owner : null;
                    return owner == Client?.MyId
                        ? Texts.Get("orderMove", ("units", units), ("from", Land(from)), ("to", Land(to)))
                        : Texts.Get("orderAttack", ("to", Land(to)), ("from", Land(from)), ("units", units));
                }
                case SeenMove s:
                    return Texts.Get("seenMove", ("from", Land(s.Path?.FirstOrDefault())), ("to", Land(s.Path?.LastOrDefault())), ("units", s.Units != null ? Units(s.Units) : Texts.Size(s.Size)));
                case BuildOrder b:
                    return Texts.Get("orderBuild", ("building", Texts.Building(b.Building)), ("at", Land(b.At)));
                case PhantomOrder p:
                    return Texts.Get("orderPhantom", ("from", Land(p.From)), ("to", Land(p.To)));
                case SpellOrder s:
                    return Texts.Get("orderSpell", ("hero", Texts.HeroShort(s.Hero)));
                case PactOfferOrder o:
                    return Texts.Get("orderPactOffer", ("name", Player(o.To)));
                case PactAcceptOrder a:
                    return Texts.Get("orderPactAccept", ("name", Player(a.From)));
                case CapitalOrder c:
                    return Texts.Get("orderCapital", ("at", Land(c.At)));
                case BonusOrder b:
                    return Texts.Get("orderBonus", ("resource", Texts.Resource(b.To)));
                case GiftOrder g:
                    return Texts.Get("orderGift", ("name", Player(g.To)), ("a", g.Attack), ("d", g.Defence));
                case RebelRecruitOrder r:
                    return Texts.Get("orderRebelArmy", ("at", Land(r.At)), ("units", Units(r.Units)));
                default:
                    return Texts.Get("orderUnknown", ("type", order?.Type ?? "?"));
            }
        }

        public static string Battle(Battle battle)
        {
            switch (battle.Kind)
            {
                case "crossed": return Texts.Get("battleCrossed", ("at", Land(battle.At)), ("from", Land(battle.From)));
                case "attackers": return Texts.Get("battleAttackers", ("at", Land(battle.At)));
                default: return Texts.Get("battleAssault", ("at", Land(battle.At)));
            }
        }

        public static string Event(MatchEvent e)
        {
            switch (e.Type)
            {
                case "captured": return Texts.Get("evCaptured", ("by", Player(e.By)), ("at", Land(e.At)));
                case "capital-fell": return Texts.Get("evCapitalFell", ("owner", Player(e.Owner)), ("by", Player(e.By)), ("a", e.Taken?.Attack ?? 0), ("d", e.Taken?.Defence ?? 0));
                case "hero-wounded": return Texts.Get("evHeroWounded", ("player", Player(e.Player)));
                case "region-completed": return Texts.Get("evRegion", ("by", Player(e.By)), ("region", Texts.Region(e.Region)));
                case "upkeep-removed": return Texts.Get("evUpkeep", ("player", Player(e.Player)), ("units", UnitsByLand(e.Removed)));
                case "traitor": return Texts.Get("evTraitor", ("player", Player(e.Player)));
                case "pact-signed": return Texts.Get("evPact", ("a", Player(e.A)), ("b", Player(e.B)), ("r", e.UntilRound));
                case "spell": return Texts.Get("evSpell", ("player", Player(e.Player)), ("hero", Texts.HeroShort(e.Hero)));
                case "became-rebel": return Texts.Get("evRebel", ("player", Player(e.Player)));
                case "rebel-returned": return Texts.Get("evRebelReturned", ("player", Player(e.Player)), ("at", Land(e.At)));
                case "spoils": return Texts.Get("evSpoils", ("player", Player(e.Player)), ("at", Land(e.At)), ("attack", e.Attack));
                default: return e.Type;
            }
        }
    }
}
