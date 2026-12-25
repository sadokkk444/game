// The shapes of docs/data-format.md as C# classes (#133). Each property is the JSON field in PascalCase.
// A field the server leaves out is null, or 0 / false for a number or a flag. Ids and codes are strings,
// times are server ms (long), and only strengths, win chances and some RulesView numbers are double.
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Game.Net
{
    // ------------------------------------------------------------ static data

    public sealed class Text
    {
        public string Ar { get; set; }
        public string En { get; set; }
    }

    public sealed class TextList
    {
        public string[] Ar { get; set; }
        public string[] En { get; set; }
    }

    /// <summary>A land of the map: data/fantasy/governorates.json.</summary>
    public sealed class Governorate
    {
        public string Id { get; set; }
        public Text Name { get; set; }
        public string Region { get; set; }
        public string Terrain { get; set; }
        public int Value { get; set; }
        public string[] Neighbours { get; set; }
    }

    public sealed class Units
    {
        public int Infantry { get; set; }
        public int Archer { get; set; }
        public int Cavalry { get; set; }

        public Units() { }
        public Units(int infantry, int archer, int cavalry) { Infantry = infantry; Archer = archer; Cavalry = cavalry; }

        [JsonIgnore]
        public int Total => Infantry + Archer + Cavalry;
    }

    /// <summary>Attack and defence resources: costs, what is left, a pact's payment, a capital's loot.</summary>
    public sealed class Resources
    {
        public int Attack { get; set; }
        public int Defence { get; set; }
    }

    // ------------------------------------------------------------ rooms

    public sealed class RoomPlayer
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Hero { get; set; }
        public string Team { get; set; }
        public bool Bot { get; set; }
        public bool Connected { get; set; }
    }

    public sealed class RoomView
    {
        public string Code { get; set; }
        public string Mode { get; set; }            // "solo" or "teams"
        public int Seats { get; set; }
        public string Host { get; set; }
        public bool Matchmaking { get; set; }
        public long StartsAt { get; set; }          // matchmaking only; 0 otherwise
        public string BotLevel { get; set; }        // "easy", "normal" or "hard"
        public List<RoomPlayer> Players { get; set; }
        public bool Started { get; set; }
    }

    public sealed class QuestionView
    {
        public string Id { get; set; }
        public string Theme { get; set; }
        public string Kind { get; set; }            // "choice", "number" or "true-false"
        public Text Text { get; set; }
        public TextList Options { get; set; }       // "choice" only
    }

    // ------------------------------------------------------------ the match, through the fog of war

    public sealed class Team
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string[] Members { get; set; }
        public string Capital { get; set; }
    }

    public sealed class PlayerSummary
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Team { get; set; }
        public string Hero { get; set; }
        public int Attack { get; set; }             // own and team mates only
        public int Defence { get; set; }            // own and team mates only
        public string BonusTo { get; set; }         // own and team mates only
        public string Capital { get; set; }
        public int ControlPoints { get; set; }
        public string HeroAt { get; set; }
        public int HeroWoundedUntilRound { get; set; }
        public int SpellsUsed { get; set; }
        public int LastSpellRound { get; set; }
        public int TraitorUntilRound { get; set; }
        public int WeakenedUntilRound { get; set; }
        public bool Rebel { get; set; }
        public string[] FormerGovernorates { get; set; }
    }

    public sealed class GovernorateView
    {
        public string Owner { get; set; }           // null: neutral
        public Units Units { get; set; }            // visible lands only; null: hidden, show Size
        public string Size { get; set; }            // "small", "medium" or "large": every other land with an army
        public Units Recruiting { get; set; }
        public int Fort { get; set; }
        public bool Depot { get; set; }
        public bool Watchtower { get; set; }
        public int ProtectedUntilRound { get; set; }
        public int ShieldedRound { get; set; }
        public int DugInRound { get; set; }
    }

    public sealed class Pact
    {
        public string A { get; set; }
        public string B { get; set; }
        public int UntilRound { get; set; }
    }

    public sealed class PactOffer
    {
        public string From { get; set; }
        public string To { get; set; }
        public int Round { get; set; }
        public Resources Payment { get; set; }
    }

    public sealed class SplitState
    {
        public int QuestionIndex { get; set; }
        public string[] PickOrder { get; set; }
    }

    public sealed class MatchStateView
    {
        public string MatchId { get; set; }
        public string Mode { get; set; }
        public int Round { get; set; }
        public string Phase { get; set; }           // "split", "capital", "question", "planning", "reveal", "resolution", "round-end", "finished"
        public long PhaseEndsAt { get; set; }
        public long WarEndsAt { get; set; }
        public long GreatWarAt { get; set; }
        public List<PlayerSummary> Players { get; set; }   // a player's colour is their index here
        public List<Team> Teams { get; set; }
        public Dictionary<string, GovernorateView> Governorates { get; set; }
        public List<Pact> Pacts { get; set; }
        public List<PactOffer> PactOffers { get; set; }
        public SplitState Split { get; set; }
        public string CurrentQuestionId { get; set; }
    }

    public sealed class Standing
    {
        public string Player { get; set; }
        public int Governorates { get; set; }
        public int ControlPoints { get; set; }
    }

    public sealed class RevealedLand
    {
        public string At { get; set; }
        public List<Order> Orders { get; set; }     // SeenOrder: a SeenMove, or another kind of order
    }

    public sealed class PlayerView
    {
        public string PlayerId { get; set; }
        public MatchStateView State { get; set; }
        public PlayerOrders MyOrders { get; set; }
        public List<RevealedLand> Revealed { get; set; }   // Veyra's spell
        public List<Standing> Ranking { get; set; }
        public string[] Pickable { get; set; }
    }

    public sealed class PlayerOrders
    {
        public string PlayerId { get; set; }
        public int Round { get; set; }
        public List<Order> Orders { get; set; }
    }

    public sealed class SeenOrders
    {
        public string PlayerId { get; set; }
        public int Round { get; set; }
        public List<Order> Orders { get; set; }     // SeenOrder: a SeenMove, or another kind of order
    }

    public sealed class Redirect
    {
        public string PlayerId { get; set; }
        public int Round { get; set; }
        public int Move { get; set; }
        public string[] Path { get; set; }
    }

    // ------------------------------------------------------------ planning help (#97)

    public sealed class OrderDetail
    {
        public Resources Cost { get; set; }
        public double? WinChance { get; set; }      // attacks with no error only, 0 to 1
    }

    public sealed class Target
    {
        public string At { get; set; }
        public string[] Path { get; set; }
        public bool Attack { get; set; }
        public bool CavalryOnly { get; set; }
        public string Error { get; set; }           // an OrderError code, or null
    }

    public sealed class BuildOption
    {
        public int Cost { get; set; }
        public string Error { get; set; }
    }

    public sealed class BuildOptions
    {
        public BuildOption Fort { get; set; }
        public BuildOption Depot { get; set; }
        public BuildOption Watchtower { get; set; }
    }

    public sealed class GovernorateOptions
    {
        public Units Free { get; set; }
        public bool Hero { get; set; }
        public Units Recruit { get; set; }
        public BuildOptions Build { get; set; }
        public List<Target> Targets { get; set; }
        public string[] Phantom { get; set; }
    }

    public sealed class SpellOption
    {
        public string Error { get; set; }
        public string[] Targets { get; set; }
        public int[] Moves { get; set; }
    }

    public sealed class PlanningOptions
    {
        public Resources Left { get; set; }
        public Dictionary<string, GovernorateOptions> Governorates { get; set; }
        public SpellOption Spell { get; set; }
        public string[] Capital { get; set; }
        public string[] PactOffer { get; set; }
        public string[] PactAccept { get; set; }
        public string[] Gift { get; set; }
        public string[] RebelArmy { get; set; }
    }

    public sealed class RedirectOption
    {
        public int Move { get; set; }
        public List<Target> Targets { get; set; }
    }

    // ------------------------------------------------------------ resolution

    public sealed class BattleSide
    {
        public string Player { get; set; }          // null: a neutral garrison
        public double Strength { get; set; }
        public Units Units { get; set; }            // the units that fought, before the losses, without the hero; null from an older server
    }

    public sealed class Battle
    {
        public string Kind { get; set; }            // "assault", "crossed" or "attackers"
        public string At { get; set; }
        public string From { get; set; }
        public List<BattleSide> Sides { get; set; }
        public string Winner { get; set; }
        public Dictionary<string, Units> Losses { get; set; }
        public bool Captured { get; set; }
    }

    /// <summary>One event of a round, read by its Type. Only the fields of that type are set (data-format.md, MatchEvent).</summary>
    public sealed class MatchEvent
    {
        public string Type { get; set; }            // "captured", "capital-fell", "hero-wounded", "region-completed", "upkeep-removed",
                                                    // "traitor", "pact-signed", "spell", "became-rebel", "rebel-returned", "spoils"
        public string At { get; set; }
        public string By { get; set; }
        public string From { get; set; }
        public string Owner { get; set; }
        public Resources Taken { get; set; }
        public string Player { get; set; }
        public int UntilRound { get; set; }
        public string Region { get; set; }
        public Dictionary<string, Units> Removed { get; set; }
        public string A { get; set; }
        public string B { get; set; }
        public string Hero { get; set; }
        public int Attack { get; set; }
    }

    public sealed class RoundResultView
    {
        public int Round { get; set; }
        public List<SeenOrders> RevealedOrders { get; set; }
        public List<Battle> Battles { get; set; }
        public List<MatchEvent> Events { get; set; }
        public PlayerView View { get; set; }
    }

    // ------------------------------------------------------------ the rules' numbers (welcome)

    public sealed class RulesView
    {
        public TimingRules Timing { get; set; }
        public StartRules Start { get; set; }
        public EconomyRules Economy { get; set; }
        public BattleRules Battle { get; set; }
        public FriendsRules Friends { get; set; }
        public RoundQuestionRules RoundQuestion { get; set; }
    }

    public sealed class TimingRules
    {
        public long SplitChoiceMs { get; set; }
        public long SplitNumberMs { get; set; }
        public long TrueFalseMs { get; set; }
        public long SplitPickMs { get; set; }
        public long CapitalMs { get; set; }
        public long QuestionMs { get; set; }
        public long PlanningMs { get; set; }
        public long RevealMs { get; set; }
        public long ResolutionMs { get; set; }
        public long WarMs { get; set; }
        public long GreatWarMs { get; set; }
    }

    public sealed class StartRules
    {
        public int Attack { get; set; }
        public int Defence { get; set; }
        public int InfantryPerGovernorate { get; set; }
        public int SplitQuestions { get; set; }
        public int MinPlayers { get; set; }
        public int MaxPlayers { get; set; }
    }

    public sealed class IncomeRules
    {
        public int AttackBase { get; set; }
        public int ValueDivisor { get; set; }
        public int Defence { get; set; }
    }

    public sealed class BuildingCosts
    {
        public int Fort { get; set; }
        public int Depot { get; set; }
        public int Watchtower { get; set; }
    }

    public sealed class EconomyRules
    {
        public IncomeRules Income { get; set; }
        public Units UnitCost { get; set; }
        public int PhantomCost { get; set; }
        public int UpkeepPerUnits { get; set; }
        public BuildingCosts BuildingCost { get; set; }
        public int FortMax { get; set; }
        public int DepotBonus { get; set; }
        public Dictionary<string, double> RegionBonus { get; set; }   // region size ("3", "4", "5") -> bonus
        public int DraxenConquest { get; set; }
        public double SpoilsShare { get; set; }
        public double TivorDiscount { get; set; }
        public double MirellBonus { get; set; }
        public int MaxUnitsPerGovernorate { get; set; }
    }

    public sealed class UnitStrengths
    {
        public double Infantry { get; set; }
        public double Archer { get; set; }
        public double Cavalry { get; set; }
    }

    public sealed class Beats
    {
        public string Infantry { get; set; }
        public string Archer { get; set; }
        public string Cavalry { get; set; }
    }

    public sealed class BattleRules
    {
        public UnitStrengths BaseStrength { get; set; }
        public Beats Beats { get; set; }
        public double CounterBonus { get; set; }
        public double ArcherFortBonus { get; set; }
        public double CavalryPlainsBonus { get; set; }
        public double ArcherForestBonus { get; set; }
        public double SwampAttack { get; set; }
        public double SnowDefence { get; set; }
        public double[] FortBonus { get; set; }
        public double MountainsDefence { get; set; }
        public double DesertAttack { get; set; }
        public double KorrikAttack { get; set; }
        public double BrakkaDefence { get; set; }
        public double TraitorPenalty { get; set; }
        public double LeaderBonus { get; set; }
        public double DigIn { get; set; }
        public double LuckMin { get; set; }
        public double LuckMax { get; set; }
    }

    public sealed class FriendsRules
    {
        public int SpellsPerMatch { get; set; }
        public int KorrikRecruits { get; set; }
        public int PactRounds { get; set; }
        public int TraitorRounds { get; set; }
        public int WeakenedRounds { get; set; }
        public int RebelArmyMax { get; set; }
    }

    public sealed class RoundQuestionRules
    {
        public int Reward { get; set; }
    }
}
